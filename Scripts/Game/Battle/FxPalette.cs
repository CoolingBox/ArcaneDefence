// 文件：FxPalette.cs
// 描述：战斗视觉特效的配色表（HDR 友好：>1.0 的分量交给全局 HDR 2D Glow 提亮）。
//       · 英雄职业色：脚下法阵 + 飞弹色（远程英雄的奥术飞弹按职业色上色）
//       · 精英 / Boss 魔物地面光环色
//       颜色仅表现，不影响任何数值；全部 [PLACEHOLDER · 视觉调校]。

using Godot;

/// <summary>伤害跳字与命中火花的视觉分类（只决定颜色、字号、粒子量，不影响伤害公式）。</summary>
public enum DamageStyle
{
    Normal,     // 普通奥术弹
    Melee,      // 近战 / 剑气
    Frost,      // 冰霜 / 减速
    Fire,       // 炎爆 / 陨星等大火（24px 大字）
    Holy,       // 圣光
    Chain,      // 连锁闪电
    Heal,       // 治疗（绿色 +N）
    HeroHurt,   // 英雄受伤（红色 -N）
}

public static class FxPalette
{
    // 实测 D3D12 端到端屏幕 LUT（与 build_pixel_ui_assets.py 同源）：Color 字节 → 屏幕 sRGB 字节（仅默认 D3D12 渲染器成立）。
    private static readonly int[] ScreenLut =
    {
        0,0,0,0,0,0,0,0,0,0,0,0,0,12,12,12,12,12,12,12,12,12,21,21,21,21,21,21,21,28,28,28,28,28,33,33,33,33,33,38,38,38,38,42,42,42,42,46,46,46,49,49,49,52,52,52,55,55,55,58,58,58,61,61,63,63,63,66,66,68,68,70,70,70,73,73,75,75,77,77,79,81,81,82,82,84,84,86,86,88,89,89,91,91,93,94,94,96,97,97,99,100,100,102,103,104,104,106,107,109,109,110,111,112,112,114,115,116,117,118,118,120,121,122,123,124,125,126,127,129,130,130,131,132,133,134,135,136,137,138,139,140,141,142,143,144,145,146,147,148,149,150,151,152,153,154,155,157,157,158,159,160,161,162,163,165,165,166,167,168,169,171,171,172,174,174,175,176,177,179,179,181,181,182,183,184,185,186,187,188,189,190,191,193,193,194,195,196,197,198,199,201,201,202,204,204,205,206,207,208,209,210,212,212,213,214,215,217,217,218,219,220,221,222,223,224,226,227,228,229,230,231,232,233,234,235,236,237,237,238,239,240,241,242,244,245,245,246,247,248,249,250,252,253,254,255
    };

    /// <summary>目标屏幕 sRGB 十六进制色 → 按实测 LUT 反查后的 Color（在 HDR2D 管线下屏幕上正好呈目标色）。</summary>
    public static Color ScreenColor(string hex)
    {
        string h = hex.TrimStart('#');
        float r = LutInv(System.Convert.ToInt32(h.Substring(0, 2), 16)) / 255f;
        float g = LutInv(System.Convert.ToInt32(h.Substring(2, 2), 16)) / 255f;
        float b = LutInv(System.Convert.ToInt32(h.Substring(4, 2), 16)) / 255f;
        return new Color(r, g, b, 1f);
    }

    private static int LutInv(int target)
    {
        if (target <= 6)
        {
            return 0;
        }
        int bestB = 18;
        int bestD = 9999;
        for (int b = 18; b < 256; b++)
        {
            int d = ScreenLut[b] - target;
            if (d < 0)
            {
                d = -d;
            }
            if (d < bestD)
            {
                bestD = d;
                bestB = b;
            }
        }
        return bestB;
    }

    /// <summary>伤害跳字 / 命中火花的主题色（屏幕实测定标）。</summary>
    public static Color DamageColor(DamageStyle style)
    {
        switch (style)
        {
            case DamageStyle.Melee: return ScreenColor("FFD98A");
            case DamageStyle.Frost: return ScreenColor("8CEEFF");
            case DamageStyle.Fire: return ScreenColor("FF9A3C");
            case DamageStyle.Holy: return ScreenColor("FFE98A");
            case DamageStyle.Chain: return ScreenColor("9EBBFF");
            case DamageStyle.Heal: return ScreenColor("6EFFA0");
            case DamageStyle.HeroHurt: return ScreenColor("FF6470");
            default: return ScreenColor("FFF4E2");
        }
    }

    /// <summary>是否用 24px 大号跳字（火系爆发/陨星与英雄重伤用大字，高频小 tick 用 12px 防刷屏）。</summary>
    public static bool IsBigDamage(DamageStyle style)
    {
        return style == DamageStyle.Fire;
    }

    /// <summary>英雄职业色（默认奥术蓝紫）。</summary>
    public static Color HeroColor(string heroId)
    {
        switch (heroId)
        {
            case "ethereal_wizard": return new Color(0.70f, 0.62f, 1.35f);
            case "thorkell": return new Color(1.15f, 0.88f, 0.45f);
            case "remi": return new Color(0.55f, 1.10f, 0.65f);
            case "rin": return new Color(1.10f, 0.65f, 0.95f);
            case "holy_berserker_knight": return new Color(1.25f, 1.00f, 0.55f);
            case "winter_queen": return new Color(0.55f, 1.05f, 1.35f);
            case "zara": return new Color(0.65f, 1.10f, 0.45f);
            case "rem": return new Color(1.00f, 0.55f, 1.30f);
            case "aura": return new Color(1.25f, 0.55f, 0.35f);
            case "drami": return new Color(0.50f, 1.15f, 1.15f);
            case "killren": return new Color(0.55f, 0.85f, 1.45f);
            case "muriel": return new Color(1.20f, 0.95f, 0.72f);
        }
        return new Color(0.62f, 0.72f, 1.15f);
    }

    /// <summary>精英 / Boss 魔物地面光环色（普通怪不画光环，避免杂兵铺满地面）。</summary>
    public static Color MonsterAuraColor(MonsterDef def)
    {
        if (def.Boss)
        {
            return new Color(1.25f, 0.40f, 0.28f);
        }
        return new Color(1.05f, 0.65f, 0.32f);
    }
}
