// 文件：HitSparkFx.cs
// 描述：像素方块粒子火花（命中火花 / 击杀余烬飞散），纯表现不参与结算。
//       粒子位置量化到整数像素绘制，方块边硬不糊，匹配像素立绘风格；支持重力与空气阻尼。

using System.Collections.Generic;
using Godot;

public partial class HitSparkFx : Node2D
{
    private sealed class Particle
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Size;
        public float MaxLife;
        public float Life;
        public Color Color;
    }

    private readonly List<Particle> _parts = new List<Particle>();
    private float _gravity = 360f;

    /// <summary>count 颗像素火花从 pos 向外飞散。power 控制初速倍率（1 = 普攻命中，1.4 = 击杀爆发）。</summary>
    public void Setup(Vector2 pos, Color mainColor, int count, float power, bool withGravity)
    {
        Position = pos;
        _gravity = withGravity ? 420f : 120f;
        for (int i = 0; i < count; i++)
        {
            Particle p = new Particle();
            float angle = GD.Randf() * Mathf.Tau;
            float speed = (70f + GD.Randf() * 130f) * power;
            p.Pos = new Vector2(GD.Randf() * 8f - 4f, GD.Randf() * 8f - 4f);
            p.Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed - 40f * power);
            p.MaxLife = 0.24f + GD.Randf() * 0.20f;
            p.Life = p.MaxLife;
            p.Size = GD.Randf() < 0.35f ? 4f : 3f;
            if (i % 3 == 0)
            {
                p.Color = new Color(1.35f, 1.32f, 1.15f, 1f);
            }
            else
            {
                p.Color = mainColor;
            }
            _parts.Add(p);
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool anyAlive = false;
        for (int i = 0; i < _parts.Count; i++)
        {
            Particle p = _parts[i];
            if (p.Life <= 0f)
            {
                continue;
            }
            p.Life -= dt;
            if (p.Life > 0f)
            {
                anyAlive = true;
                p.Vel *= Mathf.Max(0f, 1f - 2.6f * dt);
                p.Vel.Y += _gravity * dt;
                p.Pos += p.Vel * dt;
            }
        }
        if (!anyAlive)
        {
            QueueFree();
            return;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < _parts.Count; i++)
        {
            Particle p = _parts[i];
            if (p.Life <= 0f)
            {
                continue;
            }
            float ratio = Mathf.Clamp(p.Life / p.MaxLife, 0f, 1f);
            Vector2 snap = new Vector2(Mathf.Round(p.Pos.X), Mathf.Round(p.Pos.Y));
            float s = Mathf.Max(2f, Mathf.Round(p.Size * (0.45f + 0.55f * ratio)));
            // 外圈半透明色晕 + 内核实心块（像素方块）
            Color halo = new Color(p.Color.R, p.Color.G, p.Color.B, 0.35f * ratio);
            DrawRect(new Rect2(snap.X - s, snap.Y - s, s * 2f, s * 2f), halo);
            DrawRect(new Rect2(snap.X - s * 0.5f, snap.Y - s * 0.5f, s, s), new Color(p.Color.R, p.Color.G, p.Color.B, ratio));
        }
    }
}
