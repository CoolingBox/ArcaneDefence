// 文件：TalentCatalog.cs
// 描述：局外天赋表（ArcaneTalentConfig）+ 天赋读写 / 加点 / 点数公式 / 数值查询。
//       数据源：Resources/Config/ArcaneTalentConfig.json（TinyTools 配置生成器由 Excel 表 ArcaneTalentConfig 生成）；
//       文件缺失 / 为空时退回内置默认表（与 Excel 同数据）并 Warn，不挡主菜单。
//       两套天赋页共用同一套 9 节点结构：
//         · 全局页 Page=Global：分支 防线 / 运营 / 抉择 —— 进度存 ProgressData.GlobalTalents[key]，点数池 GlobalTalentPoints
//         · 英雄页 Page=Hero  ：分支 本命 / 战技 / 传承 —— 每位已解锁英雄各一页，进度存 HeroTalents["heroId:key"]，点数池 HeroTalentPoints[heroId]
//       每个节点 MaxLevel（默认 3）级、每级消耗 1 点；节点效果在战斗里按 key 结算（BattleScene / HeroUnit 读 Value()）。
//       点数来源（结算时 BattleScene.Finish 发放）：
//         · 全局点 = floor(到达波数 ÷ GlobalTalentWaveDiv)，到达 GlobalTalentWaveMin 波起至少 1 点，单局封顶 GlobalTalentPointCap
//         · 英雄点 = 每位上阵英雄 floor(该英雄局内等级 ÷ HeroTalentLevelDiv)，单局每位封顶 HeroTalentPointCap

using System.Collections.Generic;
using Godot;
using TinyFramework;

/// <summary>单个天赋节点（字段与 ArcaneTalentConfig 一一对应）。</summary>
public class TalentDef
{
    public int Id;
    public string Key = "";
    public string Page = "Global";     // Global / Hero
    public string Branch = "";         // 全局：防线 / 运营 / 抉择；英雄：本命 / 战技 / 传承
    public string Name = "";
    public string Desc = "";           // 每级效果说明（卡片副标题）
    public int MaxLevel = 3;           // 最高等级（每级 1 点）
    public float ValuePerLevel = 0f;   // 每级数值（绝对值；百分比 0.06 = 6%）
    public bool IsPercent = false;     // 是否按百分比显示
    public string Suffix = "";         // 非百分比单位后缀（点 / 次 / 余烬）
    public int Sign = 1;               // 1 = 增益为正；-1 = 减免类（显示成 -4%）
}

public static class TalentCatalog
{
    public const string PageGlobal = "Global";
    public const string PageHero = "Hero";

    private static TalentDef[] _defs;

    /// <summary>全部天赋节点（按配置表顺序；首次访问时加载）。</summary>
    public static TalentDef[] Defs
    {
        get
        {
            if (_defs == null)
            {
                Load();
            }
            return _defs;
        }
    }

    private static void Load()
    {
        List<TalentDef> list = new List<TalentDef>();
        List<ArcaneTalentConfig> loaded = ConfigManager.GetAll<ArcaneTalentConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                ArcaneTalentConfig cfg = loaded[i];
                if (cfg == null || string.IsNullOrEmpty(cfg.Key))
                {
                    continue;
                }
                TalentDef def = new TalentDef();
                def.Id = cfg.Id;
                def.Key = cfg.Key;
                def.Page = string.IsNullOrEmpty(cfg.Page) ? PageGlobal : cfg.Page;
                def.Branch = cfg.Branch ?? "";
                def.Name = cfg.Name ?? cfg.Key;
                def.Desc = cfg.Desc ?? "";
                def.MaxLevel = cfg.MaxLevel > 0 ? cfg.MaxLevel : BattleTuning.TalentMaxLevelDefault;
                def.ValuePerLevel = cfg.ValuePerLevel;
                def.IsPercent = cfg.IsPercent;
                def.Suffix = cfg.Suffix ?? "";
                def.Sign = cfg.Sign < 0 ? -1 : 1;
                list.Add(def);
            }
        }
        if (list.Count == 0)
        {
            UseDefaults();
            TinyLog.Warn("Talent", "ArcaneTalentConfig.json 不可用，天赋表退回内置默认（" + _defs.Length + " 个节点）");
            return;
        }
        _defs = list.ToArray();
        TinyLog.Info("Talent", "天赋表已加载：" + _defs.Length + " 个节点（Resources/Config/ArcaneTalentConfig.json）");
    }

    /// <summary>内置默认天赋表（配置文件不可用时的兜底；与 Excel ArcaneTalentConfig 同数据）。</summary>
    private static void UseDefaults()
    {
        List<TalentDef> list = new List<TalentDef>();
        AddDefault(list, 1, "g_core_hp", PageGlobal, "防线", "核心加固", "核心耐久上限 +1/级", 1f, false, "点", 1);
        AddDefault(list, 2, "g_leak_ward", PageGlobal, "防线", "漏怪护盾", "每局 N 次漏怪不扣耐久（N=等级）", 1f, false, "次", 1);
        AddDefault(list, 3, "g_hero_vigor", PageGlobal, "防线", "英雄体魄", "全体英雄最大生命 +6%/级", 0.06f, true, "", 1);
        AddDefault(list, 4, "g_xp_boost", PageGlobal, "运营", "经验汲取", "击杀经验 +8%/级", 0.08f, true, "", 1);
        AddDefault(list, 5, "g_ember_wave", PageGlobal, "运营", "余烬回收", "每波清场额外 +1 余烬/级", 1f, false, "余烬", 1);
        AddDefault(list, 6, "g_start_ember", PageGlobal, "运营", "战前储备", "开局余烬 +2/级", 2f, false, "余烬", 1);
        AddDefault(list, 7, "g_shop_refresh", PageGlobal, "抉择", "议价筹码", "商店刷新费 -1/级（最低 1）", 1f, false, "余烬", -1);
        AddDefault(list, 8, "g_heal_boost", PageGlobal, "抉择", "回复强化", "商店回复效果 +20%/级", 0.20f, true, "", 1);
        AddDefault(list, 9, "g_skill_cd", PageGlobal, "抉择", "奥术精通", "陨星冷却 -8%/级", 0.08f, true, "", -1);
        AddDefault(list, 10, "h_atk", PageHero, "本命", "本命之力", "攻击伤害 +4%/级", 0.04f, true, "", 1);
        AddDefault(list, 11, "h_hp", PageHero, "本命", "坚韧体魄", "最大生命 +5%/级", 0.05f, true, "", 1);
        AddDefault(list, 12, "h_guard", PageHero, "本命", "铁壁", "受到伤害 -4%/级", 0.04f, true, "", -1);
        AddDefault(list, 13, "h_aspd", PageHero, "战技", "迅捷剑势", "攻击速度 +4%/级", 0.04f, true, "", 1);
        AddDefault(list, 14, "h_range", PageHero, "战技", "远见", "攻击距离 +5%/级", 0.05f, true, "", 1);
        AddDefault(list, 15, "h_weight", PageHero, "战技", "下盘稳固", "重量 +10%/级（更难被击退）", 0.10f, true, "", 1);
        AddDefault(list, 16, "h_xp", PageHero, "传承", "传承经验", "该英雄经验获取 +10%/级", 0.10f, true, "", 1);
        AddDefault(list, 17, "h_respawn", PageHero, "传承", "不灭意志", "重生时间 -8%/级", 0.08f, true, "", -1);
        AddDefault(list, 18, "h_ward", PageHero, "传承", "守护结界", "每局开场自带护盾 +6/级", 6f, false, "点", 1);
        AddDefault(list, 19, "g_reroll", PageGlobal, "抉择", "命运重骰", "每局三选一可刷新 +1 次/级", 1f, false, "次", 1);
        _defs = list.ToArray();
    }

    private static void AddDefault(List<TalentDef> list, int id, string key, string page, string branch, string name, string desc,
        float valuePerLevel, bool isPercent, string suffix, int sign)
    {
        TalentDef def = new TalentDef();
        def.Id = id;
        def.Key = key;
        def.Page = page;
        def.Branch = branch;
        def.Name = name;
        def.Desc = desc;
        def.MaxLevel = BattleTuning.TalentMaxLevelDefault;
        def.ValuePerLevel = valuePerLevel;
        def.IsPercent = isPercent;
        def.Suffix = suffix;
        def.Sign = sign;
        list.Add(def);
    }

    public static TalentDef Find(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        TalentDef[] all = Defs;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Key == key)
            {
                return all[i];
            }
        }
        return null;
    }

    /// <summary>某页的全部节点（按配置表顺序）。</summary>
    public static List<TalentDef> ForPage(string page)
    {
        List<TalentDef> list = new List<TalentDef>();
        TalentDef[] all = Defs;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Page == page)
            {
                list.Add(all[i]);
            }
        }
        return list;
    }

    /// <summary>某页的分支名（按首次出现顺序，去重）。</summary>
    public static List<string> BranchesOf(string page)
    {
        List<string> branches = new List<string>();
        List<TalentDef> defs = ForPage(page);
        for (int i = 0; i < defs.Count; i++)
        {
            if (!branches.Contains(defs[i].Branch))
            {
                branches.Add(defs[i].Branch);
            }
        }
        return branches;
    }

    // ============================ 等级读写 ============================

    private static string HeroTalentKey(string heroId, string key)
    {
        return heroId + ":" + key;
    }

    /// <summary>某节点的当前等级（全局页忽略 heroId；英雄页按 heroId 查）。</summary>
    public static int GetLevel(ProgressData progress, TalentDef def, string heroId = "")
    {
        if (progress == null || def == null)
        {
            return 0;
        }
        progress.EnsureTalentFields();
        int level;
        if (def.Page == PageHero)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return 0;
            }
            if (!progress.HeroTalents.TryGetValue(HeroTalentKey(heroId, def.Key), out level))
            {
                return 0;
            }
        }
        else if (!progress.GlobalTalents.TryGetValue(def.Key, out level))
        {
            return 0;
        }
        if (level < 0)
        {
            level = 0;
        }
        if (level > def.MaxLevel)
        {
            level = def.MaxLevel;
        }
        return level;
    }

    /// <summary>该页（全局页 / 某英雄）当前可用点数。</summary>
    public static long SpendablePoints(ProgressData progress, string page, string heroId = "")
    {
        if (progress == null)
        {
            return 0;
        }
        progress.EnsureTalentFields();
        if (page == PageHero)
        {
            long points;
            if (string.IsNullOrEmpty(heroId) || !progress.HeroTalentPoints.TryGetValue(heroId, out points))
            {
                return 0;
            }
            return points < 0 ? 0 : points;
        }
        return progress.GlobalTalentPoints < 0 ? 0 : progress.GlobalTalentPoints;
    }

    /// <summary>能否升级（未满级 + 点数 ≥ 1）。</summary>
    public static bool CanUpgrade(ProgressData progress, TalentDef def, string heroId = "")
    {
        if (progress == null || def == null)
        {
            return false;
        }
        if (GetLevel(progress, def, heroId) >= def.MaxLevel)
        {
            return false;
        }
        return SpendablePoints(progress, def.Page, heroId) >= 1;
    }

    /// <summary>
    /// 升 1 级：扣 1 点、等级 +1；不落盘（调用方 SaveManager.Save）。成功返回 true 并带出新等级与剩余点数。
    /// </summary>
    public static bool TryUpgrade(ProgressData progress, TalentDef def, string heroId, out int newLevel, out long pointsLeft)
    {
        newLevel = 0;
        pointsLeft = 0;
        if (progress == null || def == null)
        {
            return false;
        }
        progress.EnsureTalentFields();
        int level = GetLevel(progress, def, heroId);
        if (level >= def.MaxLevel)
        {
            pointsLeft = SpendablePoints(progress, def.Page, heroId);
            return false;
        }
        if (def.Page == PageHero)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return false;
            }
            long points;
            progress.HeroTalentPoints.TryGetValue(heroId, out points);
            if (points < 1)
            {
                pointsLeft = points < 0 ? 0 : points;
                return false;
            }
            pointsLeft = points - 1;
            progress.HeroTalentPoints[heroId] = pointsLeft;
            newLevel = level + 1;
            progress.HeroTalents[HeroTalentKey(heroId, def.Key)] = newLevel;
            return true;
        }
        if (progress.GlobalTalentPoints < 1)
        {
            pointsLeft = progress.GlobalTalentPoints < 0 ? 0 : progress.GlobalTalentPoints;
            return false;
        }
        progress.GlobalTalentPoints -= 1;
        pointsLeft = progress.GlobalTalentPoints;
        newLevel = level + 1;
        progress.GlobalTalents[def.Key] = newLevel;
        return true;
    }

    /// <summary>某页已投入的点数（全局页 / 某英雄页；洗点按钮与提示用）。</summary>
    public static long InvestedPoints(ProgressData progress, string page, string heroId = "")
    {
        if (progress == null)
        {
            return 0;
        }
        progress.EnsureTalentFields();
        long total = 0;
        if (page == PageHero)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return 0;
            }
            string prefix = heroId + ":";
            foreach (KeyValuePair<string, int> kv in progress.HeroTalents)
            {
                if (kv.Key != null && kv.Key.StartsWith(prefix) && kv.Value > 0)
                {
                    total += kv.Value;
                }
            }
            return total;
        }
        foreach (KeyValuePair<string, int> kv in progress.GlobalTalents)
        {
            if (kv.Value > 0)
            {
                total += kv.Value;
            }
        }
        return total;
    }

    /// <summary>
    /// 洗点（重置）：把某一页（全局 / 某英雄）已投入的全部天赋点退回该页点数池，不落盘（调用方 SaveManager.Save）。
    /// 只清本页的等级条目（等级 0 直接移除键），不影响另一页 / 其它英雄；返回返还的点数（0 = 本页没投过点，不改数据）。
    /// </summary>
    public static long Respec(ProgressData progress, string page, string heroId, out int nodesReset)
    {
        nodesReset = 0;
        if (progress == null)
        {
            return 0;
        }
        progress.EnsureTalentFields();
        long refund = 0;
        if (page == PageHero)
        {
            if (string.IsNullOrEmpty(heroId))
            {
                return 0;
            }
            string prefix = heroId + ":";
            List<string> keys = new List<string>();
            foreach (KeyValuePair<string, int> kv in progress.HeroTalents)
            {
                if (kv.Key != null && kv.Key.StartsWith(prefix) && kv.Value > 0)
                {
                    keys.Add(kv.Key);
                }
            }
            for (int i = 0; i < keys.Count; i++)
            {
                refund += progress.HeroTalents[keys[i]];
                progress.HeroTalents.Remove(keys[i]);
                nodesReset++;
            }
            if (refund > 0)
            {
                long points;
                progress.HeroTalentPoints.TryGetValue(heroId, out points);
                progress.HeroTalentPoints[heroId] = (points < 0 ? 0 : points) + refund;
            }
            return refund;
        }
        List<string> gkeys = new List<string>();
        foreach (KeyValuePair<string, int> kv in progress.GlobalTalents)
        {
            if (kv.Value > 0)
            {
                gkeys.Add(kv.Key);
            }
        }
        for (int i = 0; i < gkeys.Count; i++)
        {
            refund += progress.GlobalTalents[gkeys[i]];
            progress.GlobalTalents.Remove(gkeys[i]);
            nodesReset++;
        }
        if (refund > 0)
        {
            progress.GlobalTalentPoints = (progress.GlobalTalentPoints < 0 ? 0 : progress.GlobalTalentPoints) + refund;
        }
        return refund;
    }

    // ============================ 点数公式 ============================

    /// <summary>结算发放的全局天赋点：floor(到达波数 ÷ GlobalTalentWaveDiv)，到达 GlobalTalentWaveMin 波起至少 1 点，单局封顶。</summary>
    public static int GlobalPointsForRun(int reachedWave)
    {
        if (reachedWave < BattleTuning.GlobalTalentWaveMin)
        {
            return 0;
        }
        int points = reachedWave / BattleTuning.GlobalTalentWaveDiv;
        if (points < 1)
        {
            points = 1;
        }
        if (points > BattleTuning.GlobalTalentPointCap)
        {
            points = BattleTuning.GlobalTalentPointCap;
        }
        return points;
    }

    /// <summary>结算发放给某位英雄的英雄天赋点：floor(局内等级 ÷ HeroTalentLevelDiv)，单局封顶。</summary>
    public static int HeroPointsForLevel(int level)
    {
        if (level <= 0)
        {
            return 0;
        }
        int points = level / BattleTuning.HeroTalentLevelDiv;
        if (points > BattleTuning.HeroTalentPointCap)
        {
            points = BattleTuning.HeroTalentPointCap;
        }
        return points;
    }

    // ============================ 数值查询（战斗用） ============================

    /// <summary>
    /// 节点当前实际数值 = 已投入等级 × ValuePerLevel（Unsigned，方向由调用处按 key 决定）。
    /// 英雄页节点必须传 heroId；全局页忽略 heroId。未学 / 表里没有该 key 返回 0。
    /// </summary>
    public static float Value(ProgressData progress, string key, string heroId = "")
    {
        TalentDef def = Find(key);
        if (def == null)
        {
            return 0f;
        }
        int level = GetLevel(progress, def, heroId);
        return level * def.ValuePerLevel;
    }

    /// <summary>按显示口径格式化某等级的数值：+6% / -4% / +2点 / +1次 / +2余烬（带符号）。</summary>
    public static string FormatValue(TalentDef def, int level)
    {
        if (def == null)
        {
            return "0";
        }
        float raw = def.ValuePerLevel * level * (def.Sign < 0 ? -1f : 1f);
        float abs = Mathf.Abs(raw);
        if (abs < 0.0001f)
        {
            // 0 级不带正负号：显示 0% / 0点 / 0次 / 0余烬
            return "0" + (def.IsPercent ? "%" : def.Suffix);
        }
        string sign = raw < 0f ? "-" : "+";
        if (def.IsPercent)
        {
            int percent = Mathf.RoundToInt(abs * 100f);
            return sign + percent + "%";
        }
        return sign + abs.ToString("0.#") + def.Suffix;
    }
}
