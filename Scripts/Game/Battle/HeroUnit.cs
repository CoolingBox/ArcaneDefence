// 文件：HeroUnit.cs
// 描述：上阵英雄单位（战斗原型）：立绘 + 生命值 + 自动攻击 + 受击 + 阵亡与重生。
//       站位由 BattleScene 传入（脚底中心世界坐标）；原画朝左，统一 FlipH 朝右。
//       攻击：每 HeroAttackInterval 秒起手，HeroCastDelay 后从法杖位置放出一枚奥术飞弹（BattleScene.SpawnMissile）。
//       对空：普攻能否对空看 HeroCatalog.AttackIsRanged（远程普攻可打飞行怪、近战普攻不行）；索敌把 canHitAir 传给
//       BattleScene.FindTargetFor —— 对空标签挂在「这一下攻击/技能」上，所以近战英雄日后拿到的远程技能同样能打飞行怪。
//       受击：被史莱姆近战咬中掉血并闪白（受击色 >1 进 HDR）；血量归零 → 播 death、藏起立绘、站位上方显示「重生 x.xs」倒计时；
//       倒计时结束原地满血重生，短暂无敌（半透明闪烁、期间不吃伤害）。
//       头顶血条用 _Draw 自绘：>55% 绿、30~55% 黄、<30% 红；血条左侧显示 Lv.N，血条上方细蓝条为护身符文护盾。
//       局内等级：独立经验（击杀分配在 BattleScene）；每级 伤害 +8% / 最大生命 +6%（同步回血）/ 射程 +1%；
//       3/6/9/12/15 级各触发一次技能三选一（BattleScene.QueueSkillChoice → BattleSkillChoice 浮层），弹出即暂停。
//       技能（28 个，见 SkillCatalog）：学技能时经 HookCatalog.ForSkill 把 Effect 映射成绑定本英雄的 Hooks 触发器——
//       霜环 / 炎爆 / 雷罚听 HeroAttackHit、回响听 HeroAttackCast、护盾听 MonsterReachedCore、陨星听 BeforeHeroAttack（接管普攻，带冷却）。
//       本类只在出手 / 命中 / 施法时机派发钩子与注册触发器，不再按技能 id / Effect 写结算；技能对空由各自 CanHitAir 标签决定。
//       局外英雄天赋（N2，每英雄一页，见 TalentCatalog）：Setup 末尾 ApplyHeroTalents 在基础值上叠一次——
//       攻击 +4%/级、最大生命 +5%/级、受伤 -4%/级、攻速 +4%/级、攻击距离 +5%/级、重量 +10%/级、重生时间 -8%/级、
//       开场护盾 +6/级；经验 +10%/级 由 BattleScene.AwardXp 按 HeroId 读。全局天赋的陨星冷却在出手处读。
//       局外装备（N3，EquipCatalog）：_equip = 该英雄 6 槽装备加成合计（BattleScene.EquipOf 缓存）；RefreshEquipment 同时重挂传说特效触发器（嗜血 / 雷罚）；攻击 / 攻速 / 射程 / 重量 /
//       重生 / 精英伤 / 陨星冷却都在属性或出手处动态读（换装后下次出手即生效）；最大生命按 `_equipHpPct` 差值在 RefreshEquipment 里调整。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class HeroUnit : Node2D
{
    private BattleScene _battle;
    private string _heroId = "";
    private string _name = "";
    private HeroVisual _visual;
    private AnimatedSprite2D _sprite;
    private Label _respawnLabel;
    private ShaderMaterial _unitMat;        // 立绘 unit_fx shader（受击闪白 / 施法提亮 / 无敌冷色）
    private FxQuad _groundAura;             // 脚下职业色法阵（aura_ground）
    private FxQuad _shieldBubble;           // 护盾气泡（shield_bubble；仅 _shield > 0 显示）

    private float _maxHp = BattleTuning.HeroMaxHp;
    private float _trailHp;
    private float _trailDelay;
    private float _hp = BattleTuning.HeroMaxHp;
    private bool _alive = true;
    private float _respawnTime = BattleTuning.HeroRespawnTime;   // 本英雄的重生时长（秒）：HeroCatalog.RespawnTime 基础值（可被天赋减免，不夹下限）
    private float _respawnTimer;
    private float _deathHideTimer;
    private float _invincibleTimer;
    private float _hitKick;
    private float _flashTimer;

    private float _attackTimer = BattleTuning.HeroAttackInterval * 0.6f;
    private float _attackRange = BattleTuning.DefaultAttackRange;      // 攻击距离（远程射程 / 近战攻击范围，每级 +1%）
    private int _attackMaxTargets = 1;      // 普攻一次最多伤害几个目标（远程 1；近战 1~3）
    private int _blockCount = 1;            // 阻挡人数（远程 1；近战 1~3）
    private bool _isMelee;                  // 近战普攻：瞬发近战挥砍，打不到飞行怪
    // —— 英雄差异化普攻（N4，2026-12-24；Setup 时从 HeroCatalog 读，全部 [PLACEHOLDER · 待 autoplay 校准]）——
    private float _baseAttackDamage = BattleTuning.HeroAttackDamage;     // 每段基础伤害（Lv.1，未计加成）
    private float _baseAttackInterval = BattleTuning.HeroAttackInterval; // 基础出手间隔（秒）
    private string _attackKind = "bolt";    // bolt / pierce / volley / frost / chain / heal / melee / combo / wave
    private int _attackCount = 1;           // 穿透数 / 齐射数 / 连锁跳数 / 连击段数 / 剑气穿透数
    private float _attackFalloff = 1f;      // 后续段 / 跳 / 穿透的伤害倍率（1 = 不衰减）
    private float _attackSlow = 1f;         // 命中后目标移速倍率（1 = 不减速）
    private float _attackSlowTime;          // 命中减速持续（秒）
    private float _healRatio;               // 治疗弹：治疗量 = 本次伤害 × 此值
    private float _homeX;                   // 自动站位目标槽 x（由 BattleScene.ArrangeHeroes 写入）
    private bool _frontLine = true;          // 自动站位线（2026-12-26）：true = 上前线（更靠前、更早接触怪物）/ false = 后排；读 HeroInfo.Line
    private int _configOrder;                // 配置顺序（HeroInfo.UnlockOrder = ArcaneHeroConfig 行序）：同线内靠前者优先占更极端的槽
    private float _weight = 1f;             // 重量：对抗击退（实际击退 = 魔物基础击退 × 魔物重量 ÷ 本重量）
    private float _knockRemaining;          // 剩余击退滑退距离（>0 时以 HeroKnockbackSpeed 向左滑退）
    private float _staggerTimer;            // 失衡剩余时间（秒）：被击退后短暂不出手、不施法
    private float _attackInterval = BattleTuning.HeroAttackInterval;   // 实际出手间隔（秒）：受攻速加成影响（商店迅捷卷轴/沙漏）
    private float _attackSpeedMul = 1f;
    private float _damageMul = 1f;          // 伤害倍率（余烬棱镜 / 力量药剂叠加）
    private float _damageTakenMul = 1f;     // 承受伤害倍率（荆棘徽记减免）
    private bool _basicAttackCanHitAir;     // 普攻能否对空：由 HeroCatalog 的 AttackIsRanged 决定（远程能对空、近战不能）；技能各自带对空标签，不走这里
    private string _attackAnim = "atk";     // 普攻动画名（HeroCatalog.AttackAnim；素材命名不统一）
    private bool _casting;
    private float _castElapsed;
    private bool _castFired;
    private bool _castIsMeteor;             // 本次起手按陨星结算（远程终极技，可对空）
    // —— 连击（combo）与回响（echo）——
    private int _comboLeft;                 // 连击剩余段数
    private float _comboTimer;              // 下一段倒计时（秒）
    private Monster _comboTarget;           // 连击当前目标（死了会重新找射程内最近的）
    private Monster _echoTarget;            // 本次出手的主目标（回响触发器的 EchoTarget；普攻形态出手时写入）

    // —— 局内等级 / 技能 ——
    private int _level = 1;
    private float _levelXp;                 // 当前等级内已攒经验
    private float _levelDamageMul = 1f;     // 等级带来的伤害倍率（每级 ×1.08）
    private float _shield;                  // 护身符文护盾（先于生命抵挡伤害）
    private float _shieldCap = 24f;         // 当前护盾上限（取已学 ward 技能里最大的 WardShieldCap；兜底 24）
    private float _wardStart;               // 英雄天赋「守护结界」开局自带的护盾值（日志用）
    private EquipBonuses _equip = new EquipBonuses();   // 该英雄当前装备加成合计（6 槽；RefreshEquipment 刷新）
    private float _equipHpPct;              // 已乘进 _maxHp 的装备生命加成（换装时按新旧差值调整最大生命 / 当前生命）
    private readonly HashSet<string> _skills = new HashSet<string>();

    public bool IsAlive
    {
        get { return _alive; }
    }

    public float Hp
    {
        get { return _hp; }
    }

    public float MaxHp
    {
        get { return _maxHp; }
    }

    public string HeroId
    {
        get { return _heroId; }
    }

    public string HeroName
    {
        get { return _name; }
    }

    /// <summary>局内等级（1~15）。</summary>
    public int Level
    {
        get { return _level; }
    }

    /// <summary>当前护甲（固定减伤点数；来自装备，RefreshEquipment 刷新）。</summary>
    public float Armor
    {
        get
        {
            if (_equip == null)
            {
                return 0f;
            }
            return _equip.ArmorFlat;
        }
    }

    /// <summary>当前护盾值（护身符文）。</summary>
    public float Shield
    {
        get { return _shield; }
    }

    /// <summary>已学技能 id 集合（SkillCatalog.RollOffers 读取）。</summary>
    public HashSet<string> Skills
    {
        get { return _skills; }
    }

    /// <summary>攻击距离（远程 = 普攻射程 / 近战 = 近战攻击范围；随等级 +1%/级；再乘装备射程加成）。</summary>
    public float AttackRange
    {
        get { return _attackRange * (1f + _equip.RangePct); }
    }

    /// <summary>普攻一次最多伤害几个目标。</summary>
    public int AttackMaxTargets
    {
        get { return _attackMaxTargets; }
    }

    /// <summary>阻挡人数：同时最多挡几只地面怪。</summary>
    public int BlockCount
    {
        get { return _blockCount; }
    }

    /// <summary>普攻是否为近战（近战普攻走瞬发挥砍，不可对空）。</summary>
    public bool IsMelee
    {
        get { return _isMelee; }
    }

    /// <summary>自动站位线（HeroInfo.Line）：true = 上前线（更靠前、更早接触怪物）/ false = 后排。</summary>
    public bool IsFrontLine
    {
        get { return _frontLine; }
    }

    /// <summary>配置顺序（HeroInfo.UnlockOrder = Excel 英雄表行序）：同线内按它排，靠前者优先占更极端的槽。</summary>
    public int ConfigOrder
    {
        get { return _configOrder; }
    }

    /// <summary>自动站位的目标槽 x（阵型槽；被击退后英雄会走回这里）。</summary>
    public float HomeX
    {
        get { return _homeX; }
    }

    /// <summary>重量：对抗击退（越重被击退越少）；含装备重量加成。</summary>
    public float Weight
    {
        get { return _weight * (1f + _equip.WeightPct); }
    }

    /// <summary>装备加成一览（界面 / 日志用）。</summary>
    public EquipBonuses EquipBonus
    {
        get { return _equip; }
    }

    /// <summary>BattleScene.ArrangeHeroes 写入新的目标槽。</summary>
    public void SetHomeX(float x)
    {
        _homeX = x;
    }

    /// <summary>立即落到当前目标槽（新上阵 / 重生时用；老英雄走位不瞬移）。</summary>
    public void SnapToHome()
    {
        _knockRemaining = 0f;
        _staggerTimer = 0f;
        Position = new Vector2(_homeX, BattleTuning.GroundY);
    }

    /// <summary>
    /// 被魔物近战命中附带击退：实际击退 = baseKnockback × attackerWeight ÷ 自身重量（上限 HeroKnockbackMax）；
    /// 低于 HeroKnockbackMin 视为重量完全扛住（不滑退、不打断、不失衡）。
    /// 有效时：向左滑退（HeroKnockbackSpeed）、打断施法并失衡 HeroKnockStaggerTime 秒，滑退结束后自动走回站位槽。
    /// </summary>
    public void ApplyKnockback(string sourceName, float baseKnockback, float attackerWeight)
    {
        if (!_alive || _battle == null || _battle.Paused || baseKnockback <= 0f)
        {
            return;
        }
        float myWeight = Weight;
        float distance = baseKnockback * attackerWeight / Mathf.Max(0.1f, myWeight);
        if (distance > BattleTuning.HeroKnockbackMax)
        {
            distance = BattleTuning.HeroKnockbackMax;
        }
        if (distance < BattleTuning.HeroKnockbackMin)
        {
            return;   // 重量完全扛住：不位移、不失衡
        }
        _knockRemaining += distance;
        _casting = false;
        _castFired = false;
        _staggerTimer = BattleTuning.HeroKnockStaggerTime;
        if (distance >= BattleTuning.KnockbackLogMin)
        {
            TinyLog.Info("Battle", "击退：" + sourceName + "（重 " + attackerWeight.ToString("0.#") + "）命中 " + _name
                + "（重 " + myWeight.ToString("0.#") + "）：打退 " + distance.ToString("0.#") + "px（失衡 "
                + BattleTuning.HeroKnockStaggerTime + " 秒，随后自动走回站位）");
        }
    }

    /// <summary>每帧位移：先结算击退滑退，再朝 _homeX 自动走位（被击退 / 阵亡补位 / 招募重排后归位）。</summary>
    private void UpdatePosition(float dt)
    {
        if (_knockRemaining > 0f)
        {
            float step = BattleTuning.HeroKnockbackSpeed * dt;
            if (step > _knockRemaining)
            {
                step = _knockRemaining;
            }
            float nx = Position.X - step;
            if (nx <= BattleTuning.HeroMinX)
            {
                nx = BattleTuning.HeroMinX;
                _knockRemaining = 0f;
            }
            else
            {
                _knockRemaining -= step;
            }
            Position = new Vector2(nx, Position.Y);
            return;
        }
        float dx = _homeX - Position.X;
        if (Mathf.Abs(dx) <= BattleTuning.HeroRepositionStopEps)
        {
            if (dx != 0f)
            {
                Position = new Vector2(_homeX, Position.Y);
            }
            return;
        }
        float move = BattleTuning.HeroRepositionSpeed * dt;
        if (move > Mathf.Abs(dx))
        {
            move = Mathf.Abs(dx);
        }
        Position = new Vector2(Position.X + Mathf.Sign(dx) * move, Position.Y);
    }

    /// <summary>本英雄阵亡后的重生时长（秒）：基础重生（英雄表 × 天赋 / 商店）再乘装备「重生 -X%」，不低于 5 秒。</summary>
    public float RespawnTime
    {
        get { return Mathf.Max(5f, _respawnTime * (1f - Mathf.Min(0.6f, _equip.RespawnPct))); }
    }

    /// <summary>普攻能否对空（远程普攻 true / 近战普攻 false）。只约束普攻；日后的技能按技能自己的对空标签索敌。</summary>
    public bool BasicAttackCanHitAir
    {
        get { return _basicAttackCanHitAir; }
    }

    /// <summary>当前单发伤害（基础英雄伤害 × 商店伤害倍率 × 等级伤害倍率 × 装备攻击加成）。</summary>
    public float AttackDamage
    {
        get { return _baseAttackDamage * _damageMul * _levelDamageMul * (1f + _equip.AtkPct); }
    }

    /// <summary>对指定目标的实际伤害：普攻伤害 × （目标为精英 / Boss 时乘装备「精英克星」加成）。</summary>
    public float DamageAgainst(Monster target)
    {
        return AttackDamage * DamageMultiplierAgainst(target);
    }

    /// <summary>目标为精英 / Boss 时的装备加伤倍率（穿透 / 连锁 / 剑气逐目标结算时用）。</summary>
    public float DamageMultiplierAgainst(Monster target)
    {
        if (target != null && target.IsEliteOrBoss && _equip.EliteDmgPct > 0f)
        {
            return 1f + _equip.EliteDmgPct;
        }
        return 1f;
    }

    /// <summary>暴击率（0..1；装备「暴击率」词条 + 传说破界 +5%）。</summary>
    public float CritChance
    {
        get { return Mathf.Clamp(_equip.CritRatePct, 0f, 1f); }
    }

    /// <summary>暴击伤害倍率（基础 150% + 装备「暴击伤害」）。</summary>
    public float CritDamageMultiplier
    {
        get { return BattleTuning.CritBaseMultiplier + _equip.CritDmgPct; }
    }

    /// <summary>技能伤害倍率（装备「技能增幅」：炎爆 / 陨星 / 回响 / 雷罚等技能结算）。</summary>
    public float SkillPowerMul
    {
        get { return 1f + _equip.SkillPct; }
    }

    /// <summary>陨星冷却倍率（Hooks 动作 MeteorStrike 用）：全局天赋「奥术精通」× 装备「陨星冷却 -%」，最低 TalentSkillCdMinMul（30%）。</summary>
    public float MeteorCooldownMul
    {
        get
        {
            if (_battle == null)
            {
                return 1f;
            }
            float cdMul = (1f - _battle.GlobalTalentValue("g_skill_cd")) * (1f - Mathf.Min(0.6f, _equip.MeteorCdPct));
            if (cdMul < BattleTuning.TalentSkillCdMinMul)
            {
                cdMul = BattleTuning.TalentSkillCdMinMul;
            }
            return cdMul;
        }
    }

    /// <summary>本次出手的主目标（回响触发器 EchoAttack 读取 / 写回：主目标被打死后换成下一个目标，供后续回响继续打）。</summary>
    public Monster EchoTarget
    {
        get { return _echoTarget; }
        set { _echoTarget = value; }
    }

    /// <summary>
    /// 暴击判定（2026-12-26）：按装备暴击率掷骰，暴击时把 baseDamage 乘暴击倍率并返回 crit = true（跳字金色 + 「!」）。
    /// 普通攻击各形态在「出手 / 命中」处调用；技能伤害不吃暴击，改吃 SkillPowerMul。
    /// </summary>
    public float ApplyCrit(float baseDamage, out bool crit)
    {
        float chance = CritChance;
        crit = chance > 0f && GD.Randf() < chance;
        if (crit)
        {
            return baseDamage * CritDamageMultiplier;
        }
        return baseDamage;
    }

    /// <summary>普攻形态（bolt / pierce / volley / frost / chain / heal / melee / combo / wave）。</summary>
    public string AttackKind
    {
        get { return _attackKind; }
    }

    /// <summary>命中减速后的移速倍率（1 = 不减速；冰弹用）。</summary>
    public float AttackSlow
    {
        get { return _attackSlow; }
    }

    /// <summary>命中减速持续（秒）。</summary>
    public float AttackSlowTime
    {
        get { return _attackSlowTime; }
    }

    /// <summary>治疗弹：治疗量 = 本次伤害 × 此值（0 = 不治疗）。</summary>
    public float HealRatio
    {
        get { return _healRatio; }
    }

    /// <summary>当前是否处于狂暴模式（= 夜晚；白天 false，天亮恢复常规）。</summary>
    private bool IsBerserkMode
    {
        get { return _battle != null && _battle.IsBerserk; }
    }

    /// <summary>当前实际出手间隔：基础间隔（商店 / 天赋攻速）× 装备攻速加成 × 狂暴模式攻速倍率。</summary>
    private float AttackIntervalNow
    {
        get
        {
            float interval = _attackInterval / (1f + _equip.AspdPct);
            if (IsBerserkMode)
            {
                interval *= BattleTuning.BerserkHeroAttackIntervalMul;
            }
            return interval;
        }
    }

    /// <summary>当前出手前摇（远程飞弹出膛 / 近战挥砍生效前的起手时长）。</summary>
    private float CastDelayNow
    {
        get { return BattleTuning.HeroCastDelay * (IsBerserkMode ? BattleTuning.BerserkHeroCastTimeMul : 1f); }
    }

    /// <summary>当前出手占用时长（到点回待机并起算下一次间隔）。</summary>
    private float CastDurationNow
    {
        get { return BattleTuning.HeroCastDuration * (IsBerserkMode ? BattleTuning.BerserkHeroCastTimeMul : 1f); }
    }

    /// <summary>
    /// 刷新装备加成（Setup 末尾 + 局内换装后由 BattleScene.ReloadMetaAndApplyEquipment 调用）。
    /// 攻击 / 攻速 / 射程 / 重量 / 重生 / 精英伤 / 陨星冷却走动态读取，这里只结算最大生命差值：
    /// 新最大生命 = 去掉旧装备生命加成后的基础值 × (1 + 新加成)；升则同步回血、降则只夹当前生命。
    /// </summary>
    public void RefreshEquipment()
    {
        if (_battle == null)
        {
            return;
        }
        EquipBonuses b = _battle.EquipOf(_heroId);
        if (b == null)
        {
            b = new EquipBonuses();
        }
        if (!Mathf.IsEqualApprox(b.HpPct, _equipHpPct))
        {
            float baseMax = _maxHp / (1f + _equipHpPct);
            float newMax = baseMax * (1f + b.HpPct);
            float delta = newMax - _maxHp;
            _maxHp = newMax;
            if (delta > 0f)
            {
                _hp = Mathf.Min(_maxHp, _hp + delta);
            }
            else
            {
                _hp = Mathf.Min(_hp, _maxHp);
            }
            _equipHpPct = b.HpPct;
            QueueRedraw();
        }
        _equip = b;
        // Hooks：先摘掉本英雄旧的传说触发器，再按新装备的传说特效 key 重挂（嗜血 MonsterKilled / 雷罚 HeroAttackHit；破界是纯属性不走触发器）
        if (_battle != null && _battle.Hooks != null)
        {
            _battle.Hooks.UnregisterHeroSource(this, HookCatalog.IdLegendPrefix);
            _battle.Hooks.RegisterAll(HookCatalog.ForLegendary(b.LegendaryKeys, this));
        }
        if (!b.IsEmpty)
        {
            TinyLog.Info("Battle", "装备加成：" + _name + " ← " + EquipCatalog.DescribeBonuses(b) + "（最大生命 " + _maxHp.ToString("0.#")
                + " / 护甲 " + Armor.ToString("0.#") + " / 伤害 " + AttackDamage.ToString("0.#") + " / 间隔 " + AttackIntervalNow.ToString("0.00") + "s / 射程 "
                + AttackRange.ToString("0") + " / 重量 " + Weight.ToString("0.##") + " / 重生 " + RespawnTime.ToString("0.#") + "s"
                + " / 精英伤 +" + (b.EliteDmgPct * 100f).ToString("0.#") + "% / 陨星冷却 -" + (b.MeteorCdPct * 100f).ToString("0.#") + "%）");
        }
    }

    public bool HasSkill(string id)
    {
        return _skills.Contains(id);
    }

    /// <summary>学习技能（技能三选一选定后由 BattleScene 调用）：把技能的 Effect 经 HookCatalog 映射成绑定本英雄的触发器挂上总线。</summary>
    public void LearnSkill(string id)
    {
        if (id == null || id == "")
        {
            return;
        }
        if (!_skills.Add(id))
        {
            return;
        }
        if (_battle != null && _battle.Hooks != null)
        {
            SkillDef def = SkillCatalog.Find(id);
            if (def != null)
            {
                _battle.Hooks.RegisterAll(HookCatalog.ForSkill(def, this));
            }
            HookContext ctx = new HookContext();
            ctx.Hero = this;
            ctx.ItemId = id;
            _battle.Hooks.Emit(HookEvent.SkillLearned, ctx);
        }
    }

    /// <summary>护身符文 / 守护誓约等 ward 类技能的护盾：累加但不超上限（cap &gt; 0 时同时抬高上限；0 = 沿用当前上限）。</summary>
    public void AddShield(float amount, float cap)
    {
        if (amount <= 0f)
        {
            return;
        }
        if (cap > _shieldCap)
        {
            _shieldCap = cap;
        }
        _shield = Mathf.Min(_shieldCap, _shield + amount);
        QueueRedraw();
    }

    /// <summary>
    /// 获得经验并结算升级（经验分配份额由 BattleScene.AwardXp 决定）。可连升多级；
    /// 每次升到 3 的倍数级（3/6/9/12/15）通知 BattleScene 排入技能三选一队列。
    /// </summary>
    public void AddXp(float amount)
    {
        if (amount <= 0f || _level >= BattleTuning.HeroMaxLevel)
        {
            return;
        }
        _levelXp += amount;
        while (_level < BattleTuning.HeroMaxLevel && _levelXp >= BattleTuning.XpToNext(_level))
        {
            _levelXp -= BattleTuning.XpToNext(_level);
            LevelUp();
        }
    }

    private void LevelUp()
    {
        _level++;
        _levelDamageMul *= 1f + BattleTuning.LevelDamagePerLevel;
        float oldMax = _maxHp;
        _maxHp *= 1f + BattleTuning.LevelHpPerLevel;
        _hp = Mathf.Min(_maxHp, _hp + (_maxHp - oldMax));
        _attackRange *= 1f + BattleTuning.LevelRangePerLevel;
        QueueRedraw();
        TinyLog.Info("Battle", "升级：" + _name + " 升到 Lv." + _level + "（伤害 ×" + _levelDamageMul.ToString("0.00")
            + "，最大生命 " + _maxHp.ToString("0.#") + "，射程 " + _attackRange.ToString("0.#") + "）");
        if (_battle != null && _battle.Hooks != null)
        {
            HookContext ctx = new HookContext();
            ctx.Hero = this;
            ctx.IntValue = _level;
            _battle.Hooks.Emit(HookEvent.HeroLevelUp, ctx);
        }
        if (_battle != null && _level % BattleTuning.SkillChoiceEveryLevels == 0)
        {
            _battle.QueueSkillChoice(this, _level);
        }
    }

    /// <summary>商店「增强英雄 / 遗物」：伤害 +percent（0.15 = +15%）。</summary>
    public void AddDamagePercent(float percent)
    {
        _damageMul += percent;
    }

    /// <summary>商店「增强英雄 / 遗物」：攻速 +percent（0.10 = +10%，出手间隔按倍率缩短）。</summary>
    public void AddAttackSpeedPercent(float percent)
    {
        _attackSpeedMul += percent;
        _attackInterval = _baseAttackInterval / _attackSpeedMul;
    }

    /// <summary>
    /// 诅咒遗物「血契秘石」：最大生命 ×mul（mul &lt; 1 缩小；当前生命夹到新上限）。
    /// 之后换装走 RefreshEquipment 的「去旧装备百分比 → 乘新装备百分比」差值，基数已含本诅咒倍率，不会被洗掉。
    /// </summary>
    public void ShrinkMaxHp(float mul)
    {
        if (mul <= 0f || mul >= 1f)
        {
            return;
        }
        _maxHp = Mathf.Max(1f, _maxHp * mul);
        if (_hp > _maxHp)
        {
            _hp = _maxHp;
        }
        QueueRedraw();
    }

    /// <summary>
    /// 诅咒遗物「血契秘石」②：伤害 ×mul（mul &lt; 1 缩小；直接乘 `_damageMul`，普攻 / 回响 / 溅射 / 陨星等所有由攻击力衍生的伤害一起缩）。
    /// </summary>
    public void ShrinkDamage(float mul)
    {
        if (mul <= 0f || mul >= 1f)
        {
            return;
        }
        _damageMul *= mul;
    }

    /// <summary>商店：最大生命 +amount；healSame 为 true 时同步回复等量生命。</summary>
    public void AddMaxHp(float amount, bool healSame)
    {
        _maxHp += amount;
        if (healSame)
        {
            Heal(amount);
        }
        QueueRedraw();
    }

    /// <summary>商店「回复」：治疗 amount 点生命，不超过上限。</summary>
    public void Heal(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }
        float before = _hp;
        _hp = Mathf.Min(_maxHp, _hp + amount);
        float gained = _hp - before;
        if (gained >= 1f && _battle != null)
        {
            _battle.SpawnDamageNumber(new Vector2(Position.X + GD.Randf() * 14f - 7f, Position.Y - 72f), Mathf.Round(gained), DamageStyle.Heal);
        }
        QueueRedraw();
    }

    /// <summary>商店遗物「荆棘徽记」：承受伤害 -percent（0.15 = -15%）。</summary>
    public void AddDamageTakenReduction(float percent)
    {
        _damageTakenMul *= Mathf.Max(0f, 1f - percent);
    }

    /// <summary>商店「复苏之泉」：重生时间 -seconds（本局可用；阵亡倒计时进行中也会同步缩短）。</summary>
    public void ReduceRespawnTime(float seconds)
    {
        _respawnTime = Mathf.Max(5f, _respawnTime - seconds);
        if (!_alive && _respawnTimer > 0f)
        {
            _respawnTimer = Mathf.Max(0.1f, _respawnTimer - seconds);
        }
    }

    /// <summary>由 BattleScene 在 AddChild 之后调用；slotPos = 脚底中心的世界坐标。</summary>
    public void Setup(BattleScene battle, string heroId, Vector2 slotPos)
    {
        _battle = battle;
        _heroId = heroId;
        Position = slotPos;
        _homeX = slotPos.X;

        // 每英雄不同重生时间（HeroCatalog.RespawnTime）；查不到用 BattleTuning.HeroRespawnTime 兜底。
        // 这里不夹硬下限：局外天赋的「重生减免」会在这个基础值上继续往下减。
        HeroInfo info = HeroCatalog.Find(heroId);
        _name = heroId;
        if (info != null)
        {
            _name = info.Name;
        }
        if (info != null && info.RespawnTime > 0f)
        {
            _respawnTime = info.RespawnTime;
        }
        if (info != null)
        {
            _frontLine = info.Line == "front" ? true : (info.Line == "back" ? false : !info.AttackIsRanged);
            _configOrder = info.UnlockOrder;
        }
        else
        {
            _frontLine = true;
            _configOrder = 0;
        }
        _basicAttackCanHitAir = info != null && info.AttackIsRanged;
        if (info != null && info.AttackAnim != null && info.AttackAnim != "")
        {
            _attackAnim = info.AttackAnim;
        }
        if (info != null)
        {
            _attackRange = info.AttackRange;
            _attackMaxTargets = info.AttackMaxTargets;
            _blockCount = info.BlockCount;
            _isMelee = !info.AttackIsRanged;
            if (info.Weight > 0f)
            {
                _weight = info.Weight;
            }
            // 英雄差异化（N4）：基础生命 / 每段伤害 / 出手间隔 / 普攻形态与形态参数；缺省值退回灰须法师基准
            if (info.BaseHp > 0f)
            {
                _maxHp = info.BaseHp;
                _hp = _maxHp;
            }
            if (info.AttackDamage > 0f)
            {
                _baseAttackDamage = info.AttackDamage;
            }
            if (info.AttackInterval > 0f)
            {
                _baseAttackInterval = info.AttackInterval;
            }
            _attackInterval = _baseAttackInterval;
            _attackTimer = _baseAttackInterval * 0.6f;
            if (info.AttackKind != null && info.AttackKind != "")
            {
                _attackKind = info.AttackKind;
            }
            if (info.AttackCount > 0)
            {
                _attackCount = info.AttackCount;
            }
            if (info.AttackFalloff > 0f)
            {
                _attackFalloff = info.AttackFalloff;
            }
            if (info.AttackSlow > 0f)
            {
                _attackSlow = info.AttackSlow;
            }
            if (info.AttackSlowTime > 0f)
            {
                _attackSlowTime = info.AttackSlowTime;
            }
            if (info.HealRatio > 0f)
            {
                _healRatio = info.HealRatio;
            }
        }

        _visual = HeroCatalog.Visual(heroId);
        string framesPath = "res://Resources/Art/Characters/hero/" + heroId + "/" + heroId + "_frames.tres";
        SpriteFrames frames = ResourceLoader.Load<SpriteFrames>(framesPath);
        if (frames == null)
        {
            TinyLog.Error("Battle", "英雄动画资源缺失: " + framesPath);
        }
        else
        {
            _sprite = new AnimatedSprite2D();
            _sprite.SpriteFrames = frames;
            _sprite.Centered = true;
            _sprite.FlipH = true;    // 原画朝左，站左侧要朝右打
            _sprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            float worldScale = BattleTuning.WorldScale;
            _sprite.Scale = new Vector2(_visual.DisplayScale * worldScale, _visual.DisplayScale * worldScale);
            // FlipH 后水平镜像：节点 x = 站位 x + 偏移（center_offset_x / foot_offset_y 与缩放一起乘世界倍率）
            _sprite.Position = new Vector2(_visual.CenterOffsetX * worldScale, -_visual.FootOffsetY * worldScale);
            PlayAnim("idle");
            AddChild(_sprite);

            // —— 特效层（2026-12-23）：立绘 unit_fx + 脚下职业色法阵 + 护盾气泡 ——
            Color heroFx = FxPalette.HeroColor(heroId);
            Shader unitShader = ResourceLoader.Load<Shader>("res://Resources/Shaders/unit_fx.gdshader");
            if (unitShader != null)
            {
                _unitMat = new ShaderMaterial();
                _unitMat.Shader = unitShader;
                _unitMat.SetShaderParameter("aura_color", heroFx);
                _unitMat.SetShaderParameter("state_tint", new Color(1.32f, 0.76f, 0.64f, 1f));
                _sprite.Material = _unitMat;
            }
            _groundAura = new FxQuad();
            _groundAura.Setup("res://Resources/Shaders/aura_ground.gdshader", new Vector2(112f, 40f), heroFx, new Vector2(0f, -3f));
            AddChild(_groundAura);
            MoveChild(_groundAura, 0);   // 法阵画在立绘下面
            _shieldBubble = new FxQuad();
            _shieldBubble.Setup("res://Resources/Shaders/shield_bubble.gdshader", new Vector2(104f, 118f), new Color(0.55f, 0.86f, 1.30f), new Vector2(0f, -46f));
            _shieldBubble.Visible = false;
            AddChild(_shieldBubble);
        }

        // 阵亡倒计时字：站位上方（12px 主题字 + 投影；WorldScale=3 时英雄本体 84px 高，字放在 -118）
        _respawnLabel = UIKit.MakeLabel("", 12, "MutedLabel", UIThemeManager.Current.Title, null, true);
        UIKit.Place(_respawnLabel, -60f, -118f, 120f, 16f, HorizontalAlignment.Center);
        _respawnLabel.Visible = false;
        AddChild(_respawnLabel);

        // 局外英雄天赋：基础属性就位后叠一次（每局新实例 / 招募上阵都走这里）；随后刷新局外装备加成
        ApplyHeroTalents();
        RefreshEquipment();
    }

    /// <summary>
    /// 局外英雄天赋（英雄页 9 节点）：在基础值上叠加一次。数值 = 等级 × ValuePerLevel（TalentCatalog.Value，未投入为 0）。
    /// 经验加成不在这里改属性（AwardXp 每次分配时按 HeroId 读）；重生时间不夹 5 秒以下的下限保护。
    /// </summary>
    private void ApplyHeroTalents()
    {
        if (_battle == null)
        {
            return;
        }
        bool any = false;
        float atk = _battle.HeroTalentValue(_heroId, "h_atk");
        if (atk > 0f)
        {
            _damageMul += atk;
            any = true;
        }
        // 全局天赋「英雄体魄」：全体英雄最大生命 +6%/级（先于英雄自身 h_hp 乘算）
        float vigor = _battle.GlobalTalentValue("g_hero_vigor");
        if (vigor > 0f)
        {
            _maxHp *= 1f + vigor;
            _hp = _maxHp;
            any = true;
        }
        float hp = _battle.HeroTalentValue(_heroId, "h_hp");
        if (hp > 0f)
        {
            _maxHp *= 1f + hp;
            _hp = _maxHp;
            any = true;
        }
        float guard = _battle.HeroTalentValue(_heroId, "h_guard");
        if (guard > 0f)
        {
            _damageTakenMul *= Mathf.Max(0.1f, 1f - guard);
            any = true;
        }
        float aspd = _battle.HeroTalentValue(_heroId, "h_aspd");
        if (aspd > 0f)
        {
            _attackSpeedMul += aspd;
            _attackInterval = _baseAttackInterval / _attackSpeedMul;
            any = true;
        }
        float range = _battle.HeroTalentValue(_heroId, "h_range");
        if (range > 0f)
        {
            _attackRange *= 1f + range;
            any = true;
        }
        float weight = _battle.HeroTalentValue(_heroId, "h_weight");
        if (weight > 0f)
        {
            _weight *= 1f + weight;
            any = true;
        }
        float xp = _battle.HeroTalentValue(_heroId, "h_xp");
        if (xp > 0f)
        {
            any = true;
        }
        float respawn = _battle.HeroTalentValue(_heroId, "h_respawn");
        if (respawn > 0f)
        {
            _respawnTime = Mathf.Max(5f, _respawnTime * (1f - Mathf.Min(0.6f, respawn)));
            any = true;
        }
        _wardStart = _battle.HeroTalentValue(_heroId, "h_ward");
        if (_wardStart > 0f)
        {
            AddShield(_wardStart, 0f);
            any = true;
        }
        if (any)
        {
            TinyLog.Info("Battle", "英雄天赋：" + _name + " 生命 " + _maxHp.ToString("0.#") + " / 伤害 ×" + _damageMul.ToString("0.00")
                + " / 攻速 ×" + _attackSpeedMul.ToString("0.00") + " / 射程 " + _attackRange.ToString("0") + " / 受伤 ×"
                + _damageTakenMul.ToString("0.00") + " / 重量 " + _weight.ToString("0.##") + " / 重生 " + _respawnTime.ToString("0.#")
                + "s / 护盾 " + _wardStart.ToString("0") + " / 经验 ×" + (1f + xp).ToString("0.00"));
        }
    }

    /// <summary>受击立绘微后坐：只挪 AnimatedSprite2D 的本地偏移 _hitKick，绝不动英雄节点 Position（位置/阻挡/索敌不变）。</summary>
    private void UpdateHitKick(float dt)
    {
        if (_sprite == null || _visual == null)
        {
            return;
        }
        if (Mathf.Abs(_hitKick) > 0.05f)
        {
            _hitKick = Mathf.MoveToward(_hitKick, 0f, 60f * dt);
        }
        else
        {
            _hitKick = 0f;
        }
        float worldScale = BattleTuning.WorldScale;
        float baseX = _visual.CenterOffsetX * worldScale;
        float baseY = -_visual.FootOffsetY * worldScale;
        _sprite.Position = new Vector2(baseX + _hitKick, baseY);
    }

    private void UpdateHpTrail(float dt)
    {
        if (_trailHp < _hp || _maxHp <= 0f)
        {
            _trailHp = _hp;
        }
        if (_trailHp > _maxHp)
        {
            _trailHp = _maxHp;
        }
        if (_trailHp > _hp)
        {
            if (_trailDelay > 0f)
            {
                _trailDelay -= dt;
            }
            else
            {
                _trailHp = Mathf.MoveToward(_trailHp, _hp, Mathf.Max(40f, _maxHp * 1.5f) * dt);
            }
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        // 暂停（商店 / 招募 / 技能三选一 / 结算）：受击闪白、重生倒计时、施法、冷却都冻结
        if (_battle != null && _battle.Paused)
        {
            return;
        }
        UpdateTint(dt);
        UpdateHpTrail(dt);
        UpdateHitKick(dt);
        QueueRedraw();
        if (!_alive)
        {
            UpdateDead(dt);
            return;
        }
        if (_battle == null)
        {
            return;
        }

        // 连击（combo）：起手后按 ComboHitInterval 逐段结算（暂停 / 阵亡时由上面的分支截断）
        if (_comboLeft > 0)
        {
            _comboTimer -= dt;
            if (_comboTimer <= 0f)
            {
                DoComboHit();
            }
        }

        // 位移：击退滑退 → 失衡 → 朝阵型槽自动走回；失衡中或尚未归位时不发起攻击
        UpdatePosition(dt);
        if (_staggerTimer > 0f)
        {
            _staggerTimer -= dt;
            return;
        }
        if (Mathf.Abs(Position.X - _homeX) > BattleTuning.HeroRepositionStopEps)
        {
            return;
        }

        if (_casting)
        {
            _castElapsed += dt;
            if (!_castFired && _castElapsed >= CastDelayNow)
            {
                _castFired = true;
                if (_castIsMeteor)
                {
                    // 陨星（BeforeHeroAttack 触发器接管，可对空；近战英雄拿到也能打飞行怪）：动作 MeteorStrike 负责落星与冷却
                    Monster meteorTarget = _battle.FindTargetFor(this, true);
                    if (meteorTarget != null)
                    {
                        bool takenOver = _battle.Hooks.EmitOverride(HookEvent.BeforeHeroAttack, this, meteorTarget);
                        if (!takenOver)
                        {
                            FireBasicAttack();
                        }
                    }
                }
                else
                {
                    // 普攻按本英雄形态分派（bolt / pierce / volley / frost / chain / heal / melee / combo / wave）
                    FireBasicAttack();
                }
            }
            if (_castElapsed >= CastDurationNow)
            {
                _casting = false;
                if (_sprite != null)
                {
                    PlayAnim("idle");
                }
                _attackTimer = Mathf.Max(0f, AttackIntervalNow - CastDurationNow);
            }
            return;
        }

        _attackTimer -= dt;
        if (_attackTimer > 0f)
        {
            return;
        }
        // 陨星就绪时这一下按「远程技能」索敌（可对空，近战英雄带陨星也能打飞行怪）；否则按普攻的对空标签索敌
        // 「就绪」= 总线里有一条绑定本英雄、冷却已好的 BeforeHeroAttack 触发器（陨星由 HookCatalog.ForSkill 注册）
        bool meteorReady = _battle.Hooks.HasReady(HookEvent.BeforeHeroAttack, this);
        bool seekCanHitAir = meteorReady ? true : _basicAttackCanHitAir;
        Monster pick = _battle.FindTargetFor(this, seekCanHitAir);
        if (pick == null)
        {
            _attackTimer = 0.1f;   // 攻击距离内没怪：不必每帧找，10 次/秒足够
            return;
        }
        _casting = true;
        _castElapsed = 0f;
        _castFired = false;
        _castIsMeteor = meteorReady;
        if (_sprite != null)
        {
            PlayAnim(_attackAnim);
        }
    }

    /// <summary>
    /// 立绘状态刷新（2026-12-23 接入 unit_fx shader）：受击闪白走 flash 参数（高亮白 >1.0 吃 HDR Glow），
    /// 重生无敌仍按旧法用 modulate 冷闪（shader 以 tex × COLOR 合成，modulate 仍然生效）；无敌 / 闪白时不互相打断。
    /// 刷新脚下法阵与护盾气泡：活着才显示；施法时法阵 / 立绘提亮；护盾 >0 才显示气泡（强度按护盾 / 上限）。
    /// shader 缺失时退回旧 modulate 闪白（不报错）。
    /// </summary>
    private void UpdateTint(float dt)
    {
        if (_sprite == null)
        {
            return;
        }
        if (_flashTimer > 0f)
        {
            _flashTimer -= dt;
        }
        float flash = Mathf.Clamp(_flashTimer / 0.12f, 0f, 1f);
        if (_invincibleTimer > 0f)
        {
            _invincibleTimer -= dt;
            int blink = (int)(_invincibleTimer * 14f) & 1;
            _sprite.Modulate = blink == 0 ? new Color(0.72f, 0.82f, 0.95f, 0.70f) : Colors.White;
        }
        else
        {
            _sprite.Modulate = Colors.White;
        }

        if (_unitMat == null)
        {
            // 兜底：旧版整体染色闪白（无 shader 时）；夜晚狂暴暖红染色（天亮恢复）
            if (_invincibleTimer <= 0f)
            {
                if (flash > 0f)
                {
                    _sprite.Modulate = new Color(1.55f, 1.75f, 1.95f);
                }
                else if (IsBerserkMode)
                {
                    _sprite.Modulate = new Color(1.16f, 0.88f, 0.82f);
                }
                else
                {
                    _sprite.Modulate = Colors.White;
                }
            }
            return;
        }

        bool berserk = IsBerserkMode;
        float castBoost = _casting ? 0.38f : 0f;
        _unitMat.SetShaderParameter("flash", flash * 0.85f);
        _unitMat.SetShaderParameter("aura_boost", castBoost + (berserk ? 0.16f : 0f));
        _unitMat.SetShaderParameter("tint_mix", berserk ? 0.30f : 0f);
        _unitMat.SetShaderParameter("invuln", _invincibleTimer > 0f ? 1f : 0f);

        if (_groundAura != null)
        {
            _groundAura.Visible = _alive;
            if (_groundAura.Mat != null)
            {
                _groundAura.Mat.SetShaderParameter("intensity", _alive ? 0.42f + castBoost + (berserk ? 0.14f : 0f) : 0f);
            }
        }
        if (_shieldBubble != null)
        {
            bool bubble = _alive && _shield > 0f;
            _shieldBubble.Visible = bubble;
            if (bubble && _shieldBubble.Mat != null)
            {
                float cap = Mathf.Max(1f, _shieldCap);
                _shieldBubble.Mat.SetShaderParameter("strength", 0.72f + 0.28f * Mathf.Clamp(_shield / cap, 0f, 1f));
            }
        }
    }

    private void UpdateDead(float dt)
    {
        if (_deathHideTimer > 0f)
        {
            _deathHideTimer -= dt;
            if (_deathHideTimer <= 0f && _sprite != null)
            {
                _sprite.Visible = false;
            }
        }
        if (_battle == null || _battle.Finished)
        {
            return;
        }
        _respawnTimer -= dt;
        if (_respawnTimer <= 0f)
        {
            Respawn();
            return;
        }
        if (_respawnLabel != null)
        {
            _respawnLabel.Text = "重生 " + _respawnTimer.ToString("0.0") + "s";
        }
    }

    /// <summary>
    /// 受击：先过护甲（固定减法，保底 25% 来袭伤害）→ 乘比例减伤 → 护盾吸收 → 扣血；闪白、播 hurt（施法中不打断）；血量归零则阵亡。无敌期与战斗结束后免疫。
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (!_alive || _battle == null || _battle.Paused)
        {
            return;
        }
        if (_invincibleTimer > 0f)
        {
            return;
        }
        // 护甲：固定减伤（减法公式），单次最多减掉 (1 - 保底) 的来袭伤害
        float afterArmor = damage - Armor;
        float floorDamage = damage * BattleTuning.ArmorMinDamageFloor;
        if (afterArmor < floorDamage)
        {
            afterArmor = floorDamage;
        }
        float incoming = afterArmor * _damageTakenMul;
        if (_shield > 0f)
        {
            float absorbed = Mathf.Min(_shield, incoming);
            _shield -= absorbed;
            incoming -= absorbed;
            QueueRedraw();
            if (incoming <= 0f)
            {
                _flashTimer = 0.08f;
                return;
            }
        }
        _hp -= incoming;
        _trailDelay = 0.22f;
        if (_battle != null && incoming >= 1f)
        {
            _battle.SpawnDamageNumber(new Vector2(Position.X + GD.Randf() * 14f - 7f, Position.Y - 72f), Mathf.Max(1f, Mathf.Round(incoming)), DamageStyle.HeroHurt);
        }
        BattleAudio.HeroHurt();
        _flashTimer = 0.12f;
        _battle.OnHeroHurt(this);
        if (_hp <= 0f)
        {
            _hp = 0f;
            Die();
            return;
        }
        // 素材包的 hurt 帧普遍自带红涂色（老头/蕾米/冰霜女王等都会变红袍），受击不再切红涂色帧；
        // 改由 unit_fx 冷白闪白 + 立绘向左后坐偏移表现打击感，纯视觉不动节点 Position 与碰撞。
        _hitKick = -7f;
    }

    private void Die()
    {
        _alive = false;
        _casting = false;
        _comboLeft = 0;
        _shield = 0f;
        _knockRemaining = 0f;
        _staggerTimer = 0f;
        _respawnTimer = RespawnTime;
        _deathHideTimer = BattleTuning.HeroDeathHideTime;
        if (_sprite != null)
        {
            PlayAnim("death");
        }
        if (_respawnLabel != null)
        {
            _respawnLabel.Visible = true;
            _respawnLabel.Text = "重生 " + _respawnTimer.ToString("0.0") + "s";
        }
        _battle.OnHeroDown(this);
    }

    private void Respawn()
    {
        _alive = true;
        _hp = _maxHp;
        _invincibleTimer = BattleTuning.HeroRespawnInvincible;
        _attackTimer = 0.25f;
        _hitKick = 0f;
        _flashTimer = 0f;
        _knockRemaining = 0f;
        _staggerTimer = 0f;
        Position = new Vector2(_homeX, BattleTuning.GroundY);
        if (_sprite != null)
        {
            _sprite.Visible = true;
            _sprite.Modulate = Colors.White;
            PlayAnim("idle");
        }
        if (_respawnLabel != null)
        {
            _respawnLabel.Visible = false;
        }
        _battle.OnHeroRespawn(this);
    }

    /// <summary>
    /// 普攻出手分派（N4 英雄差异化）：按 AttackKind 走各自形态，最后统一结算回响（echo）类技能。
    /// 近战形态（melee / combo / wave）不可对空；远程形态（bolt / pierce / volley / frost / chain / heal）可对空。
    /// </summary>
    private void FireBasicAttack()
    {
        _echoTarget = null;
        switch (_attackKind)
        {
            case "melee":
            case "wave":
                DoMeleeSwing();
                break;
            case "combo":
                DoCombo();
                break;
            case "chain":
                DoChainLightning();
                break;
            case "pierce":
                DoPierceShot();
                break;
            case "volley":
                DoVolley();
                break;
            case "frost":
            case "heal":
            case "bolt":
            default:
                DoBoltShot();
                break;
        }
        // Hooks：普攻出手（回响类触发器监听 HeroAttackCast：按各自概率追加同目标攻击）
        HookContext castCtx = new HookContext();
        castCtx.Hero = this;
        _battle.Hooks.Emit(HookEvent.HeroAttackCast, castCtx);
    }

    /// <summary>
    /// 追踪弹形态（bolt 奥术弹 / frost 冰弹 / heal 治疗弹）：单体追踪飞弹，弹道样式与附带效果由 SpawnMissile 按形态决定。
    /// 夜晚狂暴多发：优先分给射程内不同目标，目标不够补射主目标（杖口错开）。
    /// </summary>
    private void DoBoltShot()
    {
        Monster target = _battle.FindTargetFor(this, _basicAttackCanHitAir);
        if (target == null)
        {
            return;
        }
        _echoTarget = target;
        int shots = 1 + (IsBerserkMode ? BattleTuning.BerserkHeroExtraShots : 0);
        if (shots <= 1)
        {
            _battle.SpawnMissile(this, target, 1f);
        }
        else
        {
            List<Monster> picks = _battle.FindTargetsInRange(Position.X, AttackRange, _basicAttackCanHitAir, shots);
            for (int s = 0; s < shots; s++)
            {
                Monster t = target;
                if (picks.Count > 0)
                {
                    t = picks[Mathf.Min(s, picks.Count - 1)];
                }
                float shotMul = s == 0 ? 1f : BattleTuning.BerserkHeroExtraShotDamageMul;
                _battle.SpawnMissile(this, t, shotMul, s);
            }
        }
        if (_attackKind == "heal")
        {
            BattleAudio.CastHoly();
        }
        else
        {
            BattleAudio.CastArcane();
        }
    }

    /// <summary>穿透箭（游侠蕾米）：直线箭矢穿透 AttackCount 个目标，每多命中一个 × AttackFalloff。</summary>
    private void DoPierceShot()
    {
        Monster target = _battle.FindTargetFor(this, _basicAttackCanHitAir);
        if (target == null)
        {
            return;
        }
        _echoTarget = target;
        int pierce = _attackCount + (IsBerserkMode ? BattleTuning.BerserkHeroExtraShots : 0);
        bool crit;
        float baseDamage = ApplyCrit(AttackDamage, out crit);
        _battle.SpawnProjectile(this, target, baseDamage, ProjectileStyle.Arrow, pierce, _attackFalloff, 1f, 0f, 0f, _basicAttackCanHitAir, 0, crit);
        BattleAudio.CastArrow();
    }

    /// <summary>齐射（长弓扎拉）：一次射出 AttackCount 支箭，优先分给射程内不同目标；目标不够时补射主目标（按 AttackFalloff）。</summary>
    private void DoVolley()
    {
        Monster target = _battle.FindTargetFor(this, _basicAttackCanHitAir);
        if (target == null)
        {
            return;
        }
        _echoTarget = target;
        int arrows = _attackCount + (IsBerserkMode ? BattleTuning.BerserkHeroExtraShots : 0);
        List<Monster> picks = _battle.FindTargetsInRange(Position.X, AttackRange, _basicAttackCanHitAir, arrows);
        for (int s = 0; s < arrows; s++)
        {
            Monster t = target;
            if (picks.Count > 0)
            {
                t = picks[Mathf.Min(s, picks.Count - 1)];
            }
            float mul = s < picks.Count ? 1f : _attackFalloff;
            bool crit;
            float baseDamage = ApplyCrit(AttackDamage * mul, out crit);
            _battle.SpawnProjectile(this, t, baseDamage, ProjectileStyle.Arrow, 1, 1f, 1f, 0f, 0f, _basicAttackCanHitAir, s, crit);
        }
        BattleAudio.CastArrow();
    }

    /// <summary>连锁闪电（蓝闪魔女基尔兰）：命中主目标后跳向附近 AttackCount 个未命中目标，每跳 × AttackFalloff；瞬发 + 折线特效。</summary>
    private void DoChainLightning()
    {
        Monster primary = _battle.FindTargetFor(this, _basicAttackCanHitAir);
        if (primary == null)
        {
            return;
        }
        _echoTarget = primary;
        int jumps = _attackCount + (IsBerserkMode ? BattleTuning.BerserkHeroExtraShots : 0);
        List<Monster> chain = _battle.FindChainTargets(primary, jumps, _basicAttackCanHitAir);
        List<Vector2> pts = new List<Vector2>();
        pts.Add(new Vector2(Position.X + BattleTuning.MissileSpawnOffsetX, Position.Y - BattleTuning.MissileSpawnOffsetY));
        float mul = 1f;
        for (int i = 0; i < chain.Count; i++)
        {
            Monster m = chain[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            pts.Add(new Vector2(m.Position.X, m.Position.Y + m.AimOffsetY));
            bool crit;
            float dmg = ApplyCrit(AttackDamage * mul, out crit) * DamageMultiplierAgainst(m);
            m.TakeDamage(dmg, this, DamageStyle.Chain, crit);
            _battle.OnBasicAttackHit(this, m, dmg);
            mul *= _attackFalloff;
        }
        _battle.SpawnChainFx(pts, FxPalette.HeroColor(_heroId), 0.28f);
        BattleAudio.CastLightning();
        BattleAudio.HitLightning();
    }

    /// <summary>近战连击（剑舞者凛 / 魔剑士雷姆）：对单个目标分 AttackCount 段结算，段间隔 ComboHitInterval（DoComboHit）。</summary>
    private void DoCombo()
    {
        Monster target = _battle.FindTargetFor(this, _basicAttackCanHitAir);
        if (target == null)
        {
            return;
        }
        BattleAudio.SwingMelee();
        _echoTarget = target;
        _comboTarget = target;
        _comboLeft = _attackCount + (IsBerserkMode ? 1 : 0);
        _comboTimer = 0f;
    }

    /// <summary>连击的下一段：目标死了就改打射程内最近的怪；每段触发一次命中类技能。</summary>
    private void DoComboHit()
    {
        _comboLeft--;
        _comboTimer = BattleTuning.ComboHitInterval;
        Monster m = _comboTarget;
        if (m == null || !IsInstanceValid(m) || m.IsDead)
        {
            m = _battle.FindTargetFor(this, _basicAttackCanHitAir);
            _comboTarget = m;
        }
        if (m == null || m.IsDead)
        {
            _comboLeft = 0;
            return;
        }
        bool crit;
        float damage = ApplyCrit(DamageAgainst(m), out crit);
        m.TakeDamage(damage, this, DamageStyle.Melee, crit);
        BattleAudio.HitMelee();
        // 连击命中：怪物受击闪白 + 掉血条已足够提示每一段；不再叠光环 / 斩击弧（同上，避免像发波）
        _battle.OnBasicAttackHit(this, m, damage);
    }

    /// <summary>
    /// 近战普攻：对 [站位x, 站位x + AttackRange] 内最靠近英雄的最多 AttackMaxTargets 只地面怪结算伤害。
    /// 近战普攻不可对空（canHitAir=false，FindTargetsInRange 会跳过飞行怪）；每命中一只都触发 OnBasicAttackHit（减速环 / 爆发）。
    /// wave 形态（龙舞者德拉米）挥砍后额外放出一道地面剑气（直线穿透，伤害 × AttackFalloff）。
    /// </summary>
    private void DoMeleeSwing()
    {
        float reach = AttackRange;
        int maxTargets = _attackMaxTargets + (IsBerserkMode ? BattleTuning.BerserkHeroExtraMeleeTargets : 0);
        List<Monster> targets = _battle.FindTargetsInRange(Position.X, reach, _basicAttackCanHitAir, maxTargets);
        if (targets.Count == 0)
        {
            return;
        }
        BattleAudio.SwingMelee();
        _echoTarget = targets[0];
        // 挥砍表现交给英雄自己的攻击动画（basic_attack / stabs / atk / double_slash 帧里已画了武器斩击弧）；
        // 这里不再叠范围光环 / 斩击弧——之前叠的 BattleFx 能量环让近战看起来像「发波」（2026-12-24 修正）
        for (int i = 0; i < targets.Count; i++)
        {
            Monster m = targets[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead)
            {
                continue;
            }
            bool crit;
            float damage = ApplyCrit(DamageAgainst(m), out crit);
            m.TakeDamage(damage, this, DamageStyle.Melee, crit);
            BattleAudio.HitMelee();
            _battle.OnBasicAttackHit(this, m, damage);
        }
        if (_attackKind == "wave")
        {
            int pierce = _attackCount + (IsBerserkMode ? BattleTuning.BerserkHeroExtraShots : 0);
            bool waveCrit;
            float waveDamage = ApplyCrit(AttackDamage * _attackFalloff, out waveCrit);
            _battle.SpawnProjectile(this, targets[0], waveDamage, ProjectileStyle.Wave, pierce, 1f, 1f, 0f, 0f, false, 0, waveCrit);
            BattleAudio.CastWave();
        }
    }

    /// <summary>播动画：素材没有该动作（如 aura 没有 hurt/death）时退回 idle，不刷引擎报错。</summary>
    private void PlayAnim(string anim)
    {
        if (_sprite == null || _sprite.SpriteFrames == null)
        {
            return;
        }
        if (!_sprite.SpriteFrames.HasAnimation(anim))
        {
            if (_sprite.SpriteFrames.HasAnimation("idle"))
            {
                _sprite.Play("idle");
            }
            return;
        }
        _sprite.Play(anim);
    }

    /// <summary>战斗结束时的收尾：停手回待机；阵亡中的倒计时停下、文字藏起来。</summary>
    public void OnBattleFinished()
    {
        _casting = false;
        if (_alive && _sprite != null)
        {
            PlayAnim("idle");
        }
        if (!_alive && _respawnLabel != null)
        {
            _respawnLabel.Visible = false;
        }
    }

    public override void _Draw()
    {
        if (!_alive)
        {
            return;
        }
        float ratio = _hp / _maxHp;
        if (ratio < 0f)
        {
            ratio = 0f;
        }
        if (ratio > 1f)
        {
            ratio = 1f;
        }

        // 头顶血条（本地坐标：原点 = 脚底中心；英雄本体高 28×WorldScale=84px → 条放在 -102）
        float barW = 56f;
        float barH = 6f;
        float x0 = -barW * 0.5f;
        float y0 = -102f;
        DrawRect(new Rect2(x0 - 1f, y0 - 1f, barW + 2f, barH + 2f), new Color(0.03f, 0.04f, 0.09f, 0.92f));
        DrawRect(new Rect2(x0, y0, barW, barH), new Color(0.10f, 0.11f, 0.16f, 0.94f));
        Color fill;
        if (ratio > 0.55f)
        {
            fill = FxPalette.ScreenColor("3CD65E");
        }
        else if (ratio > 0.30f)
        {
            fill = FxPalette.ScreenColor("F5C842");
        }
        else
        {
            fill = FxPalette.ScreenColor("F04A50");
        }
        float trailRatio = Mathf.Clamp(_trailHp / Mathf.Max(1f, _maxHp), ratio, 1f);
        if (trailRatio > ratio + 0.001f)
        {
            DrawRect(new Rect2(x0, y0, barW * trailRatio, barH), new Color(1.0f, 0.88f, 0.52f, 0.92f));
        }
        DrawRect(new Rect2(x0, y0, barW * ratio, barH), fill);
        DrawRect(new Rect2(x0, y0, barW * ratio, 1f), new Color(1f, 1f, 1f, 0.30f));

        // 护盾条：血条上方细蓝条带高光
        if (_shield > 0f)
        {
            float cap = Mathf.Max(1f, _shieldCap);
            float sr = Mathf.Clamp(_shield / cap, 0f, 1f);
            DrawRect(new Rect2(x0 - 1f, y0 - 7f, barW + 2f, 5f), new Color(0.03f, 0.06f, 0.14f, 0.90f));
            DrawRect(new Rect2(x0, y0 - 6f, barW * sr, 3f), new Color(0.40f, 0.80f, 1.25f));
            DrawRect(new Rect2(x0, y0 - 6f, barW * sr, 1f), new Color(0.85f, 0.96f, 1.2f));
        }

        // 等级字样：血条左上方（>1 级才显示）
        if (_level > 1)
        {
            string lvText = "Lv." + _level;
            float textTop = y0 - (_shield > 0f ? 23f : 17f);
            DrawRect(new Rect2(x0 - 3f, textTop - 10f, 38f, 14f), new Color(0.04f, 0.06f, 0.12f, 0.82f));
            DrawString(UIKit.GameFont, new Vector2(x0, textTop), lvText, HorizontalAlignment.Left, -1f, 12,
                new Color(1.0f, 0.92f, 0.62f));
        }
    }
}
