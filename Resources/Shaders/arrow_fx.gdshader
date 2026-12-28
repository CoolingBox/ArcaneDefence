shader_type canvas_item;
render_mode unshaded;

// 穿透光箭着色器（Arrow）：能量箭杆 + 亮钢三角箭头 + 速度流光尾迹。
// 局部坐标：飞行方向 +X；quad 110×44，箭头在 x=+18 附近，尾迹向左延伸到 x=-50。

uniform vec4 tint : source_color = vec4(0.65, 1.1, 0.45, 1.0);
instance uniform float phase_seed = 0.0;

void fragment() {
    vec2 p = vec2((UV.x - 0.5) * 110.0, (UV.y - 0.5) * 44.0);
    float t_now = TIME + phase_seed;

    // 1) 三角箭头：hx ∈ [0, 16]
    float hx = p.x - 2.0;
    float head = 0.0;
    if (hx >= 0.0 && hx <= 16.0) {
        float halfw = (1.0 - hx / 16.0) * 6.0 + 0.6;
        head = 1.0 - smoothstep(halfw - 0.8, halfw + 0.5, abs(p.y));
    }
    // 2) 箭杆
    float shaft = step(-26.0, p.x) * step(p.x, 6.0) * (1.0 - smoothstep(1.4, 2.6, abs(p.y)));
    // 3) 箭尾羽
    float fx = p.x + 30.0;
    float feather = 0.0;
    if (fx >= 0.0 && fx <= 9.0) {
        float line_y = 3.0 + (9.0 - fx) * 0.45;
        feather = (1.0 - smoothstep(1.0, 2.2, abs(abs(p.y) - line_y))) * 0.85;
    }
    // 4) 尾部能量流光
    float tail_t = clamp((-p.x - 8.0) / 44.0, 0.0, 1.0);
    float side = step(p.x, -8.0);
    float streak1 = (1.0 - smoothstep(0.5, 1.8, abs(p.y - 3.0 - tail_t * 2.0))) * pow(1.0 - tail_t, 1.4) * side;
    float streak2 = (1.0 - smoothstep(0.5, 1.8, abs(p.y + 3.0 + tail_t * 2.0))) * pow(1.0 - tail_t, 1.4) * side;
    float mid_streak = (1.0 - smoothstep(1.0, 3.5, abs(p.y))) * pow(1.0 - tail_t, 1.2) * side * 0.45;
    float flow = 0.8 + 0.2 * sin(p.x * 0.5 - t_now * 50.0);
    // 5) 柔光晕
    float glow = (1.0 - smoothstep(4.0, 14.0, abs(p.y))) * smoothstep(-50.0, -10.0, p.x) * (1.0 - smoothstep(8.0, 22.0, p.x)) * 0.25;

    vec3 head_col = mix(tint.rgb, vec3(1.35, 1.38, 1.45), 0.65);
    vec3 col = tint.rgb * (glow + mid_streak + (streak1 + streak2) * flow * 0.85 + feather);
    col = mix(col, tint.rgb * 1.3, shaft);
    col = mix(col, head_col, head);

    float alpha = clamp(glow + mid_streak + (streak1 + streak2) * 0.85 + feather + shaft + head, 0.0, 1.0);
    COLOR = vec4(col, alpha);
}
