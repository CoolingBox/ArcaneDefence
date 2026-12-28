# -*- coding: utf-8 -*-
"""像素 UI 贴图与图标生成器（奥术防线 UI 改版 v0.1）。

产出：
  1) Resources/Theme/<id>/ 下的九宫格贴图（1 texel = 1 逻辑像素，渲染倍率 2 下对应 2×2 屏幕像素）：
     panel.png / card.png / btn.png / btn_alt.png / btn_pressed.png /
     btn_primary.png / btn_primary_alt.png / btn_primary_pressed.png /
     btn_danger.png / btn_danger_alt.png / bar_bg.png / bar_hp.png / bar_gold.png /
     slider_grabber.png / selection.png
     - arcane（新增默认旗舰「星夜奥术」）与 magic（重制干净紫面板，去原图点阵噪纹）整套重绘。
     - fantasy / medieval 保留手绘原片 panel.png / btn.png / btn_alt.png，只补 card / primary / danger / bar / grabber / selection。
  2) Resources/UI/Icons/*.png：16×16 手绘像素矩阵，2 倍最近邻放大到 32×32（图标像素块与角色一致）。

运行：python Tools/build_pixel_ui_assets.py
"""
import os
from PIL import Image, ImageDraw

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
THEME_DIR = os.path.join(PROJECT, "Resources", "Theme")
ICON_DIR = os.path.join(PROJECT, "Resources", "UI", "Icons")


# 实测端到端屏幕 LUT（输入 PNG 灰度字节 -> 经 GameViewport HDR2D + _screen 贴屏 + 根视口 sRGB 输出的屏幕字节）
# 项目用 --shot 截图同样走该转换，因此屏幕显示与截图颜色一致。生成器按此表反查，避免拍脑袋写 gamma 公式。
# D3D12 Forward+ 实测端到端屏幕 LUT（2026-12-26 用默认渲染器实测，无 --rendering-driver 覆盖）：
# PNG 字节与 Color 浮点同曲线：>=20 近似 1:1，低于 ~16 落入暗部截断死区（输出 0）。
# 注意：不要加 --rendering-driver opengl3 跑 --shot，那条路径会二次 sRGB 编码导致截图泛亮、曲线失真。
SCREEN_LUT = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 12, 12, 12, 12, 12, 12, 12, 12, 12, 21, 21, 21, 21, 21, 21, 21, 28, 28, 28, 28, 28, 33, 33, 33, 33, 33, 38, 38, 38, 38, 42, 42, 42, 42, 46, 46, 46, 49, 49, 49, 52, 52, 52, 55, 55, 55, 58, 58, 58, 61, 61, 63, 63, 63, 66, 66, 68, 68, 70, 70, 70, 73, 73, 75, 75, 77, 77, 79, 81, 81, 82, 82, 84, 84, 86, 86, 88, 89, 89, 91, 91, 93, 94, 94, 96, 97, 97, 99, 100, 100, 102, 103, 104, 104, 106, 107, 109, 109, 110, 111, 112, 112, 114, 115, 116, 117, 118, 118, 120, 121, 122, 123, 124, 125, 126, 127, 129, 130, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 149, 150, 151, 152, 153, 154, 155, 157, 157, 158, 159, 160, 161, 162, 163, 165, 165, 166, 167, 168, 169, 171, 171, 172, 174, 174, 175, 176, 177, 179, 179, 181, 181, 182, 183, 184, 185, 186, 187, 188, 189, 190, 191, 193, 193, 194, 195, 196, 197, 198, 199, 201, 201, 202, 204, 204, 205, 206, 207, 208, 209, 210, 212, 212, 213, 214, 215, 217, 217, 218, 219, 220, 221, 222, 223, 224, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 237, 238, 239, 240, 241, 242, 244, 245, 245, 246, 247, 248, 249, 250, 252, 253, 254, 255]


def _lut_inv(target):
    if target <= 6:
        return 0
    best_b = 18
    best_d = 9999
    for b in range(18, 256):
        d = abs(SCREEN_LUT[b] - target)
        if d < best_d:
            best_d = d
            best_b = b
    return best_b


def hex_c(h):
    """按 D3D12 实测 LUT 反查写入 PNG 字节，使默认渲染器屏幕上呈目标 sRGB 色。"""
    h = h.lstrip("#")
    r, g, b = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
    return (_lut_inv(r), _lut_inv(g), _lut_inv(b), 255)


def blend(c1, c2, t):
    return (
        int(c1[0] * (1 - t) + c2[0] * t),
        int(c1[1] * (1 - t) + c2[1] * t),
        int(c1[2] * (1 - t) + c2[2] * t),
        255,
    )


def _oct_offset(x, y, w, h, chamfer):
    """到切角矩形的层偏移（0 = 最外圈描边，<0 = 透明切角区）。chamfer 为切角边长像素数。"""
    cut = max(chamfer, 0)
    m = min(x, y, w - 1 - x, h - 1 - y)
    diag = min(
        x + y - cut,
        (w - 1 - x) + y - cut,
        x + (h - 1 - y) - cut,
        (w - 1 - x) + (h - 1 - y) - cut,
    )
    return min(m, diag)


def draw_frame(w, h, body_bg, top_sheen, band_hi, band_lo, outline, groove, chamfer):
    """画带阶梯切角、外描边、2px 亮暗斜边框、1px 内凹槽线、顶部内侧微光带的九宫格母片。

    所有装饰只出现在外圈固定层内，内部为纯色，横向/纵向九宫格拉伸均无接缝。
    """
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    has_groove = groove is not None
    first_fill = 4 if has_groove else 3
    for y in range(h):
        for x in range(w):
            off = _oct_offset(x, y, w, h, chamfer)
            if off < 0:
                continue
            if off == 0:
                px[x, y] = outline
            elif off == 1:
                px[x, y] = band_hi if y < h - 1 - y else blend(band_hi, band_lo, 0.5)
            elif off == 2:
                px[x, y] = band_lo
            elif off == 3 and has_groove:
                px[x, y] = groove
            elif off == first_fill and y < h // 2:
                px[x, y] = top_sheen
            else:
                px[x, y] = body_bg
    return im


def draw_panel_tex(pal):
    w, h = 64, 64
    im = draw_frame(
        w, h,
        pal["panel_bg"], blend(pal["panel_bg"], (255, 255, 255, 255), 0.06),
        pal["gold_hi"], pal["gold_mid"],
        pal["outline"], pal["groove"], chamfer=3,
    )
    px = im.load()
    # 四角菱形铆钉（中心落在 (7,7) 等位置，完全在 16px 角切片内）
    cx_list = [7, w - 8]
    cy_list = [7, h - 8]
    for cx in cx_list:
        for cy in cy_list:
            for dy in range(-2, 3):
                for dx in range(-2, 3):
                    m = abs(dx) + abs(dy)
                    if m == 2:
                        px[cx + dx, cy + dy] = pal["outline"]
                    elif m <= 1:
                        px[cx + dx, cy + dy] = pal["gem"]
            px[cx, cy] = pal["gem_hi"]
    return im


def draw_card_tex(pal, gold=False):
    w, h = 32, 32
    b_hi = pal["gold_hi"] if gold else pal["card_border"]
    b_lo = pal["gold_mid"] if gold else pal["card_border_lo"]
    bg = blend(pal["card_bg"], (255, 255, 255, 255), 0.10) if gold else pal["card_bg"]
    sheen = blend(pal["card_bg"], (255, 255, 255, 255), 0.12 if gold else 0.07)
    return draw_frame(
        w, h, bg, sheen, b_hi, b_lo, pal["outline"], pal["card_groove"], chamfer=2,
    )


def draw_btn_tex(bg_top, bg_bot, border_top, border_bot, outline, sheen, groove=None):
    w, h = 32, 24
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(h):
        for x in range(w):
            m = min(x, y, w - 1 - x, h - 1 - y)
            diag = min(x + y, (w - 1 - x) + y, x + (h - 1 - y), (w - 1 - x) + (h - 1 - y))
            off = min(m, diag - 2)  # 2 像素阶梯切角
            if off < 0:
                continue
            if off == 0:
                px[x, y] = outline
            elif off == 1:
                # 2px 斜边框：上半高光、下半暗边
                px[x, y] = border_top if y < h - y - 1 else border_bot
            elif off == 2 and groove is not None:
                px[x, y] = groove
            else:
                inner_off = 3 if groove is not None else 2
                if off == inner_off and y <= inner_off + 1:
                    px[x, y] = sheen
                elif y >= h - inner_off - 2:
                    px[x, y] = bg_bot
                else:
                    px[x, y] = bg_top if y < h // 2 else bg_bot
    return im


def draw_bar_bg():
    w, h = 16, 16
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    track = hex_c("#101627")
    track_dark = hex_c("#090E1A")
    border = hex_c("#42507A")
    outline = hex_c("#0B0F1E")
    for y in range(h):
        for x in range(w):
            m = min(x, y, w - 1 - x, h - 1 - y)
            if m == 0:
                px[x, y] = outline
            elif m == 1:
                px[x, y] = border
            else:
                px[x, y] = track_dark if y <= 3 else track
    return im


def draw_bar_fill(c_main, c_hi, c_lo, c_outline):
    w, h = 16, 16
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    for y in range(h):
        for x in range(w):
            m = min(x, y, w - 1 - x, h - 1 - y)
            if m == 0:
                px[x, y] = c_outline
            elif y <= 3:
                px[x, y] = c_hi
            elif y >= h - 4:
                px[x, y] = c_lo
            else:
                px[x, y] = c_main
    return im


def draw_grabber(accent, accent_hi, accent_lo, outline):
    im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    px = im.load()
    cx, cy = 7.5, 7.5
    for y in range(16):
        for x in range(16):
            d = abs(x - cx) + abs(y - cy)
            if d <= 7.5:
                px[x, y] = outline
            elif d <= 5.5:
                px[x, y] = accent_hi if (x + y < 15) else accent_lo
            elif d <= 4.5:
                px[x, y] = accent
    # 中心小高光点
    px[7, 7] = accent_hi
    px[8, 7] = accent_hi
    return im


def draw_selection(gold, gold_hi, outline):
    """战术角标 + 细金线选中框，中间透明（draw_center=false）。"""
    w, h = 40, 40
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle((4, 4, w - 5, h - 5), outline=(gold[0], gold[1], gold[2], 150), width=1)
    length = 12
    corners = [(0, 0, 1, 1), (w - 1, 0, -1, 1), (0, h - 1, 1, -1), (w - 1, h - 1, -1, -1)]
    for cx, cy, sx, sy in corners:
        for t in range(length):
            im.putpixel((cx + sx * t, cy), gold_hi)
            im.putpixel((cx + sx * t, cy + sy), gold)
            im.putpixel((cx, cy + sy * t), gold_hi)
            im.putpixel((cx + sx, cy + sy * t), gold)
        # 角外侧 1px 暗影
        for t in range(-1, length + 1):
            ox = cx + sx * t
            oy = cy - sy
            if 0 <= ox < w and 0 <= oy < h:
                im.putpixel((ox, oy), outline)
            ox2 = cx - sx
            oy2 = cy + sy * t
            if 0 <= ox2 < w and 0 <= oy2 < h:
                im.putpixel((ox2, oy2), outline)
    return im


# 每套主题的调色板（arcane 为默认旗舰；magic 重制干净深紫；fantasy / medieval 补卡片与主按钮）
PALETTES = {
    "arcane": {
        "panel_top": hex_c("#2A3556"), "panel_bg": hex_c("#222B47"),
        "gold_hi": hex_c("#F0CF7E"), "gold_mid": hex_c("#B98E42"),
        "outline": hex_c("#0C1020"), "groove": hex_c("#0F1528"),
        "gem": hex_c("#6FD6FF"), "gem_hi": hex_c("#D8F6FF"),
        "card_top": hex_c("#344268"), "card_bg": hex_c("#2E3A5E"),
        "card_border": hex_c("#485B8C"), "card_border_lo": hex_c("#33426B"),
        "card_groove": hex_c("#151C30"),
        "btn": ("#344166", "#2A3554", "#7E95CC", "#4A5B8C", "#0E1426", "#51659B"),
        "btn_hover": ("#455A92", "#364776", "#B6D8FF", "#6E96D8", "#101A30", "#6B8AC9"),
        "btn_pressed": ("#202A46", "#1A2239", "#4C5F92", "#35426B", "#0C1122", "#263250"),
        "btn_primary": ("#7A55E6", "#5E3CC2", "#FFE08E", "#D6A444", "#1B1038", "#A482F2"),
        "btn_primary_hover": ("#8E68F5", "#6E4BD6", "#FFF0B8", "#E4B958", "#1B1038", "#B99CFA"),
        "btn_primary_pressed": ("#5231A8", "#42258C", "#C79C46", "#9E7A32", "#160B2C", "#6944C2"),
        "btn_danger": ("#742E3E", "#5C2230", "#D97584", "#A64959", "#1E0B12", "#974556"),
        "btn_danger_alt": ("#8E394C", "#6F2B3B", "#FFA3AF", "#C66273", "#1E0B12", "#B05A6C"),
        "grabber": ("#E8BC52", "#FFF0AE", "#B88A30", "#131A2E"),
        "sel": ("#E8C468", "#FFF0B4", "#1A1408"),
        "bar_hp": ("#DC3F4F", "#FF808B", "#A32435", "#18090F"),
            "bar_gold": ("#E9B949", "#FFE596", "#B38126", "#1A1206"),
    },
    "magic": {
        "panel_top": hex_c("#59388C"), "panel_bg": hex_c("#4A2D75"),
        "gold_hi": hex_c("#F2D27E"), "gold_mid": hex_c("#BC9246"),
        "outline": hex_c("#1C0E33"), "groove": hex_c("#2A174A"),
        "gem": hex_c("#8FD8FF"), "gem_hi": hex_c("#E0F6FF"),
        "card_top": hex_c("#4D2F80"), "card_bg": hex_c("#452A72"),
        "card_border": hex_c("#7D56B8"), "card_border_lo": hex_c("#5E3C94"),
        "card_groove": hex_c("#24133E"),
        "btn": ("#734BB5", "#5E3B9B", "#BE94F2", "#9468D4", "#21103C", "#8C63CF"),
        "btn_hover": ("#3F6EC4", "#3155A6", "#A8D4FF", "#6D9CE8", "#101E40", "#6A95E0"),
        "btn_pressed": ("#462978", "#38205F", "#7D56B8", "#5C3C92", "#170B2C", "#55358E"),
        "btn_primary": ("#8C52E0", "#6E38BE", "#FFE699", "#D8A646", "#220F3E", "#B382F5"),
        "btn_primary_hover": ("#A066F5", "#844BE0", "#FFF4C4", "#E8BC5C", "#220F3E", "#C7A0FF"),
        "btn_primary_pressed": ("#5E2FA8", "#4B228C", "#C79C46", "#A37C32", "#190932", "#7846C4"),
        "btn_danger": ("#842C44", "#691F34", "#F07A92", "#B84E66", "#280A16", "#AD4862"),
        "btn_danger_alt": ("#A03854", "#80273F", "#FFAAB8", "#D6687E", "#280A16", "#C25E76"),
        "grabber": ("#E8BC52", "#FFF0AE", "#B88A30", "#1E1038"),
        "sel": ("#F2D27E", "#FFF4C4", "#1E1038"),
        "bar_hp": ("#DC3F4F", "#FF808B", "#A32435", "#18090F"),
        "bar_gold": ("#E9B949", "#FFE596", "#B38126", "#1A1206"),
    },
    # fantasy / medieval 只补非原片的部件（原片 panel/btn 保留）
    "fantasy_extra": {
        "card_top": hex_c("#3B281C"), "card_bg": hex_c("#2E1F15"),
        "card_border": hex_c("#8C6A3E"), "card_border_lo": hex_c("#644828"),
        "outline": hex_c("#140B06"), "card_groove": hex_c("#1A100A"), "gold_hi": hex_c("#F5CE74"), "gold_mid": hex_c("#B8894A"),
        "btn_primary": ("#5A3B22", "#432B18", "#F5CE74", "#BE903A", "#180D06", "#8A6138"),
        "btn_primary_hover": ("#704C2C", "#563822", "#FFE89E", "#D8A84A", "#180D06", "#A87B48"),
        "btn_primary_pressed": ("#382212", "#2A190C", "#B88A3A", "#8C6426", "#120904", "#4A2F1A"),
        "btn_danger": ("#642622", "#4C1A18", "#C86A5C", "#9A483E", "#180806", "#8A3A32"),
        "btn_danger_alt": ("#7C2E28", "#5E201C", "#F0907E", "#B85C4E", "#180806", "#AA4C42"),
        "grabber": ("#E8BC52", "#FFF0AE", "#A87C2C", "#180D06"),
        "sel": ("#F0CE74", "#FFF2BC", "#180D06"),
        "bar_hp": ("#D83A34", "#FF7E6E", "#9E211E", "#1A0605"),
        "bar_gold": ("#E5AE3E", "#FFE28E", "#AD7820", "#1A1005"),
    },
    "medieval_extra": {
        "card_top": hex_c("#6A4424"), "card_bg": hex_c("#57361B"),
        "card_border": hex_c("#B8894A"), "card_border_lo": hex_c("#8C6130"),
        "outline": hex_c("#261408"), "card_groove": hex_c("#351D0D"), "gold_hi": hex_c("#FFD87A"), "gold_mid": hex_c("#B8894A"),
        "btn_primary": ("#8A4B20", "#6A3614", "#FFD87A", "#D49C3C", "#241205", "#AA6832"),
        "btn_primary_hover": ("#A25C28", "#7E451C", "#FFEBA8", "#E4B450", "#241205", "#C47C40"),
        "btn_primary_pressed": ("#5E3212", "#48250C", "#C79A42", "#9E742C", "#1A0C03", "#7A4820"),
        "btn_danger": ("#7A2A1E", "#5C1D15", "#E87A64", "#B85040", "#220A06", "#A64435"),
        "btn_danger_alt": ("#963528", "#74271C", "#FFA392", "#CE6452", "#220A06", "#C05848"),
        "grabber": ("#B84E1A", "#F09048", "#7E320E", "#261408"),
        "sel": ("#FFE08A", "#FFF8D8", "#2E1808"),
        "bar_hp": ("#C83228", "#F8705E", "#8E1E18", "#220805"),
        "bar_gold": ("#E09A26", "#FFD872", "#A86C14", "#241405"),
    },
}



SLIDER_FILLS = {
    "arcane": ("#2FA8E0", "#8CE8FF", "#1D6FA8", "#071826"),
    "magic": ("#7A52D8", "#C4A0FF", "#4E2E99", "#160B2C"),
    "fantasy_extra": ("#D8922E", "#FFE08A", "#9E5E16", "#1A0E04"),
    "medieval_extra": ("#B8501E", "#F89850", "#7E2E0E", "#220C04"),
}
for _k, _v in SLIDER_FILLS.items():
    PALETTES[_k]["bar_arcane"] = _v

def save_set(tid, pal, full=True):
    d = os.path.join(THEME_DIR, tid)
    if not os.path.isdir(d):
        os.makedirs(d)

    def b(key):
        t = pal[key]
        return draw_btn_tex(
            hex_c(t[0]), hex_c(t[1]), hex_c(t[2]), hex_c(t[3]), hex_c(t[4]), hex_c(t[5])
        )

    if full:
        b("btn").save(os.path.join(d, "btn.png"))
        b("btn_hover").save(os.path.join(d, "btn_alt.png"))
        b("btn_pressed").save(os.path.join(d, "btn_pressed.png"))
    b("btn_primary").save(os.path.join(d, "btn_primary.png"))
    b("btn_primary_hover").save(os.path.join(d, "btn_primary_alt.png"))
    b("btn_primary_pressed").save(os.path.join(d, "btn_primary_pressed.png"))
    b("btn_danger").save(os.path.join(d, "btn_danger.png"))
    b("btn_danger_alt").save(os.path.join(d, "btn_danger_alt.png"))
    draw_bar_bg().save(os.path.join(d, "bar_bg.png"))
    draw_bar_fill(*[hex_c(x) for x in pal["bar_hp"]]).save(os.path.join(d, "bar_hp.png"))
    draw_bar_fill(*[hex_c(x) for x in pal["bar_gold"]]).save(os.path.join(d, "bar_gold.png"))
    draw_bar_fill(*[hex_c(x) for x in pal["bar_arcane"]]).save(os.path.join(d, "bar_arcane.png"))
    draw_grabber(*[hex_c(x) for x in pal["grabber"]]).save(os.path.join(d, "slider_grabber.png"))
    draw_selection(*[hex_c(x) for x in pal["sel"]]).save(os.path.join(d, "selection.png"))
    draw_card_tex(pal).save(os.path.join(d, "card.png"))
    draw_card_tex(pal, gold=True).save(os.path.join(d, "card_gold.png"))
    if full:
        draw_panel_tex(pal).save(os.path.join(d, "panel.png"))
    print("[PixelUI] textures ->", tid)


# ---------------- 16×16 手绘像素图标（2 倍最近邻 → 32×32） ----------------

ICON_PAL = {
    "o": "#121626", "w": "#FFF7E6", "s": "#C6D4F2", "S": "#7E95C4", "t": "#566B99",
    "g": "#FFE28A", "G": "#E8B84B", "d": "#A87828",
    "p": "#C49AFF", "P": "#8454E8", "q": "#4E2B99",
    "r": "#FF6B78", "R": "#D9384A", "k": "#8C1F30",
    "c": "#9AF2FF", "C": "#3CC6EC", "b": "#1E7EA8",
    "n": "#8A5A32", "N": "#5A381E", "e": "#E8E2D2", "E": "#B5AC96",
}

ICONS_16 = {
    "icon_sword": [
        "................",
        "...........ooo..",
        "..........owwo..",
        ".........owsoo..",
        "........owsoo...",
        ".......owsoo....",
        "..oo..owsoo.....",
        "..gooowsoo......",
        "...oowsoo.......",
        "...ogggo........",
        "..oggGoGo.......",
        ".ogdGooGo.......",
        ".odo..ogdo......",
        "oo....ood.......",
        "................",
        "................",
    ],
    "icon_star": [
        ".......oo.......",
        "......oggo......",
        "......oggo......",
        ".....ogwggo.....",
        ".....ogwggo.....",
        "..oooggwwgggoo..",
        ".oggggwwwgggggo.",
        "..oooggwwgggoo..",
        ".....ogwgggo....",
        ".....oggggo.....",
        "......oggo......",
        "......oggo......",
        ".......oo.......",
        "................",
        "................",
        "................",
    ],
    "icon_shield": [
        "..oooooooooooo..",
        ".oggggggggggggo.",
        ".ogwwSSSSSSggdo.",
        ".ogwSSSSSCCggdo.",
        ".ogSSSSCCSSggdo.",
        ".ogSSSCCCCSggdo.",
        ".ogSSSSCCSSggdo.",
        ".oSSSSCCCCSSSdo.",
        "..oSSSCCCCSSdo..",
        "..oSSSSCCSSSdo..",
        "...oSSSSSSSdo...",
        "...oSSSSSSdo....",
        "....oSSSSdo.....",
        ".....oSSdo......",
        "......odo.......",
        ".......o........",
    ],
    "icon_book": [
        "..oooooooooooo..",
        ".opppppppppppqo.",
        "opggppppppppggqo",
        "opppppppppggpGqo",
        "opppwwpppppgggqo",
        "oppwwwwppppgGpqo",
        "oppwwppppppppqqo",
        "oppppppppppppqqo",
        "opppppppggppppqo",
        "opppppppGggppgqo",
        "opqqqqqqqqqqqqqo",
        "oeeeeeeeeeeeeeeo",
        "owwwwwwwwwwwwwwq",
        "oEEEEEEEEEEEEEqo",
        ".oooooooooooooo.",
        "................",
    ],
    "icon_gear": [
        "....oo....oo....",
        "...oggo..oggo...",
        ".oooggoooooggoo.",
        "oggggGggggGggggo",
        "ogggggo..ogggggo",
        "ogggo......oggo.",
        "ogGo........ogo.",
        ".oGgo......oggo.",
        ".oGgo......oggo.",
        "ogGo........ogo.",
        "ogggo......oggo.",
        "ogggggo..ogggggo",
        "oggggGggggGggggo",
        ".ooggggggggggoo.",
        "...oggo..oggo...",
        "....oo....oo....",
    ],
    "icon_exit": [
        "......oooo......",
        ".....oggggo.....",
        "......oggo......",
        "...oooggggooo...",
        "..oggggggggggo..",
        ".ogggoooooogggo.",
        ".oggo.....ogggo.",
        "oggo.......ogggo",
        "oggo.......ogggo",
        "oggo.......ogggo",
        ".oggo.....ogggo.",
        ".ogggooooogggo..",
        "..oggggggggggo..",
        "....oooooooo....",
        "................",
        "................",
    ],
    "icon_heart": [
        "..oooo....oooo..",
        ".orrroo..oorrro.",
        "orrrrrroorrrrrro",
        "orwrrrrrrrrrRrko",
        "orwwrrrrrrrRRkko",
        "orrrrrrrrrRRkkko",
        "orrRrrrrrRRkkkko",
        ".oRRrrrrRRkkkko.",
        "..oRRrrrRRkkko..",
        "...oRRRRRkkko...",
        "....oRRRkkko....",
        ".....oRkkko.....",
        "......oko.......",
        ".......o........",
        "................",
        "................",
    ],
    "icon_crystal": [
        ".......oo.......",
        "......occo......",
        ".....occcCo.....",
        "....occcccCo....",
        "...occcwcCCbo...",
        "..occcwwcCCbbo..",
        "..occwccCCbbbo..",
        "..occwcccbbbo...",
        "..oCCCCCCbbbbo..",
        "...oCCCCbbbbo...",
        "....oCCbbbbo....",
        ".....obbbbo.....",
        "......obbo......",
        ".......oo.......",
        "................",
        "................",
    ],
    "icon_ember": [
        ".......oo.......",
        "......orro......",
        "......orrro.....",
        ".....orrrro.....",
        "....orrrrrro....",
        "....orrRrrrro...",
        "...orrRRrrrrro..",
        "...orRRrrrrrro..",
        "..orRRrrggRrrro.",
        "..orRrrggggrrRo.",
        "..orrrgggggRrRo.",
        "...orrrgggrrRo..",
        "....orrrrrrro...",
        ".....oooooo.....",
        "................",
        "................",
    ],
    "icon_skull": [
        "....oooooooo....",
        "..oowwwwwwwwwo..",
        ".owwwwwwwwwwwwo.",
        "owwwwwwwwwwwwwwo",
        "owwwoooowwwowwwo",
        "owwwoooowwoowwwo",
        "owwwoooowwoowwwo",
        "owwwwwwwkkwwwwwo",
        ".owwwwwwwwwwwwwo",
        "..owwwoowwoowwo.",
        "..owwwoowwoowwo.",
        "...oEEEEEEEEo...",
        "....oooooooo....",
        "................",
        "................",
        "................",
    ],
    "icon_sun": [
        ".......oo.......",
        ".......GG.......",
        "..o..........o..",
        "...o..oooo..o...",
        "....oogggoGo....",
        ".....ogwwGgo....",
        "..ooogwGGGgoGo..",
        "..ggogwGGGggoG..",
        "..ggogwGGGggoG..",
        "..ooogGGGGgggG..",
        ".....ogGGGgo....",
        "....oogggggo....",
        "...o..oooo..o...",
        "..o..........o..",
        ".......GG.......",
        ".......oo.......",
    ],
    "icon_moon": [
        "......ooooo.....",
        "....oopppppo....",
        "...opppppppo....",
        "..oppppwoo......",
        ".opppwo.........",
        ".oppwo....c.....",
        "oppwo....cwc....",
        "opwo......c.....",
        "opwo............",
        "opwo............",
        "oppwo...........",
        ".oppwo..........",
        ".opppwo.........",
        "..oppppwo....oo.",
        "...oppppppo..p..",
        ".....oooooo.....",
    ],
}


def build_icons():
    if not os.path.isdir(ICON_DIR):
        os.makedirs(ICON_DIR)
    for name, rows in ICONS_16.items():
        assert len(rows) == 16, (name, len(rows))
        im = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        px = im.load()
        for y, row in enumerate(rows):
            assert len(row) == 16, (name, y, len(row))
            for x, ch in enumerate(row):
                if ch == ".":
                    continue
                px[x, y] = hex_c(ICON_PAL[ch])
        im = im.resize((32, 32), Image.NEAREST)
        im.save(os.path.join(ICON_DIR, name + ".png"))
    print("[PixelUI] icons ->", len(ICONS_16), "files")


def build_preview_sheet():
    """拼一张预览图：面板拉伸到 230×130、卡片拉伸到 190×110、各态按钮 140×40、图标。"""
    preview_dir = r"D:\AI\WorkBuddy\2026-12-26-00-18-18\audit"
    if not os.path.isdir(preview_dir):
        preview_dir = os.path.join(PROJECT, ".tmp")
    sheet = Image.new("RGBA", (1000, 760), (56, 66, 88, 255))
    d = ImageDraw.Draw(sheet)
    y = 12
    for tid in ("arcane", "magic", "fantasy", "medieval"):
        d.text((12, y + 2), tid, fill=(255, 230, 150, 255))
        td = os.path.join(THEME_DIR, tid)
        panel = Image.open(os.path.join(td, "panel.png"))
        sheet.alpha_composite(panel.resize((230, 130), Image.NEAREST), (70, y))
        card = Image.open(os.path.join(td, "card.png"))
        sheet.alpha_composite(card.resize((190, 110), Image.NEAREST), (315, y + 10))
        btns = ["btn.png", "btn_alt.png", "btn_pressed.png", "btn_primary.png", "btn_primary_alt.png", "btn_danger.png"]
        for bi, bf in enumerate(btns):
            bp = os.path.join(td, bf)
            if not os.path.isfile(bp):
                bp = os.path.join(td, "btn.png")
            b = Image.open(bp)
            col = bi % 3
            row = bi // 3
            sheet.alpha_composite(b.resize((140, 40), Image.NEAREST), (520 + col * 152, y + 6 + row * 52))
        grab = Image.open(os.path.join(td, "slider_grabber.png"))
        sheet.alpha_composite(grab.resize((32, 32), Image.NEAREST), (945, y + 20))
        sel = Image.open(os.path.join(td, "selection.png"))
        sheet.alpha_composite(sel.resize((70, 70), Image.NEAREST), (525, y + 118))
        bar = Image.open(os.path.join(td, "bar_bg.png")).resize((160, 14), Image.NEAREST)
        fill = Image.open(os.path.join(td, "bar_hp.png")).resize((110, 10), Image.NEAREST)
        sheet.alpha_composite(bar, (620, y + 140))
        sheet.alpha_composite(fill, (623, y + 142))
        y += 166

    ix = 12
    iy = y + 4
    for i, name in enumerate(ICONS_16.keys()):
        ic = Image.open(os.path.join(ICON_DIR, name + ".png"))
        col = i % 12
        row = i // 12
        sheet.alpha_composite(ic, (ix + col * 80, iy + row * 40))
    path = os.path.join(preview_dir, "pixel_ui_preview.png")
    sheet.save(path)
    print("[PixelUI] preview ->", path)


def main():
    save_set("arcane", PALETTES["arcane"], full=True)
    save_set("magic", PALETTES["magic"], full=True)
    save_set("fantasy", PALETTES["fantasy_extra"], full=False)
    save_set("medieval", PALETTES["medieval_extra"], full=False)
    # magic 的 panel/btn/card 用 Magic.png 原版恢复件覆盖回，防止被上面的程序化深紫版冲掉
    import import_ui_bundle
    import_ui_bundle.build_magic(os.path.join(THEME_DIR, "magic"))
    build_icons()
    build_preview_sheet()


if __name__ == "__main__":
    main()
