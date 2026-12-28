// 文件：ChainLightningFx.cs
// 描述：连锁闪电折线特效（纯表现，伤害在 HeroUnit.DoChainLightning 里瞬发结算）。
//       2026-12-26 视觉升级：预生成 3 套锯齿相位每 0.035s 切换（闪电持续“抖动电弧”感而非静止折线），
//       每段附加 2 条细分支电弧，并在每个跳电节点画十字电火花闪光；寿命内整体淡出后自毁。

using System.Collections.Generic;
using Godot;

public partial class ChainLightningFx : Node2D
{
    // 外层按段存 3 个相位变体；细分支与节点闪光单独存
    private readonly List<List<List<Vector2>>> _variants = new List<List<List<Vector2>>>();
    private readonly List<List<Vector2>> _branches = new List<List<Vector2>>();
    private readonly List<Vector2> _nodes = new List<Vector2>();
    private Color _color = new Color(0.6f, 0.9f, 1.4f);
    private float _duration = 0.24f;
    private float _timer;
    private float _flickerTimer;
    private int _phaseIndex;

    public void Setup(List<Vector2> points, Color color, float duration)
    {
        _variants.Clear();
        _branches.Clear();
        _nodes.Clear();
        _color = color;
        _duration = duration > 0.01f ? duration : 0.24f;
        _timer = _duration;
        _flickerTimer = 0f;
        _phaseIndex = 0;
        if (points == null)
        {
            return;
        }
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0)
            {
                _nodes.Add(points[i]);
            }
            if (i + 1 >= points.Count)
            {
                continue;
            }
            List<List<Vector2>> segVariants = new List<List<Vector2>>();
            for (int v = 0; v < 3; v++)
            {
                segVariants.Add(BuildJag(points[i], points[i + 1], 12f));
            }
            _variants.Add(segVariants);
            AddBranches(points[i], points[i + 1], 2);
        }
        QueueRedraw();
    }

    private void AddBranches(Vector2 a, Vector2 b, int count)
    {
        Vector2 d = b - a;
        float len = d.Length();
        if (len < 20f)
        {
            return;
        }
        Vector2 dir = d / len;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        for (int k = 0; k < count; k++)
        {
            float t = 0.25f + GD.Randf() * 0.5f;
            Vector2 start = a + d * t;
            float side = k % 2 == 0 ? 1f : -1f;
            Vector2 mid = start + dir * (len * 0.12f) + perp * side * (12f + GD.Randf() * 14f);
            Vector2 end = mid + dir * (len * 0.10f) + perp * side * 8f;
            List<Vector2> br = new List<Vector2>();
            br.Add(start);
            br.Add(mid);
            br.Add(end);
            _branches.Add(br);
        }
    }

    private static List<Vector2> BuildJag(Vector2 a, Vector2 b, float amp)
    {
        List<Vector2> pts = new List<Vector2>();
        Vector2 d = b - a;
        float len = d.Length();
        Vector2 dir = len > 0.001f ? d / len : Vector2.Right;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        int segs = Mathf.Max(3, (int)(len / 22f));
        pts.Add(a);
        for (int i = 1; i < segs; i++)
        {
            float t = (float)i / segs;
            float off = (GD.Randf() * 2f - 1f) * amp;
            pts.Add(a + d * t + perp * off);
        }
        pts.Add(b);
        return pts;
    }

    public override void _Process(double delta)
    {
        if (_timer <= 0f)
        {
            return;
        }
        float dt = (float)delta;
        _timer -= dt;
        if (_timer <= 0f)
        {
            QueueFree();
            return;
        }
        _flickerTimer += dt;
        if (_flickerTimer >= 0.035f)
        {
            _flickerTimer = 0f;
            _phaseIndex = (_phaseIndex + 1) % 3;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_timer <= 0f)
        {
            return;
        }
        float a = Mathf.Clamp(_timer / _duration, 0f, 1f);
        float flickerBoost = _phaseIndex == 1 ? 1.15f : 1f;
        Color glow = new Color(_color.R, _color.G, _color.B, 0.34f * a);
        Color mid = new Color(_color.R * 1.1f, _color.G * 1.1f, _color.B * 1.2f, 0.75f * a);
        Color core = new Color(1.5f * flickerBoost, 1.55f * flickerBoost, 1.85f * flickerBoost, 0.95f * a);

        for (int k = 0; k < _variants.Count; k++)
        {
            List<Vector2> pts = _variants[k][_phaseIndex % _variants[k].Count];
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                DrawLine(pts[i], pts[i + 1], glow, 8f);
                DrawLine(pts[i], pts[i + 1], mid, 3.5f);
                DrawLine(pts[i], pts[i + 1], core, 1.8f);
            }
        }
        Color branchCol = new Color(1.15f, 1.25f, 1.5f, 0.65f * a);
        for (int b = 0; b < _branches.Count; b++)
        {
            List<Vector2> br = _branches[b];
            for (int i = 0; i + 1 < br.Count; i++)
            {
                DrawLine(br[i], br[i + 1], branchCol, 1.5f);
            }
        }
        // 落点十字电火花闪光
        for (int n = 0; n < _nodes.Count; n++)
        {
            Vector2 p = _nodes[n];
            float r = (8f + 4f * Mathf.Sin(Time.GetTicksMsec() * 0.04f + n)) * (0.5f + 0.5f * a);
            Color flashCol = new Color(1.3f, 1.4f, 1.7f, 0.75f * a);
            DrawCircle(p, r * 0.8f, new Color(_color.R, _color.G, _color.B, 0.35f * a));
            DrawLine(p - new Vector2(r, 0f), p + new Vector2(r, 0f), flashCol, 2f);
            DrawLine(p - new Vector2(0f, r), p + new Vector2(0f, r), flashCol, 2f);
        }
    }
}
