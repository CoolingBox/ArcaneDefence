shader_type canvas_item;
render_mode unshaded;

// 新月形剑气着色器（Wave）：双圆差集切出干净新月（内弧透明镂空），外凸刃口白热高光 + 内部流动能量纹 + 外沿光晕。
// 局部坐标：quad 140×140，新月凸面朝向 +X（右），弧开口朝 -X（左）。

uniform vec4 tint : source_color = vec4(0.50, 1.15, 1.15, 1.0);
instance uniform float phase_seed = 0.0;

float band(float d, float r, float w) {
    return 1.0 - smoothstep(0.0, w, abs(d - r));
}

void fragment() {
    vec2 p = (UV - 0.5) * 140.0;
    float t_now = TIME + phase_seed;
    float pulse = 1.0 + 0.05 * sin(t_now * 26.0);
    p /= pulse;

    // 外圆（圆心略偏左，让新月向右凸）与内切圆（圆心更靠左）相减得到新月
    vec2 c_out = vec2(2.0, 0.0);
    vec2 c_in = vec2(-20.0, 0.0);
    float d_out = length((p - c_out) * vec2(1.0, 0.80));
    float d_in = length((p - c_in) * vec2(1.0, 0.80));

    float outer_r = 44.0;
    float inner_r = 40.0;
    float blade_out = 1.0 - smoothstep(outer_r - 1.0, outer_r + 1.0, d_out);
    float inside_cut = smoothstep(inner_r - 1.0, inner_r + 1.0, d_in);
    float blade = blade_out * inside_cut;

    // 刃口亮边：靠近内弧与上下尖角最亮，外凸弧为能量主色
    float inner_edge = band(d_in, inner_r + 2.0, 2.6) * blade_out;
    float outer_edge = band(d_out, outer_r - 1.5, 3.0) * inside_cut;

    // 内部流动能量波纹（沿弧传播）
    float flow = 0.5 + 0.5 * sin(p.y * 0.35 - t_now * 28.0 + d_out * 0.12);
    vec3 body_col = mix(tint.rgb * 0.65, tint.rgb * 1.35, flow);

    // 外部柔光晕
    float glow_out = (1.0 - smoothstep(outer_r - 2.0, outer_r + 22.0, d_out)) * step(inner_r - 4.0, d_in) * 0.25;
    float glow_inner = (1.0 - smoothstep(inner_r, inner_r + 14.0, d_in)) * 0.0;

    vec3 col = body_col * blade;
    col += tint.rgb * outer_edge * 0.9;
    col += vec3(1.35, 1.45, 1.5) * inner_edge * 1.1;
    col += tint.rgb * (glow_out + glow_inner);

    float alpha = clamp(blade * 0.92 + outer_edge * 0.7 + inner_edge * 0.8 + glow_out * 0.8, 0.0, 1.0);
    COLOR = vec4(col, alpha);
}
