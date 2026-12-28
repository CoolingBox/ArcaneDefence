// 文件：SkillCatalog.cs
// 描述：技能目录（N4 英雄差异化后：4 个通用技能 + 每位英雄 2 个专属技能 = 28 个）。
//       优先读 Resources/Config/ArcaneSkillConfig.json（走 TinyFramework 的 ConfigManager），缺失时退回内置默认表。
//       对空规则：每个技能自带 CanHitAir 标签 —— 远程技能能对空；近战 / 防护技能为 false。
//       标签挂在技能上，与英雄普攻是近战/远程无关。
//       归属（Owner）："*" = 通用池（所有英雄都能抽）；heroId = 该英雄专属（只有这位英雄的三选一里会出现）。
//       效果（Effect）：slow_ring 命中减速环 / burst 命中概率范围爆发 / echo 出手概率追加一次攻击 /
//                       ward 核心受击全体护盾 / meteor 普攻改为范围陨星。
//                       2026-12-29 起 Effect 由 HookCatalog.ForSkill 映射成 Hooks 触发器（Event + Action + 参数），本类只管定义与抽取。
//       三选一规则：从「本人未学」且「Owner 为 * 或本人」「等级达到 MinLevel」「已学技能数 ≥ NeedOwnedSkills」的技能里随机抽至多 count 个。

using System.Collections.Generic;
using Godot;
using TinyFramework;

/// <summary>单个技能定义（字段与 ArcaneSkillConfig 对应）。</summary>
public sealed class SkillDef
{
    public string Id;
    public string Name;         // 中文名
    public string Kind;         // 类型标签：控制 / 爆发 / 回响 / 防护 / 终极
    public string Desc;         // 卡片说明（写明对空与数值）
    public bool CanHitAir;      // 能否对空（技能自身标签）
    public int MinLevel;        // 最早可出现的等级（1 起；0/1 = 不限）
    public int NeedOwnedSkills; // 前置：需先学会多少个其它技能
    public bool Ultimate;
    public string Owner;        // 所属英雄："*" = 通用池；heroId = 仅该英雄可抽
    public string Effect;       // 效果类型：slow_ring / burst / echo / ward / meteor

    // 减速环（slow_ring）
    public float FrostRadius;
    public float FrostSlow;
    public float FrostDuration;
    // 范围爆发（burst）
    public float FireChance;
    public float FireRadius;
    public float FireDamageMul;
    // 追加攻击（echo）
    public float EchoChance;
    public float EchoDamageMul;
    // 护盾（ward）
    public float WardShield;
    public float WardShieldCap;
    // 陨星（meteor）
    public float Cooldown;
    public float MeteorRadius;
    public float MeteorDamageMul;
}

public static class SkillCatalog
{
    /// <summary>通用池标记（ArcaneSkillConfig.Owner）。</summary>
    public const string SharedOwner = "*";

    /// <summary>效果类型常量（ArcaneSkillConfig.Effect）。</summary>
    public const string EffectSlowRing = "slow_ring";
    public const string EffectBurst = "burst";
    public const string EffectEcho = "echo";
    public const string EffectWard = "ward";
    public const string EffectMeteor = "meteor";

    private static SkillDef Echo(string id, string name, string owner, float chance, float mul)
    {
        SkillDef d = new SkillDef();
        d.Id = id;
        d.Name = name;
        d.Kind = "回响";
        d.Owner = owner;
        d.Effect = EffectEcho;
        d.CanHitAir = true;
        d.MinLevel = 1;
        d.EchoChance = chance;
        d.EchoDamageMul = mul;
        d.Desc = "普攻出手时 " + (chance * 100f).ToString("0") + "% 概率追加一次攻击，对同一目标造成 " + (mul * 100f).ToString("0") + "% 伤害。可对空。";
        return d;
    }

    private static SkillDef Burst(string id, string name, string owner, float chance, float radius, float mul)
    {
        SkillDef d = new SkillDef();
        d.Id = id;
        d.Name = name;
        d.Kind = "爆发";
        d.Owner = owner;
        d.Effect = EffectBurst;
        d.CanHitAir = true;
        d.MinLevel = 1;
        d.FireChance = chance;
        d.FireRadius = radius;
        d.FireDamageMul = mul;
        d.Desc = "普攻命中时 " + (chance * 100f).ToString("0") + "% 概率引爆：目标周围 " + radius.ToString("0") + " 范围造成 " + (mul * 100f).ToString("0") + "% 伤害。可对空。";
        return d;
    }

    private static SkillDef Ward(string id, string name, string owner, float shield, float cap)
    {
        SkillDef d = new SkillDef();
        d.Id = id;
        d.Name = name;
        d.Kind = "防护";
        d.Owner = owner;
        d.Effect = EffectWard;
        d.CanHitAir = false;
        d.MinLevel = 1;
        d.WardShield = shield;
        d.WardShieldCap = cap;
        d.Desc = "核心每受击一次，全体存活英雄获得 " + shield.ToString("0") + " 点护盾（上限 " + cap.ToString("0") + "，优先抵挡伤害）。符文只护人，不造成伤害。";
        return d;
    }

    private static SkillDef Slow(string id, string name, string owner, float radius, float slow, float duration)
    {
        SkillDef d = new SkillDef();
        d.Id = id;
        d.Name = name;
        d.Kind = "控制";
        d.Owner = owner;
        d.Effect = EffectSlowRing;
        d.CanHitAir = true;
        d.MinLevel = 1;
        d.FrostRadius = radius;
        d.FrostSlow = slow;
        d.FrostDuration = duration;
        d.Desc = "普攻命中时释放冰环：目标周围 " + radius.ToString("0") + " 范围内的敌人移速 -" + ((1f - slow) * 100f).ToString("0") + "%，持续 " + duration.ToString("0.#") + " 秒。可对空。";
        return d;
    }

    // 内置默认技能表（ArcaneSkillConfig.json 不可用时的兜底；与配置文件同数据）
    private static readonly SkillDef[] DefaultDefs = BuildDefaults();

    private static SkillDef[] BuildDefaults()
    {
        SkillDef meteor = new SkillDef
        {
            Id = "meteor", Name = "陨星", Kind = "终极", Owner = "ethereal_wizard", Effect = EffectMeteor,
            CanHitAir = true, MinLevel = 9, NeedOwnedSkills = 2, Ultimate = true,
            Desc = "终极技：普攻改为召唤陨星（冷却 12 秒），对目标周围 100 范围造成 250% 伤害。可对空。",
            Cooldown = 12f, MeteorRadius = 100f, MeteorDamageMul = 2.5f,
        };
        return new SkillDef[]
        {
            // —— 通用池（*）——
            Slow("frost_ring", "霜环术", SharedOwner, 90f, 0.65f, 2.5f),
            Burst("fire_burst", "炎爆", SharedOwner, 0.25f, 90f, 0.60f),
            Echo("spell_echo", "法术回响", SharedOwner, 0.30f, 0.60f),
            Ward("ward_rune", "护身符文", SharedOwner, 12f, 24f),
            // —— 灰须法师 ——
            meteor,
            Echo("arcane_resonance", "奥术共鸣", "ethereal_wizard", 0.40f, 0.70f),
            // —— 盾卫索克尔 ——
            Ward("guardian_oath", "守护誓约", "thorkell", 16f, 32f),
            Burst("shield_slam", "盾击震荡", "thorkell", 0.30f, 90f, 0.50f),
            // —— 游侠蕾米 ——
            Echo("piercing_volley", "贯穿连射", "remi", 0.35f, 0.65f),
            Burst("hunter_mark", "猎手印记", "remi", 0.25f, 100f, 0.60f),
            // —— 剑舞者凛 ——
            Echo("blade_flurry", "剑刃乱舞", "rin", 0.40f, 0.70f),
            Burst("bleed_burst", "裂伤迸发", "rin", 0.30f, 90f, 0.65f),
            // —— 圣斧骑士 ——
            Burst("judgment", "圣光裁决", "holy_berserker_knight", 0.30f, 110f, 0.65f),
            Ward("aegis", "圣盾庇护", "holy_berserker_knight", 16f, 32f),
            // —— 冰霜女王 ——
            Slow("permafrost", "永冻领域", "winter_queen", 120f, 0.55f, 3.0f),
            Burst("ice_burst", "冰晶爆裂", "winter_queen", 0.25f, 100f, 0.70f),
            // —— 长弓游侠扎拉 ——
            Burst("arrow_rain", "箭雨覆盖", "zara", 0.30f, 120f, 0.55f),
            Echo("rapid_quiver", "疾速箭袋", "zara", 0.40f, 0.60f),
            // —— 魔剑士雷姆 ——
            Burst("soul_cleave", "魂刃斩击", "rem", 0.30f, 90f, 0.75f),
            Echo("shadow_echo", "暗影回响", "rem", 0.35f, 0.70f),
            // —— 狂斧卫奥拉 ——
            Burst("whirlwind", "旋风横扫", "aura", 0.25f, 120f, 0.60f),
            Echo("blood_echo", "嗜血回响", "aura", 0.35f, 0.60f),
            // —— 龙舞者德拉米 ——
            Echo("dragon_echo", "龙吟回响", "drami", 0.35f, 0.70f),
            Ward("scale_ward", "龙鳞护佑", "drami", 14f, 28f),
            // —— 蓝闪魔女基尔兰 ——
            Burst("thunder_surge", "雷暴涌动", "killren", 0.35f, 100f, 0.80f),
            Slow("static_field", "静电场", "killren", 100f, 0.60f, 1.8f),
            // —— 圣职缪丽尔 ——
            Ward("blessing", "圣光祝福", "muriel", 16f, 32f),
            Echo("holy_echo", "圣光回响", "muriel", 0.35f, 0.65f),
        };
    }

    private static SkillDef[] _defs;

    private static SkillDef[] GetDefs()
    {
        if (_defs != null)
        {
            return _defs;
        }
        List<SkillDef> loaded = LoadFromConfig();
        if (loaded.Count > 0)
        {
            _defs = loaded.ToArray();
            TinyLog.Info("Battle", "技能表已加载：" + _defs.Length + " 个（Resources/Config/ArcaneSkillConfig.json）");
            return _defs;
        }
        _defs = DefaultDefs;
        TinyLog.Warn("Battle", "ArcaneSkillConfig.json 不可用，技能表退回内置默认（" + _defs.Length + " 个）");
        return _defs;
    }

    private static List<SkillDef> LoadFromConfig()
    {
        List<SkillDef> result = new List<SkillDef>();
        List<ArcaneSkillConfig> loaded = ConfigManager.GetAll<ArcaneSkillConfig>();
        if (loaded == null)
        {
            return result;
        }
        for (int i = 0; i < loaded.Count; i++)
        {
            ArcaneSkillConfig cfg = loaded[i];
            if (cfg == null || cfg.Key == null || cfg.Key == "")
            {
                continue;
            }
            SkillDef def = new SkillDef();
            def.Id = cfg.Key;
            def.Name = cfg.Name;
            def.Kind = cfg.Kind;
            def.Desc = cfg.Desc;
            def.CanHitAir = cfg.CanHitAir;
            def.MinLevel = cfg.MinLevel;
            def.NeedOwnedSkills = cfg.NeedOwnedSkills;
            def.Ultimate = cfg.Ultimate;
            def.Owner = (cfg.Owner == null || cfg.Owner == "") ? SharedOwner : cfg.Owner;
            def.Effect = cfg.Effect == null ? "" : cfg.Effect;
            def.FrostRadius = cfg.FrostRadius;
            def.FrostSlow = cfg.FrostSlow;
            def.FrostDuration = cfg.FrostDuration;
            def.FireChance = cfg.FireChance;
            def.FireRadius = cfg.FireRadius;
            def.FireDamageMul = cfg.FireDamageMul;
            def.EchoChance = cfg.EchoChance;
            def.EchoDamageMul = cfg.EchoDamageMul;
            def.WardShield = cfg.WardShield;
            def.WardShieldCap = cfg.WardShieldCap;
            def.Cooldown = cfg.Cooldown;
            def.MeteorRadius = cfg.MeteorRadius;
            def.MeteorDamageMul = cfg.MeteorDamageMul;
            result.Add(def);
        }
        return result;
    }

    public static SkillDef[] All
    {
        get { return GetDefs(); }
    }

    public static SkillDef Find(string id)
    {
        SkillDef[] all = GetDefs();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Id == id)
            {
                return all[i];
            }
        }
        return null;
    }

    /// <summary>该技能是否进入某位英雄的候选池：通用池（*）所有英雄可抽，专属技能只给 Owner 本人。</summary>
    public static bool AvailableTo(SkillDef def, string heroId)
    {
        if (def == null)
        {
            return false;
        }
        if (def.Owner == null || def.Owner == "" || def.Owner == SharedOwner)
        {
            return true;
        }
        return def.Owner == heroId;
    }

    /// <summary>
    /// 给某位英雄抽技能三选一候选：排除已学；只留通用池 + 本人专属；过滤等级 / 前置不满足的（陨星：Lv.9 且已有 2 个技能）；
    /// 洗牌后取至多 count 个（不足 count 有多少给多少）。
    /// </summary>
    /// <summary>
    /// 该英雄此刻真正可抽的技能池（未洗牌）：排除已学、未达等级、前置不满足；只留通用池 + 本人专属。
    /// 三选一刷新判「候选还有没有别的可换」也用这个池（池大小 ≤ 当前候选数 = 重抽不出新东西）。
    /// </summary>
    public static List<SkillDef> AvailablePool(ICollection<string> owned, int level, string heroId)
    {
        SkillDef[] defs = GetDefs();
        List<SkillDef> pool = new List<SkillDef>();
        int ownedCount = 0;
        if (owned != null)
        {
            ownedCount = owned.Count;
        }
        for (int i = 0; i < defs.Length; i++)
        {
            SkillDef def = defs[i];
            if (!AvailableTo(def, heroId))
            {
                continue;
            }
            if (owned != null && owned.Contains(def.Id))
            {
                continue;
            }
            if (def.MinLevel > level)
            {
                continue;
            }
            if (def.NeedOwnedSkills > ownedCount)
            {
                continue;
            }
            pool.Add(def);
        }
        return pool;
    }

    public static List<SkillDef> RollOffers(ICollection<string> owned, int level, int count, string heroId)
    {
        List<SkillDef> pool = AvailablePool(owned, level, heroId);
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = (int)(GD.Randi() % (uint)(i + 1));
            SkillDef tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }
        List<SkillDef> result = new List<SkillDef>();
        for (int i = 0; i < pool.Count && result.Count < count; i++)
        {
            result.Add(pool[i]);
        }
        return result;
    }
}
