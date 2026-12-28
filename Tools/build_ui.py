# -*- coding: utf-8 -*-
"""ArcaneDefence · 开始界面背景贴图 + 旧贴图清理

UI 主题用现成的 Resources/Theme/pixel_grid.tres（来自 D:/Downloads/pixel_grid.tres：
深蓝灰底 #1f2935 + #405066 2px 描边 + 柠檬黄 #ffd24a 强调色 + PrimaryButton 亮绿，内置按钮/面板/标签变体）。
本脚本只负责：
  1. 把 D:/Res 的山谷插画降到 320×180 做像素化背景（压暗 / 冷色 / 暗角 / 下缘加深烘进贴图）；
  2. 清掉之前用 Kenney 瓦片/自绘时留在 Resources/UI/MainMenu/ 的旧贴图。

产出：Resources/UI/MainMenu/backdrop.png（320×180，开始界面）、Resources/UI/Battle/backdrop.png（320×180，战斗场景）
      以及战斗天空动态层：clouds_far/mid/near.png（320×180 可横向平铺）、sun.png、moon.png、stars.png
运行：python Tools/build_ui.py   （需要 Pillow）
"""
import io
import os
import zipfile
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJECT, "Resources", "UI", "MainMenu")
SRC_BG = r"D:/Res/2DRPG/Fantasy Landscape Backgrounds/FANTASY LANDSCAPE BACKGROUNDS/PNG/FANTASY LANDSCAPE BACKGROUND 3.png"
# 地面素材：Craftpix「Fantasy 2D Battlegrounds」第四套的石板地面层 + 骸骨道具层（CC0 / Craftpix Free）
GROUND_PACK = r"D:/Res/2DRPG/Craftpix/Background/craftpix-net-776320-free-pixel-art-fantasy-2d-battlegrounds.zip"
GROUND_MEMBER = "PNG/Battleground4/Bright/ground.png"
BONES_MEMBER = "PNG/Battleground4/Bright/bones.png"
# 石板地面顶缘所在源图行（×3 = 逻辑 408）；调大 → 地面变低，同时要同步 BattleTuning.GroundY 与下方骸骨底线
GROUND_TOP_ROW = 136
# bones.png 七件骸骨的连通域包围盒（按面积降序：肋排、大骷髅头、弯长骨、盘骨、圆骷髅头、直骨、小骷髅头）
BONE_COMPONENTS = (
    (1356, 772, 1520, 876),
    (1144, 620, 1252, 736),
    (680, 848, 900, 920),
    (132, 912, 288, 996),
    (436, 760, 536, 860),
    (188, 616, 356, 676),
    (1684, 616, 1772, 708),
)

# 旧版（Kenney 瓦片 / 自绘）留在该目录的贴图，全部清掉
STALE = (
    "title_logo.png", "panel.png", "panel_dark.png", "plate_dark.png",
    "btn_plain.png", "btn_frame.png", "btn_cream.png", "btn_cream_frame.png", "btn_board.png",
    "btn_gold_normal.png", "btn_gold_hover.png", "btn_gold_pressed.png",
    "btn_steel_normal.png", "btn_steel_hover.png", "btn_steel_pressed.png",
    "title_banner.png", "btn_normal.png", "btn_hover.png", "btn_pressed.png",
    "btn_primary_normal.png", "btn_primary_hover.png", "btn_primary_pressed.png",
)


def make_backdrop():
    bw, bh = 320, 180
    bg = Image.open(SRC_BG).convert("RGB").resize((bw, bh), Image.LANCZOS)
    bg = ImageEnhance.Brightness(bg).enhance(0.63)
    bg = ImageEnhance.Color(bg).enhance(0.86)
    bg = bg.convert("RGBA")
    bg.alpha_composite(Image.new("RGBA", (bw, bh), (8, 14, 34, 54)))

    vig = Image.new("L", (bw, bh), 0)
    ImageDraw.Draw(vig).ellipse([-bw * 0.35, -bh * 0.45, bw * 1.35, bh * 1.45], fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(20)).point(lambda v: 255 - v)
    dark = Image.new("RGBA", (bw, bh), (4, 6, 16, 255))
    dark.putalpha(vig.point(lambda v: int(v * 0.82)))
    bg.alpha_composite(dark)

    px = bg.load()
    for y in range(bh - 40, bh):
        a = (y - (bh - 40)) / 40.0 * 0.62
        for x in range(bw):
            r, g, b, _ = px[x, y]
            px[x, y] = (int(r * (1 - a) + 5 * a), int(g * (1 - a) + 7 * a), int(b * (1 - a) + 18 * a), 255)
    bg.convert("RGB").save(os.path.join(OUT, "backdrop.png"))
    print("  backdrop.png    320x180  (BG3 像素化)")


def _zip_png(member):
    with zipfile.ZipFile(GROUND_PACK) as zf:
        data = zf.read(member)
    return Image.open(io.BytesIO(data)).convert("RGBA")


def _grade_ground(ground):
    """地面调色：降饱和/压暗贴近山谷底色的冷灰绿，顶部提亮一档、越往画面下缘越暗（前景阴影），
    保留原图透明边让石板参差的上沿露出来。ground 输入 320×44 RGBA。"""
    rgb = ground.convert("RGB")
    alpha = ground.split()[3]
    rgb = ImageEnhance.Color(rgb).enhance(0.62)
    rgb = ImageEnhance.Brightness(rgb).enhance(0.70)
    r, g, b = rgb.split()
    rgb = Image.merge("RGB", [
        r.point(lambda v: int(v * 0.92)),
        g.point(lambda v: int(v * 0.96)),
        b.point(lambda v: int(min(255, v * 1.00))),
    ])
    arr = np.array(rgb).astype(float)
    rows = arr.shape[0]
    for y in range(rows):
        t = y / float(rows - 1)
        k = (1.06 - 0.30 * t) * (1.0 - 0.28 * max(0.0, (t - 0.70) / 0.30))
        arr[y, :, :] = np.clip(arr[y, :, :] * k, 0, 255)
    out = Image.fromarray(arr.astype("uint8"), "RGB").convert("RGBA")
    out.putalpha(alpha)
    return out


def _place_bone(canvas, bones_sheet, comp, cx_logical, bottom_logical, h_logical, flip=False, shade=0.84):
    """从 bones.png 取一件骸骨，按轮廓比例缩到目标逻辑高度（1 源像素 = 3 逻辑像素）贴进 320×180 背景。"""
    x0, y0, x1, y1 = comp
    sprite = bones_sheet.crop((x0, y0, x1, y1))
    if flip:
        sprite = sprite.transpose(Image.FLIP_LEFT_RIGHT)
    th = max(1, round(h_logical / 3.0))
    tw = max(1, round(sprite.width * th / float(sprite.height)))
    alpha = sprite.split()[3].resize((tw, th), Image.LANCZOS)
    rgb = ImageEnhance.Brightness(sprite.convert("RGB").resize((tw, th), Image.LANCZOS)).enhance(shade)
    r, g, b = rgb.split()
    rgb = Image.merge("RGB", [
        r.point(lambda v: int(v * 0.94)),
        g.point(lambda v: int(v * 0.95)),
        b.point(lambda v: int(v * 0.92)),
    ])
    piece = rgb.convert("RGBA")
    piece.putalpha(alpha)
    px = round(cx_logical / 3.0 - tw / 2.0)
    py = round(bottom_logical / 3.0) - th
    canvas.alpha_composite(piece, (px, py))


def _decorate_battle_ground(bg):
    """给战场底部（源图 y=GROUND_TOP_ROW..180 ↔ 逻辑 y=408..540）铺石质地面 + 骸骨小件：
    Craftpix Battleground4 的 ground.png 取顶缘起 (180-GROUND_TOP_ROW)*6 像素高，等比缩到 (320, 44) 压到 GROUND_TOP_ROW 行；
    再散布七件骸骨里的 6 件（留一件不用），高度 14~30 逻辑像素，压在画面下半段不挡站线。"""
    band = 180 - GROUND_TOP_ROW
    raw = _zip_png(GROUND_MEMBER).crop((0, 504, 1920, 504 + band * 6)).resize((320, band), Image.LANCZOS)
    bg.alpha_composite(_grade_ground(raw), (0, GROUND_TOP_ROW))

    bones = _zip_png(BONES_MEMBER)
    _place_bone(bg, bones, BONE_COMPONENTS[3], 128, 528, 24, False, 0.78)   # 左下盘骨
    _place_bone(bg, bones, BONE_COMPONENTS[5], 250, 494, 14, False, 0.82)   # 直骨
    _place_bone(bg, bones, BONE_COMPONENTS[4], 332, 488, 24, False, 0.82)   # 圆骷髅头
    _place_bone(bg, bones, BONE_COMPONENTS[2], 452, 522, 16, False, 0.84)   # 弯长骨
    _place_bone(bg, bones, BONE_COMPONENTS[1], 658, 496, 30, False, 0.84)   # 大骷髅头
    _place_bone(bg, bones, BONE_COMPONENTS[0], 778, 524, 30, True, 0.82)    # 肋排
    _place_bone(bg, bones, BONE_COMPONENTS[6], 862, 482, 22, False, 0.80)   # 远处小骷髅头


def make_battle_backdrop():
    """战场背景：同一张山谷插画像素化，但不压那么暗；顶部轻度压暗给 HUD 让位，
    底部 y>=GROUND_TOP_ROW/180（对应逻辑 408）压成深色地面带（BattleTuning.GroundY=410 贴石板顶缘）。
    最后用 Craftpix「Fantasy 2D Battlegrounds」第 4 套的石板地面 + 骸骨覆盖底部，让地面有质感不再是纯暗带。"""
    out = os.path.join(PROJECT, "Resources", "UI", "Battle")
    os.makedirs(out, exist_ok=True)
    bw, bh = 320, 180
    bg = Image.open(SRC_BG).convert("RGB").resize((bw, bh), Image.LANCZOS)
    bg = ImageEnhance.Brightness(bg).enhance(0.86)
    bg = ImageEnhance.Color(bg).enhance(0.92)
    bg = bg.convert("RGBA")
    bg.alpha_composite(Image.new("RGBA", (bw, bh), (10, 14, 30, 24)))

    grad = Image.new("L", (bw, bh), 0)
    gd = ImageDraw.Draw(grad)
    for y in range(0, 26):
        gd.line([(0, y), (bw, y)], fill=int(150 * (1 - y / 26.0)))
    top_dark = Image.new("RGBA", (bw, bh), (6, 8, 18, 255))
    top_dark.putalpha(grad)
    bg.alpha_composite(top_dark)

    px = bg.load()
    ground_y = GROUND_TOP_ROW
    for y in range(ground_y, bh):
        a = min(1.0, 0.34 + (y - ground_y) / float(bh - ground_y) * 0.5)
        for x in range(bw):
            r, g, b, _ = px[x, y]
            px[x, y] = (int(r * (1 - a) + 7 * a), int(g * (1 - a) + 8 * a), int(b * (1 - a) + 22 * a), 255)
    # 旧版在 130 行加过一条浅色地平线；现在底部叠石板地面，留这亮线会从石板参差上沿漏成横线，故不再画
    _decorate_battle_ground(bg)
    bg.convert("RGB").save(os.path.join(out, "backdrop.png"))
    print("  Battle/backdrop.png  320x180  (战场背景 + 石板地面/骸骨，地平线 %d/180 ↔ 逻辑 %d)" % (GROUND_TOP_ROW, GROUND_TOP_ROW * 3))


# 云朵轮廓模板：每个凸起 (相对中心 x 偏移·占宽比, 凸起半径·占宽比)；全部坐在同一平底基座上，
# 左右不对称、大小错落（参考像素云教程：平底 + 顶部一簇大小不一的圆鼓包，不要同一排圆球）。
CLOUD_PATTERNS = (
    # 0：左小峰 + 右主峰，中间一道凹谷（最像积云的分瓣轮廓）
    [(-0.30, 0.20), (-0.06, 0.15), (0.16, 0.24), (0.36, 0.14)],
    # 1：五团小大交替：槽口多、更碎更长
    [(-0.36, 0.15), (-0.18, 0.24), (0.02, 0.14), (0.22, 0.26), (0.40, 0.14)],
    # 2：左大峰 + 右肩小峰
    [(-0.32, 0.22), (-0.08, 0.14), (0.14, 0.22), (0.36, 0.12)],
    # 3：右主峰带左侧矮团，略偏斜
    [(-0.34, 0.23), (-0.10, 0.13), (0.10, 0.26), (0.34, 0.15)],
)


def _cloud_sprite(w, pattern, mirror, palette, extra_puff):
    """生成一朵云的局部 RGBA 像素块（粗网格 1 格 = 2 源像素）与基准点偏移。
    轮廓：椭圆基座被水平切平作底边 + 若干大小不等的椭圆凸起（宽扁 0.74），全部裁到基座线以上。
    明暗：底边一条较深阴影带，每个鼓包的右下缘一档暗边，左上缘一窄条亮边（低对比 3~4 档），
    交界处一行棋盘抖动过渡——参考像素画积云“上亮下暗、逐球受光、底边压平”的做法。"""
    body, hi, shade, deep = palette
    top_room = int(w * 0.60) + 3
    half_w = int(w * 0.68) + 4
    bw = half_w * 2
    bh = top_room + 3
    bx = half_w
    by = bh - 2

    from PIL import Image as _I
    mask = _I.new("L", (bw, bh), 0)
    md = ImageDraw.Draw(mask)

    # 底部垫一层薄椭圆柱（只用来填鼓包之间的缝，不再做宽托盘，避免"蘑菇/砧板"轮廓）
    md.ellipse([bx - w * 0.36, by - w * 0.22, bx + w * 0.36, by + w * 0.06], fill=255)
    # 凸起：大/小团交替、彼此只叠住一部分，顶部才会留出"峰—谷—峰"的云形；统一裁到 y<=by 得到平底
    for (dx, rr) in CLOUD_PATTERNS[pattern]:
        if mirror:
            dx = -dx
        rx = rr * w
        ry = rx * 0.85
        cx = bx + dx * w
        cy = by - ry * 0.68
        md.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=255)
    # 侧边一小团脱离的碎云（增加轮廓节奏，不是所有云都有）
    if extra_puff:
        px = bx + w * 0.60
        py = by - w * 0.10
        rx = w * 0.085
        ry = rx * 0.62
        md.ellipse([px - rx, py - ry, px + rx, py + ry], fill=255)

    # 平底裁切：只保留基座线以上的像素
    mp = mask.load()
    for y in range(bh):
        for x in range(bw):
            if y > by:
                mp[x, y] = 0

    # 预处理透明邻居判定（4 邻域外视为透明）
    def inside(x, y):
        if x < 0 or y < 0 or x >= bw or y >= bh:
            return False
        return mp[x, y] > 0

    out = [[None] * bw for _ in range(bh)]
    shade_rows = max(1, int(w * 0.13))
    deep_rows = 1
    for y in range(bh):
        for x in range(bw):
            if mp[x, y] == 0:
                continue
            color = body
            near_bottom = y >= by - shade_rows
            # 左上受光缘：自己在轮廓内，左上/左/上三个方向缺邻居（各鼓包左上缘各吃一条细亮边）
            lit_edge = (not inside(x - 1, y - 1)) and (not inside(x - 1, y)) and (not inside(x, y - 1))
            # 右下暗缘：右下邻不在（每个鼓包各自的暗面，不是整朵云底部一条横影）
            dark_edge = (not inside(x + 1, y + 1)) and (not inside(x + 1, y)) and (not inside(x, y + 1))
            if near_bottom:
                color = deep if y >= by - deep_rows else shade
            elif dark_edge:
                color = shade
            elif lit_edge:
                color = hi
            out[y][x] = color
    return out, bx, by


def _cloud_layer(clouds, palette, path):
    """把若干朵 (cx, base_y, w, 模板, 是否镜像, 是否带碎云) 画进 160×90 粗网格（横向按 160 循环平铺），
    再最近邻放大 2 倍成 320×180 透明底 PNG。"""
    layer = Image.new("RGBA", (160, 90), (0, 0, 0, 0))
    lp = layer.load()
    for (cx, base_y, w, pattern, mirror, extra) in clouds:
        sprite, bx, by = _cloud_sprite(w, pattern, mirror, palette, extra)
        bh = len(sprite)
        bw = len(sprite[0])
        for ly in range(bh):
            wy = base_y - (by - ly)
            if wy < 0 or wy >= 90:
                continue
            for lx in range(bw):
                c = sprite[ly][lx]
                if c is None:
                    continue
                wx = (cx - bx + lx) % 160
                lp[wx, wy] = c
    layer = layer.resize((320, 180), Image.NEAREST)
    layer.save(path)


def _pixel_grid_icon(cells, palette, out_size, path):
    """把 cells(y,x) -> 调色板索引 的粗网格放大成像素图标（块大小 = out_size / 网格边长）。"""
    n = len(cells)
    g = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    px = g.load()
    for y in range(n):
        for x in range(n):
            idx = cells[y][x]
            if idx > 0:
                px[x, y] = palette[idx]
    g.resize((out_size, out_size), Image.NEAREST).save(path)


def make_sky_assets():
    """战斗天空动态层素材（320×180 源网格，与战场背景同像素尺度）：
    clouds_far/mid/near（三层可横向无缝平铺的像素云）、sun.png、moon.png、stars.png。"""
    out = os.path.join(PROJECT, "Resources", "UI", "Battle")
    os.makedirs(out, exist_ok=True)

    # 三层云：全部悬在天空上半区（粗网格 y≈4..34 ↔ 源图 y≈8..68 ↔ 逻辑 y≈24..204），全部裁成平底、顶部大小错落的鼓包。
    # 调色板 (本体, 高光, 阴影, 深阴影)：远层低对比偏蓝，中层亮白，近层暖白；透明度远低近高。
    # 云条目：(中心x, 平底基线y, 宽, 模板, 镜像, 带碎云)
    pal_far = ((204, 224, 248, 125), (238, 246, 255, 135), (168, 190, 230, 125), (148, 172, 216, 125))
    pal_mid = ((242, 248, 255, 180), (255, 255, 255, 195), (198, 216, 244, 180), (174, 198, 236, 180))
    pal_near = ((255, 247, 238, 205), (255, 255, 252, 220), (222, 209, 228, 205), (202, 188, 214, 205))
    _cloud_layer([
        (16, 12, 11, 2, False, False),
        (48, 21, 13, 0, True, False),
        (80, 10, 10, 3, False, False),
        (108, 23, 13, 1, True, True),
        (134, 11, 11, 2, True, False),
        (152, 29, 12, 0, False, False),
        (58, 31, 10, 3, True, False),
        (118, 28, 11, 1, False, False),
    ], pal_far, os.path.join(out, "clouds_far.png"))
    _cloud_layer([
        (22, 17, 17, 0, False, False),
        (82, 12, 18, 2, True, False),
        (136, 20, 19, 3, True, True),
        (58, 30, 15, 1, False, False),
        (118, 31, 16, 0, True, False),
    ], pal_mid, os.path.join(out, "clouds_mid.png"))
    _cloud_layer([
        (34, 26, 22, 0, False, True),
        (112, 18, 21, 3, True, False),
        (158, 31, 19, 2, True, False),
    ], pal_near, os.path.join(out, "clouds_near.png"))

    # 太阳：14×14 格（每格 6 逻辑像素 → 84×84），圆盘 + 8 向光芒
    n = 14
    cx = cy = (n - 1) / 2.0
    sun_pal = [
        (0, 0, 0, 0),
        (255, 206, 96, 255),    # 1 光芒
        (255, 184, 72, 255),    # 2 外圈
        (255, 222, 118, 255),   # 3 中圈
        (255, 248, 204, 255),   # 4 核心
    ]
    cells = [[0] * n for _ in range(n)]
    import math
    for y in range(n):
        for x in range(n):
            dx = x - cx
            dy = y - cy
            d = math.hypot(dx, dy)
            if d <= 3.1:
                cells[y][x] = 4
            elif d <= 4.0:
                cells[y][x] = 3
            elif d <= 4.9:
                cells[y][x] = 2
            else:
                # 8 向光芒：沿方向射线，长度 4.6~6.8，横向宽容 0.55
                for k in range(8):
                    ang = k * math.pi / 4.0
                    ux, uy = math.cos(ang), math.sin(ang)
                    proj = dx * ux + dy * uy
                    perp = abs(-dx * uy + dy * ux)
                    lo = 5.6 if k % 2 == 0 else 5.9
                    hi = 6.9 if k % 2 == 0 else 6.5
                    if lo <= proj <= hi and perp <= (0.75 if k % 2 == 0 else 0.6):
                        cells[y][x] = 1
                        break
    _pixel_grid_icon(cells, sun_pal, 84, os.path.join(out, "sun.png"))

    # 月亮：12×12 格（72×72），淡蓝圆盘 + 暗面 + 环形山
    n = 12
    cx = cy = (n - 1) / 2.0
    moon_pal = [
        (0, 0, 0, 0),
        (212, 224, 255, 255),   # 1 月面
        (172, 190, 238, 255),   # 2 暗缘
        (238, 244, 255, 255),   # 3 亮边
        (148, 166, 216, 255),   # 4 环形山
    ]
    cells = [[0] * n for _ in range(n)]
    for y in range(n):
        for x in range(n):
            dx = x - cx
            dy = y - cy
            d = math.hypot(dx, dy)
            if d > 4.6:
                continue
            if d <= 3.6:
                cells[y][x] = 1
            elif dx + dy > 1.2:
                cells[y][x] = 2
            else:
                cells[y][x] = 3
            # 环形山
            for (mx, my, mr) in ((cx - 1.3, cy - 1.1, 0.95), (cx + 1.2, cy + 0.6, 0.85), (cx - 0.6, cy + 1.8, 0.7)):
                if math.hypot(x - mx, y - my) <= mr:
                    cells[y][x] = 4
    _pixel_grid_icon(cells, moon_pal, 72, os.path.join(out, "moon.png"))

    # 星空：320×180 源网格，天空区域（y<120）撒星
    import random
    rnd = random.Random(20261220)
    stars = Image.new("RGBA", (320, 180), (0, 0, 0, 0))
    px = stars.load()
    for _ in range(120):
        x = rnd.randrange(2, 318)
        y = rnd.randrange(3, 122)
        c = rnd.choice([(255, 255, 255), (214, 230, 255), (255, 246, 214), (188, 210, 255)])
        a = rnd.randint(120, 255)
        px[x, y] = (c[0], c[1], c[2], a)
        if rnd.random() < 0.12:
            for dx, dy in ((1, 0), (0, 1), (1, 1)):
                if x + dx < 320 and y + dy < 180:
                    px[x + dx, y + dy] = (c[0], c[1], c[2], a)
    stars.save(os.path.join(out, "stars.png"))
    print("  Battle 天空素材：clouds_far/mid/near.png, sun.png(84), moon.png(72), stars.png")


def main():
    os.makedirs(OUT, exist_ok=True)
    for stale in STALE:
        for suffix in ("", ".import"):
            p = os.path.join(OUT, stale + suffix)
            if os.path.exists(p):
                os.remove(p)
    make_backdrop()
    print("UI 目录就绪 ->", OUT)
    for f in sorted(os.listdir(OUT)):
        if f.endswith(".png"):
            im = Image.open(os.path.join(OUT, f))
            print("  %-20s %dx%d" % (f, im.width, im.height))
    make_battle_backdrop()
    make_sky_assets()


if __name__ == "__main__":
    main()
