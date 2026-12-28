extends SceneTree
# 把 Aseprite 导出的 PNG + JSON 编译成 Godot 的 SpriteFrames 资源。
#
# 输入（每个角色一个目录）：
#   res://Resources/Art/Characters/<kind>/<id>/<id>.png   —— 精灵表
#   res://Resources/Art/Characters/<kind>/<id>/<id>.json  —— Aseprite json-array，带 frameTags 与逐帧 duration(ms)
# 输出：
#   res://Resources/Art/Characters/<kind>/<id>/<id>_frames.tres
#
# 动画命名规则：标签名小写、去掉前导下划线、空格换成下划线。
# 播放速度换算：取该标签内最短帧时长作基准，speed = 1000 / 基准(ms) × SPEED_SCALE，每帧 duration 为相对倍率，
# 保证 Aseprite 里每一帧的原始时长不被抹平。名字带 death / hurt 的动画默认不循环。
# SPEED_SCALE：全局动画节奏（0.6 = 比 Aseprite 里的原始时长慢到 60%）。素材里大量帧按 Aseprite 默认 100ms
# 记时，直接按 10fps 播待机/行走显得抽动过快，所以统一放缓；攻击/技能想保原速时改这里或加按标签的倍率。

const CHAR_ROOT := "res://Resources/Art/Characters"
# 全局节奏倍率：speed 乘它（<1 变慢）。待机 100ms/帧 → 166.7ms/帧（6fps，4 帧待机循环 0.67 秒）
const SPEED_SCALE := 0.6

func _init() -> void:
	var built := 0
	var failed := 0
	for kind_dir in _subdirs(CHAR_ROOT):
		for char_dir in _subdirs(kind_dir):
			var id := char_dir.get_file()
			var json_path := char_dir.path_join(id + ".json")
			if not FileAccess.file_exists(json_path):
				continue
			if _build_one(char_dir, json_path):
				built += 1
			else:
				failed += 1
	print("[SpriteFrames] built=%d failed=%d" % [built, failed])
	quit(1 if failed > 0 else 0)

func _subdirs(dir_path: String) -> Array[String]:
	var out: Array[String] = []
	var d := DirAccess.open(dir_path)
	if d == null:
		return out
	d.list_dir_begin()
	var name := d.get_next()
	while name != "":
		if d.current_is_dir() and not name.begins_with("."):
			out.append(dir_path.path_join(name))
		name = d.get_next()
	d.list_dir_end()
	out.sort()
	return out

func _clean_tag(raw: String) -> String:
	var name := raw.strip_edges().to_lower().replace(" ", "_")
	while name.begins_with("_"):
		name = name.substr(1)
	if name == "":
		name = "anim"
	return name

func _build_one(char_dir: String, json_path: String) -> bool:
	var id := char_dir.get_file()
	var text := FileAccess.get_file_as_string(json_path)
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		push_error("[SpriteFrames] JSON 解析失败: " + json_path)
		return false
	var frames: Array = parsed.get("frames", [])
	var meta: Dictionary = parsed.get("meta", {})
	var tags: Array = meta.get("frameTags", [])
	if frames.is_empty() or tags.is_empty():
		push_error("[SpriteFrames] 缺少 frames 或 frameTags: " + json_path)
		return false

	var png_path := char_dir.path_join(id + ".png")
	var tex := ResourceLoader.load(png_path) as Texture2D
	if tex == null:
		push_error("[SpriteFrames] 贴图未导入或不存在: " + png_path)
		return false

	var sf := SpriteFrames.new()
	if sf.has_animation(&"default"):
		sf.remove_animation(&"default")

	var used_names := {}
	for tag in tags:
		var anim_name := _clean_tag(String(tag.get("name", "")))
		if used_names.has(anim_name):
			var n: int = used_names[anim_name]
			used_names[anim_name] = n + 1
			anim_name = "%s_%d" % [anim_name, n + 1]
		else:
			used_names[anim_name] = 1

		var from_i := int(tag.get("from", 0))
		var to_i := int(tag.get("to", from_i))
		if from_i < 0 or to_i >= frames.size() or to_i < from_i:
			push_warning("[SpriteFrames] 标签越界，跳过 %s.%s" % [id, anim_name])
			continue

		var order: Array[int] = []
		for i in range(from_i, to_i + 1):
			order.append(i)
		var direction := String(tag.get("direction", "forward"))
		if direction == "reverse":
			order.reverse()
		elif direction == "pingpong" and order.size() > 2:
			for i in range(order.size() - 2, 0, -1):
				order.append(order[i])

		var base_ms := INF
		for i in order:
			base_ms = minf(base_ms, float(frames[i].get("duration", 100)))
		if base_ms <= 0.0:
			base_ms = 100.0
		var speed := snappedf(1000.0 / base_ms * SPEED_SCALE, 0.01)

		var loop := true
		if anim_name.find("death") >= 0 or anim_name.find("hurt") >= 0:
			loop = false

		sf.add_animation(anim_name)
		sf.set_animation_speed(anim_name, speed)
		sf.set_animation_loop(anim_name, loop)

		for i in order:
			var f: Dictionary = frames[i].get("frame", {})
			var at := AtlasTexture.new()
			at.atlas = tex
			at.region = Rect2(float(f.get("x", 0)), float(f.get("y", 0)), float(f.get("w", 0)), float(f.get("h", 0)))
			var dur := snappedf(float(frames[i].get("duration", 100)) / base_ms, 0.001)
			sf.add_frame(anim_name, at, dur)

	var out_path := char_dir.path_join(id + "_frames.tres")
	var err := ResourceSaver.save(sf, out_path)
	if err != OK:
		push_error("[SpriteFrames] 保存失败(%d): %s" % [err, out_path])
		return false
	print("[SpriteFrames] %s -> %s (%d 条动画)" % [id, out_path, sf.get_animation_names().size()])
	return true
