extends SceneTree
# 把 Resources/Theme/<id>/ 下的切图装配成 Godot 主题：Resources/Theme/<id>.tres。
# 统一变体清单（所有主题齐备，切换主题不丢样式）：
#   面板：Panel / PanelContainer / ToolbarPanel / HeaderBanner / HudPanel / CardPanel / SelectionFrame
#   按钮：Button / PrimaryButton / DangerButton / CardButton（normal/hover/pressed/disabled/focus 五态齐全）
#   文字：Label / TitleLabel / HeaderLabel / AccentLabel / MutedLabel / DangerLabel
#   其他：HSlider（像素轨道 + 像素菱形抓钮图标）/ ProgressBar（九宫格底槽 + 血条填充）
# pixel_grid.tres 为用户提供的现成主题：保留其原有贴图/字体，仅补齐缺失的变体后原地保存。
# 运行：godot --headless --path . --script res://Tools/build_theme_resources.gd

const OUT := "res://Resources/Theme/"

func _init() -> void:
	var ok := 0
	var bad := 0
	if _build("arcane", {
		"panel_margin": 16, "panel_margin_tb": 16, "full_buttons": true,
		"normal_mod": Color(1, 1, 1), "hover_mod": Color(1, 1, 1), "pressed_mod": Color(1, 1, 1),
		"panel_mod": Color(1, 1, 1),
		"text": Color("f2f4fc"), "btn_text": Color("eef2ff"), "btn_text_hover": Color("ffffff"),
		"hint": Color("9aa8ce"), "sub": Color("bcc8e8"), "title": Color("f2d084"), "accent": Color("7fd8ff"),
		"danger": Color("ff6e7e"), "primary_text": Color("fff1cc"), "danger_text": Color("ffdbe0"),
		"bar_fill": "bar_hp.png", "slider_fill": Color("7fd8ff"),
	}):
		ok += 1
	else:
		bad += 1
	if _build("magic", {
		"panel_margin": 22, "panel_margin_tb": 22, "full_buttons": true,
		"btn_margin": [8, 8, 8, 8], "btn_pad_top": 3, "btn_pad_bot": 3,
		"card_margin": 10, "card_margin_tb": 10, "card_use_panel": false, "label_outline": 1,
		"normal_mod": Color(1, 1, 1), "hover_mod": Color(1, 1, 1), "pressed_mod": Color(1, 1, 1),
		"panel_mod": Color(1, 1, 1),
		"text": Color("fff6ff"), "btn_text": Color("fbf2ff"), "btn_text_hover": Color("ffffff"),
		"hint": Color("efd8ff"), "sub": Color("f2e4ff"), "title": Color("ffd86b"), "accent": Color("8fe8ff"),
		"danger": Color("ff7c92"), "primary_text": Color("fff3d4"), "danger_text": Color("fff0f2"),
		"bar_fill": "bar_hp.png", "slider_fill": Color("b98ee8"),
	}):
		ok += 1
	else:
		bad += 1
	if _build("fantasy", {
		"panel_margin": 14, "panel_margin_tb": 14, "full_buttons": false,
		"btn_margin": [26, 20, 26, 20], "btn_pad_top": 1, "btn_pad_bot": 6,
		"normal_mod": Color(0.96, 0.96, 0.96), "hover_mod": Color(1, 0.98, 0.90), "pressed_mod": Color(0.80, 0.74, 0.66),
		"panel_mod": Color(0.94, 0.94, 0.94),
		"text": Color("fff2dc"), "btn_text": Color("2a1607"), "btn_text_hover": Color("180b02"),
		"hint": Color("d8c4a0"), "sub": Color("f0dfc2"), "title": Color("f5cf78"), "accent": Color("8fd8ff"),
		"danger": Color("ff7c70"), "primary_text": Color("ffe292"), "danger_text": Color("ffd6cf"),
		"bar_fill": "bar_hp.png", "slider_fill": Color("e8bc52"),
	}):
		ok += 1
	else:
		bad += 1
	if _build("medieval", {
		"panel_margin": 24, "panel_margin_tb": 22, "full_buttons": false,
		"btn_margin": [20, 14, 20, 14],
		"normal_mod": Color(1, 1, 1), "hover_mod": Color(1, 0.95, 0.80), "pressed_mod": Color(0.78, 0.70, 0.60),
		"panel_mod": Color(0.40, 0.29, 0.21),
		"text": Color("fff5e2"), "btn_text": Color("341a06"), "btn_text_hover": Color("200f02"),
		"hint": Color("f3e2c2"), "sub": Color("ffeacb"), "title": Color("ffe08a"), "accent": Color("9ae4ff"),
		"danger": Color("ff8a76"), "primary_text": Color("fff0c8"), "danger_text": Color("ffe0d8"),
		"bar_fill": "bar_hp.png", "slider_fill": Color("c8641e"),
	}):
		ok += 1
	else:
		bad += 1
	if _patch_pixel_grid():
		ok += 1
	else:
		bad += 1
	print("[Theme] built=%d failed=%d" % [ok, bad])
	quit(1 if bad > 0 else 0)


func _build(id: String, cfg: Dictionary) -> bool:
	var base := OUT + id + "/"
	var panel_tex := ResourceLoader.load(base + "panel.png") as Texture2D
	var card_tex := ResourceLoader.load(base + "card.png") as Texture2D
	var card_gold_tex := ResourceLoader.load(base + "card_gold.png") as Texture2D
	var btn_tex := ResourceLoader.load(base + "btn.png") as Texture2D
	var alt_tex := btn_tex
	var pressed_tex := btn_tex
	if bool(cfg.get("full_buttons", false)):
		alt_tex = ResourceLoader.load(base + "btn_alt.png") as Texture2D
		pressed_tex = ResourceLoader.load(base + "btn_pressed.png") as Texture2D
	elif ResourceLoader.exists(base + "btn_pressed.png"):
		pressed_tex = ResourceLoader.load(base + "btn_pressed.png") as Texture2D
	var primary_tex := ResourceLoader.load(base + "btn_primary.png") as Texture2D
	var primary_alt_tex := ResourceLoader.load(base + "btn_primary_alt.png") as Texture2D
	var primary_pressed_tex := ResourceLoader.load(base + "btn_primary_pressed.png") as Texture2D
	var danger_tex := ResourceLoader.load(base + "btn_danger.png") as Texture2D
	var danger_alt_tex := ResourceLoader.load(base + "btn_danger_alt.png") as Texture2D
	var bar_bg_tex := ResourceLoader.load(base + "bar_bg.png") as Texture2D
	var bar_fill_tex := ResourceLoader.load(base + String(cfg["bar_fill"])) as Texture2D
	var grabber_tex := ResourceLoader.load(base + "slider_grabber.png") as Texture2D
	var sel_tex := ResourceLoader.load(base + "selection.png") as Texture2D
	if panel_tex == null or card_tex == null or btn_tex == null or primary_tex == null:
		push_error("[Theme] %s 切图缺失" % id)
		return false

	var t := Theme.new()
	t.default_font_size = 24

	# ---- 面板层级：主窗口 Panel / 工具牌 ToolbarPanel / 标题横幅 HeaderBanner / 小牌匾 HudPanel / 卡片 CardPanel ----
	var pm := int(cfg["panel_margin"])
	var pmt := int(cfg["panel_margin_tb"])
	var panel_mod: Color = cfg.get("panel_mod", Color(1, 1, 1))
	var panel_sb := _tex_sb(panel_tex, pm, pmt, pm, pmt, 18, 12, panel_mod)
	t.set_stylebox("panel", "Panel", panel_sb)
	t.set_stylebox("panel", "PanelContainer", panel_sb)

	var cm := int(cfg.get("card_margin", 10))
	var cmt := int(cfg.get("card_margin_tb", cm))
	var cm_l := cm
	var cm_r := cm

	t.set_type_variation("ToolbarPanel", "PanelContainer")
	var bar_sb := _tex_sb(card_tex, cm_l, cmt, cm_r, cmt, 10, 3, Color(1, 1, 1, 0.98))
	t.set_stylebox("panel", "ToolbarPanel", bar_sb)

	t.set_type_variation("HeaderBanner", "Panel")
	t.set_stylebox("panel", "HeaderBanner", _tex_sb(panel_tex, pm, pmt, pm, pmt, 16, 4, panel_mod))

	t.set_type_variation("HudPanel", "Panel")
	t.set_stylebox("panel", "HudPanel", _tex_sb(card_tex, cm_l, cmt, cm_r, cmt, 12, 6, Color(1, 1, 1)))

	t.set_type_variation("CardPanel", "Panel")
	t.set_stylebox("panel", "CardPanel", _tex_sb(card_tex, cm_l, cmt, cm_r, cmt, 12, 8, Color(1, 1, 1)))

	t.set_type_variation("SelectionFrame", "Panel")
	var sel_sb := _tex_sb(sel_tex, 14, 14, 14, 14, 0, 0, Color(1, 1, 1))
	sel_sb.draw_center = false
	sel_sb.expand_margin_left = 2
	sel_sb.expand_margin_right = 2
	sel_sb.expand_margin_top = 2
	sel_sb.expand_margin_bottom = 2
	t.set_stylebox("panel", "SelectionFrame", sel_sb)

	# ---- 按钮四态 + 聚焦框 ----
	var bm: Array = cfg.get("btn_margin", [8, 7, 8, 7])
	var bpt := int(cfg.get("btn_pad_top", 3))
	var bpb := int(cfg.get("btn_pad_bot", 3))
	t.set_stylebox("normal", "Button", _tex_sb_v(btn_tex, bm[0], bm[1], bm[2], bm[3], 12, bpt, 12, bpb, cfg["normal_mod"]))
	t.set_stylebox("hover", "Button", _tex_sb_v(alt_tex, bm[0], bm[1], bm[2], bm[3], 12, bpt, 12, bpb, cfg["hover_mod"]))
	t.set_stylebox("pressed", "Button", _tex_sb_v(pressed_tex, bm[0], bm[1], bm[2], bm[3], 12, bpt, 12, bpb, cfg["pressed_mod"]))
	t.set_stylebox("disabled", "Button", _tex_sb_v(btn_tex, bm[0], bm[1], bm[2], bm[3], 12, bpt, 12, bpb, Color(0.46, 0.48, 0.56, 0.85)))
	var focus_sb := _tex_sb(sel_tex, 14, 14, 14, 14, 0, 0, Color(1, 1, 1))
	focus_sb.draw_center = false
	focus_sb.expand_margin_left = 3
	focus_sb.expand_margin_right = 3
	focus_sb.expand_margin_top = 3
	focus_sb.expand_margin_bottom = 3
	t.set_stylebox("focus", "Button", focus_sb)

	var btn_text: Color = cfg["btn_text"]
	var btn_hover_c: Color = cfg["btn_text_hover"]
	t.set_color("font_color", "Button", btn_text)
	t.set_color("font_hover_color", "Button", btn_hover_c)
	t.set_color("font_focus_color", "Button", btn_hover_c)
	t.set_color("font_pressed_color", "Button", btn_text)
	t.set_color("font_hover_pressed_color", "Button", btn_hover_c)
	t.set_color("font_disabled_color", "Button", Color(0.68, 0.68, 0.72))
	t.set_constant("h_separation", "Button", 8)
	t.set_constant("outline_size", "Button", 0)

	# 主按钮：独立皇家紫 / 深金框底板 + 亮金文字，与普通按钮明确拉开层级
	t.set_type_variation("PrimaryButton", "Button")
	t.set_stylebox("normal", "PrimaryButton", _tex_sb(primary_tex, 9, 8, 9, 8, 12, 3, Color(1, 1, 1)))
	t.set_stylebox("hover", "PrimaryButton", _tex_sb(primary_alt_tex, 9, 8, 9, 8, 12, 3, Color(1, 1, 1)))
	t.set_stylebox("pressed", "PrimaryButton", _tex_sb(primary_pressed_tex, 9, 8, 9, 8, 12, 3, Color(1, 1, 1)))
	t.set_stylebox("disabled", "PrimaryButton", _tex_sb(primary_tex, 9, 8, 9, 8, 12, 3, Color(0.52, 0.52, 0.58, 0.85)))
	t.set_color("font_color", "PrimaryButton", cfg["primary_text"])
	t.set_color("font_hover_color", "PrimaryButton", Color("fff9e8"))
	t.set_color("font_focus_color", "PrimaryButton", Color("fff9e8"))
	t.set_color("font_pressed_color", "PrimaryButton", cfg["primary_text"])
	t.set_color("font_hover_pressed_color", "PrimaryButton", Color("fff9e8"))
	t.set_color("font_disabled_color", "PrimaryButton", Color(0.72, 0.68, 0.62))

	# 危险按钮（退出 / 洗点等）
	t.set_type_variation("DangerButton", "Button")
	t.set_stylebox("normal", "DangerButton", _tex_sb(danger_tex, 9, 8, 9, 8, 12, 3, Color(1, 1, 1)))
	t.set_stylebox("hover", "DangerButton", _tex_sb(danger_alt_tex, 9, 8, 9, 8, 12, 3, Color(1, 1, 1)))
	t.set_stylebox("pressed", "DangerButton", _tex_sb(danger_tex, 9, 8, 9, 8, 12, 3, Color(0.78, 0.78, 0.82)))
	t.set_color("font_color", "DangerButton", cfg["danger_text"])
	t.set_color("font_hover_color", "DangerButton", Color("ffffff"))
	t.set_color("font_focus_color", "DangerButton", Color("ffffff"))
	t.set_color("font_pressed_color", "DangerButton", cfg["danger_text"])

	# 卡片按钮：深底卡片，悬停换金框卡片，聚焦套外扩战术角标
	t.set_type_variation("CardButton", "Button")
	t.set_stylebox("normal", "CardButton", _tex_sb(card_tex, cm_l, cmt, cm_r, cmt, 12, 6, Color(1, 1, 1)))
	t.set_stylebox("hover", "CardButton", _tex_sb(card_gold_tex, cm_l, cmt, cm_r, cmt, 12, 6, Color(1, 1, 1)))
	t.set_stylebox("pressed", "CardButton", _tex_sb(card_gold_tex, cm_l, cmt, cm_r, cmt, 12, 6, Color(0.86, 0.88, 0.94)))
	t.set_stylebox("disabled", "CardButton", _tex_sb(card_tex, cm_l, cmt, cm_r, cmt, 12, 6, Color(0.62, 0.64, 0.70)))
	t.set_color("font_color", "CardButton", cfg["text"])
	t.set_color("font_hover_color", "CardButton", cfg["text"])

	# ---- 文字变体（全部关闭描边，保证像素字锐利） ----
	t.set_color("font_color", "Label", cfg["text"])
	var label_outline := int(cfg.get("label_outline", 0))
	t.set_constant("outline_size", "Label", label_outline)
	t.set_color("font_outline_color", "Label", Color(0.07, 0.02, 0.09))
	t.set_color("font_outline_color", "Button", Color(0.08, 0.02, 0.10))
	t.set_type_variation("TitleLabel", "Label")
	t.set_color("font_color", "TitleLabel", cfg["title"])
	t.set_type_variation("HeaderLabel", "Label")
	t.set_color("font_color", "HeaderLabel", cfg["title"])
	t.set_type_variation("AccentLabel", "Label")
	t.set_color("font_color", "AccentLabel", cfg["accent"])
	t.set_type_variation("MutedLabel", "Label")
	t.set_color("font_color", "MutedLabel", cfg["hint"])
	t.set_type_variation("DangerLabel", "Label")
	t.set_color("font_color", "DangerLabel", cfg["danger"])

	# ---- HSlider：九宫格像素底槽 + 像素填充条 + 菱形抓钮图标（全贴图，避免 StyleBoxFlat 线性色偏差） ----
	var bar_bg_tex2 := ResourceLoader.load(base + "bar_bg.png") as Texture2D
	var slider_fill_tex := ResourceLoader.load(base + "bar_arcane.png") as Texture2D
	var track_sb := _tex_sb(bar_bg_tex2, 4, 4, 4, 4, 2, 3, Color(1, 1, 1))
	var fill_sb := _tex_sb(slider_fill_tex, 4, 4, 4, 4, 0, 3, Color(1, 1, 1))
	t.set_stylebox("slider", "HSlider", track_sb)
	t.set_stylebox("grabber_area", "HSlider", fill_sb)
	t.set_stylebox("grabber_area_highlight", "HSlider", fill_sb)
	t.set_icon("grabber", "HSlider", grabber_tex)
	t.set_icon("grabber_highlight", "HSlider", grabber_tex)
	t.set_icon("grabber_disabled", "HSlider", grabber_tex)

	# ---- ProgressBar：底槽 + 血条填充 ----
	t.set_stylebox("background", "ProgressBar", _tex_sb(bar_bg_tex, 4, 4, 4, 4, 2, 2, Color(1, 1, 1)))
	t.set_stylebox("fill", "ProgressBar", _tex_sb(bar_fill_tex, 4, 4, 4, 4, 0, 0, Color(1, 1, 1)))
	t.set_color("font_color", "ProgressBar", Color(1, 1, 1))

	var out_path := OUT + id + ".tres"
	var err := ResourceSaver.save(t, out_path)
	if err != OK:
		push_error("[Theme] 保存失败(%d): %s" % [err, out_path])
		return false
	print("[Theme] %s -> %s" % [id, out_path])
	return true


func _patch_pixel_grid() -> bool:
	# 用户提供的 pixel_grid.tres 原地补齐变体，不覆盖原有 StyleBoxFlat 与内嵌字体
	var path := OUT + "pixel_grid.tres"
	var t := ResourceLoader.load(path) as Theme
	if t == null:
		push_error("[Theme] pixel_grid.tres 加载失败")
		return false
	var accent := Color(1, 0.824, 0.29)
	if t.has_color("font_color", "AccentLabel"):
		accent = t.get_color("font_color", "AccentLabel")

	var card_sb := StyleBoxFlat.new()
	card_sb.bg_color = Color(0.0627, 0.0706, 0.0863)
	card_sb.border_color = Color(0.1137, 0.1569, 0.2353)
	card_sb.set_border_width_all(2)
	card_sb.set_content_margin_all(10)
	t.set_type_variation("CardPanel", "Panel")
	t.set_stylebox("panel", "CardPanel", card_sb)

	var card_hsb := card_sb.duplicate() as StyleBoxFlat
	card_hsb.border_color = accent
	card_hsb.bg_color = Color(0.0706, 0.0784, 0.102)
	t.set_type_variation("CardButton", "Button")
	t.set_stylebox("normal", "CardButton", card_sb)
	t.set_stylebox("hover", "CardButton", card_hsb)
	t.set_stylebox("pressed", "CardButton", card_hsb)

	var danger_sb := card_sb.duplicate() as StyleBoxFlat
	danger_sb.bg_color = Color(0.1255, 0.0549, 0.0627)
	danger_sb.border_color = Color(0.5176, 0.0902, 0.1137)
	t.set_type_variation("DangerButton", "Button")
	t.set_stylebox("normal", "DangerButton", danger_sb)
	t.set_stylebox("hover", "DangerButton", card_hsb)
	t.set_color("font_color", "DangerButton", Color(1, 0.88, 0.9))

	t.set_type_variation("HeaderBanner", "Panel")
	t.set_stylebox("panel", "HeaderBanner", card_sb)
	t.set_type_variation("HudPanel", "Panel")
	t.set_stylebox("panel", "HudPanel", card_sb)
	if t.get_type_variation_base("ToolbarPanel") == "":
		t.set_type_variation("ToolbarPanel", "PanelContainer")
		t.set_stylebox("panel", "ToolbarPanel", card_sb)
	if t.get_type_variation_base("HeaderLabel") == "":
		t.set_type_variation("HeaderLabel", "Label")
		t.set_color("font_color", "HeaderLabel", accent)
	if t.get_type_variation_base("DangerLabel") == "":
		t.set_type_variation("DangerLabel", "Label")
		t.set_color("font_color", "DangerLabel", Color(1, 0.37, 0.53))

	var track := StyleBoxFlat.new()
	track.bg_color = Color(0.08, 0.11, 0.15)
	track.content_margin_top = 4
	track.content_margin_bottom = 4
	var fill := StyleBoxFlat.new()
	fill.bg_color = accent
	fill.content_margin_top = 4
	fill.content_margin_bottom = 4
	t.set_stylebox("slider", "HSlider", track)
	t.set_stylebox("grabber_area", "HSlider", fill)
	t.set_stylebox("grabber_area_highlight", "HSlider", fill)

	var bar_bg := StyleBoxFlat.new()
	bar_bg.bg_color = Color(0.08, 0.11, 0.15)
	bar_bg.set_border_width_all(1)
	bar_bg.border_color = Color(0.3, 0.38, 0.46)
	var bar_fill := StyleBoxFlat.new()
	bar_fill.bg_color = Color(0.88, 0.25, 0.3)
	t.set_stylebox("background", "ProgressBar", bar_bg)
	t.set_stylebox("fill", "ProgressBar", bar_fill)

	var err := ResourceSaver.save(t, path)
	if err != OK:
		push_error("[Theme] pixel_grid.tres 保存失败(%d)" % err)
		return false
	print("[Theme] pixel_grid.tres 补齐变体完成")
	return true


func _tex_sb(tex: Texture2D, ml: int, mt: int, mr: int, mb: int, px: int, py: int, mod: Color = Color(1, 1, 1)) -> StyleBoxTexture:
	var sb := StyleBoxTexture.new()
	sb.texture = tex
	sb.texture_margin_left = ml
	sb.texture_margin_top = mt
	sb.texture_margin_right = mr
	sb.texture_margin_bottom = mb
	sb.content_margin_left = px
	sb.content_margin_right = px
	sb.content_margin_top = py
	sb.content_margin_bottom = py
	sb.modulate_color = mod
	if tex == null or tex.get_path().ends_with("selection.png"):
		sb.draw_center = false
	return sb


func _tex_sb_v(tex: Texture2D, ml: int, mt: int, mr: int, mb: int, pl: int, pt: int, pr: int, pb: int, mod: Color) -> StyleBoxTexture:
	var sb := _tex_sb(tex, ml, mt, mr, mb, pl, pt, mod)
	sb.content_margin_right = pr
	sb.content_margin_bottom = pb
	return sb
