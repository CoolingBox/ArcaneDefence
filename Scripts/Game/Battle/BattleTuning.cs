// 文件：BattleTuning.cs
// 描述：战斗原型（最小版）的可调数值集中在这里，方便策划改数不翻逻辑代码。
//       所有数字都是起点值，待原型验证后迁到配置表 / 设计文档。

public static class BattleTuning
{
    // —— 舞台（逻辑坐标 960×540；背景贴图地平线烘焙在 320×180 的 y=136 ↔ 逻辑 408）——
    public const float Width = 960f;
    public const float Height = 540f;
    public const float GroundY = 410f;          // 脚底所在的地平线
    public const float CoreX = 72f;             // 基地（奥术核心）中心 x

    // —— 上阵英雄（默认最多 3 位；诅咒遗物「血契秘石」+1 → 4 位；站位槽：前 / 中 / 后，4 人时启用后援槽）——
    // 后排 = 原单人局灰须法师站位（150，保持单法师手感不变）；近战/前排英雄优先站前槽，后排英雄优先站后槽，槽被占则顺延。
    public const int MaxHeroes = 3;
    public const float HeroSlotBackX = 150f;
    public const float HeroSlotMidX = 205f;
    public const float HeroSlotFrontX = 260f;
    // 4 人阵型（2026-12-25 晚调松：42 → 50 间距）：只在 4 名英雄同时存活时启用，前→后 272 / 222 / 172 / 122（50 间距；
    // 3 人及以下仍用 260 / 205 / 150 的老站位，单法师 150 不变）
    public const float HeroSlotFront4X = 272f;
    public const float HeroSlotMid4X = 222f;
    public const float HeroSlotBack4X = 172f;
    public const float HeroSlotReserveX = 122f;
    public const int RecruitEveryWaves = 4;     // 每 4 波清场后招募三选一（第 4、8 波）

    // —— 诅咒遗物（2026-12-25；详见《奥术防线-三选一刷新与诅咒遗物-v0.1.md》）[PLACEHOLDER · 待试玩] ——
    public const float CurseRelicHpMul = 0.75f;  // 「血契秘石」诅咒①：全体英雄最大生命 ×0.75（-25%；已上场与之后招募的都吃）
    public const float CurseRelicDamageMul = 0.90f;  // 「血契秘石」诅咒②（2026-12-25 午后加）：全体英雄伤害 ×0.90（-10%；走 _damageMul，普攻与技能伤害一起缩）

    // —— 击退与自动站位（所有会近战的魔物命中英雄都附带击退；重量对抗击退；失衡后英雄自动走回阵型槽）[PLACEHOLDER · 待验证] ——
    // 实际击退距离 = 魔物基础击退（MonsterDef.Knockback）× 魔物重量（MonsterDef.Weight）÷ 英雄重量（HeroInfo.Weight）
    public const float HeroKnockbackSpeed = 520f;    // 被击退时的滑退速度（逻辑像素/秒）
    public const float HeroRepositionSpeed = 150f;   // 自动走回站位槽的速度（逻辑像素/秒）
    public const float HeroRepositionStopEps = 2f;   // 归位判定阈值（距槽位 ≤ 此值即到位）
    public const float HeroKnockStaggerTime = 0.35f; // 被击退后的失衡时间（秒）：不出手、不施法（仍可被咬）
    public const float HeroMinX = 112f;              // 被击退下限（CoreX 72 + 40，不越过核心）
    public const float HeroKnockbackMax = 105f;      // 实际击退距离上限（逻辑像素）
    public const float HeroKnockbackMin = 8f;        // 实际击退 < 此值视为重量完全扛住：不滑退、不打断、不失衡
    public const float KnockbackLogMin = 10f;        // 实际击退 ≥ 此值才打「击退：…」日志（避免普通怪海刷屏）

    // 战场世界倍率：角色统一身高是 28 逻辑像素（hero_visual.json 的基准，按「角色本体」去武器量出来的），
    // 战斗里所有角色（英雄、怪物）整体再乘 3 倍 → 英雄本体约 84px 高（屏高 15.5%），怪物约 61px。
    // 英雄大小只由这里一处控制：角色本体统一 28 × 本倍率；怪物用 SlimeBaseScale × 本倍率。
    public const float WorldScale = 3.0f;

    // —— 基地（奥术核心）——
    public const int CoreMaxHp = 10;            // 耐久（点数制）
    public const int CoreDamagePerLeak = 1;     // 史莱姆撞上基地扣几点
    public const float CoreHitDistance = 42f;   // 史莱姆身体中心走到 基地x + 此值 就撞基地（扣耐久并消失）
    public const float CoreFlashTime = 0.25f;   // 基地受击闪红时长
    public const float CoreVisualScale = 1.35f; // 基地绘制放大（原画水晶 62px 高 → 约 84px，与英雄本体齐高）

    // —— 英雄本体 / 重生 ——
    public const float HeroMaxHp = 70f;             // 灰须法师生命（脆皮法师）
    // 重生时间不设硬下限：每英雄基础值在 HeroCatalog.RespawnTime（30~40s），局外天赋的「重生减免」在此基础值上往下减。
    public const float HeroRespawnTime = 32f;       // 重生时间兜底值（秒）：英雄表里查不到时用
    public const float HeroRespawnInvincible = 1.2f; // 重生后无敌时间（秒）
    public const float HeroDeathHideTime = 0.8f;    // 阵亡动画播多久后藏起立绘
    public const float HeroHurtAnimTime = 0.25f;    // 受击动画播多久回待机

    // —— 护甲（固定减伤，减法公式）[PLACEHOLDER · 待验证] ——
    // 受击结算顺序：甲后伤害 = max(来袭 × ArmorMinDamageFloor, 来袭 − 护甲) → × 比例减伤（荆棘徽记/天赋）→ 护盾吸收 → 扣生命。
    // 护甲来源：槽 2 主词条 main_armor + 副词条 sub_armor（点数）；怪物单次伤害 5/6/9/14（夜晚狂暴 ×1.15），甲值域约 0~7。
    public const float ArmorMinDamageFloor = 0.25f; // 保底：单次至少承受来袭的 25%（护甲最多减 75%，防小怪免疫）

    // —— 灰须法师普攻（奥术飞弹）——
    public const float HeroAttackInterval = 0.85f;  // 两次出手间隔（秒）
    public const float HeroAttackDamage = 12f;      // 单发伤害（设计：1 级 3 下打死第 1 波史莱姆 → 血量 36）
    public const float DefaultAttackRange = 600f;   // 攻击距离兜底值（各英雄的普攻射程 / 近战攻击范围写在 HeroCatalog.HeroInfo.AttackRange）
    public const float BlockSlotSpacing = 30f;      // 多挡怪时卡位间距：第 k 个卡位 = 英雄x + GroundBlockDistance + k×此值（k = 0..BlockCount-1）
    public const float HeroCastDelay = 0.18f;       // 起手动画播多久后射出飞弹
    public const float HeroCastDuration = 0.45f;    // 出手动画占用的时长（到点回待机）
    public const float MissileSpeed = 700f;         // 飞弹速度（逻辑像素/秒）
    public const float MissileSpawnOffsetX = 60f;   // 飞弹出手点：站位向右（法杖顶端，WorldScale=3 下）
    public const float MissileSpawnOffsetY = 80f;   // 飞弹出手点：脚底向上（约法杖宝珠高度）

    // —— 英雄差异化普攻（N4，2026-12-24；每英雄形态 / 伤害 / 间隔见 ArcaneHeroConfig）[PLACEHOLDER · 待 autoplay 校准] ——
    public const float ArrowSpeed = 1150f;          // 穿透箭 / 齐射箭速度（比奥术弹快，看得出是物理箭矢）
    public const float WaveSpeed = 520f;            // 龙舞者剑气速度（地面直线穿透）
    public const float WaveSpawnOffsetY = 46f;      // 剑气出手高度（脚底向上）
    public const float ComboHitInterval = 0.08f;    // 近战连击（combo）每段间隔（秒）
    public const float ChainJumpRange = 150f;       // 连锁闪电每跳寻找下一目标的最大横向距离
    public const float HealFxDuration = 0.3f;       // 治疗弹命中友军时的圣光特效时长

    // —— 魔物通用（各怪素材 / 体型 / 动作 / 血量移速倍率见 MonsterCatalog.cs 的 MonsterDef 表）——
    public const float MonsterHurtTime = 0.35f;      // 受击动画播多久后继续行动
    public const float GroundBlockDistance = 104f;   // 地面怪身体中心到 英雄x + 此值 就被挡住（英雄本体宽 84、法杖伸到 +84 左右）
    public const float SlimeAttackDamage = 5f;       // 绿史莱姆每口伤害（MonsterCatalog 引用；其它怪写在各自 def）
    public const float SlimeAttackInterval = 1.1f;   // 绿史莱姆每口间隔（秒）
    public const float SlimeFirstAttackDelay = 0.45f; // 绿史莱姆刚停下到第一口的前摇

    // —— 昼夜循环（BattleSky 天空层；夜晚 = 狂暴模式：双方狂暴，天亮恢复常规）[PLACEHOLDER · 待 autoplay 校准] ——
    // 参考 KORRIDOR 的血 lust / 怪潮高压节奏：不是可选的独立难度，而是战斗中按昼夜相位进入的阶段。
    // 夜晚：怪物更快更凶、每次出怪额外带普通怪、出怪更密；英雄同步攻速更高、远程多发飞弹、近战多砍目标。
    public const float DayNightCycle = 160f;        // 一昼夜秒数：白天约 80s、夜晚约 80s（第 72~152s），黄昏/黎明各 16s 渐变
    public const float NightEnrageSpeedMul = 1.15f; // 夜晚狂暴基础档：魔物移速倍率（再叠 BerserkMonsterSpeedMul → 总 ×1.38）
    public const float NightEnrageDamageMul = 1.15f; // 夜晚狂暴基础档：魔物近战伤害倍率（每口 5 → 5.75）
    public const float NightSpawnIntervalMul = 0.80f; // 夜晚出怪间隔倍率（0.80 → 出怪快 25%）
    public const int NightExtraSpawnEvery = 2;        // 夜晚每 N 次出怪额外带 1 轮普通怪（2 = 隔一次带，额外约 50%）
    public const int NightExtraSpawns = 1;            // 该轮额外带几只普通怪（1；只从非精英 / 非 Boss 字符池取，不复制精英 / Boss）
    public const float BerserkMonsterSpeedMul = 1.20f; // 夜晚狂暴额外移速（叠在 ×1.15 上 → 总 ×1.38）
    public const float BerserkMonsterAttackIntervalMul = 0.82f; // 夜晚狂暴：怪物咬击间隔倍率（快约 22%）
    public const float BerserkHeroAttackIntervalMul = 0.82f;    // 夜晚狂暴：英雄出手间隔倍率（快约 22%）
    public const float BerserkHeroCastTimeMul = 0.85f;          // 夜晚狂暴：英雄出手前摇 / 施法占用时长倍率（同步加快，避免连发被前摇卡住）
    public const int BerserkHeroExtraShots = 1;                 // 夜晚狂暴：远程英雄每次普攻额外飞弹数（优先不同目标，目标不足补射主目标）
    public const float BerserkHeroExtraShotDamageMul = 0.50f;   // 夜晚狂暴：额外飞弹伤害倍率（主弹 1.0；压单目标爆发，保多目标割草）[PLACEHOLDER]
    public const int BerserkHeroExtraMeleeTargets = 1;          // 夜晚狂暴：近战英雄每次挥砍额外目标数

    // —— 局内商店（每 3 波清场后开放一次；买遗物 / 增强英雄 / 加固基地 / 回血）——
    public const int ShopEveryWaves = 3;            // 每清完这么多波进一次商店（第 3、6、9…波后）
    public const int EmberPerKill = 1;              // 每次击杀获得的余烬
    public const int EmberPerWaveClear = 1;         // 每清完一波额外获得的余烬
    public const int ShopRefreshCost = 2;           // 商店「刷新货单」花费余烬：重抽 4 张新货，可反复刷不设次数上限

    // —— 局内等级与经验（独立经验：击杀者 70%，其余在场存活英雄平分 30%；单英雄时击杀者拿 100%）——
    public const int HeroMaxLevel = 15;             // 局内等级上限
    public const int SkillChoiceEveryLevels = 3;    // 3 / 6 / 9 / 12 / 15 级各触发一次技能三选一
    public const float XpKillerShare = 0.70f;       // 击杀者份额（没有其他存活英雄时拿 100%）
    public const float XpOthersShare = 0.30f;       // 其余存活在场英雄平分份额
    public const float LevelDamagePerLevel = 0.08f; // 每级：伤害 +8%（乘算）
    public const float LevelHpPerLevel = 0.06f;     // 每级：最大生命 +6%（同步回复等量）
    public const float LevelRangePerLevel = 0.01f;  // 每级：普攻射程 +1%
    // 升到下一级所需经验：Lv.1→2 需 20，之后每级 +12（20 / 32 / 44 / … / 176）[PLACEHOLDER · 待验证]
    public static float XpToNext(int level)
    {
        return 20f + 12f * (level - 1);
    }
    // 单只怪基础经验 = 12 + 3 ×（波次序号-1），再 × MonsterDef.XpMul（与怪血量脱钩，便于单独调波次难度）
    public const float XpPerKillBase = 12f;
    public const float XpPerKillPerWave = 3f;

    // —— 技能数值 / 对空标签（SkillDef.CanHitAir）/ 前置等级：见 Resources/Config/ArcaneSkillConfig.json（SkillCatalog）——

    // —— 局外天赋（节点表见 Resources/Config/ArcaneTalentConfig.json → TalentCatalog；这里是点数规则）[PLACEHOLDER · 待验证] ——
    public const int GlobalTalentWaveDiv = 3;       // 全局点 = floor(到达波数 ÷ 此值)
    public const int GlobalTalentWaveMin = 3;       // 到达此波数起至少发 1 点
    public const int GlobalTalentPointCap = 12;     // 单局全局点上限
    public const int HeroTalentLevelDiv = 2;        // 英雄点 = floor(该英雄局内等级 ÷ 此值)
    public const int HeroTalentPointCap = 7;        // 单局每位英雄点数上限
    public const int TalentMaxLevelDefault = 3;     // 节点最高等级兜底（配置 MaxLevel 无效时用）
    public const float TalentSkillCdMinMul = 0.3f;  // 陨星冷却减免下限（全局天赋奥术精通最多减到 30%）

    // —— 装备（N3；词条/掉落表见 Resources/Config/ArcaneEquipConfig.json / ArcaneEquipDropConfig.json → EquipCatalog）[PLACEHOLDER · 待验证] ——
    public const int EquipWarehouseCap = 60;        // 装备仓库上限（全部装备件数，含已装备；满则新掉落自动分解成精华入账）
    public const int EquipSlotCount = 6;            // 每英雄 6 槽：0 武器 / 1 头盔 / 2 护甲 / 3 靴子 / 4 饰品 / 5 徽记（见 EquipCatalog.SlotCount）

    // —— 装备深化（2026-12-26）[PLACEHOLDER · 待验证] ——
    public const float CritBaseMultiplier = 1.5f;   // 暴击基础伤害倍率：150% + 装备「暴击伤害」加成
    public const float LegendChainChance = 0.20f;   // 传说特效「雷罚」：普攻命中时触发概率
    public const float LegendChainRadius = 120f;    // 雷罚范围（以目标 x 为中心，左右各 120）
    public const float LegendChainDamageMul = 0.35f; // 雷罚伤害 = 本次命中伤害 × 此值（再乘技能增幅）
    public const float LegendSiphonHealPct = 0.04f; // 传说特效「嗜血」：击杀时回复自身最大生命的比例

    // —— 波次（10 波原型；波次表在 Resources/Config/ArcaneWaveConfig.json，见 WaveConfig.cs 的 WaveTable）——
    // 每波：Spawns 出怪顺序字符串（S 绿史莱姆 / G 虚空幽灵 / K 幽灵骷髅 / H 重甲骑士(精英) / B 雷特比约恩(Boss)）、
    //       Interval 出怪间隔、Hp 当波基准血量、Speed 当波基准移速；各怪再乘 MonsterDef.HpMul / SpeedMul。
    public const float FirstWaveDelay = 0.8f;       // 进场后多久出第一波
    public const float WaveBreak = 2.0f;            // 清完一波后的休整
}
