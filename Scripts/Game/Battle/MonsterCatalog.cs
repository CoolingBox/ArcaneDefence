// 文件：MonsterCatalog.cs
// 描述：魔物图鉴（原型用）：每种怪的素材、体型、动作名、血量/移速倍率、近战数值、撞基地扣耐久、经验倍率。
//       体型口径（源像素，× BaseScale × BattleTuning.WorldScale 得逻辑像素）：
//         · CenterOffsetX / CenterOffsetY：10 画布中心 → 身体中心的偏移（+x 向右、+y 向下）
//         · FootOffsetY：地面怪画布中心 → 脚底的下移（节点原点 = 脚底）
//         · HoverHeight：飞行怪身体中心离地高度（节点原点同样在地面基线 GroundY）
//       对空规则不在这里：能否打飞行怪由攻击/技能标签决定（BattleScene.FindTargetInRange）。
//       血量 / 移速 = 当波基准 × HpMul / SpeedMul；经验 = round(当波基准血量 ÷ 3 × XpMul)。

using System.Collections.Generic;
using TinyFramework;

public enum MonsterKind
{
    SlimeGreen,   // 绿史莱姆：地面 · 近战
    VoidGhost,    // 虚空幽灵：飞行 · 直扑核心
    Skeleton,     // 幽灵骷髅：地面 · 近战
    HeavyKnight,  // 重甲骑士：精英 · 地面 · 重击
    Wretchbjorn,  // 雷特比约恩：Boss · 地面 · 重击（漏掉扣 5 耐久）

    // —— 2026-12-23 从 D:\Res\Characters 已导出素材接入的 9 种（见 Excel ArcaneMonsterConfig Id 6~14）——
    SlimeBlue,      // 蓝史莱姆：小 · 快 · 脆（跳）
    SlimePurple,    // 紫史莱姆：大 · 慢 · 厚（坦克型软泥）
    SlimeYellow,    // 黄史莱姆：中 · 稳（过渡型软泥）
    MushroomRed,    // 红蘑菇：小 · 快 · 弱（跳吓攻击动画）
    MushroomYellow, // 黄红蘑菇：中 · 稳
    GoblinSpear,    // 矛哥布林：中等 · 快 · 长枪突刺
    ZombieViking,   // 维京僵尸：重 · 慢 · 连斩
    DeathSlime,     // 死亡史莱姆：大软泥 · 很厚 · 慢
    Diabunny,       // 恶魔兔：精英 · 弹跳 · 快速咬击
}

/// <summary>单种魔物的定义（只读表，见 MonsterCatalog.Defs）。</summary>
public sealed class MonsterDef
{
    public MonsterKind Kind;
    public string Id;              // 素材目录 / 日志用 key
    public string Name;            // 中文名
    public string FramesPath;      // SpriteFrames 资源
    public bool Flying;
    public float BaseScale;        // 原画缩放（× WorldScale）
    public float CenterOffsetX;    // 源像素：画布中心 → 身体中心 x
    public float CenterOffsetY;    // 源像素：画布中心 → 身体中心 y
    public float FootOffsetY;      // 源像素：画布中心 → 脚底 y（地面怪）
    public float HoverHeight;      // 逻辑像素：飞行怪身体中心离地高度
    public float BobAmp;           // 逻辑像素：飞行上下浮动幅度
    public float BobSpeed;         // 弧度/秒
    public string MoveAnim;
    public string AttackAnim;      // "" = 不攻击（飞行怪不停下咬英雄）
    public string HurtAnim;
    public string DeathAnim;
    public float AttackDamage;     // 近战每口伤害（0 = 不攻击）
    public float AttackInterval;   // 每口间隔（秒）
    public float FirstAttackDelay; // 刚被挡住到第一口的前摇（秒）
    public float HpMul;
    public float SpeedMul;
    public int CoreDamage;         // 抵达基地线扣核心几点（Boss 5，其余 1）
    public float DeathTime;        // 死亡动画播多久后销毁
    public float XpMul;            // 击杀经验倍率
    public float Knockback;        // 基础击退（对重量 1 的英雄的击退像素）：命中时再按 攻击者重量 ÷ 英雄重量 折算
    public float Weight;           // 重量：作为分母参与击退折算（越重打退越远；同时供日后英雄击退怪物时做抗击退用）
    public bool Elite;
    public bool Boss;
}

public static class MonsterCatalog
{
    private const float WorldScale = BattleTuning.WorldScale;
    private const string FramesRoot = "res://Resources/Art/Characters/monster/";

    private static Dictionary<MonsterKind, MonsterDef> _defs;

    /// <summary>加载 Resources/Config/ArcaneMonsterConfig.json；缺失或全表无效时退回 BuildDefaults()。</summary>
    private static void EnsureLoaded()
    {
        _defs = new Dictionary<MonsterKind, MonsterDef>();
        List<ArcaneMonsterConfig> loaded = ConfigManager.GetAll<ArcaneMonsterConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                ArcaneMonsterConfig cfg = loaded[i];
                if (cfg == null || cfg.Key == null || cfg.Key == "")
                {
                    continue;
                }
                MonsterKind kind;
                if (!TryParseKind(cfg.Kind, out kind))
                {
                    TinyLog.Warn("Battle", "ArcaneMonsterConfig 行 " + cfg.Id + " 的 Kind 无效（" + cfg.Kind + "），跳过");
                    continue;
                }
                _defs[kind] = Map(cfg, kind);
            }
        }
        if (_defs.Count == 0)
        {
            BuildDefaults();
            TinyLog.Warn("Battle", "ArcaneMonsterConfig.json 不可用，怪种表退回内置默认（" + _defs.Count + " 种）");
            return;
        }
        TinyLog.Info("Battle", "怪种表已加载：" + _defs.Count + " 种（Resources/Config/ArcaneMonsterConfig.json）");
    }

    private static bool TryParseKind(string text, out MonsterKind kind)
    {
        if (text == "SlimeGreen") { kind = MonsterKind.SlimeGreen; return true; }
        if (text == "VoidGhost") { kind = MonsterKind.VoidGhost; return true; }
        if (text == "Skeleton") { kind = MonsterKind.Skeleton; return true; }
        if (text == "HeavyKnight") { kind = MonsterKind.HeavyKnight; return true; }
        if (text == "Wretchbjorn") { kind = MonsterKind.Wretchbjorn; return true; }
        if (text == "SlimeBlue") { kind = MonsterKind.SlimeBlue; return true; }
        if (text == "SlimePurple") { kind = MonsterKind.SlimePurple; return true; }
        if (text == "SlimeYellow") { kind = MonsterKind.SlimeYellow; return true; }
        if (text == "MushroomRed") { kind = MonsterKind.MushroomRed; return true; }
        if (text == "MushroomYellow") { kind = MonsterKind.MushroomYellow; return true; }
        if (text == "GoblinSpear") { kind = MonsterKind.GoblinSpear; return true; }
        if (text == "ZombieViking") { kind = MonsterKind.ZombieViking; return true; }
        if (text == "DeathSlime") { kind = MonsterKind.DeathSlime; return true; }
        if (text == "Diabunny") { kind = MonsterKind.Diabunny; return true; }
        kind = MonsterKind.SlimeGreen;
        return false;
    }

    private static MonsterDef Map(ArcaneMonsterConfig cfg, MonsterKind kind)
    {
        MonsterDef def = new MonsterDef();
        def.Kind = kind;
        def.Id = cfg.Key;
        def.Name = cfg.Name;
        def.FramesPath = FramesRoot + cfg.Key + "/" + cfg.Key + "_frames.tres";
        def.Flying = cfg.Flying;
        def.BaseScale = cfg.BaseScale;
        def.CenterOffsetX = cfg.CenterOffsetX;
        def.CenterOffsetY = cfg.CenterOffsetY;
        def.FootOffsetY = cfg.FootOffsetY;
        def.HoverHeight = cfg.HoverHeight;
        def.BobAmp = cfg.BobAmp;
        def.BobSpeed = cfg.BobSpeed;
        // 生成器跳过空单元格(如虚空幽灵 AttackAnim 留空)→ 反序列化为 null,这里统一补空串
        def.MoveAnim = cfg.MoveAnim ?? "walk";
        def.AttackAnim = cfg.AttackAnim ?? "";
        def.HurtAnim = cfg.HurtAnim ?? "hurt";
        def.DeathAnim = cfg.DeathAnim ?? "death";
        def.AttackDamage = cfg.AttackDamage;
        def.AttackInterval = cfg.AttackInterval;
        def.FirstAttackDelay = cfg.FirstAttackDelay;
        def.HpMul = cfg.HpMul;
        def.SpeedMul = cfg.SpeedMul;
        def.CoreDamage = cfg.CoreDamage;
        def.DeathTime = cfg.DeathTime;
        def.XpMul = cfg.XpMul;
        def.Knockback = cfg.Knockback;
        def.Weight = cfg.Weight;
        def.Elite = cfg.Elite;
        def.Boss = cfg.Boss;
        return def;
    }

    /// <summary>内置默认怪种表（配置文件不可用时的兜底）。</summary>
    private static void BuildDefaults()
    {
        _defs.Clear();

        Add(new MonsterDef
        {
            Kind = MonsterKind.SlimeGreen, Id = "slime_green", Name = "绿史莱姆",
            FramesPath = FramesRoot + "slime_green/slime_green_frames.tres", Flying = false,
            BaseScale = 1.2f, CenterOffsetX = 16f, CenterOffsetY = 0.5f, FootOffsetY = 9f,
            MoveAnim = "jump", AttackAnim = "attack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = BattleTuning.SlimeAttackDamage, AttackInterval = BattleTuning.SlimeAttackInterval,
            FirstAttackDelay = BattleTuning.SlimeFirstAttackDelay,
            HpMul = 1f, SpeedMul = 1f, CoreDamage = 1, DeathTime = 1.25f, XpMul = 1f, Knockback = 16f, Weight = 1.0f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.VoidGhost, Id = "void_ghost", Name = "虚空幽灵",
            FramesPath = FramesRoot + "void_ghost/void_ghost_frames.tres", Flying = true,
            BaseScale = 1.5f, CenterOffsetX = 0.5f, CenterOffsetY = 1.5f, FootOffsetY = 0f,
            HoverHeight = 120f, BobAmp = 6f, BobSpeed = 2.2f,
            MoveAnim = "walk", AttackAnim = "", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 0f, AttackInterval = 0f, FirstAttackDelay = 0f,
            HpMul = 0.70f, SpeedMul = 0.90f, CoreDamage = 1, DeathTime = 1.4f, XpMul = 0.85f, Knockback = 0f, Weight = 0.8f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.Skeleton, Id = "skeleton", Name = "幽灵骷髅",
            FramesPath = FramesRoot + "skeleton/skeleton_frames.tres", Flying = false,
            BaseScale = 1.45f, CenterOffsetX = 1.5f, CenterOffsetY = 0.5f, FootOffsetY = 8f,
            MoveAnim = "walk", AttackAnim = "atack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 6f, AttackInterval = 1.15f, FirstAttackDelay = 0.4f,
            HpMul = 1f, SpeedMul = 1.02f, CoreDamage = 1, DeathTime = 1.15f, XpMul = 1.05f, Knockback = 18f, Weight = 1.3f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.HeavyKnight, Id = "heavy_knight", Name = "重甲骑士",
            FramesPath = FramesRoot + "heavy_knight/heavy_knight_frames.tres", Flying = false,
            BaseScale = 1.15f, CenterOffsetX = 15.5f, CenterOffsetY = -5f, FootOffsetY = 8f,
            MoveAnim = "walk", AttackAnim = "atk", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 9f, AttackInterval = 1.25f, FirstAttackDelay = 0.45f,
            HpMul = 4.0f, SpeedMul = 0.72f, CoreDamage = 1, DeathTime = 1.2f, XpMul = 1.2f, Knockback = 22f, Weight = 3.0f, Elite = true,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.Wretchbjorn, Id = "wretchbjorn", Name = "雷特比约恩",
            FramesPath = FramesRoot + "wretchbjorn/wretchbjorn_frames.tres", Flying = false,
            BaseScale = 1.22f, CenterOffsetX = -3f, CenterOffsetY = -12.5f, FootOffsetY = 8f,
            MoveAnim = "walk", AttackAnim = "basic_attack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 14f, AttackInterval = 1.4f, FirstAttackDelay = 0.5f,
            HpMul = 16f, SpeedMul = 0.55f, CoreDamage = 5, DeathTime = 1.8f, XpMul = 2f, Knockback = 20f, Weight = 6.0f, Boss = true,
        });

        // —— 2026-12-23 新接入 9 种（素材在 Resources/Art/Characters/monster/<id>/，源 D:\Res\Characters，经 Tools/aseprite_manifest.json + aseprite_export.py 导出）——
        // 体型/锚点按各素材 idle 首帧 alpha 包围盒实测（CenterOffset / FootOffset），数值全部 [PLACEHOLDER · 待 autoplay 校准]
        // 2026-12-24：全部怪物源文件隐藏 shadows / shadow / reflection 图层重导（见 Tools/aseprite_overrides + manifest source_override），
        // 脚底锚点改为「身体」包围盒底边——原先把烘焙阴影/倒影也算进包围盒，导致怪物悬在阴影上方
        Add(new MonsterDef
        {
            Kind = MonsterKind.SlimeBlue, Id = "slime_blue", Name = "蓝史莱姆",
            FramesPath = FramesRoot + "slime_blue/slime_blue_frames.tres", Flying = false,
            BaseScale = 1.08f, CenterOffsetX = 16f, CenterOffsetY = 0f, FootOffsetY = 9f,
            MoveAnim = "jump", AttackAnim = "attack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 4f, AttackInterval = 0.95f, FirstAttackDelay = 0.35f,
            HpMul = 0.75f, SpeedMul = 1.25f, CoreDamage = 1, DeathTime = 1.15f, XpMul = 0.8f, Knockback = 10f, Weight = 0.8f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.SlimePurple, Id = "slime_purple", Name = "紫史莱姆",
            FramesPath = FramesRoot + "slime_purple/slime_purple_frames.tres", Flying = false,
            // 2026-12-24 重导：去掉源文件里可见的 reflection 倒影层 → 锚点回到与绿史莱姆同口径（FootOffsetY 9），
            // 体型按「大软泥 ≈80px 高」重定 BaseScale 1.55（原 0.78 是按含倒影的总高 80px 折算的）
            BaseScale = 1.55f, CenterOffsetX = 16f, CenterOffsetY = 0f, FootOffsetY = 9f,
            MoveAnim = "jump", AttackAnim = "attack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 6f, AttackInterval = 1.35f, FirstAttackDelay = 0.5f,
            HpMul = 1.35f, SpeedMul = 0.8f, CoreDamage = 1, DeathTime = 1.3f, XpMul = 1.1f, Knockback = 16f, Weight = 1.5f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.SlimeYellow, Id = "slime_yellow", Name = "黄史莱姆",
            FramesPath = FramesRoot + "slime_yellow/slime_yellow_frames.tres", Flying = false,
            // 2026-12-24 重导去倒影：锚点同绿史莱姆口径；体型按「中 ≈70px 高」重定 BaseScale 1.35（原 0.69）
            BaseScale = 1.35f, CenterOffsetX = 16f, CenterOffsetY = 0f, FootOffsetY = 9f,
            MoveAnim = "jump", AttackAnim = "attack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 5f, AttackInterval = 1.15f, FirstAttackDelay = 0.42f,
            HpMul = 1.05f, SpeedMul = 0.95f, CoreDamage = 1, DeathTime = 1.25f, XpMul = 1.0f, Knockback = 14f, Weight = 1.2f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.MushroomRed, Id = "mushroom_red", Name = "红蘑菇",
            FramesPath = FramesRoot + "mushroom_red/mushroom_red_frames.tres", Flying = false,
            BaseScale = 1.05f, CenterOffsetX = 0f, CenterOffsetY = 0.5f, FootOffsetY = 8f,
            MoveAnim = "walking", AttackAnim = "jumpscare", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 4f, AttackInterval = 0.95f, FirstAttackDelay = 0.35f,
            HpMul = 0.65f, SpeedMul = 1.15f, CoreDamage = 1, DeathTime = 1.0f, XpMul = 0.9f, Knockback = 10f, Weight = 0.7f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.MushroomYellow, Id = "mushroom_yellow", Name = "黄红蘑菇",
            FramesPath = FramesRoot + "mushroom_yellow/mushroom_yellow_frames.tres", Flying = false,
            BaseScale = 1.2f, CenterOffsetX = 0f, CenterOffsetY = 0.5f, FootOffsetY = 8f,
            MoveAnim = "walking", AttackAnim = "jumpscare", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 4f, AttackInterval = 1.1f, FirstAttackDelay = 0.4f,
            HpMul = 0.8f, SpeedMul = 1.0f, CoreDamage = 1, DeathTime = 1.05f, XpMul = 1.0f, Knockback = 10f, Weight = 0.85f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.GoblinSpear, Id = "goblin_spear", Name = "矛哥布林",
            FramesPath = FramesRoot + "goblin_spear/goblin_spear_frames.tres", Flying = false,
            BaseScale = 1.16f, CenterOffsetX = -4f, CenterOffsetY = 0f, FootOffsetY = 8f,
            MoveAnim = "slow_walk", AttackAnim = "atack_2", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 6f, AttackInterval = 1.05f, FirstAttackDelay = 0.35f,
            HpMul = 0.95f, SpeedMul = 1.1f, CoreDamage = 1, DeathTime = 1.05f, XpMul = 1.05f, Knockback = 14f, Weight = 1.0f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.ZombieViking, Id = "zombie_viking", Name = "维京僵尸",
            FramesPath = FramesRoot + "zombie_viking/zombie_viking_frames.tres", Flying = false,
            BaseScale = 1.55f, CenterOffsetX = -2.5f, CenterOffsetY = 0f, FootOffsetY = 8f,
            MoveAnim = "run", AttackAnim = "doble_atack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 7f, AttackInterval = 1.3f, FirstAttackDelay = 0.45f,
            HpMul = 1.2f, SpeedMul = 0.85f, CoreDamage = 1, DeathTime = 1.15f, XpMul = 1.1f, Knockback = 16f, Weight = 1.6f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.DeathSlime, Id = "death_slime", Name = "死亡史莱姆",
            FramesPath = FramesRoot + "death_slime/death_slime_frames.tres", Flying = false,
            BaseScale = 1.3f, CenterOffsetX = 0.5f, CenterOffsetY = -2f, FootOffsetY = 9f,
            MoveAnim = "jump", AttackAnim = "atack", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 7f, AttackInterval = 1.3f, FirstAttackDelay = 0.45f,
            HpMul = 1.45f, SpeedMul = 0.85f, CoreDamage = 1, DeathTime = 1.2f, XpMul = 1.15f, Knockback = 16f, Weight = 1.5f,
        });

        Add(new MonsterDef
        {
            Kind = MonsterKind.Diabunny, Id = "diabunny", Name = "恶魔兔",
            FramesPath = FramesRoot + "diabunny/diabunny_frames.tres", Flying = false,
            BaseScale = 0.82f, CenterOffsetX = 48f, CenterOffsetY = 2f, FootOffsetY = 24f,
            MoveAnim = "jump", AttackAnim = "atk", HurtAnim = "hurt", DeathAnim = "death",
            AttackDamage = 8f, AttackInterval = 1.25f, FirstAttackDelay = 0.45f,
            HpMul = 3.2f, SpeedMul = 0.78f, CoreDamage = 1, DeathTime = 1.0f, XpMul = 1.2f, Knockback = 18f, Weight = 2.4f, Elite = true,
        });
    }

    private static void Add(MonsterDef def)
    {
        _defs[def.Kind] = def;
    }

    public static MonsterDef Def(MonsterKind kind)
    {
        if (_defs == null)
        {
            EnsureLoaded();
        }
        MonsterDef def;
        if (_defs.TryGetValue(kind, out def))
        {
            return def;
        }
        return _defs[MonsterKind.SlimeGreen];
    }

    /// <summary>显示缩放：BaseScale × WorldScale。</summary>
    public static float DisplayScale(MonsterDef def)
    {
        return def.BaseScale * WorldScale;
    }

    /// <summary>
    /// 怪物头顶血条宽度（逻辑像素）：普通 52 / 精英（重甲骑士）68 / Boss 104。
    /// 血条宽只影响可读性；按体型档位给（英雄条 56 为参照）。
    /// </summary>
    public static float BarWidth(MonsterDef def)
    {
        if (def.Boss)
        {
            return 104f;
        }
        if (def.Elite)
        {
            return 68f;
        }
        return 52f;
    }

    /// <summary>
    /// 死亡动画过程的终态缩放倍率（1 = 不变）。
    /// 绿史莱姆的 death 帧是「摊平融化」：5 帧可见宽 65→79→122→151→191 逻辑像素，最后一帧约为活体（65~94）的 2.4 倍，
    /// 播完还停在最后一帧 0.4s，看起来像一具巨型尸体。整段按 1→0.45 线性收拢后，终态宽约 86px，与活体同宽。
    /// 其它怪死亡帧最大宽约活体 1.2~2 倍（骷髅骨堆 124）但既有观感正常，暂不动；数值 [PLACEHOLDER · 视觉微调]。
    /// </summary>
    public static float DeathEndScale(MonsterDef def)
    {
        switch (def.Kind)
        {
            case MonsterKind.SlimeGreen:
            case MonsterKind.SlimeBlue:
            case MonsterKind.SlimePurple:
            case MonsterKind.SlimeYellow:
                return 0.45f;   // 同类史莱姆 death 帧都会摊成约 2 倍宽
            case MonsterKind.MushroomRed:
            case MonsterKind.MushroomYellow:
                return 0.50f;   // 蘑菇 death 帧摊平宽约活体 2 倍
            case MonsterKind.Diabunny:
                return 0.55f;   // 暂无 death 素材：定格当前帧 + 收拢消散 [PLACEHOLDER]
        }
        return 1f;
    }

    /// <summary>
    /// 怪物头顶血条下沿的本地 y（相对节点原点：地面怪 = 脚底、飞行怪 = 地面基线）。
    /// 口径（2026-12-24 起统一）：取各素材 idle / 站立首帧 alpha 包围盒顶部（相对画布中心）→ 可见顶部 =（top − FootOffsetY）× 显示缩放，
    /// 血条下沿 = 可见顶部 − 8px；2026-12-24 全部怪物源文件隐藏 shadows / shadow / reflection 图层重导后按新 FootOffsetY 统一重算。
    /// 数值 [PLACEHOLDER · 视觉微调]：
    ///   绿史莱姆 -69（jump 顶 -61，跳起峰值 -112 时短暂越过条）/ 蓝史莱姆 -63 / 紫史莱姆 -87 / 黄史莱姆 -77 /
    ///   红蘑菇 -55 / 黄红蘑菇 -62 / 矛哥布林 -64 / 维京僵尸 -82 / 死亡史莱姆 -94 / 恶魔兔 -116 /
    ///   虚空幽灵 -156（悬空 120，绘制时另叠上下浮动）/ 幽灵骷髅 -73 / 重甲骑士 -98 / 雷特比约恩 -158。
    /// </summary>
    public static float BarBottomY(MonsterDef def)
    {
        switch (def.Kind)
        {
            case MonsterKind.SlimeGreen:
                return -69f;
            case MonsterKind.SlimeBlue:
                return -63f;
            case MonsterKind.SlimePurple:
                return -87f;
            case MonsterKind.SlimeYellow:
                return -77f;
            case MonsterKind.MushroomRed:
                return -55f;
            case MonsterKind.MushroomYellow:
                return -62f;
            case MonsterKind.GoblinSpear:
                return -64f;
            case MonsterKind.ZombieViking:
                return -82f;
            case MonsterKind.DeathSlime:
                return -94f;
            case MonsterKind.Diabunny:
                return -116f;
            case MonsterKind.VoidGhost:
                return -156f;
            case MonsterKind.Skeleton:
                return -73f;
            case MonsterKind.HeavyKnight:
                return -98f;
            case MonsterKind.Wretchbjorn:
                return -158f;
        }
        return -70f;
    }
}
