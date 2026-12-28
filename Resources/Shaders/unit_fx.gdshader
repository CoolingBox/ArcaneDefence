shader_type canvas_item;

// 单位通用着色器（英雄 / 魔物的 AnimatedSprite2D 共用）：受击闪白、减速冰蓝、狂暴染色、能量提亮 + 像素格溶解。
// 参数（由 HeroUnit / Monster 每帧写）：
//   flash / slow / invuln / tint_mix / aura_boost：同原状态参数
//   dissolve    死亡像素溶解 0..1（按贴图 texel 格哈希消隐，被烧掉的边缘亮出 burn_color；英雄默认 0 不受影响）

uniform float flash : hint_range(0.0, 1.0) = 0.0;
uniform float slow : hint_range(0.0, 1.0) = 0.0;
uniform float invuln : hint_range(0.0, 1.0) = 0.0;
uniform float tint_mix : hint_range(0.0, 1.0) = 0.0;
uniform float aura_boost : hint_range(0.0, 2.0) = 0.0;
uniform float dissolve : hint_range(0.0, 1.0) = 0.0;
uniform vec4 state_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform vec4 aura_color : source_color = vec4(0.6, 0.8, 1.0, 1.0);
uniform vec4 burn_color : source_color = vec4(0.75, 0.55, 1.5, 1.0);

float hash21(vec2 p) {
    p = fract(p * vec2(234.34, 435.345));
    p += dot(p, p + 34.23);
    return fract(p.x * p.y);
}

// HDR2D 自定义 canvas_item shader 中 texture(TEXTURE, UV) 返回的是线性色，而根视口贴屏按 sRGB 直接显示；
// 在最终输出前做一次标准 linear -> sRGB 编码回转，立绘颜色才与无 Shader 的原图/主菜单完全一致。
vec3 linear_to_srgb_color(vec3 c) {
    c = clamp(c, vec3(0.0), vec3(16.0));
    vec3 lo = c * 12.92;
    vec3 hi = 1.055 * pow(max(c, vec3(0.000001)), vec3(1.0 / 2.4)) - 0.055;
    return mix(lo, hi, step(vec3(0.0031308), c));
}

void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    vec4 base = tex * COLOR;
    if (base.a < 0.05) {
        discard;
    }

    float burn_glow = 0.0;
    if (dissolve > 0.001) {
        vec2 cell = floor(floor(UV / TEXTURE_PIXEL_SIZE) * 0.5);   // 2×2 像素块级溶解，避免碎纸噪点
        float h = hash21(cell);
        if (h < dissolve) {
            discard;
        }
        burn_glow = 1.0 - smoothstep(dissolve, dissolve + 0.08, h);
    }

    vec3 rgb = base.rgb;
    float luma = dot(rgb, vec3(0.299, 0.587, 0.114));
    vec3 cold = mix(vec3(luma), rgb, 0.55) * vec3(0.78, 0.96, 1.28);
    rgb = mix(rgb, cold, slow);

    rgb = mix(rgb, rgb * state_tint.rgb, tint_mix);

    float pulse = 0.72 + 0.28 * sin(TIME * 12.0);
    float lum2 = dot(rgb, vec3(0.3333));
    rgb += aura_color.rgb * lum2 * (aura_boost * pulse + slow * 0.12);

    rgb = rgb * (1.0 + flash * 0.80) + vec3(0.10, 0.13, 0.18) * flash;
    rgb = mix(rgb, rgb * vec3(0.76, 0.90, 1.12), invuln);

    rgb = mix(rgb, burn_color.rgb, burn_glow * 0.85) + burn_color.rgb * burn_glow * 0.6;

    COLOR = vec4(linear_to_srgb_color(rgb), base.a);
}
