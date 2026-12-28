extends SceneTree
# 英雄体型统一（按「角色本体」校准）：读 Tools/hero_body_boxes.json 的身体包围盒
# （由 Tools/measure_hero_body.py 量出：剔除法杖/斧/剑/弓/镰刀/盾/箭袋/特效/地面影子），
# 按统一目标身高算显示缩放、脚底偏移与水平中心偏移。
# 输出：res://Resources/Art/Characters/hero_visual.json
# 运行：godot --headless --path . --script res://Tools/build_hero_visual.gd [-- --target=28]
# 说明：目标身高默认 28 逻辑像素（基准）；战斗里再乘 BattleTuning.WorldScale 放大显示，选人卡乘 HeroSelectPanel.BodyScale。

const BOX_JSON := "res://Tools/hero_body_boxes.json"
const HERO_ROOT := "res://Resources/Art/Characters/hero"
const OUT_JSON := "res://Resources/Art/Characters/hero_visual.json"
const DEFAULT_TARGET := 28.0

func _init() -> void:
	var target := DEFAULT_TARGET
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--target="):
			target = float(arg.trim_prefix("--target="))
	if target <= 0.0:
		push_error("[HeroVisual] target 必须大于 0")
		quit(1)
		return
	if not FileAccess.file_exists(BOX_JSON):
		push_error("[HeroVisual] 缺 " + BOX_JSON + "（先跑 python Tools/measure_hero_body.py）")
		quit(1)
		return
	var box_doc = JSON.parse_string(FileAccess.get_file_as_string(BOX_JSON))
	if typeof(box_doc) != TYPE_DICTIONARY or typeof(box_doc.get("boxes")) != TYPE_DICTIONARY:
		push_error("[HeroVisual] hero_body_boxes.json 解析失败")
		quit(1)
		return
	var boxes: Dictionary = box_doc["boxes"]

	var heroes := {}
	var failed := 0
	var ids: Array = boxes.keys()
	ids.sort()
	for id in ids:
		var info = _build(id, boxes[id], target)
		if info == null:
			failed += 1
			continue
		heroes[id] = info
		print("[HeroVisual] %-24s 本体高 %2dpx -> scale %.3f, 脚底偏移 %.1f, 中心偏移 %.1f" % [
			id, info["body_px"], info["display_scale"], info["foot_offset_y"], info["center_offset_x"]])

	var doc := {
		"target_body_px": target,
		"note": "display_scale 乘到 AnimatedSprite2D.scale（centered=true 时）；foot_offset_y / center_offset_x 是脚底与身体水平中心相对画布中心的偏移（已乘缩放）：节点 y = 地面y - foot_offset_y，节点 x = 目标中心x - center_offset_x（FlipH 朝右时取加号）。放大显示时两个偏移与 scale 一起乘额外倍数。身体高度按 Tools/hero_body_boxes.json（只算角色本体，剔除武器/特效/影子）。",
		"heroes": heroes,
	}
	var f := FileAccess.open(OUT_JSON, FileAccess.WRITE)
	if f == null:
		push_error("[HeroVisual] 写文件失败 " + OUT_JSON)
		quit(1)
		return
	f.store_string(JSON.stringify(doc, "  ", false))
	f.close()
	print("[HeroVisual] 写入 %s，成功 %d，失败 %d" % [OUT_JSON, heroes.size(), failed])
	quit(1 if failed > 0 else 0)

func _build(id: String, box: Dictionary, target: float):
	# 图集 idle 标签与帧（只为了记 idle_tag / idle_frames 给 UI 用）
	var json_path := HERO_ROOT.path_join(id).path_join(id + ".json")
	if not FileAccess.file_exists(json_path):
		push_warning("[HeroVisual] 缺少素材 json: " + id)
		return null
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(json_path))
	if typeof(parsed) != TYPE_DICTIONARY:
		push_warning("[HeroVisual] JSON 解析失败: " + id)
		return null
	var tags: Array = parsed.get("meta", {}).get("frameTags", [])
	if tags.is_empty():
		push_warning("[HeroVisual] 没有标签: " + id)
		return null
	var pick: Dictionary = tags[0]
	for t in tags:
		var nm := String(t.get("name", "")).strip_edges().to_lower()
		while nm.begins_with("_"):
			nm = nm.substr(1)
		if nm == "idle":
			pick = t
			break

	var x0 := int(box.get("x0", 0))
	var y0 := int(box.get("y0", 0))
	var x1 := int(box.get("x1", 0))
	var y1 := int(box.get("y1", 0))
	var canvas: Array = box.get("canvas", [112, 112])
	var canvas_w := int(canvas[0])
	var canvas_h := int(canvas[1])
	var body_h := y1 - y0
	var body_w := x1 - x0
	if body_h <= 0 or canvas_w <= 0 or canvas_h <= 0:
		push_warning("[HeroVisual] %s 身体盒无效 %s" % [id, str(box)])
		return null

	var scale := snappedf(target / float(body_h), 0.001)
	var foot_offset := snappedf((float(y1) - float(canvas_h) * 0.5) * scale, 0.1)
	var body_top := snappedf((float(y0) - float(canvas_h) * 0.5) * scale, 0.1)
	# 身体水平中心相对画布中心的偏移（已乘缩放）：节点 x = 目标中心x - center_offset_x（未翻转时）
	var center_offset := snappedf(((float(x0) + float(x1)) * 0.5 - float(canvas_w) * 0.5) * scale, 0.1)
	return {
		"display_scale": scale,
		"body_px": body_h,
		"body_w_px": body_w,
		"canvas": [canvas_w, canvas_h],
		"foot_offset_y": foot_offset,
		"body_top_offset_y": body_top,
		"center_offset_x": center_offset,
		"body_bbox": [x0, y0, x1, y1],
		"idle_tag": String(pick.get("name", "")),
		"idle_frames": [int(pick.get("from", 0)), int(pick.get("to", int(pick.get("from", 0))))],
	}
