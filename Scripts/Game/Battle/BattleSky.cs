// 文件：BattleSky.cs
// 描述：战场天空层（一直垫在 BattleScene 最底层）：像素山谷 + 三层视差云 + 日月交替 + 星空 + 日月柔光晕 + 夜空流星。
//       昼夜染色系数经项目 HDR2D 屏幕输出 LUT 校准：白昼保持原亮天空，黄昏呈暖橙暮色，深夜真正压成深蓝夜（不再只是浅紫灰）。
//       夜晚判定 NightFactor >= 0.5（狂暴模式判定）与原逻辑完全一致；商店打开 Paused = true 整层冻结。

using Godot;
using TinyFramework;

public partial class BattleSky : Node2D
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;

    // 经 LUT 实测校准的昼夜 Modulate 系数（输入 PNG 像素 × Modulate 后屏幕呈目标色）
    private static readonly Color DayBackdrop = new Color(1f, 1f, 1f, 1f);
    private static readonly Color DuskBackdrop = new Color(1.303f, 0.74f, 0.6371f, 1f);
    private static readonly Color NightBackdrop = new Color(0.5714f, 0.6315f, 1.0751f, 1f);
    private static readonly Color DayCloud = new Color(1f, 1f, 1f, 1f);
    private static readonly Color DuskCloud = new Color(1.088f, 0.7387f, 0.5773f, 1f);
    private static readonly Color NightCloud = new Color(0.3102f, 0.3628f, 0.5369f, 1f);

    private sealed class CloudLayer
    {
        public TextureRect A;
        public TextureRect B;
        public float OffsetX;
        public float Speed;
    }

    private TextureRect _backdrop;
    private TextureRect _stars;
    private Sprite2D _sunHalo;
    private Sprite2D _moonHalo;
    private Sprite2D _sun;
    private Sprite2D _moon;
    private Line2D _shootLine;
    private CloudLayer[] _clouds;

    private float _phase;
    private bool _paused;
    private bool _night;
    private float _nightFactor;

    // 夜空流星状态
    private Vector2 _shootPos;
    private Vector2 _shootDir = new Vector2(0.86f, 0.50f);
    private float _shootLife;
    private float _shootNextIn = 3f;
    private float _time;

    public bool IsNight
    {
        get { return _night; }
    }

    public float NightFactor
    {
        get { return _nightFactor; }
    }

    public float Phase
    {
        get { return _phase; }
    }

    public bool Paused
    {
        get { return _paused; }
        set { _paused = value; }
    }

    public void SetPhase(float phase)
    {
        _phase = phase - Mathf.Floor(phase);
        ApplyPhase();
    }

    public void Setup()
    {
        _backdrop = MakeFullRect("res://Resources/UI/Battle/backdrop.png");
        AddChild(_backdrop);

        _stars = MakeFullRect("res://Resources/UI/Battle/stars.png");
        _stars.SelfModulate = new Color(1f, 1f, 1f, 0f);
        AddChild(_stars);

        // 日月光晕在星图之上、日月本体与云层之下（柔和大气散射）
        _sunHalo = MakeGlowSprite(new Color(1.2f, 0.85f, 0.35f, 0.45f), 4.6f);
        AddChild(_sunHalo);
        _moonHalo = MakeGlowSprite(new Color(0.45f, 0.62f, 1.2f, 0.38f), 3.8f);
        AddChild(_moonHalo);

        _sun = MakeIcon("res://Resources/UI/Battle/sun.png");
        _sun.SelfModulate = new Color(1.18f, 1.10f, 0.92f, 1f);
        AddChild(_sun);

        _moon = MakeIcon("res://Resources/UI/Battle/moon.png");
        // 原 1.12~1.32 全推过 Glow 阈值导致月面细节变成白团，降到细节可见同时仍微发光
        _moon.SelfModulate = new Color(0.96f, 1.02f, 1.18f, 1f);
        AddChild(_moon);

        _clouds = new CloudLayer[3];
        _clouds[0] = CreateCloudLayer("clouds_far.png", 7f, 0f);
        _clouds[1] = CreateCloudLayer("clouds_mid.png", 15f, -260f);
        _clouds[2] = CreateCloudLayer("clouds_near.png", 28f, -520f);

        // 流星画在云层之上（薄亮线，一闪而过）
        _shootLine = new Line2D();
        _shootLine.Width = 2.5f;
        _shootLine.DefaultColor = Colors.White;
        Gradient grad = new Gradient();
        grad.SetColor(0, new Color(1f, 1f, 1f, 0f));
        grad.SetColor(1, new Color(1.2f, 1.25f, 1.4f, 1f));
        _shootLine.Gradient = grad;
        _shootLine.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        _shootLine.AddPoint(Vector2.Zero);
        _shootLine.AddPoint(new Vector2(-72f, -38f));
        _shootLine.Visible = false;
        AddChild(_shootLine);

        ApplyPhase();
    }

    public override void _Process(double delta)
    {
        if (_paused)
        {
            return;
        }
        float dt = (float)delta;
        _time += dt;
        _phase += dt / BattleTuning.DayNightCycle;
        while (_phase >= 1f)
        {
            _phase -= 1f;
        }

        for (int i = 0; i < _clouds.Length; i++)
        {
            CloudLayer layer = _clouds[i];
            layer.OffsetX -= layer.Speed * dt;
            if (layer.OffsetX <= -W)
            {
                layer.OffsetX += W;
            }
            layer.A.Position = new Vector2(layer.OffsetX, 0f);
            layer.B.Position = new Vector2(layer.OffsetX + W, 0f);
        }

        UpdateShootingStar(dt);
        ApplyPhase();
    }

    private void UpdateShootingStar(float dt)
    {
        if (_shootLife > 0f)
        {
            _shootLife -= dt;
            _shootPos += _shootDir * 460f * dt;
            if (_shootLife <= 0f)
            {
                _shootLife = 0f;
            }
            return;
        }
        if (_nightFactor < 0.85f)
        {
            return;
        }
        _shootNextIn -= dt;
        if (_shootNextIn <= 0f)
        {
            _shootNextIn = 3.5f + GD.Randf() * 4f;
            _shootLife = 0.62f;
            _shootPos = new Vector2(260f + GD.Randf() * 580f, 30f + GD.Randf() * 80f);
            _shootDir = new Vector2(-0.82f - GD.Randf() * 0.1f, 0.52f).Normalized();
        }
    }

    private void ApplyPhase()
    {
        float p = _phase;
        float nf = CalcNightFactor(p);
        _nightFactor = nf;
        _night = nf >= 0.5f;

        Color bdTint;
        Color cloudTint;
        if (nf < 0.5f)
        {
            bdTint = DayBackdrop.Lerp(DuskBackdrop, nf * 2f);
            cloudTint = DayCloud.Lerp(DuskCloud, nf * 2f);
        }
        else
        {
            bdTint = DuskBackdrop.Lerp(NightBackdrop, (nf - 0.5f) * 2f);
            cloudTint = DuskCloud.Lerp(NightCloud, (nf - 0.5f) * 2f);
        }
        _backdrop.Modulate = bdTint;
        for (int i = 0; i < _clouds.Length; i++)
        {
            _clouds[i].A.Modulate = cloudTint;
            _clouds[i].B.Modulate = cloudTint;
        }
        // 星光呼吸闪烁 + 入夜淡入
        float twinkle = 0.82f + 0.18f * Mathf.Sin(_time * 3.1f) * Mathf.Sin(_time * 1.7f + 1.3f);
        _stars.SelfModulate = new Color(1.15f, 1.15f, 1.3f, nf * twinkle);

        // 流星位置与透明度
        if (_shootLife > 0f && nf > 0.6f)
        {
            float alpha = Mathf.Clamp(_shootLife / 0.62f, 0f, 1f);
            _shootLine.Visible = true;
            _shootLine.Position = _shootPos;
            _shootLine.SetPointPosition(1, -_shootDir * 82f);
            _shootLine.DefaultColor = new Color(1f, 1f, 1f, alpha);
        }
        else
        {
            _shootLine.Visible = false;
        }

        if (p < 0.5f)
        {
            float u = p / 0.5f;
            Vector2 pos = ArcPos(u);
            float fade = Mathf.Clamp(Mathf.Min(u * 8f, (1f - u) * 8f), 0f, 1f);
            _sun.Visible = true;
            _sun.Position = pos;
            _sun.Modulate = new Color(1f, 1f, 1f, fade);
            _sunHalo.Visible = true;
            _sunHalo.Position = pos;
            _sunHalo.SelfModulate = new Color(1.2f, 0.85f, 0.35f, 0.48f * fade);
        }
        else
        {
            _sun.Visible = false;
            _sunHalo.Visible = false;
        }

        if (p >= 0.5f)
        {
            float v = (p - 0.5f) / 0.5f;
            Vector2 pos = ArcPos(v);
            float fade = Mathf.Clamp(Mathf.Min(v * 8f, (1f - v) * 8f), 0f, 1f);
            _moon.Visible = true;
            _moon.Position = pos;
            _moon.Modulate = new Color(1f, 1f, 1f, fade);
            _moonHalo.Visible = true;
            _moonHalo.Position = pos;
            _moonHalo.SelfModulate = new Color(0.45f, 0.62f, 1.2f, 0.40f * fade);
        }
        else
        {
            _moon.Visible = false;
            _moonHalo.Visible = false;
        }
    }

    private static float CalcNightFactor(float p)
    {
        if (p < 0.40f)
        {
            return 0f;
        }
        if (p < 0.50f)
        {
            return Mathf.SmoothStep(0f, 1f, (p - 0.40f) / 0.10f);
        }
        if (p < 0.90f)
        {
            return 1f;
        }
        return 1f - Mathf.SmoothStep(0f, 1f, (p - 0.90f) / 0.10f);
    }

    private static Vector2 ArcPos(float u)
    {
        float x = Mathf.Lerp(110f, 850f, u);
        float y = 300f - Mathf.Sin(u * Mathf.Pi) * 195f;
        return new Vector2(x, y);
    }

    private static TextureRect MakeFullRect(string path)
    {
        TextureRect rect = new TextureRect();
        rect.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        rect.StretchMode = TextureRect.StretchModeEnum.Scale;
        rect.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        rect.MouseFilter = Control.MouseFilterEnum.Ignore;
        rect.Texture = ResManager.Load<Texture2D>(path);
        if (rect.Texture == null)
        {
            TinyLog.Warn("Sky", "天空贴图缺失: " + path);
        }
        rect.Position = Vector2.Zero;
        rect.Size = new Vector2(W, H);
        return rect;
    }

    private static Sprite2D MakeIcon(string path)
    {
        Sprite2D sprite = new Sprite2D();
        sprite.Texture = ResManager.Load<Texture2D>(path);
        sprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        if (sprite.Texture == null)
        {
            TinyLog.Warn("Sky", "日月贴图缺失: " + path);
        }
        return sprite;
    }

    private static Sprite2D MakeGlowSprite(Color color, float scale)
    {
        Sprite2D s = new Sprite2D();
        s.Texture = GD.Load<Texture2D>("res://Resources/UI/Battle/glow_radial.png");
        s.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        CanvasItemMaterial mat = new CanvasItemMaterial();
        mat.BlendMode = CanvasItemMaterial.BlendModeEnum.Add;
        s.Material = mat;
        s.Scale = new Vector2(scale, scale);
        s.SelfModulate = color;
        return s;
    }

    private CloudLayer CreateCloudLayer(string file, float speed, float startX)
    {
        CloudLayer layer = new CloudLayer();
        layer.Speed = speed;
        layer.OffsetX = startX;
        layer.A = MakeFullRect("res://Resources/UI/Battle/" + file);
        layer.B = MakeFullRect("res://Resources/UI/Battle/" + file);
        layer.A.Position = new Vector2(startX, 0f);
        layer.B.Position = new Vector2(startX + W, 0f);
        AddChild(layer.A);
        AddChild(layer.B);
        return layer;
    }
}
