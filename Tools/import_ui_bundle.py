# -*- coding: utf-8 -*-
"""从 D:/Res/UI Bundle 的图集里切出 3 套像素 UI（medieval / fantasy / magic）的面板与按钮原片。

图集来源（每套是一张整图集，下面写死的是连通域测出来的像素矩形）：
  medieval.png : 木牌面板 (423,629,521,714) 98×85；空白木按钮 (321,100,411,127) 90×27
  fantasy.png  : 深色皮革木框面板 (64,176,112,240) 48×64（无中置饰品，可任意九宫格拉伸）；空白木板按钮 (459,540,526,575) 67×35
                 （图集里带宝石的金框 (532,448,648,552) 顶边正中是宝石，九宫格横向拉伸会把宝石拉宽，故不选）
  Magic.png    : 紫底金边面板 (4,371,92,493) 88×122；紫按钮 (387,35,477,62) 90×27；蓝按钮 (386,98,476,125) 90×27

切出来的原片统一用最近邻放大 2 倍（逻辑像素 1 像素 = 原图 1 像素 → 与 pixel_grid 的 2px 描边同密度），
输出到 Resources/Theme/<id>/panel.png、btn.png（magic 另有 btn_alt.png）。
GDScript 侧 Tools/build_theme_resources.gd 再把它们装成 Godot Theme (.tres)。

运行：python Tools/import_ui_bundle.py
"""
import os
import sys
from PIL import Image

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = r"D:/Res/UI Bundle"
OUT = os.path.join(PROJECT, "Resources", "Theme")
SCALE = 2

# magic 于 2026-12-26 按用户要求恢复为 Magic.png 原版外观并设为默认主题；
# 新增变体（主按钮蓝片/危险红片/卡片牌匾）也全部取自 Magic.png 同图集，保持同一美术血统。
CROPS = {
    "medieval": {
        "src": "medieval.png",
        "panel": (423, 629, 521, 714),
        "btn": (321, 100, 411, 127),
    },
    "fantasy": {
        "src": "fantasy.png",
        "panel": (64, 176, 112, 240),
        "btn": (459, 540, 526, 575),
    },
}


def make_magic_panel(atlas):
    """Magic.png 的竖版面板顶部正中有一块拱形+宝石装饰，九宫格横向拉伸会把装饰拉宽成
    一条畸形波浪边。这里把它抹平成规则圆角矩形：只保留原图 y=12 以下的主体，
    顶部 9 行的中段（x=20..67，拱与宝石所在）用左侧平边（x=8..19）的同行像素循环铺平。
    圆角、金边、紫纹底全部保持原图，没有重画。返回 88x110 的原尺寸面板。"""
    src = atlas.crop((4, 371, 92, 493))
    body = src.crop((0, 12, 88, 122)).copy()
    px = body.load()
    for y in range(0, 9):
        sample = [px[x, y] for x in range(8, 20)]
        for x in range(20, 68):
            px[x, y] = sample[(x - 20) % 12]
    return body


def _tint_scale(im, factor):
    """等比压暗/提亮 RGB，保留 alpha 与像素网格（用于按钮按下/悬停变体）。"""
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            px[x, y] = (min(255, int(r * factor)), min(255, int(g * factor)), min(255, int(b * factor)), a)
    return out


def _recolor_hue(im, hue_deg, sat_scale=1.0):
    """把紫色像素（H≈0.75）转到目标色相（红≈0.97/0.98），保留明度与描边层次。"""
    import colorsys
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            h, s, v = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
            nr, ng, nb = colorsys.hsv_to_rgb(hue_deg, min(1.0, s * sat_scale), v)
            px[x, y] = (int(nr * 255), int(ng * 255), int(nb * 255), a)
    return out


def _deepen_interior(im, fr, fg, fb):
    """只加深紫色像素（B 明显高于 G 的紫底），金框与描边保持原色。"""
    out = im.copy()
    px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if b > g + 50:
                px[x, y] = (min(255, int(r * fr)), min(255, int(g * fg)), min(255, int(b * fb)), a)
    return out


def build_magic(d):
    """恢复 Magic.png 原版奥术紫面板与按钮，并补齐全部变体（主按钮蓝片、危险红片、宝石角小牌匾）。"""
    atlas = Image.open(os.path.join(SRC, "Magic.png")).convert("RGBA")

    def save2x(piece, name):
        z = piece.resize((piece.width * SCALE, piece.height * SCALE), Image.NEAREST)
        z.save(os.path.join(d, name))
        print("magic     %-24s -> %dx%d" % (name, z.width, z.height))
        return z

    save2x(make_magic_panel(atlas), "panel.png")
    btn = atlas.crop((387, 35, 477, 62))
    blue = atlas.crop((386, 98, 476, 125))
    plaque = atlas.crop((1, 500, 93, 541))

    b2 = save2x(btn, "btn.png")
    save2x(blue, "btn_alt.png")                 # 普通按钮悬停：原版蓝按钮
    save2x(_tint_scale(btn, 0.80), "btn_pressed.png")

    save2x(blue, "btn_primary.png")             # 主按钮常态：原版蓝按钮
    save2x(_tint_scale(blue, 1.18), "btn_primary_alt.png")
    save2x(_tint_scale(blue, 0.80), "btn_primary_pressed.png")

    red = _recolor_hue(btn, 0.975, 1.15)        # 危险按钮：原片紫色转绯红，保留原描边明暗
    save2x(red, "btn_danger.png")
    save2x(_tint_scale(red, 1.15), "btn_danger_alt.png")

    # 内层卡片 / 工具牌 / HUD 牌匾：复用主面板金框（无凸出宝石，任何尺寸不压字），
    # 紫色内底按 D3D12 实测曲线压成深皇家紫（屏幕目标 78,30,108，比主面板 118,46,144 更深），拉开层级并提高白字对比度
    panel_master = make_magic_panel(atlas).resize((88 * SCALE, 110 * SCALE), Image.NEAREST)
    card_master = _deepen_interior(panel_master, 0.6610, 0.6304, 0.7500)  # D3D12 屏幕目标 RGB(78,30,108)
    card_master.save(os.path.join(d, "card.png"))
    _tint_scale(card_master, 1.22).save(os.path.join(d, "card_gold.png"))
    print("magic     card.png / card_gold.png   deep royal interior, clean gold frame")
    # b2 引用保留说明：btn.png 尺寸 180x54，九宫格 margin 取 8,8,8,8
    _ = b2


def main():
    only_magic = len(sys.argv) > 1 and sys.argv[1] == "magic"
    if only_magic:
        d = os.path.join(OUT, "magic")
        os.makedirs(d, exist_ok=True)
        build_magic(d)
        return

    for tid, cfg in CROPS.items():
        d = os.path.join(OUT, tid)
        os.makedirs(d, exist_ok=True)
        atlas = Image.open(os.path.join(SRC, cfg["src"])).convert("RGBA")
        for key, rect in cfg.items():
            if key == "src":
                continue
            piece = atlas.crop(rect)
            piece = piece.resize((piece.width * SCALE, piece.height * SCALE), Image.NEAREST)
            piece.save(os.path.join(d, key + ".png"))
            print("%-9s %-5s %s -> %dx%d" % (tid, key, rect, piece.width, piece.height))
    md = os.path.join(OUT, "magic")
    os.makedirs(md, exist_ok=True)
    build_magic(md)


if __name__ == "__main__":
    main()
