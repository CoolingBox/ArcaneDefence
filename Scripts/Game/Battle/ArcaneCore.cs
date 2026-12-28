// 文件：ArcaneCore.cs
// 描述：基地 = 奥术核心。像素水晶（core_crystal.png）+ 符文石座（core_pedestal.png）+ 三枚环绕小晶石（core_shard.png）
//       + 地面法阵（aura_ground.gdshader）+ 柔光晕；水晶上下悬浮、微脉动，受击闪红白并扩散地面冲击环，低血量泛红告警，破损后法阵熄灭。
//       数值与公开 API（Hp / MaxHp / Setup / AddMaxHp / Repair / TakeHit）与原实现完全一致，仅替换视觉层。
//       原点 = 基地脚底中心 (CoreX, GroundY)；内部 _pixelRoot 抵消外层 CoreVisualScale，使像素块与角色立绘同颗粒度。

using Godot;

public partial class ArcaneCore : Node2D
{
    private int _maxHp = BattleTuning.CoreMaxHp;
    private int _hp = BattleTuning.CoreMaxHp;
    private float _flashTimer;
    private float _animTime;

    private Node2D _pixelRoot;
    private Sprite2D _halo;
    private FxQuad _circle;
    private Sprite2D _pedestal;
    private Sprite2D _crystal;
    private ShaderMaterial _crystalMat;
    private Sprite2D[] _shards = new Sprite2D[0];

    public int Hp
    {
        get { return _hp; }
    }

    public int MaxHp
    {
        get { return _maxHp; }
    }

    public void Setup()
    {
        _maxHp = BattleTuning.CoreMaxHp;
        _hp = _maxHp;
        _flashTimer = 0f;
        _animTime = 0f;
        if (_pixelRoot == null)
        {
            BuildVisuals();
        }
        RefreshVisuals(0f);
        QueueRedraw();
    }

    public void AddMaxHp(int amount, int heal)
    {
        if (amount <= 0)
        {
            return;
        }
        _maxHp += amount;
        _hp = Mathf.Min(_maxHp, _hp + heal);
        QueueRedraw();
    }

    public void Repair(int amount)
    {
        if (amount <= 0 || _hp <= 0)
        {
            return;
        }
        _hp = Mathf.Min(_maxHp, _hp + amount);
        QueueRedraw();
    }

    public void TakeHit(int damage)
    {
        if (_hp <= 0)
        {
            return;
        }
        _hp -= damage;
        if (_hp < 0)
        {
            _hp = 0;
        }
        _flashTimer = BattleTuning.CoreFlashTime;
        QueueRedraw();
    }

    private void BuildVisuals()
    {
        _pixelRoot = new Node2D();
        float outerScale = Scale.X > 0.01f ? Scale.X : 1f;
        _pixelRoot.Scale = new Vector2(1f / outerScale, 1f / outerScale);
        AddChild(_pixelRoot);

        // 地面法阵（FxQuad 自带 aura_ground shader）
        _circle = new FxQuad();
        _circle.Setup("res://Resources/Shaders/aura_ground.gdshader", new Vector2(116f, 34f), new Color(0.62f, 0.52f, 1.25f), new Vector2(0f, -2f));
        _pixelRoot.AddChild(_circle);

        // 背后柔光晕（加色混合）
        _halo = new Sprite2D();
        _halo.Texture = GD.Load<Texture2D>("res://Resources/UI/Battle/glow_radial.png");
        _halo.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        CanvasItemMaterial addMat = new CanvasItemMaterial();
        addMat.BlendMode = CanvasItemMaterial.BlendModeEnum.Add;
        _halo.Material = addMat;
        _halo.Scale = new Vector2(1.8f, 1.8f);
        _halo.Position = new Vector2(0f, -80f);
        _pixelRoot.AddChild(_halo);

        // 符文石座（78×42 PNG，底边贴 y=0）
        _pedestal = new Sprite2D();
        _pedestal.Texture = GD.Load<Texture2D>("res://Resources/UI/Battle/core_pedestal.png");
        _pedestal.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _pedestal.Position = new Vector2(0f, -21f);
        _pixelRoot.AddChild(_pedestal);

        // 悬空主水晶（54×72 PNG）+ unit_fx 闪白/染色 shader
        _crystal = new Sprite2D();
        _crystal.Texture = GD.Load<Texture2D>("res://Resources/UI/Battle/core_crystal.png");
        _crystal.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _crystal.Position = new Vector2(0f, -80f);
        _pixelRoot.AddChild(_crystal);
        Shader unitShader = ResourceLoader.Load<Shader>("res://Resources/Shaders/unit_fx.gdshader");
        if (unitShader != null)
        {
            _crystalMat = new ShaderMaterial();
            _crystalMat.Shader = unitShader;
            _crystalMat.SetShaderParameter("state_tint", new Color(1.35f, 0.32f, 0.32f));
            _crystalMat.SetShaderParameter("aura_color", new Color(0.35f, 0.75f, 1.15f));
            _crystal.Material = _crystalMat;
        }

        // 三枚环绕小晶石
        Texture2D shardTex = GD.Load<Texture2D>("res://Resources/UI/Battle/core_shard.png");
        _shards = new Sprite2D[3];
        for (int i = 0; i < 3; i++)
        {
            Sprite2D sh = new Sprite2D();
            sh.Texture = shardTex;
            sh.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            _shards[i] = sh;
            _pixelRoot.AddChild(sh);
        }
    }

    public override void _Process(double delta)
    {
        _animTime += (float)delta;
        if (_flashTimer > 0f)
        {
            _flashTimer -= (float)delta;
            if (_flashTimer < 0f)
            {
                _flashTimer = 0f;
            }
        }
        RefreshVisuals((float)delta);
        QueueRedraw();
    }

    private void RefreshVisuals(float dt)
    {
        if (_crystal == null)
        {
            return;
        }
        bool broken = _hp <= 0;
        bool hurt = _flashTimer > 0f;
        float hpRatio = _maxHp > 0 ? (float)_hp / _maxHp : 0f;
        bool lowHp = !broken && hpRatio < 0.3f;
        float lowPulse = lowHp ? (0.5f + 0.5f * Mathf.Sin(_animTime * 8f)) : 0f;

        float bob = Mathf.Sin(_animTime * 2.4f) * 3f;
        _crystal.Position = new Vector2(0f, -80f + bob);
        if (broken)
        {
            _crystal.Modulate = new Color(0.36f, 0.38f, 0.46f, 1f);
        }
        else
        {
            _crystal.Modulate = Colors.White;
        }
        if (_crystalMat != null)
        {
            float flash = hurt ? Mathf.Clamp(_flashTimer / Mathf.Max(0.01f, BattleTuning.CoreFlashTime), 0f, 1f) : 0f;
            _crystalMat.SetShaderParameter("flash", flash * 0.7f);
            _crystalMat.SetShaderParameter("tint_mix", hurt ? 0.85f : (lowPulse * 0.35f));
            _crystalMat.SetShaderParameter("aura_boost", broken ? 0f : (0.12f + lowPulse * 0.35f));
        }

        _halo.Visible = !broken;
        if (!broken)
        {
            float glowA = 0.45f + 0.18f * Mathf.Sin(_animTime * 2.8f) + (hurt ? 0.35f : 0f);
            _halo.SelfModulate = lowHp
                ? new Color(1.1f, 0.25f, 0.3f, glowA * 0.9f)
                : new Color(0.42f, 0.72f, 1.2f, glowA);
        }

        _circle.Visible = !broken;
        if (!broken && _circle.Mat != null)
        {
            _circle.Mat.SetShaderParameter("intensity", 0.85f + lowPulse * 0.4f + (hurt ? 0.4f : 0f));
            _circle.Mat.SetShaderParameter("tint", lowHp ? new Color(1.2f, 0.30f, 0.35f) : new Color(0.62f, 0.52f, 1.25f));
        }

        for (int i = 0; i < _shards.Length; i++)
        {
            Sprite2D sh = _shards[i];
            sh.Visible = !broken;
            if (!broken)
            {
                float a = _animTime * 1.7f + i * Mathf.Tau / 3f;
                float sx = Mathf.Cos(a) * 40f;
                float sy = Mathf.Sin(a) * 12f;
                sh.Position = new Vector2(sx, -80f + bob * 0.6f + sy);
                // 椭圆后半圈（sin<0）画在水晶背后并略暗
                sh.ZIndex = sy < 0f ? -1 : 1;
                sh.Modulate = sy < 0f ? new Color(0.7f, 0.75f, 0.9f, 0.85f) : Colors.White;
            }
        }
    }

    public override void _Draw()
    {
        // 受击地面冲击环（画在子节点之前 → 在底座与地面法阵层下缘自然展开）
        if (_flashTimer > 0f && _hp > 0)
        {
            float t = 1f - Mathf.Clamp(_flashTimer / Mathf.Max(0.01f, BattleTuning.CoreFlashTime), 0f, 1f);
            float alpha = (1f - t) * 0.65f;
            Color c = new Color(1.1f, 0.55f, 0.65f, alpha);
            Vector2 center = new Vector2(0f, -2f);
            Vector2 prev = center + new Vector2(38f, 0f);
            float rx = 22f + t * 38f;
            float ry = 6f + t * 12f;
            for (int i = 1; i <= 24; i++)
            {
                float a = Mathf.Tau * i / 24f;
                Vector2 cur = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                DrawLine(prev, cur, c, 2f);
                prev = cur;
            }
        }
    }
}
