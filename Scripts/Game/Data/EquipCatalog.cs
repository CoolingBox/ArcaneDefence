// 文件：EquipCatalog.cs
// 描述：装备系统数据层（N3 / N3b：6 槽位 + 套装）：词条表 ArcaneEquipConfig / 套装表 ArcaneEquipSetConfig /
//       掉落与品质权重 ArcaneEquipDropConfig / 品质表 EquipQualityConfig，以及装备实例 EquipItem、加成汇总 EquipBonuses、
//       掉落生成、装备/卸下、套装计数、仓库上限。
//       四张表都在 Resources/Config，由 TinyTools 配置生成器从 Excel 生成（Excel 是唯一数值源）；缺失 / 为空时退回内置默认并 Warn。
//       规则口径（全部 [PLACEHOLDER · 待验证]，详见设计文档第七节）：
//         · 6 槽位（属性身份由主词条给出）：0 武器 攻击%｜1 头盔 射程%｜2 护甲 护甲值(固定减伤,减法公式)｜3 靴子 重生-%｜4 饰品 攻速%｜5 徽记 对精英/Boss 伤害%
//         · 品质 5 档（普通 / 精良 / 稀有 / 史诗 / 传说）：MainMult 乘在主词条上；SubAffixMin~Max 决定副词条条数
//         · 主词条值 = round1((BaseValue + PerIlvl × (ilvl-1)) × MainMult)
//         · 副词条从 Sub 词条池（9 条）按 Weight 无放回抽 SubCount 条，每条 = round1((BaseValue + PerIlvl × (ilvl-1)) × 0.85~1.15)
//         · 掉落：清场后按该波 Spawns 判来源（含 B→Boss / 含 H→Elite / 否则 Normal）→ 查 ArcaneEquipDropConfig：
//           Chance 触发；触发时掉 Count 件（普通 1 / 精英 2 / Boss 3）；每件按 SetChance 概率成为套装件（随机一个含该槽位的套装）；
//           MinQuality 保底；ilvl = 清掉的波数（1..N）
//         · 套装：每套 3 件（固定槽位组合）；同一英雄穿 2 件得 Bonus2、3 件得 Bonus3（效果沿用词条 key + 百分点数值）
//         · 仓库上限 BattleTuning.EquipWarehouseCap（60，含已装备件）；满则剩余掉落自动分解（精华占位，不入任何货币）
//       「已装备」通过 ProgressData.Equipped["heroId:slot"] = uid 引用 Warehouse 里的实例，不复制数据。

using System.Collections.Generic;
using Godot;
using TinyFramework;

/// <summary>一件装备实例（存进 ProgressData.Warehouse，System.Text.Json 按 public 字段序列化）。</summary>
public class EquipItem
{
    public long Uid;
    public int Slot;              // 0 武器 / 1 头盔 / 2 护甲 / 3 靴子 / 4 饰品 / 5 徽记
    public int Quality;           // 0..4（与 EquipQualityConfig 顺序一致：普通 / 精良 / 稀有 / 史诗 / 传说）
    public int Ilvl;              // 物品等级 = 掉落时清掉的波数
    public string Name = "";      // 显示名：品质名 + 空格 + 槽位名（如「精良 武器」）
    public string SetKey = "";    // 所属套装 id（空 = 非套装件；老存档无此字段按空处理）
    public string MainKey = "";   // 主词条 affix key（main_weapon / main_helm / main_armor / main_boots / main_trinket / main_emblem）
    public float MainValue;       // 主词条数值（百分点，如 11.9 = +11.9%）
    public List<string> SubKeys = new List<string>();
    public List<float> SubValues = new List<float>();
    public string SpecialKey = "";   // 传说特效 key（2026-12-26）：仅品质带 HasSpecial 时生成；非传说为空
}

/// <summary>装备（含套装）加成汇总（除 ArmorFlat 外均为百分点小数：0.119 = 11.9%；方向由字段名决定，均为增益方向）。</summary>
public class EquipBonuses
{
    public float ArmorFlat;     // 护甲：固定减伤点数（不是百分比；受击时直接从来袭伤害里减去，见 HeroUnit.TakeDamage）
    public float AtkPct;        // 攻击伤害 +%
    public float HpPct;         // 最大生命 +%
    public float AspdPct;       // 攻击速度 +%
    public float RangePct;      // 攻击距离 +%
    public float WeightPct;     // 重量 +%（更难被击退）
    public float EliteDmgPct;   // 对精英与 Boss 伤害 +%
    public float MeteorCdPct;   // 陨星冷却 -%（减免）
    public float RespawnPct;    // 重生时间 -%（减免）
    public float CritRatePct;   // 暴击率 +%（小数：0.05 = 5%）
    public float CritDmgPct;    // 暴击伤害 +%（在基础 150% 之上叠加）
    public float SkillPct;      // 技能增幅 +%（炎爆 / 陨星 / 回响等技能伤害）
    public readonly List<string> LegendaryKeys = new List<string>();   // 已触发的传说特效 key（去重）

    public bool IsEmpty
    {
        get
        {
            return ArmorFlat <= 0f && AtkPct <= 0f && HpPct <= 0f && AspdPct <= 0f && RangePct <= 0f
                && WeightPct <= 0f && EliteDmgPct <= 0f && MeteorCdPct <= 0f && RespawnPct <= 0f
                && CritRatePct <= 0f && CritDmgPct <= 0f && SkillPct <= 0f && LegendaryKeys.Count == 0;
        }
    }

    public bool HasLegendary(string key)
    {
        return key != null && key != "" && LegendaryKeys.Contains(key);
    }
}

/// <summary>词条定义（ArcaneEquipConfig 一行）。</summary>
public class EquipAffixDef
{
    public string Key = "";
    public string Kind = "Sub";     // MainWeapon / MainHelm / MainArmor / MainBoots / MainTrinket / MainEmblem / Sub
    public string Name = "";
    public string Desc = "";
    public float BaseValue;
    public float PerIlvl;
    public float Weight;
    public int Sign = 1;            // 1 增益（+X%）/ -1 减免（-X%）
}

/// <summary>套装定义（ArcaneEquipSetConfig 一行）：3 个槽位成一套，2 件 / 3 件各给一条词条式效果。</summary>
public class EquipSetDef
{
    public string Key = "";
    public string Name = "";
    public int[] Slots = new int[0];
    public string Bonus2Key = "";
    public float Bonus2Value;
    public string Bonus3Key = "";
    public float Bonus3Value;

    public int PieceCount
    {
        get { return Slots != null && Slots.Length > 0 ? Slots.Length : 3; }
    }

    public bool ContainsSlot(int slot)
    {
        if (Slots == null)
        {
            return false;
        }
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i] == slot)
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>掉落规则定义（ArcaneEquipDropConfig 一行）。</summary>
public class EquipDropDef
{
    public string Source = "Normal";
    public float Chance;
    public int MinQuality;
    public int Count = 1;
    public float SetChance;
    public int[] Weights = new int[5];
}

public static class EquipCatalog
{
    public const int SlotCount = 6;

    // 0 武器 / 1 头盔 / 2 护甲 / 3 靴子 / 4 饰品 / 5 徽记
    private static readonly string[] SlotNames = { "武器", "头盔", "护甲", "靴子", "饰品", "徽记" };
    private static readonly string[] SlotMainKeys = { "main_weapon", "main_helm", "main_armor", "main_boots", "main_trinket", "main_emblem" };

    private static List<EquipAffixDef> _affixes;
    private static List<EquipSetDef> _sets;
    private static List<EquipDropDef> _drops;
    private static List<EquipQualityConfig> _qualities;

    // ============================ 词条表 ============================

    public static List<EquipAffixDef> Affixes
    {
        get
        {
            if (_affixes == null)
            {
                LoadAffixes();
            }
            return _affixes;
        }
    }

    private static void LoadAffixes()
    {
        _affixes = new List<EquipAffixDef>();
        List<ArcaneEquipConfig> loaded = ConfigManager.GetAll<ArcaneEquipConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                ArcaneEquipConfig cfg = loaded[i];
                if (cfg == null || string.IsNullOrEmpty(cfg.Key))
                {
                    continue;
                }
                EquipAffixDef def = new EquipAffixDef();
                def.Key = cfg.Key;
                def.Kind = cfg.Kind ?? "Sub";
                def.Name = cfg.Name ?? cfg.Key;
                def.Desc = cfg.Desc ?? "";
                def.BaseValue = cfg.BaseValue;
                def.PerIlvl = cfg.PerIlvl;
                def.Weight = cfg.Weight;
                def.Sign = cfg.Sign < 0 ? -1 : 1;
                _affixes.Add(def);
            }
        }
        if (_affixes.Count == 0)
        {
            // 内置默认（与 Excel ArcaneEquipConfig 同数据）
            AddAffix("main_weapon", "MainWeapon", "攻击", "攻击伤害 +X%", 4f, 0.35f, 0f, 1);
            AddAffix("main_helm", "MainHelm", "射程", "攻击距离 +X%", 4f, 0.30f, 0f, 1);
            AddAffix("main_armor", "MainArmor", "护甲", "固定减伤 +X", 1.5f, 0.20f, 0f, 1);
            AddAffix("main_boots", "MainBoots", "重生", "重生时间 -X%", 4f, 0.30f, 0f, -1);
            AddAffix("main_trinket", "MainTrinket", "攻速", "攻击速度 +X%", 3.5f, 0.30f, 0f, 1);
            AddAffix("main_emblem", "MainEmblem", "精英克星", "对精英与 Boss 伤害 +X%", 4f, 0.35f, 0f, 1);
            AddAffix("sub_atk", "Sub", "攻击", "攻击伤害 +X%", 2.0f, 0.08f, 10f, 1);
            AddAffix("sub_hp", "Sub", "生命", "最大生命 +X%", 2.8f, 0.09f, 10f, 1);
            AddAffix("sub_aspd", "Sub", "攻速", "攻击速度 +X%", 2.0f, 0.06f, 9f, 1);
            AddAffix("sub_range", "Sub", "射程", "攻击距离 +X%", 2.4f, 0.08f, 8f, 1);
            AddAffix("sub_weight", "Sub", "重量", "重量 +X%（更难被击退）", 4.5f, 0.15f, 7f, 1);
            AddAffix("sub_elite", "Sub", "精英克星", "对精英与 Boss 伤害 +X%", 3.8f, 0.10f, 7f, 1);
            AddAffix("sub_cd", "Sub", "陨星冷却", "陨星冷却 -X%", 2.4f, 0.06f, 7f, -1);
            AddAffix("sub_respawn", "Sub", "重生", "重生时间 -X%", 2.4f, 0.06f, 7f, -1);
            AddAffix("sub_armor", "Sub", "护甲", "固定减伤 +X", 0.6f, 0.08f, 8f, 1);
            AddAffix("sub_crit", "Sub", "暴击率", "暴击概率 +X%", 1.6f, 0.06f, 6f, 1);
            AddAffix("sub_critdmg", "Sub", "暴击伤害", "暴击伤害 +X%（基础暴伤 150%）", 6.0f, 0.25f, 6f, 1);
            AddAffix("sub_skill", "Sub", "技能增幅", "技能伤害 +X%（炎爆 / 陨星 / 回响等技能结算的伤害）", 2.4f, 0.10f, 6f, 1);
            TinyLog.Warn("Equip", "ArcaneEquipConfig.json 不可用，词条表退回内置默认（" + _affixes.Count + " 条）");
            return;
        }
        TinyLog.Info("Equip", "装备词条表已加载：" + _affixes.Count + " 条（Resources/Config/ArcaneEquipConfig.json）");
    }

    private static void AddAffix(string key, string kind, string name, string desc, float baseValue, float perIlvl, float weight, int sign)
    {
        EquipAffixDef def = new EquipAffixDef();
        def.Key = key;
        def.Kind = kind;
        def.Name = name;
        def.Desc = desc;
        def.BaseValue = baseValue;
        def.PerIlvl = perIlvl;
        def.Weight = weight;
        def.Sign = sign;
        _affixes.Add(def);
    }

    public static EquipAffixDef FindAffix(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        List<EquipAffixDef> list = Affixes;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Key == key)
            {
                return list[i];
            }
        }
        return null;
    }

    // ============================ 套装表 ============================

    public static List<EquipSetDef> EquipSets
    {
        get
        {
            if (_sets == null)
            {
                LoadSets();
            }
            return _sets;
        }
    }

    private static void LoadSets()
    {
        _sets = new List<EquipSetDef>();
        List<ArcaneEquipSetConfig> loaded = ConfigManager.GetAll<ArcaneEquipSetConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                ArcaneEquipSetConfig cfg = loaded[i];
                if (cfg == null || string.IsNullOrEmpty(cfg.Key))
                {
                    continue;
                }
                EquipSetDef def = new EquipSetDef();
                def.Key = cfg.Key;
                def.Name = cfg.Name ?? cfg.Key;
                def.Slots = ParseSlots(cfg.Slots);
                def.Bonus2Key = cfg.Bonus2Key ?? "";
                def.Bonus2Value = cfg.Bonus2Value;
                def.Bonus3Key = cfg.Bonus3Key ?? "";
                def.Bonus3Value = cfg.Bonus3Value;
                _sets.Add(def);
            }
        }
        if (_sets.Count == 0)
        {
            AddSet("astral", "星界套", new int[] { 0, 4, 5 }, "sub_atk", 8f, "sub_cd", 12f);
            AddSet("bulwark", "铁壁套", new int[] { 1, 2, 3 }, "sub_hp", 10f, "sub_weight", 25f);
            AddSet("ranger", "猎风套", new int[] { 0, 1, 3 }, "sub_range", 10f, "sub_aspd", 10f);
            TinyLog.Warn("Equip", "ArcaneEquipSetConfig.json 不可用，套装表退回内置默认（" + _sets.Count + " 套）");
            return;
        }
        TinyLog.Info("Equip", "装备套装表已加载：" + _sets.Count + " 套（Resources/Config/ArcaneEquipSetConfig.json）");
    }

    private static int[] ParseSlots(string text)
    {
        List<int> list = new List<int>();
        if (!string.IsNullOrEmpty(text))
        {
            string[] parts = text.Split('|');
            for (int i = 0; i < parts.Length; i++)
            {
                int slot;
                if (int.TryParse(parts[i].Trim(), out slot) && slot >= 0 && slot < SlotCount)
                {
                    list.Add(slot);
                }
            }
        }
        return list.ToArray();
    }

    private static void AddSet(string key, string name, int[] slots, string b2Key, float b2Value, string b3Key, float b3Value)
    {
        EquipSetDef def = new EquipSetDef();
        def.Key = key;
        def.Name = name;
        def.Slots = slots;
        def.Bonus2Key = b2Key;
        def.Bonus2Value = b2Value;
        def.Bonus3Key = b3Key;
        def.Bonus3Value = b3Value;
        _sets.Add(def);
    }

    public static EquipSetDef FindSet(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        List<EquipSetDef> list = EquipSets;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Key == key)
            {
                return list[i];
            }
        }
        return null;
    }

    /// <summary>套装名（非套装件返回空串）。</summary>
    public static string SetNameOf(EquipItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.SetKey))
        {
            return "";
        }
        EquipSetDef set = FindSet(item.SetKey);
        return set != null ? set.Name : item.SetKey;
    }

    // ============================ 品质表 ============================

    public static List<EquipQualityConfig> Qualities
    {
        get
        {
            if (_qualities == null)
            {
                LoadQualities();
            }
            return _qualities;
        }
    }

    private static void LoadQualities()
    {
        _qualities = new List<EquipQualityConfig>();
        List<EquipQualityConfig> loaded = ConfigManager.GetAll<EquipQualityConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                if (loaded[i] != null)
                {
                    _qualities.Add(loaded[i]);
                }
            }
        }
        if (_qualities.Count == 0)
        {
            AddQuality("普通", 1.0f, 0, 0, false);
            AddQuality("精良", 1.12f, 1, 1, false);
            AddQuality("稀有", 1.25f, 1, 2, false);
            AddQuality("史诗", 1.4f, 2, 2, false);
            AddQuality("传说", 1.6f, 2, 2, true);
            TinyLog.Warn("Equip", "EquipQualityConfig.json 不可用，品质表退回内置默认（5 档）");
            return;
        }
        TinyLog.Info("Equip", "装备品质表已加载：" + _qualities.Count + " 档（Resources/Config/EquipQualityConfig.json）");
    }

    private static void AddQuality(string name, float mainMult, int subMin, int subMax, bool special)
    {
        EquipQualityConfig q = new EquipQualityConfig();
        q.Id = _qualities.Count + 1;
        q.Quality = name;
        q.MainMult = mainMult;
        q.SubAffixMin = subMin;
        q.SubAffixMax = subMax;
        q.HasSpecial = special;
        _qualities.Add(q);
    }

    public static int QualityCount
    {
        get { return Qualities.Count; }
    }

    /// <summary>品质名（越界夹到 0..Count-1）。</summary>
    public static string QualityName(int index)
    {
        List<EquipQualityConfig> list = Qualities;
        if (index < 0)
        {
            index = 0;
        }
        if (index >= list.Count)
        {
            index = list.Count - 1;
        }
        return list[index].Quality ?? ("品质" + index);
    }

    /// <summary>品质显示色：普通灰 / 精良绿 / 稀有蓝 / 史诗紫 / 传说金。</summary>
    public static Color QualityColor(int index)
    {
        if (index <= 0)
        {
            return new Color(0.80f, 0.82f, 0.88f);
        }
        if (index == 1)
        {
            return new Color(0.62f, 0.92f, 0.62f);
        }
        if (index == 2)
        {
            return new Color(0.56f, 0.80f, 1.0f);
        }
        if (index == 3)
        {
            return new Color(0.82f, 0.64f, 1.0f);
        }
        return new Color(1.0f, 0.78f, 0.36f);
    }

    // ============================ 掉落表 ============================

    public static List<EquipDropDef> DropDefs
    {
        get
        {
            if (_drops == null)
            {
                LoadDrops();
            }
            return _drops;
        }
    }

    private static void LoadDrops()
    {
        _drops = new List<EquipDropDef>();
        List<ArcaneEquipDropConfig> loaded = ConfigManager.GetAll<ArcaneEquipDropConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                ArcaneEquipDropConfig cfg = loaded[i];
                if (cfg == null || string.IsNullOrEmpty(cfg.Source))
                {
                    continue;
                }
                EquipDropDef def = new EquipDropDef();
                def.Source = cfg.Source;
                def.Chance = cfg.Chance;
                def.MinQuality = QualityIndex(cfg.MinQuality);
                def.Count = cfg.Count < 1 ? 1 : cfg.Count;
                def.SetChance = cfg.SetChance;
                def.Weights[0] = cfg.WCommon;
                def.Weights[1] = cfg.WUncommon;
                def.Weights[2] = cfg.WRare;
                def.Weights[3] = cfg.WEpic;
                def.Weights[4] = cfg.WLegend;
                _drops.Add(def);
            }
        }
        if (_drops.Count == 0)
        {
            AddDrop("Normal", 0.30f, 0, 1, 0.20f, new int[] { 60, 30, 10, 0, 0 });
            AddDrop("Elite", 1.0f, 1, 2, 0.35f, new int[] { 0, 50, 40, 10, 0 });
            AddDrop("Boss", 1.0f, 2, 3, 0.50f, new int[] { 0, 0, 50, 40, 10 });
            TinyLog.Warn("Equip", "ArcaneEquipDropConfig.json 不可用，掉落表退回内置默认（3 条）");
            return;
        }
        TinyLog.Info("Equip", "装备掉落表已加载：" + _drops.Count + " 条（Resources/Config/ArcaneEquipDropConfig.json）");
    }

    private static void AddDrop(string source, float chance, int minQuality, int count, float setChance, int[] weights)
    {
        EquipDropDef def = new EquipDropDef();
        def.Source = source;
        def.Chance = chance;
        def.MinQuality = minQuality;
        def.Count = count;
        def.SetChance = setChance;
        for (int i = 0; i < 5; i++)
        {
            def.Weights[i] = weights[i];
        }
        _drops.Add(def);
    }

    public static EquipDropDef FindDrop(string source)
    {
        List<EquipDropDef> list = DropDefs;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Source == source)
            {
                return list[i];
            }
        }
        return null;
    }

    /// <summary>品质名 → 下标（找不到返回 0 普通）。</summary>
    public static int QualityIndex(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return 0;
        }
        List<EquipQualityConfig> list = Qualities;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].Quality == name)
            {
                return i;
            }
        }
        return 0;
    }

    // ============================ 槽位 / 名称 ============================

    public static string SlotName(int slot)
    {
        if (slot < 0 || slot >= SlotNames.Length)
        {
            return SlotNames[SlotNames.Length - 1];
        }
        return SlotNames[slot];
    }

    public static string SlotMainKey(int slot)
    {
        if (slot < 0 || slot >= SlotMainKeys.Length)
        {
            return SlotMainKeys[SlotMainKeys.Length - 1];
        }
        return SlotMainKeys[slot];
    }

    // ============================ 传说特效（2026-12-26）[PLACEHOLDER · 待验证] ============================
    // 品质 HasSpecial=true（传说）的装备生成时随机带 1 条特效；效果在 HeroUnit / BattleScene 按 key 结算。
    public const string LegendSiphon = "legend_siphon";   // 嗜血：击杀时回复自身最大生命 4%
    public const string LegendChain = "legend_chain";     // 雷罚：普攻命中 20% 概率对目标周围 120 范围追加 35% 伤害
    public const string LegendCrit = "legend_crit";       // 破界：暴击率 +5%、暴击伤害 +25%（直接在 TotalBonuses 叠加）
    private static readonly string[] LegendaryPool = { LegendSiphon, LegendChain, LegendCrit };

    public static string LegendaryName(string key)
    {
        switch (key)
        {
            case LegendSiphon:
                return "嗜血";
            case LegendChain:
                return "雷罚";
            case LegendCrit:
                return "破界";
            default:
                return "";
        }
    }

    public static string LegendaryDesc(string key)
    {
        switch (key)
        {
            case LegendSiphon:
                return "嗜血：击杀回复 4% 最大生命";
            case LegendChain:
                return "雷罚：普攻命中 20% 概率对周围 120 范围追加 35% 伤害";
            case LegendCrit:
                return "破界：暴击率 +5%、暴击伤害 +25%";
            default:
                return "";
        }
    }

    public static string LegendaryText(EquipItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.SpecialKey))
        {
            return "";
        }
        return LegendaryDesc(item.SpecialKey);
    }

    // ============================ 掉落生成 ============================

    /// <summary>
    /// 清波后判掉落：source = Normal / Elite / Boss（由 BattleScene 按该波 Spawns 判定）。
    /// 返回新入 Warehouse 的装备列表（可能 0 件，最多 dd.Count 件）；没触发掉落返回空表。
    /// 仓库已满（≥ EquipWarehouseCap 件，含已装备）时剩余件不生成、直接折精华入账（salvaged=true / salvagedEssence 合计）。
    /// 不落盘——调用方 SaveManager.Save(progress)。
    /// </summary>
    public static List<EquipItem> TryDrop(ProgressData progress, int ilvl, string source, out bool salvaged, out int salvagedEssence)
    {
        List<EquipItem> dropped = new List<EquipItem>();
        salvaged = false;
        salvagedEssence = 0;
        if (progress == null)
        {
            return dropped;
        }
        progress.EnsureEquipFields();
        EquipDropDef dd = FindDrop(source);
        if (dd == null || dd.Chance <= 0f)
        {
            return dropped;
        }
        if (dd.Chance < 1f && GD.Randf() > dd.Chance)
        {
            return dropped;
        }
        int count = dd.Count < 1 ? 1 : dd.Count;
        for (int n = 0; n < count; n++)
        {
            int quality = RollQuality(dd);
            if (progress.Warehouse.Count >= BattleTuning.EquipWarehouseCap)
            {
                // 仓库已满（2026-12-26 起真入账）：本件不占格，按同品质 / ilvl 的分解价直接折成精华
                int q = quality < 0 ? 0 : quality;
                int gain = 2 + q * 2 + (ilvl < 0 ? 0 : ilvl) / 2;
                progress.Essence += gain;
                salvaged = true;
                salvagedEssence += gain;
                continue;
            }
            int slot = (int)(GD.Randi() % (uint)SlotCount);
            EquipItem item = CreateItem(progress, slot, quality, ilvl, dd.SetChance);
            progress.Warehouse.Add(item);
            dropped.Add(item);
        }
        return dropped;
    }

    private static int RollQuality(EquipDropDef dd)
    {
        int count = QualityCount;
        int total = 0;
        for (int i = 0; i < count && i < 5; i++)
        {
            if (i >= dd.MinQuality)
            {
                total += dd.Weights[i] < 0 ? 0 : dd.Weights[i];
            }
        }
        if (total <= 0)
        {
            return dd.MinQuality < count ? dd.MinQuality : 0;
        }
        float roll = GD.Randf() * total;
        int acc = 0;
        for (int i = 0; i < count && i < 5; i++)
        {
            if (i < dd.MinQuality)
            {
                continue;
            }
            acc += dd.Weights[i] < 0 ? 0 : dd.Weights[i];
            if (roll < acc)
            {
                return i;
            }
        }
        return dd.MinQuality < count ? dd.MinQuality : count - 1;
    }

    /// <summary>
    /// 生成一件装备实例（扣 progress.NextEquipUid，不加入 Warehouse——TryDrop 负责入表）。
    /// setChance &gt; 0 时按概率把该件定为套装件：从包含该槽位的套装里随机挑一个（该槽位无套装可配则不设）。
    /// </summary>
    public static EquipItem CreateItem(ProgressData progress, int slot, int quality, int ilvl, float setChance = 0f)
    {
        EquipItem item = new EquipItem();
        item.Uid = progress.NextEquipUid;
        progress.NextEquipUid = progress.NextEquipUid + 1;
        item.Slot = slot;
        item.Ilvl = ilvl < 1 ? 1 : ilvl;
        item.SetKey = "";

        List<EquipQualityConfig> qualities = Qualities;
        if (quality < 0)
        {
            quality = 0;
        }
        if (quality >= qualities.Count)
        {
            quality = qualities.Count - 1;
        }
        item.Quality = quality;
        EquipQualityConfig qd = qualities[quality];
        float mainMult = qd.MainMult > 0f ? qd.MainMult : 1f;

        EquipAffixDef mainDef = FindAffix(SlotMainKey(slot));
        if (mainDef != null)
        {
            item.MainKey = mainDef.Key;
            item.MainValue = Round1((mainDef.BaseValue + mainDef.PerIlvl * (item.Ilvl - 1)) * mainMult);
        }

        RollSubAffixes(item);
        if (qd.HasSpecial)
        {
            item.SpecialKey = LegendaryPool[(int)(GD.Randi() % (uint)LegendaryPool.Length)];
        }

        // 套装件：从包含该槽位的套装里随机挑一个
        if (setChance > 0f && GD.Randf() < setChance)
        {
            List<EquipSetDef> sets = EquipSets;
            List<EquipSetDef> candidates = new List<EquipSetDef>();
            for (int i = 0; i < sets.Count; i++)
            {
                if (sets[i].ContainsSlot(slot))
                {
                    candidates.Add(sets[i]);
                }
            }
            if (candidates.Count > 0)
            {
                item.SetKey = candidates[(int)(GD.Randi() % (uint)candidates.Count)].Key;
            }
        }

        item.Name = QualityName(item.Quality) + " " + SlotName(slot);
        return item;
    }

    /// <summary>按品质重随一件装备的副词条数量（SubAffixMin~Max）与内容（池抽无放回，0.85~1.15 浮动）；不动主词条 / 套装 / 传说特效。</summary>
    private static void RollSubAffixes(EquipItem item)
    {
        item.SubKeys.Clear();
        item.SubValues.Clear();
        if (item == null || Qualities.Count == 0)
        {
            return;
        }
        int q = item.Quality;
        if (q < 0)
        {
            q = 0;
        }
        if (q >= Qualities.Count)
        {
            q = Qualities.Count - 1;
        }
        EquipQualityConfig qd = Qualities[q];
        int subMin = qd.SubAffixMin < 0 ? 0 : qd.SubAffixMin;
        int subMax = qd.SubAffixMax < subMin ? subMin : qd.SubAffixMax;
        int subCount = subMin + (int)(GD.Randi() % (uint)(subMax - subMin + 1));
        List<EquipAffixDef> pool = new List<EquipAffixDef>();
        List<EquipAffixDef> all = Affixes;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Kind == "Sub" && all[i].Weight > 0f)
            {
                pool.Add(all[i]);
            }
        }
        for (int n = 0; n < subCount && pool.Count > 0; n++)
        {
            int idx = PickWeighted(pool);
            EquipAffixDef def = pool[idx];
            pool.RemoveAt(idx);
            float value = Round1((def.BaseValue + def.PerIlvl * (item.Ilvl - 1)) * (0.85f + GD.Randf() * 0.30f));
            item.SubKeys.Add(def.Key);
            item.SubValues.Add(value);
        }
    }

    private static int PickWeighted(List<EquipAffixDef> pool)
    {
        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            total += pool[i].Weight;
        }
        if (total <= 0f)
        {
            return 0;
        }
        float roll = GD.Randf() * total;
        float acc = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            acc += pool[i].Weight;
            if (roll < acc)
            {
                return i;
            }
        }
        return pool.Count - 1;
    }

    private static float Round1(float value)
    {
        return Mathf.Round(value * 10f) / 10f;
    }

    // ============================ 装备 / 卸下 ============================

    private static string EquipKey(string heroId, int slot)
    {
        return heroId + ":" + slot;
    }

    public static EquipItem FindByUid(ProgressData progress, long uid)
    {
        if (progress == null || progress.Warehouse == null)
        {
            return null;
        }
        for (int i = 0; i < progress.Warehouse.Count; i++)
        {
            EquipItem item = progress.Warehouse[i];
            if (item != null && item.Uid == uid)
            {
                return item;
            }
        }
        return null;
    }

    /// <summary>某英雄某槽位当前装备（没有返回 null）。</summary>
    public static EquipItem EquippedItem(ProgressData progress, string heroId, int slot)
    {
        if (progress == null || string.IsNullOrEmpty(heroId))
        {
            return null;
        }
        progress.EnsureEquipFields();
        long uid;
        if (!progress.Equipped.TryGetValue(EquipKey(heroId, slot), out uid))
        {
            return null;
        }
        return FindByUid(progress, uid);
    }

    /// <summary>该装备被哪位英雄穿着（未装备返回空串）。</summary>
    public static string EquippedHeroOf(ProgressData progress, long uid)
    {
        if (progress == null)
        {
            return "";
        }
        progress.EnsureEquipFields();
        foreach (KeyValuePair<string, long> kv in progress.Equipped)
        {
            if (kv.Value != uid)
            {
                continue;
            }
            string key = kv.Key ?? "";
            int cut = key.LastIndexOf(':');
            if (cut > 0)
            {
                return key.Substring(0, cut);
            }
        }
        return "";
    }

    /// <summary>把装备穿到某英雄对应槽位（替换旧件；旧件仍在 Warehouse 里，只是不再被引用）。</summary>
    public static void Equip(ProgressData progress, string heroId, EquipItem item)
    {
        if (progress == null || string.IsNullOrEmpty(heroId) || item == null)
        {
            return;
        }
        progress.EnsureEquipFields();
        // 装备若穿在别的英雄身上：先摘掉原英雄的引用（同一件装备不能同时占两个槽）
        string owner = EquippedHeroOf(progress, item.Uid);
        if (owner != "" && owner != heroId)
        {
            progress.Equipped.Remove(EquipKey(owner, item.Slot));
        }
        progress.Equipped[EquipKey(heroId, item.Slot)] = item.Uid;
    }

    /// <summary>卸下某英雄某槽位（删引用）；原本有东西返回 true。</summary>
    public static bool Unequip(ProgressData progress, string heroId, int slot)
    {
        if (progress == null || string.IsNullOrEmpty(heroId))
        {
            return false;
        }
        progress.EnsureEquipFields();
        return progress.Equipped.Remove(EquipKey(heroId, slot));
    }

    /// <summary>
    /// 出售价（余烬）：1 + 品质档（0..4）+ ilvl / 4 —— 普通 L1 = 1，精良 L3 = 2，稀有 L6 = 4，史诗 L10 = 6，传说 L10 = 7。
    /// 局内商店 / 装备浮层里把仓库装备永久移除换本局余烬（跨局资产换单局战力，[PLACEHOLDER · 待验证]）。
    /// </summary>
    public static int SellPrice(EquipItem item)
    {
        if (item == null)
        {
            return 0;
        }
        int q = item.Quality < 0 ? 0 : item.Quality;
        int ilvl = item.Ilvl < 0 ? 0 : item.Ilvl;
        return 1 + q + ilvl / 4;
    }

    /// <summary>从仓库永久移除一件装备（若正被英雄穿着，同时删掉全部引用）；移除成功返回 true。</summary>
    public static bool RemoveItem(ProgressData progress, EquipItem item)
    {
        if (progress == null || item == null)
        {
            return false;
        }
        progress.EnsureEquipFields();
        bool removed = progress.Warehouse.Remove(item);
        if (!removed)
        {
            return false;
        }
        List<string> stale = new List<string>();
        foreach (KeyValuePair<string, long> kv in progress.Equipped)
        {
            if (kv.Value == item.Uid)
            {
                stale.Add(kv.Key);
            }
        }
        for (int i = 0; i < stale.Count; i++)
        {
            progress.Equipped.Remove(stale[i]);
        }
        return true;
    }

    // ============================ 装备深化（2026-12-26）：精华 / 分解 / 强化 / 重铸 / 一键最优 ============================
    // 经济 [PLACEHOLDER · 待验证]：
    //   · 精华来源：分解装备（2 + 2×品质 + ilvl/2）；仓库满时掉落自动分解并入账
    //   · 精华去向：强化 ilvl +1（成本 2 + 当前 ilvl，上限 MaxItemLevel=10）；重铸副词条（成本 4 + 2×品质）
    public const int MaxItemLevel = 10;

    /// <summary>分解一件装备可得精华：2 + 2×品质档(0..4) + ilvl/2 —— 普通 L1 = 2，精良 L3 = 5，稀有 L6 = 8，史诗 L10 = 12，传说 L10 = 14。</summary>
    public static int DismantleValue(EquipItem item)
    {
        if (item == null)
        {
            return 0;
        }
        int q = item.Quality < 0 ? 0 : item.Quality;
        int ilvl = item.Ilvl < 0 ? 0 : item.Ilvl;
        return 2 + q * 2 + ilvl / 2;
    }

    /// <summary>分解：从仓库永久移除（含已装备引用）并把等价精华入账；返回获得精华（失败 0，不改数据）。</summary>
    public static int Dismantle(ProgressData progress, EquipItem item)
    {
        int gain = DismantleValue(item);
        if (progress == null || item == null || gain <= 0)
        {
            return 0;
        }
        progress.EnsureEquipFields();
        if (!RemoveItem(progress, item))
        {
            return 0;
        }
        progress.Essence += gain;
        return gain;
    }

    /// <summary>强化一件装备到下一级 ilvl 的精华成本：2 + 当前 ilvl（ilvl 1→2 花 3，9→10 花 11；已满级返回 0）。</summary>
    public static int UpgradeCost(EquipItem item)
    {
        if (item == null || item.Ilvl >= MaxItemLevel)
        {
            return 0;
        }
        return 2 + item.Ilvl;
    }

    /// <summary>
    /// 强化：扣精华、ilvl +1（上限 MaxItemLevel），主词条按品质曲线重算，副词条按新旧基础值等比放大（保留随机浮动）；
    /// 名称 / 套装 / 传说特效不变。精华不够或已满级返回 false（不改数据）。
    /// </summary>
    public static bool Upgrade(ProgressData progress, EquipItem item)
    {
        if (progress == null || item == null)
        {
            return false;
        }
        progress.EnsureEquipFields();
        int cost = UpgradeCost(item);
        if (cost <= 0 || progress.Essence < cost)
        {
            return false;
        }
        progress.Essence -= cost;
        int oldIlvl = item.Ilvl;
        item.Ilvl = oldIlvl + 1;

        List<EquipQualityConfig> qualities = Qualities;
        int q = item.Quality;
        if (q < 0)
        {
            q = 0;
        }
        if (q >= qualities.Count)
        {
            q = qualities.Count - 1;
        }
        float mainMult = qualities[q].MainMult > 0f ? qualities[q].MainMult : 1f;
        EquipAffixDef mainDef = FindAffix(item.MainKey);
        if (mainDef != null)
        {
            item.MainValue = Round1((mainDef.BaseValue + mainDef.PerIlvl * (item.Ilvl - 1)) * mainMult);
        }
        for (int i = 0; i < item.SubKeys.Count && i < item.SubValues.Count; i++)
        {
            EquipAffixDef def = FindAffix(item.SubKeys[i]);
            if (def == null)
            {
                continue;
            }
            float oldBase = def.BaseValue + def.PerIlvl * (oldIlvl - 1);
            float newBase = def.BaseValue + def.PerIlvl * (item.Ilvl - 1);
            if (oldBase > 0f && newBase > 0f)
            {
                item.SubValues[i] = Round1(item.SubValues[i] * newBase / oldBase);
            }
        }
        return true;
    }

    /// <summary>重铸副词条成本：4 + 品质档×2（普通 4 / 精良 6 / 稀有 8 / 史诗 10 / 传说 12）。</summary>
    public static int RerollCost(EquipItem item)
    {
        if (item == null)
        {
            return 0;
        }
        int q = item.Quality < 0 ? 0 : item.Quality;
        return 4 + q * 2;
    }

    /// <summary>重铸：扣精华重随副词条（数量按品质、内容从池里无放回抽、0.85~1.15 浮动）；主词条 / 套装 / 特效不变。</summary>
    public static bool RerollSubs(ProgressData progress, EquipItem item)
    {
        if (progress == null || item == null)
        {
            return false;
        }
        progress.EnsureEquipFields();
        int cost = RerollCost(item);
        if (cost <= 0 || progress.Essence < cost)
        {
            return false;
        }
        progress.Essence -= cost;
        RollSubAffixes(item);
        return true;
    }

    /// <summary>
    /// 单件装备战力评分（一键最优装备用，经验权重 [PLACEHOLDER · 待验证]）：
    /// 攻击 10 / 攻速 8 / 暴击率 5 / 暴伤 2 / 技能 3 / 生命 4 / 护甲 4 / 射程 2 / 精英 2.5 / 重量 1.5 / 陨星冷却 0.5 / 重生 1。
    /// 传说特效另加：嗜血 +5 / 雷罚 +6（破界的数值已含在暴击率 / 暴伤里）。
    /// </summary>
    public static float ItemScore(EquipItem item)
    {
        if (item == null)
        {
            return -1f;
        }
        EquipBonuses b = new EquipBonuses();
        AddItem(b, item);
        float score = 0f;
        score += b.AtkPct * 100f * 10f;
        score += b.AspdPct * 100f * 8f;
        score += b.CritRatePct * 100f * 5f;
        score += b.CritDmgPct * 100f * 2f;
        score += b.SkillPct * 100f * 3f;
        score += b.HpPct * 100f * 4f;
        score += b.ArmorFlat * 4f;
        score += b.RangePct * 100f * 2f;
        score += b.EliteDmgPct * 100f * 2.5f;
        score += b.WeightPct * 100f * 1.5f;
        score += b.MeteorCdPct * 100f * 0.5f;
        score += b.RespawnPct * 100f * 1f;
        if (item.SpecialKey == LegendSiphon)
        {
            score += 5f;
        }
        else if (item.SpecialKey == LegendChain)
        {
            score += 6f;
        }
        return score;
    }

    /// <summary>
    /// 一键最优装备：给某英雄每个槽位从「仓库里未被其他英雄穿着的该槽位装备」挑评分最高的一件；
    /// 只有当候选评分高于当前穿着（或当前为空）时才换上。返回实际换装件数。
    /// </summary>
    public static int AutoEquipBest(ProgressData progress, string heroId)
    {
        if (progress == null || string.IsNullOrEmpty(heroId))
        {
            return 0;
        }
        progress.EnsureEquipFields();
        int changed = 0;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            EquipItem current = EquippedItem(progress, heroId, slot);
            float currentScore = current != null ? ItemScore(current) : -1f;
            EquipItem best = null;
            float bestScore = current != null ? currentScore : 0f;
            for (int i = 0; i < progress.Warehouse.Count; i++)
            {
                EquipItem item = progress.Warehouse[i];
                if (item == null || item.Slot != slot || item == current)
                {
                    continue;
                }
                string owner = EquippedHeroOf(progress, item.Uid);
                if (owner != "" && owner != heroId)
                {
                    continue;   // 不抢别的英雄身上的装备
                }
                float score = ItemScore(item);
                // 同套装的协同：该英雄其它槽位已有同套装件时加一点分（2 件套价值）
                if (!string.IsNullOrEmpty(item.SetKey))
                {
                    for (int other = 0; other < SlotCount; other++)
                    {
                        if (other == slot)
                        {
                            continue;
                        }
                        EquipItem worn = EquippedItem(progress, heroId, other);
                        if (worn != null && worn.SetKey == item.SetKey)
                        {
                            score += 1.5f;
                            break;
                        }
                    }
                }
                if (score > bestScore)
                {
                    best = item;
                    bestScore = score;
                }
            }
            if (best != null)
            {
                Equip(progress, heroId, best);
                changed++;
            }
        }
        return changed;
    }

    /// <summary>仓库占用（全部装备件数，含已装备）。</summary>
    public static int ItemCount(ProgressData progress)
    {
        if (progress == null || progress.Warehouse == null)
        {
            return 0;
        }
        return progress.Warehouse.Count;
    }

    // ============================ 套装计数 / 加成汇总 ============================

    /// <summary>某英雄当前穿着的、属于指定套装的件数。</summary>
    public static int SetCount(ProgressData progress, string heroId, EquipSetDef set)
    {
        if (progress == null || string.IsNullOrEmpty(heroId) || set == null)
        {
            return 0;
        }
        int count = 0;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            EquipItem item = EquippedItem(progress, heroId, slot);
            if (item != null && (item.SetKey ?? "") == set.Key)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>
    /// 某英雄 6 槽装备的加成合计：逐件主 / 副词条累加 + 套装 2 件 / 3 件效果（同一套装只算一次）。
    /// </summary>
    public static EquipBonuses TotalBonuses(ProgressData progress, string heroId)
    {
        EquipBonuses bonuses = new EquipBonuses();
        if (progress == null || string.IsNullOrEmpty(heroId))
        {
            return bonuses;
        }
        progress.EnsureEquipFields();
        for (int slot = 0; slot < SlotCount; slot++)
        {
            EquipItem item = EquippedItem(progress, heroId, slot);
            if (item != null)
            {
                AddItem(bonuses, item);
                if (!string.IsNullOrEmpty(item.SpecialKey) && !bonuses.LegendaryKeys.Contains(item.SpecialKey))
                {
                    bonuses.LegendaryKeys.Add(item.SpecialKey);
                }
                if (item.SpecialKey == LegendCrit)
                {
                    bonuses.CritRatePct += 0.05f;
                    bonuses.CritDmgPct += 0.25f;
                }
            }
        }
        List<EquipSetDef> sets = EquipSets;
        for (int s = 0; s < sets.Count; s++)
        {
            EquipSetDef set = sets[s];
            int count = SetCount(progress, heroId, set);
            if (count >= 2)
            {
                AddAffix(bonuses, set.Bonus2Key, set.Bonus2Value);
            }
            if (count >= 3)
            {
                AddAffix(bonuses, set.Bonus3Key, set.Bonus3Value);
            }
        }
        return bonuses;
    }

    public static void AddItem(EquipBonuses bonuses, EquipItem item)
    {
        if (bonuses == null || item == null)
        {
            return;
        }
        AddAffix(bonuses, item.MainKey, item.MainValue);
        for (int i = 0; i < item.SubKeys.Count && i < item.SubValues.Count; i++)
        {
            AddAffix(bonuses, item.SubKeys[i], item.SubValues[i]);
        }
    }

    /// <summary>词条 key + 百分点数值 → 累加到汇总里（未知 key 忽略）。</summary>
    private static void AddAffix(EquipBonuses b, string key, float value)
    {
        if (value <= 0f)
        {
            return;
        }
        // 护甲是固定减伤点数（不乘 0.01），其余词条都是百分点小数
        if (IsFlatAffix(key))
        {
            b.ArmorFlat += value;
            return;
        }
        float frac = value * 0.01f;
        switch (key)
        {
            case "main_weapon":
            case "sub_atk":
                b.AtkPct += frac;
                break;
            case "sub_hp":
                b.HpPct += frac;
                break;
            case "main_trinket":
            case "sub_aspd":
                b.AspdPct += frac;
                break;
            case "main_helm":
            case "sub_range":
                b.RangePct += frac;
                break;
            case "sub_weight":
                b.WeightPct += frac;
                break;
            case "main_emblem":
            case "sub_elite":
                b.EliteDmgPct += frac;
                break;
            case "sub_cd":
                b.MeteorCdPct += frac;
                break;
            case "main_boots":
            case "sub_respawn":
                b.RespawnPct += frac;
                break;
            case "sub_crit":
                b.CritRatePct += frac;
                break;
            case "sub_critdmg":
                b.CritDmgPct += frac;
                break;
            case "sub_skill":
                b.SkillPct += frac;
                break;
        }
    }

    // ============================ 文案 ============================

    /// <summary>单条词条文案：如「攻击 +11.9%」「陨星冷却 -4.2%」。</summary>
    public static string FormatAffix(string key, float value)
    {
        EquipAffixDef def = FindAffix(key);
        string name = def != null ? def.Name : key;
        int sign = def != null ? def.Sign : 1;
        if (IsFlatAffix(key))
        {
            return name + " " + (sign < 0 ? "-" : "+") + value.ToString("0.#");
        }
        return name + " " + (sign < 0 ? "-" : "+") + value.ToString("0.#") + "%";
    }

    /// <summary>固定值词条（不带 %）：目前只有护甲 main_armor / sub_armor。</summary>
    public static bool IsFlatAffix(string key)
    {
        if (key == "main_armor" || key == "sub_armor")
        {
            return true;
        }
        return false;
    }

    /// <summary>一件装备的全部词条（不含名字）：如「攻击 +11.9% · 攻速 +3.1%」。</summary>
    public static string DescribeItemStats(EquipItem item)
    {
        if (item == null)
        {
            return "";
        }
        string text = FormatAffix(item.MainKey, item.MainValue);
        for (int i = 0; i < item.SubKeys.Count && i < item.SubValues.Count; i++)
        {
            text += " · " + FormatAffix(item.SubKeys[i], item.SubValues[i]);
        }
        string lname = LegendaryName(item.SpecialKey);
        if (lname != "")
        {
            text += " · 特效【" + lname + "】";
        }
        return text;
    }

    /// <summary>一件装备的完整描述：如「【星界】精良 武器 L4（攻击 +11.9% · 攻速 +3.1%）」。</summary>
    public static string DescribeItem(EquipItem item)
    {
        if (item == null)
        {
            return "";
        }
        string setName = SetNameOf(item);
        string prefix = setName != "" ? "【" + setName + "】" : "";
        return prefix + item.Name + " L" + item.Ilvl + "（" + DescribeItemStats(item) + "）";
    }

    /// <summary>套装进度文案（面板左下）：如「星界套 2/3：攻击 +8% ✓ · 3件 陨星冷却 -12%」「星界套 3/3：攻击 +8% · 陨星冷却 -12% ✓」。</summary>
    public static string SetProgressLine(EquipSetDef set, int count)
    {
        if (set == null)
        {
            return "";
        }
        int need = set.PieceCount;
        string b2 = FormatAffix(set.Bonus2Key, set.Bonus2Value);
        string b3 = FormatAffix(set.Bonus3Key, set.Bonus3Value);
        string text = set.Name + " " + count + "/" + need + "：";
        if (count >= need)
        {
            return text + b2 + " · " + b3 + " ✓";
        }
        if (count >= 2)
        {
            return text + b2 + " ✓ · " + need + "件 " + b3;
        }
        return text + "2件 " + b2 + " · " + need + "件 " + b3;
    }

    /// <summary>加成汇总文案（只列非 0 项）：如「攻击 +13.4% / 生命 +9.2% / 攻速 +4.1%」；全 0 返回「无」。</summary>
    public static string DescribeBonuses(EquipBonuses b)
    {
        if (b == null || b.IsEmpty)
        {
            return "无";
        }
        string text = "";
        AddFlatBonusText(ref text, "护甲", b.ArmorFlat);
        AddBonusText(ref text, "攻击", b.AtkPct, 1);
        AddBonusText(ref text, "生命", b.HpPct, 1);
        AddBonusText(ref text, "攻速", b.AspdPct, 1);
        AddBonusText(ref text, "射程", b.RangePct, 1);
        AddBonusText(ref text, "重量", b.WeightPct, 1);
        AddBonusText(ref text, "精英伤", b.EliteDmgPct, 1);
        AddBonusText(ref text, "陨星冷却", b.MeteorCdPct, -1);
        AddBonusText(ref text, "重生", b.RespawnPct, -1);
        AddBonusText(ref text, "暴击率", b.CritRatePct, 1);
        AddBonusText(ref text, "暴伤", b.CritDmgPct, 1);
        AddBonusText(ref text, "技能", b.SkillPct, 1);
        return text == "" ? "无" : text;
    }

    /// <summary>固定值加成文案（不带 %，如「护甲 +3.3」）。</summary>
    private static void AddFlatBonusText(ref string text, string name, float flat)
    {
        if (flat <= 0f)
        {
            return;
        }
        if (text != "")
        {
            text += " / ";
        }
        text += name + " +" + flat.ToString("0.#");
    }

    private static void AddBonusText(ref string text, string name, float frac, int sign)
    {
        if (frac <= 0f)
        {
            return;
        }
        if (text != "")
        {
            text += " / ";
        }
        text += name + " " + (sign < 0 ? "-" : "+") + (Mathf.Round(frac * 1000f) / 10f).ToString("0.#") + "%";
    }
}
