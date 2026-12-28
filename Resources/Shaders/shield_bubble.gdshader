shader_type canvas_item;
render_mode unshaded, blend_add;

// 护盾气泡（仅英雄有护盾值 _shield > 0 时显示，FxQuad 自绘矩形，本 shader 画椭圆护罩）：
//   外缘亮边 + 内部极淡填充 + 顶部高光弧 + 斜向流动扫光；加色混合，强度随护盾比例微调。
// 颜色偏冰蓝，和「护身符文」的蓝盾条、寒冰主题一致；亮度 >1 的部分交给全局 HDR Glow。

uniform vec4 tint : source_color = vec4(0.55, 0.86, 1.30, 1.0);
uniform vec2 quad_size = vec2(104.0, 118.0);
uniform float strength : hint_range(0.0, 1.5) = 1.0;

float band(float d, float r, float w) {
    return 1.0 - smoothstep(0.0, w, abs(d - r));
}

void fragment() {
    vec2 p = (UV - 0.5) * 2.0;
    float d = length(p);
    if (d > 1.02) {
        discard;
    }
    float ang = atan(p.y, p.x + 0.0001);

    // 外缘亮边 + 柔和内缘
    float edge = smoothstep(0.80, 0.94, d) * (1.0 - smoothstep(0.94, 1.0, d));
    float ring = band(d, 0.92, 0.035);
    // 内部淡雾
    float body = (1.0 - smoothstep(0.0, 0.95, d)) * 0.08;
    // 顶部高光弧（-sin(ang) 方向为头顶）
    float topGlow = smoothstep(0.35, 1.0, -sin(ang)) * smoothstep(0.30, 0.80, d) * (1.0 - smoothstep(0.84, 0.97, d)) * 0.55;
    // 斜向流动扫光
    float sweep = pow(0.5 + 0.5 * sin((p.x + p.y) * 5.5 - TIME * 2.6), 6.0) * (1.0 - smoothstep(0.55, 0.95, d)) * 0.22;

    float pulse = 0.90 + 0.10 * sin(TIME * 4.0);
    float a = (edge * 0.55 + ring * 0.60 + topGlow + body + sweep) * strength * pulse;
    COLOR = vec4(tint.rgb * a, 1.0);
}
