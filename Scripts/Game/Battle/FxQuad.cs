// 文件：FxQuad.cs
// 描述：着色器特效片（通用）：Node2D 自绘一块居中矩形并挂 ShaderMaterial。
//       用于脚下法阵 / 精英光环（aura_ground.gdshader）与护盾气泡（shield_bubble.gdshader）。
//       Mat 暴露给宿主每帧写参数（intensity / strength）；shader 缺失时 Mat 为 null，不绘制（特效降级但不报错）。

using Godot;

public partial class FxQuad : Node2D
{
    private Vector2 _size = new Vector2(64f, 64f);

    public ShaderMaterial Mat { get; private set; }

    public void Setup(string shaderPath, Vector2 size, Color tint, Vector2 offset)
    {
        _size = size;
        Position = offset;
        Shader shader = ResourceLoader.Load<Shader>(shaderPath);
        if (shader != null)
        {
            Mat = new ShaderMaterial();
            Mat.Shader = shader;
            Mat.SetShaderParameter("tint", tint);
            Mat.SetShaderParameter("quad_size", size);
            Material = Mat;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Mat != null)
        {
            DrawRect(new Rect2(-_size * 0.5f, _size), Colors.White);
        }
    }
}
