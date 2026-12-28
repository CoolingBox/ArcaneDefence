// 文件：DamageNumberFx.cs
// 描述：浮动伤害 / 治疗数字（纯表现层，不参与任何伤害结算）。
//       由 BattleScene.SpawnDamageNumber 生成；生命周期内先小弹一下再向上飘并淡出，左右轻微散开避免同点重叠。
//       小字（普攻 tick）用 12px 像素字，重击 / 大额技能字用 24px 像素字（整数像素比例，全程无亚像素缩放）。

using Godot;

public partial class DamageNumberFx : Node2D
{
    private string _text = "";
    private Color _color = new Color(1f, 1f, 1f, 1f);
    private int _fontSize = 12;
    private float _duration = 0.75f;
    private float _timer;
    private float _vy;
    private float _vx;

    public void Setup(Vector2 pos, string text, Color color, bool big, float vx)
    {
        Position = pos;
        _text = text;
        _color = color;
        _fontSize = big ? 24 : 12;
        _duration = big ? 0.80f : 0.62f;
        _timer = _duration;
        _vy = big ? -175f : -135f;
        _vx = vx;
        TextureFilter = TextureFilterEnum.Nearest;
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
        // 上冲初速迅速衰减到缓飘：先弹起再悬停淡出
        _vy = Mathf.MoveToward(_vy, -18f, 360f * dt);
        Position += new Vector2(_vx * dt, _vy * dt);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_timer <= 0f)
        {
            return;
        }
        float t = 1f - _timer / _duration;
        float alpha = t < 0.62f ? 1f : Mathf.Clamp(1f - (t - 0.62f) / 0.38f, 0f, 1f);

        Font font = UIKit.GameFont;
        if (font == null)
        {
            return;
        }
        Vector2 size = font.GetStringSize(_text, HorizontalAlignment.Left, -1f, _fontSize);
        Vector2 origin = new Vector2(-size.X * 0.5f, size.Y * 0.32f);
        Color outline = new Color(0.03f, 0.04f, 0.09f, 0.96f * alpha);
        // 手动 8 方向整数像素偏移画描边（ark-pixel 对 DrawStringOutline 不生效，硬像素描边最稳）
        float o = _fontSize >= 24 ? 2f : 1f;
        Vector2[] dirs = new Vector2[]
        {
            new Vector2(-o, 0f), new Vector2(o, 0f), new Vector2(0f, -o), new Vector2(0f, o),
            new Vector2(-o, -o), new Vector2(o, -o), new Vector2(-o, o), new Vector2(o, o),
        };
        for (int i = 0; i < dirs.Length; i++)
        {
            DrawString(font, origin + dirs[i], _text, HorizontalAlignment.Left, -1f, _fontSize, outline);
        }
        DrawString(font, origin, _text, HorizontalAlignment.Left, -1f, _fontSize, new Color(_color.R, _color.G, _color.B, alpha));
    }
}
