shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

// 范围一次性技能特效（BattleFx）—— 预乘 alpha 模式（blend_premul_alpha）：
//   实心像素块部分输出 COLOR = vec4(col * a, a)，在亮石地上也能画出饱和的深红/冰蓝/草绿；
//   纯发光晕与火星额外加进 rgb 而不加 alpha（加色发光），交给全局 HDR Glow 出 bloom。
// fx_kind：
//   0 Generic 奥术爆发：双层六芒环 + 放射光 + 像素火星
//   1 Frost 霜环新星：实心青蓝六角冰阵 + 冰星芒 + 冰晶碎片
//   2 Fire 炎爆火球：像素阶梯色带火球（深红→橙红→亮橙→白黄）+ 冲击环 + 火星
//   3 Heal 圣愈之光：柔光光柱 + 治疗十字符文 + 底部光环 + 上升光点
//   4 Meteor 陨星冲击：前 12% 配合天降流星落地，随后像素阶梯火球爆发并碎块缩减消散 + 双冲击环

uniform vec4 fx_color : source_color = vec4(0.60, 0.85, 1.0, 1.0);
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float boost = 1.35;
uniform int fx_kind = 0;
uniform float seed = 0.0;

float band(float d, float r, float w) {
    return 1.0 - smoothstep(0.0, w, abs(d - r));
}

float hash11(float p) {
    p = fract(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return fract(p);
}

float quant_angle(float a, float sectors) {
    return floor((a + 3.14159265) / 6.2831853 * sectors) / sectors * 6.2831853 - 3.14159265;
}

float hex_dist(vec2 p, float rot) {
    float c = cos(rot);
    float s = sin(rot);
    vec2 q = vec2(c * p.x - s * p.y, s * p.x + c * p.y);
    q = abs(q);
    return max(q.x * 0.866025 + q.y * 0.5, q.y);
}

float pixel_sparks(vec2 p, float t, int count, float max_r, float gravity, float base_size) {
    float acc = 0.0;
    float ang0 = seed * 6.2831;
    for (int i = 0; i < 16; i++) {
        if (i >= count) {
            break;
        }
        float fi = float(i);
        float h = hash11(fi * 17.3 + seed * 91.7);
        float a = ang0 + fi * 6.283185 / float(count) + (h - 0.5) * 0.35;
        float speed = max_r * (0.62 + 0.38 * h);
        float delay = h * 0.12;
        float tt = max(0.0, t - delay);
        float dist = speed * (1.0 - pow(max(0.0, 1.0 - min(tt, 1.0)), 2.2));
        vec2 pos = vec2(cos(a) * dist, sin(a) * dist + gravity * tt * tt * max_r);
        vec2 d = abs(p - pos);
        float box_size = max(0.001, base_size * (1.0 - t * 0.7));
        float box = (1.0 - step(box_size, d.x)) * (1.0 - step(box_size, d.y));
        acc += box * (1.0 - t) * step(delay, t);
    }
    return acc;
}

void fragment() {
    vec2 p = (UV - 0.5) * 2.4;
    float r = length(p);
    float ang = atan(p.y, p.x + 0.0001);
    float t = clamp(progress, 0.0, 1.0);
    float fade = 1.0 - t;

    float alpha = 0.0;
    vec3 body = vec3(0.0);
    vec3 add = vec3(0.0);

    if (fx_kind == 1) {
        // 霜环：实心六角冰蓝环 + 内层细六芒 + 加色冰星与冰晶
        float ring1 = band(hex_dist(p, t * 0.8), mix(0.25, 0.95, min(1.0, t * 2.4)), 0.045);
        float ring2 = band(hex_dist(p, -t * 1.3 + 0.52), mix(0.15, 0.68, min(1.0, t * 2.8)), 0.028);
        alpha = clamp((ring1 + ring2 * 0.8) * fade * 1.2, 0.0, 0.92);
        body = mix(fx_color.rgb, vec3(0.35, 0.78, 1.15), 0.45);
        float spike = pow(abs(cos(ang * 3.0 + t)), 14.0) * (1.0 - smoothstep(0.1, 0.95, r));
        float frost_mist = (1.0 - smoothstep(0.2, 0.95, r)) * 0.22;
        float shards = pixel_sparks(p, t, 10, 0.95, 0.15, 0.03);
        add = fx_color.rgb * (spike * 0.55 + frost_mist) * fade + vec3(0.7, 1.15, 1.4) * shards * fade;
    } else if (fx_kind == 2) {
        // 炎爆：硬边像素阶梯火球 + 加色冲击环与火星
        float wob = 0.09 * sin(quant_angle(ang, 28.0) * 6.0 + seed * 12.0) + 0.06 * sin(quant_angle(ang, 28.0) * 11.0);
        float fire_r = mix(0.14, 0.78, pow(min(1.0, t * 3.2), 0.55)) * (1.0 - pow(max(0.0, t - 0.45) / 0.55, 1.2) * 0.85);
        float rq = length(floor(p * 30.0 + 0.5) / 30.0);
        float fd = rq / max(fire_r + wob * min(1.0, t * 4.0), 0.001);
        float sil = step(fd, 1.02) * step(t, 0.96);
        alpha = sil;
        vec3 c_band = vec3(0.55, 0.10, 0.04);                       // 外圈深红
        if (fd < 0.84) { c_band = fx_color.rgb; }                    // 橙红
        if (fd < 0.58) { c_band = mix(fx_color.rgb, vec3(1.3, 0.85, 0.25), 0.55); }  // 亮橙
        if (fd < 0.30) { c_band = vec3(1.35, 1.2, 0.8); }            // 白黄核
        body = c_band * (fd < 0.30 ? 1.5 : 1.0);

        float shock = band(r, mix(0.2, 1.08, min(1.0, t * 1.7)), 0.03) * pow(fade, 1.5);
        float sparks = pixel_sparks(floor(p * 30.0 + 0.5) / 30.0, t, 14, 1.08, 0.55, 0.03);
        add = fx_color.rgb * shock * 1.1 + vec3(1.3, 0.75, 0.2) * sparks * 1.4;
    } else if (fx_kind == 3) {
        // 圣愈之光：十字符文与底环用半透明上色，光柱辉光走加色
        float env = min(1.0, t * 8.0) * pow(max(0.0, fade), 1.2);
        float ring = band(r, mix(0.25, 0.85, t), 0.055) * env;
        float crosses = 0.0;
        for (int i = 0; i < 4; i++) {
            float fi = float(i);
            float phase = fract(t * 1.1 + fi * 0.23 + seed * 0.5);
            vec2 cp = vec2((fi - 1.5) * 0.28 + sin(phase * 6.0 + fi) * 0.05, 0.35 - phase * 0.95);
            vec2 d = abs(p - cp);
            float cross_sdf = min(max(d.x - 0.10, d.y - 0.032), max(d.x - 0.032, d.y - 0.10));
            float cm = 1.0 - smoothstep(-0.005, 0.018, cross_sdf);
            crosses += cm * sin(phase * 3.14159) * env;
        }
        alpha = clamp(ring * 0.8 + crosses, 0.0, 0.88);
        body = mix(fx_color.rgb, vec3(0.45, 1.05, 0.60), 0.4);
        float pillar = (1.0 - smoothstep(0.08, 0.42, abs(p.x))) * (1.0 - smoothstep(0.15, 1.05, abs(p.y))) * 0.35;
        float sparks = pixel_sparks(p, t, 8, 0.75, -0.4, 0.02) * 0.8;
        add = fx_color.rgb * (pillar * env + sparks);
    } else if (fx_kind == 4) {
        // 陨星冲击：前 12% 等陨石落地，随后硬边像素大火球扩开→碎块缩减 + 双冲击环
        float local_t = clamp((t - 0.12) / 0.88, 0.0, 1.0);
        float life_env = min(1.0, local_t * 20.0);
        float grow = min(1.0, local_t * 3.2);
        float shrink = 1.0 - pow(max(0.0, local_t - 0.40) / 0.60, 1.1) * 0.92;
        float fire_r = mix(0.10, 0.86, pow(grow, 0.55)) * shrink;
        float wob = 0.10 * sin(quant_angle(ang, 28.0) * 7.0 + seed * 9.0) + 0.05 * sin(quant_angle(ang, 28.0) * 13.0);
        float rq = length(floor(p * 28.0 + 0.5) / 28.0);
        float fd = rq / max(fire_r + wob * grow, 0.001);
        alpha = step(fd, 1.02) * life_env * step(0.001, fire_r);
        vec3 c_band = vec3(0.50, 0.09, 0.03);
        if (fd < 0.85) { c_band = fx_color.rgb; }
        if (fd < 0.60) { c_band = mix(fx_color.rgb, vec3(1.3, 0.88, 0.28), 0.55); }
        if (fd < 0.32) { c_band = vec3(1.4, 1.25, 0.85); }
        body = c_band * (fd < 0.32 ? 1.5 : 1.0);

        float r1 = mix(0.15, 1.08, min(1.0, local_t * 1.7));
        float r2 = mix(0.10, 0.85, min(1.0, max(0.0, local_t - 0.08) * 1.8));
        float ring1 = band(r, r1, 0.03) * (1.0 - local_t);
        float ring2 = band(r, r2, 0.02) * (1.0 - local_t) * step(0.08, local_t);
        float ground_glow = (1.0 - smoothstep(0.2, 1.0, length(p * vec2(1.0, 2.2)))) * (1.0 - local_t) * 0.4;
        float sparks = pixel_sparks(floor(p * 28.0 + 0.5) / 28.0, local_t, 16, 1.1, 0.7, 0.032);
        add = fx_color.rgb * (ring1 + ring2 + ground_glow) * 1.2 + vec3(1.3, 0.75, 0.2) * sparks * 1.2;
    } else {
        // 通用奥术爆发：实心双六芒环 + 加色放射与火星
        float ringR = 0.30 + 0.70 * min(1.0, t * 1.5);
        float ring = band(r, ringR, 0.05);
        float hex_ring = band(hex_dist(p, -t * 1.4), ringR * 0.76, 0.032);
        alpha = clamp((ring + hex_ring * 0.8) * fade, 0.0, 0.92);
        body = fx_color.rgb;
        float coreT = max(0.0, 1.0 - t * 2.4);
        float core = (1.0 - smoothstep(0.0, 0.32 * coreT + 0.001, r)) * coreT;
        float rays = pow(0.5 + 0.5 * sin(ang * 10.0 + TIME * 6.0), 3.0) * (1.0 - smoothstep(ringR * 0.5, ringR, r)) * 0.5;
        float sparks = pixel_sparks(p, t, 10, 1.05, 0.25, 0.024);
        add = fx_color.rgb * (core * 1.2 + rays + sparks) * boost;
    }

    COLOR = vec4(max(body, vec3(0.0)) * alpha + max(add, vec3(0.0)), clamp(alpha, 0.0, 1.0));
}
