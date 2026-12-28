# -*- coding: utf-8 -*-
"""量角色「身体」包围盒（标准身高用），剔除武器 / 装备 / 特效 / 地面影子。

为什么不再量整张 idle 帧：待机帧的透明包围盒会把法杖、巨斧、长弓、镰刀、盾牌和地面影子
全算进去（例：扎拉的弓让包围盒高 36px，身体其实只有 18px），导致拿武器的大个子被整体缩小、
没武器的人显得大。身高校准只认「角色本体」（头／身／手／腿，含帽子、头发、披风）。

数据来源（两档）：
  A. 源包里带分层的 idle 文件（6 位）：ethereal_wizard / thorkell / holy_berserker_knight / rin / zara / winter_queen
     —— 按图层名单只导出身体层，再把该动画帧用透明轮廓 IoU 对齐到主图集 idle 帧，换算到主图集画布坐标。
  B. 主文件本身带分层的（2 位）：rem / muriel（main_layered.aseprite，取 idle 标签帧，排除武器/特效层）。
  C. 源包没有分层的（4 位）：remi / aura / drami / killren —— 在放大到逐像素的待机帧上人工读身体上下沿
     （去掉长弓/巨斧/剑/镰刀与地面影子），写在 MANUAL 表里。

产出：Tools/hero_body_boxes.json
       { "note": ..., "boxes": { "<id>": {"x0","y0","x1","y1"(右下开区间),"canvas","method","detail"} } }
坐标 = 主图集 idle 帧画布像素（左上原点）。

运行：python Tools/measure_hero_body.py   （需要 Aseprite CLI、Pillow、numpy）
"""
import os
import sys
import json
import subprocess
import numpy as np
from PIL import Image

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASE = r"D:/Program Files/Aseprite/aseprite.exe"
RES_CHARS = r"D:/Res/Characters"
ATLAS_ROOT = os.path.join(PROJECT, "Resources", "Art", "Characters", "hero")
OUT_JSON = os.path.join(PROJECT, "Tools", "hero_body_boxes.json")
TMP = os.path.join(PROJECT, ".godot", "hero_body_tmp")   # 临时导出目录（可随时删）

# A. 逐动画 idle 分层文件：只导出下列身体图层（武器/特效层不导出 → 天然剔除）
IDLE_LAYERED = {
    "ethereal_wizard": {
        "src": r"etherealwizard\ethereal_wizard\etherealwizard_idle.aseprite",
        "layers": ["legs", "torso", "head", "hat", "arms", "beard"],
        "drop": "runedStaff（法杖）、particules（粒子）、outline（含法杖轮廓，会把杖算回身体）",
    },
    "thorkell": {
        "src": r"thorkell(small update)\Thorkell\thorkell_idle.aseprite",
        "layers": ["cape", "legs", "torso", "arms", "head"],
        "drop": "axe（斧）、shield（盾）",
    },
    "holy_berserker_knight": {
        "src": r"holy_berserker_knight\holy_berserker_knight\holy_berserker_knight_idle.aseprite",
        "layers": ["cape", "head", "torso", "legs", "arms"],
        "drop": "axe（双刃战斧）",
    },
    "rin": {
        "src": r"rin(big Update)\rin\rin_idle.aseprite",
        "layers": ["legs", "torso", "head", "arms"],
        "drop": "sword（剑）",
    },
    "zara": {
        "src": r"zara\zara\zara_idle.aseprite",
        "layers": ["back_cape", "legs", "torso", "head", "cape", "arms"],
        "drop": "bow / front_bow（长弓）、quiver（箭袋）",
    },
    "winter_queen": {
        "src": r"winter_queen\winter_queen\winter_queen_idle.aseprite",
        "layers": ["hair", "legs", "torso", "head", "arms"],
        "drop": "无（idle 帧不带武器）",
    },
}

# B. 主文件分层（本就 112×112 画布，不用对齐）：按 idle 标签帧 + 身体图层
MAIN_LAYERED = {
    "muriel": {
        "src": r"Muriel(updated)\muriel_main_layered.aseprite",
        "layers": ["hair", "torso", "legs", "head", "arms"],
        "drop": "cross（十字架）、effects / ground_effects / back_effects（特效）",
    },
    "rem": {
        "src": r"Rem(NewDemonSwordWarrior)\rem_main_layered.aseprite",
        "layers": ["torso", "legs", "front_torso", "arms", "head", "Front_arm"],
        "drop": "sword / front_sword（双剑）、effects / front_effects（特效）",
    },
}

# C. 无分层源：在放大逐像素图（.tmp 里 grid_/tight_ 参考）上读出的身体包围盒（主图集坐标，右下开区间）
MANUAL = {
    "remi":   {"box": [49, 49, 63, 64],  "detail": "兜帽顶 y=49 到靴底 y=63；不含脚下影子（y≥64）与兜帽上软粒子"},
    "aura":   {"box": [54, 39, 73, 79],  "detail": "头盔顶 y=39 到靴底 y=78；右侧巨斧斧刃(x≥73)与斧杆上端不算；保留绿发/肩甲"},
    "drami":  {"box": [46, 49, 66, 64],  "detail": "发顶 y=49 到脚底 y=63；左侧巨剑(x≤46)不算，右侧龙尾（红）保留——属角色本体"},
    "killren": {"box": [144, 97, 164, 128], "detail": "发顶 y=97 到靴底 y=127；左侧镰刀(x≤143)与镰杆不算；208 画布，身体明显偏右"},
}


def run_aseprite(src, layers, base):
    png = base + ".png"
    js = base + ".json"
    cmd = [ASE, "-b"]
    for name in layers:
        cmd += ["--layer", name]
    cmd += [
        "--all-layers", "--sheet", png, "--data", js, "--format", "json-array",
        "--list-tags", "--sheet-type", "rows", "--sheet-columns", "12",
        "--border-padding", "2", "--shape-padding", "2", src,
    ]
    subprocess.run(cmd, check=True, capture_output=True)
    data = json.load(open(js, encoding="utf-8"))
    img = Image.open(png).convert("RGBA")
    frames = []
    for fr in data["frames"]:
        r = fr["frame"]
        frames.append(img.crop((r["x"], r["y"], r["x"] + r["w"], r["y"] + r["h"])).copy())
    return frames, data


def bbox_of(frames, alpha_thr=0):
    x0 = y0 = 1 << 30
    x1 = y1 = -1
    for im in frames:
        a = np.array(im)[:, :, 3]
        ys, xs = np.where(a > alpha_thr)
        if len(xs) == 0:
            continue
        x0 = min(x0, int(xs.min()))
        y0 = min(y0, int(ys.min()))
        x1 = max(x1, int(xs.max()) + 1)
        y1 = max(y1, int(ys.max()) + 1)
    return x0, y0, x1, y1


def atlas_idle_frames(cid):
    aj = json.load(open(os.path.join(ATLAS_ROOT, cid, cid + ".json"), encoding="utf-8"))
    atlas = Image.open(os.path.join(ATLAS_ROOT, cid, cid + ".png")).convert("RGBA")
    tags = {}
    for t in aj["meta"].get("frameTags", []):
        tags[t["name"].strip().lower()] = t
    tag = tags.get("idle", aj["meta"]["frameTags"][0])
    out = []
    for fi in range(tag["from"], tag["to"] + 1):
        r = aj["frames"][fi]["frame"]
        out.append(atlas.crop((r["x"], r["y"], r["x"] + r["w"], r["y"] + r["h"])).copy())
    return out


def align_to_atlas(anim_img, atlas_imgs):
    """在 atlas 的 idle 帧里找与 anim 帧透明轮廓 IoU 最高的 (帧号, dx, dy)。"""
    a = np.array(anim_img)[:, :, 3] > 96
    h, w = a.shape
    best = (-1.0, 0, 0, 0)
    for ai, b_img in enumerate(atlas_imgs):
        b = np.array(b_img)[:, :, 3] > 96
        H, W = b.shape
        for dy in range(0, H - h + 1):
            for dx in range(0, W - w + 1):
                sub = b[dy:dy + h, dx:dx + w]
                inter = int(np.logical_and(a, sub).sum())
                union = int(np.logical_or(a, sub).sum())
                if union == 0:
                    continue
                iou = inter / union
                if iou > best[0]:
                    best = (iou, ai, dx, dy)
    return best


def main():
    os.makedirs(TMP, exist_ok=True)
    result = {}
    failed = []

    # A. 逐动画 layered → 对齐主图集
    for cid, spec in IDLE_LAYERED.items():
        src = os.path.join(RES_CHARS, spec["src"])
        if not os.path.exists(src):
            print("[MISS] %s 源缺失: %s" % (cid, src))
            failed.append(cid)
            continue
        full_frames, _ = run_aseprite(src, [], os.path.join(TMP, cid + "_full"))
        body_frames, _ = run_aseprite(src, spec["layers"], os.path.join(TMP, cid + "_body"))
        atlas_frames = atlas_idle_frames(cid)
        iou, ai, dx, dy = align_to_atlas(full_frames[0], atlas_frames)
        bx0, by0, bx1, by1 = bbox_of(body_frames)
        box = [bx0 + dx, by0 + dy, bx1 + dx, by1 + dy]
        result[cid] = {
            "x0": box[0], "y0": box[1], "x1": box[2], "y1": box[3],
            "canvas": [atlas_frames[0].width, atlas_frames[0].height],
            "method": "layers+align",
            "detail": "%s；对齐 offset=(%d,%d) 到图集 idle 帧 %d（IoU %.2f）" % (spec["drop"], dx, dy, ai, iou),
        }
        print("[A] %-24s box=%s h=%d  align=(%d,%d) IoU=%.2f" % (cid, box, box[3] - box[1], dx, dy, iou))

    # B. 主文件分层
    for cid, spec in MAIN_LAYERED.items():
        src = os.path.join(RES_CHARS, spec["src"])
        if not os.path.exists(src):
            print("[MISS] %s 源缺失: %s" % (cid, src))
            failed.append(cid)
            continue
        png_base = os.path.join(TMP, cid + "_main")
        cmd = [ASE, "-b"]
        for name in spec["layers"]:
            cmd += ["--layer", name]
        cmd += [
            "--all-layers", "--list-tags", "--sheet", png_base + ".png", "--data", png_base + ".json",
            "--format", "json-array", "--sheet-type", "rows", "--sheet-columns", "12",
            "--border-padding", "2", "--shape-padding", "2", src,
        ]
        subprocess.run(cmd, check=True, capture_output=True)
        data = json.load(open(png_base + ".json", encoding="utf-8"))
        img = Image.open(png_base + ".png").convert("RGBA")
        tags = {}
        for t in data["meta"].get("frameTags", []):
            tags[t["name"].strip().lower()] = t
        tag = tags.get("idle")
        if tag is None:
            print("[MISS] %s 没有 idle 标签" % cid)
            failed.append(cid)
            continue
        frames = []
        for fi in range(tag["from"], tag["to"] + 1):
            r = data["frames"][fi]["frame"]
            frames.append(img.crop((r["x"], r["y"], r["x"] + r["w"], r["y"] + r["h"])))
        bx0, by0, bx1, by1 = bbox_of(frames)
        r0 = data["frames"][0]["frame"]
        result[cid] = {
            "x0": bx0, "y0": by0, "x1": bx1, "y1": by1,
            "canvas": [r0["w"], r0["h"]],
            "method": "main-layered",
            "detail": "%s；取 idle 帧 %d..%d" % (spec["drop"], tag["from"], tag["to"]),
        }
        print("[B] %-24s box=%s h=%d" % (cid, [bx0, by0, bx1, by1], by1 - by0))

    # C. 手工
    for cid, spec in MANUAL.items():
        atlas_frames = atlas_idle_frames(cid)
        x0, y0, x1, y1 = spec["box"]
        result[cid] = {
            "x0": x0, "y0": y0, "x1": x1, "y1": y1,
            "canvas": [atlas_frames[0].width, atlas_frames[0].height],
            "method": "manual-flattened-idle",
            "detail": spec["detail"],
        }
        print("[C] %-24s box=%s h=%d (手工读数)" % (cid, spec["box"], y1 - y0))

    order = ["ethereal_wizard", "thorkell", "remi", "rin", "holy_berserker_knight", "winter_queen",
             "zara", "rem", "aura", "drami", "killren", "muriel"]
    boxes = {}
    for cid in order:
        if cid not in result:
            continue
        r = result[cid]
        cw, ch = r["canvas"]
        boxes[cid] = {
            "x0": r["x0"], "y0": r["y0"], "x1": r["x1"], "y1": r["y1"],
            "canvas": r["canvas"],
            "body_w": r["x1"] - r["x0"], "body_h": r["y1"] - r["y0"],
            "method": r["method"], "detail": r["detail"],
        }
        if not (0 <= r["x0"] < r["x1"] <= cw and 0 <= r["y0"] < r["y1"] <= ch):
            print("[BAD] %s 包围盒越出画布 %dx%d: %s" % (cid, cw, ch, r))
            failed.append(cid)

    doc = {
        "note": "角色本体包围盒（主图集 idle 帧画布像素，左上原点，右下开区间）：只算角色本身（头/身/手/腿，含帽子头发披风），"
                "剔除武器（杖/斧/剑/弓/镰刀/盾/箭袋/十字架）、特效与地面影子；身高校准（build_hero_visual.gd）按这份盒子的 body_h 归一。"
                "由 Tools/measure_hero_body.py 量测/汇总。",
        "boxes": boxes,
    }
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        json.dump(doc, f, ensure_ascii=False, indent=2)
    print("[HeroBody] 写入 %s，%d 位，失败 %d" % (OUT_JSON, len(boxes), len(failed)))
    if failed:
        sys.exit(1)


if __name__ == "__main__":
    main()
