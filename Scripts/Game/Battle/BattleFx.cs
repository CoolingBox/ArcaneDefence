// 文件：BattleFx.cs
// 描述：战场一次性范围特效（纯表现不结算伤害）：按 FxKind 分形态走 battle_fx.gdshader。
//         Generic  通用奥术爆发（双六芒环 + 放射光 + 像素火星）
//         Frost    霜环新星（六角冰阵 + 冰星芒 + 冰晶碎片）
//         Fire     炎爆火球（翻涌火球 + 冲击环 + 火星）
//         Heal     圣愈之光（上升光柱 + 治疗十字符文）
//         Meteor   陨星冲击（先由子节点 MeteorStreakFx 画天降尾焰，再播大火球与双冲击环）
//       quad 半宽 = radius * 1.2（shader 内 r = length(UV 中心化 * 2.4)，r = 1.0 即目标半径），火星不出界。
//       由 BattleScene 加入 _fxRoot 层（ZIndex=5），不会盖到商店/三选一弹窗或 HUD 上。

using Godot;

public enum FxKind
{
    Generic = 0,
    Frost = 1,
    Fire = 2,
    Heal = 3,
    Meteor = 4,
}

public partial class BattleFx : Node2D
{
    private float _radius;
    private Color _color;
    private float _duration;
    private float _elapsed;
    private ShaderMaterial _mat;

    public void Setup(Vector2 pos, float radius, Color color, float duration, FxKind kind = FxKind.Generic)
    {
        Position = pos;
        _radius = Mathf.Max(4f, radius);
        _color = color;
        _duration = Mathf.Max(0.05f, duration);
        Shader shader = ResourceLoader.Load<Shader>("res://Resources/Shaders/battle_fx.gdshader");
        if (shader != null)
        {
            _mat = new ShaderMaterial();
            _mat.Shader = shader;
            _mat.SetShaderParameter("fx_color", color);
            _mat.SetShaderParameter("fx_kind", (int)kind);
            _mat.SetShaderParameter("seed", GD.Randf());
            _mat.SetShaderParameter("progress", 0f);
            Material = _mat;
        }
        if (kind == FxKind.Meteor)
        {
            MeteorStreakFx streak = new MeteorStreakFx();
            AddChild(streak);
            streak.Position = Vector2.Zero;
            streak.Setup(Vector2.Zero);
        }
    }

    public override void _Process(double delta)
    {
        _elapsed += (float)delta;
        if (_elapsed >= _duration)
        {
            QueueFree();
            return;
        }
        if (_mat != null)
        {
            _mat.SetShaderParameter("progress", Mathf.Clamp(_elapsed / _duration, 0f, 1f));
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_mat != null)
        {
            float half = _radius * 1.2f;
            DrawRect(new Rect2(-half, -half, half * 2f, half * 2f), Colors.White);
            return;
        }
        // 兜底（shader 缺失）：旧版自绘圆环
        float t = Mathf.Clamp(_elapsed / _duration, 0f, 1f);
        float ringT = Mathf.Min(1f, t * 1.5f);
        float ringR = _radius * (0.30f + 0.70f * ringT);
        DrawCircle(Vector2.Zero, ringR, new Color(_color.R, _color.G, _color.B, 0.16f * (1f - t)));
        DrawArc(Vector2.Zero, ringR, 0f, Mathf.Tau, 28, new Color(_color.R, _color.G, _color.B, (1f - t) * 0.9f), 4f, false);
    }
}
