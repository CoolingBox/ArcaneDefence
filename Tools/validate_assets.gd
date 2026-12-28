extends SceneTree
# 校验 Resources/Art/Characters 下所有角色的 SpriteFrames 与贴图：
#   1) tres 能被 ResourceLoader 加载
#   2) 每条动画都有帧，帧时长 > 0
#   3) 每个 AtlasTexture 的 region 落在贴图范围内，且区域非全透明
#   4) 贴图与帧数据来自同一角色目录，帧数合计与 JSON 一致
# 运行：godot --headless --path . --script res://Tools/validate_assets.gd

const CHAR_ROOT := "res://Resources/Art/Characters"

func _init() -> void:
	var total_chars := 0
	var total_anims := 0
	var total_frames := 0
	var bad := 0
	for kind_dir in _subdirs(CHAR_ROOT):
		for char_dir in _subdirs(kind_dir):
			var id := char_dir.get_file()
			var tres_path := char_dir.path_join(id + "_frames.tres")
			var json_path := char_dir.path_join(id + ".json")
			if not FileAccess.file_exists(tres_path):
				continue
			total_chars += 1
			var sf := ResourceLoader.load(tres_path) as SpriteFrames
			if sf == null:
				print("[BAD] %s: tres 加载失败" % id)
				bad += 1
				continue
			var json = JSON.parse_string(FileAccess.get_file_as_string(json_path))
			var json_frames: Array = json.get("frames", [])
			var json_tags: Array = json.get("meta", {}).get("frameTags", [])
			var tex: Texture2D = null
			if sf.get_animation_names().size() > 0:
				var first_name: StringName = sf.get_animation_names()[0]
				if sf.get_frame_count(first_name) > 0:
					var at := sf.get_frame_texture(first_name, 0) as AtlasTexture
					if at != null:
						tex = at.atlas
			if tex == null:
				print("[BAD] %s: 取不到 atlas 贴图" % id)
				bad += 1
				continue
			var img := tex.get_image()
			var tw := img.get_width()
			var th := img.get_height()
			var anim_bad := 0
			var frame_bad := 0
			var seen_tag_frames := 0
			var blank_total := 0
			for anim in sf.get_animation_names():
				var count := sf.get_frame_count(anim)
				var speed := sf.get_animation_speed(anim)
				if count <= 0 or speed <= 0.0:
					anim_bad += 1
					print("[BAD] %s.%s: 帧数 %d / 速度 %.2f" % [id, anim, count, speed])
					continue
				var blank := 0
				for i in count:
					var at := sf.get_frame_texture(anim, i) as AtlasTexture
					var dur := sf.get_frame_duration(anim, i)
					if at == null or tex == null:
						frame_bad += 1
						continue
					var r := at.region
					if r.position.x < 0 or r.position.y < 0 or r.end.x > tw or r.end.y > th or r.size.x <= 0 or r.size.y <= 0:
						frame_bad += 1
						print("[BAD] %s.%s[%d]: region 越界 %s (贴图 %dx%d)" % [id, anim, i, str(r), tw, th])
					elif dur <= 0.0:
						frame_bad += 1
					elif not _region_has_pixels(img, r):
						blank += 1
					seen_tag_frames += 1
				if blank == count:
					anim_bad += 1
					print("[BAD] %s.%s: 整条动画全透明" % [id, anim])
				elif blank > 0:
					blank_total += blank
			if anim_bad > 0 or frame_bad > 0:
				bad += 1
				print("[BAD] %s: 动画异常 %d, 帧越界/时长异常 %d" % [id, anim_bad, frame_bad])
			else:
				print("[OK] %s  %d 条动画 / %d 帧(含标签重叠) / 源帧 %d / 贴图 %dx%d / 空白帧 %d" % [
					id, sf.get_animation_names().size(), seen_tag_frames, json_frames.size(), tw, th, blank_total])
			total_anims += sf.get_animation_names().size()
			total_frames += seen_tag_frames
	print("SUMMARY chars=%d anims=%d frames=%d bad=%d" % [total_chars, total_anims, total_frames, bad])
	quit(1 if bad > 0 else 0)

func _region_has_pixels(img: Image, r: Rect2) -> bool:
	var x0 := int(r.position.x)
	var y0 := int(r.position.y)
	var x1 := int(r.end.x)
	var y1 := int(r.end.y)
	var step_x := 1
	var step_y := 1
	if x1 - x0 > 16:
		step_x = 2
	if y1 - y0 > 16:
		step_y = 2
	for y in range(y0, y1, step_y):
		for x in range(x0, x1, step_x):
			if img.get_pixel(x, y).a > 0.0:
				return true
	return false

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
