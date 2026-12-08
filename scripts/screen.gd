class_name GameScreen
extends Control
## Immediate-mode UI: menu, HUD, pause and results are redrawn every frame on a 720-high virtual
## canvas. Handles multi-touch (two thumb sticks and tap buttons) and mouse/keyboard on desktop.

const NIGHT := Color(0.043, 0.059, 0.102)
const FELT := Color(0.08, 0.11, 0.17, 0.94)
const FELT2 := Color(0.12, 0.16, 0.26, 0.96)
const BONE := Color(0.94, 0.9, 0.82)
const ASH := Color(0.56, 0.59, 0.67)
const GOLD := Color(0.91, 0.71, 0.29)
const INK := Color(0.1, 0.07, 0.02)
const LINE := Color(0.94, 0.9, 0.82, 0.16)
const STICK_R := 58.0
const ULT_R := 62.0
const SKILL_R := 48.0

var main: Node
var font: Font
var bold: FontVariation
var safe := Rect2()
var vw := 1280.0
var vh := 720.0

# Touch state
var _move_id := -1
var _aim_id := -1
var _move_origin := Vector2.ZERO
var _move_cur := Vector2.ZERO
var _aim_origin := Vector2.ZERO
var _aim_cur := Vector2.ZERO
var _button_touch := {}      ## touch index -> button id it started on
var _hits: Array[Dictionary] = []
var _pressed_id := ""
var touch_mode := false
var skill_q := false
var ult_q := false
var mouse_pos := Vector2.ZERO
var mouse_down := false


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	font = ThemeDB.fallback_font
	bold = FontVariation.new()
	bold.base_font = font
	bold.variation_embolden = 0.7


func _process(_dt: float) -> void:
	queue_redraw()


func _layout() -> void:
	var s := get_viewport_rect().size
	vw = s.x
	vh = s.y
	safe = Rect2(Vector2.ZERO, s)
	if OS.has_feature("mobile"):
		var win := Vector2(DisplayServer.window_get_size())
		var sa := DisplayServer.get_display_safe_area()
		if win.x > 0 and win.y > 0:
			var k := s / win
			safe = Rect2(Vector2(sa.position) * k, Vector2(sa.size) * k).intersection(Rect2(Vector2.ZERO, s))


# ------------------------------------------------------------------------------ drawing helpers

func text(r: Rect2, s: String, size: int, c: Color, halign := HORIZONTAL_ALIGNMENT_LEFT, is_bold := false, centre_v := false) -> void:
	var f: Font = bold if is_bold else font
	var y := r.position.y + f.get_ascent(size)
	if centre_v:
		y = r.position.y + (r.size.y + f.get_ascent(size) - f.get_descent(size)) * 0.5
	draw_string(f, Vector2(r.position.x, y), s, halign, r.size.x, size, c)


func text_wrap(r: Rect2, s: String, size: int, c: Color, halign := HORIZONTAL_ALIGNMENT_LEFT) -> float:
	draw_multiline_string(font, Vector2(r.position.x, r.position.y + font.get_ascent(size)), s, halign, r.size.x, size, -1, c)
	return text_height(s, r.size.x, size)


func text_height(s: String, width: float, size: int) -> float:
	return font.get_multiline_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, width, size).y


func frame(r: Rect2, c: Color, w := 1.0) -> void:
	draw_rect(r, c, false, w)


func hit(r: Rect2, id: String) -> void:
	_hits.append({ rect = r, id = id })


func button(r: Rect2, label: String, id: String, primary := false, size := 20, selected := false) -> void:
	var bg := GOLD if primary else (FELT2 if selected else Color(0.12, 0.16, 0.26, 0.85))
	if _pressed_id == id:
		bg = bg.lightened(0.12)
	draw_rect(r, bg)
	frame(r, GOLD if (primary or selected) else LINE, 2.0 if selected else 1.0)
	text(r, label, size, INK if primary else BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	hit(r, id)


# ------------------------------------------------------------------------------ frame

func _draw() -> void:
	_layout()
	_hits.clear()
	if main == null:
		return
	match main.state:
		main.State.MENU: _draw_menu()
		main.State.LOADING: _draw_loading()
		main.State.PLAYING: _draw_hud()
		main.State.PAUSED:
			_draw_hud()
			_draw_pause()
		main.State.ENDED: _draw_end()


func _draw_loading() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(NIGHT, 0.6))
	text(Rect2(0, vh * 0.45, vw, 40), "Raising the steppe…", 26, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)


func _draw_menu() -> void:
	var L := safe.position.x + 28.0
	var T := safe.position.y + 20.0
	var lw := minf(500.0, vw * 0.4)
	draw_rect(Rect2(0, 0, L + lw + 28.0, vh), Color(NIGHT, 0.88))
	text(Rect2(L, T, lw, 18), "THE SACRED PLAIN OF THE GÖKTÜRKS", 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(L - 3, T + 14, lw, 100), "ÖTÜKEN", 84, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text_wrap(Rect2(L, T + 114, lw, 60), "Four against four on ground you can break. Hold the Kut Tree at the heart of the steppe until your side's claim reaches 100%.", 16, ASH)

	var y := T + 182.0
	var tw := (lw - 8.0) / 2.0
	for s in 2:
		var r := Rect2(L + s * (tw + 8.0), y, tw, 56)
		var tc: Color = GameData.TEAM_COLOR[s]
		var sel: bool = main.side == s
		draw_rect(r, Color(tc, 0.16) if sel else Color(0.12, 0.16, 0.26, 0.5))
		frame(r, tc if sel else LINE, 2.0 if sel else 1.0)
		text(Rect2(r.position + Vector2(12, 8), Vector2(r.size.x - 16, 24)), GameData.TEAM_NAME[s].to_upper(), 18, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(12, 33), Vector2(r.size.x - 16, 18)), GameData.TEAM_TAGLINE[s], 12, ASH)
		hit(r, "side:%d" % s)

	y += 66.0
	var cw := (lw - 10.0) / 2.0
	var ch := 86.0
	var list := GameData.side(main.side)
	for i in list.size():
		var h: Dictionary = list[i]
		var r := Rect2(L + (i % 2) * (cw + 10.0), y + (i / 2) * (ch + 10.0), cw, ch)
		var sel: bool = h == main.chosen
		draw_rect(r, FELT2 if sel else FELT)
		frame(r, GOLD if sel else LINE, 2.0 if sel else 1.0)
		var c := r.position + Vector2(32, ch / 2.0)
		draw_circle(c, 19, GameData.TEAM_COLOR[h.side])
		draw_circle(c, 15, h.color)
		text(Rect2(r.position + Vector2(62, 18), Vector2(cw - 68, 26)), String(h.name).to_upper(), 19, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(62, 47), Vector2(cw - 68, 20)), String(GameData.kit_of(h).role).to_upper(), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		hit(r, "hero:%s" % h.key)

	y += 2.0 * (ch + 10.0) + 6.0
	text(Rect2(L, y, lw, 18), "RIVAL STRENGTH", 12, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 22.0
	var bw := (lw - 16.0) / 3.0
	for d in 3:
		button(Rect2(L + d * (bw + 8.0), y, bw, 40), GameData.DIFFICULTY_NAME[d], "diff:%d" % d, false, 16, main.difficulty == d)
	y += 52.0
	text_wrap(Rect2(L, y, lw, 80), "Phone: left thumb moves, right thumb aims and fires (hold it still to auto-aim). Tap the round buttons for skill and ultimate.\nKeyboard: WASD, mouse to aim, click to fire, E skill, Q ultimate, Esc pause.", 13, ASH)
	text(Rect2(L, safe.end.y - 24, lw, 18), "v%s · %s" % [ProjectSettings.get_setting("application/config/version"), main.tech_line], 12, ASH)

	# Hero detail panel
	var pw := minf(430.0, vw * 0.33)
	var px := safe.end.x - pw - 24.0
	var py := T
	var ph := safe.end.y - 20.0 - py
	draw_rect(Rect2(px, py, pw, ph), FELT)
	frame(Rect2(px, py, pw, ph), LINE)
	var hero: Dictionary = main.chosen
	var k := GameData.kit_of(hero)
	var x := px + 20.0
	var w := pw - 40.0
	var yy := py + 18.0
	text(Rect2(x, yy, w, 18), "%s  ·  %d HEALTH" % [String(k.role).to_upper(), int(k.hp)], 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	yy += 20.0
	text(Rect2(x - 2, yy, w, 48), String(hero.name).to_upper(), 36, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	yy += 46.0
	text(Rect2(x, yy, w, 20), hero.title, 14, ASH)
	yy += 26.0
	yy += text_wrap(Rect2(x, yy, w, 200), hero.lore, 14, BONE) + 14.0
	yy = _ability(x, yy, w, "WEAPON", hero.weapon, k.weapon_text)
	yy = _ability(x, yy, w, "SKILL", hero.skill, k.skill_text)
	_ability(x, yy, w, "ULTIMATE", hero.ult, k.ult_text)
	button(Rect2(x, py + ph - 20.0 - 60.0, w, 60), "RIDE OUT", "ride", true, 26)
	main.menu_hero_vx = ((L + lw + 28.0) + px) * 0.5 / vw


func _ability(x: float, y: float, w: float, label: String, ability_name: String, desc: String) -> float:
	text(Rect2(x, y + 2, 76, 16), label, 11, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(x + 80, y, w - 80, 20), ability_name, 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var h := text_wrap(Rect2(x + 80, y + 20, w - 80, 80), desc, 13, ASH)
	return y + 20.0 + h + 12.0


func pause_rect() -> Rect2:
	return Rect2(safe.position + Vector2(12, 10), Vector2(52, 52))


func ult_centre() -> Vector2:
	return Vector2(safe.end.x - 30.0 - ULT_R, safe.end.y - 26.0 - ULT_R)


func skill_centre() -> Vector2:
	var u := ult_centre()
	return Vector2(u.x - ULT_R - 24.0 - SKILL_R, safe.end.y - 26.0 - SKILL_R)


func _draw_hud() -> void:
	var m: Match = main.match_node
	if m == null or m.player == null:
		return
	var u := m.player
	var cam: Camera3D = main.camera
	# Health bars and damage numbers over the field
	for v in m.units:
		if not v.alive:
			continue
		var wp := v.global_position + Vector3(0, 2.7, 0)
		if cam.is_position_behind(wp):
			continue
		var g := cam.unproject_position(wp)
		var bw := 54.0 if v.kit.id == GameData.Kit.TANK else 42.0
		draw_rect(Rect2(g.x - bw / 2.0 - 1, g.y - 5, bw + 2, 9), Color(0, 0, 0, 0.6))
		draw_rect(Rect2(g.x - bw / 2.0, g.y - 4, bw * v.hp_frac(), 7), GOLD if v.is_player else GameData.TEAM_COLOR[v.team])
	for t in m.fx.texts:
		if cam.is_position_behind(t.pos):
			continue
		var g := cam.unproject_position(t.pos)
		var c: Color = t.col
		c.a = clampf(t.life * 2.0, 0.0, 1.0)
		text(Rect2(g.x - 40, g.y - 12, 80, 24), t.text, 20, c, HORIZONTAL_ALIGNMENT_CENTER, true)

	# Direction to the Kut Tree when it is off screen
	var tree := Vector3(0, 1.5, 0)
	if not cam.is_position_behind(tree):
		var pg := cam.unproject_position(tree)
		if pg.x < 0 or pg.y < 0 or pg.x > vw or pg.y > vh:
			var c := Vector2(clampf(pg.x, safe.position.x + 50, safe.end.x - 50), clampf(pg.y, safe.position.y + 100, safe.end.y - 40))
			draw_circle(c, 10, GameData.TEAM_COLOR[m.owner_team] if m.owner_team >= 0 else GOLD)
			text(Rect2(c.x - 60, c.y + 12, 120, 18), "KUT TREE", 12, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)

	# Thumb sticks
	if _move_id >= 0:
		draw_arc(_move_origin, STICK_R, 0, TAU, 48, Color(1, 1, 1, 0.35), 4.0)
		draw_circle(_knob(_move_origin, _move_cur), 24, Color(1, 1, 1, 0.4))
	elif touch_mode and m.time < 15.0:
		draw_arc(safe.position + Vector2(130, safe.size.y - 130), STICK_R, 0, TAU, 48, Color(1, 1, 1, 0.15), 4.0)
	if _aim_id >= 0:
		draw_arc(_aim_origin, STICK_R, 0, TAU, 48, Color(GOLD, 0.4), 4.0)
		draw_circle(_knob(_aim_origin, _aim_cur), 24, Color(GOLD, 0.45))

	# Score panel
	var sw := minf(580.0, vw - 300.0)
	var sr := Rect2((vw - sw) / 2.0, safe.position.y + 10.0, sw, 64)
	draw_rect(sr, FELT)
	frame(sr, LINE)
	var colw := (sw - 150.0) / 2.0
	for t in 2:
		var x := sr.position.x + 12.0 if t == 0 else sr.end.x - 12.0 - colw
		var al := HORIZONTAL_ALIGNMENT_LEFT if t == 0 else HORIZONTAL_ALIGNMENT_RIGHT
		text(Rect2(x, sr.position.y + 7, colw, 14), main.team_label[t], 11, BONE if t == u.team else ASH, al, true)
		text(Rect2(x, sr.position.y + 20, colw, 30), "%d%%" % int(m.score[t]), 26, GameData.TEAM_COLOR[t], al, true)
		draw_rect(Rect2(x, sr.position.y + 52, colw, 5), Color(1, 1, 1, 0.1))
		var fw := colw * clampf(m.score[t] / 100.0, 0, 1)
		draw_rect(Rect2(x if t == 0 else x + colw - fw, sr.position.y + 52, fw, 5), GameData.TEAM_COLOR[t])
	var left := int(ceil(maxf(0.0, Match.MATCH_TIME - m.time)))
	text(Rect2(sr.get_center().x - 75, sr.position.y + 8, 150, 28), "%d:%02d" % [left / 60, left % 60], 24, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	var st := ""
	var stc := ASH
	if m.on_point[0] > 0 and m.on_point[1] > 0:
		st = "CONTESTED"
		stc = GOLD
	elif m.owner_team < 0:
		var p := roundi(absf(m.prog))
		st = "CLAIMING %d%%" % p if p > 1 else "TREE UNCLAIMED"
	else:
		st = "YOUR TREE" if m.owner_team == u.team else "ENEMY TREE"
		stc = GameData.TEAM_COLOR[m.owner_team]
	text(Rect2(sr.get_center().x - 75, sr.position.y + 40, 150, 16), st, 11, stc, HORIZONTAL_ALIGNMENT_CENTER, true)

	# Pause button
	var pr := pause_rect()
	draw_rect(pr, FELT)
	frame(pr, LINE)
	text(pr, "II", 20, BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)

	# Player panel
	var mr := Rect2(safe.position + Vector2(12, 74), Vector2(230, 60))
	draw_rect(mr, FELT)
	text(Rect2(mr.position + Vector2(10, 6), Vector2(210, 20)), String(u.hero.name).to_upper(), 17, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	draw_rect(Rect2(mr.position + Vector2(10, 30), Vector2(210, 9)), Color(1, 1, 1, 0.1))
	draw_rect(Rect2(mr.position + Vector2(10, 30), Vector2(210 * u.hp_frac(), 9)), GOLD)
	text(Rect2(mr.position + Vector2(10, 42), Vector2(210, 16)), "%d / %d" % [ceili(u.hp), int(u.max_hp)], 11, ASH)

	# Kill feed
	var fy := safe.position.y + 84.0
	for f in main.feed_items:
		var r := Rect2(safe.end.x - 12.0 - 330.0, fy, 330, 24)
		draw_rect(r, Color(0.04, 0.06, 0.1, 0.75))
		draw_rect(Rect2(r.end.x - 3, r.position.y, 3, r.size.y), GameData.TEAM_COLOR[f.team])
		text(Rect2(r.position.x + 8, r.position.y, r.size.x - 18, r.size.y), f.text, 12, BONE, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		fy += 28.0

	# Ability buttons
	var skill_ready := u.skill_t <= 0.0
	_ability_button(skill_centre(), SKILL_R, 1.0 if skill_ready else 1.0 - u.skill_t / u.kit.skill_cd, skill_ready and u.alive, u.hero.skill, "", "E")
	_ability_button(ult_centre(), ULT_R, u.ult / 100.0, u.ult >= 100.0 and u.alive, u.hero.ult, "%d%%" % int(u.ult), "Q")

	# Banner
	var age: float = Time.get_ticks_msec() / 1000.0 - main.banner_time
	if age < 2.8 and main.banner_title != "":
		var a := clampf((2.8 - age) / 0.6, 0, 1)
		var br := Rect2((vw - 440.0) / 2.0, vh * 0.22, 440, 72)
		draw_rect(br, Color(0.04, 0.06, 0.1, 0.8 * a))
		text(Rect2(br.position + Vector2(0, 8), Vector2(br.size.x, 36)), main.banner_title.to_upper(), 30, Color(BONE, a), HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(br.position + Vector2(0, 46), Vector2(br.size.x, 20)), main.banner_sub, 13, Color(ASH, a), HORIZONTAL_ALIGNMENT_CENTER)

	# Death notice
	if not u.alive:
		var dr := Rect2((vw - 320.0) / 2.0, vh * 0.4, 320, 76)
		draw_rect(dr, Color(0.04, 0.06, 0.1, 0.85))
		text(Rect2(dr.position + Vector2(0, 8), Vector2(dr.size.x, 36)), "FALLEN", 32, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(dr.position + Vector2(0, 46), Vector2(dr.size.x, 20)), "Back at camp in %d" % ceili(u.respawn), 14, ASH, HORIZONTAL_ALIGNMENT_CENTER)


func _knob(origin: Vector2, cur: Vector2) -> Vector2:
	var d := cur - origin
	if d.length() > STICK_R:
		d = d.normalized() * STICK_R
	return origin + d


func _ability_button(c: Vector2, r: float, fill: float, ready: bool, ability_name: String, big: String, key: String) -> void:
	draw_circle(c, r, Color(0, 0, 0, 0.45))
	if not ready and fill > 0.001:
		draw_arc(c, r - 3.0, -PI / 2.0, -PI / 2.0 + TAU * clampf(fill, 0, 1), 48, Color(BONE, 0.55), 5.0)
	draw_circle(c, r - 6.0, GOLD if ready else Color(0.08, 0.11, 0.17, 0.94))
	var ink := INK if ready else BONE
	if big != "":
		text(Rect2(c.x - r, c.y - r * 0.62, 2 * r, 28), big, 22, ink, HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(c.x - r + 8, c.y + 2, 2 * r - 16, 30), ability_name, 11, ink, HORIZONTAL_ALIGNMENT_CENTER, true)
	else:
		text(Rect2(c.x - r + 6, c.y - 8, 2 * r - 12, 20), ability_name, 12, ink, HORIZONTAL_ALIGNMENT_CENTER, true)
	if not touch_mode:
		text(Rect2(c.x - r, c.y + r - 20, 2 * r, 14), key, 11, INK if ready else ASH, HORIZONTAL_ALIGNMENT_CENTER, true)


func _draw_pause() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(0.03, 0.04, 0.07, 0.8))
	var p := Rect2((vw - 420.0) / 2.0, (vh - 300.0) / 2.0, 420, 300)
	draw_rect(p, FELT)
	frame(p, LINE)
	text(Rect2(p.position + Vector2(24, 18), Vector2(p.size.x - 48, 60)), "PAUSED", 52, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var y := p.position.y + 96.0
	button(Rect2(p.position.x + 24, y, p.size.x - 48, 52), "RESUME", "resume", true, 20)
	y += 62.0
	button(Rect2(p.position.x + 24, y, p.size.x - 48, 52), "SOUND: OFF" if main.sfx.muted else "SOUND: ON", "sound", false, 18)
	y += 62.0
	button(Rect2(p.position.x + 24, y, p.size.x - 48, 52), "LEAVE MATCH", "quit", false, 18)


func _draw_end() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(0.03, 0.04, 0.07, 0.82))
	var m: Match = main.match_node
	var u := m.player
	var draw_game := m.winner < 0
	var won := m.winner == u.team
	var pw := minf(660.0, vw - 40.0)
	var ph := minf(vh - 40.0, 560.0)
	var p := Rect2((vw - pw) / 2.0, (vh - ph) / 2.0, pw, ph)
	draw_rect(p, FELT)
	frame(p, LINE)
	var x := p.position.x + 24.0
	var w := pw - 48.0
	var y := p.position.y + 16.0
	text(Rect2(x - 2, y, w, 70), "DRAW" if draw_game else ("VICTORY" if won else "DEFEAT"), 60, BONE if draw_game else (GOLD if won else GameData.TEAM_COLOR[1]), HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 72.0
	var mine := int(m.score[u.team])
	var sub := "Neither side could hold the tree."
	if not draw_game:
		sub = ("%s holds Ötüken. Your claim reached %d%%." % [GameData.TEAM_NAME[u.team], mine]) if won else ("%s took Ötüken. Your side reached %d%%." % [GameData.TEAM_NAME[1 - u.team], mine])
	text(Rect2(x, y, w, 20), sub, 14, ASH)
	y += 32.0
	var cols := [0.0, 0.5, 0.6, 0.7, 0.85]
	var heads := ["HERO", "K", "D", "DAMAGE", "HEALING"]
	for i in heads.size():
		text(Rect2(x + w * cols[i], y, w * 0.5 if i == 0 else w * 0.15, 16), heads[i], 11, ASH, HORIZONTAL_ALIGNMENT_LEFT if i == 0 else HORIZONTAL_ALIGNMENT_RIGHT, true)
	y += 20.0
	var rows: Array = main.end_rows
	var row_h := minf(28.0, (p.end.y - 84.0 - y) / maxf(1.0, rows.size()))
	for r in rows:
		draw_rect(Rect2(x, y + row_h - 1, w, 1), LINE)
		draw_rect(Rect2(x, y + 4, 3, row_h - 8), GameData.TEAM_COLOR[r.team])
		var c := GOLD if r.is_player else BONE
		text(Rect2(x + 10, y, w * 0.5, row_h), r.hero.name + (" (you)" if r.is_player else ""), 14, c, HORIZONTAL_ALIGNMENT_LEFT, r.is_player, true)
		text(Rect2(x + w * cols[1], y, w * 0.08, row_h), str(r.kills), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[2], y, w * 0.08, row_h), str(r.deaths), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[3], y, w * 0.13, row_h), str(roundi(r.dealt)), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[4], y, w * 0.15, row_h), str(roundi(r.healed)), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		y += row_h
	var bw := (w - 12.0) / 2.0
	var by := p.end.y - 24.0 - 52.0
	button(Rect2(x, by, bw, 52), "REMATCH", "again", true, 20)
	button(Rect2(x + bw + 12, by, bw, 52), "CHANGE HERO", "menu", false, 18)


# ------------------------------------------------------------------------------ input

func _hit_id(p: Vector2) -> String:
	for i in range(_hits.size() - 1, -1, -1):
		if _hits[i].rect.has_point(p):
			return _hits[i].id
	return ""


func _in_game() -> bool:
	return main != null and main.state == main.State.PLAYING


func _game_region(p: Vector2) -> String:
	if pause_rect().has_point(p):
		return "pause"
	if p.distance_to(ult_centre()) < ULT_R * 1.08:
		return "ult"
	if p.distance_to(skill_centre()) < SKILL_R * 1.12:
		return "skill"
	return ""


func _input(event: InputEvent) -> void:
	if main == null:
		return
	if event is InputEventScreenTouch:
		touch_mode = true
		_on_touch(event.index, event.position, event.pressed)
	elif event is InputEventScreenDrag:
		if event.index == _move_id:
			_move_cur = event.position
			if (_move_cur - _move_origin).length() > STICK_R * 1.4:
				_move_origin = _move_cur - (_move_cur - _move_origin).normalized() * STICK_R * 1.4
		elif event.index == _aim_id:
			_aim_cur = event.position
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		mouse_pos = event.position
		mouse_down = event.pressed
		if _in_game():
			if event.pressed:
				var g := _game_region(event.position)
				if g == "pause":
					main.on_button("pause")
				elif g == "ult":
					ult_q = true
				elif g == "skill":
					skill_q = true
		else:
			if event.pressed:
				_pressed_id = _hit_id(event.position)
			else:
				var id := _hit_id(event.position)
				if id != "" and id == _pressed_id:
					main.on_button(id)
				_pressed_id = ""
	elif event is InputEventMouseMotion:
		mouse_pos = event.position
	elif event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_E, KEY_SHIFT: skill_q = true
			KEY_Q: ult_q = true
			KEY_ESCAPE, KEY_P: main.on_button("pause_toggle")


func _on_touch(index: int, p: Vector2, pressed: bool) -> void:
	if not _in_game():
		if pressed:
			_button_touch[index] = _hit_id(p)
			_pressed_id = _button_touch[index]
		else:
			var started: String = _button_touch.get(index, "")
			_button_touch.erase(index)
			var id := _hit_id(p)
			if id != "" and id == started:
				main.on_button(id)
			_pressed_id = ""
		return
	if pressed:
		var g := _game_region(p)
		if g == "pause":
			main.on_button("pause")
		elif g == "ult":
			ult_q = true
		elif g == "skill":
			skill_q = true
		elif p.x < vw * 0.5 and _move_id < 0:
			_move_id = index
			_move_origin = p
			_move_cur = p
		elif p.x >= vw * 0.5 and _aim_id < 0:
			_aim_id = index
			_aim_origin = p
			_aim_cur = p
	else:
		if index == _move_id:
			_move_id = -1
		if index == _aim_id:
			_aim_id = -1


func reset_input() -> void:
	_move_id = -1
	_aim_id = -1
	_button_touch.clear()
	skill_q = false
	ult_q = false
	mouse_down = false


## The player's intent for this frame, in ground-plane terms.
func read_player(u: Unit, cam: Camera3D) -> Dictionary:
	var cmd := { move = Vector2.ZERO, fire = false, has_aim = false, auto_aim = false, aim = 0.0, skill = false, ult = false }
	var mv := Vector2(Input.get_axis("ui_left", "ui_right"), Input.get_axis("ui_up", "ui_down"))
	if Input.is_physical_key_pressed(KEY_A): mv.x -= 1.0
	if Input.is_physical_key_pressed(KEY_D): mv.x += 1.0
	if Input.is_physical_key_pressed(KEY_W): mv.y -= 1.0
	if Input.is_physical_key_pressed(KEY_S): mv.y += 1.0
	if _move_id >= 0:
		var d := _move_cur - _move_origin
		if d.length() > 6.0:
			mv = d / maxf(d.length(), STICK_R)   # screen up is north (-z), screen right is east (+x)
	cmd.move = mv.normalized() * minf(1.0, mv.length()) if mv.length() > 1.0 else mv
	var space := Input.is_physical_key_pressed(KEY_SPACE)
	if _aim_id >= 0:
		cmd.fire = true
		var d := _aim_cur - _aim_origin
		if d.length() > 16.0:
			cmd.has_aim = true
			cmd.aim = atan2(d.y, d.x)
		else:
			cmd.auto_aim = true
	elif not touch_mode and DisplayServer.mouse_get_mode() == DisplayServer.MOUSE_MODE_VISIBLE:
		var over_ui := _game_region(mouse_pos) != ""
		var from := cam.project_ray_origin(mouse_pos)
		var dir := cam.project_ray_normal(mouse_pos)
		if dir.y < -0.01:
			var hit_p := from + dir * ((u.global_position.y + 1.0 - from.y) / dir.y)
			cmd.has_aim = true
			cmd.aim = atan2(hit_p.z - u.global_position.z, hit_p.x - u.global_position.x)
		cmd.fire = (mouse_down and not over_ui) or space
	elif space:
		cmd.fire = true
		cmd.auto_aim = true
	cmd.skill = skill_q
	cmd.ult = ult_q
	skill_q = false
	ult_q = false
	return cmd
