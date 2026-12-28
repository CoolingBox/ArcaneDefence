shader_type canvas_item;
render_mode unshaded;

// 追踪类英雄投射物（Bolt 奥术弹 / Frost 冰晶弹 / Holy 圣光星弹）共用着色器，用 style 区分形态（不再只换颜色）：
//   style = 0 Bolt 奥术弹：深靛外晕环 + 能量球 + 三段旋转奥术符弧 + 双丝流动拖尾（白芯 >1 吃 HDR Glow）。
//   style = 1 Frost 冰晶弹：尖头朝前的菱形冰晶（内部亮脊与切面）+ 背后双螺旋冰雾丝带 + 星芒。
//   style = 2 Holy 圣光弹：四芒星光弹头（十字光芒）+ 柔和光晕 + 尾迹闪烁星尘。
// 局部坐标：弹头中心 (head_x, 0)，飞行方向 +X，拖尾朝 -X。

uniform vec4 c_core : source_color = vec4(1.0, 0.98, 1.0, 1.0);
uniform vec4 c_mid : source_color = vec4(0.46, 0.86, 1.0, 1.0);
uniform vec4 c_edge : source_color = vec4(0.27, 0.11, 0.80, 1.0);
uniform float quad_w = 96.0;
uniform float quad_h = 60.0;
uniform float head_x = 10.0;
uniform int style = 0;
instance uniform float phase_seed = 0.0;

float band(float d, float r, float w) {
    return 1.0 - smoothstep(0.0, w, abs(d - r));
}

void fragment() {
    vec2 p = vec2((UV.x - 0.5) * quad_w - head_x, (UV.y - 0.5) * quad_h);
    float r = length(p);
    float ang = atan(p.y, p.x + 0.0006);
    float t_now = TIME + phase_seed;

    vec3 col = vec3(0.0);
    float alpha = 0.0;

    if (style == 1) {
        // ---------------- 冰晶弹 ----------------
        float d_dia = abs(p.x) * 0.62 + abs(p.y) * 1.05;
        float body = 1.0 - smoothstep(13.5, 15.5, d_dia);
        float rim = band(d_dia, 13.5, 1.6);
        vec3 ice_body = mix(vec3(0.20, 0.62, 1.05), c_mid.rgb, clamp(0.5 - p.y * 0.06 + p.x * 0.02, 0.0, 1.0));
        float ridge = 1.0 - smoothstep(1.2, 3.0, abs(p.y + p.x * 0.08));
        float core = (1.0 - smoothstep(3.0, 7.0, r)) * 0.85;

        float t = clamp(-p.x / 56.0, 0.0, 1.0);
        float side = step(p.x, 0.0);
        float s1 = sin(p.x * 0.22 + t_now * 18.0) * 5.5 * t;
        float s2 = sin(p.x * 0.22 + t_now * 18.0 + 3.14159) * 5.5 * t;
        float tail1 = (1.0 - smoothstep(1.5, 4.5, abs(p.y - s1))) * pow(1.0 - t, 1.3) * side;
        float tail2 = (1.0 - smoothstep(1.5, 4.5, abs(p.y - s2))) * pow(1.0 - t, 1.3) * side;
        float mist = (1.0 - smoothstep(0.0, 9.0 * (1.0 - t) + 2.0, abs(p.y))) * pow(1.0 - t, 1.6) * side * 0.30;
        float cross_glint = (1.0 - smoothstep(0.0, 1.6, min(abs(p.x), abs(p.y)))) * (1.0 - smoothstep(6.0, 22.0, max(abs(p.x), abs(p.y)))) * 0.5;
        float glow = smoothstep(28.0, 8.0, r) * 0.28;

        col = mix(ice_body, vec3(1.25, 1.45, 1.55), ridge * 0.75);
        col = mix(col, c_core.rgb * 1.3, core);
        col += vec3(0.55, 0.95, 1.25) * (tail1 + tail2) * 0.85;
        col += c_edge.rgb * mist;
        col += vec3(0.8, 1.1, 1.3) * cross_glint;
        alpha = clamp(body * 0.96 + tail1 * 0.7 + tail2 * 0.7 + mist + glow + cross_glint * 0.6, 0.0, 1.0);
        alpha = max(alpha, rim * 0.95);
    } else if (style == 2) {
        // ---------------- 圣光星弹 ----------------
        float ax = abs(p.x);
        float ay = abs(p.y);
        float star_x = exp(-ay * 0.55) * (1.0 - smoothstep(6.0, 26.0, ax));
        float star_y = exp(-ax * 0.55) * (1.0 - smoothstep(6.0, 24.0, ay));
        float star = max(star_x, star_y);
        float core = 1.0 - smoothstep(3.0, 9.5, r);
        float halo = smoothstep(24.0, 5.0, r);

        float dust = 0.0;
        for (int i = 1; i <= 5; i++) {
            float fi = float(i);
            float bx = -fi * 9.0 - mod(t_now * 55.0 + fi * 13.0, 9.0);
            float by = sin(fi * 2.3 + t_now * 6.0) * (3.0 + fi * 1.2);
            vec2 dp = p - vec2(bx, by);
            float d_star = max(exp(-abs(dp.x) * 1.2 - abs(dp.y) * 0.35), exp(-abs(dp.y) * 1.2 - abs(dp.x) * 0.35));
            dust += d_star * (1.0 - fi / 6.0);
        }

        col = c_mid.rgb * (halo * 0.85 + star * 1.15);
        col = mix(col, c_core.rgb * 1.5, core);
        col += vec3(1.2, 1.15, 0.85) * dust;
        alpha = clamp(halo * 0.55 + star * 0.95 + core + dust * 0.85, 0.0, 1.0);
    } else {
        // ---------------- 奥术能量弹（强化版） ----------------
        float aura = smoothstep(26.0, 4.0, r);
        float halo = smoothstep(16.5, 2.5, r);
        float core = smoothstep(7.5, 0.8, r);
        float rim_ring = band(r, 13.5, 2.0);

        float tail_len = 56.0;
        float t = clamp(-p.x / tail_len, 0.0, 1.0);
        float side = step(p.x, 0.0);
        float wave1 = sin(p.x * 0.32 + t_now * 22.0) * 3.6 * t;
        float wave2 = sin(p.x * 0.32 + t_now * 22.0 + 3.14159) * 3.6 * t;
        float tw = mix(6.5, 1.5, pow(t, 0.8));
        float tail1 = (1.0 - smoothstep(tw * 0.4, tw, abs(p.y - wave1))) * pow(1.0 - t, 1.2) * side;
        float tail2 = (1.0 - smoothstep(2.0, 5.0, abs(p.y - wave2))) * pow(1.0 - t, 1.4) * side * 0.55;
        float flow = 0.78 + 0.22 * sin(p.x * 0.75 - t_now * 30.0);
        tail1 *= flow;

        float swirl_r = 16.0 + sin(t_now * 9.0) * 1.5;
        float seg = smoothstep(0.25, 0.65, sin(ang * 3.0 + t_now * 11.0));
        float swirl = band(r, swirl_r, 1.8) * seg * 0.85;
        float outer_glow = (1.0 - smoothstep(14.0, 25.0, r)) * 0.30;

        vec3 col_edge = c_edge.rgb * 0.75;
        vec3 c = col_edge * (outer_glow + rim_ring * 0.6);
        c = mix(c, c_mid.rgb * 1.15, clamp(halo + tail1 * 0.9 + tail2 * 0.7, 0.0, 1.0));
        c = mix(c, c_core.rgb * 1.35, core);
        c += c_mid.rgb * (swirl * 1.1 + tail2 * 0.8);

        col = c;
        alpha = clamp(outer_glow + rim_ring * 0.55 + aura * 0.55 + halo * 0.6 + (tail1 + tail2) * 0.85 + swirl * 0.8, 0.0, 1.0);
    }

    COLOR = vec4(col, alpha);
}
