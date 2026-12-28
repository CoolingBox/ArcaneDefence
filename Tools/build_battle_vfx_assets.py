# -*- coding: utf-8 -*-
"""战斗显示层素材生成器：奥术核心像素石座/主水晶/环绕小晶石 + 通用径向柔光晕贴图。

像素颗粒约定：角色立绘约 1 像素块 = 3 逻辑像素（RenderScale=2 下 6 物理像素），
所以核心素材在原生像素网格绘制后用 NEAREST 放大 3 倍；颜色沿用 SCREEN_LUT 反查校准。

运行：python Tools/build_battle_vfx_assets.py
"""
import os
from PIL import Image, ImageDraw
from build_pixel_ui_assets import hex_c

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(PROJECT, "Resources", "UI", "Battle")


def save_3x(im, name):
    path = os.path.join(OUT_DIR, name)
    big = im.resize((im.width * 3, im.height * 3), Image.NEAREST)
    big.save(path)
    print("[VFX] saved", name, big.size)


def build_pedestal():
    w, h = 26, 14
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    px = im.load()
    outline = hex_c("#101526")
    dark = hex_c("#202840")
    mid = hex_c("#2E3958")
    light = hex_c("#46557C")
    hi = hex_c("#6C80A8")
    gold = hex_c("#D8AE5E")
    rune = hex_c("#6CE0FF")
    rune_core = hex_c("#D8F8FF")

    # 三层台阶：底层宽、中层收窄、顶层内凹托盘
    tiers = [(1, w - 1, 9, h), (4, w - 4, 5, 9), (7, w - 7, 3, 5)]
    for x0, x1, y0, y1 in tiers:
        for y in range(y0, y1):
            for x in range(x0, x1):
                px[x, y] = mid if y == y0 else (dark if y > y0 + 1 else light)

    # 外轮廓线
    for x in range(1, w - 1):
        px[x, h - 1] = outline
        px[x, 9] = outline
    for x in range(4, w - 4):
        px[x, 5] = hi
    for x in range(7, w - 7):
        px[x, 3] = hi
        px[x, 4] = outline
    for y in range(9, h):
        px[1, y] = outline
        px[w - 2, y] = outline
    for y in range(5, 9):
        px[4, y] = outline
        px[w - 5, y] = outline
    for x in range(4, w - 4):
        if px[x, 6] == dark:
            px[x, 6] = gold

    # 正面三枚青色符文
    for cx in (7, 12, 17):
        px[cx, 11] = rune_core
        px[cx - 1, 12] = rune
        px[cx, 12] = rune
        px[cx + 1, 12] = rune
    px[4, 7] = rune_core
    px[w - 5, 7] = rune_core
    save_3x(im, "core_pedestal.png")


def blend_light(c):
    return (min(255, c[0] + 12), min(255, c[1] + 12), min(255, c[2] + 14), 255)


def build_crystal():
    # 18×24 主水晶：按比例切出六棱/菱形切面
    w, h = 18, 24
    sx = w / 24.0
    sy = h / 36.0
    def P(x, y):
        return (int(round(x * sx)), int(round(y * sy)))

    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    outline = hex_c("#131A38")
    edge_hi = hex_c("#7FE8FF")
    left_dark = hex_c("#383494")
    left_mid = hex_c("#5648C4")
    right_mid = hex_c("#38A4E8")
    right_hi = hex_c("#8CF2FF")
    core_col = hex_c("#D8FCFF")

    pts = [P(12, 0), P(21, 9), P(23, 18), P(19, 30), P(12, 35), P(5, 30), P(1, 18), P(3, 9)]
    d.polygon(pts, fill=outline)
    d.polygon([P(12, 2), P(11, 33), P(6, 29), P(2, 18), P(4, 10)], fill=left_mid)
    d.polygon([P(4, 10), P(2, 18), P(6, 29), P(7, 18)], fill=left_dark)
    d.polygon([P(12, 2), P(20, 10), P(22, 18), P(18, 29), P(11, 33)], fill=right_mid)
    d.polygon([P(12, 3), P(15, 11), P(15, 24), P(11.5, 32), P(9, 23), P(9.5, 11)], fill=right_hi)
    d.polygon([P(12, 4), P(13.5, 12), P(13, 25), P(11, 30), P(11, 12)], fill=core_col)
    d.line([P(11, 4), P(5, 11), P(3.5, 17)], fill=edge_hi, width=1)
    gold = hex_c("#F5D27E")
    d.line([P(4, 18), P(8, 18)], fill=gold, width=1)
    d.line([P(16, 18), P(20, 18)], fill=gold, width=1)
    save_3x(im, "core_crystal.png")


def build_shard():
    w, h = 4, 6
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    outline = hex_c("#141A36")
    body = hex_c("#6CE0FF")
    hi = hex_c("#E0FCFF")
    deep = hex_c("#4E44B8")
    d.polygon([(2, 0), (3, 3), (2, 5), (0, 3)], fill=outline)
    d.point([(2, 1), (2, 2), (1, 3)], fill=deep)
    d.point([(2, 2), (3, 3)], fill=body)
    d.point([(2, 2)], fill=hi)
    save_3x(im, "core_shard.png")


def build_radial_glow():
    """64×64 平滑径向柔光（透明通道，用于加色混合光晕：日月光晕 / 水晶底光）。"""
    size = 64
    im = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    px = im.load()
    cx = (size - 1) * 0.5
    for y in range(size):
        for x in range(size):
            dx = (x - cx) / cx
            dy = (y - cx) / cx
            d = (dx * dx + dy * dy) ** 0.5
            if d >= 1.0:
                px[x, y] = (255, 255, 255, 0)
            else:
                a = int(round(255 * (1.0 - d) ** 2.4))
                px[x, y] = (255, 255, 255, a)
    im.save(os.path.join(OUT_DIR, "glow_radial.png"))
    print("[VFX] saved glow_radial.png")


def main():
    build_pedestal()
    build_crystal()
    build_shard()
    build_radial_glow()


if __name__ == "__main__":
    main()
