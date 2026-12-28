shader_type canvas_item;
render_mode unshaded, blend_add;

// 脚下法阵 / 地面光环（FxQuad 自绘矩形，本 shader 画椭圆环 + 刻度 + 内辉）：
//   英雄：职业色的奥术法阵（施法时变亮）；精英 / Boss 魔物：橙红威压光环（狂暴时变亮）。
// 局部坐标：矩形 [quad_size]，UV 0..1 → p ∈ [-1,1] 的椭圆归一化坐标（横纵比不拉伸环）。
// 加色混合：底面是深色石板，叠亮环读得清；颜色 >1.0 的部分交给全局 HDR Glow。

uniform vec4 tint : source_color = vec4(0.70, 0.65, 1.30, 1.0);
uniform vec2 quad_size = vec2(120.0, 44.0);
uniform float intensity : hint_range(0.0, 2.0) = 0.45;

float band(float d, float r, float w) {
    return 1.0 - smoothstep(0.0, w, abs(d - r));
}

void fragment() {
    vec2 p = (UV - 0.5) * 2.0;
    float d = length(p);
    if (d > 1.05) {
        discard;
    }
    float ang = atan(p.y, p.x + 0.0001);

    // 外圈：8 段刻度沿反方向缓慢旋转
    float seg = smoothstep(0.15, 0.75, abs(sin(ang * 4.0 - TIME * 1.3)));
    float outer = band(d, 0.88, 0.045) * (0.55 + 0.45 * seg);
    // 内圈细环 + 淡淡的底光
    float inner = band(d, 0.58, 0.025) * 0.55;
    float glow = (1.0 - smoothstep(0.15, 0.92, d)) * 0.10;

    // 呼吸脉动
    float pulse = 0.86 + 0.14 * sin(TIME * 3.0);
    float a = (outer * 0.80 + inner + glow) * intensity * pulse;
    COLOR = vec4(tint.rgb * a, 1.0);
}
