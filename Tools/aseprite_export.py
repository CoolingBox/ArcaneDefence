# -*- coding: utf-8 -*-
"""ArcaneDefence · Aseprite 批量导出脚本

读 Tools/aseprite_manifest.json，对每个角色调用 Aseprite CLI，导出：
  Resources/Art/Characters/<kind>/<id>/<id>.png   精灵表（rows 网格，8 列，2px 边距与间隔）
  Resources/Art/Characters/<kind>/<id>/<id>.json  Aseprite json-array（帧矩形、帧时长、frameTags）

用法（在任意目录执行均可）：
  python Tools/aseprite_export.py            # 只导出缺失或源文件更新的角色
  python Tools/aseprite_export.py --force    # 全部重导
  python Tools/aseprite_export.py --only ethereal_wizard,thorkell
之后跑 Tools/build_spriteframes.gd 生成 SpriteFrames。
"""
import argparse
import json
import os
import subprocess
import sys

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.dirname(SCRIPT_DIR)
MANIFEST = os.path.join(SCRIPT_DIR, "aseprite_manifest.json")
SOURCE_ROOT = r"D:\Res\Characters"
OUT_ROOT = os.path.join(PROJECT_ROOT, "Resources", "Art", "Characters")


def load_manifest():
    with open(MANIFEST, encoding="utf-8") as f:
        return json.load(f)


def export_one(ase, entry, columns, force):
    cid = entry["id"]
    # 清单里带 source_override（工程内相对路径）时优先用它：用于源文件图层可见性需要修正的素材
    # （如紫 / 黄史莱姆源文件 reflection 倒影层是可见的，副本里把该层隐藏；原文件不动）
    if entry.get("source_override"):
        src = os.path.join(PROJECT_ROOT, entry["source_override"].replace("/", "\\"))
    else:
        src = os.path.join(SOURCE_ROOT, entry["source"].replace("/", "\\"))
    out_dir = os.path.join(OUT_ROOT, entry["kind"], cid)
    out_png = os.path.join(out_dir, cid + ".png")
    out_json = os.path.join(out_dir, cid + ".json")

    if not os.path.isfile(src):
        print("[FAIL] %s: 源文件不存在 %s" % (cid, src))
        return False

    if not force and os.path.isfile(out_png) and os.path.isfile(out_json):
        if os.path.getmtime(out_png) >= os.path.getmtime(src):
            print("[SKIP] %s: 已是最新" % cid)
            return True

    os.makedirs(out_dir, exist_ok=True)
    cmd = [
        ase, "-b", src,
        "--sheet", out_png,
        "--data", out_json,
        "--format", "json-array",
        "--list-tags",
        "--sheet-type", "rows",
        "--sheet-columns", str(columns),
        "--border-padding", "2",
        "--shape-padding", "2",
    ]
    # 清单里标记 all_layers 的角色：连隐藏图层一起导出（Aseprite 默认忽略隐藏图层）
    if entry.get("all_layers", False):
        cmd.append("--all-layers")
    # 清单里标记 ignore_layers 的角色：排除指定图层（如源文件里可见的 reflection 倒影层）
    for layer_name in entry.get("ignore_layers", []):
        cmd += ["--ignore-layer", layer_name]
    r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode != 0 or not os.path.isfile(out_png) or not os.path.isfile(out_json):
        print("[FAIL] %s: aseprite 退出码 %d %s" % (cid, r.returncode, (r.stderr or "").strip()[:160]))
        return False

    with open(out_json, encoding="utf-8") as f:
        data = json.load(f)
    data["meta"]["image"] = cid + ".png"
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)

    frames = data["frames"]
    tags = data["meta"].get("frameTags", [])
    print("[OK]   %s: %d 帧, %d 个标签, 表 %dx%d -> %s" % (
        cid, len(frames), len(tags),
        data["meta"]["size"]["w"], data["meta"]["size"]["h"],
        os.path.relpath(out_dir, PROJECT_ROOT)))
    if not tags:
        print("[WARN] %s: 没有任何动画标签，SpriteFrames 会为空" % cid)
    return True


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--force", action="store_true", help="忽略时间戳，全部重导")
    parser.add_argument("--only", default="", help="逗号分隔的角色 id")
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    args = parser.parse_args()

    manifest = load_manifest()
    ase = manifest.get("aseprite", "aseprite")
    if not os.path.isfile(ase):
        print("找不到 Aseprite: %s（检查 aseprite_manifest.json 的 aseprite 字段）" % ase)
        return 1

    only = [s.strip() for s in args.only.split(",") if s.strip()]
    total = 0
    failed = 0
    for entry in manifest["characters"]:
        if only and entry["id"] not in only:
            continue
        total += 1
        if not export_one(ase, entry, int(entry.get("columns", manifest.get("default_columns", 8))), args.force):
            failed += 1
    print("DONE: total=%d failed=%d" % (total, failed))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
