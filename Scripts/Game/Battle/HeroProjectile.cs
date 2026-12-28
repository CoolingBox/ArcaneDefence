// 文件：HeroProjectile.cs（N4 英雄差异化）
// 描述：英雄普攻投射物，按形态（ProjectileStyle）分五类外观与命中规则：
//   · 追踪类 Bolt（奥术能量球）/ Frost（菱形冰晶 + 冰雾）/ Holy（四芒星圣光 + 星尘）：共用 arcane_missile.gdshader 的 style 形态分支，
//     不再只换颜色；每颗弹用 instance uniform phase_seed 错开动画相位。
//   · 直线穿透类 Arrow（光箭，arrow_fx.gdshader）/ Wave（新月剑气，sword_wave.gdshader）：沿初始方向直飞，逐帧判定命中。
//   命中结算：基础伤害 × 发射者「精英克星」倍率 → 扣血 → 形态附带效果（Frost 减速 / Holy 治疗最低血量友军）→
//             回调 BattleScene.OnBasicAttackHit。伤害公式与判定时机完全未改。
//   目标在飞行途中死亡：追踪弹直接消散；穿透弹继续沿原方向飞。战斗暂停时停在原地。

using System.Collections.Generic;
using Godot;

/// <summary>英雄投射物形态（N4 英雄差异化）。</summary>
public enum ProjectileStyle
{
    Bolt,   // 追踪奥术弹（灰须法师等）
    Frost,  // 追踪冰弹：命中附带减速（冰霜女王）
    Holy,   // 追踪圣光弹：命中治疗血量比例最低的友军（圣职缪丽尔）
    Arrow,  // 直线光箭：穿透 / 齐射（游侠蕾米 / 长弓扎拉）
    Wave,   // 地面直线剑气：穿透（龙舞者德拉米）
}

public partial class HeroProjectile : Node2D
{
    private const string MissileShaderPath = "res://Resources/Shaders/arcane_missile.gdshader";
    private const string ArrowShaderPath = "res://Resources/Shaders/arrow_fx.gdshader";
    private const string WaveShaderPath = "res://Resources/Shaders/sword_wave.gdshader";
    private const float QuadW = 96f;
    private const float QuadH = 60f;
    private const float ArrowQuadW = 110f;
    private const float ArrowQuadH = 44f;
    private const float WaveQuadSize = 140f;
    private const float ArrowHitRadius = 20f;
    private const float WaveHitHalfWidth = 28f;

    // 材质按「形态 + 职业色」缓存共享（phase_seed 用 instance uniform 每实例独立，不写共享材质）
    private static readonly Dictionary<string, ShaderMaterial> MaterialCache = new Dictionary<string, ShaderMaterial>();

    private BattleScene _battle;
    private HeroUnit _owner;
    private Monster _target;
    private ProjectileStyle _style;
    private float _damage;
    private float _falloff = 1f;
    private int _pierceLeft = 1;
    private float _slowFactor = 1f;
    private float _slowTime;
    private float _healRatio;
    private bool _crit;            // 本次出手是否暴击（暴击额外乘暴击倍率；跳字加「!」）
    private bool _canHitAir = true;
    private bool _piercing;
    private Vector2 _velocity;
    private float _life = 3.0f;
    private float _animTime;
    private bool _shaderOk;
    private Color _tint = new Color(0.46f, 0.86f, 1.0f);
    private readonly HashSet<Monster> _hit = new HashSet<Monster>();
    public bool VisualOnly { get; set; }

    public void Setup(BattleScene battle, HeroUnit owner, Monster target, Vector2 start, float baseDamage, ProjectileStyle style, int pierce, float falloff, float slowFactor, float slowTime, float healRatio, bool canHitAir, bool crit = false)
    {
        _battle = battle;
        _owner = owner;
        _target = target;
        _damage = baseDamage;
        _style = style;
        _pierceLeft = Mathf.Max(1, pierce);
        _falloff = falloff > 0f ? falloff : 1f;
        _slowFactor = slowFactor > 0f ? slowFactor : 1f;
        _slowTime = slowTime;
        _healRatio = healRatio;
        _canHitAir = canHitAir;
        _crit = crit;
        _piercing = style == ProjectileStyle.Arrow || style == ProjectileStyle.Wave;
        _tint = FxPalette.HeroColor(owner != null ? owner.HeroId : "");
        Position = start;
        TextureFilter = TextureFilterEnum.Nearest;

        if (style == ProjectileStyle.Wave)
        {
            if (owner != null)
            {
                Position = new Vector2(start.X, owner.Position.Y - BattleTuning.WaveSpawnOffsetY);
            }
            _velocity = new Vector2(BattleTuning.WaveSpeed, 0f);
        }
        else
        {
            Vector2 aim = target != null ? target.Position + new Vector2(0f, target.AimOffsetY) : start + Vector2.Right * 100f;
            Vector2 dir = aim - start;
            if (dir.LengthSquared() < 0.001f)
            {
                dir = Vector2.Right;
            }
            float speed = _piercing ? BattleTuning.ArrowSpeed : BattleTuning.MissileSpeed;
            _velocity = dir.Normalized() * speed;
        }
        Rotation = _velocity.Angle();

        Material = GetMaterial(style, _tint);
        _shaderOk = Material != null;
        if (_shaderOk)
        {
            SetInstanceShaderParameter("phase_seed", GD.Randf() * 10f);
        }
        QueueRedraw();
    }

    /// <summary>仅供 --fx-showcase 弹道造型预览：设定外观材质与速度，VisualOnly=true 时只飞不命中不结算。</summary>
    public void SetupVisualDemo(BattleScene battle, Vector2 start, ProjectileStyle style, Color tint, Vector2 velocity)
    {
        VisualOnly = true;
        _battle = battle;
        _style = style;
        _tint = tint;
        _velocity = velocity;
        Position = start;
        Rotation = velocity.Angle();
        _life = 1.45f;
        TextureFilter = TextureFilterEnum.Nearest;
        Material = GetMaterial(style, _tint);
        _shaderOk = Material != null;
        if (_shaderOk)
        {
            SetInstanceShaderParameter("phase_seed", GD.Randf() * 10f);
        }
        QueueRedraw();
    }

    /// <summary>按「形态 + 颜色」取缓存材质：追踪三态走 arcane_missile（style=0/1/2），Arrow / Wave 用专属 shader。</summary>
    private static ShaderMaterial GetMaterial(ProjectileStyle style, Color tint)
    {
        string key = style.ToString() + "_" + tint.ToRgba32().ToString();
        ShaderMaterial cached;
        if (MaterialCache.TryGetValue(key, out cached))
        {
            return cached;
        }
        string path = MissileShaderPath;
        if (style == ProjectileStyle.Arrow)
        {
            path = ArrowShaderPath;
        }
        else if (style == ProjectileStyle.Wave)
        {
            path = WaveShaderPath;
        }
        Shader shader = ResourceLoader.Load<Shader>(path);
        if (shader == null)
        {
            MaterialCache[key] = null;
            return null;
        }
        ShaderMaterial mat = new ShaderMaterial();
        mat.Shader = shader;
        if (style == ProjectileStyle.Arrow || style == ProjectileStyle.Wave)
        {
            mat.SetShaderParameter("tint", tint);
        }
        else
        {
            mat.SetShaderParameter("c_mid", tint);
            int mode = 0;
            if (style == ProjectileStyle.Frost)
            {
                mode = 1;
                tint = new Color(0.42f, 0.88f, 1.15f);
                mat.SetShaderParameter("c_mid", tint);
            }
            else if (style == ProjectileStyle.Holy)
            {
                mode = 2;
            }
            mat.SetShaderParameter("style", mode);
            mat.SetShaderParameter("c_edge", new Color(tint.R * 0.42f, tint.G * 0.30f, tint.B * 0.62f));
        }
        MaterialCache[key] = mat;
        return mat;
    }

    public override void _Process(double delta)
    {
        if (_battle == null || _battle.Paused)
        {
            return;
        }
        float dt = (float)delta;
        _life -= dt;
        _animTime += dt;
        if (VisualOnly)
        {
            Position += _velocity * dt;
            if (_life <= 0f)
            {
                QueueFree();
                return;
            }
            QueueRedraw();
            return;
        }
        if (_life <= 0f)
        {
            QueueFree();
            return;
        }

        if (_piercing)
        {
            Vector2 prev = Position;
            Position += _velocity * dt;
            CheckPiercingHits(prev, Position);
            if (_pierceLeft <= 0)
            {
                QueueFree();
                return;
            }
            if (Position.X > BattleTuning.Width + 80f || Position.X < -80f || Position.Y < -80f || Position.Y > BattleTuning.Height + 80f)
            {
                QueueFree();
                return;
            }
            QueueRedraw();
            return;
        }

        Position += _velocity * dt;
        if (_target == null || !IsInstanceValid(_target) || _target.IsDead)
        {
            QueueFree();
            return;
        }
        Vector2 aim2 = _target.Position + new Vector2(0f, _target.AimOffsetY);
        if (Position.DistanceTo(aim2) <= 18f || Position.X >= aim2.X)
        {
            HitMonster(_target);
            QueueFree();
        }
    }

    private void CheckPiercingHits(Vector2 prev, Vector2 cur)
    {
        List<Monster> snapshot = new List<Monster>(_battle.Monsters);
        for (int i = 0; i < snapshot.Count; i++)
        {
            Monster m = snapshot[i];
            if (m == null || !IsInstanceValid(m) || m.IsDead || _hit.Contains(m))
            {
                continue;
            }
            if (m.IsFlying && !_canHitAir)
            {
                continue;
            }
            bool hit;
            if (_style == ProjectileStyle.Wave)
            {
                hit = Mathf.Abs(m.Position.X - Position.X) <= WaveHitHalfWidth;
            }
            else
            {
                Vector2 c = new Vector2(m.Position.X, m.Position.Y + m.AimOffsetY * 0.6f);
                hit = DistanceToSegment(c, prev, cur) <= ArrowHitRadius;
            }
            if (!hit)
            {
                continue;
            }
            _hit.Add(m);
            HitMonster(m);
            _pierceLeft--;
            if (_pierceLeft <= 0)
            {
                break;
            }
        }
    }

    private void HitMonster(Monster m)
    {
        if (m == null || !IsInstanceValid(m) || m.IsDead)
        {
            return;
        }
        float dmg = _damage * (_owner != null ? _owner.DamageMultiplierAgainst(m) : 1f);
        DamageStyle dmgStyle = DamageStyle.Normal;
        if (_style == ProjectileStyle.Frost)
        {
            dmgStyle = DamageStyle.Frost;
        }
        else if (_style == ProjectileStyle.Holy)
        {
            dmgStyle = DamageStyle.Holy;
        }
        else if (_style == ProjectileStyle.Wave || _style == ProjectileStyle.Arrow)
        {
            dmgStyle = DamageStyle.Melee;
        }
        m.TakeDamage(dmg, _owner, dmgStyle, _crit);
        if (_style == ProjectileStyle.Frost && _slowFactor < 1f && _slowTime > 0f)
        {
            m.ApplySlow(_slowFactor, _slowTime);
        }
        if (_style == ProjectileStyle.Holy && _healRatio > 0f && _battle != null)
        {
            _battle.HealLowestAlly(_owner, dmg * _healRatio);
        }
        if (_style == ProjectileStyle.Wave)
        {
            BattleAudio.HitMelee();
        }
        else if (_style == ProjectileStyle.Arrow)
        {
            BattleAudio.HitArrow();
        }
        else
        {
            BattleAudio.HitArcane();
        }
        if (_battle != null)
        {
            _battle.OnBasicAttackHit(_owner, m, dmg);
        }
        _damage *= _falloff;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.LengthSquared();
        if (len2 < 0.0001f)
        {
            return p.DistanceTo(a);
        }
        float t = Mathf.Clamp((p - a).Dot(ab) / len2, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    public override void _Draw()
    {
        if (_shaderOk)
        {
            if (_style == ProjectileStyle.Arrow)
            {
                DrawRect(new Rect2(-ArrowQuadW * 0.5f, -ArrowQuadH * 0.5f, ArrowQuadW, ArrowQuadH), Colors.White);
            }
            else if (_style == ProjectileStyle.Wave)
            {
                DrawRect(new Rect2(-WaveQuadSize * 0.5f, -WaveQuadSize * 0.5f, WaveQuadSize, WaveQuadSize), Colors.White);
            }
            else
            {
                DrawRect(new Rect2(-QuadW * 0.5f, -QuadH * 0.5f, QuadW, QuadH), Colors.White);
            }
            return;
        }
        // shader 缺失兜底：奥术弹原画法；光箭 / 剑气画简洁亮块
        if (_style == ProjectileStyle.Arrow)
        {
            DrawLine(new Vector2(-26f, 0f), new Vector2(12f, 0f), _tint, 3f);
            return;
        }
        if (_style == ProjectileStyle.Wave)
        {
            DrawArc(Vector2.Zero, 28f, -1.1f, 1.1f, 14, _tint, 6f, false);
            return;
        }
        DrawCircle(Vector2.Zero, 13.0f, new Color(_tint.R * 0.42f, _tint.G * 0.30f, _tint.B * 0.62f, 0.90f));
        DrawCircle(Vector2.Zero, 8.5f, new Color(_tint.R, _tint.G, _tint.B, 1.0f));
        DrawCircle(Vector2.Zero, 4.0f, new Color(1.4f, 1.35f, 1.75f, 1.0f));
    }
}
