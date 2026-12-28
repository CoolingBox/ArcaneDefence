// 文件：MeteorStreakFx.cs
// 描述：陨星天降尾焰（纯表现，附加在 BattleFx 的 Meteor 形态下）：一颗燃烧陨石从右上夜空高速砸向落点，
//       约 0.11 秒落地（对应 battle_fx.gdshader fx_kind=4 前 12% 的落地窗口），随后余焰拖尾迅速消散。
//       伤害仍在 CastMeteor 原时刻按原公式结算，本类只负责「看得见天上有陨石砸下来」。

using Godot;

public partial class MeteorStreakFx : Node2D
{
    private Vector2 _fromLocal;
    private float _duration = 0.11f;
    private float _trailHold = 0.12f;
    private float _timer;
    private bool _landed;

    public void Setup(Vector2 targetWorld)
    {
        Position = targetWorld;
        _fromLocal = new Vector2(220f, -380f);
        _timer = _duration + _trailHold;
        // 独立普通材质，避免继承父 BattleFx 的能量环 ShaderMaterial
        Material = new CanvasItemMaterial();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _timer -= dt;
        if (_timer <= 0f)
        {
            QueueFree();
            return;
        }
        if (!_landed && _timer <= _trailHold)
        {
            _landed = true;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 headPos;
        float alpha;
        if (!_landed)
        {
            float p = 1f - Mathf.Clamp((_timer - _trailHold) / _duration, 0f, 1f);
            float ease = p * p;   // 加速坠落
            headPos = _fromLocal.Lerp(Vector2.Zero, ease);
            alpha = 1f;
        }
        else
        {
            float p = 1f - Mathf.Clamp(_timer / _trailHold, 0f, 1f);
            headPos = Vector2.Zero;
            alpha = 1f - p;
        }

        Vector2 dir = (Vector2.Zero - _fromLocal).Normalized();
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        float tailLen = 150f * (0.4f + 0.6f * alpha);
        Vector2 tailEnd = headPos - dir * tailLen;

        // 外焰锥体（橙红） + 内焰（亮金） + 白热陨石核
        Vector2[] outer =
        {
            tailEnd,
            headPos + perp * 18f + dir * 6f,
            headPos - perp * 18f + dir * 6f,
        };
        Vector2[] inner =
        {
            tailEnd.Lerp(headPos, 0.25f),
            headPos + perp * 10f + dir * 8f,
            headPos - perp * 10f + dir * 8f,
        };
        DrawColoredPolygon(outer, new Color(1.35f, 0.32f, 0.12f, 0.42f * alpha));
        DrawColoredPolygon(inner, new Color(1.7f, 0.95f, 0.30f, 0.85f * alpha));
        DrawCircle(headPos, 13f, new Color(2.0f, 1.5f, 0.8f, 0.85f * alpha));
        DrawCircle(headPos, 7f, new Color(2.5f, 2.3f, 1.9f, alpha));

        // 周围飞溅的像素火星点
        for (int i = 0; i < 5; i++)
        {
            float f = (float)(i + 1) / 6f;
            Vector2 sp = tailEnd.Lerp(headPos, f) + perp * Mathf.Sin(Time.GetTicksMsec() * 0.02f + i * 2.1f) * 14f * f;
            DrawRect(new Rect2(Mathf.Round(sp.X) - 2f, Mathf.Round(sp.Y) - 2f, 4f, 4f), new Color(1.6f, 0.9f, 0.25f, 0.8f * alpha));
        }
    }
}
