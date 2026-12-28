// 文件：BattleScene.cs
// 描述：最小战斗场景（战斗原型）——《奥术防线》开局进入的战场。
//       布局（960×540 逻辑坐标，世界节点挂在离屏画布最底层，UI 永远盖在上面）：
//         · 基地 ArcaneCore 在左侧 CoreX=72：水晶 + 石座 + 法阵，耐久 CoreMaxHp=10，魔物撞上扣 CoreDamagePerLeak；
//         · 英雄 HeroUnit（脚底 GroundY=410）默认最多 3 位上阵，三个站位槽：后排 150 / 中排 205 / 前排 260；
//           诅咒遗物「血契秘石」（2026-12-25）上阵上限 +1 → 4 位，4 人同时存活时启用第 4 槽「后援」（4 槽 272/222/172/122，3 人及以下仍 260/205/150）；
//           自动站位 ArrangeHeroes（招募 / 阵亡 / 重生时全队重排：按 HeroInfo.Line 分前线/后排、同线内按配置顺序；前沿从前槽起占、后排从后槽起占，
//           存活英雄自己走位归槽）——首发灰须法师单人居后槽 150（与原站位一致）。
//           被重甲骑士（36px）/ Boss 雷特比约恩（80px）命中会向左滑退 + 失衡 0.35s，随后自动走回自己的槽位（下限 HeroMinX=112）。
//           每位英雄自动朝右打射程内最靠左的怪，被近身的史莱姆咬会掉血，阵亡后原地倒计时重生（数值见 BattleTuning）；
//         · 魔物 Monster 从右侧 x=1020 来，分两类：地面绿史莱姆（被活英雄挡住就停下咬英雄，没人挡就走到基地撞耐久；
//           多个英雄时取最靠右的存活英雄先挡），飞行虚空幽灵（走空中航线直飞核心，不被阻挡）。对空规则：近战攻击/近战技能不能对空，远程攻击/远程技能能对空，
//           标签挂在攻击/技能上（近战英雄日后拿到的远程技能同样能打飞行怪）——索敌统一走 FindTargetFor(hero, canHitAir)。
//       天空层 BattleSky 负责背景 + 三层视差云 + 日月交替；入夜（约第 72~152s）魔物狂暴：移速 ×1.15、伤害 ×1.15。
//       10 波原型（波次表 Resources/Config/ArcaneWaveConfig.json → WaveTable；第 5 / 9 波带精英重甲骑士、第 10 波 Boss 雷特比约恩）；
//       击杀/清波攒「余烬」，每 3 波清场后弹出 BattleShop（暂停波次，关店后休整进下一波），
//       每 4 波（第 4 / 8 波）清场后弹出 BattleRecruit 招募三选一（只从已解锁且未上阵的英雄里抽，最多 _maxHeroes 人；无候选自动跳过）；
//       三选一刷新（2026-12-25）：全局天赋「命运重骰」每级 +1 次/局，招募 / 技能三选一共用次数，右下「刷新」重抽候选；
//       诅咒遗物「血契秘石」（Hooks 触发器结算）：买下后上阵上限 +1、全体英雄最大生命 -25% 且伤害 -10%、后招英雄同吃、关店立刻额外三选一招募（每局限 1 件）；
//       局内成长：击杀魔物给英雄独立经验（击杀者 70%，其余存活在场英雄平分 30%）；升级 伤害+8% / 生命+6% / 射程+1%，
//       3/6/9/12/15 级弹出 BattleSkillChoice 技能三选一（弹出入队、依次处理，选中即暂停、选完恢复）；
//       技能 / 遗物 / 传说装备效果统一走 Hooks 触发器（Hooks/HookCatalog 定义 + BattleScene.Hooks.cs 动作）：
//       本类只在时机点派发钩子（普攻命中 → HeroAttackHit、击杀 → MonsterKilled、核心受击 → MonsterReachedCore 等），不再按 Effect / id 写结算分支。
//       装备（N3）：每波清场后按波次串判来源掷掉落（普通 20% / 精英必掉保底精良 / Boss 必掉保底稀有，ilvl=波数）→ EquipCatalog.TryDrop
//       入仓库并立刻存盘；装备加成由各英雄在 Setup / 换装后经 EquipOf → RefreshEquipment 读取（HeroUnit 动态生效）。
//       守完全部或基地被攻破 → 结算浮层 BattleResult（写 ProgressData：历史最高波数 / 已完成局数、新解锁英雄、再来一局）；
//       Esc 在商店里只关店、招募/技能三选一里不关（必须选），平时回主菜单。
//       本类只做编排：波次、找目标/找阻挡、飞弹生成、HUD、结束判定；单位自身行为在 HeroUnit/Monster/ArcaneCore。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class BattleScene : Node2D
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;

    private string _heroId = "";
    private readonly List<HeroUnit> _heroes = new List<HeroUnit>();
    private ArcaneCore _core;
    private readonly List<Monster> _monsters = new List<Monster>();   // 场上能被打的（播死亡动画中的已移出）

    // —— 波次状态 ——
    private int _waveIndex;              // 0 起：未开始/进行中都是当前波序号
    private bool _waveActive;
    private readonly Queue<MonsterKind> _spawnQueue = new Queue<MonsterKind>();   // 本波待出的怪（按波次表 Spawns 顺序）
    private List<ArcaneWaveConfig> _waves;              // 波次表（WaveTable.Waves，Config 读不到时用内置默认）
    private int _spawnRemaining;
    private float _spawnTimer;
    private float _breakTimer;
    private string _nightExtraPool = "";   // 夜晚狂暴模式：本波可额外刷出的普通怪字符池
    private int _nightExtraCursor;
    private int _nightSpawnCounter;        // 本波已出怪序号（夜晚每 NightExtraSpawnEvery 次额外带怪）
    private bool _finished;
    private int _reachedWave;           // 本局到达过的最高波数（1 起；开波即记，结算写 ProgressData.MaxWaveReached）

    // —— 统计 ——
    private int _kills;
    private int _leaks;

    // —— 局内经济 / 商店 ——
    private int _embers;                              // 余烬：击杀 + EmberPerKill、清波 + EmberPerWaveClear、遗物加成
    private bool _shopOpen;
    private BattleShop _shop;
    private bool _recruitOpen;
    private BattleRecruit _recruit;
    private readonly HashSet<string> _ownedHeroIds = new HashSet<string>();   // 本局已上阵英雄（招募候选要排除）
    private bool _skillOpen;
    private BattleSkillChoice _skillChoice;
    private readonly Queue<PendingSkillPick> _skillQueue = new Queue<PendingSkillPick>();
    private bool _autoShop;                          // 调试参数 --auto-shop（或 --autoplay）：商店自动买货并关店
    private bool _autoRecruit;                       // 调试参数 --auto-recruit（或 --autoplay）：招募自动选第一位
    private bool _autoSkill;                         // 调试参数 --auto-skill（或 --autoplay）：技能三选一自动选第一个
    private int _rerollsMax;                          // 本局三选一刷新次数上限（Setup 读全局天赋「命运重骰」g_reroll；0 = 未解锁）
    private int _rerollsLeft;                         // 剩余三选一刷新次数（招募 / 技能三选一共用；2026-12-25）
    private int _maxHeroes = BattleTuning.MaxHeroes;  // 本局上阵上限（默认 3；诅咒遗物「血契秘石」+1 → 4，每局限 1 件）
    private bool _curseRelicOwned;                    // 本局已拿诅咒遗物（每局限 1 件；之后不再出货）
    private bool _curseRecruitPending;                // 买了诅咒遗物后：离开商店立刻弹一次额外招募三选一

    // —— 局外天赋 ——（全局页在本类生效；英雄页由 HeroUnit.Setup 调 HeroTalentValue 读取）
    private ProgressData _meta;                      // 开局读一次 ProgressData：天赋数值查询用；结算时重新 Load 后写回
    private int _leakWardLeft;                       // 全局天赋「漏怪护盾」本局剩余豁免次数
    private int _talentCoreBonus;                    // 全局天赋「核心加固」开局加的耐久上限

    // —— 装备（N3）——
    private readonly Dictionary<string, EquipBonuses> _equipCache = new Dictionary<string, EquipBonuses>();   // heroId → 3 槽装备加成合计
    private EquipmentView _equipView;                // 局内装备浮层（商店暂停时打开；挂在 BattleScene 最上层）
    private int _dropsThisRun;                       // 本局掉落并入库的装备件数（结算显示）
    private RunDifficultyInfo _difficulty;           // 本局难度（Setup 时从 RunLauncher.Difficulty 取；只改怪物最大生命）

    /// <summary>待处理的技能三选一（多英雄同时升级时排队依次弹）。</summary>
    private sealed class PendingSkillPick
    {
        public HeroUnit Hero;
        public int Level;
    }
    /// <summary>本局已购入的遗物 id（遗物整局唯一，商店不会再出）。</summary>
    public readonly HashSet<string> OwnedRelics = new HashSet<string>();

    // —— 天空 / 昼夜 ——
    private BattleSky _sky;
    private bool _night;
    private Label _timeLabel;
    private TextureRect _timeIcon;

    // —— HUD ——
    private Control _hudRoot;
    private Label _waveLabel;
    private Label _coreLabel;
    private ProgressBar _coreBar;
    private Label _statLabel;
    private Label _hintLabel;
    private BattleResult _result;
    private Node2D _fxRoot;
    private bool _fxShowcase;
    private float _fxShowcaseTimer;
    private int _fxShowcaseStep;

    /// <summary>战斗是否已结束（结算浮层已出：单位停手，等玩家再来一局或回主菜单）。</summary>
    public bool Finished
    {
        get { return _finished; }
    }

    /// <summary>战斗是否冻结（商店 / 招募 / 技能三选一 / 已结束）：怪物、英雄、飞弹每帧读取，冻结后全部停手。</summary>
    public bool Paused
    {
        get { return _finished || _shopOpen || _recruitOpen || _skillOpen; }
    }

    public ArcaneCore Core
    {
        get { return _core; }
    }

    /// <summary>当前在场英雄（最多 MaxHeroes 位；商店的「增强英雄 / 回复」与遗物加成作用于全体）。</summary>
    public List<HeroUnit> Heroes
    {
        get { return _heroes; }
    }

    public int Embers
    {
        get { return _embers; }
    }

    /// <summary>当前是否夜晚（魔物狂暴判定；Monster 每帧读取）。</summary>
    public bool IsNight
    {
        get
        {
            if (_sky != null)
            {
                return _sky.IsNight;
            }
            return false;
        }
    }

    /// <summary>是否处于狂暴模式：就是夜晚（双方狂暴：怪物更多更快、英雄更快多弹 / 多目标；天亮恢复常规）。</summary>
    public bool IsBerserk
    {
        get { return IsNight; }
    }

    /// <summary>怪物是否处于狂暴档（= 夜晚）。</summary>
    public bool IsMonsterEnraged
    {
        get { return IsNight; }
    }

    /// <summary>商店购买：扣余烬；不够返回 false。</summary>
    public bool SpendEmbers(int amount)
    {
        if (amount < 0 || _embers < amount)
        {
            return false;
        }
        _embers -= amount;
        UpdateHud();
        return true;
    }

    /// <summary>全局天赋当前数值（key × 已投入等级 × ValuePerLevel；未学为 0）。</summary>
    public float GlobalTalentValue(string key)
    {
        if (_meta == null)
        {
            _meta = SaveManager.Load<ProgressData>();
        }
        return TalentCatalog.Value(_meta, key);
    }

    /// <summary>某英雄天赋页的当前数值（key × 等级 × ValuePerLevel；未学为 0）。</summary>
    public float HeroTalentValue(string heroId, string key)
    {
        if (_meta == null)
        {
            _meta = SaveManager.Load<ProgressData>();
        }
        return TalentCatalog.Value(_meta, key, heroId);
    }

    /// <summary>商店「刷新货单」当前费用：基础 ShopRefreshCost − 全局天赋「议价筹码」，最低 1。</summary>
    public int RefreshCost
    {
        get { return Mathf.Max(1, BattleTuning.ShopRefreshCost - (int)GlobalTalentValue("g_shop_refresh")); }
    }

    // ============================ 三选一刷新（2026-12-25） ============================

    /// <summary>本局三选一刷新次数上限（全局天赋「命运重骰」g_reroll：0 级 = 未解锁，每级 +1 次/局，最多 3）。</summary>
    public int RerollTalentLevel
    {
        get { return _rerollsMax; }
    }

    /// <summary>本局三选一剩余刷新次数（招募三选一 / 技能三选一共用同一池）。</summary>
    public int RerollsLeft
    {
        get { return _rerollsLeft; }
    }

    /// <summary>三选一「刷新」：还有次数就扣 1 次并返回 true（调用方随后重抽候选并重建卡片）。</summary>
    public bool ConsumeReroll()
    {
        if (_rerollsLeft <= 0)
        {
            return false;
        }
        _rerollsLeft--;
        TinyLog.Info("Battle", "三选一刷新：消耗 1 次，剩余 " + _rerollsLeft + " / " + _rerollsMax + " 次");
        return true;
    }

    /// <summary>招募三选一刷新重抽：只从「已解锁且未上阵」里重新抽至多 3 位（可能与刚看到的有重叠）。</summary>
    public List<HeroInfo> RollRecruitAgain()
    {
        ProgressData progress = SaveManager.Load<ProgressData>();
        return HeroCatalog.RollRecruitCandidates(progress, _ownedHeroIds, 3);
    }

    /// <summary>招募候选池是否还有换得出新面孔的余量（候选池大小 &gt; 当前候选数）；没有时刷新按钮置灰。</summary>
    public bool CanRerollRecruit(int currentCount)
    {
        ProgressData progress = SaveManager.Load<ProgressData>();
        return HeroCatalog.RollRecruitCandidates(progress, _ownedHeroIds, 99).Count > currentCount;
    }

    /// <summary>技能三选一刷新重抽：同英雄同等级的可抽池重新洗牌取至多 3 个。</summary>
    public List<SkillDef> RollSkillAgain(HeroUnit hero, int level)
    {
        if (hero == null || !IsInstanceValid(hero))
        {
            return new List<SkillDef>();
        }
        return SkillCatalog.RollOffers(hero.Skills, level, 3, hero.HeroId);
    }

    /// <summary>技能候选池是否比当前候选多（多了才换得到新东西）；没有时刷新按钮置灰。</summary>
    public bool CanRerollSkill(HeroUnit hero, int level, int currentCount)
    {
        if (hero == null || !IsInstanceValid(hero))
        {
            return false;
        }
        return SkillCatalog.AvailablePool(hero.Skills, level, hero.HeroId).Count > currentCount;
    }

    // ============================ 诅咒遗物（2026-12-25） ============================

    /// <summary>本局上阵英雄上限（默认 3；拿过诅咒遗物「血契秘石」→ 4）。</summary>
    public int MaxHeroesNow
    {
        get { return _maxHeroes; }
    }

    /// <summary>本局是否已拿诅咒遗物（每局限 1 件；商店不再出诅咒遗物）。</summary>
    public bool CurseRelicOwned
    {
        get { return _curseRelicOwned; }
    }

    /// <summary>商店是否该把诅咒遗物放进遗物池：还没拿过 + 场上没结束 + 还有「已解锁未上阵」的英雄可招募（否则买了也招不到人）。</summary>
    public bool CanOfferCurseRelic()
    {
        if (_curseRelicOwned || _finished)
        {
            return false;
        }
        ProgressData progress = SaveManager.Load<ProgressData>();
        return HeroCatalog.RollRecruitCandidates(progress, _ownedHeroIds, 1).Count > 0;
    }

    // 注：血契秘石的购买效果（上阵上限 +1 / 全体生命 ×0.75 伤害 ×0.90 / 离店额外三选一 / 后招英雄同吃诅咒）
    //     已迁到 Hooks 触发器：HookCatalog.ForShopItem("curse_bloodpact") → BattleScene.Hooks.cs 的动作实现。

    /// <summary>某英雄当前穿戴的 6 件装备加成合计（首次查询时从 _meta 汇总并缓存；换装后 ReloadMetaAndApplyEquipment 清缓存）。</summary>
    public EquipBonuses EquipOf(string heroId)
    {
        if (_meta == null)
        {
            _meta = SaveManager.Load<ProgressData>();
        }
        EquipBonuses bonuses;
        if (_equipCache.TryGetValue(heroId, out bonuses))
        {
            return bonuses;
        }
        bonuses = EquipCatalog.TotalBonuses(_meta, heroId);
        _equipCache[heroId] = bonuses;
        return bonuses;
    }

    /// <summary>局内换装 / 关闭装备浮层后：重读存档、清装备缓存、让在场英雄刷新装备加成（最大生命按差值调、其余动态生效）。</summary>
    public void ReloadMetaAndApplyEquipment()
    {
        _meta = SaveManager.Load<ProgressData>();
        if (_meta != null)
        {
            _meta.EnsureTalentFields();
            _meta.EnsureEquipFields();
        }
        _equipCache.Clear();
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i] != null && IsInstanceValid(_heroes[i]))
            {
                _heroes[i].RefreshEquipment();
            }
        }
        TinyLog.Info("Battle", "装备刷新：重读进度并刷新 " + _heroes.Count + " 位在场英雄的装备加成");
    }

    /// <summary>局内装备浮层（商店暂停时由 BattleShop「装备」按钮调用）：挂在 BattleScene 最上层，Esc / 返回关闭后刷新英雄装备。</summary>
    public void OpenEquipmentOverlay()
    {
        if (_equipView != null && IsInstanceValid(_equipView))
        {
            return;
        }
        _equipView = new EquipmentView();
        _equipView.ZIndex = 20;
        AddChild(_equipView);
        string heroId = "";
        if (_heroes.Count > 0 && _heroes[0] != null)
        {
            heroId = _heroes[0].HeroId;
        }
        _equipView.Setup(SaveManager.Load<ProgressData>(), true, heroId, OnEquipmentOverlayClosed, EquipCatalog.SellPrice, OnEquipSold);
    }

    private void OnEquipmentOverlayClosed()
    {
        if (_equipView != null && IsInstanceValid(_equipView))
        {
            _equipView.QueueFree();
        }
        _equipView = null;
        ReloadMetaAndApplyEquipment();
    }

    /// <summary>局内装备浮层里出售装备后：余烬入账 + 立即刷新 HUD 与商店界面（装备移除 / 存盘由 EquipmentView 完成）。</summary>
    private void OnEquipSold(EquipItem item, int price)
    {
        _embers += price;
        RefreshHud();
        if (_shop != null && IsInstanceValid(_shop))
        {
            _shop.OnEmbersChanged();
        }
        TinyLog.Info("Battle", "出售装备：" + (item != null ? item.Name + " L" + item.Ilvl : "?") + " → +" + price + " 余烬（当前 " + _embers + "）");
    }

    /// <summary>商店改完属性后让 HUD 立即同步（核心上限、余烬等）。</summary>
    public void RefreshHud()
    {
        UpdateHud();
    }

    /// <summary>由 RunLauncher 在把本节点挂进离屏画布之后调用。</summary>
    public void Setup(string heroId)
    {
        InitHooks();
        _heroId = heroId;
        _waves = WaveTable.Waves;
        _difficulty = RunLauncher.Difficulty;
        if (_difficulty == null)
        {
            _difficulty = RunDifficultyCatalog.Normal;
        }
        _breakTimer = BattleTuning.FirstWaveDelay;
        // 调试参数 --wave=N：直接从第 N 波开打（截图 / 验证精英与 Boss 用）
        string waveArg = UserArgValue("--wave=");
        if (waveArg != "")
        {
            int startWave = 1;
            if (int.TryParse(waveArg, out startWave) && startWave >= 1 && startWave <= _waves.Count)
            {
                _waveIndex = startWave - 1;
                TinyLog.Info("Battle", "调试 --wave=" + startWave + "：从第 " + startWave + " 波开始");
            }
        }
        bool autoAll = HasUserArg("--autoplay");
        _autoShop = autoAll || HasUserArg("--auto-shop");
        _autoRecruit = autoAll || HasUserArg("--auto-recruit");
        _autoSkill = autoAll || HasUserArg("--auto-skill");
        // 局外天赋：开局读一次存档，把「开局前生效」的全局天赋落到位（核心上限 / 漏怪豁免次数 / 开局余烬）
        _meta = SaveManager.Load<ProgressData>();
        _talentCoreBonus = (int)TalentCatalog.Value(_meta, "g_core_hp");
        _leakWardLeft = (int)TalentCatalog.Value(_meta, "g_leak_ward");
        int startEmber = (int)TalentCatalog.Value(_meta, "g_start_ember");
        if (startEmber > 0)
        {
            _embers += startEmber;
        }
        // 全局天赋「命运重骰」（g_reroll）：每级 +1 次/局 三选一刷新（招募 / 技能共用；0 级 = 未解锁）
        _rerollsMax = (int)Mathf.Round(TalentCatalog.Value(_meta, "g_reroll"));
        _rerollsLeft = _rerollsMax;
        if (_talentCoreBonus > 0 || _leakWardLeft > 0 || startEmber > 0 || _rerollsMax > 0)
        {
            TinyLog.Info("Battle", "全局天赋生效：核心上限 +" + _talentCoreBonus + " / 漏怪豁免 " + _leakWardLeft + " 次 / 开局余烬 +"
                + startEmber + " / 经验 +" + TalentCatalog.Value(_meta, "g_xp_boost").ToString("0%")
                + " / 清波余烬 +" + (int)TalentCatalog.Value(_meta, "g_ember_wave")
                + " / 刷新费 -" + (int)TalentCatalog.Value(_meta, "g_shop_refresh")
                + " / 回复 +" + TalentCatalog.Value(_meta, "g_heal_boost").ToString("0%")
                + " / 陨星冷却 -" + TalentCatalog.Value(_meta, "g_skill_cd").ToString("0%")
                + " / 三选一刷新 " + _rerollsMax + " 次");
        }

        BuildStage();
        if (HasUserArg("--night") && _sky != null)
        {
            _sky.SetPhase(0.55f);
            TinyLog.Info("Battle", "调试 --night：天空从夜晚相位 0.55 开始（用于验证夜晚狂暴模式）");
        }
        SpawnCore();
        SpawnHero(heroId);
        BuildHud();
        UpdateHud();
        float respawn = BattleTuning.HeroRespawnTime;
        if (_heroes.Count > 0)
        {
            respawn = _heroes[0].RespawnTime;
        }
        string attackText = "近战（普攻不可对空）";
        if (_heroes.Count > 0 && _heroes[0].BasicAttackCanHitAir)
        {
            attackText = "远程（普攻可对空）";
        }
        string attackDetail = "";
        float heroHp = BattleTuning.HeroMaxHp;
        if (_heroes.Count > 0)
        {
            HeroUnit first = _heroes[0];
            attackDetail = "（距离 " + first.AttackRange.ToString("0") + " / 伤害人数 " + first.AttackMaxTargets + " / 阻挡 " + first.BlockCount + "）";
            heroHp = first.MaxHp;
        }
        int coreStartMax = BattleTuning.CoreMaxHp;
        if (_core != null)
        {
            coreStartMax = _core.MaxHp;
        }
        TinyLog.Info("Battle", "进入战斗：首发 " + heroId + "，共 " + _waves.Count + " 波；英雄 "
            + heroHp.ToString("0.#") + " 血 / 阵亡 " + respawn.ToString("0.#") + " 秒重生；普攻 " + attackText + attackDetail
            + "；基地耐久 " + coreStartMax + "；初始余烬 " + _embers
            + "；难度 " + _difficulty.Name + " · 怪物血量 x" + _difficulty.MonsterHpMul.ToString("0.00")
            + " · 血条 " + (SettingManager.Data.ShowMonsterHp ? "显示" : "隐藏"));

        // 战斗 BGM：白昼 battle_theme；入夜（狂暴模式）切 battle_enrage_theme
        AudioManager.CrossfadeBGM("battle_theme", 0.8f);

        // Hooks：战斗开始钩子（首发英雄已上阵、装备与初始属性已就位）
        HookContext startCtx = new HookContext();
        _hooks.Emit(HookEvent.BattleStart, startCtx);
    }

    // ============================ 搭场景 ============================

    /// <summary>天空层：战场背景 + 三层视差云 + 日月交替 + 星空（BattleSky），垫在战场最底层。</summary>
    private void BuildStage()
    {
        _sky = new BattleSky();
        _sky.Name = "Sky";
        AddChild(_sky);
        _sky.Setup();

        // 全部战斗特效（弹道/技能环/火花/跳字/闪电）统一放在 ZIndex=5 层：
        // 盖在 ZIndex=0 的单位之上，又压在 ZIndex=20 的弹窗与 ZIndex=30 的 HUD 之下
        _fxRoot = new Node2D();
        _fxRoot.Name = "FxRoot";
        _fxRoot.ZIndex = 5;
        AddChild(_fxRoot);
        _fxShowcase = HasUserArg("--fx-showcase");
    }

    private void SpawnCore()
    {
        _core = new ArcaneCore();
        _core.Position = new Vector2(BattleTuning.CoreX, BattleTuning.GroundY);
        _core.Scale = new Vector2(BattleTuning.CoreVisualScale, BattleTuning.CoreVisualScale);
        AddChild(_core);
        _core.Setup();
        if (_talentCoreBonus > 0)
        {
            _core.AddMaxHp(_talentCoreBonus, _talentCoreBonus);
        }
    }

    private void SpawnHero(string heroId)
    {
        HeroUnit hero = new HeroUnit();
        AddChild(hero);
        hero.Setup(this, heroId, new Vector2(BattleTuning.HeroSlotBackX, BattleTuning.GroundY));
        _heroes.Add(hero);
        _ownedHeroIds.Add(heroId);
        // Hooks：英雄上阵（招到新英雄后，血契的「后招英雄同吃诅咒」等 HeroJoined 触发器在这里生效）
        HookContext joinCtx = new HookContext();
        joinCtx.Hero = hero;
        _hooks.Emit(HookEvent.HeroJoined, joinCtx);
        // 上阵后整队按定位重新分槽：新英雄直接落到自己的槽，已在场的老英雄自动走位
        ArrangeHeroes();
        hero.SnapToHome();
    }

    /// <summary>
    /// 自动站位调整（2026-12-26 改：按配置「站位线 Line」区分前线 / 后排，同线内按配置顺序排）：
    ///   · 前线（Line=front：盾卫 / 圣斧 / 剑舞者 / 魔剑士 / 狂斧卫 / 龙舞者）从最前槽（slot 0）往后填，更早接触怪物；
    ///   · 后排（Line=back：灰须法师 / 游侠 / 冰霜女王 / 长弓 / 蓝闪魔女 / 圣职）从最后槽（slot slots-1）往前填；
    ///   · 同线内按配置顺序（HeroInfo.UnlockOrder = Excel 行序，`_heroes` 顺序不参与）：前线靠前者站更靠前，后排靠前者站更靠后；
    ///   · 只写各英雄 HomeX，由英雄自己走位（HeroRepositionSpeed）；阵亡英雄不占槽（存活者按规则补位 / 后撤），
    ///     重生时按全队重排归位（重生者瞬落）；被击退不重排（滑退后走回自己的槽）。
    /// 触发：招募上阵 / 阵亡 / 重生。
    /// </summary>
    public void ArrangeHeroes()
    {
        int slots = SlotCount();
        List<HeroUnit> front = new List<HeroUnit>();
        List<HeroUnit> back = new List<HeroUnit>();
        for (int i = 0; i < _heroes.Count; i++)
        {
            HeroUnit h = _heroes[i];
            if (h == null || !IsInstanceValid(h) || !h.IsAlive)
            {
                continue;
            }
            if (h.IsFrontLine)
            {
                front.Add(h);
            }
            else
            {
                back.Add(h);
            }
        }
        SortByConfigOrder(front);
        SortByConfigOrder(back);

        bool[] used = new bool[slots];
        // 前线：从最前槽 0 往后填
        for (int i = 0; i < front.Count; i++)
        {
            int slot = 0;
            while (slot < slots && used[slot])
            {
                slot++;
            }
            if (slot >= slots)
            {
                slot = slots - 1;
            }
            used[slot] = true;
            PlaceAt(front[i], slot, slots);
        }
        // 后排：从最后槽 slots-1 往前填
        for (int i = 0; i < back.Count; i++)
        {
            int slot = slots - 1;
            while (slot >= 0 && used[slot])
            {
                slot--;
            }
            if (slot < 0)
            {
                slot = 0;
            }
            used[slot] = true;
            PlaceAt(back[i], slot, slots);
        }
    }

    /// <summary>同线内按配置顺序升序（插入排序；配置顺序相同保持 _heroes 入队顺序，稳定）。</summary>
    private static void SortByConfigOrder(List<HeroUnit> list)
    {
        for (int i = 1; i < list.Count; i++)
        {
            HeroUnit cur = list[i];
            int j = i - 1;
            while (j >= 0 && list[j].ConfigOrder > cur.ConfigOrder)
            {
                list[j + 1] = list[j];
                j--;
            }
            list[j + 1] = cur;
        }
    }

    /// <summary>把英雄写进指定站位槽（HomeX），换槽时打日志。</summary>
    private void PlaceAt(HeroUnit h, int slot, int slots)
    {
        float x = SlotX(slot, slots);
        if (Mathf.Abs(h.HomeX - x) > 0.5f)
        {
            TinyLog.Info("Battle", "自动站位：" + h.HeroName + " → " + SlotLabel(slot) + " x=" + x.ToString("0"));
        }
        h.SetHomeX(x);
    }

    /// <summary>
    /// 本帧参与分槽的槽数：存活 ≥ 4 用 4 槽（272 / 222 / 172 / 122，50 间距）；
    /// 否则沿用 3 槽（单人 150、三人 260·205·150 的老手感完全不变；只有诅咒遗物 4 人齐在才用 4 槽）。
    /// </summary>
    private int SlotCount()
    {
        int alive = 0;
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i] != null && IsInstanceValid(_heroes[i]) && _heroes[i].IsAlive)
            {
                alive++;
            }
        }
        return alive >= 4 ? 4 : 3;
    }

    /// <summary>
    /// 站位槽下标 → x。3 槽：0 前排 260 / 1 中排 205 / 2 后排 150；
    /// 4 槽（4 人同时存活）：0 前排 272 / 1 前中 222 / 2 后中 172 / 3 后援 122（前→后 50 间距）。
    /// </summary>
    private static float SlotX(int slot, int slots)
    {
        if (slots >= 4)
        {
            if (slot == 0)
            {
                return BattleTuning.HeroSlotFront4X;
            }
            if (slot == 1)
            {
                return BattleTuning.HeroSlotMid4X;
            }
            if (slot == 2)
            {
                return BattleTuning.HeroSlotBack4X;
            }
            return BattleTuning.HeroSlotReserveX;
        }
        if (slot == 0)
        {
            return BattleTuning.HeroSlotFrontX;
        }
        if (slot == 1)
        {
            return BattleTuning.HeroSlotMidX;
        }
        return BattleTuning.HeroSlotBackX;
    }

    private static string SlotLabel(int slot)
    {
        if (slot == 0)
        {
            return "前排";
        }
        if (slot == 1)
        {
            return "中排";
        }
        if (slot == 2)
        {
            return "后排";
        }
        return "后援";
    }

    private void BuildHud()
    {
        UIThemeInfo info = UIThemeManager.Current;

        // 独立 HUD 根节点挂上当前主题，全部鼠标穿透（战斗里只有 Esc 与弹窗内点击）
        _hudRoot = new Control();
        _hudRoot.Name = "BattleHud";
        _hudRoot.Position = Vector2.Zero;
        _hudRoot.Size = new Vector2(BattleTuning.Width, BattleTuning.Height);
        _hudRoot.MouseFilter = Control.MouseFilterEnum.Ignore;
        Theme theme = UIThemeManager.LoadTheme(info.Id);
        if (theme != null)
        {
            _hudRoot.Theme = theme;
        }
        _hudRoot.ZIndex = 30;
        AddChild(_hudRoot);

        // 左上：波次 + 战绩/余烬牌匾
        Panel wavePlate = MakeHudPlaque(_hudRoot, 16f, 14f, 312f, 64f);
        _waveLabel = UIKit.MakeLabel("第 1 / " + _waves.Count + " 波", 24, "TitleLabel", info.Title, null, false);
        UIKit.Place(_waveLabel, 12f, 4f, 288f, 30f, HorizontalAlignment.Left);
        wavePlate.AddChild(_waveLabel);

        _statLabel = UIKit.MakeLabel("击杀 0 · 漏怪 0", 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(_statLabel, 12f, 38f, 288f, 16f, HorizontalAlignment.Left);
        wavePlate.AddChild(_statLabel);

        // 顶中：昼夜状态牌匾（太阳/月亮图标 + 状态字；夜晚转橙红提示双方狂暴）
        Panel timePlate = MakeHudPlaque(_hudRoot, 344f, 14f, 272f, 46f);
        _timeIcon = UIKit.MakeIcon("icon_sun", 24f);
        _timeIcon.Position = new Vector2(14f, 11f);
        timePlate.AddChild(_timeIcon);

        _timeLabel = UIKit.MakeLabel("白昼 · 晴朗", 24, "TitleLabel", info.Title, null, false);
        UIKit.Place(_timeLabel, 44f, 7f, 220f, 32f, HorizontalAlignment.Left);
        timePlate.AddChild(_timeLabel);

        // 右上：核心生命牌匾（红心图标 + 数值 + 血条）
        Panel corePlate = MakeHudPlaque(_hudRoot, 632f, 14f, 312f, 64f);
        TextureRect heart = UIKit.MakeIcon("icon_heart", 24f);
        heart.Position = new Vector2(12f, 6f);
        corePlate.AddChild(heart);

        _coreLabel = UIKit.MakeLabel("核心 " + BattleTuning.CoreMaxHp + " / " + BattleTuning.CoreMaxHp, 24, "TitleLabel", info.Text, null, false);
        UIKit.Place(_coreLabel, 42f, 4f, 256f, 28f, HorizontalAlignment.Left);
        corePlate.AddChild(_coreLabel);

        _coreBar = UIKit.MakeProgressBar(288f, 18f);
        _coreBar.Position = new Vector2(12f, 37f);
        _coreBar.MaxValue = BattleTuning.CoreMaxHp;
        _coreBar.Value = BattleTuning.CoreMaxHp;
        corePlate.AddChild(_coreBar);

        // 右下：操作提示小牌
        PanelContainer hintPlate = new PanelContainer();
        hintPlate.ThemeTypeVariation = "ToolbarPanel";
        hintPlate.Position = new Vector2(664f, 502f);
        hintPlate.Size = new Vector2(280f, 28f);
        hintPlate.MouseFilter = Control.MouseFilterEnum.Ignore;
        _hudRoot.AddChild(hintPlate);

        // 站位完全由 AI 自动排（ArrangeHeroes）；局内英雄身份锁定、也不做手动拖拽，提示只留 Esc（2026-12-26 收回拖拽站位交互）
        _hintLabel = UIKit.MakeLabel("Esc 返回主菜单", 12, "MutedLabel", info.Sub, null, false);
        _hintLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _hintLabel.VerticalAlignment = VerticalAlignment.Center;
        hintPlate.AddChild(_hintLabel);
    }

    private static Panel MakeHudPlaque(Control parent, float x, float y, float w, float h)
    {
        Panel plate = new Panel();
        plate.ThemeTypeVariation = "HudPanel";
        plate.Position = new Vector2(x, y);
        plate.Size = new Vector2(w, h);
        plate.MouseFilter = Control.MouseFilterEnum.Ignore;
        parent.AddChild(plate);
        return plate;
    }

    private void UpdateHud()
    {
        int total = _waves.Count;
        int showWave = _waveIndex + 1;
        if (showWave > total)
        {
            showWave = total;
        }
        if (_waveLabel != null)
        {
            _waveLabel.Text = "第 " + showWave + " / " + total + " 波";
        }
        int coreHp = 0;
        if (_core != null)
        {
            coreHp = _core.Hp;
        }
        int coreMax = BattleTuning.CoreMaxHp;
        if (_core != null)
        {
            coreMax = _core.MaxHp;
        }
        if (_coreLabel != null)
        {
            _coreLabel.Text = "核心 " + coreHp + " / " + coreMax;
        }
        if (_coreBar != null && coreMax > 0)
        {
            _coreBar.MaxValue = coreMax;
            _coreBar.Value = Mathf.Clamp(coreHp, 0, coreMax);
        }
        if (_statLabel != null)
        {
            _statLabel.Text = "击杀 " + _kills + " · 漏怪 " + _leaks + " · 余烬 " + _embers + " · 英雄 " + _heroes.Count + "/" + _maxHeroes;
        }
    }

    // ============================ 主循环 ============================

    public override void _Process(double delta)
    {
        if (_shopOpen || _recruitOpen || _skillOpen)
        {
            return;
        }
        // Hooks 时间轴：只在非暂停时推进（触发器冷却与战斗同进退）
        _hooks.Tick((float)delta);
        if (_fxShowcase)
        {
            UpdateFxShowcase((float)delta);
        }
        UpdateSkyState();
        UpdateWaves((float)delta);
    }

    /// <summary>昼夜切换时更新顶栏字样并打日志（入夜 → 狂暴模式：双方狂暴；天亮 → 双方恢复常规）。</summary>
    private void UpdateSkyState()
    {
        if (_sky == null)
        {
            return;
        }
        bool night = _sky.IsNight;
        if (night == _night)
        {
            return;
        }
        _night = night;
        UIThemeInfo info = UIThemeManager.Current;
        if (_timeLabel != null)
        {
            if (night)
            {
                _timeLabel.Text = "夜晚 · 双方狂暴";
                _timeLabel.AddThemeColorOverride("font_color", FxPalette.ScreenColor("FF5A2A"));
            }
            else
            {
                _timeLabel.Text = "白昼 · 晴朗";
                _timeLabel.AddThemeColorOverride("font_color", info.Title);
            }
        }
        if (_timeIcon != null)
        {
            _timeIcon.Texture = UIKit.Icon(night ? "icon_moon" : "icon_sun");
        }
        if (night)
        {
            TinyLog.Info("Battle", "入夜 → 狂暴模式（双方狂暴）：怪物移速总 ×" + (BattleTuning.NightEnrageSpeedMul * BattleTuning.BerserkMonsterSpeedMul).ToString("0.00")
                + " / 咬击间隔 ×" + BattleTuning.BerserkMonsterAttackIntervalMul.ToString("0.00") + " / 伤害 ×" + BattleTuning.NightEnrageDamageMul.ToString("0.00")
                + " / 每 " + BattleTuning.NightExtraSpawnEvery + " 次出怪额外 +" + BattleTuning.NightExtraSpawns + " 只普通怪 / 出怪间隔 ×" + BattleTuning.NightSpawnIntervalMul.ToString("0.00")
                + "；英雄出手间隔 ×" + BattleTuning.BerserkHeroAttackIntervalMul.ToString("0.00") + " / 前摇 ×" + BattleTuning.BerserkHeroCastTimeMul.ToString("0.00")
                + " / 远程 +" + BattleTuning.BerserkHeroExtraShots + " 弹（副弹 ×" + BattleTuning.BerserkHeroExtraShotDamageMul.ToString("0.00") + "）/ 近战 +" + BattleTuning.BerserkHeroExtraMeleeTargets + " 目标"
                + "；音乐切激昂轨 battle_enrage_theme");
            AudioManager.CrossfadeBGM("battle_enrage_theme", 0.9f);
            BattleAudio.EnrageWarning();
        }
        else
        {
            TinyLog.Info("Battle", "天亮 → 狂暴模式结束（双方恢复常规）；音乐切回 battle_theme");
            AudioManager.CrossfadeBGM("battle_theme", 1.2f);
        }
    }

    private void UpdateWaves(float dt)
    {
        if (_finished)
        {
            return;
        }
        if (_core != null && _core.Hp <= 0)
        {
            Finish("基地被攻破 · 演示结束", false);
            return;
        }
        if (!_waveActive)
        {
            _breakTimer -= dt;
            if (_breakTimer <= 0f)
            {
                BeginWave();
            }
            return;
        }

        // 本波还在出怪
        if (_spawnRemaining > 0)
        {
            _spawnTimer -= dt;
            if (_spawnTimer <= 0f)
            {
                SpawnNextMonster();
                _spawnRemaining--;
                _spawnTimer = _waves[_waveIndex].Interval * (IsNight ? BattleTuning.NightSpawnIntervalMul : 1f);
            }
        }

        // 波次结束：都出完了，场上也没有活的了（等英雄重生时不挡波次推进，按场上无怪算）
        if (_spawnRemaining == 0 && _monsters.Count == 0)
        {
            _waveActive = false;
            _waveIndex++;
            _embers += BattleTuning.EmberPerWaveClear + (int)GlobalTalentValue("g_ember_wave");
            // Hooks：一波清场（ctx.IntValue = 刚清掉的波数）
            HookContext clearedCtx = new HookContext();
            clearedCtx.IntValue = _waveIndex;
            _hooks.Emit(HookEvent.WaveCleared, clearedCtx);
            // 装备掉落：清完的波（_waveIndex 此时已 +1 = 刚清掉的波数）按波次串判来源并掷掉落；ilvl = 该波波数
            TryDropEquipment(_waveIndex);
            if (_waveIndex >= _waves.Count)
            {
                Finish("守住了 " + _waves.Count + " 波 · 演示结束", true);
                return;
            }
            // 每 3 波清场后进一次商店（暂停波次推进，关店后再走休整倒计时）；
            // 每 4 波（第 4 / 8 波）清场后招募三选一（满员或无候选则跳过直接休整）
            if (_waveIndex % BattleTuning.ShopEveryWaves == 0)
            {
                OpenShop();
            }
            else if (_waveIndex % BattleTuning.RecruitEveryWaves == 0 && TryOpenRecruit())
            {
                // 招募浮层已打开（或 --autoplay 已自动选完）：暂停/休整由招募流程接管
            }
            else
            {
                _breakTimer = BattleTuning.WaveBreak;
            }
            UpdateHud();
        }
    }

    private void BeginWave()
    {
        _waveActive = true;
        _reachedWave = _waveIndex + 1;
        // Hooks：一波开始（ctx.IntValue = 波数）
        HookContext waveCtx = new HookContext();
        waveCtx.IntValue = _waveIndex + 1;
        _hooks.Emit(HookEvent.WaveStarted, waveCtx);
        _spawnQueue.Clear();
        string pattern = "SSS";
        if (_waveIndex < _waves.Count)
        {
            pattern = _waves[_waveIndex].Spawns;
        }
        _nightExtraPool = BuildNightExtraPool(pattern);
        _nightExtraCursor = 0;
        _nightSpawnCounter = 0;
        // 按字符转怪种并统计本波编成（日志用）：见 MonsterKindFromChar
        int[] counts = new int[System.Enum.GetValues(typeof(MonsterKind)).Length];
        for (int i = 0; i < pattern.Length; i++)
        {
            MonsterKind kind = MonsterKindFromChar(pattern[i]);
            _spawnQueue.Enqueue(kind);
            counts[(int)kind]++;
        }
        _spawnRemaining = _spawnQueue.Count;
        _spawnTimer = 0f;
        UpdateHud();
        string compose = "";
        for (int k = 0; k < counts.Length; k++)
        {
            if (counts[k] <= 0)
            {
                continue;
            }
            if (compose != "")
            {
                compose += "，";
            }
            compose += WaveMonsterLabel((MonsterKind)k) + " × " + counts[k];
        }
        TinyLog.Info("Battle", "第 " + (_waveIndex + 1) + " 波开始：" + compose);
    }

    /// <summary>
    /// 出怪顺序字符 → 怪种（未知字符按绿史莱姆处理）。
    /// S 绿史莱姆 / G 虚空幽灵 / K 幽灵骷髅 / H 重甲骑士(精英) / B 雷特比约恩(Boss)；
    /// A 蓝史莱姆 / P 紫史莱姆 / Y 黄史莱姆 / R 红蘑菇 / M 黄红蘑菇 / O 矛哥布林 / Z 维京僵尸 / D 死亡史莱姆 / J 恶魔兔(精英)。
    /// </summary>
    private static MonsterKind MonsterKindFromChar(char c)
    {
        switch (c)
        {
            case 'G': return MonsterKind.VoidGhost;
            case 'K': return MonsterKind.Skeleton;
            case 'H': return MonsterKind.HeavyKnight;
            case 'B': return MonsterKind.Wretchbjorn;
            case 'A': return MonsterKind.SlimeBlue;
            case 'P': return MonsterKind.SlimePurple;
            case 'Y': return MonsterKind.SlimeYellow;
            case 'R': return MonsterKind.MushroomRed;
            case 'M': return MonsterKind.MushroomYellow;
            case 'O': return MonsterKind.GoblinSpear;
            case 'Z': return MonsterKind.ZombieViking;
            case 'D': return MonsterKind.DeathSlime;
            case 'J': return MonsterKind.Diabunny;
        }
        return MonsterKind.SlimeGreen;
    }

    /// <summary>波次日志用的怪名（带飞行 / 精英 / Boss 标注）。</summary>
    private static string WaveMonsterLabel(MonsterKind kind)
    {
        MonsterDef def = MonsterCatalog.Def(kind);
        if (def.Boss)
        {
            return def.Name + "（Boss）";
        }
        if (def.Elite)
        {
            return def.Name + "（精英）";
        }
        if (def.Flying)
        {
            return def.Name + "（飞行）";
        }
        return def.Name;
    }

    /// <summary>夜晚狂暴：本波可额外刷出的普通怪字符池（剔除精英 / Boss）。</summary>
    private static string BuildNightExtraPool(string pattern)
    {
        string pool = "";
        for (int i = 0; i < pattern.Length; i++)
        {
            MonsterDef def = MonsterCatalog.Def(MonsterKindFromChar(pattern[i]));
            if (!def.Elite && !def.Boss)
            {
                pool += pattern[i];
            }
        }
        return pool;
    }

    private void SpawnNextMonster()
    {
        if (_spawnQueue.Count == 0)
        {
            return;
        }
        MonsterKind kind = _spawnQueue.Dequeue();
        SpawnMonsterOfKind(kind, 0f);
        // 夜晚狂暴模式：每 NightExtraSpawnEvery 次出怪额外带 NightExtraSpawns 只普通怪（不复制精英 / Boss）
        _nightSpawnCounter++;
        if (IsNight && _nightExtraPool.Length > 0 && _nightSpawnCounter % BattleTuning.NightExtraSpawnEvery == 0)
        {
            for (int i = 0; i < BattleTuning.NightExtraSpawns; i++)
            {
                char c = _nightExtraPool[_nightExtraCursor % _nightExtraPool.Length];
                _nightExtraCursor++;
                SpawnMonsterOfKind(MonsterKindFromChar(c), 26f + i * 26f);
            }
        }
    }

    private void SpawnMonsterOfKind(MonsterKind kind, float spawnOffsetX)
    {
        Monster monster = new Monster();
        AddChild(monster);
        float hp = _waves[_waveIndex].Hp;
        float speed = _waves[_waveIndex].Speed;
        float xpBase = BattleTuning.XpPerKillBase + BattleTuning.XpPerKillPerWave * _waveIndex;
        monster.Setup(this, kind, W + 40f + spawnOffsetX, hp, speed, xpBase, _difficulty.MonsterHpMul);
        _monsters.Add(monster);
    }

    // ============================ 供单位调用的查找 / 生成 / 回调 ============================

    /// <summary>
    /// 某英雄普攻的目标：射程内、最靠近基地（x 最小）的活怪；没有返回 null。
    /// canHitAir = 这次普攻能不能对空（近战普攻 false / 远程普攻 true）：不能对空时直接跳过飞行怪。
    /// </summary>
    public Monster FindTargetFor(HeroUnit hero, bool canHitAir)
    {
        return FindTargetInRange(hero.Position.X, hero.AttackRange, canHitAir);
    }

    /// <summary>
    /// 找某个攻击/技能能打的目标：从 fromX 向右 range 范围内、最靠近基地（x 最小）的活怪。
    /// 对空规则只认 canHitAir 这一个参数（标签属于「这一次攻击/技能」，不认英雄定位）：
    ///   · 近战攻击 / 近战技能 → false（打不到飞行怪）
    ///   · 远程攻击 / 远程技能 → true（能打飞行怪）
    /// 近战英雄日后拿到远程技能时，由该技能传 true 调用这里即可，不受英雄普攻类型影响。
    /// </summary>
    public Monster FindTargetInRange(float fromX, float range, bool canHitAir)
    {
        Monster best = null;
        float maxX = fromX + range;
        for (int i = 0; i < _monsters.Count; i++)
        {
            Monster m = _monsters[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            if (m.IsFlying && !canHitAir)
            {
                continue;
            }
            float x = m.Position.X;
            if (x < fromX || x > maxX)
            {
                continue;
            }
            if (best == null || x < best.Position.X)
            {
                best = m;
            }
        }
        return best;
    }

    /// <summary>
    /// 找能挡住这只地面怪的活英雄：按站位取最靠右、仍容得下它的那位。
    ///   · 阻挡区 = [英雄x - 8, 英雄x + GroundBlockDistance + (BlockCount-1)×BlockSlotSpacing]（已越过英雄的不回头）；
    ///   · 已挡着它的英雄保持不变（不来回换人）；否则看卡位占用（当前由该英雄挡着且未死的怪数）是否 < BlockCount；
    ///   · 卡位满则该怪穿过这位英雄继续往左，由更靠左的英雄 / 基地接住。飞行怪不调用这里。
    /// </summary>
    public HeroUnit FindBlocker(Monster monster)
    {
        if (monster == null)
        {
            return null;
        }
        float x = monster.Position.X;
        HeroUnit pick = null;
        for (int i = 0; i < _heroes.Count; i++)
        {
            HeroUnit h = _heroes[i];
            if (!h.IsAlive)
            {
                continue;
            }
            float hx = h.Position.X;
            float outer = hx + BattleTuning.GroundBlockDistance + (h.BlockCount - 1) * BattleTuning.BlockSlotSpacing;
            if (x > outer)
            {
                continue;
            }
            if (x < hx - 8f)
            {
                continue;
            }
            if (monster.Blocker == h)
            {
                return h;
            }
            if (CountBlockedBy(h, monster) >= h.BlockCount)
            {
                continue;
            }
            if (pick == null || hx > pick.Position.X)
            {
                pick = h;
            }
        }
        return pick;
    }

    /// <summary>该英雄当前挡着几只未死的地面怪（except 不计）。</summary>
    private int CountBlockedBy(HeroUnit hero, Monster except)
    {
        int count = 0;
        for (int i = 0; i < _monsters.Count; i++)
        {
            Monster m = _monsters[i];
            if (m == null || m == except || m.IsDead)
            {
                continue;
            }
            if (m.Blocker == hero)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>给刚被挡住的怪分配卡位下标（0 起，取最小空位）；兜底返回 0（FindBlocker 已检查过容量）。</summary>
    public int ReserveBlockSlot(HeroUnit hero, Monster monster)
    {
        for (int slot = 0; slot < hero.BlockCount; slot++)
        {
            bool used = false;
            for (int i = 0; i < _monsters.Count; i++)
            {
                Monster m = _monsters[i];
                if (m == null || m == monster || m.IsDead)
                {
                    continue;
                }
                if (m.Blocker == hero && m.BlockSlot == slot)
                {
                    used = true;
                    break;
                }
            }
            if (!used)
            {
                return slot;
            }
        }
        return 0;
    }

    /// <summary>
    /// 近战范围索敌：从 fromX 向右 range 内、最靠近英雄（x 最小）的最多 maxCount 只活怪（近战普攻 / 近战技能用）。
    /// canHitAir 仍是「这一下攻击/技能」的属性：近战普攻传 false 会跳过飞行怪，远程范围技能传 true 才能打飞行怪。
    /// </summary>
    public List<Monster> FindTargetsInRange(float fromX, float range, bool canHitAir, int maxCount)
    {
        List<Monster> result = new List<Monster>();
        if (maxCount <= 0)
        {
            return result;
        }
        float maxX = fromX + range;
        List<Monster> pool = new List<Monster>();
        for (int i = 0; i < _monsters.Count; i++)
        {
            Monster m = _monsters[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            if (m.IsFlying && !canHitAir)
            {
                continue;
            }
            float x = m.Position.X;
            if (x < fromX || x > maxX)
            {
                continue;
            }
            pool.Add(m);
        }
        // 每次取 x 最小的一只，取满 maxCount 为止（最多 3 只，线性挑最小足够）
        while (result.Count < maxCount && pool.Count > 0)
        {
            int best = -1;
            float bestX = 0f;
            for (int i = 0; i < pool.Count; i++)
            {
                Monster m = pool[i];
                if (m == null)
                {
                    continue;
                }
                float x = m.Position.X;
                if (best < 0 || x < bestX)
                {
                    best = i;
                    bestX = x;
                }
            }
            if (best < 0)
            {
                break;
            }
            result.Add(pool[best]);
            pool[best] = null;
        }
        return result;
    }

    /// <summary>场上活怪列表（只读遍历用：穿透箭 / 剑气逐帧判命中；不要在遍历时增删）。</summary>
    public List<Monster> Monsters
    {
        get { return _monsters; }
    }

    /// <summary>
    /// 从英雄位置放一枚追踪弹（远程普攻 / 回响追加）：damageMul = 1 普攻 / 0.6 回响等。
    /// 弹道样式按英雄普攻形态决定：frost → 冰弹（命中减速）、heal → 圣光弹（命中治疗友军）、其余 → 奥术弹。
    /// </summary>
    public void SpawnMissile(HeroUnit hero, Monster target, float damageMul)
    {
        SpawnMissile(hero, target, damageMul, 0);
    }

    /// <summary>同上；volleyIndex = 同一次出手的第几发（夜晚狂暴连发时 >0 的弹在杖口稍错开，避免完全重叠看不出多发）。</summary>
    public void SpawnMissile(HeroUnit hero, Monster target, float damageMul, int volleyIndex)
    {
        if (hero == null || target == null)
        {
            return;
        }
        ProjectileStyle style = ProjectileStyle.Bolt;
        float slow = 1f;
        float slowTime = 0f;
        float heal = 0f;
        if (hero.AttackKind == "frost")
        {
            style = ProjectileStyle.Frost;
            slow = hero.AttackSlow;
            slowTime = hero.AttackSlowTime;
        }
        else if (hero.AttackKind == "heal")
        {
            style = ProjectileStyle.Holy;
            heal = hero.HealRatio;
        }
        bool crit;
        float baseDamage = hero.ApplyCrit(hero.AttackDamage * damageMul, out crit);
        SpawnProjectile(hero, target, baseDamage, style, 1, 1f, slow, slowTime, heal, true, volleyIndex, crit);
    }

    /// <summary>
    /// 生成一枚英雄投射物（HeroProjectile）：baseDamage 未乘精英加伤（命中时按目标乘 owner.DamageMultiplierAgainst）。
    /// pierce = 可穿透目标数（1 = 命中即消散）；falloff = 穿透 / 连发时每多命中一个的伤害倍率；slow / heal 仅对应形态生效。
    /// </summary>
    public void SpawnProjectile(HeroUnit hero, Monster target, float baseDamage, ProjectileStyle style, int pierce, float falloff, float slow, float slowTime, float healRatio, bool canHitAir, int volleyIndex, bool crit = false)
    {
        if (hero == null || target == null)
        {
            return;
        }
        HeroProjectile p = new HeroProjectile();
        AddFxNode(p);
        Vector2 start = new Vector2(hero.Position.X + BattleTuning.MissileSpawnOffsetX, hero.Position.Y - BattleTuning.MissileSpawnOffsetY);
        if (volleyIndex > 0)
        {
            start.X -= volleyIndex * 22f;
            start.Y += volleyIndex * 24f;
        }
        p.Setup(this, hero, target, start, baseDamage, style, pierce, falloff, slow, slowTime, healRatio, canHitAir, crit);
    }

    /// <summary>连锁闪电折线特效（只做表现，伤害在 HeroUnit.DoChainLightning 里瞬发结算）。</summary>
    public void SpawnChainFx(List<Vector2> points, Color color, float duration)
    {
        if (points == null || points.Count < 2)
        {
            return;
        }
        ChainLightningFx fx = new ChainLightningFx();
        AddFxNode(fx);
        fx.Setup(points, color, duration);
    }

    /// <summary>治疗弹命中时给「当前血量比例最低的存活英雄」回血（含发射者自己），并播一圈圣光特效；返回被治疗者。</summary>
    public HeroUnit HealLowestAlly(HeroUnit source, float amount)
    {
        if (amount <= 0f)
        {
            return null;
        }
        HeroUnit pick = null;
        float best = float.MaxValue;
        for (int i = 0; i < _heroes.Count; i++)
        {
            HeroUnit h = _heroes[i];
            if (h == null || !IsInstanceValid(h) || !h.IsAlive || h.MaxHp <= 0f)
            {
                continue;
            }
            float ratio = h.Hp / h.MaxHp;
            if (ratio < best)
            {
                best = ratio;
                pick = h;
            }
        }
        if (pick == null)
        {
            return null;
        }
        pick.Heal(amount);
        SpawnFx(new Vector2(pick.Position.X, pick.Position.Y - 40f), 36f, new Color(0.50f, 1.15f, 0.65f), Mathf.Max(0.65f, BattleTuning.HealFxDuration), FxKind.Heal);
        return pick;
    }

    /// <summary>
    /// 连锁闪电的目标序列（index 0 = 主目标）：从上一跳位置找横向距离 ≤ ChainJumpRange 的最近未命中活怪，
    /// 最多再跳 extraJumps 次；canHitAir = false 时跳过飞行怪。
    /// </summary>
    public List<Monster> FindChainTargets(Monster first, int extraJumps, bool canHitAir)
    {
        List<Monster> result = new List<Monster>();
        if (first == null)
        {
            return result;
        }
        result.Add(first);
        int jumps = 0;
        while (jumps < extraJumps)
        {
            Monster last = result[result.Count - 1];
            Monster next = null;
            float best = float.MaxValue;
            for (int i = 0; i < _monsters.Count; i++)
            {
                Monster m = _monsters[i];
                if (m == null || !IsInstanceValid(m) || m.IsDead)
                {
                    continue;
                }
                if (m.IsFlying && !canHitAir)
                {
                    continue;
                }
                if (result.Contains(m))
                {
                    continue;
                }
                float d = Mathf.Abs(m.Position.X - last.Position.X);
                if (d > BattleTuning.ChainJumpRange)
                {
                    continue;
                }
                if (d < best)
                {
                    best = d;
                    next = m;
                }
            }
            if (next == null)
            {
                break;
            }
            result.Add(next);
            jumps++;
        }
        return result;
    }

    /// <summary>把特效节点挂进 _fxRoot（未初始化时兜底挂场景根），统一层级不被弹窗盖住也不盖 HUD。</summary>
    private void AddFxNode(Node2D fx)
    {
        if (_fxRoot != null)
        {
            _fxRoot.AddChild(fx);
        }
        else
        {
            AddChild(fx);
        }
    }

    /// <summary>在指定位置播一次性范围特效（纯表现不结算伤害）；kind 区分霜环/炎爆/治疗/陨星等形态。</summary>
    public void SpawnFx(Vector2 pos, float radius, Color color, float duration, FxKind kind = FxKind.Generic)
    {
        BattleFx fx = new BattleFx();
        AddFxNode(fx);
        fx.Setup(pos, radius, color, duration, kind);
    }

    /// <summary>跳伤害/治疗数字（纯表现；数量过多时丢弃新跳字防止同屏粒子过载）。</summary>
    public void SpawnDamageNumber(Vector2 pos, float amount, DamageStyle style, bool crit = false)
    {
        if (_fxRoot != null && _fxRoot.GetChildCount() > 240)
        {
            return;
        }
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(amount)));
        string text = n.ToString();
        if (style == DamageStyle.Heal)
        {
            text = "+" + text;
        }
        if (crit)
        {
            text += "!";   // 暴击：数字后加「!」、金色、大号跳字
        }
        DamageNumberFx fx = new DamageNumberFx();
        AddFxNode(fx);
        float vx = GD.Randf() * 26f - 13f;
        Color color = crit ? FxPalette.ScreenColor("FFD24A") : FxPalette.DamageColor(style);
        fx.Setup(pos, text, color, crit || FxPalette.IsBigDamage(style), vx);
    }

    /// <summary>命中点像素火花（纯表现）。</summary>
    public void SpawnHitSparks(Vector2 pos, Color color, int count)
    {
        if (_fxRoot != null && _fxRoot.GetChildCount() > 240)
        {
            return;
        }
        HitSparkFx fx = new HitSparkFx();
        AddFxNode(fx);
        fx.Setup(pos, color, count, 1f, true);
    }

    /// <summary>击杀时的余烬/奥术粒子弹散（纯表现；精英/Boss 更密更亮）。</summary>
    public void SpawnDeathBurst(Vector2 pos, bool elite)
    {
        HitSparkFx fx = new HitSparkFx();
        AddFxNode(fx);
        Color c = elite ? FxPalette.ScreenColor("FF8A4A") : FxPalette.ScreenColor("B998FF");
        fx.Setup(pos, c, elite ? 18 : 12, elite ? 1.5f : 1.1f, false);
    }

    private float _showProjTimer;
    private int _projLane;

    private void SpawnShowcaseProjectiles(float dt)
    {
        _showProjTimer += dt;
        if (_showProjTimer < 0.26f)
        {
            return;
        }
        _showProjTimer = 0f;
        ProjectileStyle[] styles = new ProjectileStyle[]
        {
            ProjectileStyle.Bolt, ProjectileStyle.Frost, ProjectileStyle.Holy, ProjectileStyle.Arrow, ProjectileStyle.Wave,
        };
        int lane = _projLane % 5;
        _projLane++;
        ProjectileStyle style = styles[lane];
        float y = lane == 4 ? BattleTuning.GroundY - 40f : 155f + lane * 46f;
        Vector2 start = new Vector2(480f, y);
        Color tint = new Color(0.65f, 0.72f, 1.1f);
        if (style == ProjectileStyle.Frost)
        {
            tint = new Color(0.55f, 1.05f, 1.35f);
        }
        else if (style == ProjectileStyle.Holy)
        {
            tint = new Color(1.2f, 0.95f, 0.72f);
        }
        else if (style == ProjectileStyle.Arrow)
        {
            tint = new Color(0.65f, 1.1f, 0.45f);
        }
        else if (style == ProjectileStyle.Wave)
        {
            tint = new Color(0.5f, 1.15f, 1.15f);
        }
        HeroProjectile p = new HeroProjectile();
        AddFxNode(p);
        p.SetupVisualDemo(this, start, style, tint, new Vector2(420f, 0f));
    }

    /// <summary>调试预览：-- --fx-showcase 循环播各类技能分型特效与跳字（纯表现，不碰伤害与怪物），供核对视觉。</summary>
    private void UpdateFxShowcase(float dt)
    {
        SpawnShowcaseProjectiles(dt);
        _fxShowcaseTimer += dt;
        if (_fxShowcaseTimer < 0.55f)
        {
            return;
        }
        _fxShowcaseTimer = 0f;
        float groundY = BattleTuning.GroundY - 28f;
        int step = _fxShowcaseStep % 5;
        _fxShowcaseStep++;
        if (step == 0)
        {
            SpawnFx(new Vector2(600f, groundY), 62f, new Color(0.55f, 0.86f, 1f), 0.85f, FxKind.Frost);
        }
        else if (step == 1)
        {
            SpawnFx(new Vector2(700f, groundY), 64f, new Color(1f, 0.56f, 0.22f), 0.75f, FxKind.Fire);
        }
        else if (step == 2)
        {
            SpawnFx(new Vector2(810f, groundY), 92f, new Color(1f, 0.56f, 0.16f), 0.95f, FxKind.Meteor);
        }
        else if (step == 3)
        {
            SpawnFx(new Vector2(655f, groundY + 6f), 44f, new Color(0.50f, 1.15f, 0.65f), 0.95f, FxKind.Heal);
            SpawnDamageNumber(new Vector2(655f, groundY - 40f), 32f, DamageStyle.Heal);
        }
        else
        {
            List<Vector2> pts = new List<Vector2>();
            pts.Add(new Vector2(480f, groundY - 40f));
            pts.Add(new Vector2(610f, groundY - 10f));
            pts.Add(new Vector2(715f, groundY - 35f));
            pts.Add(new Vector2(830f, groundY));
            SpawnChainFx(pts, FxPalette.HeroColor("killren"), 0.45f);
            SpawnDamageNumber(new Vector2(600f, groundY - 50f), 88f, DamageStyle.Fire);
            SpawnDamageNumber(new Vector2(690f, groundY - 40f), 24f, DamageStyle.Frost);
            SpawnDamageNumber(new Vector2(770f, groundY - 55f), 36f, DamageStyle.Heal);
            SpawnDamageNumber(new Vector2(840f, groundY - 45f), 18f, DamageStyle.Normal);
        }
    }

    /// <summary>
    /// 普攻命中派发（Hooks）：只负责发 HeroAttackHit 钩子，命中类效果（霜环减速 / 炎爆爆发 / 雷罚连锁）全部由挂在总线上的触发器结算。
    /// 同一类效果学了两个技能就注册两条触发器，各掷各的概率 / 各结算一次。
    /// </summary>
    public void OnBasicAttackHit(HeroUnit hero, Monster target, float damage)
    {
        if (hero == null || target == null || !IsInstanceValid(target))
        {
            return;
        }
        HookContext ctx = new HookContext();
        ctx.Hero = hero;
        ctx.Target = target;
        ctx.Damage = damage;
        ctx.CenterX = target.Position.X;
        _hooks.Emit(HookEvent.HeroAttackHit, ctx);
    }

    /// <summary>陨星（终极技，远程范围技能 → canHitAir = true）：以目标 x 为中心 radius 范围内造成伤害（半径由 BeforeHeroAttack 触发器的 P1 传入）。</summary>
    public void CastMeteor(HeroUnit hero, Monster target, float damage, float radius)
    {
        if (hero == null || target == null)
        {
            return;
        }
        float centerX = target.Position.X;
        SpawnFx(new Vector2(centerX, BattleTuning.GroundY - 28f), radius, new Color(1f, 0.56f, 0.16f), 0.92f, FxKind.Meteor);
        BattleAudio.SkillMeteor();
        int hits = DamageAround(centerX, radius, damage, hero, true, DamageStyle.Fire);
        TinyLog.Info("Battle", "陨星：" + hero.HeroName + " 落点 x=" + centerX.ToString("0") + "，命中 " + hits + " 只，每只 "
            + damage.ToString("0.#") + " 伤害");
    }

    /// <summary>对 x 距离 centerX 不超过 radius 的活怪结算伤害（注意先拷一份列表：击杀会改 _monsters）。</summary>
    private int DamageAround(float centerX, float radius, float damage, HeroUnit source, bool canHitAir, DamageStyle style = DamageStyle.Normal)
    {
        if (damage <= 0f)
        {
            return 0;
        }
        List<Monster> snapshot = new List<Monster>(_monsters);
        int hits = 0;
        for (int i = 0; i < snapshot.Count; i++)
        {
            Monster m = snapshot[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            if (m.IsFlying && !canHitAir)
            {
                continue;
            }
            if (Mathf.Abs(m.Position.X - centerX) > radius)
            {
                continue;
            }
            hits++;
            m.TakeDamage(damage, source, style);
        }
        return hits;
    }

    /// <summary>对 x 距离 centerX 不超过 radius 的活怪施加减速（飞行怪同样受范围技能影响：本技能为远程技能）。</summary>
    private void SlowAround(float centerX, float radius, float factor, float duration)
    {
        List<Monster> snapshot = new List<Monster>(_monsters);
        for (int i = 0; i < snapshot.Count; i++)
        {
            Monster m = snapshot[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            if (Mathf.Abs(m.Position.X - centerX) > radius)
            {
                continue;
            }
            m.ApplySlow(factor, duration);
        }
    }

    /// <summary>
    /// 清完一波后的装备掉落判定（N3 / N3b）：按该波 Spawns 串判来源（含 B→Boss / 含 H→Elite / 否则 Normal）→ EquipCatalog.TryDrop；
    /// 触发后掉 Count 件（精英 2 / Boss 3），每件按 SetChance 可能是套装件，ilvl = 清掉的波数。
    /// 掉落入了 _meta.Warehouse，立刻存盘（结算 Finish 会重新 Load，不存会丢）。仓库满（60）时剩余件只打「自动分解（占位）」日志。
    /// </summary>
    private void TryDropEquipment(int clearedWave)
    {
        if (_meta == null)
        {
            _meta = SaveManager.Load<ProgressData>();
        }
        string spawns = "";
        if (clearedWave >= 1 && clearedWave <= _waves.Count)
        {
            spawns = _waves[clearedWave - 1].Spawns ?? "";
        }
        // 掉落来源按本波编成里实际怪种判定（Boss > 精英 > 普通）：精英不只重甲骑士 H，恶魔兔 J 等 Elite 标记同样算
        bool hasBoss = false;
        bool hasElite = false;
        for (int i = 0; i < spawns.Length; i++)
        {
            MonsterDef d = MonsterCatalog.Def(MonsterKindFromChar(spawns[i]));
            if (d.Boss)
            {
                hasBoss = true;
            }
            else if (d.Elite)
            {
                hasElite = true;
            }
        }
        string source = hasBoss ? "Boss" : (hasElite ? "Elite" : "Normal");
        bool salvaged;
        int salvagedEssence;
        List<EquipItem> dropped = EquipCatalog.TryDrop(_meta, clearedWave, source, out salvaged, out salvagedEssence);
        if (dropped.Count > 0)
        {
            _dropsThisRun += dropped.Count;
            SaveManager.Save(_meta);
            for (int i = 0; i < dropped.Count; i++)
            {
                TinyLog.Info("Loot", "第 " + clearedWave + " 波（" + source + "）掉落装备：" + EquipCatalog.DescribeItem(dropped[i])
                    + " → 入仓库（" + _meta.Warehouse.Count + "/" + BattleTuning.EquipWarehouseCap + "）");
            }
        }
        if (salvaged)
        {
            SaveManager.Save(_meta);
            TinyLog.Info("Loot", "第 " + clearedWave + " 波（" + source + "）掉落装备：仓库已满 " + BattleTuning.EquipWarehouseCap
                + " 格，剩余掉落自动分解为精华 +" + salvagedEssence + "（现有 " + _meta.Essence + "，存档已更新）");
        }
    }

    /// <summary>魔物死亡：移出列表、记击杀与余烬，并按独立经验规则给英雄分经验。</summary>
    public void OnMonsterKilled(Monster monster, HeroUnit killer)
    {
        _monsters.Remove(monster);
        _kills++;
        _embers += BattleTuning.EmberPerKill;
        AwardXp(monster, killer);
        // Hooks：击杀（ctx.Hero = 击杀者，可能为空；ctx.Target = 被击杀魔物）
        // 传说「嗜血」回复 = 绑定击杀英雄的 HealSelfPct 触发器；遗物「丰饶水晶」+1 余烬 = 战场级 GainEmber 触发器
        HookContext ctx = new HookContext();
        ctx.Hero = killer;
        ctx.Target = monster;
        _hooks.Emit(HookEvent.MonsterKilled, ctx);
        UpdateHud();
    }

    /// <summary>
    /// 独立经验：击杀者拿 70%，其余「存活且在场」英雄平分 30%；没有其他存活英雄时击杀者拿 100%。
    /// killer 为空（或不在本局英雄里）时由所有存活英雄平分 100%；阵亡英雄不参与平分。
    /// </summary>
    /// <summary>某英雄拿到经验时的倍率：全局天赋「经验汲取」× 该英雄天赋「传承经验」。</summary>
    private float XpMulFor(HeroUnit hero)
    {
        float mul = 1f + GlobalTalentValue("g_xp_boost");
        if (hero != null)
        {
            mul *= 1f + HeroTalentValue(hero.HeroId, "h_xp");
        }
        return mul;
    }

    private void AwardXp(Monster monster, HeroUnit killer)
    {
        if (monster == null)
        {
            return;
        }
        float total = monster.XpReward;
        if (total <= 0f)
        {
            return;
        }
        bool hasKiller = false;
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i] == killer)
            {
                hasKiller = true;
                break;
            }
        }
        int others = 0;
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i] != killer && _heroes[i].IsAlive)
            {
                others++;
            }
        }
        if (hasKiller)
        {
            if (others == 0)
            {
                killer.AddXp(total * XpMulFor(killer));
                return;
            }
            killer.AddXp(total * BattleTuning.XpKillerShare * XpMulFor(killer));
            float each = total * BattleTuning.XpOthersShare / others;
            for (int i = 0; i < _heroes.Count; i++)
            {
                if (_heroes[i] != killer && _heroes[i].IsAlive)
                {
                    _heroes[i].AddXp(each * XpMulFor(_heroes[i]));
                }
            }
            return;
        }
        int alive = 0;
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i].IsAlive)
            {
                alive++;
            }
        }
        if (alive == 0)
        {
            return;
        }
        float share = total / alive;
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i].IsAlive)
            {
                _heroes[i].AddXp(share * XpMulFor(_heroes[i]));
            }
        }
    }

    /// <summary>英雄升到 3 的倍数级：排进技能三选一队列；空闲时立刻弹出（弹出即暂停，选完恢复）。</summary>
    public void QueueSkillChoice(HeroUnit hero, int level)
    {
        PendingSkillPick pick = new PendingSkillPick();
        pick.Hero = hero;
        pick.Level = level;
        _skillQueue.Enqueue(pick);
        TryOpenNextSkillChoice();
    }

    /// <summary>从队列取下一项弹出技能三选一；队列空或已结束直接返回。</summary>
    private void TryOpenNextSkillChoice()
    {
        if (_skillOpen || _finished)
        {
            return;
        }
        while (_skillQueue.Count > 0)
        {
            PendingSkillPick pick = _skillQueue.Dequeue();
            HeroUnit hero = pick.Hero;
            if (hero == null || !IsInstanceValid(hero))
            {
                continue;
            }
            List<SkillDef> offers = SkillCatalog.RollOffers(hero.Skills, pick.Level, 3, hero.HeroId);
            if (offers.Count == 0)
            {
                TinyLog.Info("Battle", "技能三选一：无可用候选，跳过 " + hero.HeroName + " Lv." + pick.Level);
                continue;
            }
            _skillOpen = true;
            if (_sky != null)
            {
                _sky.Paused = true;
            }
            _skillChoice = new BattleSkillChoice();
            _skillChoice.ZIndex = 20;
            AddChild(_skillChoice);
            _skillChoice.Open(this, hero, pick.Level, offers);
            string names = "";
            for (int i = 0; i < offers.Count; i++)
            {
                if (i > 0)
                {
                    names += " / ";
                }
                names += offers[i].Name + (offers[i].CanHitAir ? "（可对空）" : "（不造成伤害）");
            }
            TinyLog.Info("Battle", "技能三选一：" + hero.HeroName + " 升到 Lv." + pick.Level + "，候选 " + names);
            if (_autoSkill)
            {
                _skillChoice.DebugPickFirst();
            }
            return;
        }
    }

    /// <summary>技能三选一选定：学会技能、关浮层、恢复天空/战斗；队列里还有别的英雄升级则接着弹下一个。</summary>
    public void OnSkillPicked(HeroUnit hero, string skillId)
    {
        if (!_skillOpen)
        {
            return;
        }
        _skillOpen = false;
        if (_sky != null)
        {
            _sky.Paused = false;
        }
        if (_skillChoice != null)
        {
            _skillChoice.QueueFree();
            _skillChoice = null;
        }
        if (hero != null && IsInstanceValid(hero))
        {
            hero.LearnSkill(skillId);
            SkillDef def = SkillCatalog.Find(skillId);
            string skillName = skillId;
            if (def != null)
            {
                skillName = def.Name;
            }
            TinyLog.Info("Battle", "学习技能：" + hero.HeroName + " 学会「" + skillName + "」");
        }
        UpdateHud();
        TryOpenNextSkillChoice();
    }

    /// <summary>
    /// 第 4 / 8 波清场后尝试招募：已满 3 人或没有「已解锁且未上阵」的候选时返回 false（直接进休整）。
    /// 否则弹出 BattleRecruit 三选一并暂停波次推进；--autoplay 直接选第一位候选走完流程。
    /// </summary>
    private bool TryOpenRecruit(bool fromCurse = false)
    {
        if (_heroes.Count >= _maxHeroes)
        {
            TinyLog.Info("Battle", (fromCurse ? "血契秘石额外招募" : "第 " + _waveIndex + " 波清场") + "：英雄已满 " + _maxHeroes + " 人，跳过招募");
            return false;
        }
        ProgressData progress = SaveManager.Load<ProgressData>();
        List<HeroInfo> candidates = HeroCatalog.RollRecruitCandidates(progress, _ownedHeroIds, 3);
        if (candidates.Count == 0)
        {
            TinyLog.Info("Battle", "第 " + _waveIndex + " 波清场：没有可招募的已解锁英雄（先结算解锁更多英雄），跳过招募");
            return false;
        }
        _recruitOpen = true;
        if (_sky != null)
        {
            _sky.Paused = true;
        }
        _recruit = new BattleRecruit();
        _recruit.ZIndex = 20;
        AddChild(_recruit);
        _recruit.Open(this, candidates, _heroes.Count, _waveIndex, _maxHeroes, fromCurse);
        string names = "";
        for (int i = 0; i < candidates.Count; i++)
        {
            if (i > 0)
            {
                names += " / ";
            }
            names += candidates[i].Name + "(" + candidates[i].Id + ")";
        }
        TinyLog.Info("Battle", (fromCurse ? "进入招募（血契秘石）：" : "进入招募：") + "已清 " + _waveIndex + " 波，当前英雄 " + _heroes.Count + "/" + _maxHeroes + "，候选 " + names);
        if (_autoRecruit)
        {
            _recruit.DebugPickFirst();
        }
        return true;
    }

    /// <summary>招募浮层选中某位英雄：上阵（按定位落空槽）、关浮层、恢复天空并进入下一波休整。</summary>
    public void OnRecruitPicked(HeroInfo info)
    {
        if (!_recruitOpen || info == null)
        {
            return;
        }
        _recruitOpen = false;
        if (_sky != null)
        {
            _sky.Paused = false;
        }
        if (_recruit != null)
        {
            _recruit.QueueFree();
            _recruit = null;
        }
        SpawnHero(info.Id);
        _breakTimer = BattleTuning.WaveBreak;
        float slotX = BattleTuning.HeroSlotBackX;
        if (_heroes.Count > 0)
        {
            slotX = _heroes[_heroes.Count - 1].Position.X;
        }
        TinyLog.Info("Battle", "招募 " + info.Name + "（" + info.Id + "）上阵，站位 x=" + slotX.ToString("0.#") + "；当前英雄 "
            + _heroes.Count + "/" + _maxHeroes + "，下一波休整 " + BattleTuning.WaveBreak + " 秒");
        UpdateHud();
    }

    private void OpenShop()
    {
        _shopOpen = true;
        if (_sky != null)
        {
            _sky.Paused = true;
        }
        _shop = new BattleShop();
        _shop.ZIndex = 20;
        AddChild(_shop);
        _shop.Open(this);
        TinyLog.Info("Battle", "进入商店：已清 " + _waveIndex + " 波，余烬 " + _embers);
        if (_autoShop)
        {
            _shop.DebugAutoBuy();
            CloseShop();
        }
    }

    /// <summary>读「--key=value」形式的命令行用户参数值；没有返回空串。</summary>
    private static string UserArgValue(string prefix)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix))
            {
                return args[i].Substring(prefix.Length);
            }
        }
        return "";
    }

    /// <summary>读命令行用户参数（"--" 之后）里有没有指定开关。</summary>
    private static bool HasUserArg(string name)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == name)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>商店点「继续战斗」或按 Esc 后调用：释放商店浮层，恢复波次休整倒计时。</summary>
    public void CloseShop()
    {
        if (!_shopOpen)
        {
            return;
        }
        _shopOpen = false;
        if (_sky != null)
        {
            _sky.Paused = false;
        }
        if (_shop != null)
        {
            _shop.QueueFree();
            _shop = null;
        }
        _breakTimer = BattleTuning.WaveBreak;
        UpdateHud();
        TinyLog.Info("Battle", "离开商店：余烬 " + _embers + "，下一波休整 " + _breakTimer.ToString("0.#") + " 秒");
        // 诅咒遗物「血契秘石」：关店后立刻弹一次额外三选一招募（不占第 4 / 8 波的名额）
        if (_curseRecruitPending)
        {
            _curseRecruitPending = false;
            if (!_finished)
            {
                TryOpenRecruit(true);
            }
        }
    }

    /// <summary>魔物抵达基地线：扣基地耐久、记漏怪、销毁（Monster 自己 QueueFree）。地面怪是撞上，飞行怪是飞抵。</summary>
    public void OnMonsterHitCore(Monster monster)
    {
        _monsters.Remove(monster);
        _leaks++;
        int coreDamage = BattleTuning.CoreDamagePerLeak;
        if (monster != null)
        {
            coreDamage = monster.CoreDamage;
        }
        // 全局天赋「漏怪护盾」：本局前 N 次漏怪不扣核心耐久（漏怪数照记）
        bool wardLeak = false;
        if (_leakWardLeft > 0)
        {
            _leakWardLeft--;
            wardLeak = true;
            TinyLog.Info("Battle", "漏怪护盾：豁免 1 次漏怪，剩余 " + _leakWardLeft + " 次");
        }
        if (!wardLeak && _core != null)
        {
            _core.TakeHit(coreDamage);
            BattleAudio.CoreHit();
        }

        // Hooks：魔物摸到核心（ctx.Hero = null → 全体存活英雄名下的护盾类触发器都会生效：护身符文 / 守护誓约 / 圣盾庇护 / 龙鳞护佑 / 圣光祝福）
        HookContext hookCtx = new HookContext();
        hookCtx.Target = monster;
        hookCtx.IntValue = coreDamage;
        _hooks.Emit(HookEvent.MonsterReachedCore, hookCtx);

        int coreHp = 0;
        if (_core != null)
        {
            coreHp = _core.Hp;
        }
        int coreMax = BattleTuning.CoreMaxHp;
        if (_core != null)
        {
            coreMax = _core.MaxHp;
        }
        string name = "魔物";
        if (monster != null)
        {
            name = monster.DisplayName;
        }
        string hitText = name + "撞上基地";
        if (wardLeak)
        {
            hitText = name + "撞上基地（漏怪护盾豁免，未扣耐久）";
        }
        else if (coreDamage > 1)
        {
            hitText = name + "撞上基地（-" + coreDamage + "）";
        }
        TinyLog.Info("Battle", hitText + "：核心 " + coreHp + " / " + coreMax);
        UpdateHud();
    }

    /// <summary>英雄受击（预留：受击音效 / 飘字以后接这里）。</summary>
    public void OnHeroHurt(HeroUnit hero)
    {
    }

    public void OnHeroDown(HeroUnit hero)
    {
        TinyLog.Info("Battle", "英雄阵亡：" + hero.HeroName + "（" + hero.HeroId + "） · " + hero.RespawnTime.ToString("0.#")
            + " 秒后在原位重生；存活英雄自动补位");
        HookContext ctx = new HookContext();
        ctx.Hero = hero;
        _hooks.Emit(HookEvent.HeroDied, ctx);
        ArrangeHeroes();
    }

    public void OnHeroRespawn(HeroUnit hero)
    {
        TinyLog.Info("Battle", "英雄重生：" + hero.HeroName + "（" + hero.HeroId + "，无敌 " + BattleTuning.HeroRespawnInvincible + " 秒）；按全队重排站位");
        ArrangeHeroes();
        if (hero != null)
        {
            hero.SnapToHome();
        }
        HookContext ctx = new HookContext();
        ctx.Hero = hero;
        _hooks.Emit(HookEvent.HeroRespawned, ctx);
    }

    private void Finish(string title, bool victory)
    {
        if (_finished)
        {
            return;
        }
        _finished = true;
        if (_sky != null)
        {
            _sky.Paused = true;   // 结算浮层出现后冻结天空与昼夜日志
        }
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].OnBattleFinished();
        }

        // 结算写进度：MaxWaveReached 取本局到达波数与原历史最高中的大者；RunsFinished 输赢都 +1
        ProgressData progress = SaveManager.Load<ProgressData>();
        int oldMax = (int)progress.MaxWaveReached;
        if (_reachedWave > progress.MaxWaveReached)
        {
            progress.MaxWaveReached = _reachedWave;
        }
        progress.RunsFinished += 1;

        // 局外天赋点：全局按到达波数发放；英雄按「本局上阵过的每位英雄的局内等级」发放（没上阵 / 等级不足不发）
        progress.EnsureTalentFields();
        int globalGain = TalentCatalog.GlobalPointsForRun(_reachedWave);
        progress.GlobalTalentPoints += globalGain;
        int heroGainTotal = 0;
        string heroGainText = "";
        for (int i = 0; i < _heroes.Count; i++)
        {
            HeroUnit h = _heroes[i];
            if (h == null || !IsInstanceValid(h))
            {
                continue;
            }
            int gain = TalentCatalog.HeroPointsForLevel(h.Level);
            if (gain <= 0)
            {
                continue;
            }
            long had;
            progress.HeroTalentPoints.TryGetValue(h.HeroId, out had);
            progress.HeroTalentPoints[h.HeroId] = had + gain;
            heroGainTotal += gain;
            if (heroGainText != "")
            {
                heroGainText += " · ";
            }
            heroGainText += h.HeroName + " +" + gain;
        }
        SaveManager.Save(progress);

        List<string> newlyUnlocked = NewlyUnlocked(progress, oldMax, progress.RunsFinished - 1);
        string unlockLine = "暂无新解锁英雄（继续提高波数或完成更多局数）";
        if (newlyUnlocked.Count > 0)
        {
            unlockLine = "新解锁：" + string.Join("、", newlyUnlocked);
        }

        int coreHp = 0;
        int coreMax = BattleTuning.CoreMaxHp;
        if (_core != null)
        {
            coreHp = _core.Hp;
            coreMax = _core.MaxHp;
        }
        string summaryLine = "到达第 " + _reachedWave + " 波 / 共 " + _waves.Count + " 波 · 核心 " + coreHp + "/" + coreMax;
        string detailLine = "击杀 " + _kills + " · 漏怪 " + _leaks + " · 余烬 " + _embers + " · 装备 +" + _dropsThisRun;
        string progressLine = "历史最高第 " + progress.MaxWaveReached + " 波 · 已完成 " + progress.RunsFinished + " 局 · 难度 " + _difficulty.Name;
        if (heroGainText != "")
        {
            progressLine += " · " + heroGainText;
        }
        string talentLine = "天赋点：全局 +" + globalGain + "（可用 " + progress.GlobalTalentPoints + "）";
        if (heroGainTotal > 0)
        {
            talentLine += " · 英雄 +" + heroGainTotal;
        }
        TinyLog.Info("Battle", "战斗结束：" + title + "（到达第 " + _reachedWave + " 波，击杀 " + _kills + "，漏怪 " + _leaks
            + "，核心 " + coreHp + "/" + coreMax + "，余烬 " + _embers + "，难度 " + _difficulty.Name + "）；结算写进度：历史最高 " + progress.MaxWaveReached
            + " 波 / 已完成 " + progress.RunsFinished + " 局；" + unlockLine
            + "；天赋点：全局 +" + globalGain + "（可用 " + progress.GlobalTalentPoints + "）"
            + (heroGainTotal > 0 ? "，英雄 +" + heroGainTotal + "（" + heroGainText + "）" : ""));

        // 结算：战斗 BGM 淡出，接胜利 / 失守短乐
        AudioManager.StopBGM(1.0f);
        if (victory)
        {
            BattleAudio.Victory();
        }
        else
        {
            BattleAudio.Defeat();
        }
        _result = new BattleResult();
        _result.ZIndex = 20;
        AddChild(_result);
        _result.Open(this, victory, title, summaryLine, detailLine, progressLine, unlockLine, talentLine);
    }

    /// <summary>对比结算前后的解锁名单，返回本局结算后新解锁的英雄名（按解锁顺序）。</summary>
    private static List<string> NewlyUnlocked(ProgressData after, int oldMaxWave, int oldRuns)
    {
        ProgressData before = new ProgressData();
        before.MaxWaveReached = oldMaxWave;
        before.RunsFinished = oldRuns;
        List<HeroInfo> oldList = HeroCatalog.Unlocked(before);
        List<HeroInfo> newList = HeroCatalog.Unlocked(after);
        List<string> names = new List<string>();
        for (int i = 0; i < newList.Count; i++)
        {
            bool had = false;
            for (int j = 0; j < oldList.Count; j++)
            {
                if (oldList[j].Id == newList[i].Id)
                {
                    had = true;
                    break;
                }
            }
            if (!had)
            {
                names.Add(newList[i].Name);
            }
        }
        return names;
    }

    /// <summary>结算浮层「再来一局」：以本局首发英雄直接重开（旧场景销毁，新场景立刻接手）。</summary>
    public void ReplayRun()
    {
        TinyLog.Info("Battle", "再来一局：首发 " + _heroId);
        string heroId = _heroId;
        RunLauncher.Begin(heroId);
        QueueFree();
    }

    // ============================ 输入：仅 Esc 回主菜单（无手动拖拽） ============================

    public override void _UnhandledInput(InputEvent @event)
    {
        InputEventKey key = @event as InputEventKey;
        if (key == null || !key.Pressed || key.Echo)
        {
            return;
        }
        if (key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            if (_equipView != null && IsInstanceValid(_equipView))
            {
                // 局内装备浮层开着：Esc 只关装备浮层（商店保持打开，回到商店）
                _equipView.RequestClose();
                return;
            }
            if (_shopOpen)
            {
                if (_shop != null)
                {
                    _shop.TryClose();
                }
                return;
            }
            if (_recruitOpen)
            {
                // 招募三选一必须选一位（没有候选时不会弹本浮层），Esc 不关
                return;
            }
            if (_skillOpen)
            {
                // 技能三选一必须选一个，Esc 不关
                return;
            }
            BackToMenu();
        }
    }

    /// <summary>离开战斗回主菜单（Esc / 结算浮层「返回主菜单」）。</summary>
    public void BackToMenu()
    {
        TinyLog.Info("Battle", "离开战斗，返回主菜单");
        UIManager.ShowPanel<MainMenuPanel>();
        QueueFree();
    }
}
