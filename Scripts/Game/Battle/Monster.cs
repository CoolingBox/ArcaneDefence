// 文件：Monster.cs
// 描述：魔物敌人（战斗原型用）：种类与数值见 MonsterCatalog（MonsterDef）。
//       通用：从右往左走；到基地线（CoreX + CoreHitDistance）→ 撞基地：按 CoreDamage 扣核心耐久并销毁；
//       被远程飞弹/技能打中播 hurt（短暂后回到当前状态动画），血量归零播 death，播完销毁并通知 BattleScene 记击杀；
//       夜晚 = 狂暴模式（BattleScene.IsMonsterEnraged，双方狂暴）：通体泛红、移速 ×NightEnrageSpeedMul ×BerserkMonsterSpeedMul、
//       伤害 ×NightEnrageDamageMul、咬击间隔 ×BerserkMonsterAttackIntervalMul；天亮恢复常规；
//       被减速（霜环术）：移速 ×slowFactor，持续 slowTimer 秒。
//       地面怪：进活英雄阻挡线（英雄x + GroundBlockDistance）→ 停下播 attack，每 AttackInterval 咬英雄一口（AttackDamage）；
//               英雄阵亡/重生中不再阻挡，继续向左（已越过英雄的不回头）。
//       飞行怪（Flying）：走空中航线直飞核心（带上下浮动），**不被英雄阻挡、也不停下攻击英雄**；
//               对空规则不写在本类里：近战攻击/近战技能打不到飞行怪，远程攻击/远程技能能打到，
//               由 BattleScene.FindTargetInRange 的 canHitAir 参数在「索敌」时过滤（标签属于攻击/技能，不属于英雄）。
//       注意：避免和 HeroUnit 互相引用成环 —— 阻挡判定与目标查找都通过 BattleScene 的方法完成。
//       血量与血条（2026-12-23）：_maxHp = 当波基准 × HpMul × 本局难度倍率（RunLauncher.Difficulty.MonsterHpMul，普通 1.0）；
//       头顶血条画在子节点 MonsterHpBar 上（盖在贴图之上；SettingData.ShowMonsterHp 控制显示）：>55% 绿 / 30~55% 黄 / <30% 红 + 血红闪白，
//       条上方居中显示「当前/最大」血量数字（12px 像素字体带深色描边，亮天空上也读得清）；
//       血条位置按各素材实测可见顶部定（MonsterCatalog.BarBottomY），宽按档位（MonsterCatalog.BarWidth：普通 52 / 精英 68 / Boss 104）。

using Godot;
using TinyFramework;

public partial class Monster : Node2D
{
    private BattleScene _battle;
    private MonsterDef _def;
    private AnimatedSprite2D _sprite;
    private MonsterHpBar _barLayer;        // 血条绘制层：挂在 _sprite 之后的子节点，保证盖在贴图之上
    private ShaderMaterial _unitMat;        // 立绘 unit_fx shader（受击闪白 / 减速冰蓝 / 狂暴染红 / 能量提亮）
    private FxQuad _aura;                   // 精英 / Boss 地面光环（aura_ground；普通怪为 null）
    private float _fxFlashTimer;            // 受击闪白剩余时间（秒）

    private float _maxHp;
    private float _hp;
    private float _trailHp;
    private float _trailDelay;
    private float _hitKick;
    private float _speed;
    private float _xpReward;
    private float _aimBaseY;
    private float _spriteBaseX;
    private float _spriteBaseY;
    private float _bobTime;
    private float _hurtTimer;
    private float _attackTimer;
    private float _deathTimer;
    private float _visualScale = 1f;        // 活着时的精灵缩放（DisplayScale）；死亡收拢阶段以它为基准乘倍率
    private float _slowTimer;
    private float _slowFactor = 1f;
    private float _blockHoldX;              // 被阻挡时的卡位 x（英雄x + GroundBlockDistance + 卡位下标×BlockSlotSpacing）
    private HeroUnit _blocker;              // 当前挡住它的英雄（空中 / 未被挡为 null）
    private int _blockSlot = -1;            // 占用该英雄的第几个卡位（0 起）
    private bool _blocked;
    private bool _dead;
    private bool _dying;
    private bool _enraged;

    public bool IsDead
    {
        get { return _dead; }
    }

    /// <summary>是否飞行怪物（空中单位）：不被阻挡；只有可对空的攻击/技能能选中它。</summary>
    public bool IsFlying
    {
        get { return _def.Flying; }
    }

    public MonsterKind Kind
    {
        get { return _def.Kind; }
    }

    public string DisplayName
    {
        get { return _def.Name; }
    }

    /// <summary>当前挡住它的英雄（未被挡 / 飞行怪为 null）。BattleScene 用它统计各英雄卡位占用。</summary>
    public HeroUnit Blocker
    {
        get { return _blocker; }
    }

    /// <summary>占用的卡位下标（0 起；未阻挡为 -1）。</summary>
    public int BlockSlot
    {
        get { return _blockSlot; }
    }

    /// <summary>是否精英或 Boss（装备副词条「精英克星」的加伤判定）。</summary>
    public bool IsEliteOrBoss
    {
        get { return _def.Elite || _def.Boss; }
    }

    /// <summary>抵达基地线时扣几点核心耐久（普通怪 1，Boss 5）。</summary>
    public int CoreDamage
    {
        get { return _def.CoreDamage; }
    }

    /// <summary>被击杀时给击杀者的基础经验（分配规则在 BattleScene）。</summary>
    public float XpReward
    {
        get { return _xpReward; }
    }

    /// <summary>当前血量（含怪物血量倍率后的实际值）。</summary>
    public float Hp
    {
        get { return _hp; }
    }

    /// <summary>最大血量（当波基准 × HpMul × 设置倍率）。</summary>
    public float MaxHp
    {
        get { return _maxHp; }
    }

    /// <summary>远程瞄准点：身体中心相对节点原点（地面基线）的纵向偏移；飞行怪含上下浮动。</summary>
    public float AimOffsetY
    {
        get
        {
            float aim = _aimBaseY;
            if (_def.Flying)
            {
                aim += Mathf.Sin(_bobTime * _def.BobSpeed) * _def.BobAmp;
            }
            return aim;
        }
    }

    /// <summary>由 BattleScene 生成：waveHp / waveSpeed 是当波基准，实际值再乘本种怪的 HpMul / SpeedMul；
    /// 血量另乘本局难度倍率（BattleScene 传入 RunLauncher.Difficulty.MonsterHpMul，普通 1.0；只影响生命，不影响经验 / 掉落）。</summary>
    public void Setup(BattleScene battle, MonsterKind kind, float spawnX, float waveHp, float waveSpeed, float xpBase, float monsterHpMul)
    {
        _battle = battle;
        _def = MonsterCatalog.Def(kind);
        _maxHp = waveHp * _def.HpMul * monsterHpMul;
        _hp = _maxHp;
        _trailHp = _maxHp;
        _trailDelay = 0f;
        _hitKick = 0f;
        _speed = waveSpeed * _def.SpeedMul;
        _attackTimer = _def.FirstAttackDelay;
        _xpReward = Mathf.Max(4f, Mathf.Round(xpBase * _def.XpMul));

        float scale = MonsterCatalog.DisplayScale(_def);
        _visualScale = scale;
        _sprite = new AnimatedSprite2D();
        _sprite.SpriteFrames = ResourceLoader.Load<SpriteFrames>(_def.FramesPath);
        _sprite.Centered = true;
        _sprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _sprite.Scale = new Vector2(scale, scale);

        // 节点原点 = 脚底 / 地面基线（GroundY）：地面怪把贴图挪到脚底落原点；飞行怪把身体中心抬到 HoverHeight
        _spriteBaseX = -_def.CenterOffsetX * scale;
        if (_def.Flying)
        {
            _spriteBaseY = -(_def.HoverHeight + _def.CenterOffsetY * scale);
            _aimBaseY = -_def.HoverHeight;
        }
        else
        {
            _spriteBaseY = -_def.FootOffsetY * scale;
            _aimBaseY = -(_def.FootOffsetY - _def.CenterOffsetY) * scale;
        }
        _sprite.Position = new Vector2(_spriteBaseX, _spriteBaseY);
        PlayAnim(_def.MoveAnim);
        AddChild(_sprite);

        // 单位着色器（2026-12-23）：受击闪白 / 减速冰蓝 / 夜晚狂暴染红 + 能量提亮（>1.0 进 HDR Glow）
        Shader unitShader = ResourceLoader.Load<Shader>("res://Resources/Shaders/unit_fx.gdshader");
        if (unitShader != null)
        {
            _unitMat = new ShaderMaterial();
            _unitMat.Shader = unitShader;
            _unitMat.SetShaderParameter("state_tint", new Color(1.28f, 0.60f, 0.54f));
            _unitMat.SetShaderParameter("aura_color", new Color(1.15f, 0.38f, 0.28f));
            _sprite.Material = _unitMat;
        }
        // 精英 / Boss 脚下一圈威压光环（普通怪不画，防止地面铺满特效）
        if (_def.Elite || _def.Boss)
        {
            _aura = new FxQuad();
            _aura.Setup("res://Resources/Shaders/aura_ground.gdshader",
                _def.Boss ? new Vector2(176f, 60f) : new Vector2(124f, 46f),
                FxPalette.MonsterAuraColor(_def), new Vector2(0f, -2f));
            AddChild(_aura);
            MoveChild(_aura, 0);   // 光环在立绘下面
            if (_aura.Mat != null)
            {
                _aura.Mat.SetShaderParameter("intensity", _def.Boss ? 0.60f : 0.42f);
            }
        }

        // 血条层必须在 _sprite 之后入树：同节点内后加入的兄弟画在上面
        _barLayer = new MonsterHpBar();
        _barLayer.DrawAction = DrawHpBar;
        AddChild(_barLayer);

        Position = new Vector2(spawnX, BattleTuning.GroundY);
        _barLayer.QueueRedraw();
    }

    /// <summary>播动画：素材没有该动作时退回移动动画（不刷引擎报错）。</summary>
    private void PlayAnim(string anim)
    {
        if (_sprite == null || _sprite.SpriteFrames == null)
        {
            return;
        }
        if (!_sprite.SpriteFrames.HasAnimation(anim))
        {
            if (_sprite.SpriteFrames.HasAnimation(_def.MoveAnim))
            {
                _sprite.Play(_def.MoveAnim);
            }
            return;
        }
        _sprite.Play(anim);
    }

    /// <summary>霜环术等减速：移速 ×factor，至少持续 duration 秒（取更慢的倍率与更长的剩余时间）。</summary>
    public void ApplySlow(float factor, float duration)
    {
        if (_dead || duration <= 0f)
        {
            return;
        }
        if (_slowTimer > 0f)
        {
            _slowFactor = Mathf.Min(_slowFactor, factor);
        }
        else
        {
            _slowFactor = factor;
        }
        _slowTimer = Mathf.Max(_slowTimer, duration);
    }

    public override void _Process(double delta)
    {
        if (_battle == null)
        {
            return;
        }
        float dt = (float)delta;

        // 死亡动画期间：_dead 已置位，但这里必须先走 _dying 计时，否则尸体永远不销毁（卡在死亡最后一帧）
        if (_dying)
        {
            _deathTimer -= dt;
            UpdateFx(dt);
            UpdateDeathShrink();
            if (_deathTimer <= 0f)
            {
                QueueFree();
            }
            return;
        }
        if (_dead || _battle.Paused)
        {
            return;
        }
        UpdateFx(dt);
        UpdateTrailHp(dt);
        UpdateHitKick(dt);

        // 减速计时（阻挡中也在走时间）
        if (_slowTimer > 0f)
        {
            _slowTimer -= dt;
            if (_slowTimer <= 0f)
            {
                _slowFactor = 1f;
            }
        }

        // 夜晚狂暴模式（_battle.IsMonsterEnraged，= IsNight）：染色改由 unit_fx shader 处理（tint_mix + aura_boost，支持红色脉动 HDR）；仅无 shader 时退回 modulate
        bool enraged = _battle.IsMonsterEnraged;
        if (enraged != _enraged)
        {
            _enraged = enraged;
            if (_sprite != null && _unitMat == null)
            {
                _sprite.Modulate = _enraged ? new Color(1.28f, 0.60f, 0.54f) : Colors.White;
            }
        }

        // 受击动画播完，回到当前状态该播的动画（受击期间血条闪白，每帧重绘做衰减）
        if (_hurtTimer > 0f)
        {
            _hurtTimer -= dt;
            _barLayer?.QueueRedraw();
            if (_hurtTimer <= 0f)
            {
                if (_blocked && _def.AttackAnim != "")
                {
                    PlayAnim(_def.AttackAnim);
                }
                else
                {
                    PlayAnim(_def.MoveAnim);
                }
            }
        }

        // 1) 地面怪找阻挡：每位英雄有 BlockCount 个卡位（第 k 个卡位停在 英雄x + GroundBlockDistance + k×BlockSlotSpacing），
        //    满员则该怪穿过这位英雄继续往左找更靠左的英雄 / 基地。飞行怪不参与阻挡（直接跳过）
        if (!_def.Flying)
        {
            HeroUnit blocker = _battle.FindBlocker(this);
            if (blocker != null)
            {
                if (_blocker != blocker)
                {
                    _blocker = blocker;
                    _blockSlot = _battle.ReserveBlockSlot(blocker, this);
                    _blockHoldX = blocker.Position.X + BattleTuning.GroundBlockDistance + _blockSlot * BattleTuning.BlockSlotSpacing;
                }
                // 还没走到自己的卡位：继续往左走（不咬人，不进入攻击态）
                if (Position.X > _blockHoldX)
                {
                    _blocked = false;
                    float stepX = Position.X - CurrentMoveSpeed() * dt;
                    if (stepX < _blockHoldX)
                    {
                        stepX = _blockHoldX;
                    }
                    Position = new Vector2(stepX, Position.Y);
                    return;
                }
                if (!_blocked)
                {
                    _blocked = true;
                    if (_hurtTimer <= 0f)
                    {
                        PlayAnim(_def.AttackAnim);
                    }
                }
                _attackTimer -= dt;
                if (_attackTimer <= 0f)
                {
                    _attackTimer = _def.AttackInterval * (_battle.IsBerserk ? BattleTuning.BerserkMonsterAttackIntervalMul : 1f);
                    float bite = _def.AttackDamage;
                    if (_enraged)
                    {
                        bite *= BattleTuning.NightEnrageDamageMul;
                    }
                    blocker.TakeDamage(bite);
                    if (_def.Knockback > 0f)
                    {
                        blocker.ApplyKnockback(_def.Name, _def.Knockback, _def.Weight);
                    }
                }
                return;
            }
            if (_blocked || _blocker != null)
            {
                _blocker = null;
                _blockSlot = -1;
                _blocked = false;
                if (_hurtTimer <= 0f)
                {
                    PlayAnim(_def.MoveAnim);
                }
            }
        }

        // 2) 没人挡（或本来就是飞行怪）：继续向左走
        float moveSpeed = CurrentMoveSpeed();
        float nextX = Position.X - moveSpeed * dt;
        if (_def.Flying)
        {
            _bobTime += dt;
            if (_sprite != null)
            {
                float bob = Mathf.Sin(_bobTime * _def.BobSpeed) * _def.BobAmp;
                _sprite.Position = new Vector2(_spriteBaseX + _hitKick, _spriteBaseY + bob);
            }
            // 血条跟着浮动一起动
            _barLayer?.QueueRedraw();
        }
        Position = new Vector2(nextX, Position.Y);
        if (Position.X <= BattleTuning.CoreX + BattleTuning.CoreHitDistance)
        {
            _dead = true;
            _battle.OnMonsterHitCore(this);
            QueueFree();
        }
    }

    /// <summary>受伤：killer = 造成这次伤害的英雄（击杀时用于独立经验分配，可为 null）。</summary>
    /// <summary>当前移速：基础 × 夜晚狂暴基础档 × 狂暴模式额外加速 × 减速（白天均不生效）。</summary>
    private float CurrentMoveSpeed()
    {
        float moveSpeed = _speed;
        if (_enraged)
        {
            moveSpeed *= BattleTuning.NightEnrageSpeedMul;
        }
        if (_battle != null && _battle.IsBerserk)
        {
            moveSpeed *= BattleTuning.BerserkMonsterSpeedMul;
        }
        if (_slowTimer > 0f)
        {
            moveSpeed *= _slowFactor;
        }
        return moveSpeed;
    }

    /// <summary>
    /// 死亡动画收拢：部分怪的 death 帧越播越摊平（史莱姆终帧 191px ≈ 活体 2.4 倍），
    /// 死亡期间把精灵从原缩放线性收到 DeathEndScale（史莱姆 0.45），并同步重算脚底/身体中心锚点，
    /// 避免缩小后尸体浮空或横移。终态缩放 = 1 的怪直接跳过。
    /// </summary>
    private void UpdateDeathShrink()
    {
        if (_def == null || _sprite == null)
        {
            return;
        }
        float end = MonsterCatalog.DeathEndScale(_def);
        if (end >= 0.999f)
        {
            return;
        }
        float total = Mathf.Max(_def.DeathTime, 0.001f);
        float factor = Mathf.Lerp(end, 1f, Mathf.Clamp(_deathTimer / total, 0f, 1f));
        float cur = _visualScale * factor;
        _sprite.Scale = new Vector2(cur, cur);
        if (!_def.Flying)
        {
            // 脚底保持在原点（地面基线）：缩放后重算精灵中心偏移
            _sprite.Position = new Vector2(-_def.CenterOffsetX * cur, -_def.FootOffsetY * cur);
        }
    }

    /// <summary>
    /// 每帧刷新怪物特效参数（2026-12-23）：受击闪白（_fxFlashTimer 衰减 → flash，高亮白吃 Glow）、
    /// 霜环减速（slow → 去饱和冷蓝）、夜晚狂暴（tint_mix 泛红 + aura_boost 红色脉动提亮）、精英 / Boss 光环强度。
    /// 无 unit_fx shader 时狂暴退回 modulate 染色（见 _Process）。
    /// </summary>
    /// <summary>残血白黄尾条：受击后先停 0.2s 再平滑追向当前血量（纯视觉插值，不改 _hp）。</summary>
    private void UpdateTrailHp(float dt)
    {
        if (_trailHp < _hp)
        {
            _trailHp = _hp;
        }
        if (_trailHp > _hp)
        {
            if (_trailDelay > 0f)
            {
                _trailDelay -= dt;
            }
            else
            {
                _trailHp = Mathf.MoveToward(_trailHp, _hp, Mathf.Max(25f, _maxHp * 1.6f) * dt);
            }
            if (_barLayer != null)
            {
                _barLayer.QueueRedraw();
            }
        }
    }

    /// <summary>受击立绘微后坐（只挪 Sprite 偏移 _hitKick，绝不改影响阻挡/碰撞的节点 Position.X）。</summary>
    private void UpdateHitKick(float dt)
    {
        if (Mathf.Abs(_hitKick) < 0.05f)
        {
            return;
        }
        _hitKick = Mathf.MoveToward(_hitKick, 0f, 55f * dt);
        if (!_def.Flying && _sprite != null)
        {
            _sprite.Position = new Vector2(_spriteBaseX + _hitKick, _spriteBaseY);
        }
    }

    private void UpdateFx(float dt)
    {
        if (_fxFlashTimer > 0f)
        {
            _fxFlashTimer = Mathf.Max(0f, _fxFlashTimer - dt);
        }
        bool enraged = _battle != null && _battle.IsMonsterEnraged;
        if (_unitMat != null)
        {
            _unitMat.SetShaderParameter("flash", Mathf.Clamp(_fxFlashTimer / 0.14f, 0f, 1f) * 0.85f);
            _unitMat.SetShaderParameter("slow", _slowTimer > 0f ? 0.85f : 0f);
            _unitMat.SetShaderParameter("tint_mix", enraged ? 1f : 0f);
            _unitMat.SetShaderParameter("aura_boost", enraged ? 0.30f : 0f);
            if (_dying)
            {
                float dTotal = Mathf.Max(0.08f, _def.DeathTime);
                float dp = 1f - Mathf.Clamp(_deathTimer / dTotal, 0f, 1f);
                float dis = Mathf.Clamp((dp - 0.30f) / 0.70f, 0f, 1f);
                _unitMat.SetShaderParameter("dissolve", dis * 0.99f);
            }
        }
        if (_aura != null)
        {
            bool show = !_dead;
            _aura.Visible = show;
            if (show && _aura.Mat != null)
            {
                float baseI = _def.Boss ? 0.60f : 0.42f;
                if (enraged)
                {
                    baseI += 0.25f;
                }
                if (_slowTimer > 0f)
                {
                    baseI *= 0.75f;
                }
                _aura.Mat.SetShaderParameter("intensity", baseI);
            }
        }
    }

    /// <summary>播死亡动画；素材没有 death 动画（恶魔兔 diabunny 待作者产出）时定格当前帧，由死亡收拢 / 消散兜底。</summary>
    private void PlayDeathAnim()
    {
        if (_sprite == null || _sprite.SpriteFrames == null)
        {
            return;
        }
        if (_def.DeathAnim != "" && _sprite.SpriteFrames.HasAnimation(_def.DeathAnim))
        {
            _sprite.Play(_def.DeathAnim);
            return;
        }
        _sprite.Pause();
    }

    public void TakeDamage(float damage, HeroUnit killer, DamageStyle style = DamageStyle.Normal, bool crit = false)
    {
        if (_dead)
        {
            return;
        }
        _hp -= damage;
        _fxFlashTimer = 0.14f;
        _hitKick = _def.Boss ? 2f : (_def.Elite ? 3.5f : 5f);
        _trailDelay = 0.20f;

        Vector2 bodyPos = new Vector2(Position.X, Position.Y + AimOffsetY);
        if (_battle != null)
        {
            // 跳字从怪物身体命中点弹出（带小范围散开），先贴在怪身上再上升淡出，归属清楚
            float spreadX = GD.Randf() * 28f - 14f;
            float spreadY = GD.Randf() * 16f - 8f;
            Vector2 numPos = new Vector2(Position.X + spreadX, Position.Y + AimOffsetY + spreadY);
            _battle.SpawnDamageNumber(numPos, Mathf.Max(1f, Mathf.Round(damage)), style, crit);
            if (style != DamageStyle.Fire)
            {
                int sparkCount = _def.Boss ? 6 : 4;
                _battle.SpawnHitSparks(bodyPos, FxPalette.DamageColor(style), sparkCount);
            }
        }

        if (_hp <= 0f)
        {
            _dead = true;
            _dying = true;
            _fxFlashTimer = 0.20f;
            _deathTimer = _def.DeathTime;
            if (_battle != null)
            {
                _battle.SpawnDeathBurst(bodyPos, _def.Boss || _def.Elite);
            }
            PlayDeathAnim();
            BattleAudio.MonsterDie(IsEliteOrBoss);
            _battle.OnMonsterKilled(this, killer);
            _barLayer?.QueueRedraw();
            return;
        }
        _hurtTimer = BattleTuning.MonsterHurtTime;
        PlayAnim(_def.HurtAnim);
        _barLayer?.QueueRedraw();
    }

    /// <summary>
    /// 头顶血条 + 血量数字：位置按各素材实测可见顶部（MonsterCatalog.BarBottomY）再叠飞行浮动；
    /// 颜色与英雄条一致（>55% 绿 / 30~55% 黄 / <30% 红）；受击闪白；夜晚狂暴时顶边描红。
    /// 显隐由 SettingData.ShowMonsterHp 控制（默认显示）；死亡即不画。
    /// </summary>
    private void DrawHpBar(CanvasItem ci)
    {
        if (_dead || _def == null || !SettingManager.Data.ShowMonsterHp)
        {
            return;
        }
        float ratio = _maxHp > 0f ? _hp / _maxHp : 0f;
        ratio = Mathf.Clamp(ratio, 0f, 1f);

        bool boss = _def.Boss;
        float barW = MonsterCatalog.BarWidth(_def);
        float barH = boss ? 8f : 5f;
        float x0 = -barW * 0.5f;
        float bob = _def.Flying ? Mathf.Sin(_bobTime * _def.BobSpeed) * _def.BobAmp : 0f;
        float y0 = MonsterCatalog.BarBottomY(_def) + bob - barH;

        // 1px 深色细框 + 底槽（比旧 4px 粗黑框干净）
        ci.DrawRect(new Rect2(x0 - 1f, y0 - 1f, barW + 2f, barH + 2f), new Color(0.03f, 0.04f, 0.09f, 0.92f));
        ci.DrawRect(new Rect2(x0, y0, barW, barH), new Color(0.10f, 0.11f, 0.16f, 0.94f));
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
        // 残血尾迹（浅金白）画在当前血条下层，掉血先露出尾迹再追上
        float trailRatio = Mathf.Clamp(_trailHp / Mathf.Max(1f, _maxHp), ratio, 1f);
        if (trailRatio > ratio + 0.001f)
        {
            ci.DrawRect(new Rect2(x0, y0, barW * trailRatio, barH), new Color(1.0f, 0.88f, 0.52f, 0.92f));
        }
        if (ratio > 0f)
        {
            ci.DrawRect(new Rect2(x0, y0, barW * ratio, barH), fill);
            ci.DrawRect(new Rect2(x0, y0, barW * ratio, 1f), new Color(1f, 1f, 1f, 0.30f));
        }
        if (_hurtTimer > 0f && ratio > 0f)
        {
            float flash = Mathf.Clamp(_hurtTimer / BattleTuning.MonsterHurtTime, 0f, 1f);
            ci.DrawRect(new Rect2(x0, y0, barW * ratio, barH), new Color(1f, 1f, 1f, 0.45f * flash));
        }
        // 夜晚狂暴：条顶边描红，和魔物泛红对应
        if (_enraged)
        {
            ci.DrawRect(new Rect2(x0 - 2f, y0 - 2f, barW + 4f, 2f), new Color(0.95f, 0.30f, 0.26f, 0.95f));
        }

        // 血量数字：条上方居中，12px 像素字体 + 深色描边（白天亮天空也能读清）
        string text = Mathf.CeilToInt(Mathf.Max(_hp, 0f)) + "/" + Mathf.CeilToInt(_maxHp);
        const int fontSize = 12;
        float textW = UIKit.GameFont.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X;
        Vector2 pos = new Vector2(-textW * 0.5f, y0 - 4f);
        ci.DrawStringOutline(UIKit.GameFont, pos, text, HorizontalAlignment.Left, -1f, fontSize, 3, new Color(0.02f, 0.03f, 0.08f, 0.95f));
        Color numColor = _enraged ? new Color(1.0f, 0.86f, 0.62f) : new Color(1.0f, 0.97f, 0.88f);
        ci.DrawString(UIKit.GameFont, pos, text, HorizontalAlignment.Left, -1f, fontSize, numColor);
    }
}
