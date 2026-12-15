class_name GameScreen
extends Control
## Immediate-mode UI: menu, first-person HUD, pause and results, redrawn every frame on a
## 720-high virtual canvas. Handles multi-touch (move stick, swipe-to-look, fire/jump/skill/ult
## buttons) and mouse/keyboard on desktop (captured mouse-look).

const NIGHT := Color(0.043, 0.094, 0.102)
const FELT := Color(0.080, 0.158, 0.170, 0.94)
const FELT2 := Color(0.120, 0.241, 0.260, 0.96)
const BONE := Color(0.94, 0.9, 0.82)
const ASH := Color(0.55, 0.62, 0.63)
const GOLD := Color(0.91, 0.71, 0.29)
const INK := Color(0.1, 0.07, 0.02)
const LINE := Color(0.94, 0.9, 0.82, 0.16)
const RED := Color(1.0, 0.36, 0.28)
const ULT_COL := Color(1.0, 0.6, 0.2)   ## the ultimate's warm charge ring
## Phone buttons are sized in millimetres of the real screen (px_mm), after a study of two-thumb
## landscape play (accuracy tops out near 9 mm for skills and 13 mm for attack): fire 13 mm, the
## others 9 mm, the ultimate 10.5 mm, all in a tight cluster in the bottom-right corner so the
## right half stays free for looking. Centres are in mm from the bottom-right safe corner; players
## can move and resize them (Settings.touch_layout, the layout editor).
const BTN_MM := { fire = 13.0, jump = 9.0, alt = 9.0, skill = 9.0, skill2 = 9.0, ult = 10.5 }
const BTN_POS := { fire = Vector2(-21, -19), jump = Vector2(-9.5, -9.5), alt = Vector2(-9, -26),
	skill = Vector2(-35.4, -20.3), skill2 = Vector2(-29.9, -30.4), ult = Vector2(-18.4, -33.8) }
const STICK_MM := 20.0     ## move stick base, diameter
const SLOP_MM := 2.0       ## a button's touch area reaches this far past its circle
const TOUCH_LOOK := 0.0055     ## radians per virtual pixel of swipe
const MOUSE_LOOK := 0.0024     ## radians per pixel of mouse motion
const PITCH_LIMIT := 1.35

var main: Node
var font: Font
var _icons := {}
var bold: FontVariation
var title: FontVariation   ## Otuken Orkhon: titles and names, size 26 and up (_font_for)
var safe := Rect2()
var vw := 1280.0
var vh := 720.0

## The player's view angles; the HUD owns them because input moves them every frame.
var look_yaw := 0.0
var look_pitch := 0.0

# Touch state
var _move_id := -1
var _move_origin := Vector2.ZERO
var _move_cur := Vector2.ZERO
var _look_id := -1
var _look_last := Vector2.ZERO
var _fire_id := -1
var hero_pick := false   ## the in-match hero picker is open (over the pause screen)
var _spin_id := -1        ## the finger turning the hero on the dais
var _spin_mouse := false
var _fire_last := Vector2.ZERO
var _button_touch := {}      ## touch index -> menu button id it started on
var _hits: Array[Dictionary] = []
var _pressed_id := ""
var touch_mode := false
var skill_q := false
var skill2_q := false
var alt_q := false
var ult_q := false
var _alt_id := -1
var jump_q := false
var mouse_pos := Vector2.ZERO
var mouse_down := false
var mouse_right := false

# Feedback
var _hit_t := -10.0
var _hit_head := false
var _hit_kill := false
var _hurt_t := -10.0
var _dmg: Array[Dictionary] = []   ## damage numbers over targets' heads: unit, amount, head, kill, t
var panel := ""                    ## open overlay: "", "settings", "feedback" or "story"
var _fb_kind := "bug"
var _fb_rating := 0
var _fb_status := ""
var _fb_box: TextEdit
var _ip_box: LineEdit
var _pass_box: LineEdit
var lobby_tab := "rooms"             ## the room browser shows "rooms" or "friends"
var _name_box: LineEdit
var _emblem: Texture2D


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	touch_mode = OS.get_environment("OTUKEN_TOUCH") == "1" or OS.has_feature("mobile")
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	# Fonts (#42), all SIL Open Font License (assets/fonts/OFL-*.txt), all with Turkish letters:
	#   Otuken Orkhon (our own, tools/font/build_orkhon_display.py): chisel-cut capitals after the
	#   Orkhon and Yenisey runes, for big titles, the logo and hero names (size 26 and up)
	#   Rajdhani Bold, angular and narrow: buttons, tabs, labels
	#   Inter with tabular figures: body text and numbers that must not jitter
	# Symbols they lack (✓ …) come from the engine font.
	var body: FontFile = load("res://assets/fonts/Inter-Variable.ttf")
	var head: FontFile = load("res://assets/fonts/Rajdhani-Bold.ttf")
	var carved: FontFile = load("res://assets/fonts/OtukenOrkhon-Display.ttf")
	for f: FontFile in [body, head, carved]:
		f.fallbacks = [ThemeDB.fallback_font]
		f.subpixel_positioning = TextServer.SUBPIXEL_POSITIONING_AUTO
	var ts := TextServerManager.get_primary_interface()   # variation keys are OpenType tags
	var inter := FontVariation.new()
	inter.base_font = body
	inter.variation_opentype = {ts.name_to_tag("wght"): 460}
	inter.opentype_features = {ts.name_to_tag("tnum"): 1}   # same-width digits
	font = inter
	bold = FontVariation.new()
	bold.base_font = head
	bold.opentype_features = {ts.name_to_tag("tnum"): 1}
	title = FontVariation.new()
	title.base_font = carved
	title.spacing_glyph = 1
	# The HUD draws a few hundred strings a frame; each font keeps only 64 shaped lines by default,
	# so most were shaped again every frame. A bigger cache keeps them.
	for f: Font in [font, bold, title, body, head, carved]:
		f.set_cache_capacity(1024, 128)


func _process(dt: float) -> void:
	if _in_game() and main.state == main.State.PLAYING:   # count only while the match is on screen
		voice_note_t = maxf(voice_note_t - dt, 0.0)
		if voice_note_t <= 0.0:   # one note at a time: the mode note waits for the voice note
			mode_note_t = maxf(mode_note_t - dt, 0.0)
	if OS.get_environment("OTUKEN_NO_HUD") != "1":
		queue_redraw()
	if Settings.gyro and touch_mode and _in_game() and panel == "":
		# Turn the view by turning the phone. The engine hands over the rotation rate (rad/s) in
		# the phone's own axes, and how those are turned for landscape differs by platform (on
		# the iPhone both came out reversed). So measure against gravity, which arrives in the
		# same axes: turning about "up" is yaw, about the horizontal axis across the screen is
		# pitch. That holds however the phone is held or tilted. A small dead zone keeps a still
		# phone from drifting; 1.0 = the view turns as far as the phone.
		var g := Input.get_gyroscope()
		var grav := Input.get_gravity()
		var yaw_rate := g.y
		var pitch_rate := g.x
		if grav.length() > 1.0:
			var up := -grav.normalized()
			yaw_rate = g.dot(up)
			pitch_rate = g.dot(Vector3(0, 0, -1).cross(up))
		yaw_rate -= clampf(yaw_rate, -0.02, 0.02)
		pitch_rate -= clampf(pitch_rate, -0.02, 0.02)
		look_yaw = wrapf(look_yaw - yaw_rate * dt * Settings.gyro_sens, -PI, PI)
		look_pitch = clampf(look_pitch + pitch_rate * dt * Settings.gyro_sens, -PITCH_LIMIT, PITCH_LIMIT)


func _now() -> float:
	return Time.get_ticks_msec() / 1000.0


func show_hit(headshot: bool, killed: bool) -> void:
	_hit_t = _now()
	_hit_head = headshot
	_hit_kill = killed


## The player's damage on a target. Rapid hits on the same target add up into one number that
## pops on every hit, the way Overwatch shows it; a pause of 1 s starts a new number.
func show_damage(target: Unit, amount: float, headshot: bool, killed: bool) -> void:
	if not Settings.damage_numbers:
		return
	var now := _now()
	for d in _dmg:
		if d.unit == target and now - d.t < 1.0 and not d.kill:
			d.amount += amount
			d.head = d.head or headshot
			d.kill = killed
			d.t = now
			return
	_dmg.append({ unit = target, amount = amount, head = headshot, kill = killed, t = now, pos = target.global_position })
	if _dmg.size() > 12:
		_dmg.pop_front()


func _draw_damage(cam: Camera3D, now: float) -> void:
	for i in range(_dmg.size() - 1, -1, -1):
		var d: Dictionary = _dmg[i]
		var age: float = now - d.t
		if age > 1.4:
			_dmg.remove_at(i)
			continue
		if is_instance_valid(d.unit):
			d.pos = (d.unit as Unit).global_position
		var wp: Vector3 = d.pos + Vector3(0, 2.75 + age * 0.5, 0)
		if cam.is_position_behind(wp):
			continue
		var sp := cam.unproject_position(wp)
		var pop := 1.0 + 0.45 * clampf(1.0 - age / 0.12, 0.0, 1.0)   # swells on each hit, then settles
		var a := clampf((1.4 - age) / 0.4, 0.0, 1.0)
		var col := RED if d.kill else (GOLD if d.head else BONE)
		var size := int(round((42.0 if d.head or d.kill else 34.0) * pop))
		var s := str(roundi(d.amount))
		var w := bold.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var r := Rect2(sp.x - w / 2.0, sp.y - size, w + 4.0, size + 6.0)
		for o in [Vector2(2, 2), Vector2(-1, 1), Vector2(1, -1)]:
			text(Rect2(r.position + o, r.size), s, size, Color(0, 0, 0, 0.7 * a), HORIZONTAL_ALIGNMENT_LEFT, true)
		text(r, s, size, Color(col, a), HORIZONTAL_ALIGNMENT_LEFT, true)


## Overwatch-style payload progress: the road as a bar, checkpoint ticks, the cart riding on it.
func _draw_route_bar(r: Rect2, rt: Dictionary) -> void:
	var y := r.position.y + r.size.y * 0.5
	var ac: Color = GameData.TEAM_COLOR[ModeEscort.ATTACK]
	var fx := r.position.x + r.size.x * clampf(rt.frac, 0, 1)
	_block(Rect2(r.position.x + 1.5, y - 1.5, r.size.x, 6), 3.0, Color(0, 0, 0, 0.3))   # shadow, no plate
	_block(Rect2(r.position.x, y - 3, r.size.x, 6), 3.0, Color(1, 1, 1, 0.2))
	_block(Rect2(r.position.x, y - 3, fx - r.position.x, 6), 3.0, ac)
	for f in rt.cps:
		var cx := r.position.x + r.size.x * float(f)
		var reached := float(rt.frac) >= float(f)
		draw_rect(Rect2(cx - 2, y - 8, 4, 16), ac if reached else BONE)
	draw_circle(Vector2(r.end.x, y), 6, Color(1.0, 0.45, 0.15))
	var cc := RED if rt.contested else (ac if rt.moving else BONE)
	draw_circle(Vector2(fx, y), 10, Color(0, 0, 0, 0.6))
	draw_circle(Vector2(fx, y), 8, cc)
	draw_circle(Vector2(fx, y), 3.5, Color(1.0, 0.6, 0.2))


const ARMOR_COL := Color(1.0, 0.68, 0.22)
const SHIELD_COL := Color(0.5, 0.93, 0.95)
const OVER_COL := Color(0.45, 1.0, 0.72)


## One bar, as Overwatch and Marvel Rivals draw it: no backing plate, just slanted blocks of 25
## points (50 on the small bars over heads) floating over the game. Health first (white, or the
## team colour over heads), then armour (yellow), then shields (turquoise), then overhealth (green)
## past the end. Missing points show as dim blocks; `ghost` (the PC panel) lights the points just
## lost for a moment. Each block casts a faint 1-2 px shadow so it stays readable over sky and grass.
func health_bar(r: Rect2, u: Unit, health_col: Color, big: bool, ghost := -1.0) -> void:
	var full := u.total_max()
	var span := maxf(full + u.over, 1.0)
	var step := 25.0 if big else 50.0
	var n := maxi(1, ceili(span / step - 0.001))
	var gap := 3.0 if big else 1.0
	var skew := r.size.y * (0.45 if big else 0.3)
	var bw := (r.size.x - skew - gap * (n - 1)) / n
	# where each pool's points sit along the bar, and how many it has now
	var pools := []
	var at := 0.0
	for part in [[u.hp, u.max_hp, health_col], [u.armor, u.armor_max, ARMOR_COL], [u.shield, u.shield_max, SHIELD_COL]]:
		if part[1] > 0.0:
			pools.append([at, at + float(part[0]), part[2]])
			at += float(part[1])
	if u.over > 0.0:
		pools.append([full, full + u.over, OVER_COL])
	var tot := u.hp + u.armor + u.shield
	for i in n:
		var a := i * step
		var b := minf(span, a + step)
		var x0 := r.position.x + i * (bw + gap)
		var w := bw * (b - a) / step
		var sh := 1.5 if big else 1.0   # a faint drop shadow under each block, not a backing plate
		_block(Rect2(x0 + sh, r.position.y + sh, w, r.size.y), skew, Color(0, 0, 0, 0.3 if big else 0.45))
		_block(Rect2(x0, r.position.y, w, r.size.y), skew, Color(1, 1, 1, 0.2 if big else 0.28))   # empty
		if ghost > tot and ghost > a and tot < b:
			var g0 := maxf(a, tot)
			var g1 := minf(b, ghost)
			_block(Rect2(x0 + w * (g0 - a) / (b - a), r.position.y, w * (g1 - g0) / (b - a), r.size.y), skew, Color(1, 0.55, 0.45, 0.75))
		for p in pools:
			var f0 := maxf(a, p[0])
			var f1 := minf(b, p[1])
			if f1 > f0:
				_block(Rect2(x0 + w * (f0 - a) / (b - a), r.position.y, w * (f1 - f0) / (b - a), r.size.y), skew, p[2])


## A parallelogram leaning right (top edge shifted by `skew`): one block of a health bar.
func _block(r: Rect2, skew: float, c: Color) -> void:
	if r.size.x <= 0.2:
		return
	draw_colored_polygon(PackedVector2Array([Vector2(r.position.x + skew, r.position.y), Vector2(r.end.x + skew, r.position.y),
		r.end, Vector2(r.position.x, r.end.y)]), c)


## Text with a soft 1 px shadow, for HUD text drawn straight over the game (no panel behind it).
func stext(r: Rect2, s: String, size: int, c: Color, halign := HORIZONTAL_ALIGNMENT_LEFT, is_bold := false) -> void:
	text(Rect2(r.position + Vector2(1.5, 1.5), r.size), s, size, Color(0, 0, 0, 0.55 * c.a), halign, is_bold)
	text(r, s, size, c, halign, is_bold)


var _hit_dirs: Array[Dictionary] = []   ## recent hits on the player: from (x, z), frac, t


## Remembers where a hit on the player came from, for the red arc around the crosshair.
func add_hit_dir(from: Vector2, frac: float) -> void:
	var now := _now()
	for h in _hit_dirs:   # hits from the same spot refresh one arc instead of stacking
		if h.from.distance_to(from) < 2.0:
			h.t = now
			h.frac = minf(1.0, h.frac + frac)
			return
	_hit_dirs.append({ from = from, frac = frac, t = now })
	if _hit_dirs.size() > 6:
		_hit_dirs.pop_front()


## Red arcs around the crosshair pointing at whoever hit you (up = in front, down = behind),
## thicker for bigger hits, fading over a second; and a dark red edge pulse when health is low.
func _draw_hit_dirs(u: Unit, cam: Camera3D, now: float) -> void:
	var fwd := Vector2(-cam.global_basis.z.x, -cam.global_basis.z.z).normalized()
	var right := Vector2(cam.global_basis.x.x, cam.global_basis.x.z).normalized()
	var c := Vector2(vw, vh) * 0.5
	var rad := minf(vw, vh) * 0.16
	for i in range(_hit_dirs.size() - 1, -1, -1):
		var h: Dictionary = _hit_dirs[i]
		var age: float = now - h.t
		if age > 1.2:
			_hit_dirs.remove_at(i)
			continue
		var d: Vector2 = h.from - u.pos2()
		if d.length_squared() < 0.01:
			continue
		var a := atan2(d.dot(right), d.dot(fwd))   # 0 = straight ahead, + = to the right
		var fade := clampf(1.0 - age / 1.2, 0.0, 1.0)
		var w := 3.0 + 5.0 * clampf(h.frac * 4.0, 0.0, 1.0)
		var span := deg_to_rad(10.0 + 8.0 * clampf(h.frac * 4.0, 0.0, 1.0))
		var ang := a - PI / 2.0   # screen angle: up is -90 degrees
		draw_arc(c, rad, ang - span, ang + span, 16, Color(0.0, 0.0, 0.0, 0.18 * fade), w + 2.0, true)
		draw_arc(c, rad, ang - span, ang + span, 16, Color(RED, 0.55 * fade), w, true)
		# a small arrow head on the outside of the arc
		var tip := c + Vector2(cos(ang), sin(ang)) * (rad + w + 6.0)
		var side := Vector2(-sin(ang), cos(ang)) * 5.0
		var base := c + Vector2(cos(ang), sin(ang)) * (rad + w * 0.5)
		draw_colored_polygon(PackedVector2Array([tip, base + side, base - side]), Color(RED, 0.55 * fade))
	var low := 1.0 - clampf(u.hp_frac() / 0.3, 0.0, 1.0)
	if low > 0.0 and u.alive:
		var pulse := 0.6 + 0.4 * sin(now * 5.0)
		for k in 5:
			var ww := 20.0 + k * 22.0
			var aa := 0.1 * low * pulse * (1.0 - k / 5.0)
			draw_rect(Rect2(0, 0, vw, ww), Color(RED.darkened(0.3), aa))
			draw_rect(Rect2(0, vh - ww, vw, ww), Color(RED.darkened(0.3), aa))
			draw_rect(Rect2(0, 0, ww, vh), Color(RED.darkened(0.3), aa))
			draw_rect(Rect2(vw - ww, 0, ww, vh), Color(RED.darkened(0.3), aa))


func show_hurt() -> void:
	_hurt_t = _now()


func _layout() -> void:
	var s := get_viewport_rect().size
	vw = s.x
	vh = s.y
	_pxmm = _calc_pxmm()
	safe = Rect2(Vector2.ZERO, s)
	if OS.has_feature("mobile"):
		var win := Vector2(DisplayServer.window_get_size())
		var sa := DisplayServer.get_display_safe_area()
		if win.x > 0 and win.y > 0:
			var k := s / win
			safe = Rect2(Vector2(sa.position) * k, Vector2(sa.size) * k).intersection(Rect2(Vector2.ZERO, s))


# ------------------------------------------------------------------------------ drawing helpers

const TITLE_SCALE := 0.95   ## titles draw at this share of the asked size (the display face runs tall)

## Bold text of 26 and up is a title, in the carved serif; smaller bold text is a label.
func _font_for(is_bold: bool, size: int) -> Font:
	return (title if size >= 26 else bold) if is_bold else font


func text(r: Rect2, s: String, size: int, c: Color, halign := HORIZONTAL_ALIGNMENT_LEFT, is_bold := false, centre_v := false) -> void:
	var f: Font = _font_for(is_bold, size)
	if f == title:
		size = int(size * TITLE_SCALE)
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
	var bg := GOLD if primary else (FELT2 if selected else Color(0.120, 0.241, 0.260, 0.85))
	if _pressed_id == id:
		bg = bg.lightened(0.12)
	draw_rect(r, bg)
	frame(r, GOLD if (primary or selected) else LINE, 2.0 if selected else 1.0)
	text(r, label, size, INK if primary else BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	hit(r, id)


# ------------------------------------------------------------------------------ frame

## Test runs (OTUKEN_PERF): microseconds spent per HUD section, summed until read.
var prof := {}
var _mark_t := 0
var _mark_last := ""


func _mark(name: String) -> void:
	var now := Time.get_ticks_usec()
	prof[_mark_last] = prof.get(_mark_last, 0) + now - _mark_t
	_mark_t = now
	_mark_last = name


func _draw() -> void:
	var t0 := Time.get_ticks_usec()
	_draw_all()
	prof["TOTAL draw"] = prof.get("TOTAL draw", 0) + Time.get_ticks_usec() - t0


func _draw_all() -> void:
	_layout()
	_hits.clear()
	_signup_drawn = false
	_fields_drawn.clear()
	if main == null:
		return
	match main.state:
		main.State.MENU: _draw_menu()
		main.State.LOADING: _draw_loading()
		main.State.PLAYING:
			_draw_hud()
			if main.tutorial != null:
				_draw_tutorial()
			if hero_pick:
				_draw_hero_pick()   # over the live game: the match goes on while you choose
		main.State.PAUSED:
			_draw_hud()
			_draw_pause()
		main.State.ENDED: _draw_end()
	if Settings.perf > 0:
		_draw_perf()
	if _mark_last != "":
		_mark("")
	if _signup_box != null and not _signup_drawn:
		_signup_box.visible = false
	for k in _fields:
		if not _fields_drawn.has(k):
			_fields[k].visible = false
	if panel != "" and main.state != main.State.PLAYING and main.state != main.State.LOADING \
			and (main.state != main.State.MENU or login_gate() == "" or panel == "avatar"):
		_draw_panel()
	else:
		if _fb_box != null:
			_fb_box.visible = false
		if _ip_box != null:
			_ip_box.visible = false
		if _pass_box != null:
			_pass_box.visible = false
		if _name_box != null:
			_name_box.visible = false


## Loading: a dark screen with the mode and map name and a progress bar, so the player never
## watches the map being put together.
func _draw_loading() -> void:
	draw_rect(Rect2(0, 0, vw, vh), NIGHT)
	var m: Dictionary = Maps.get_map(Maps.current)
	var cy := vh * 0.42
	text(Rect2(0, cy - 70, vw, 40), Loc.upper(Maps.txt(m, "mode_name")), 30, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	text(Rect2(0, cy - 30, vw, 24), Maps.txt(m, "name"), 16, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true)
	var bw := minf(520.0, vw * 0.6)
	var r := Rect2((vw - bw) * 0.5, cy + 20, bw, 10)
	var p := clampf(main.load_progress, 0.0, 1.0)
	draw_rect(r, Color(0.120, 0.224, 0.240))
	draw_rect(Rect2(r.position, Vector2(r.size.x * p, r.size.y)), GOLD)
	frame(r, LINE, 1.0)
	text(Rect2(r.position.x, r.end.y + 10, bw, 18), "%s  %d%%" % [Loc.t("loading"), roundi(p * 100.0)], 13, ASH, HORIZONTAL_ALIGNMENT_CENTER, true)


# ------------------------------------------------------------------------------ home screen
# Laid out like a modern hero shooter's home: the chosen hero stands large in the steppe scene,
# a thin top bar holds the tabs, the hero's name and kit sit bottom left, and everything needed
# to start a match is stacked in one column bottom right, ending in a big PLAY button (Enter).
# H hides the interface. The Heroes tab is the full roster with every ability explained.

var menu_tab := "home"          ## "home" or "heroes"
var ui_hidden := false
var _hero_seen := ""
var _hero_t := 0.0
const BAR_H := 56.0


func _draw_menu() -> void:
	var gate := login_gate()
	if gate != "":
		_draw_gate(gate)
		return
	var hero: Dictionary = main.chosen
	if _hero_seen != hero.key:
		_hero_seen = hero.key
		_hero_t = _now()
	if ui_hidden:
		text(Rect2(safe.position.x + 20, safe.end.y - 30, 300, 18), Loc.t("show_hint"), 12, Color(BONE, 0.5), HORIZONTAL_ALIGNMENT_LEFT, true)
		hit(Rect2(0, 0, vw, vh), "ui_show")
		main.menu_hero_vx = 0.5
		return
	if menu_tab == "heroes":
		_draw_heroes_page()
	elif menu_tab == "stats":
		_draw_stats_page()
	elif menu_tab == "play":
		_draw_play_page()
	else:
		_draw_home()
	_top_bar()


# ------------------------------------------------------------------------------ sign-in gate (#43)
# Online builds need an account to play. The login page offers Google (Apple once it is set up);
# the first sign-in makes the account, and the sign-up page then asks for the name other players
# see and an avatar. Both pages stand over the steppe scene with the hero on the right.

var _signup_box: LineEdit
var _signup_drawn := false
var _runes := ""

## "login", "signup" or "" (signed in): which gate page the menu shows instead of the home screen.
func login_gate() -> String:
	if not Backend.configured() or Accounts.inst == null:
		return ""   # builds without a backend play offline
	var force := OS.get_environment("OTUKEN_LOGIN")   # tests: "login" or "signup" shows that page
	if force != "":
		return force
	if main._autotest or OS.get_environment("OTUKEN_SHOTS") != "" or OS.get_environment("OTUKEN_NET") != "":
		return ""
	var a := Accounts.inst
	if not _acc_hooked:
		_acc_hooked = true
		a.changed.connect(_on_account_changed)
	if not Accounts.signed_in() or not a.profile_ready:
		return "login"
	return "signup" if a.new_player else ""


func _draw_gate(page: String) -> void:
	_gate_backdrop()
	if not _gate_forced:   # tests: OTUKEN_GATE_MODE=email|check|forgot|reset, OTUKEN_EMAIL_TAB=up
		_gate_forced = true
		_gate_mode = OS.get_environment("OTUKEN_GATE_MODE")
		_email_tab = "up" if OS.get_environment("OTUKEN_EMAIL_TAB") == "up" else "in"
		if _gate_mode in ["check", "reset"]:
			Accounts.inst.pending_email = "rider@example.com"
	if page == "signup":
		_gate_mode = ""
	var ts := 1.12 if touch_mode else 1.0
	var cw := minf(470.0 * ts, safe.size.x * 0.5)
	var x0 := safe.position.x + maxf(40.0, safe.size.x * 0.06)
	# the name of the game, carved; smaller, without the line under it, when the card is tall
	var card_h := _gate_card_h(page) * ts
	var big := 78 if vh > 600 and not touch_mode else 56
	var tag := true
	if big + 70.0 + card_h > safe.size.y - 70.0:
		big = 44
		tag = false
	var logo_h := float(big) + (70.0 if tag else 26.0)
	var y := maxf(safe.position.y + 40.0, (vh - logo_h - card_h - 24.0) * 0.5)
	if _emblem == null:
		_emblem = load("res://assets/app_icon/logo_256.png")
	draw_texture_rect(_emblem, Rect2(x0, y + 4, big * 0.9, big * 0.9), false)
	text(Rect2(x0 + big + 12, y, cw, big), "ÖTÜKEN", big, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	y += big + 14.0
	_rule(Vector2(x0, y), cw)
	if tag:
		text_wrap(Rect2(x0, y + 12, cw, 40), Loc.t("login_tag"), 15, Color(BONE, 0.85))
		y += 56.0
	else:
		y += 12.0
	var card := Rect2(x0, y, cw, card_h)
	draw_rect(card, Color(0.05, 0.11, 0.12, 0.88))
	frame(card, LINE)
	draw_rect(Rect2(card.position, Vector2(cw, 3)), GOLD)
	hit(card, "gate:none")
	if page == "signup":
		_draw_signup(card, ts)
	else:
		match _gate_mode:
			"email": _draw_email(card, ts)
			"check": _draw_check(card, ts)
			"forgot": _draw_forgot(card, ts)
			"reset": _draw_reset(card, ts)
			_: _draw_login(card, ts)
	# language and (PC) quit, top right under the frieze
	var fs := 16 if touch_mode else 14
	var bh := 44.0 if touch_mode else 36.0
	var rx := safe.end.x - 28.0
	var items := [["lang", Loc.t("lang_button")]]
	if not OS.has_feature("mobile"):
		items.push_front(["login:quit", Loc.t("login_quit")])
	for it in items:
		var bw := bold.get_string_size(it[1], HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x + 34.0
		rx -= bw
		_sbutton(Rect2(rx, safe.position.y + 50, bw, bh), it[1], it[0], false, fs)
		rx -= 10.0


## A painted night over the steppe that fills the whole screen on any shape: sky, stars,
## two ridges of hills, the emblem on the right, embers rising, and Orkhon runes along the edges.
## It is opaque, so no horizon or seams of the 3D scene show through.
func _gate_backdrop() -> void:
	var now := _now()
	# sky: deep night at the top, a teal glow at the horizon
	var hz := vh * 0.68
	_grad(Rect2(0, 0, vw, hz), Color(0.015, 0.035, 0.055), Color(0.07, 0.17, 0.2))
	draw_rect(Rect2(0, hz, vw, vh - hz), Color(0.02, 0.05, 0.06))
	# stars
	for i in 140:
		var h1 := fposmod(sin(i * 91.17) * 43758.5453, 1.0)
		var h2 := fposmod(sin(i * 37.71) * 24634.6345, 1.0)
		var tw := 0.5 + 0.5 * sin(now * (0.8 + h2 * 2.0) + i)
		draw_circle(Vector2(h1 * vw, h2 * h2 * hz * 0.9), 0.6 + h2 * 1.3, Color(0.9, 0.93, 1.0, 0.15 + 0.55 * tw * (1.0 - h2 * 0.6)))
	# hills: a far pale ridge and a near dark one
	for layer in 2:
		var pts := PackedVector2Array()
		var base := hz - (vh * 0.06 if layer == 0 else -vh * 0.03)
		var amp := vh * (0.09 if layer == 0 else 0.07)
		var n := 48
		for i in n + 1:
			var x := vw * i / float(n)
			var u := x / maxf(vw, 1.0)
			var y := base - amp * (0.55 * sin(u * 7.0 + layer * 2.1) + 0.3 * sin(u * 17.0 + 1.3 + layer) + 0.15 * sin(u * 41.0))
			pts.append(Vector2(x, y))
		pts.append(Vector2(vw, vh))
		pts.append(Vector2(0, vh))
		draw_colored_polygon(pts, Color(0.05, 0.12, 0.14) if layer == 0 else Color(0.02, 0.055, 0.065))
	# the emblem, large and quiet, on the right
	if _emblem == null:
		_emblem = load("res://assets/app_icon/logo_256.png")
	# centred in the space right of the card (same sums as _draw_gate), sized to fit any screen shape
	var ts := 1.12 if touch_mode else 1.0
	var card_r := safe.position.x + maxf(40.0, safe.size.x * 0.06) + minf(470.0 * ts, safe.size.x * 0.5)
	var free := Rect2(card_r + 40.0, safe.position.y + 110.0, safe.end.x - 40.0 - (card_r + 40.0), safe.size.y - 170.0)
	var es := minf(minf(free.size.x, free.size.y) * 0.82, 520.0)
	if es >= 140.0:
		var ec := free.get_center()
		for g in 14:   # a soft halo: many faint rings read as one glow
			draw_circle(ec, es * (0.5 + g * 0.045), Color(0.45, 0.75, 0.8, 0.012))
		draw_texture_rect(_emblem, Rect2(ec - Vector2(es, es) * 0.5, Vector2(es, es)), false, Color(1, 1, 1, 0.92))
	# shade under the card so its text reads (a smooth gradient, no edges)
	_grad(Rect2(0, 0, vw * 0.62, vh), Color(0.0, 0.02, 0.03, 0.55), Color(0.0, 0.02, 0.03, 0.0), false)
	# embers
	for i in 46:
		var h1 := fposmod(sin(i * 12.9898) * 43758.5453, 1.0)
		var h2 := fposmod(sin(i * 78.233) * 12543.137, 1.0)
		var speed := 18.0 + h2 * 46.0
		var py := vh + 20.0 - fposmod(now * speed + h1 * 900.0, vh + 60.0)
		var px := h1 * vw + sin(now * (0.4 + h2) + i) * 18.0
		var life := clampf((vh - py) / vh, 0.0, 1.0)
		var a := (0.15 + 0.5 * h2) * (1.0 - life * 0.8) * (0.7 + 0.3 * sin(now * 3.0 + i))
		draw_circle(Vector2(px, py), 1.1 + h2 * 1.8, Color(1.0, 0.6 + 0.2 * h1, 0.25, a))
	# rune friezes
	if _runes == "":
		for i in 73:
			_runes += char(0x10C00 + (i * 11) % 73) + "  "
	var fs := 20
	var rw := title.get_string_size(_runes, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
	var off := fposmod(now * 14.0, rw)
	for row in [[safe.position.y + 10.0, 1.0], [safe.end.y - 34.0, -1.0]]:
		var yy: float = row[0]
		var dir: float = row[1]
		var sx := -off if dir > 0 else off - rw
		draw_line(Vector2(0, yy - 4), Vector2(vw, yy - 4), Color(GOLD, 0.14))
		draw_line(Vector2(0, yy + 28), Vector2(vw, yy + 28), Color(GOLD, 0.14))
		var x := sx
		while x < vw:
			draw_string(title, Vector2(x, yy + 20), _runes, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, Color(GOLD, 0.2))
			x += rw


## A gold rule with a diamond in the middle.
func _rule(p: Vector2, w: float) -> void:
	draw_line(p, p + Vector2(w * 0.5 - 9, 0), Color(GOLD, 0.6), 1.5)
	draw_line(p + Vector2(w * 0.5 + 9, 0), p + Vector2(w, 0), Color(GOLD, 0.6), 1.5)
	var c := p + Vector2(w * 0.5, 0)
	draw_colored_polygon(PackedVector2Array([c + Vector2(0, -5), c + Vector2(6, 0), c + Vector2(0, 5), c + Vector2(-6, 0)]), GOLD)


func _draw_login(card: Rect2, ts: float) -> void:
	var a := Accounts.inst
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var y := card.position.y + 22.0
	text(Rect2(x, y, w, 34), Loc.t("login_title"), 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 54.0
	var bh := 54.0 * ts
	var waiting := a.status == Loc.t("acc_browser")
	if a.busy or waiting:
		_spinner(Vector2(x + 20, y + bh * 0.5), 14.0)
		text_wrap(Rect2(x + 48, y + 6, w - 48, bh), Loc.t("login_wait") if a.busy else a.status, 15, BONE)
		y += bh + 14.0
		if waiting:
			button(Rect2(x, y, w, 44 * ts), Loc.t("login_cancel"), "login:cancel", false, 15)
		y += bh + 14.0
	else:
		_provider_button(Rect2(x, y, w, bh), "google", Loc.t("login_google"), true)
		y += bh + 12.0
		_provider_button(Rect2(x, y, w, bh), "apple", Loc.t("login_apple"), false)
		y += bh + 8.0
		var ow := font.get_string_size(Loc.t("login_or"), HORIZONTAL_ALIGNMENT_LEFT, -1, 12).x + 20.0
		draw_line(Vector2(x, y + 10), Vector2(x + (w - ow) * 0.5, y + 10), LINE)
		draw_line(Vector2(x + (w + ow) * 0.5, y + 10), Vector2(x + w, y + 10), LINE)
		text(Rect2(x, y, w, 20), Loc.t("login_or"), 12, ASH, HORIZONTAL_ALIGNMENT_CENTER, false, true)
		y += 28.0
		var er := Rect2(x, y, w, 46 * ts)
		draw_rect(er, Color(BONE, 0.1 if _hover(er) else 0.04))
		frame(er, Color(BONE, 0.35))
		var ec := er.position + Vector2(er.size.y * 0.5 + 8, er.size.y * 0.5)
		var env := Rect2(ec - Vector2(11, 8), Vector2(22, 16))
		frame(env, BONE, 1.6)
		draw_polyline(PackedVector2Array([env.position, ec + Vector2(0, 2), Vector2(env.end.x, env.position.y)]), BONE, 1.6)
		text(Rect2(er.position.x + er.size.y + 14, er.position.y, w, er.size.y), Loc.t("login_email"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		hit(er, "gate:email")
		y += 46 * ts + 14.0
	if a.status != "" and not waiting:
		var col := RED if a.status != Loc.t("acc_offline_now") else GOLD
		y += text_wrap(Rect2(x, y, w, 40), a.status, 13, col) + 6.0
		if a.refresh != "" and not a.busy:
			button(Rect2(x, y, w, 40 * ts), Loc.t("login_retry"), "login:retry", false, 14)
			y += 40 * ts + 8.0
	y = maxf(y, card.end.y - 92.0)
	text_wrap(Rect2(x, y, w, 40), Loc.t("login_new"), 13, ASH)
	_legal_line(Vector2(x, card.end.y - 34.0), w)


## Google's white button with its four-colour G; Apple's black one (shown as coming soon until the
## Apple developer account and Supabase's Apple provider are set up).
func _provider_button(r: Rect2, which: String, label: String, enabled: bool) -> void:
	var google := which == "google"
	var bg := Color(1, 1, 1) if google else Color(0.02, 0.02, 0.02)
	if enabled and _hover(r):
		bg = bg.darkened(0.06) if google else bg.lightened(0.08)
	if _pressed_id == "login:" + which:
		bg = bg.darkened(0.12)
	if not enabled:
		bg = Color(bg, 0.55)
	draw_rect(r, bg)
	if not google:
		frame(r, Color(BONE, 0.3))
	var c := r.position + Vector2(r.size.y * 0.5 + 8, r.size.y * 0.5)
	var rad := r.size.y * 0.2
	if google:
		var wv := rad * 0.42
		draw_arc(c, rad, deg_to_rad(-40), deg_to_rad(45), 12, Color(0.26, 0.52, 0.96), wv)
		draw_arc(c, rad, deg_to_rad(45), deg_to_rad(135), 12, Color(0.20, 0.66, 0.33), wv)
		draw_arc(c, rad, deg_to_rad(135), deg_to_rad(215), 12, Color(0.98, 0.74, 0.02), wv)
		draw_arc(c, rad, deg_to_rad(215), deg_to_rad(320), 12, Color(0.92, 0.26, 0.21), wv)
		draw_rect(Rect2(c.x, c.y - wv * 0.5, rad + wv * 0.5, wv), Color(0.26, 0.52, 0.96))
	else:
		# a simple apple: body, bite and leaf
		var col := Color(BONE, 0.9 if enabled else 0.5)
		draw_circle(c + Vector2(-rad * 0.32, rad * 0.15), rad * 0.62, col)
		draw_circle(c + Vector2(rad * 0.32, rad * 0.15), rad * 0.62, col)
		draw_circle(c + Vector2(rad * 0.95, -rad * 0.05), rad * 0.38, bg)
		draw_colored_polygon(PackedVector2Array([c + Vector2(0.05, -0.55) * rad, c + Vector2(0.55, -1.15) * rad, c + Vector2(0.15, -1.05) * rad]), col)
	var tc := Color(0.13, 0.13, 0.13) if google else Color(BONE, 1.0 if enabled else 0.55)
	text(Rect2(r.position.x + r.size.y + 14, r.position.y, r.size.x - r.size.y - 20, r.size.y), label, 16, tc, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	if not enabled:
		var tag := Loc.t("login_soon")
		var tw := bold.get_string_size(tag, HORIZONTAL_ALIGNMENT_LEFT, -1, 11).x + 14.0
		var tr := Rect2(r.end.x - tw - 12, r.position.y + (r.size.y - 20) * 0.5, tw, 20)
		draw_rect(tr, Color(GOLD, 0.85))
		text(tr, tag, 11, INK, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	else:
		hit(r, "login:" + which)


## "By continuing you accept the Terms and the Privacy Policy", with both links tappable.
func _legal_line(p: Vector2, w: float) -> void:
	var fs := 12
	var parts := [[Loc.t("login_legal"), ""], [Loc.t("login_terms"), "login:terms"], [Loc.t("login_and"), ""],
		[Loc.t("login_privacy"), "login:privacy"], [Loc.t("login_legal_end"), ""]]
	var x := p.x
	var y := p.y
	for part in parts:
		var s: String = part[0]
		if s == "":
			continue
		var sw := font.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		var space := font.get_string_size(" ", HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		if s == "." :
			x -= space
		elif x + sw > p.x + w:
			x = p.x
			y += 16.0
		var link: String = part[1]
		var col := GOLD if link != "" else ASH
		draw_string(font, Vector2(x, y + font.get_ascent(fs)), s, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, col)
		if link != "":
			draw_line(Vector2(x, y + font.get_ascent(fs) + 2), Vector2(x + sw, y + font.get_ascent(fs) + 2), Color(GOLD, 0.6))
			hit(Rect2(x - 4, y - 6, sw + 8, 26), link)
		x += sw + space


func _spinner(c: Vector2, r: float) -> void:
	var a := _now() * 5.0
	draw_arc(c, r, 0, TAU, 32, Color(BONE, 0.15), 3.0)
	draw_arc(c, r, a, a + 1.8, 16, GOLD, 3.0)


func _draw_signup(card: Rect2, ts: float) -> void:
	var a := Accounts.inst
	_signup_drawn = true
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var y := card.position.y + 22.0
	text(Rect2(x, y, w, 34), Loc.t("signup_title"), 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 42.0
	if a.email != "":
		text(Rect2(x, y, w, 18), Loc.t("signup_as") % a.email, 13, ASH, HORIZONTAL_ALIGNMENT_LEFT, false)
	y += 30.0
	# avatar: tap to choose
	var ar := 34.0 * ts
	Avatars.draw(self, Settings.avatar, Vector2(x + ar, y + ar), ar, GOLD, 2.5)
	hit(Rect2(x, y, ar * 2, ar * 2), "panel:avatar")
	button(Rect2(x + ar * 2 + 16, y + ar - 22, w - ar * 2 - 16, 44), Loc.t("avatar_pick"), "panel:avatar", false, 14)
	y += ar * 2 + 18.0
	# the name
	text(Rect2(x, y, w, 18), Loc.t("set_name"), 13, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 22.0
	if _signup_box == null:
		_signup_box = LineEdit.new()
		_signup_box.max_length = 20
		_signup_box.add_theme_font_override("font", bold)
		_signup_box.add_theme_font_size_override("font_size", 20)
		var sb := StyleBoxFlat.new()
		sb.bg_color = Color(0.02, 0.06, 0.07, 0.9)
		sb.border_color = Color(GOLD, 0.7)
		sb.set_border_width_all(1)
		sb.content_margin_left = 14
		sb.content_margin_right = 14
		_signup_box.add_theme_stylebox_override("normal", sb)
		var sf := sb.duplicate()
		sf.set_border_width_all(2)
		_signup_box.add_theme_stylebox_override("focus", sf)
		_signup_box.text = _suggest_name()
		_signup_box.text_submitted.connect(func(_t: String) -> void: on_panel_button("signup:go"))
		add_child(_signup_box)
	_signup_box.visible = panel == ""
	_signup_box.position = Vector2(x, y)
	_signup_box.size = Vector2(w, 48 * ts)
	y += 48 * ts + 8.0
	var ok := Accounts.valid_name(_signup_box.text.strip_edges())
	if a.status != "":
		y += text_wrap(Rect2(x, y, w, 40), a.status, 12, RED) + 4.0
	else:
		y += text_wrap(Rect2(x, y, w, 40), Loc.t("signup_intro"), 12, ASH if ok else RED) + 4.0
	var gr := Rect2(x, card.end.y - 24.0 - 56.0 * ts - 30.0, w, 56.0 * ts)
	if a.busy:
		draw_rect(gr, Color(GOLD, 0.5))
		_spinner(gr.position + Vector2(30, gr.size.y * 0.5), 12.0)
		text(gr, Loc.t("login_wait"), 18, INK, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	else:
		button(gr, Loc.t("signup_go"), "signup:go", true, 20)
	var ow := bold.get_string_size(Loc.t("acc_out"), HORIZONTAL_ALIGNMENT_LEFT, -1, 12).x + 20.0
	var orr := Rect2(card.end.x - 28 - ow, card.end.y - 30, ow, 22)
	text(orr, Loc.t("acc_out"), 12, ASH, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	hit(orr, "signup:out")


## A starting name for the sign-up box: this device's name, else the start of the email, made valid.
func _suggest_name() -> String:
	for s in [Settings.player_name, Accounts.inst.email.get_slice("@", 0) if Accounts.inst != null else ""]:
		var out := ""
		for ch in String(s):
			if Accounts.valid_name("aa" + ch):
				out += ch
		out = out.left(20)
		if out.length() >= 3:
			return out
	return ""


# ------------------------------------------------------------------ email sign-in and sign-up
# Pages inside the login gate (_gate_mode): "email" (sign in / sign up tabs), "check" (confirm the
# email: the link, or the code once the template has one), "forgot" and "reset" (a code by email,
# then a new password).

var _gate_mode := ""
var _email_tab := "in"
var _resend_at := 0.0
var _fields := {}
var _fields_drawn := {}
var _acc_hooked := false
var _gate_forced := false


func _gate_card_h(page: String) -> float:
	if page == "signup":
		return 400.0
	match _gate_mode:
		"email": return 470.0 if _email_tab == "up" else 420.0
		"check": return 420.0
		"forgot": return 340.0
		"reset": return 450.0
	return 420.0


## Moves between the email pages when an answer comes back.
func _on_account_changed() -> void:
	var a := Accounts.inst
	if _gate_mode == "email" and a.pending_email != "" and (a.notice != "" or a.status == Loc.t("em_not_confirmed")):
		_gate_mode = "check"
		_resend_at = _now() + 60.0
		_clear_field("code")
	elif _gate_mode == "forgot" and a.notice != "":
		_gate_mode = "reset"
		_clear_field("code")
	if Accounts.signed_in():
		_gate_mode = ""
		for k in _fields:
			if k != "email":
				_clear_field(k)


func _clear_field(key: String) -> void:
	if _fields.has(key):
		_fields[key].text = ""


func _field_text(key: String) -> String:
	return _fields[key].text.strip_edges() if _fields.has(key) else ""


func _box_style(border: int) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = Color(0.02, 0.06, 0.07, 0.9)
	sb.border_color = Color(GOLD, 0.7 if border == 1 else 1.0)
	sb.set_border_width_all(border)
	sb.content_margin_left = 14
	sb.content_margin_right = 14
	return sb


## A text box drawn this frame (boxes not drawn are hidden after the frame).
func _field(key: String, r: Rect2, secret := false, kind := LineEdit.KEYBOARD_TYPE_DEFAULT) -> LineEdit:
	var e: LineEdit = _fields.get(key)
	if e == null:
		e = LineEdit.new()
		e.secret = secret
		e.virtual_keyboard_type = kind
		e.add_theme_font_override("font", font)
		e.add_theme_font_size_override("font_size", 18)
		e.add_theme_stylebox_override("normal", _box_style(1))
		e.add_theme_stylebox_override("focus", _box_style(2))
		e.text_submitted.connect(func(_t: String) -> void: _gate_submit())
		add_child(e)
		_fields[key] = e
	e.visible = panel == ""
	e.position = r.position
	e.size = r.size
	_fields_drawn[key] = true
	return e


## A gold label over a text box; returns the y under the box.
func _labeled(key: String, label: String, x: float, y: float, w: float, g: float, secret := false, kind := LineEdit.KEYBOARD_TYPE_DEFAULT) -> float:
	text(Rect2(x, y, w, 16), label, 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	_field(key, Rect2(x, y + 19, w, 42 * g), secret, kind)
	return y + 19 + 42 * g + 10


## The status (red) or good news (gold) under the boxes; returns the new y.
func _gate_message(x: float, y: float, w: float) -> float:
	var a := Accounts.inst
	if a.status != "":
		return y + text_wrap(Rect2(x, y, w, 40), a.status, 12, RED) + 6.0
	if a.notice != "":
		return y + text_wrap(Rect2(x, y, w, 40), a.notice, 12, GOLD) + 6.0
	return y


## The big button at the bottom of a card, a spinner in it while waiting.
func _gate_go(r: Rect2, label: String, id: String) -> void:
	if Accounts.inst.busy:
		draw_rect(r, Color(GOLD, 0.5))
		_spinner(r.position + Vector2(28, r.size.y * 0.5), 11.0)
		text(r, Loc.t("login_wait"), 17, INK, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	else:
		button(r, label, id, true, 18)


func _gate_head(card: Rect2, title_s: String, back := true) -> float:
	var x := card.position.x + 28.0
	text(Rect2(x, card.position.y + 22, card.size.x - 150, 34), title_s, 26, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	if back:
		var bw := bold.get_string_size(Loc.t("em_back"), HORIZONTAL_ALIGNMENT_LEFT, -1, 13).x + 20.0
		var br := Rect2(card.end.x - 20 - bw, card.position.y + 20, bw, 32)
		if _hover(br):
			draw_rect(br, Color(BONE, 0.06))
		text(br, Loc.t("em_back"), 13, ASH, HORIZONTAL_ALIGNMENT_CENTER, true, true)
		hit(br, "gate:back")
	return card.position.y + 70.0


func _draw_email(card: Rect2, g: float) -> void:
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var up := _email_tab == "up"
	var y := _gate_head(card, Loc.t("em_title_up" if up else "em_title_in"))
	var tw := (w - 8.0) / 2.0
	button(Rect2(x, y, tw, 38 * g), Loc.t("em_tab_in"), "gate:tab:in", false, 14, not up)
	button(Rect2(x + tw + 8, y, tw, 38 * g), Loc.t("em_tab_up"), "gate:tab:up", false, 14, up)
	y += 38 * g + 16
	y = _labeled("email", Loc.t("em_email"), x, y, w, g, false, LineEdit.KEYBOARD_TYPE_EMAIL_ADDRESS)
	y = _labeled("pw", Loc.t("em_pw"), x, y, w, g, true, LineEdit.KEYBOARD_TYPE_PASSWORD)
	if up:
		y = _labeled("pw2", Loc.t("em_pw2"), x, y, w, g, true, LineEdit.KEYBOARD_TYPE_PASSWORD)
	_gate_message(x, y, w)
	var bh := 52.0 * g
	var by := card.end.y - 22.0 - bh - (0.0 if up else 30.0)
	_gate_go(Rect2(x, by, w, bh), Loc.t("em_go_up" if up else "em_go_in"), "gate:submit")
	if not up:
		var fr := Rect2(x, by + bh + 6, w, 22)
		text(fr, Loc.t("em_forgot"), 13, GOLD, HORIZONTAL_ALIGNMENT_CENTER, false, true)
		hit(fr, "gate:forgot")


func _draw_check(card: Rect2, g: float) -> void:
	var a := Accounts.inst
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var y := _gate_head(card, Loc.t("em_check_title"))
	y += text_wrap(Rect2(x, y, w, 40), Loc.t("em_sent") % a.pending_email, 14, BONE) + 6.0
	y += text_wrap(Rect2(x, y, w, 60), Loc.t("em_check_how"), 12, ASH) + 12.0
	text(Rect2(x, y, w, 16), Loc.t("em_code"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	_field("code", Rect2(x, y + 19, w - 138, 42 * g), false, LineEdit.KEYBOARD_TYPE_NUMBER)
	button(Rect2(x + w - 130, y + 19, 130, 42 * g), Loc.t("em_verify"), "gate:verify", false, 14)
	y += 19 + 42 * g + 10
	if a.notice == "" or a.status != "":
		_gate_message(x, y, w)
	var bh := 52.0 * g
	var by := card.end.y - 22.0 - bh - 30.0
	_gate_go(Rect2(x, by, w, bh), Loc.t("em_confirmed"), "gate:confirmed")
	var left := ceili(_resend_at - _now())
	var rr := Rect2(x, by + bh + 6, w, 22)
	if left > 0:
		text(rr, Loc.t("em_resend_wait") % left, 13, ASH, HORIZONTAL_ALIGNMENT_CENTER, false, true)
	else:
		text(rr, Loc.t("em_resend"), 13, GOLD, HORIZONTAL_ALIGNMENT_CENTER, false, true)
		hit(rr, "gate:resend")


func _draw_forgot(card: Rect2, g: float) -> void:
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var y := _gate_head(card, Loc.t("em_reset_title"))
	y += text_wrap(Rect2(x, y, w, 40), Loc.t("em_reset_how"), 13, ASH) + 12.0
	y = _labeled("email", Loc.t("em_email"), x, y, w, g, false, LineEdit.KEYBOARD_TYPE_EMAIL_ADDRESS)
	_gate_message(x, y, w)
	var bh := 52.0 * g
	_gate_go(Rect2(x, card.end.y - 22.0 - bh, w, bh), Loc.t("em_send_code"), "gate:sendreset")


func _draw_reset(card: Rect2, g: float) -> void:
	var a := Accounts.inst
	var x := card.position.x + 28.0
	var w := card.size.x - 56.0
	var y := _gate_head(card, Loc.t("em_reset_title"))
	y += text_wrap(Rect2(x, y, w, 40), Loc.t("em_reset_sent") % a.pending_email, 14, BONE) + 12.0
	y = _labeled("code", Loc.t("em_code"), x, y, w, g, false, LineEdit.KEYBOARD_TYPE_NUMBER)
	y = _labeled("newpw", Loc.t("em_new_pw"), x, y, w, g, true, LineEdit.KEYBOARD_TYPE_PASSWORD)
	if a.status != "":
		_gate_message(x, y, w)
	var bh := 52.0 * g
	_gate_go(Rect2(x, card.end.y - 22.0 - bh, w, bh), Loc.t("em_set_pw"), "gate:reset")


## Enter in a box, or the big button: does what the page is for. Simple checks first, here.
func _gate_submit() -> void:
	var a := Accounts.inst
	if a == null or a.busy:
		return
	var em := _field_text("email")
	match _gate_mode:
		"email":
			var pw: String = _fields["pw"].text if _fields.has("pw") else ""
			if not em.contains("@") or not em.contains("."):
				a.status = Loc.t("em_invalid")
			elif _email_tab == "up":
				var pw2: String = _fields["pw2"].text if _fields.has("pw2") else ""
				if pw.length() < 8:
					a.status = Loc.t("em_pw_short")
				elif pw != pw2:
					a.status = Loc.t("em_pw_differ")
				else:
					a.email_sign_up(em, pw)
			elif pw == "":
				a.status = Loc.t("em_bad_login")
			else:
				a.email_sign_in(em, pw)
		"check":
			if _field_text("code") != "":
				a.email_verify(_field_text("code"))
			else:
				a.confirmed_sign_in()
		"forgot":
			if not em.contains("@"):
				a.status = Loc.t("em_invalid")
			else:
				a.email_forgot(em)
		"reset":
			var npw: String = _fields["newpw"].text if _fields.has("newpw") else ""
			if npw.length() < 8:
				a.status = Loc.t("em_pw_short")
			elif _field_text("code") == "":
				a.status = Loc.t("em_code_bad")
			else:
				a.email_verify(_field_text("code"), "recovery", npw)


## Your statistics (#21): career tiles on the left, each hero's record and each mode's on the right.
## Readable on phones: big numbers, few columns, everything on one screen.
func _draw_stats_page() -> void:
	Stats.load_all()
	var c: Dictionary = Stats.career
	main.menu_hero_vx = 0.5
	draw_rect(Rect2(0, 0, vw, vh), Color(NIGHT, 0.9))
	var L := safe.position.x + 28.0
	var T := safe.position.y + BAR_H + 16.0
	var R := safe.end.x - 28.0
	var lw := minf(560.0, (R - L) * 0.5)
	text(Rect2(L, T, lw, 18), Loc.t("st_career"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	var tiles := [
		[Loc.t("st_matches"), str(c.matches)],
		[Loc.t("st_wins"), str(c.wins)],
		[Loc.t("st_winrate"), Loc.pct(Stats.win_rate(c.wins, c.matches))],
		[Loc.t("st_kills"), str(c.kills)],
		[Loc.t("st_deaths"), str(c.deaths)],
		[Loc.t("st_kd"), Stats.kd(c.kills, c.deaths)],
		[Loc.t("st_assists"), str(c.assists)],
		[Loc.t("st_dealt"), str(c.dealt)],
		[Loc.t("st_healed"), str(c.healed)],
		[Loc.t("st_streak"), str(c.best_streak)],
		[Loc.t("st_time"), Stats.duration(int(c.time))],
		[Loc.t("st_losses"), "%d / %d" % [c.losses, c.draws]],
	]
	var cols := 3
	var tw := (lw - 10.0 * (cols - 1)) / cols
	var th := 74.0
	for i in tiles.size():
		var r := Rect2(L + (i % cols) * (tw + 10.0), T + 24.0 + (i / cols) * (th + 10.0), tw, th)
		draw_rect(r, FELT)
		draw_rect(Rect2(r.position, Vector2(3, r.size.y)), GOLD if i < 3 else LINE)
		text(Rect2(r.position + Vector2(14, 8), Vector2(tw - 20, 16)), tiles[i][0], 11, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(14, 26), Vector2(tw - 20, 40)), tiles[i][1], 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	if int(c.matches) == 0:
		text_wrap(Rect2(L, T + 24.0 + 4 * (th + 10.0), lw, 40), Loc.t("st_none"), 14, ASH)
	# heroes
	var x := L + lw + 36.0
	var w := R - x
	text(Rect2(x, T, w, 18), Loc.t("st_heroes"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	var cols_x := [x + 220.0, x + 300.0, x + 380.0, x + 460.0]
	var heads := [Loc.t("st_matches"), Loc.t("st_winrate"), Loc.t("st_kills"), Loc.t("st_kd")]
	for i in heads.size():
		if cols_x[i] + 70.0 <= R:
			text(Rect2(cols_x[i], T + 22, 76, 14), heads[i], 10, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	var y := T + 40.0
	var top := Stats.most_played()
	for h in GameData.HEROES:
		var d: Dictionary = Stats.heroes.get(h.key, { matches = 0, wins = 0, kills = 0, deaths = 0, time = 0 })
		var r := Rect2(x, y, w, 40)
		draw_rect(r, FELT2 if h.key == top else Color(FELT, 0.7))
		if h.key == top:
			draw_rect(Rect2(r.position, Vector2(3, r.size.y)), GOLD)
		token(h.key, Vector2(x + 22, y + 20), 14, h.color, 1.5)
		text(Rect2(x + 44, y, 170, 40), Loc.upper(String(h.name)) + ("  ★" if h.key == top else ""), 14, BONE if int(d.matches) > 0 else ASH, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		var vals := [str(d.matches), Loc.pct(Stats.win_rate(d.wins, d.matches)), str(d.kills), Stats.kd(d.kills, d.deaths)]
		for i in vals.size():
			if cols_x[i] + 70.0 <= R:
				text(Rect2(cols_x[i], y, 76, 40), vals[i] if int(d.matches) > 0 else "–", 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		y += 44.0
	# modes
	y += 10.0
	text(Rect2(x, y, w, 18), Loc.t("st_modes"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 22.0
	var mw := (w - 8.0 * 4.0) / 5.0
	var mi := 0
	for mk in ["control", "ctf", "escort", "deathmatch", "ffa"]:
		var d: Dictionary = Stats.modes.get(mk, { matches = 0, wins = 0 })
		var r := Rect2(x + mi * (mw + 8.0), y, mw, 58)
		draw_rect(r, Color(FELT, 0.7))
		text(Rect2(r.position + Vector2(8, 6), Vector2(mw - 12, 14)), Loc.t("mode_" + mk), 10, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(8, 22), Vector2(mw - 12, 30)), "%d · %s" % [d.matches, Loc.pct(Stats.win_rate(d.wins, d.matches))], 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		mi += 1


## A vertical (top to bottom) or horizontal gradient over a rectangle.
func _grad(r: Rect2, a: Color, b: Color, vertical := true) -> void:
	var p := PackedVector2Array([r.position, Vector2(r.end.x, r.position.y), r.end, Vector2(r.position.x, r.end.y)])
	var c := PackedColorArray([a, a, b, b]) if vertical else PackedColorArray([a, b, b, a])
	draw_polygon(p, c)


## A parallelogram leaning right by `skew` pixels.
func _slant(r: Rect2, col: Color, skew := 12.0) -> void:
	draw_colored_polygon(PackedVector2Array([r.position + Vector2(skew, 0), Vector2(r.end.x, r.position.y),
		r.end - Vector2(skew, 0), Vector2(r.position.x, r.end.y)]), col)


## Menu buttons are this much bigger on a touch screen (easier to hit with a thumb).
func _ts() -> float:
	return 1.3 if touch_mode else 1.0


func _hover(r: Rect2) -> bool:
	return not touch_mode and r.has_point(mouse_pos)


## A slanted button: gold when primary, felt otherwise; lifts a little under the mouse.
func _sbutton(r: Rect2, label: String, id: String, primary := false, size := 16, selected := false) -> void:
	var col := GOLD if primary else (Color(0.160, 0.281, 0.300, 0.92) if selected else Color(0.080, 0.158, 0.170, 0.82))
	if _hover(r):
		col = col.lightened(0.1)
	if _pressed_id == id:
		col = col.darkened(0.1)
	_slant(r, col, 10.0)
	if selected and not primary:
		_slant(Rect2(r.position.x, r.end.y - 3, r.size.x, 3), GOLD, 1.0)
	text(r, label, size, INK if primary else BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	hit(r, id)


func _top_bar() -> void:
	var T := safe.position.y
	_grad(Rect2(0, 0, vw, T + BAR_H), Color(NIGHT, 0.55), Color(NIGHT, 0.0))   # light: the scene shows right up to the top
	var x := safe.position.x + 24.0
	if menu_tab != "home":
		# a back button where the logo sits (mobile has no Escape key)
		var bw := bold.get_string_size("‹  " + Loc.t("back"), HORIZONTAL_ALIGNMENT_LEFT, -1, 17).x + 36.0
		_sbutton(Rect2(x, T + 6, bw, BAR_H - 12), "‹  " + Loc.t("back"), "tab:home", false, 17)
		x += bw + 24.0
	else:
		if _emblem == null:
			_emblem = load("res://assets/app_icon/logo_256.png")
		draw_texture_rect(_emblem, Rect2(x, T + 9, 38, 38), false)
		text(Rect2(x + 46, T + 12, 160, 34), "ÖTÜKEN", 30, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		x += 46.0 + title.get_string_size("ÖTÜKEN", HORIZONTAL_ALIGNMENT_LEFT, -1, int(30 * TITLE_SCALE)).x + 30.0
	var tfs := 22 if touch_mode else 17   # phones: bigger tabs, and the whole bar height is tappable
	for tab in ["home", "heroes", "stats"]:
		var label := Loc.t("tab_" + tab)
		var w := bold.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, tfs).x + (40.0 if touch_mode else 28.0)
		var r := Rect2(x, T + (2 if touch_mode else 8), w, BAR_H - (4 if touch_mode else 16))
		var on: bool = menu_tab == tab
		if _hover(r) and not on:
			draw_rect(r, Color(BONE, 0.06))
		text(r, label, tfs, BONE if on else ASH, HORIZONTAL_ALIGNMENT_CENTER, true, true)
		if on:
			draw_rect(Rect2(r.position.x + 10, r.end.y - 3, r.size.x - 20, 3), GOLD)
		hit(r, "tab:" + tab)
		x += w + 6.0
	var rx := safe.end.x - 24.0
	for item in [["panel:settings", Loc.t("settings")], ["panel:feedback", Loc.t("feedback")], ["lang", Loc.t("lang_button")]]:
		var fs := 16 if touch_mode else 13
		var w := bold.get_string_size(item[1], HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x + (40.0 if touch_mode else 30.0)
		rx -= w
		_sbutton(Rect2(rx, T + (6 if touch_mode else 13), w, 44 if touch_mode else 30), item[1], item[0], false, fs)
		rx -= 8.0


func _draw_home() -> void:
	var hero: Dictionary = main.chosen
	var k := AbilityData.kit_for(hero)
	var L := safe.position.x + 32.0
	var B := safe.end.y - 26.0
	var now := _now()
	# shade the sides and the floor so text reads over the bright steppe
	_grad(Rect2(0, 0, vw * 0.5, vh), Color(NIGHT, 0.72), Color(NIGHT, 0.0), false)
	_grad(Rect2(vw * 0.62, 0, vw * 0.38, vh), Color(NIGHT, 0.0), Color(NIGHT, 0.62), false)
	_grad(Rect2(0, vh * 0.55, vw, vh * 0.45), Color(NIGHT, 0.0), Color(NIGHT, 0.7))

	# one news card under the bar
	var nr := Rect2(L, safe.position.y + BAR_H + 14, minf(340.0, vw * 0.3), 92)
	draw_rect(nr, Color(0.060, 0.129, 0.140, 0.78))
	draw_rect(Rect2(nr.position, Vector2(4, nr.size.y)), GOLD)
	_slant(Rect2(nr.position + Vector2(14, 12), Vector2(52, 18)), GOLD, 5.0)
	text(Rect2(nr.position + Vector2(14, 12), Vector2(52, 18)), Loc.t("news_tag"), 11, INK, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	text(Rect2(nr.position + Vector2(74, 10), Vector2(nr.size.x - 84, 22)), Loc.t("news_title"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text_wrap(Rect2(nr.position + Vector2(14, 38), Vector2(nr.size.x - 26, 50)), Loc.t("news_body"), 12, ASH)
	if not Settings.tutorial_done:   # new players: one card that offers the practice round (#37)
		var tr := Rect2(nr.position.x, nr.end.y + 10.0, nr.size.x, 96)
		draw_rect(tr, Color(0.060, 0.129, 0.140, 0.86))
		draw_rect(Rect2(tr.position, Vector2(4, tr.size.y)), Color(0.45, 0.95, 0.5))
		text(Rect2(tr.position + Vector2(14, 8), Vector2(tr.size.x - 50, 22)), Loc.t("tut_new"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(tr.position + Vector2(14, 30), Vector2(tr.size.x - 28, 18)), Loc.t("tut_new_sub"), 12, ASH)
		button(Rect2(tr.position.x + 14, tr.end.y - 42, tr.size.x * 0.55, 34), Loc.t("tut_start"), "tut:start", true, 14)
		button(Rect2(tr.end.x - 38, tr.position.y + 6, 30, 26), "×", "tut:dismiss", false, 16)

	# the hero: name sliding in when it changes, title, kit icons (changing hero and the story are on
	# the HEROES page, from the top bar)
	var e := clampf((now - _hero_t) / 0.35, 0.0, 1.0)
	e = 1.0 - pow(1.0 - e, 3.0)
	var ox := -40.0 * (1.0 - e)
	var a := e
	var name_s := Loc.upper(String(hero.name))
	var big := 64 if vw >= 1100 else 52
	while big > 36 and bold.get_string_size(name_s, HORIZONTAL_ALIGNMENT_LEFT, -1, big).x > vw * 0.42:
		big -= 4
	var y := B - 40.0 - (big + 66.0) - 6.0   # stacked up from the bottom edge, no overlaps
	text(Rect2(L + ox, y, 400, 18), Loc.t("health") % [Loc.upper(GameData.txt(k, "role")), int(k.hp)], 13, Color(GOLD, a), HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(L + ox - 3, y + 14, vw * 0.5, big + 10), name_s, big, Color(BONE, a), HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(L + ox, y + big + 30, vw * 0.45, 22), GameData.txt(hero, "title"), 16, Color(ASH, a))
	var iy := y + big + 66.0
	var ix := L
	for slot in AbilityData.SLOTS:
		var r := Rect2(ix, iy, 40, 40)
		draw_rect(r, Color(0.060, 0.129, 0.140, 0.8))
		frame(r, Color(GOLD, 0.45))
		_draw_icon(icon(hero.key, slot), r.get_center(), 26, Color(GOLD, 0.95))
		ix += 46.0
	var ts := _ts()

	# the PLAY button, bottom right; it opens the play page (mode, rival, bots or players)
	var cw := clampf(vw * 0.21, 230.0, 290.0) * (1.08 if touch_mode else 1.0)
	var cx := safe.end.x - 32.0 - cw
	var ph := 78.0 * ts
	var pr := Rect2(cx, B - ph, cw, ph)
	_play_button(pr, Loc.t("play_big"), "tab:play", now)
	var mp := Maps.get_map(main.chosen_map)
	# the mode and map sit just above the button, so OYNA can fill the button itself
	stext(Rect2(pr.position + Vector2(0, -22.0 * ts), Vector2(cw, 18.0 * ts)), "%s  ·  %s" % [Maps.txt(mp, "mode_name"), Maps.txt(mp, "name")], int(13 * ts), BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	if not touch_mode:
		text(Rect2(pr.end.x - 70, pr.position.y + 6, 60, 14), Loc.t("play_hint"), 10, Color(INK, 0.55), HORIZONTAL_ALIGNMENT_RIGHT, true)

	# footer: version and the hide hint
	var foot := "v%s · %s" % [ProjectSettings.get_setting("application/config/version"), main.tech_line]
	if not touch_mode:
		foot += "   ·   " + Loc.t("hide_hint")
	text(Rect2(L, safe.end.y - 18, vw * 0.6, 14), foot, 10, Color(ASH, 0.7))
	# the hero stands between the kit and the play column, a little left of centre
	main.menu_hero_vx = 0.5   # the dais in the middle of the screen
	main.menu_hero_dist = 6.6


## The big gold slanted button with a soft pulse and a shine; the label nearly fills it.
func _play_button(pr: Rect2, label: String, id: String, now: float) -> void:
	var pulse := 0.5 + 0.5 * sin(now * 2.4)
	_slant(pr.grow(3.0 + pulse * 2.0), Color(GOLD, 0.18 + pulse * 0.1), 16.0)
	_sbutton(pr, "", id, true)
	_slant(pr, GOLD.lightened(0.08) if _hover(pr) else GOLD, 16.0)
	var sx := pr.position.x + fmod(now * 260.0, pr.size.x + 400.0) - 200.0   # a shine sweeping across
	if sx > pr.position.x + 16.0 and sx < pr.end.x - 40.0:
		_slant(Rect2(sx, pr.position.y, 26, pr.size.y), Color(1, 1, 1, 0.18), 16.0)
	# the label nearly fills the button: capitals about 70% of its height, never wider than it
	var fs := pr.size.y * 1.2
	var lw := title.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, int(fs * TITLE_SCALE)).x
	if lw > pr.size.x - 40.0:
		fs *= (pr.size.x - 40.0) / lw
	text(Rect2(pr.position + Vector2(0, pr.size.y * 0.04), pr.size), label, int(fs), INK, HORIZONTAL_ALIGNMENT_CENTER, true, true)


## After PLAY: pick the game mode and how to play: against bots (with their strength) or
## against real players (the lobby).
func _draw_play_page() -> void:
	var ts := _ts()
	var now := _now()
	draw_rect(Rect2(0, 0, vw, vh), Color(NIGHT, 0.82))
	var T := safe.position.y + BAR_H + 20.0
	var L := safe.position.x + 32.0
	var W := safe.size.x - 64.0
	text(Rect2(L, T, W, 30), Loc.t("how_play"), int(22 * ts), BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	var top := T + 46.0 * ts
	var gap := 24.0
	var colw := minf((W - gap) / 2.0, 520.0)
	var lx := L + (W - (colw * 2.0 + gap)) / 2.0
	var rx := lx + colw + gap
	# left: the game modes
	_label(Vector2(lx, top + 14), Loc.t("game_mode"))
	var my := top + 24.0
	var rh := 56.0 * ts
	for m: Dictionary in Maps.LIST:
		var r := Rect2(lx, my, colw, rh)
		var on: bool = main.chosen_map == m.key
		draw_rect(r, Color(0.160, 0.281, 0.300, 0.95) if on else (Color(0.100, 0.187, 0.200, 0.9) if _hover(r) else Color(0.060, 0.129, 0.140, 0.85)))
		draw_rect(Rect2(r.position, Vector2(5, r.size.y)), GOLD if on else Color(ASH, 0.4))
		text(Rect2(r.position + Vector2(18, rh * 0.12), Vector2(colw - 28, rh * 0.42)), Loc.upper(Maps.txt(m, "mode_name")), int(17 * ts), BONE if on else ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(18, rh * 0.56), Vector2(colw - 28, rh * 0.34)), Maps.txt(m, "name"), int(12 * ts), GOLD if on else Color(ASH, 0.8), HORIZONTAL_ALIGNMENT_LEFT, true)
		hit(r, "map:" + m.key)
		my += rh + 8.0
	# your hero, picked right here before the match (the same list as the HEROES page)
	_label(Vector2(lx, my + 18), Loc.t("your_hero"))
	var hs := minf(64.0 * ts, (colw - 7.0 * 6.0) / 8.0)
	for i in GameData.HEROES.size():
		var h: Dictionary = GameData.HEROES[i]
		var r := Rect2(lx + i * (hs + 6.0), my + 28.0, hs, hs)
		var sel: bool = h == main.chosen
		draw_rect(r, FELT2 if sel else (Color(0.100, 0.204, 0.220, 0.94) if _hover(r) else FELT))
		frame(r, GOLD if sel else LINE, 2.0 if sel else 1.0)
		token(h.key, r.get_center(), hs * 0.36, h.color if sel else GameData.TEAM_COLOR[h.side])
		hit(r, "hero:%s" % h.key)
	text(Rect2(lx, my + 34.0 + hs, colw, 18), Loc.upper(String(main.chosen.name)) + "  ·  " + Loc.upper(GameData.txt(GameData.kit_of(main.chosen), "role")), int(13 * ts), GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	# right: vs bots (rival strength + the big button), then vs players
	_label(Vector2(rx, top + 14), Loc.t("rival"))
	var dy := top + 24.0
	var dw := (colw - 12.0) / 3.0
	for d in 3:
		_sbutton(Rect2(rx + d * (dw + 6.0), dy, dw, 40 * ts), GameData.difficulty_name(d), "diff:%d" % d, false, int(14 * ts), main.difficulty == d)
	var br := Rect2(rx, dy + 40 * ts + 14, colw, 84 * ts)
	_play_button(br, Loc.t("vs_bots"), "ride", now)
	if not touch_mode:
		text(Rect2(br.end.x - 70, br.position.y + 6, 60, 14), Loc.t("play_hint"), 10, Color(INK, 0.55), HORIZONTAL_ALIGNMENT_RIGHT, true)
	if Maps.get_map(main.chosen_map).mode != "ffa":   # Free-for-all is bots only for now
		_sbutton(Rect2(rx, br.end.y + 16, colw, 60 * ts), Loc.t("vs_players"), "vs_players", false, int(18 * ts))
	main.menu_hero_vx = 0.5
	main.menu_hero_dist = 8.5


## A small section label that stays readable over the bright scene (dark outline).
func _label(base: Vector2, s: String) -> void:
	draw_string_outline(bold, base, s, HORIZONTAL_ALIGNMENT_LEFT, -1, 12, 4, Color(NIGHT, 0.85))
	draw_string(bold, base, s, HORIZONTAL_ALIGNMENT_LEFT, -1, 12, BONE)


func _draw_heroes_page() -> void:
	var L := safe.position.x + 28.0
	var T := safe.position.y + BAR_H + 16.0
	var lw := minf(500.0, vw * 0.4)
	draw_rect(Rect2(0, 0, L + lw + 28.0, vh), Color(NIGHT, 0.88))
	var y := T
	text(Rect2(L, y, lw, 18), Loc.t("choose"), 12, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 22.0
	var cw := (lw - 10.0) / 2.0
	var ch := 54.0
	var list := GameData.HEROES
	for i in list.size():
		var h: Dictionary = list[i]
		var r := Rect2(L + (i % 2) * (cw + 10.0), y + (i / 2) * (ch + 8.0), cw, ch)
		var sel: bool = h == main.chosen
		draw_rect(r, FELT2 if sel else (Color(0.100, 0.204, 0.220, 0.94) if _hover(r) else FELT))
		frame(r, GOLD if sel else LINE, 2.0 if sel else 1.0)
		token(h.key, r.position + Vector2(28, ch / 2.0), 21, h.color if sel else GameData.TEAM_COLOR[h.side])
		text(Rect2(r.position + Vector2(56, 7), Vector2(cw - 62, 24)), Loc.upper(String(h.name)), 18, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(r.position + Vector2(56, 31), Vector2(cw - 62, 18)), Loc.upper(GameData.txt(GameData.kit_of(h), "role")), 11, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		hit(r, "hero:%s" % h.key)
	y += ceilf(list.size() / 2.0) * (ch + 8.0) + 10.0
	if y + 70.0 < safe.end.y - 28.0:
		text_wrap(Rect2(L, y, lw, 80), Loc.t("controls"), 12, ASH)

	# Hero detail panel
	var pw := minf(430.0, vw * 0.33)
	var px := safe.end.x - pw - 24.0
	var py := T
	var ph := safe.end.y - 20.0 - py
	draw_rect(Rect2(px, py, pw, ph), FELT)
	frame(Rect2(px, py, pw, ph), LINE)
	var hero: Dictionary = main.chosen
	var x := px + 20.0
	var w := pw - 40.0
	var yy := py + 18.0
	var k := AbilityData.kit_for(hero)
	text(Rect2(x, yy, w, 18), Loc.t("health") % [Loc.upper(GameData.txt(k, "role")), int(k.hp)], 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	yy += 20.0
	token(hero.key, Vector2(x + 26, yy + 26), 25, hero.color, 2.5)
	text(Rect2(x + 60, yy, w - 60, 48), Loc.upper(String(hero.name)), 36 if bold.get_string_size(Loc.upper(String(hero.name)), HORIZONTAL_ALIGNMENT_LEFT, -1, 36).x < w - 64 else 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	yy += 58.0
	text(Rect2(x, yy, w, 20), GameData.txt(hero, "title"), 14, ASH)
	yy += 26.0
	yy += text_wrap(Rect2(x, yy, w, 200), GameData.txt(hero, "lore"), 13, BONE) + 10.0
	for slot in AbilityData.SLOTS:
		yy = _ability(x, yy, w, Loc.t("slot_" + slot), AbilityData.name_of(hero.key, slot), AbilityData.text_of(hero.key, slot), icon(hero.key, slot))
	# the hero's story next to SELECT: pick a hero on the left, read about them here
	var sw := w * 0.42
	_sbutton(Rect2(x, py + ph - 20.0 - 56.0, sw, 56), Loc.t("story"), "panel:story", false, 18)
	_sbutton(Rect2(x + sw + 10.0, py + ph - 20.0 - 56.0, w - sw - 10.0, 56), Loc.t("select_hero"), "tab:home", true, 22)
	main.menu_hero_vx = ((L + lw + 28.0) + px) * 0.5 / vw
	main.menu_hero_dist = 3.4   # close: the hero fills the gap between the list and the details


func _ability(x: float, y: float, w: float, label: String, ability_name: String, desc: String, tex: Texture2D = null) -> float:
	text(Rect2(x, y + 2, 76, 14), label, 10, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	_draw_icon(tex, Vector2(x + 92, y + 16), 26, Color(GOLD, 0.9))
	text(Rect2(x + 112, y, w - 112, 18), ability_name, 14, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var h := text_wrap(Rect2(x + 112, y + 18, w - 112, 80), desc, 11, ASH)
	return y + 18.0 + h + 7.0


# ------------------------------------------------------------------------------ HUD layout

func pause_rect() -> Rect2:
	return Rect2(safe.position + Vector2(12, 10), Vector2(52, 52))


## HUD size from the settings (0.8 .. 1.2).
func _hs() -> float:
	return Settings.hud_scale


var _pxmm := 10.6   ## virtual pixels per millimetre of the real screen

## Phones: from the screen's density (Android rounds it to steps such as 480 dpi, so it can be
## ~15% off). A PC testing the phone layout (OTUKEN_TOUCH) pretends to be a 68 mm tall phone.
func _calc_pxmm() -> float:
	var short_mm := 68.0
	if OS.has_feature("mobile"):
		var dpi := float(DisplayServer.screen_get_dpi())
		var sz := DisplayServer.screen_get_size()
		if dpi > 0.0 and sz.x > 0:
			short_mm = clampf(minf(sz.x, sz.y) / dpi * 25.4, 50.0, 220.0)
	return minf(vw, vh) / short_mm


func _lay(key: String) -> Array:
	return Settings.touch_layout.get(key, [])


## A phone button's radius in virtual pixels.
func btn_r(key: String) -> float:
	var l := _lay(key)
	return BTN_MM[key] * 0.5 * _pxmm * _hs() * (float(l[2]) if l.size() > 2 else 1.0)


func btn_pos_mm(key: String) -> Vector2:
	var l := _lay(key)
	return Vector2(float(l[0]), float(l[1])) if l.size() > 1 else BTN_POS[key]


## A phone button's centre, kept inside the safe area.
func btn_c(key: String) -> Vector2:
	var c: Vector2 = safe.end + btn_pos_mm(key) * _pxmm * _hs()
	var r := btn_r(key)
	return c.clamp(safe.position + Vector2(r, r), safe.end - Vector2(r, r))


func stick_r() -> float:
	return STICK_MM * 0.5 * _pxmm * _hs()


func fire_centre() -> Vector2:
	return btn_c("fire")


func jump_centre() -> Vector2:
	return btn_c("jump")


func alt_centre() -> Vector2:
	return btn_c("alt")


func skill_centre() -> Vector2:
	return btn_c("skill")


func skill2_centre() -> Vector2:
	return btn_c("skill2")


func ult_centre() -> Vector2:
	return btn_c("ult")


func _draw_hud() -> void:
	_mark_t = Time.get_ticks_usec()
	_mark_last = "start"
	var m: Match = main.match_node
	if m == null or m.player == null:
		return
	var u := m.player
	var cam: Camera3D = main.camera
	var now := _now()

	_mark("Hurt flash around the sc")
	# Hurt flash around the screen edges.
	var hurt := clampf(1.0 - (now - _hurt_t) / 0.45, 0.0, 1.0)
	if hurt > 0.0:
		for i in 6:
			var w := 18.0 + i * 14.0
			var a := 0.12 * hurt * (1.0 - i / 6.0)
			draw_rect(Rect2(0, 0, vw, w), Color(RED, a))
			draw_rect(Rect2(0, vh - w, vw, w), Color(RED, a))
			draw_rect(Rect2(0, 0, w, vh), Color(RED, a))
			draw_rect(Rect2(vw - w, 0, w, vh), Color(RED, a))

	_draw_hit_dirs(u, cam, now)
	_draw_takedowns(u)
	_draw_voice_note()
	_draw_mode_note()
	_draw_captions()

	_mark("Health bars over heroes ")
	# Health bars over heroes you can see (enemies only in line of sight).
	# Marked (Judgment) and revealed (Sirius) foes show through hills, as does every foe while the
	# pack hunts with you (Leader of the Pack). A disguised Albastı wears your colour.
	for v in m.units:
		if v.alive and v.status("swallowed") and v != u:
			_inside_tag(cam, v)   # their portrait over the giant who holds them
		if not v.alive or v == u or v.status("hidden") or v.status("under") or v.status("swallowed"):
			continue
		var wp := v.global_position + Vector3(0, 2.35, 0)
		if cam.is_position_behind(wp):
			continue
		var foe := v.team != u.team
		var seen_through := foe and (v.status("mark") or v.status("reveal") or u.status("sight"))
		if not seen_through and cam.global_position.distance_to(wp) > 45.0:
			continue
		if foe and not seen_through and not main.world.line_of_sight(cam.global_position, v.chest()):
			continue
		if u.status("nightmare") and foe and cam.global_position.distance_to(wp) > 8.0:
			continue
		var team_shown := int(v.team == 0) if v.status("disguise") and foe else v.team
		var g := cam.unproject_position(wp)
		var bw := clampf(v.total_max() / 5.0, 36.0, 64.0)
		health_bar(Rect2(g.x - bw / 2.0, g.y - 5, bw, 6), v, GameData.TEAM_COLOR[team_shown], false)
		# names: allies always, enemies only up close (a disguised Albastı shows a made-up ally name)
		if not foe or cam.global_position.distance_to(wp) < 22.0:
			var shown := GameData.bot_name(v.get_instance_id() % 41, 5) if v.status("disguise") and foe else v.display_name()
			text(Rect2(g.x - 89, g.y - 21, 180, 15), shown, 11, Color(0, 0, 0, 0.75), HORIZONTAL_ALIGNMENT_CENTER, true)   # shadow: readable on sky and grass
			text(Rect2(g.x - 90, g.y - 22, 180, 15), shown, 11, Color(GameData.TEAM_COLOR[team_shown].lightened(0.35), 0.95), HORIZONTAL_ALIGNMENT_CENTER, true)
		_head_mic(v, g + Vector2(0, -34))
		if seen_through:
			var dg := g + Vector2(0, -14)
			draw_colored_polygon(PackedVector2Array([dg + Vector2(0, -7), dg + Vector2(6, 0), dg + Vector2(0, 7), dg + Vector2(-6, 0)]),
				Color(0.6, 1.0, 0.45) if v.status("mark") else Color(0.7, 0.98, 0.95))
	for t in m.fx.texts:
		if cam.is_position_behind(t.pos):
			continue
		var g := cam.unproject_position(t.pos)
		var c: Color = t.col
		c.a = clampf(t.life * 2.0, 0.0, 1.0)
		text(Rect2(g.x - 40, g.y - 12, 80, 24), t.text, 20, c, HORIZONTAL_ALIGNMENT_CENTER, true)

	_mark("Crosshair and hit marker")
	# Crosshair and hit marker.
	var cc := Vector2(vw, vh) * 0.5
	if u.alive:
		var gap := 5.0
		var len := 9.0
		var xc := Color(1, 1, 1, 0.9)
		for d in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
			draw_line(cc + d * gap, cc + d * (gap + len), Color(0, 0, 0, 0.5), 4.0)
			draw_line(cc + d * gap, cc + d * (gap + len), xc, 2.0)
		draw_circle(cc, 1.6, xc)
	_mark("Hit marker: a white X fo")
	# Hit marker: a white X for a body hit, a bigger gold X for a headshot, a thick red X and a
	# ring for a kill. It pops out on the hit and fades; the kill marker stays a little longer.
	var life := 0.45 if _hit_kill else 0.3
	var hage := now - _hit_t
	var hit_a := clampf(1.0 - hage / life, 0.0, 1.0)
	if hit_a > 0.0:
		var hc := RED if _hit_kill else (GOLD if _hit_head else Color(1, 1, 1))
		var pop := 1.0 + 0.35 * clampf(1.0 - hage / 0.08, 0.0, 1.0)
		var r0 := (9.0 if _hit_head or _hit_kill else 8.0) * pop
		var r1 := (24.0 if _hit_kill else (22.0 if _hit_head else 17.0)) * pop
		var wdt := 4.0 if _hit_kill or _hit_head else 3.0
		for d in [Vector2(1, 1), Vector2(-1, 1), Vector2(1, -1), Vector2(-1, -1)]:
			var n: Vector2 = d.normalized()
			draw_line(cc + n * r0, cc + n * r1, Color(0, 0, 0, 0.55 * hit_a), wdt + 2.5)
			draw_line(cc + n * r0, cc + n * r1, Color(hc, hit_a), wdt)
		if _hit_kill:
			draw_arc(cc, 30.0 * pop, 0, TAU, 40, Color(RED, hit_a), 3.0)

	_draw_damage(cam, now)

	_mark("Objective markers: over ")
	# Objective markers: over the objective when on screen, at the screen edge when not.
	for mk in m.marks():
		var wp: Vector3 = mk.pos
		var behind := cam.is_position_behind(wp)
		var pg := cam.unproject_position(wp)
		if behind or pg.x < 0 or pg.y < 0 or pg.x > vw or pg.y > vh:
			var dir := (pg - cc).normalized() * (-1.0 if behind else 1.0)
			pg = cc + dir * minf(vw, vh) * 0.42
		draw_circle(pg, 10, Color(0, 0, 0, 0.5))
		draw_circle(pg, 8, mk.col)
		text(Rect2(pg.x - 70, pg.y + 11, 140, 18), mk.label, 11, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)

	_mark("Touch controls")
	# Touch controls
	if touch_mode:
		if _move_id >= 0:
			draw_arc(_move_origin, stick_r(), 0, TAU, 48, Color(1, 1, 1, 0.45), 3.0)
			draw_circle(_knob(_move_origin, _move_cur), 4.5 * _pxmm * _hs(), Color(1, 1, 1, 0.55))
		elif m.time < 15.0:
			draw_arc(safe.position + Vector2(1, -1) * 22.0 * _pxmm + Vector2(0, safe.size.y), stick_r(), 0, TAU, 48, Color(1, 1, 1, 0.18), 3.0)
		_round_button(fire_centre(), btn_r("fire"), icon(m.player.hero.key, "fire"), _fire_id >= 0, RED)
		_round_button(jump_centre(), btn_r("jump"), icon("any", "jump"), Input.is_physical_key_pressed(Settings.key("jump")), BONE)

	_mark("Score panel")
	# Score panel
	var sw := minf(580.0, vw - 300.0)
	# No plate, as with the health bars: shadowed text and slanted bars straight over the game.
	var sr := Rect2((vw - sw) / 2.0, safe.position.y + 10.0, sw, 64)
	var colw := (sw - 150.0) / 2.0
	var info := m.hud(u.team)
	for t in 2:
		var x := sr.position.x + 12.0 if t == 0 else sr.end.x - 12.0 - colw
		var al := HORIZONTAL_ALIGNMENT_LEFT if t == 0 else HORIZONTAL_ALIGNMENT_RIGHT
		stext(Rect2(x, sr.position.y + 7, colw, 14), main.team_label[t], 11, BONE if t == u.team else Color(BONE, 0.75), al, true)
		stext(Rect2(x, sr.position.y + 20, colw, 30), info.big[t], 26, GameData.TEAM_COLOR[t], al, true)
		var bar := Rect2(x, sr.position.y + 52, colw - 4.0, 7)
		var fw := bar.size.x * clampf(info.frac[t], 0, 1)
		_block(Rect2(bar.position + Vector2(1.5, 1.5), bar.size), 3.0, Color(0, 0, 0, 0.3))   # a faint shadow
		_block(bar, 3.0, Color(1, 1, 1, 0.2))
		_block(Rect2(bar.position.x if t == 0 else bar.end.x - fw, bar.position.y, fw, bar.size.y), 3.0, GameData.TEAM_COLOR[t])
	var left := int(ceil(info.time_left))
	stext(Rect2(sr.get_center().x - 75, sr.position.y + 8, 150, 28), "%d:%02d" % [left / 60, left % 60], 24, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	stext(Rect2(sr.get_center().x - 85, sr.position.y + 40, 170, 16), info.status, 11, info.status_col, HORIZONTAL_ALIGNMENT_CENTER, true)
	if info.has("route"):
		_draw_route_bar(Rect2(sr.position.x + 40.0, sr.end.y + 6.0, sr.size.x - 80.0, 22.0), info.route)

	_mark("Pause button")
	# Pause button
	var pr := pause_rect()
	draw_rect(pr, FELT)
	frame(pr, LINE)
	text(pr, "II", 20, BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	if _mic_shown():
		var vr := mic_rect()
		var on: bool = main.voice.talking
		draw_rect(vr, Color(0.25, 0.6, 0.3, 0.95) if on else FELT)
		if on:   # a ring that grows with your voice
			draw_arc(vr.get_center(), 30.0 + 10.0 * main.voice.my_level, 0, TAU, 32, Color(0.45, 0.95, 0.5, 0.35 + 0.5 * main.voice.my_level), 2.5)
		frame(vr, GOLD if main.voice.ptt_down else LINE, 2.0 if main.voice.ptt_down else 1.0)
		_mic_icon(vr.get_center() + Vector2(0, -2), RED if main.voice.mic_failed else (BONE if on or Settings.voice_mode == "open" else ASH))
		if not touch_mode and Settings.voice_mode == "ptt":
			text(Rect2(vr.position + Vector2(36, 34), Vector2(14, 14)), "V", 11, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		# who is talking
		var sy := safe.position.y + 144.0
		for id in main.voice.speaking.keys():
			var pl: Dictionary = main.net.players.get(id, {})
			if pl.is_empty():
				continue
			draw_circle(Vector2(safe.position.x + 22, sy + 9), 5.0, Color(0.45, 0.95, 0.5))
			text(Rect2(safe.position.x + 32, sy, 200, 18), String(pl.name), 13, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
			sy += 20.0

	_mark("Hero button")
	if not main.match_node.demo and u.alive and main.can_change_now():   # only in your base
		var hr := hero_rect()
		draw_rect(hr, Color(0, 0, 0, 0.35) if not _hover(hr) else Color(1, 1, 1, 0.12))
		frame(hr, Color(GOLD, 0.7))
		token(u.hero.key, hr.get_center(), 19, u.hero.color, 1.5)
		if not touch_mode:
			text(Rect2(hr.position + Vector2(36, 34), Vector2(14, 14)), "H", 11, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		if not hero_pick:
			stext(Rect2(hr.end.x + 8, hr.position.y + 18, 260, 16), Loc.t("change_hero"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)

	_mark("Player panel")
	if touch_mode:
		# Phones: bottom left, in the corner under the move stick's area (the stick floats wherever
		# the thumb lands, so the panel never blocks it); the portrait sticks out left, so inset it.
		# no plate behind it: portrait, the number and the slanted blocks straight over the game
		var mr := Rect2(Vector2(safe.position.x + 36.0, safe.end.y - 72.0), Vector2(230, 60))
		token(u.hero.key, mr.position + Vector2(-2, 32), 20, u.hero.color, 2.0, true)
		var tot := u.hp + u.armor + u.shield
		var num := str(ceili(tot))
		stext(Rect2(mr.position + Vector2(26, 2), Vector2(120, 30)), num, 24, RED if u.hp_frac() < 0.3 else BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		var nw := bold.get_string_size(num, HORIZONTAL_ALIGNMENT_LEFT, -1, 24).x
		stext(Rect2(mr.position + Vector2(30 + nw, 12), Vector2(120, 16)), "/ %d" % int(u.total_max()) + ("  +%d" % ceili(u.over) if u.over >= 1.0 else ""), 12, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		health_bar(Rect2(mr.position + Vector2(26, 34), Vector2(200, 12)), u, BONE, true)
	else:
		_pc_health(u, now)

	_mark("Kill feed")
	_alive_counter(m, u, Vector2(safe.end.x - 12.0, safe.position.y + 84.0))
	# Kill feed
	var fy := safe.position.y + 112.0
	for f in main.feed_items:
		var r := Rect2(safe.end.x - 12.0 - 330.0, fy, 330, 24)
		draw_rect(r, Color(0.040, 0.092, 0.100, 0.75))
		draw_rect(Rect2(r.end.x - 3, r.position.y, 3, r.size.y), GameData.TEAM_COLOR[f.team])
		if f.has("a"):
			if f.mine:
				draw_rect(r, Color(GOLD, 0.8), false, 1.0)
			# Right to left: victim, arrow, killer, each name in its own team colour.
			var x := r.end.x - 12.0
			for part in [[f.b, GameData.TEAM_COLOR[f.bt], true, f.get("bh", f.b)], ["  ▸  ", BONE, false, ""], [f.a, GameData.TEAM_COLOR[f.at], true, f.get("ah", f.a)]]:
				var fnt: Font = bold if part[2] else font
				var w := fnt.get_string_size(part[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 12).x
				x -= w
				text(Rect2(x, r.position.y, w + 2.0, r.size.y), part[0], 12, part[1], HORIZONTAL_ALIGNMENT_LEFT, part[2], true)
				if part[2]:
					var mine := String(part[0]).ends_with(Loc.t("you_lower"))
					var hk := _key_of(String(part[3]).trim_suffix(Loc.t("you_lower")))
					if hk != "":
						x -= 14.0
						token(hk, Vector2(x + 2.0, r.position.y + r.size.y * 0.5), 9, part[1], 1.5, mine)
						x -= 4.0
		else:
			text(Rect2(r.position.x + 8, r.position.y, r.size.x - 18, r.size.y), f.text, 12, BONE, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		fy += 28.0

	_mark("Ability buttons")
	var key: String = u.hero.key
	var blocked := not u.can_act() or u.status("under") or not u.alive
	var slots := [["alt", alt_centre(), 0.0, u.alt_t, Loc.t("rmb")], ["skill2", skill2_centre(), 0.0, u.skill2_t, "Shift"],
		["skill", skill_centre(), 0.0, u.skill_t, "E"]]
	for i in slots.size():
		var sl: Array = slots[i]
		var cd := AbilityData.cooldown(key, sl[0])
		var wait: float = maxf(sl[3], 0.0)
		_track_ready(sl[0], wait, cd, now)
		var held: bool = (sl[0] == "alt" and (_alt_id >= 0 or mouse_right)) or now - float(_pressed_t.get(sl[0], -9.0)) < 0.15
		if touch_mode:
			_touch_ability(sl[1], btn_r(sl[0]), wait, cd, icon(key, sl[0]), blocked, held, now - float(_pop_t.get(sl[0], -9.0)))
		else:
			_pc_tile(i, wait, cd, icon(key, sl[0]), sl[4], blocked, held, now - float(_pop_t.get(sl[0], -9.0)))
	_track_ready("ult", 100.0 - u.ult, 100.0, now)
	if touch_mode:
		_touch_ult(ult_centre(), btn_r("ult"), u.ult, icon(key, "ult"), blocked, now)
	else:
		_pc_ult(u.ult, icon(key, "ult"), blocked, now)
	_draw_status(u)

	_mark("Banner")
	# Banner
	var age: float = now - main.banner_time
	if age < 2.8 and main.banner_title != "":
		var a := clampf((2.8 - age) / 0.6, 0, 1)
		var br := Rect2((vw - 440.0) / 2.0, vh * 0.2, 440, 72)
		draw_rect(br, Color(0.040, 0.092, 0.100, 0.8 * a))
		text(Rect2(br.position + Vector2(0, 8), Vector2(br.size.x, 36)), Loc.upper(main.banner_title), 30, Color(BONE, a), HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(br.position + Vector2(0, 46), Vector2(br.size.x, 20)), main.banner_sub, 13, Color(ASH, a), HORIZONTAL_ALIGNMENT_CENTER)

	_mark("Death notice")
	# Death notice
	if not u.alive:
		var dr := Rect2((vw - 320.0) / 2.0, vh * 0.4, 320, 76)
		draw_rect(dr, Color(0.040, 0.092, 0.100, 0.85))
		text(Rect2(dr.position + Vector2(0, 8), Vector2(dr.size.x, 36)), Loc.t("fallen"), 32, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(dr.position + Vector2(0, 46), Vector2(dr.size.x, 20)), Loc.t("respawn") % ceili(u.respawn), 14, ASH, HORIZONTAL_ALIGNMENT_CENTER)
		if not main.killed_by.is_empty():   # who took you down, with their portrait
			var kb: Dictionary = main.killed_by
			var kk := _key_of(String(kb.hero))
			var line := Loc.t("killed_by") % ("%s (%s)" % [kb.name, kb.hero] if String(kb.name) != String(kb.hero) else String(kb.name))
			var lw := bold.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, 14).x + 34.0
			var lx := (vw - lw) / 2.0
			if kk != "":
				token(kk, Vector2(lx + 11, dr.position.y - 16), 11, RED, 1.5)
			stext(Rect2(lx + 28, dr.position.y - 26, lw, 20), line, 14, RED.lightened(0.3), HORIZONTAL_ALIGNMENT_LEFT, true)
		if not main.net.active() and not main.match_node.demo:
			# change hero while waiting: the pick is used at the respawn
			var heroes := GameData.side(main.side)
			var tw := 64.0 if touch_mode else 54.0
			var gap := 8.0
			var rw := heroes.size() * tw + (heroes.size() - 1) * gap
			var ty := dr.end.y + 34.0
			text(Rect2(0, ty - 24, vw, 18), Loc.t("change_hero"), 13, ASH, HORIZONTAL_ALIGNMENT_CENTER, true)
			var nxt: Dictionary = main.match_node.next_hero if not main.match_node.next_hero.is_empty() else u.hero
			for i in heroes.size():
				var h: Dictionary = heroes[i]
				var r := Rect2((vw - rw) * 0.5 + i * (tw + gap), ty, tw, tw)
				var sel: bool = h.key == nxt.key
				draw_rect(r, FELT2 if sel else (Color(0.100, 0.204, 0.220, 0.94) if _hover(r) else FELT))
				frame(r, GOLD if sel else LINE, 2.0 if sel else 1.0)
				token(h.key, r.get_center() + Vector2(0, -6), tw * 0.32, h.color)
				text(Rect2(r.position + Vector2(0, tw - 18), Vector2(tw, 14)), String(h.name).get_slice(" ", 0), 10, BONE, HORIZONTAL_ALIGNMENT_CENTER)
				hit(r, "dead_hero:" + String(h.key))


## Your takedowns under the crosshair (#22): the victim's portrait and name, a streak title for
## quick multi-kills, assists in a softer colour, and the match's takedown count. Each fades after 2.4 s.
func _draw_takedowns(u: Unit) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	var y := vh * 0.6
	var shown := 0
	for t in main.takedowns:
		var age := now - float(t.born)
		if age > 2.4:
			continue
		var a := clampf(minf(age / 0.12, (2.4 - age) / 0.5), 0.0, 1.0)
		var pop := 1.0 + 0.25 * maxf(0.0, 1.0 - age / 0.18)
		var col := (Color(0.75, 0.9, 0.88) if t.assist else Color(1.0, 0.42, 0.34))
		var title := Loc.t("tk_assist") if t.assist else Loc.t("tk_you")
		var multi: PackedStringArray = Loc.t("tk_multi").split("|")
		if not t.assist and int(t.streak) >= 2:
			title = multi[mini(int(t.streak) - 2, multi.size() - 1)] + " " + title
		var size := int((20 if shown == 0 else 14) * pop)
		var line := "%s  %s" % [title, String(t.name)]
		var w := bold.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x + 30.0
		var x := (vw - w) / 2.0
		var hk := _key_of(String(t.hero))
		if hk != "":
			token(hk, Vector2(x + 10, y + size * 0.55), 10.0 * pop, Color(col, a), 1.5)
		stext(Rect2(x + 26, y, w, size + 6), line, size, Color(col, a), HORIZONTAL_ALIGNMENT_LEFT, true)
		y += size + 10.0
		shown += 1
	if shown > 0 and u.kills > 0:
		stext(Rect2(0, y, vw, 18), Loc.t("tk_count") % u.kills, 13, Color(BONE, 0.85), HORIZONTAL_ALIGNMENT_CENTER, true)


var mode_note_t := 0.0    ## seconds left on the how-to-win note of a mode played for the first time
var voice_note_t := 0.0   ## seconds left on the proximity-voice note
var _temp_t := -10.0
var _temp_txt := ""


## The performance readout in the top-left corner (#23): FPS (and frame time), and with "Full" the
## game's memory, video memory, draw calls and, on Android, battery / CPU temperature. Small, with a
## shadow, under the pause and hero buttons so it never covers them.
func _draw_perf() -> void:
	# In a match: under the pause and hero buttons. In the menus: top right under Settings, on a faint
	# backing so it stays readable without hiding what is behind.
	var menu := not _in_game()   # menus: one line, so it clears the hero panel under it
	var lines_n := 1 if (Settings.perf < 2 or menu) else (3 if _temp_txt == "" else 4)
	var box := Vector2(250, 6.0 + 16.0 + (lines_n - 1) * 14.0)
	var x := safe.position.x + 12.0
	var y := safe.position.y + 72.0
	if menu:   # menus: top right, just under the Settings button
		x = safe.end.x - 24.0 - box.x + 6.0
		y = safe.position.y + BAR_H - 2.0
	draw_rect(Rect2(x - 6, y - 3, box.x, box.y), Color(0, 0, 0, 0.18))
	var fps := Engine.get_frames_per_second()
	var col := Color(0.55, 1.0, 0.6) if fps >= 50 else (GOLD if fps >= 30 else RED)
	var head := "%d FPS  %.1f ms" % [fps, 1000.0 / maxf(fps, 1.0)]
	if menu and Settings.perf >= 2:
		head += "   %d draws" % int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	stext(Rect2(x, y, 240, 16), head, 12, col, HORIZONTAL_ALIGNMENT_LEFT, true)
	if Settings.perf < 2 or menu:
		return
	var lines := [
		"RAM %d MB   VRAM %d MB" % [int(Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576.0), int(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0)],
		"%d draws  %dk tris" % [int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)), int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME) / 1000.0)],
	]
	var now := Time.get_ticks_msec() / 1000.0
	if now - _temp_t > 2.0:   # the files are cheap but there is no need to read them every frame
		_temp_t = now
		_temp_txt = _read_temps()
	if _temp_txt != "":
		lines.append(_temp_txt)
	for i in lines.size():
		stext(Rect2(x, y + 16.0 + i * 14.0, 260, 14), lines[i], 11, Color(BONE, 0.9), HORIZONTAL_ALIGNMENT_LEFT, true)


## Battery and CPU temperature on Android, from the kernel files most phones let apps read
## (battery in tenths of a degree, thermal zones in thousandths). "" where they can't be read.
func _read_temps() -> String:
	if OS.get_name() != "Android":
		return ""
	var parts: PackedStringArray = []
	var bat := _read_num("/sys/class/power_supply/battery/temp")
	if bat > 0.0:
		parts.append("%s %.0f°C" % [Loc.t("bat_short"), bat / 10.0])
	var cpu := -1.0
	for i in 12:
		var v := _read_num("/sys/class/thermal/thermal_zone%d/temp" % i)
		if v > 1000.0:
			cpu = maxf(cpu, v / 1000.0)
	if cpu > 0.0 and cpu < 150.0:
		parts.append("CPU %.0f°C" % cpu)
	return "  ".join(parts)


func _read_num(path: String) -> float:
	var f := FileAccess.open(path, FileAccess.READ)
	if f == null:
		return -1.0
	var t := f.get_as_text().strip_edges()
	return float(t) if t.is_valid_float() or t.is_valid_int() else -1.0


var _vig: Texture2D


## A soft dark edge, clear in the middle.
func _vignette() -> Texture2D:
	if _vig == null:
		var g := Gradient.new()
		g.set_color(0, Color(1, 1, 1, 0))
		g.set_color(1, Color(1, 1, 1, 1))
		g.add_point(0.45, Color(1, 1, 1, 0))
		g.add_point(0.8, Color(1, 1, 1, 0.75))
		var t := GradientTexture2D.new()
		t.gradient = g
		t.fill = GradientTexture2D.FILL_RADIAL
		t.fill_from = Vector2(0.5, 0.5)
		t.fill_to = Vector2(1.0, 0.5)
		t.width = 128
		t.height = 128
		_vig = t
	return _vig


## Screen effects and labels for what is being done to the player.
## Swallowed by Tepegöz: a throbbing stomach-red edge, and a card saying who has you, how long
## until you are spat out, and what it costs.
func _draw_swallowed(u: Unit) -> void:
	var g: Unit = u.stv.get("swallowed", null)
	var left: float = u.st.get("swallowed", 0.0)
	var beat := pow(0.5 + 0.5 * sin(_now() * TAU * 1.6), 3.0)   # a heartbeat-like throb
	draw_rect(Rect2(0, 0, vw, vh), Color(0.35, 0.02, 0.03, 0.08 + 0.07 * beat))
	for i in 8:
		var w := 30.0 + i * 26.0
		var a := (0.1 + 0.07 * beat) * (1.0 - i / 8.0)
		var c := Color(0.45, 0.03, 0.04, a)
		draw_rect(Rect2(0, 0, vw, w), c)
		draw_rect(Rect2(0, vh - w, vw, w), c)
		draw_rect(Rect2(0, 0, w, vh), c)
		draw_rect(Rect2(vw - w, 0, w, vh), c)
	if g == null or not is_instance_valid(g):
		return
	var card := Rect2((vw - 460.0) / 2.0, vh * 0.62, 460, 96)
	draw_rect(card, Color(0.08, 0.02, 0.03, 0.88))
	frame(card, Color(RED, 0.8), 2.0)
	token(g.hero.key, card.position + Vector2(48, 48), 32, GameData.TEAM_COLOR[g.team], 3.0)
	text(Rect2(card.position + Vector2(92, 10), Vector2(card.size.x - 104, 34)), Loc.t("swallowed_by") % Loc.upper(String(g.hero.name)), 24, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(card.position + Vector2(92, 44), Vector2(card.size.x - 104, 18)), Loc.t("swallowed_sub") % maxf(left, 0.0), 13, ASH)
	var bar := Rect2(card.position + Vector2(92, 70), Vector2(card.size.x - 112, 10))
	draw_rect(bar, Color(1, 1, 1, 0.12))
	draw_rect(Rect2(bar.position, Vector2(bar.size.x * clampf(left / Abilities.SWALLOW_TIME, 0.0, 1.0), bar.size.y)), RED)


## Over a giant with someone inside: that hero's portrait and "INSIDE", so everyone can see who was eaten.
func _inside_tag(cam: Camera3D, v: Unit) -> void:
	var g: Unit = v.stv.get("swallowed", null)
	if g == null or not is_instance_valid(g):
		return
	var wp := g.global_position + Vector3(0, 3.1, 0)
	if cam.is_position_behind(wp) or cam.global_position.distance_to(wp) > 45.0:
		return
	var p := cam.unproject_position(wp)
	token(v.hero.key, p, 15, GameData.TEAM_COLOR[v.team], 2.5)
	text(Rect2(p.x - 50, p.y + 17, 100, 16), Loc.t("swallowed_tag"), 11, RED, HORIZONTAL_ALIGNMENT_CENTER, true)
	draw_arc(p, 19 + 3.0 * sin(_now() * 9.0), 0, TAU, 32, Color(RED, 0.8), 2.0)


func _draw_status(u: Unit) -> void:
	if not u.alive:
		return
	if u.status("blind"):
		draw_rect(Rect2(0, 0, vw, vh), Color(0.92, 0.96, 1.0, clampf(u.st.blind / 2.0, 0.0, 1.0) * 0.7))
	if u.status("nightmare") or u.status("swallowed") or u.status("hidden") or u.status("under"):
		var col := Color(0.14, 0.09, 0.04) if (u.status("hidden") or u.status("under")) else (Color(0.3, 0.02, 0.04) if u.status("swallowed") else Color(0.02, 0.0, 0.04))
		var strength := 1.0 if u.status("nightmare") else (0.55 if u.status("swallowed") else 0.7)
		draw_texture_rect(_vignette(), Rect2(0, 0, vw, vh), false, Color(col, strength))
		if u.status("swallowed"):
			_draw_swallowed(u)
	if u.status("astray"):
		for i in 5:
			var w := 14.0 + i * 12.0
			var a := 0.1 * (1.0 - i / 5.0)
			var pc := Color(0.62, 0.38, 1.0, a)
			draw_rect(Rect2(0, 0, vw, w), pc)
			draw_rect(Rect2(0, vh - w, vw, w), pc)
	# Labels under the player panel.
	var chips: Array[String] = []
	for s in ["stun", "blind", "astray", "nightmare", "pinned", "root", "swallowed", "hidden", "mark", "slow", "noheal", "burn",
			"lament", "haste", "ring", "disguise", "under", "sight"]:
		if (s == "stun" and u.stun > 0.0) or u.status(s):
			chips.append(Loc.t("st_" + s))
	var x := safe.position.x + 12.0
	var y := safe.position.y + 140.0
	for ch in chips:
		var w := font.get_string_size(ch, HORIZONTAL_ALIGNMENT_LEFT, -1, 11).x + 16.0
		draw_rect(Rect2(x, y, w, 20), Color(0.040, 0.092, 0.100, 0.8))
		text(Rect2(x, y, w, 20), ch, 11, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true, true)
		x += w + 6.0


func _knob(origin: Vector2, cur: Vector2) -> Vector2:
	var d := cur - origin
	if d.length() > stick_r():
		d = d.normalized() * stick_r()
	return origin + d


func _round_button(c: Vector2, r: float, tex: Texture2D, held: bool, col: Color) -> void:
	var o := Settings.button_opacity
	draw_circle(c, r, Color(0.030, 0.065, 0.070, 0.5 * o))   # dark backing so the icon reads over bright grass
	draw_circle(c, r, Color(col, (0.45 if held else 0.2) * o))
	draw_arc(c, r, 0, TAU, 40, Color(col, 0.85 * o), 3.0)
	_draw_icon(tex, c, r * 1.05, Color(BONE, (0.95 if held else 0.8) * maxf(o, 0.5)))


## An ability icon (assets/icons/<hero>_<slot>.svg, white on transparent), cached.
func icon(hero_key: String, slot: String) -> Texture2D:
	var k := hero_key + "_" + slot
	if not _icons.has(k):
		var path := "res://assets/icons/%s.svg" % k
		_icons[k] = load(path) if ResourceLoader.exists(path) else null
	return _icons[k]


## A hero's round portrait token (assets/tokens, rendered by tools/render_tokens.gd) with a ring.
## me: this is the local player, so their chosen avatar is shown instead.
func token(hero_key: String, c: Vector2, r: float, ring: Color, ring_w := 2.0, me := false) -> void:
	if me:
		Avatars.draw(self, Settings.avatar, c, r, ring, ring_w)
		return
	var k := "token_" + hero_key
	if not _icons.has(k):
		var path := "res://assets/tokens/%s.png" % hero_key
		_icons[k] = load(path) if ResourceLoader.exists(path) else null
	var tex: Texture2D = _icons[k]
	draw_circle(c, r + ring_w, ring)
	draw_circle(c, r, Color(0.100, 0.143, 0.150))
	if tex == null:
		return
	var pts := PackedVector2Array()
	var uvs := PackedVector2Array()
	for i in 32:
		var a := TAU * i / 32.0
		var d := Vector2(cos(a), sin(a))
		pts.append(c + d * r)
		uvs.append(Vector2(0.5, 0.5) + d * 0.5)
	draw_polygon(pts, PackedColorArray([Color.WHITE]), uvs, tex)


## A hero key from a display name (the kill feed carries names).
func _key_of(hero_name: String) -> String:
	for h in GameData.HEROES:
		if String(h.name) == hero_name:
			return h.key
	return ""


func _draw_icon(tex: Texture2D, c: Vector2, size: float, col: Color) -> void:
	if tex != null:
		draw_texture_rect(tex, Rect2(c - Vector2(size, size) / 2.0, Vector2(size, size)), false, col)


# ------------------------------------------------------------------------------ ability widgets

var _pop_t := {}       ## slot -> when it came off a cooldown long enough to deserve a "ready" pop
var _cool := {}        ## slot -> was it cooling last frame
var _pressed_t := {}   ## slot -> when it was last pressed (a short glow)
var _ghost_hp := 0.0   ## the health bar's damage trail
var _ghost_t := 0.0


func _track_ready(slot: String, wait: float, cd: float, now: float) -> void:
	var cooling := wait > 0.0
	if _cool.get(slot, false) and not cooling and cd >= 3.0:
		_pop_t[slot] = now   # short cooldowns would only make noise
	_cool[slot] = cooling


## Seconds left: whole seconds, tenths in the last two.
func _cd_text(wait: float) -> String:
	return "%.1f" % wait if wait < 2.0 else str(ceili(wait))


## A dark clock wipe over what is still to recharge, starting at 12 o'clock.
func _sweep(c: Vector2, r: float, left: float, col := Color(0, 0, 0, 0.58)) -> void:
	left = clampf(left, 0.0, 1.0)
	if left <= 0.001:
		return
	var pts := PackedVector2Array([c])
	var n := maxi(3, int(48 * left))
	var start := -PI / 2.0 + TAU * (1.0 - left)
	for i in n + 1:
		pts.append(c + Vector2.from_angle(start + TAU * left * i / n) * r)
	draw_colored_polygon(pts, col)


## The same wipe inside a square tile.
func _sweep_rect(r: Rect2, left: float) -> void:
	left = clampf(left, 0.0, 1.0)
	if left <= 0.001:
		return
	var c := r.get_center()
	var rad := r.size.length() * 0.5
	var pts := PackedVector2Array([c])
	var n := maxi(3, int(48 * left))
	var start := -PI / 2.0 + TAU * (1.0 - left)
	for i in n + 1:
		var d := Vector2.from_angle(start + TAU * left * i / n)
		# push the point out to the square's edge
		var t := minf(r.size.x * 0.5 / maxf(absf(d.x), 0.001), r.size.y * 0.5 / maxf(absf(d.y), 0.001))
		pts.append(c + d * minf(t, rad))
	draw_colored_polygon(pts, Color(0, 0, 0, 0.6))


## Countdown digits with a dark outline so they read over any icon.
func _digits(r: Rect2, s: String, size: int, col: Color) -> void:
	var f: Font = bold
	var y := r.position.y + (r.size.y + f.get_ascent(size) - f.get_descent(size)) * 0.5
	draw_string_outline(f, Vector2(r.position.x, y), s, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, size, 4, Color(0, 0, 0, 0.85))
	draw_string(f, Vector2(r.position.x, y), s, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, size, col)


## Phone skill button: ready = bright icon in a gold ring; cooling = dim icon under a clock wipe
## with the seconds; blocked (stunned, underground) = grey with a slash; a pop when it comes back.
func _touch_ability(c: Vector2, r: float, wait: float, cd: float, tex: Texture2D, blocked: bool, held: bool, since_pop: float) -> void:
	var ready := wait <= 0.0 and not blocked
	var o := Settings.button_opacity
	draw_circle(c, r, Color(0.030, 0.065, 0.070, 0.62 * o))
	_draw_icon(tex, c, r * 1.12, Color(BONE, (1.0 if ready else 0.38) * maxf(o, 0.5)))
	if wait > 0.0:
		_sweep(c, r - 2.0, wait / maxf(cd, 0.01))
		_digits(Rect2(c - Vector2(r, r), Vector2(r, r) * 2.0), _cd_text(wait), int(r * 0.5), BONE)
	draw_arc(c, r, 0, TAU, 48, Color(GOLD, 0.95 * o) if ready else Color(BONE, 0.3 * o), 3.0 if ready else 2.0)
	if held:
		draw_circle(c, r, Color(GOLD, 0.25))
		draw_arc(c, r + 4.0, 0, TAU, 48, Color(GOLD, 0.9), 4.0)   # visible around the thumb
	if blocked:
		draw_line(c + Vector2(-r, r) * 0.6, c + Vector2(r, -r) * 0.6, Color(RED, 0.85), 4.0)
	if since_pop < 0.3:
		var k := since_pop / 0.3
		draw_arc(c, r * (1.0 + 0.35 * k), 0, TAU, 48, Color(GOLD, 1.0 - k), 5.0 * (1.0 - k) + 1.0)


## Phone ultimate: a charge ring that fills clockwise with the percent; when full it turns gold and
## breathes slowly (a gentle pulse, so it does not pull the eye off the fight).
func _touch_ult(c: Vector2, r: float, ult: float, tex: Texture2D, blocked: bool, now: float) -> void:
	var full := ult >= 100.0
	draw_circle(c, r, Color(0.030, 0.065, 0.070, 0.62 * Settings.button_opacity))
	if full and not blocked:
		var pulse := 0.5 + 0.5 * sin(now * 3.0)
		draw_circle(c, r + 6.0 + 3.0 * pulse, Color(GOLD, 0.16 + 0.14 * pulse))
		draw_circle(c, r - 5.0, GOLD)
		_draw_icon(tex, c, r * 1.15, INK)
	else:
		draw_arc(c, r - 3.0, 0, TAU, 64, Color(1, 1, 1, 0.12), 6.0)
		draw_arc(c, r - 3.0, -PI / 2.0, -PI / 2.0 + TAU * ult / 100.0, 64, Color(ULT_COL, 0.95), 6.0)
		_draw_icon(tex, c + Vector2(0, -6), r * 0.95, Color(BONE, 0.4))
		_digits(Rect2(c.x - r, c.y + r * 0.2, 2.0 * r, r * 0.5), Loc.pct(int(ult)), int(r * 0.32), BONE)
	if blocked:
		draw_line(c + Vector2(-r, r) * 0.6, c + Vector2(r, -r) * 0.6, Color(RED, 0.85), 4.0)
	var since := now - float(_pop_t.get("ult", -9.0))
	if since < 0.45:
		var k := since / 0.45
		draw_arc(c, r * (1.0 + 0.5 * k), 0, TAU, 64, Color(GOLD, 1.0 - k), 6.0 * (1.0 - k) + 1.0)


## PC tile (bottom right, Overwatch / Rivals style): icon tile with the key on a keycap under it.
func _pc_tile(idx: int, wait: float, cd: float, tex: Texture2D, key: String, blocked: bool, held: bool, since_pop: float) -> void:
	var k := _hs()
	var sz := 60.0 * k
	var gap := 12.0 * k
	var x := safe.end.x - 24.0 * k - (3 - idx) * (sz + gap)
	var r := Rect2(x, safe.end.y - 30.0 * k - sz - 8.0 * k, sz, sz)
	var ready := wait <= 0.0 and not blocked
	if since_pop < 0.22:   # scale-and-shine pop
		r = r.grow(sz * 0.08 * (1.0 - since_pop / 0.22))
	# Bevelled tile: corners cut like a felt banner.
	var cut := 9.0 * k
	var pts := PackedVector2Array([r.position + Vector2(cut, 0), Vector2(r.end.x, r.position.y), Vector2(r.end.x, r.end.y - cut),
		r.end - Vector2(cut, 0), Vector2(r.position.x, r.end.y), r.position + Vector2(0, cut)])
	draw_colored_polygon(pts, Color(0.050, 0.102, 0.110, 0.78))
	if ready:
		draw_colored_polygon(pts, Color(GOLD, 0.16 if not held else 0.4))
	_draw_icon(tex, r.get_center(), sz * 0.78, Color(BONE, 1.0 if ready else 0.35))
	if wait > 0.0:
		_sweep_rect(r.grow(-2.0), wait / maxf(cd, 0.01))
		_digits(r, _cd_text(wait), int(22 * k), BONE)
	var outline := pts.duplicate()
	outline.append(pts[0])
	draw_polyline(outline, Color(GOLD, 0.95) if ready else Color(BONE, 0.28), 2.0)
	if blocked:
		draw_line(r.position + Vector2(8, sz - 8), r.position + Vector2(sz - 8, 8), Color(RED, 0.85), 3.0)
	if since_pop < 0.22:
		draw_colored_polygon(pts, Color(1, 1, 1, 0.35 * (1.0 - since_pop / 0.22)))
	_keycap(Vector2(r.get_center().x, r.end.y + 16.0 * k), key, ready)


## A small keycap label: the key a skill is bound to.
func _keycap(c: Vector2, key: String, lit: bool) -> void:
	var k := _hs()
	var size := int(12 * k)
	var w := maxf(22.0 * k, bold.get_string_size(key, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x + 12.0 * k)
	var r := Rect2(c.x - w / 2.0, c.y - 10.0 * k, w, 20.0 * k)
	draw_rect(r, Color(BONE, 0.92) if lit else Color(0.050, 0.102, 0.110, 0.8))
	draw_rect(r, Color(BONE, 0.5), false, 1.0)
	text(r, key, size, INK if lit else BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)


## PC ultimate (bottom centre, the largest element): a charge ring with the percent; at 100% the
## percent becomes a lit Q keycap and the rim breathes.
func _pc_ult(ult: float, tex: Texture2D, blocked: bool, now: float) -> void:
	var k := _hs()
	var r := 44.0 * k
	var c := Vector2(safe.get_center().x, safe.end.y - 26.0 * k - r)
	var full := ult >= 100.0 and not blocked
	draw_circle(c, r, Color(0.050, 0.102, 0.110, 0.8))
	if full:
		var pulse := 0.5 + 0.5 * sin(now * 3.0)
		draw_circle(c, r + 7.0 + 3.0 * pulse, Color(GOLD, 0.14 + 0.12 * pulse))
		draw_circle(c, r - 6.0, Color(GOLD, 0.95))
		_draw_icon(tex, c + Vector2(0, -6) * k, r * 1.05, INK)
		draw_arc(c, r - 2.0, 0, TAU, 64, Color(1, 1, 1, 0.95), 4.0)
		_keycap(c + Vector2(0, r * 0.56), "Q", true)
	else:
		draw_arc(c, r - 4.0, 0, TAU, 64, Color(1, 1, 1, 0.12), 7.0)
		draw_arc(c, r - 4.0, -PI / 2.0, -PI / 2.0 + TAU * ult / 100.0, 64, ULT_COL, 7.0)
		_draw_icon(tex, c + Vector2(0, -10) * k, r * 0.8, Color(BONE, 0.38))
		_digits(Rect2(c.x - r, c.y + r * 0.05, 2.0 * r, r * 0.6), Loc.pct(int(ult)), int(20 * k), BONE)
	if blocked:
		draw_line(c + Vector2(-r, r) * 0.6, c + Vector2(r, -r) * 0.6, Color(RED, 0.85), 4.0)
	var since := now - float(_pop_t.get("ult", -9.0))
	if since < 0.45:
		var q := since / 0.45
		draw_arc(c, r * (1.0 + 0.5 * q), 0, TAU, 64, Color(GOLD, 1.0 - q), 6.0 * (1.0 - q) + 1.0)


## PC health (bottom left): portrait, the current number large and the maximum small, and one bar
## in 25-point notches with health, armour and shield layers; lost health drains as a pale trail.
func _pc_health(u: Unit, now: float) -> void:
	var k := _hs()
	var tot := u.hp + u.armor + u.shield
	if tot < _ghost_hp - 0.5:
		if _ghost_t <= 0.0:
			_ghost_t = now + 0.4
		elif now > _ghost_t:
			_ghost_hp = move_toward(_ghost_hp, tot, get_process_delta_time() * maxf(60.0, (_ghost_hp - tot) * 3.0))
	else:
		_ghost_hp = tot
		_ghost_t = 0.0
	var base := Vector2(safe.position.x + 24.0 * k, safe.end.y - 26.0 * k)
	if touch_mode:   # phones: thumbs cover the bottom left, so health sits top left under the buttons
		base.y = safe.position.y + 72.0 + 92.0 * k
	# no backing plate (Overwatch style): shadowed text and blocks straight over the game
	token(u.hero.key, base + Vector2(28, -44) * k, 28.0 * k, u.hero.color, 2.5, true)
	var x := base.x + 66.0 * k
	stext(Rect2(x, base.y - 92.0 * k, 260 * k, 20 * k), Loc.upper(String(u.hero.name)), int(14 * k), BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var big := str(ceili(tot))
	var low := u.hp_frac() < 0.3 and u.alive
	var bc := RED if low else BONE
	if low:
		bc = bc.lerp(BONE, 0.5 + 0.5 * sin(now * 8.0))
	stext(Rect2(x, base.y - 76.0 * k, 160 * k, 44 * k), big, int(40 * k), bc, HORIZONTAL_ALIGNMENT_LEFT, true)
	var bw := bold.get_string_size(big, HORIZONTAL_ALIGNMENT_LEFT, -1, int(40 * k)).x
	stext(Rect2(x + bw + 6.0 * k, base.y - 58.0 * k, 120 * k, 20 * k), "/ %d" % int(u.total_max()) + ("  +%d" % ceili(u.over) if u.over >= 1.0 else ""), int(15 * k), BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var bar := Rect2(x, base.y - 26.0 * k, 260.0 * k, 14.0 * k)
	health_bar(bar, u, BONE, true, _ghost_hp)


## "4 v 5": how many of each side are up, above the kill feed (your side first, in its colour).
func _alive_counter(m: Match, u: Unit, top_right: Vector2) -> void:
	var ours := 0
	var theirs := 0
	for v in m.units:
		if v.alive:
			if v.team == u.team:
				ours += 1
			else:
				theirs += 1
	var parts := [[str(ours), GameData.TEAM_COLOR[0]], ["  v  ", ASH], [str(theirs), GameData.TEAM_COLOR[1]]]
	var x := top_right.x
	for i in range(parts.size() - 1, -1, -1):
		var w := bold.get_string_size(parts[i][0], HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
		x -= w
		text(Rect2(x, top_right.y, w + 2.0, 24), parts[i][0], 18, parts[i][1], HORIZONTAL_ALIGNMENT_LEFT, true, true)


func _draw_pause() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(0.030, 0.065, 0.070, 0.8))
	var p := Rect2((vw - 420.0) / 2.0, (vh - 362.0) / 2.0, 420, 362)
	draw_rect(p, FELT)
	frame(p, LINE)
	text(Rect2(p.position + Vector2(24, 18), Vector2(p.size.x - 48, 60)), Loc.t("paused"), 40, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var y := p.position.y + 96.0
	button(Rect2(p.position.x + 24, y, p.size.x - 48, 52), Loc.t("resume"), "resume", true, 20)
	y += 62.0
	var hb := (p.size.x - 56.0) / 2.0
	button(Rect2(p.position.x + 24, y, hb, 52), Loc.t("settings"), "panel:settings", false, 17)
	button(Rect2(p.position.x + 32 + hb, y, hb, 52), Loc.t("feedback"), "panel:feedback", false, 17)
	y += 62.0
	button(Rect2(p.position.x + 24, y, p.size.x - 48, 52), Loc.t("leave"), "quit", false, 18)
	if admin_allowed():
		button(Rect2(p.position.x + 24, p.end.y + 10, p.size.x - 48, 40), "ADMIN / TEST  (F9)", "adm:open", false, 15)
	_draw_voices(p)


## Beside the pause panel in an online match: everyone else, with their mic state and a button to
## mute or unmute their voice for you (#38).
func _draw_voices(p: Rect2) -> void:
	var net: Net = main.net
	if not net.in_match:
		return
	var ids := net.players.keys().filter(func(k: int) -> bool: return k != net.my_id())
	if ids.is_empty():
		return
	var w := 300.0
	var r := Rect2(minf(p.end.x + 12.0, vw - w - 8.0), p.position.y, w, 56.0 + ids.size() * 40.0)
	draw_rect(r, FELT)
	frame(r, LINE)
	text(Rect2(r.position + Vector2(16, 12), Vector2(w - 32, 24)), Loc.t("voices"), 17, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var y := r.position.y + 48.0
	for id in ids:
		var pl: Dictionary = net.players[id]
		var mt: bool = main.voice.muted.get(int(id), false)
		var off := mt or String(pl.get("mic", "")) == "off"
		var col := Color(0.45, 0.95, 0.5) if main.voice.speaking.has(int(id)) and not mt else Color(BONE, 0.6)
		_mic_icon(Vector2(r.position.x + 26, y + 18), col, 0.6, off)
		text(Rect2(r.position.x + 44, y, w - 140, 36), String(pl.name), 14, GameData.TEAM_COLOR[int(pl.team)].lightened(0.35), HORIZONTAL_ALIGNMENT_LEFT, true, true)
		button(Rect2(r.end.x - 92, y + 4, 80, 28), Loc.t("net_b_unmute") if mt else Loc.t("net_b_mute"), "lob:mute:%d" % id, false, 11, mt)
		y += 40.0


## The hero picker in a match, as in Overwatch's spawn room: it opens only in your base, over the
## live game (no pause), and the change is instant. It closes by itself when you leave the base.
func _draw_hero_pick() -> void:
	var m: Match = main.match_node
	var u := m.player
	draw_rect(Rect2(0, vh * 0.1, vw, vh * 0.62), Color(0.030, 0.065, 0.070, 0.6))
	stext(Rect2(0, vh * 0.12, vw, 44), Loc.t("change_hero"), 34, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
	var note := Loc.t("pick_online") if main.net.active() else Loc.t("pick_now")
	stext(Rect2(0, vh * 0.12 + 48, vw, 20), note, 14, GOLD, HORIZONTAL_ALIGNMENT_CENTER)
	if not main.net.active():
		var heroes := GameData.side(main.side)
		var cw := minf(180.0, (vw - 80.0 - (heroes.size() - 1) * 14.0) / heroes.size())
		var ch := cw * 1.25
		var x0 := (vw - (heroes.size() * cw + (heroes.size() - 1) * 14.0)) / 2.0
		var y0 := vh * 0.12 + 90.0
		var nxt: Dictionary = m.next_hero if not m.next_hero.is_empty() else u.hero
		for i in heroes.size():
			var h: Dictionary = heroes[i]
			var r := Rect2(x0 + i * (cw + 14.0), y0, cw, ch)
			var sel: bool = h.key == nxt.key
			draw_rect(r, FELT2 if sel else (Color(0.100, 0.204, 0.220, 0.94) if _hover(r) else FELT))
			frame(r, GOLD if sel else LINE, 3.0 if sel else 1.0)
			token(h.key, r.position + Vector2(cw / 2.0, ch * 0.4), cw * 0.3, h.color, 2.5)
			text(Rect2(r.position + Vector2(0, ch * 0.72), Vector2(cw, 24)), Loc.upper(String(h.name)), int(clampf(cw * 0.1, 12, 18)), BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
			text(Rect2(r.position + Vector2(0, ch * 0.72 + 24), Vector2(cw, 16)), Loc.upper(GameData.txt(GameData.kit_of(h), "role")), 11, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true)
			hit(r, "dead_hero:" + String(h.key))
	button(Rect2((vw - 200.0) / 2.0, vh * 0.12 + 90.0 + minf(180.0, (vw - 80.0) / 4.0) * 1.25 + 18.0, 200, 46), Loc.t("back_pause"), "hero_back", false, 17)


## The hero button in a match, next to pause (and the mic): your hero's portrait; opens the picker.
func hero_rect() -> Rect2:
	return Rect2(safe.position + Vector2(132.0 if _mic_shown() else 72.0, 10), Vector2(52, 52))


func _draw_end() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(0.030, 0.065, 0.070, 0.82))
	var m: Match = main.match_node
	var u := m.player
	var draw_game := m.winner < 0
	var won := m.winner == u.team
	var pw := minf(660.0, vw - 40.0)
	var ph := minf(vh - 40.0, 600.0)
	var p := Rect2((vw - pw) / 2.0, (vh - ph) / 2.0, pw, ph)
	draw_rect(p, FELT)
	frame(p, LINE)
	var x := p.position.x + 24.0
	var w := pw - 48.0
	var y := p.position.y + 16.0
	text(Rect2(x - 2, y, w, 70), Loc.t("draw") if draw_game else (Loc.t("victory") if won else Loc.t("defeat")), 60, BONE if draw_game else (GOLD if won else RED), HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 72.0
	var mine := int(m.score[u.team])
	var sub := Loc.t("draw_sub")
	if m.mode != "control":
		var info := m.hud(u.team)
		sub = Loc.t("final_score") % [Maps.txt(Maps.get_map(), "mode_name"), info.big[0], info.big[1]]
	elif not draw_game:
		sub = (Loc.t("won_sub") % [GameData.team_name(u.team), Loc.pct(mine)]) if won else (Loc.t("lost_sub") % [GameData.team_name(1 - u.team), Loc.pct(mine)])
	text(Rect2(x, y, w, 20), sub, 14, ASH)
	y += 32.0
	var cols := [0.0, 0.5, 0.6, 0.7, 0.85]
	var heads := [Loc.t("col_hero"), Loc.t("col_k"), Loc.t("col_d"), Loc.t("col_dmg"), Loc.t("col_heal")]
	for i in heads.size():
		text(Rect2(x + w * cols[i], y, w * 0.5 if i == 0 else w * 0.15, 16), heads[i], 11, ASH, HORIZONTAL_ALIGNMENT_LEFT if i == 0 else HORIZONTAL_ALIGNMENT_RIGHT, true)
	y += 20.0
	var rows: Array = main.end_rows
	var row_h := minf(26.0, (p.end.y - 84.0 - y) / maxf(1.0, rows.size()))
	for r in rows:
		draw_rect(Rect2(x, y + row_h - 1, w, 1), LINE)
		draw_rect(Rect2(x, y + 4, 3, row_h - 8), GameData.TEAM_COLOR[r.team])
		var c := GOLD if r.is_player else BONE
		token(r.hero.key, Vector2(x + 20, y + row_h * 0.5), minf(10.0, row_h * 0.4), GameData.TEAM_COLOR[r.team], 1.5, r.is_player)
		var nm: String = r.display_name() + (Loc.t("you_lower") if r.is_player else "")
		text(Rect2(x + 36, y, w * 0.5 - 26, row_h), nm, 14, c, HORIZONTAL_ALIGNMENT_LEFT, r.is_player, true)
		var nw := bold.get_string_size(nm, HORIZONTAL_ALIGNMENT_LEFT, -1, 14).x if r.is_player else font.get_string_size(nm, HORIZONTAL_ALIGNMENT_LEFT, -1, 14).x
		text(Rect2(x + 44 + nw, y, maxf(0.0, w * 0.5 - 34 - nw), row_h), String(r.hero.name), 11, ASH, HORIZONTAL_ALIGNMENT_LEFT, false, true)
		text(Rect2(x + w * cols[1], y, w * 0.08, row_h), str(r.kills), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[2], y, w * 0.08, row_h), str(r.deaths), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[3], y, w * 0.13, row_h), str(roundi(r.dealt)), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		text(Rect2(x + w * cols[4], y, w * 0.15, row_h), str(roundi(r.healed)), 14, c, HORIZONTAL_ALIGNMENT_RIGHT, false, true)
		y += row_h
	var bw := (w - 12.0) / 2.0
	var by := p.end.y - 24.0 - 52.0
	button(Rect2(x, by, bw, 52), Loc.t("rematch"), "again", true, 20)
	button(Rect2(x + bw + 12, by, bw, 52), Loc.t("change_hero"), "menu", false, 18)


# ------------------------------------------------------------------------------ input

func _hit_id(p: Vector2) -> String:
	for i in range(_hits.size() - 1, -1, -1):
		if _hits[i].rect.has_point(p):
			return _hits[i].id
	return ""


## A drag that starts off every button on the home or hero screens turns the hero on the dais.
func _can_spin(id: String) -> bool:
	return id == "" and panel == "" and main.state == main.State.MENU


func _in_game() -> bool:
	return main != null and main.state == main.State.PLAYING


func _game_region(p: Vector2) -> String:
	if pause_rect().has_point(p):
		return "pause"
	if main.tutorial != null and tut_skip_rect().has_point(p):
		return "tut_skip"
	if hero_rect().has_point(p) and main.can_change_now() and not main.match_node.demo:
		return "hero"
	if _mic_shown() and mic_rect().has_point(p):
		return "mic"
	if not touch_mode:
		return ""
	# the nearest button whose touch area (circle + 2 mm) holds the point
	var best := ""
	var bd := INF
	for key in BTN_MM:
		var d := p.distance_to(btn_c(key))
		if d < btn_r(key) + SLOP_MM * _pxmm and d < bd:
			bd = d
			best = key
	return best


func _look(delta: Vector2, sens: float) -> void:
	sens *= Settings.sensitivity
	look_yaw = wrapf(look_yaw + delta.x * sens, -PI, PI)
	look_pitch = clampf(look_pitch - delta.y * sens * (-1.0 if Settings.invert_y else 1.0), -PITCH_LIMIT, PITCH_LIMIT)


var _pinch := {}   ## touch index -> position, for two-finger zoom on the menu hero (#48)


## Zoom on the hero in the menus (#48): the mouse wheel, a trackpad pinch, or two fingers.
func _menu_zoom(event: InputEvent) -> void:
	if _in_game() or panel != "" or not menu_tab in ["home", "heroes"]:
		_pinch.clear()
		return
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			main.zoom_menu(0.9)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			main.zoom_menu(1.0 / 0.9)
	elif event is InputEventMagnifyGesture:
		main.zoom_menu(1.0 / event.factor)
	elif event is InputEventScreenTouch:
		if event.pressed:
			_pinch[event.index] = event.position
		else:
			_pinch.erase(event.index)
	elif event is InputEventScreenDrag and _pinch.has(event.index):
		if _pinch.size() == 2:
			var ids := _pinch.keys()
			var before: float = (_pinch[ids[0]] as Vector2).distance_to(_pinch[ids[1]])
			_pinch[event.index] = event.position
			var after: float = (_pinch[ids[0]] as Vector2).distance_to(_pinch[ids[1]])
			if before > 10.0 and after > 10.0:
				main.zoom_menu(before / after)
		else:
			_pinch[event.index] = event.position


func _input(event: InputEvent) -> void:
	if main == null:
		return
	_menu_zoom(event)
	if event is InputEventScreenTouch:
		touch_mode = true
		_on_touch(event.index, event.position, event.pressed)
	elif event is InputEventScreenDrag:
		if panel == "layout" and event.index == _lay_id:
			_lay_move(event.position)
		elif event.index == _move_id:
			_move_cur = event.position
			if (_move_cur - _move_origin).length() > stick_r() * 1.4:   # the stick follows a thumb that slides past it
				_move_origin = _move_cur - (_move_cur - _move_origin).normalized() * stick_r() * 1.4
		elif event.index == _look_id:
			_look(event.position - _look_last, TOUCH_LOOK)
			_look_last = event.position
		elif event.index == _fire_id:
			_look(event.position - _fire_last, TOUCH_LOOK)   # drag the fire button to aim while shooting
			_fire_last = event.position
		elif event.index == _spin_id and _pinch.size() < 2:
			main.spin_showcase(event.relative.x)
	elif event is InputEventMouseMotion:
		mouse_pos = event.position
		if panel == "layout" and _lay_id == -2:
			_lay_move(event.position)
		if _spin_mouse and not touch_mode:
			main.spin_showcase(event.relative.x)
		if _in_game() and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
			_look(event.relative, MOUSE_LOOK)
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT:
		mouse_right = event.pressed and _in_game() and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED
		if mouse_right:
			alt_q = true
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		mouse_pos = event.position
		mouse_down = event.pressed
		if panel == "layout" and _layout_touch(-2, event.position, event.pressed):
			return
		if _in_game() and not _ui_over_game():
			if event.pressed and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
				if pause_rect().has_point(event.position):
					main.on_button("pause")
				elif main.tutorial != null and tut_skip_rect().has_point(event.position):
					main.on_button("tut:skip")
				elif hero_rect().has_point(event.position) and main.can_change_now():
					main.on_button("hero_pick")
				else:
					main.capture_mouse()
		else:
			if event.pressed:
				_pressed_id = _hit_id(event.position)
				_spin_mouse = _can_spin(_pressed_id)
			else:
				_spin_mouse = false
				var id := _hit_id(event.position)
				if id != "" and id == _pressed_id:
					main.on_button(id)
				_pressed_id = ""
	elif event is InputEventKey and event.pressed and not event.echo:
		if panel == "keys" and _rebind != "":
			if event.keycode != KEY_ESCAPE:
				Settings.keys[_rebind] = event.physical_keycode
				Settings.save()
			_rebind = ""
			return
		if panel != "":
			if event.keycode == KEY_ESCAPE:
				close_panel()
			return   # typing feedback: keys are text, not game controls
		if main.state == main.State.MENU and login_gate() != "":
			return   # the login and sign-up pages: only buttons and the name box
		if main.state == main.State.MENU:
			match event.keycode:
				KEY_H: ui_hidden = not ui_hidden
				KEY_ENTER, KEY_KP_ENTER: main.on_button("ride" if menu_tab == "play" else "tab:play")
				KEY_ESCAPE:
					if ui_hidden:
						ui_hidden = false
					else:
						menu_tab = "home"
			return
		var pk: Key = event.physical_keycode
		if pk == Settings.key("skill"): skill_q = true
		elif pk == Settings.key("skill2"): skill2_q = true
		elif pk == Settings.key("ult"): ult_q = true
		elif pk == Settings.key("jump"): jump_q = true
		elif pk == Settings.key("hero"): main.on_button("hero_pick")
		match event.keycode:
			KEY_ESCAPE, KEY_P: main.on_button("pause_toggle")
			KEY_F1: if main.tutorial != null: main.on_button("tut:skip")
			KEY_F9: if admin_allowed(): main.on_button("adm:open")


func _on_touch(index: int, p: Vector2, pressed: bool) -> void:
	if panel == "layout" and _layout_touch(index, p, pressed):
		return
	if not _in_game() or _ui_over_game():
		if pressed:
			_button_touch[index] = _hit_id(p)
			_pressed_id = _button_touch[index]
			if _spin_id < 0 and _can_spin(_pressed_id):
				_spin_id = index
		else:
			if index == _spin_id:
				_spin_id = -1
			var started: String = _button_touch.get(index, "")
			_button_touch.erase(index)
			var id := _hit_id(p)
			if id != "" and id == started:
				main.on_button(id)
			_pressed_id = ""
		return
	if pressed:
		match _game_region(p):
			"pause": main.on_button("pause")
			"hero": main.on_button("hero_pick")
			"tut_skip": main.on_button("tut:skip")
			"mic": main.voice.ptt_down = not main.voice.ptt_down   # phones: tap to talk, tap to stop
			"fire":
				_fire_id = index
				_fire_last = p
			"jump": jump_q = true
			"ult": ult_q = true
			"skill": skill_q = true
			"skill2": skill2_q = true
			"alt":
				_alt_id = index
				alt_q = true
			_:
				if p.x < vw * 0.42 and _move_id < 0:
					_move_id = index
					_move_origin = p
					_move_cur = p
				elif _look_id < 0:
					_look_id = index
					_look_last = p
	else:
		if index == _move_id:
			_move_id = -1
		if index == _look_id:
			_look_id = -1
		if index == _fire_id:
			_fire_id = -1
		if index == _alt_id:
			_alt_id = -1


func reset_input() -> void:
	_move_id = -1
	_look_id = -1
	_fire_id = -1
	_alt_id = -1
	_button_touch.clear()
	skill_q = false
	skill2_q = false
	alt_q = false
	mouse_right = false
	ult_q = false
	jump_q = false
	mouse_down = false


## The player's intent this frame: view angles, move stick relative to the view (x = strafe right,
## y = forward), and buttons.
func read_player() -> Dictionary:
	var mv := Vector2.ZERO
	if Input.is_physical_key_pressed(Settings.key("left")) or Input.is_physical_key_pressed(KEY_LEFT): mv.x -= 1.0
	if Input.is_physical_key_pressed(Settings.key("right")) or Input.is_physical_key_pressed(KEY_RIGHT): mv.x += 1.0
	if Input.is_physical_key_pressed(Settings.key("fwd")) or Input.is_physical_key_pressed(KEY_UP): mv.y += 1.0
	if Input.is_physical_key_pressed(Settings.key("back")) or Input.is_physical_key_pressed(KEY_DOWN): mv.y -= 1.0
	if _move_id >= 0:
		var d := _move_cur - _move_origin
		if d.length() > stick_r() * 0.12:   # dead zone: 12% of the stick
			var n := d / maxf(d.length(), stick_r())
			mv = Vector2(n.x, -n.y)   # stick up = forward
	if mv.length() > 1.0:
		mv = mv.normalized()
	var fire := _fire_id >= 0 or (mouse_down and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED)
	# Alt fire repeats while held (right mouse button or the ALT button).
	var alt := alt_q or _alt_id >= 0 or (mouse_right and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED)
	var cmd := { move = mv, yaw = look_yaw, pitch = look_pitch, fire = fire, jump = jump_q or Input.is_physical_key_pressed(Settings.key("jump")),
		alt = alt, skill = skill_q, skill2 = skill2_q, ult = ult_q }
	for slot in ["skill", "skill2", "ult"]:
		if cmd[slot]:
			_pressed_t[slot] = _now()   # a short glow on the button
	skill_q = false
	skill2_q = false
	alt_q = false
	ult_q = false
	jump_q = false
	return cmd


# ------------------------------------------------------------------------------ panels: settings, feedback, story

## Feedback is always saved in user://feedback/, then sent to the Supabase feedback table, or,
## with no backend configured, opened as a filled-in GitHub issue in the browser.


func open_panel(which: String) -> void:
	panel = which
	_fb_status = ""
	if which == "feedback":
		_fb_rating = 0
		_fb_kind = "bug"
		if _fb_box == null:
			_fb_box = TextEdit.new()
			_fb_box.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
			_fb_box.add_theme_font_override("font", font)
			_fb_box.add_theme_font_size_override("font_size", 16)
			add_child(_fb_box)
		_fb_box.text = ""
		_fb_box.placeholder_text = Loc.t("fb_hint")
	main.release_mouse()


func close_panel() -> void:
	panel = ""
	main.voice.testing = false   # the mic test ends with the settings
	if _fb_box != null:
		_fb_box.visible = false
		_fb_box.release_focus()
	if DisplayServer.has_feature(DisplayServer.FEATURE_VIRTUAL_KEYBOARD):
		DisplayServer.virtual_keyboard_hide()


func _panel_rect(w: float, h: float) -> Rect2:
	w = minf(w, vw - 32.0)
	h = minf(h, vh - 24.0)
	return Rect2((vw - w) / 2.0, (vh - h) / 2.0, w, h)


func _draw_panel() -> void:
	draw_rect(Rect2(0, 0, vw, vh), Color(0.02, 0.03, 0.05, 0.7 if panel == "layout" else 0.78))
	hit(Rect2(0, 0, vw, vh), "panel:none")   # swallows taps outside the panel
	match panel:
		"layout": _draw_layout()
		"settings": _draw_settings()
		"feedback": _draw_feedback()
		"story": _draw_story()
		"lobby": _draw_lobby()
		"avatar": _draw_avatar_picker()
		"admin": _draw_admin()
		"keys": _draw_keys()
	if panel != "feedback" and _fb_box != null:
		_fb_box.visible = false
	if _ip_box != null and (panel != "lobby" or main.net.active()):
		_ip_box.visible = false
	if _pass_box != null and (panel != "lobby" or main.net.active()):
		_pass_box.visible = false
	if _name_box != null and panel != "settings":
		_name_box.visible = false


## A row: label on the left, a set of choice buttons on the right.
func _choice_row(p: Rect2, y: float, label: String, choices: Array, ids: Array, current: int) -> void:
	text(Rect2(p.position.x + 24, y, p.size.x * 0.4, 40), label, 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	var x0 := p.position.x + p.size.x * 0.42
	var w := (p.end.x - 24.0 - x0 - 8.0 * (choices.size() - 1)) / choices.size()
	for i in choices.size():
		button(Rect2(x0 + i * (w + 8.0), y, w, 40), choices[i], ids[i], false, 14, i == current)


func _step_row(p: Rect2, y: float, label: String, value: String, id: String) -> void:
	text(Rect2(p.position.x + 24, y, p.size.x * 0.4, 40), label, 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	var x0 := p.position.x + p.size.x * 0.42
	var w := p.end.x - 24.0 - x0
	button(Rect2(x0, y, 56, 40), "−", id + ":-", false, 20)
	text(Rect2(x0 + 56, y, w - 112, 40), value, 16, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	button(Rect2(x0 + w - 56, y, 56, 40), "+", id + ":+", false, 20)


# ------------------------------------------------------------------------------ phone button layout editor

var _lay_sel := "fire"   ## the button picked in the editor
var _lay_id := -99       ## the finger dragging it (-2 = the mouse)
var _lay_off := Vector2.ZERO


## Shows the phone buttons over the scene: drag one to move it, tap it and use − / + to resize
## it. The move-stick zone and the look area are shaded; buttons closer than 2 mm turn red.
func _draw_layout() -> void:
	var hk: String = main.chosen.key if main.chosen is Dictionary and main.chosen.has("key") else "alp"
	draw_rect(Rect2(0, 0, vw * 0.42, vh), Color(0.25, 0.85, 0.8, 0.06))
	text(Rect2(safe.position.x + 24, vh * 0.5 - 20, vw * 0.42 - 48, 40), Loc.t("lay_move"), 22, Color(BONE, 0.5), HORIZONTAL_ALIGNMENT_CENTER, true, true)
	text(Rect2(vw * 0.42, vh * 0.22, vw * 0.4, 40), Loc.t("lay_look"), 22, Color(BONE, 0.5), HORIZONTAL_ALIGNMENT_CENTER, true, true)
	draw_arc(safe.position + Vector2(1, -1) * 22.0 * _pxmm + Vector2(0, safe.size.y), stick_r(), 0, TAU, 48, Color(1, 1, 1, 0.4), 3.0)
	var keys: Array = BTN_MM.keys()
	for key: String in keys:
		var c := btn_c(key)
		var r := btn_r(key)
		var close := false
		for other: String in keys:
			if other != key and c.distance_to(btn_c(other)) < r + btn_r(other) + SLOP_MM * _pxmm:
				close = true
		var o := Settings.button_opacity
		draw_circle(c, r, Color(0.030, 0.065, 0.070, 0.62 * o))
		_draw_icon(icon("any", "jump") if key == "jump" else icon(hk, key), c, r * 1.1, Color(BONE, maxf(o, 0.5)))
		draw_arc(c, r, 0, TAU, 48, RED if close else (GOLD if key == _lay_sel else Color(BONE, 0.6)), 4.0 if key == _lay_sel else 2.0)
	# tool bar at the top
	var w := minf(vw - 40.0, 980.0)
	var x := (vw - w) / 2.0
	var y := safe.position.y + 12.0
	draw_rect(Rect2(x, y, w, 104), Color(0.040, 0.092, 0.100, 0.92))
	text(Rect2(x + 14, y + 6, w - 28, 22), Loc.t("lay_hint"), 13, ASH, HORIZONTAL_ALIGNMENT_CENTER)
	var bw := (w - 28.0 - 6.0 * 8.0) / 9.0
	var by := y + 38.0
	var sc: float = float(_lay(_lay_sel)[2]) if _lay(_lay_sel).size() > 2 else 1.0
	button(Rect2(x + 14, by, bw, 52), "−", "set:lsize:-", false, 22)
	text(Rect2(x + 14 + bw + 6, by, bw * 2.0, 52), Loc.t("lay_size") + "  " + Loc.pct(roundi(sc * 100.0)), 14, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true, true)
	button(Rect2(x + 14 + (bw + 6) * 3.0, by, bw, 52), "+", "set:lsize:+", false, 22)
	button(Rect2(x + 14 + (bw + 6) * 4.0, by, bw, 52), "◐ −", "set:bop:-", false, 16)
	button(Rect2(x + 14 + (bw + 6) * 5.0, by, bw, 52), "◐ +", "set:bop:+", false, 16)
	button(Rect2(x + 14 + (bw + 6) * 6.0, by, bw, 52), Loc.t("lay_big"), "set:lbig:0", false, 12, Settings.hud_scale >= 1.25)
	button(Rect2(x + 14 + (bw + 6) * 7.0, by, bw, 52), Loc.t("lay_reset"), "set:lreset:0", false, 13)
	button(Rect2(x + 14 + (bw + 6) * 8.0, by, bw, 52), Loc.t("lay_done"), "panel:settings", true, 15)


## Editor: a touch (or the mouse, index -2) on a button picks it and starts dragging it.
func _layout_touch(index: int, p: Vector2, pressed: bool) -> bool:
	if pressed:
		var best := ""
		var bd := INF
		for key: String in BTN_MM.keys():
			var d := p.distance_to(btn_c(key))
			if d < btn_r(key) + SLOP_MM * _pxmm and d < bd:
				bd = d
				best = key
		if best == "":
			return false
		_lay_sel = best
		_lay_id = index
		_lay_off = btn_c(best) - p
		return true
	if index == _lay_id:
		_lay_id = -99
		Settings.save()
		return true
	return false


func _lay_move(p: Vector2) -> void:
	var r := btn_r(_lay_sel)
	var c := (p + _lay_off).clamp(safe.position + Vector2(r, r), safe.end - Vector2(r, r))
	var mm := (c - safe.end) / (_pxmm * _hs())
	var l := _lay(_lay_sel)
	Settings.touch_layout[_lay_sel] = [snappedf(mm.x, 0.5), snappedf(mm.y, 0.5), float(l[2]) if l.size() > 2 else 1.0]


func lobby_ip() -> String:
	return _ip_box.text if _ip_box != null else ""


func lobby_pass() -> String:
	if _pass_box == null or _pass_box.text == "":
		return OS.get_environment("OTUKEN_PASS")   # tests
	return _pass_box.text


func mic_rect() -> Rect2:
	return Rect2(safe.position + Vector2(72, 10), Vector2(52, 52))


func _mic_shown() -> bool:
	return main.net.active() and Settings.voice_mode != "off"


## A small microphone drawn with shapes (the font has no icon for it).
func _mic_icon(c: Vector2, col: Color, k := 1.0, crossed := false) -> void:
	var lw := maxf(2.0 * k, 1.2)
	draw_rect(Rect2(c + Vector2(-5, -13) * k, Vector2(10, 16) * k), col)
	draw_circle(c + Vector2(0, -13) * k, 5.0 * k, col)
	draw_circle(c + Vector2(0, 3) * k, 5.0 * k, col)
	draw_arc(c + Vector2(0, 1) * k, 9.0 * k, 0.15, PI - 0.15, 12, col, lw)
	draw_line(c + Vector2(0, 10) * k, c + Vector2(0, 15) * k, col, lw)
	draw_line(c + Vector2(-5, 15) * k, c + Vector2(5, 15) * k, col, lw)
	if crossed:   # a slash, with a dark edge so it reads over the icon
		draw_line(c + Vector2(-11, -19) * k, c + Vector2(11, 17) * k, Color(0, 0, 0, 0.7), lw + 2.0)
		draw_line(c + Vector2(-11, -19) * k, c + Vector2(11, 17) * k, RED, lw)


## Over a player's head in an online match (#38): green and pulsing with their voice while they talk,
## a crossed-out mic when their voice chat is off or you muted them, a faint mic when it's on but quiet.
## Bots and offline matches show nothing.
func _head_mic(v: Unit, at: Vector2) -> void:
	var id: int = main.unit_peer(v)
	if id == 0 or id == main.net.my_id():
		return
	var pl: Dictionary = main.net.players.get(id, {})
	if pl.is_empty():
		return
	var lv: float = main.voice.level.get(id, 0.0)
	if main.voice.muted.get(id, false) or String(pl.get("mic", "")) == "off":
		draw_circle(at, 11.0, Color(0, 0, 0, 0.45))
		_mic_icon(at + Vector2(0, 1), Color(ASH, 0.85), 0.5, true)
	elif main.voice.speaking.has(id):
		var green := Color(0.45, 0.95, 0.5)
		draw_circle(at, 11.0 + 4.0 * lv, Color(green, 0.22 + 0.3 * lv))
		draw_arc(at, 13.0 + 7.0 * lv, 0, TAU, 24, Color(green, 0.5 + 0.4 * lv), 2.0)
		_mic_icon(at + Vector2(0, 1), green, 0.5 + 0.12 * lv)
	elif String(pl.get("mic", "")) != "":
		_mic_icon(at + Vector2(0, 1), Color(BONE, 0.45), 0.42)


## Buttons drawn over the running game take clicks and taps: the hero picker, the tutorial's end card.
func _ui_over_game() -> bool:
	return hero_pick or (main.tutorial != null and main.tutorial.finished())


func tut_skip_rect() -> Rect2:
	return Rect2(Vector2((vw + minf(620.0, vw - 40.0)) / 2.0 - 102.0, safe.position.y + 106.0), Vector2(90, 30))


## The tutorial's prompt under the score: step n of 9, what to do, how on this device, a progress
## bar. At the end, a card with "play a match" and "home" (#37).
func _draw_tutorial() -> void:
	var tut: Tutorial = main.tutorial
	var k := tut.key()
	var w := minf(620.0, vw - 40.0)
	if tut.finished():
		var r := Rect2((vw - w) / 2.0, vh * 0.26, w, 210)
		draw_rect(r, Color(0.040, 0.092, 0.100, 0.92))
		frame(r, GOLD, 2.0)
		text(Rect2(r.position + Vector2(24, 18), Vector2(w - 48, 40)), Loc.t("tut_done"), 30, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text_wrap(Rect2(r.position + Vector2(24, 64), Vector2(w - 48, 60)), Loc.t("tut_done_sub"), 14, ASH)
		var bw := (w - 58.0) / 2.0
		button(Rect2(r.position.x + 24, r.end.y - 70, bw, 50), Loc.t("tut_play"), "tut:play", true, 18)
		button(Rect2(r.position.x + 34 + bw, r.end.y - 70, bw, 50), Loc.t("tut_home"), "tut:home", false, 16)
		return
	var r := Rect2((vw - w) / 2.0, safe.position.y + 96.0, w, 92)
	draw_rect(r, Color(0.040, 0.092, 0.100, 0.85))
	frame(r, Color(GOLD, 0.8), 1.5)
	text(Rect2(r.position + Vector2(18, 10), Vector2(200, 16)), Loc.t("tut_step") % [tut.step + 1, Tutorial.STEPS.size() - 1], 11, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	stext(Rect2(r.position + Vector2(18, 26), Vector2(w - 130, 26)), Loc.t("tut_" + k), 20, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	stext(Rect2(r.position + Vector2(18, 54), Vector2(w - 36, 18)), Loc.t("tut_%s_%s" % [k, "touch" if touch_mode else "pc"]), 13, Color(BONE, 0.85))
	var bar := Rect2(r.position.x + 18, r.end.y - 12, w - 36, 4)
	draw_rect(bar, Color(1, 1, 1, 0.12))
	draw_rect(Rect2(bar.position, Vector2(bar.size.x * tut.progress, bar.size.y)), Color(0.45, 0.95, 0.5))
	var sk := tut_skip_rect()
	draw_rect(sk, Color(0, 0, 0, 0.3))
	frame(sk, LINE)
	text(sk, Loc.t("tut_skip") if touch_mode else Loc.t("tut_skip") + " (F1)", 11, BONE, HORIZONTAL_ALIGNMENT_CENTER, true, true)


## The first match in each mode: how it is won, under the score for a few seconds (#37).
func _draw_mode_note() -> void:
	if mode_note_t <= 0.0 or main.tutorial != null:
		return
	var a := clampf(mode_note_t, 0.0, 1.0)
	var w := minf(600.0, vw - 40.0)
	var r := Rect2((vw - w) / 2.0, safe.position.y + 96.0, w, 84)
	draw_rect(r, Color(0.040, 0.092, 0.100, 0.82 * a))
	frame(r, Color(GOLD, 0.7 * a), 1.5)
	var mode := Maps.mode()
	stext(Rect2(r.position + Vector2(18, 10), Vector2(w - 36, 22)), Loc.t("mode_how") % Maps.txt(Maps.get_map(), "name"), 15, Color(GOLD, a), HORIZONTAL_ALIGNMENT_LEFT, true)
	text_wrap(Rect2(r.position + Vector2(18, 36), Vector2(w - 36, 44)), Loc.t("mhelp_" + mode), 13, Color(BONE, a))


## Hero voice lines as captions, low in the middle like film subtitles: "Name: words". Ultimate lines
## are larger and gold-edged (#40).
func _draw_captions() -> void:
	var caps: Array[Dictionary] = main.lines.captions
	var y := vh * 0.74
	for i in range(caps.size() - 1, -1, -1):
		var c: Dictionary = caps[i]
		var a := clampf(float(c.t) / 0.4, 0.0, 1.0)
		var size := 17 if c.ult else 14
		var who := String(c.name) + ": "
		var ww := font.get_string_size(who, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var tw := font.get_string_size(String(c.text), HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var w := ww + tw + 24.0
		var r := Rect2((vw - w) / 2.0, y, w, size + 12.0)
		draw_rect(r, Color(0, 0, 0, 0.45 * a))
		if c.ult:
			frame(r, Color(GOLD, 0.6 * a))
		text(Rect2(r.position.x + 12, r.position.y, ww, r.size.y), who, size, Color(c.col, a), HORIZONTAL_ALIGNMENT_LEFT, true, true)
		text(Rect2(r.position.x + 12 + ww, r.position.y, tw + 4, r.size.y), String(c.text), size, Color(BONE, a), HORIZONTAL_ALIGNMENT_LEFT, false, true)
		y -= r.size.y + 4.0


## The first few online matches: a note under the score that voice chat is by distance, how to talk and
## how to change it (#38). Fades out after a few seconds.
func _draw_voice_note() -> void:
	if voice_note_t <= 0.0:
		return
	var a := clampf(voice_note_t, 0.0, 1.0)
	var w := minf(560.0, vw - 40.0)
	var r := Rect2((vw - w) / 2.0, safe.position.y + 96.0, w, 66)
	draw_rect(r, Color(0.040, 0.092, 0.100, 0.82 * a))
	frame(r, Color(0.45, 0.95, 0.5, 0.7 * a), 1.5)
	_mic_icon(r.position + Vector2(32, 34), Color(0.45, 0.95, 0.5, a))
	var how := Loc.t("vnote_ptt_touch" if touch_mode else "vnote_ptt") if Settings.voice_mode == "ptt" else \
		(Loc.t("vnote_open") if Settings.voice_mode == "open" else Loc.t("vnote_off"))
	stext(Rect2(r.position + Vector2(60, 8), Vector2(w - 70, 22)), Loc.t("vnote_title"), 15, Color(BONE, a), HORIZONTAL_ALIGNMENT_LEFT, true)
	stext(Rect2(r.position + Vector2(60, 30), Vector2(w - 70, 16)), how, 12, Color(BONE, 0.9 * a))
	stext(Rect2(r.position + Vector2(60, 46), Vector2(w - 70, 16)), Loc.t("vnote_change"), 11, Color(ASH, a))


## Player matches: rooms on the local network, or a room by address; then the room itself.
func _draw_lobby() -> void:
	var net: Net = main.net
	var p := _panel_rect(760, 560)
	draw_rect(p, Color(FELT, 1.0))
	frame(p, LINE)
	hit(p, "panel:none")
	var x := p.position.x + 24.0
	var w := p.size.x - 48.0
	var y := p.position.y + 16.0
	if not net.active():
		text(Rect2(x, y, w, 40), Loc.t("vs_players"), 30, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		text(Rect2(x, y + 42, w, 18), Loc.t("net_you") % net.my_name, 13, ASH)
		text(Rect2(x + w * 0.5, y + 10, w * 0.5, 18), Loc.t("net_pf_" + Net.platform()), 13, GOLD, HORIZONTAL_ALIGNMENT_RIGHT, true)
		y += 66.0
		var tw := 220.0
		button(Rect2(x, y, tw, 34), Loc.t("net_rooms"), "lob:tab:rooms", false, 13, lobby_tab == "rooms")
		button(Rect2(x + tw + 8, y, tw, 34), Loc.t("net_friends") % Settings.friends.size(), "lob:tab:friends", false, 13, lobby_tab == "friends")
		if Settings.group_leader != "":
			button(Rect2(x + w - 150, y, 150, 34), Loc.t("net_ungroup"), "lob:ungroup", false, 12)
		y += 44.0
		if lobby_tab == "friends":
			y = _draw_friends(net, x, y, w)
		else:
			if net.rooms.is_empty():
				text_wrap(Rect2(x, y, w, 60), Loc.t("net_searching"), 14, ASH)
				y += 60.0
			for ip in net.rooms.keys().slice(0, 3):
				var rm: Dictionary = net.rooms[ip]
				var r := Rect2(x, y, w, 48)
				draw_rect(r, FELT2)
				var ids: Array = rm.get("ids", [])
				var mark := ""
				if Settings.group_leader != "" and Settings.group_leader in ids:
					mark = Loc.t("net_group_here")
				else:
					for uid in ids:
						if Settings.friends.has(uid):
							mark = Loc.t("net_friend_here") % String(Settings.friends[uid])
							break
				if mark != "":
					frame(r, GOLD, 2.0)
				text(Rect2(x + 14, y + 4, w * 0.6, 22), String(rm.get("name", "?")), 17, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
				var mp := Maps.get_map(String(rm.get("map", "")))
				var info := "%s · %s · %d/%d" % [Maps.txt(mp, "mode_name"), Maps.txt(mp, "name"), int(rm.get("n", 0)), Net.MAX_PLAYERS]
				text(Rect2(x + 14, y + 26, w * 0.66, 18), info + ("  · " + mark if mark != "" else ""), 12, GOLD if mark != "" else ASH)
				if rm.get("lock", false):
					text(Rect2(r.end.x - 250, y + 6, 110, 36), Loc.t("net_locked"), 12, GOLD, HORIZONTAL_ALIGNMENT_RIGHT, true, true)
				button(Rect2(r.end.x - 130, y + 6, 120, 36), Loc.t("net_join"), "lob:join:" + String(ip), true, 15)
				y += 56.0
		y = maxf(y, p.position.y + 300.0)
		# the room password: set it when hosting, type it when joining a locked room
		text(Rect2(x, y, w, 18), Loc.t("net_pass"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		y += 22.0
		if _pass_box == null:
			_pass_box = LineEdit.new()
			_pass_box.add_theme_font_override("font", font)
			_pass_box.add_theme_font_size_override("font_size", 16)
			_pass_box.placeholder_text = Loc.t("net_pass_hint")
			_pass_box.secret = true
			_pass_box.max_length = 24
			add_child(_pass_box)
		_pass_box.visible = true
		_pass_box.position = Vector2(x, y)
		_pass_box.size = Vector2(w * 0.42, 48)
		button(Rect2(x + w * 0.42 + 10, y, w * 0.58 - 10, 48), Loc.t("net_host_locked") if lobby_pass().strip_edges() != "" else Loc.t("net_host"), "lob:host", true, 18)
		y += 62.0
		text(Rect2(x, y, w, 18), Loc.t("net_by_address"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
		y += 22.0
		if _ip_box == null:
			_ip_box = LineEdit.new()
			_ip_box.add_theme_font_override("font", font)
			_ip_box.add_theme_font_size_override("font_size", 16)
			_ip_box.placeholder_text = "192.168.1.20"
			add_child(_ip_box)
		_ip_box.visible = true
		_ip_box.position = Vector2(x, y)
		_ip_box.size = Vector2(w - 190, 44)
		button(Rect2(x + w - 180, y, 180, 44), Loc.t("net_join"), "lob:join_ip", false, 15)
		y += 52.0
		if net_msg_text() != "":
			text(Rect2(x, y, w, 20), net_msg_text(), 13, RED)
		button(Rect2(x, p.end.y - 60, w, 44), Loc.t("close"), "lob:close", false, 16)
		return
	if net.players.is_empty():
		text(Rect2(x, y, w, 40), Loc.t("net_connecting"), 26, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
		button(Rect2(x, p.end.y - 60, w, 44), Loc.t("net_leave"), "lob:leave", false, 16)
		return
	# the room
	text(Rect2(x, y, w * 0.7, 36), net.room_name, 26, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(x + w * 0.5, y + 6, w * 0.5, 18), (Loc.t("net_host_badge") if net.is_host() else Loc.t("net_joined")) + " · " + Loc.t("net_pf_" + Net.platform()) + ("  · " + Loc.t("net_locked") if net.locked else ""), 12, GOLD, HORIZONTAL_ALIGNMENT_RIGHT, true)
	y += 42.0
	var mw := (w - 16.0) / 3.0
	for i in Maps.LIST.size():
		var mp: Dictionary = Maps.LIST[i]
		var r := Rect2(x + i * (mw + 8.0), y, mw, 44)
		if net.is_host():
			button(r, "", "lob:map:" + mp.key, false, 14, net.map_key == mp.key)
		else:
			draw_rect(r, FELT2 if net.map_key == mp.key else Color(0.120, 0.241, 0.260, 0.5))
			if net.map_key == mp.key:
				frame(r, GOLD, 2.0)
		text(Rect2(r.position + Vector2(0, 3), Vector2(mw, 20)), Maps.txt(mp, "mode_name"), 14, BONE, HORIZONTAL_ALIGNMENT_CENTER, true)
		text(Rect2(r.position + Vector2(0, 24), Vector2(mw, 16)), Maps.txt(mp, "name"), 11, GOLD, HORIZONTAL_ALIGNMENT_CENTER, true)
	y += 56.0
	# two teams, five seats each; empty seats are bots
	var cw := (w - 16.0) / 2.0
	var mates := net.group_mates(net.my_id())
	for t in 2:
		var cx := x + t * (cw + 16.0)
		text(Rect2(cx, y, cw, 18), Loc.upper(GameData.team_name(t)), 12, GameData.TEAM_COLOR[t], HORIZONTAL_ALIGNMENT_LEFT, true)
		var ry := y + 22.0
		var seats := 0
		for id in net.players:
			var pl: Dictionary = net.players[id]
			if int(pl.team) != t:
				continue
			var r := Rect2(cx, ry, cw, 38)
			var mine := int(id) == net.my_id()
			draw_rect(r, FELT2 if mine else Color(0.120, 0.241, 0.260, 0.6))
			if int(id) in mates:   # your group: a gold edge
				draw_rect(Rect2(cx, ry, 4, 38), GOLD)
			if main.voice.is_speaking(int(id)):
				frame(r, Color(0.45, 0.95, 0.5), 2.0)
			token(String(pl.hero), Vector2(cx + 20, ry + 19), 14, GameData.TEAM_COLOR[t], 1.5, mine)
			var nw := cw - 90.0 - (0.0 if mine else 126.0)
			var uid := String(pl.get("uid", ""))
			text(Rect2(cx + 42, ry + 2, nw, 20), String(pl.name) + (" *" if Net.is_friend(uid) else ""), 14, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
			var hn := ""
			for h in GameData.HEROES:
				if h.key == pl.hero:
					hn = h.name
			text(Rect2(cx + 42, ry + 20, nw, 16), hn, 11, ASH)
			if not mine:   # ask into your group, add as a friend, mute their voice
				var bx := r.end.x - 60.0 - 126.0
				if not int(id) in mates:
					button(Rect2(bx, ry + 6, 40, 26), Loc.t("net_b_group"), "lob:group:%d" % id, false, 10)
				if not Net.is_friend(uid):
					button(Rect2(bx + 42, ry + 6, 40, 26), Loc.t("net_b_friend"), "lob:friend:%d" % id, false, 10)
				var mt: bool = main.voice.muted.get(int(id), false)
				button(Rect2(bx + 84, ry + 6, 40, 26), Loc.t("net_b_unmute") if mt else Loc.t("net_b_mute"), "lob:mute:%d" % id, false, 10, mt)
			text(Rect2(r.end.x - 60, ry, 52, 38), "✓" if pl.ready else "…", 18, GOLD if pl.ready else ASH, HORIZONTAL_ALIGNMENT_RIGHT, true, true)
			ry += 42.0
			seats += 1
		while seats < Match.TEAM_SIZE:
			draw_rect(Rect2(cx, ry, cw, 38), Color(1, 1, 1, 0.03))
			text(Rect2(cx + 14, ry, cw - 20, 38), Loc.t("net_bot_seat"), 13, Color(ASH, 0.6), HORIZONTAL_ALIGNMENT_LEFT, false, true)
			ry += 42.0
			seats += 1
	y += 22.0 + 42.0 * Match.TEAM_SIZE + 8.0
	var me: Dictionary = net.players.get(net.my_id(), {})
	var bw := (w - 24.0) / 4.0
	button(Rect2(x, y, bw, 48), Loc.t("net_team"), "lob:team", false, 14)
	button(Rect2(x + bw + 8, y, bw, 48), Loc.t("net_not_ready") if me.get("ready", false) else Loc.t("net_ready"), "lob:ready", false, 14, me.get("ready", false))
	if net.is_host():
		var ok := net.all_ready()
		button(Rect2(x + 2 * (bw + 8), y, bw, 48), Loc.t("net_start") if ok else Loc.t("net_wait"), "lob:start" if ok else "panel:none", ok, 15)
	button(Rect2(x + 3 * (bw + 8), y, bw, 48), Loc.t("net_leave"), "lob:leave", false, 14)
	y += 58.0
	text(Rect2(x, y + 10, 120, 18), Loc.t("net_hero_hint"), 12, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	for i in GameData.HEROES.size():
		var h: Dictionary = GameData.HEROES[i]
		var c := Vector2(x + 150 + i * 50.0, y + 18)
		token(h.key, c, 19, GOLD if String(me.get("hero", "")) == h.key else LINE, 2.5 if String(me.get("hero", "")) == h.key else 1.5)
		hit(Rect2(c - Vector2(22, 22), Vector2(44, 44)), "hero:" + h.key)
	if not mates.is_empty():
		button(Rect2(x + w - 130, y, 130, 36), Loc.t("net_ungroup"), "lob:ungroup", false, 12)
	if net_msg_text() != "":
		text(Rect2(x, p.end.y + 6, w, 20), net_msg_text(), 13, GOLD)
	_draw_notes(x, p.position.y - 8.0, w)


## Group and friend requests waiting for an answer, above the room panel.
func _draw_notes(x: float, bottom: float, w: float) -> void:
	var y := bottom
	for i in range(main.notes.size() - 1, -1, -1):
		var n: Dictionary = main.notes[i]
		y -= 52.0
		var r := Rect2(x, y, w, 46)
		draw_rect(r, Color(FELT2, 0.98))
		frame(r, GOLD, 2.0)
		var msg := Loc.t("net_ask_group") if n.kind == "group" else Loc.t("net_ask_friend")
		text(Rect2(x + 14, y, w - 260, 46), msg % String(n.name), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		button(Rect2(r.end.x - 236, y + 6, 110, 34), Loc.t("net_yes"), "lob:yes:%d" % i, true, 14)
		button(Rect2(r.end.x - 118, y + 6, 110, 34), Loc.t("net_no"), "lob:no:%d" % i, false, 14)


## Friends, kept on this device. One shows as in a room when that room is on your network.
func _draw_friends(net: Net, x: float, y: float, w: float) -> float:
	if Settings.friends.is_empty():
		text_wrap(Rect2(x, y, w, 60), Loc.t("net_no_friends"), 14, ASH)
		return y + 70.0
	for uid in Settings.friends.keys().slice(0, 3):
		var r := Rect2(x, y, w, 44)
		draw_rect(r, FELT2)
		text(Rect2(x + 14, y, w * 0.4, 44), String(Settings.friends[uid]), 16, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		var ip := net.room_with(String(uid))
		if ip != "":
			text(Rect2(x + w * 0.4, y, w * 0.3, 44), Loc.t("net_in_room") % String(net.rooms[ip].get("name", "")), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, false, true)
			button(Rect2(r.end.x - 232, y + 5, 110, 34), Loc.t("net_join"), "lob:join:" + ip, true, 14)
		else:
			text(Rect2(x + w * 0.4, y, w * 0.3, 44), Loc.t("net_not_seen"), 12, ASH, HORIZONTAL_ALIGNMENT_LEFT, false, true)
		button(Rect2(r.end.x - 116, y + 5, 106, 34), Loc.t("net_unfriend"), "lob:unfriend:" + String(uid), false, 12)
		y += 50.0
	if Settings.friends.size() > 3:
		text(Rect2(x, y, w, 18), "+%d" % (Settings.friends.size() - 3), 12, ASH)
	return y


func net_msg_text() -> String:
	return main.net_msg


var _set_tab := "game"   ## settings tab: game, video, audio, controls


func _draw_settings() -> void:
	var p := _panel_rect(660, 640)
	draw_rect(p, Color(FELT, 1.0))
	frame(p, LINE)
	hit(p, "panel:none")
	text(Rect2(p.position.x + 24, p.position.y + 14, p.size.x - 48, 40), Loc.t("settings"), 30, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	# tabs
	var tabs := ["account", "game", "video", "audio", "voice", "controls"]
	var tw := (p.size.x - 48.0 - 8.0 * (tabs.size() - 1)) / tabs.size()
	for i in tabs.size():
		button(Rect2(p.position.x + 24 + i * (tw + 8.0), p.position.y + 62, tw, 40), Loc.t("tab_" + tabs[i]), "set:tab:" + tabs[i], false, 14, _set_tab == tabs[i])
	var step := minf(54.0, (p.size.y - 210.0) / 7.0)
	var y := p.position.y + 122.0
	if _name_box != null:
		_name_box.visible = false
	var pc := not touch_mode
	match _set_tab:
		"account":   # who you are: name, avatar, and the Google / Apple sign-in (#43, #44, #45, #49)
			_name_row(p, y)
			y += step
			text(Rect2(p.position.x + 24, y, p.size.x * 0.4, 40), Loc.t("set_avatar"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
			var fx0 := p.position.x + p.size.x * 0.42
			Avatars.draw(self, Settings.avatar, Vector2(fx0 + 20, y + 20), 18, GOLD, 2.0)
			button(Rect2(fx0 + 48, y, p.end.x - 24.0 - (fx0 + 48.0), 40), Loc.t("avatar_pick"), "panel:avatar", false, 13)
			hit(Rect2(fx0, y, 40, 40), "panel:avatar")
			y += step
			var acc := Accounts.inst
			var lx := p.position.x + 24.0
			var x1 := p.position.x + p.size.x * 0.42
			var rw := p.end.x - 24.0 - x1
			text(Rect2(lx, y, p.size.x * 0.4, 40), Loc.t("acc_title"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
			if Accounts.signed_in():
				text(Rect2(x1, y, rw - 130, 20), acc.email, 13, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
				text(Rect2(x1, y + 20, rw - 130, 18), Loc.t("acc_role") + ": " + Loc.t("role_" + acc.role), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
				button(Rect2(p.end.x - 24 - 120, y, 120, 40), Loc.t("acc_out"), "acc:out", false, 13)
			else:
				var bw := (rw - 8.0) / 2.0
				button(Rect2(x1, y, bw, 40), "Google", "acc:google", false, 14)
				button(Rect2(x1 + bw + 8, y, bw, 40), "Apple", "acc:apple", false, 14)
			y += step
			var st := acc.status if acc != null and acc.status != "" else (Loc.t("acc_offline") if not Backend.configured() else ("" if Accounts.signed_in() else Loc.t("acc_why")))
			text_wrap(Rect2(lx, y, p.size.x - 48, 40), st, 12, ASH)
		"game":
			_choice_row(p, y, Loc.t("set_view"), [Loc.t("view_tps"), Loc.t("view_fps")], ["set:view:tps", "set:view:fps"], 0 if Settings.third_person else 1)
			y += step
			_choice_row(p, y, Loc.t("set_dmg"), [Loc.t("off"), Loc.t("on")], ["set:dmg:0", "set:dmg:1"], 1 if Settings.damage_numbers else 0)
			y += step
			_choice_row(p, y, Loc.t("set_fps"), [Loc.t("off"), "FPS", Loc.t("perf_full")], ["set:fps:0", "set:fps:1", "set:fps:2"], Settings.perf)
			y += step
			_choice_row(p, y, Loc.t("set_lang"), ["Türkçe", "English"], ["set:lang:tr", "set:lang:en"], 0 if Loc.lang == "tr" else 1)
			y += step
			# the practice round again (#37), and on computers the log folder, side by side
			var full := p.size.x - 48.0
			var half := (full - 8.0) / 2.0 if not OS.has_feature("mobile") else full
			button(Rect2(p.position.x + 24, y, half, 40), Loc.t("tut_again"), "tut:start", false, 13)
			if not OS.has_feature("mobile"):
				button(Rect2(p.position.x + 32 + half, y, half, 40), Loc.t("logs_open"), "set:logs", false, 13)
		"video":
			_choice_row(p, y, Loc.t("set_preset"), [Loc.t("q_low"), Loc.t("q_med"), Loc.t("q_high"), Loc.t("q_custom")],
				["set:q:0", "set:q:1", "set:q:2", "set:none"], Settings.quality)
			y += step
			_step_row(p, y, Loc.t("set_scale"), Loc.pct(roundi(Settings.render_scale * 100.0)), "set:scale")
			y += step
			var caps: Array = Settings.FPS_CAPS.map(func(c: int) -> String: return Loc.t("cap_none") if c == 0 else str(c))
			_choice_row(p, y, Loc.t("set_cap"), caps, Settings.FPS_CAPS.map(func(c: int) -> String: return "set:cap:%d" % c), Settings.FPS_CAPS.find(Settings.fps_cap))
			y += step
			_choice_row(p, y, Loc.t("set_shadows"), [Loc.t("off"), Loc.t("sh_low"), Loc.t("sh_high")], ["set:sh:0", "set:sh:1", "set:sh:2"], Settings.shadows)
			y += step
			_choice_row(p, y, Loc.t("set_grass"), [Loc.t("off"), Loc.t("grass_some"), Loc.t("grass_full")], ["set:gr:0", "set:gr:1", "set:gr:2"], Settings.grass)
			y += step
			if pc and not OS.has_feature("mobile"):
				_choice_row(p, y, Loc.t("set_window"), [Loc.t("win_window"), Loc.t("win_borderless"), Loc.t("win_full")], ["set:win:0", "set:win:1", "set:win:2"], Settings.window_mode)
				y += step
				var res := Settings.resolution if Settings.resolution != "" else "%dx%d" % [DisplayServer.window_get_size().x, DisplayServer.window_get_size().y]
				_step_row(p, y, Loc.t("set_res"), res.replace("x", " × "), "set:res")
				y += step
				_choice_row(p, y, Loc.t("set_vsync"), [Loc.t("off"), Loc.t("on")], ["set:vs:0", "set:vs:1"], 1 if Settings.vsync else 0)
			else:
				text_wrap(Rect2(p.position.x + 24, y + 4, p.size.x - 48, 40), Loc.t("perf_note"), 13, ASH)
		"audio":
			_step_row(p, y, Loc.t("set_volume"), Loc.pct(roundi(Settings.volume * 100.0)), "set:vol")
			y += step
			_step_row(p, y, Loc.t("set_music"), Loc.pct(roundi(Settings.music_volume * 100.0)), "set:mvol")
			y += step
			_step_row(p, y, Loc.t("set_sfx"), Loc.pct(roundi(Settings.sfx_volume * 100.0)), "set:svol")
			y += step
			_step_row(p, y, Loc.t("set_lines"), Loc.pct(roundi(Settings.lines_volume * 100.0)), "set:lvol")
			y += step
			_step_row(p, y, Loc.t("set_amb"), Loc.pct(roundi(Settings.ambience_volume * 100.0)), "set:avol")
			y += step
			_choice_row(p, y, Loc.t("set_bgmute"), [Loc.t("off"), Loc.t("on")], ["set:bgm:0", "set:bgm:1"], 1 if Settings.bg_mute else 0)
			y += step
			_choice_row(p, y, Loc.t("set_subs"), [Loc.t("off"), Loc.t("on")], ["set:subs:0", "set:subs:1"], 1 if Settings.subtitles else 0)
		"voice":
			_choice_row(p, y, Loc.t("set_voice"), [Loc.t("off"), Loc.t("voice_ptt"), Loc.t("voice_open")], ["set:voice:off", "set:voice:ptt", "set:voice:open"], ["off", "ptt", "open"].find(Settings.voice_mode))
			y += step
			_step_row(p, y, Loc.t("set_voice_vol"), Loc.pct(roundi(Settings.voice_volume * 100.0)), "set:vvol")
			y += step
			_choice_row(p, y, Loc.t("set_noise"), [Loc.t("off"), Loc.t("ns_normal"), Loc.t("ns_strong")], ["set:ns:0", "set:ns:1", "set:ns:2"], Settings.noise_sup)
			y += step
			_step_row(p, y, Loc.t("set_msens"), Loc.pct(roundi(Settings.mic_sens * 100.0)), "set:msens")
			y += step
			_mic_test_row(p, y)
		"controls":
			_step_row(p, y, Loc.t("set_sens"), "%.1f×" % Settings.sensitivity, "set:sens")
			y += step
			_choice_row(p, y, Loc.t("set_invert"), [Loc.t("off"), Loc.t("on")], ["set:inv:0", "set:inv:1"], 1 if Settings.invert_y else 0)
			y += step
			_step_row(p, y, Loc.t("set_hud"), Loc.pct(roundi(Settings.hud_scale * 100.0)), "set:hud")
			y += step
			if not OS.has_feature("mobile"):
				button(Rect2(p.position.x + 24, y, p.size.x - 48, 40), Loc.t("keys_edit"), "panel:keys", false, 15)
				y += step
			if OS.has_feature("mobile") or touch_mode:
				_step_row(p, y, Loc.t("set_bop"), Loc.pct(roundi(Settings.button_opacity * 100.0)), "set:bop")
				y += step
				_choice_row(p, y, Loc.t("set_gyro"), [Loc.t("off"), Loc.t("on")], ["set:gyro:0", "set:gyro:1"], 1 if Settings.gyro else 0)
				y += step
				if Settings.gyro:
					_step_row(p, y, Loc.t("set_gsens"), "%.2f×" % Settings.gyro_sens, "set:gsens")
					y += step
				_choice_row(p, y, Loc.t("set_vib"), [Loc.t("off"), Loc.t("on")], ["set:vib:0", "set:vib:1"], 1 if Settings.vibration else 0)
				y += step
				button(Rect2(p.position.x + 24, y, p.size.x - 48, 40), Loc.t("lay_edit"), "panel:layout", false, 15)
	var note := Loc.t("voice_no_mic") if main.voice.mic_failed else ""
	if note == "" and _set_tab == "voice" and main.voice.testing:
		note = Loc.t("echo_note")
	text(Rect2(p.position.x + 24, p.end.y - 92, p.size.x - 48, 20), note, 12, ASH if note == Loc.t("echo_note") else RED)
	button(Rect2(p.position.x + 24, p.end.y - 64, p.size.x - 48, 48), Loc.t("close"), "panel:close", true, 18)


## Settings → Audio: a test button and a live meter of your microphone. The gold tick is where the
## gate opens; green means you would be heard, grey that it stays quiet (#39).
func _mic_test_row(p: Rect2, y: float) -> void:
	var v: Voice = main.voice
	var x0 := p.position.x + p.size.x * 0.42
	var w := p.end.x - 24.0 - x0
	button(Rect2(p.position.x + 24, y, p.size.x * 0.4 - 12.0, 40), Loc.t("mic_stop") if v.testing else Loc.t("mic_test"), "set:mtest", false, 14, v.testing)
	var bar := Rect2(x0, y + 12, w, 16)
	draw_rect(bar, Color(1, 1, 1, 0.1))
	var k := func(l: float) -> float: return clampf(sqrt(l / 0.5), 0.0, 1.0)   # a gentle curve: quiet voices still move it
	var lv: float = k.call(v.mic_level)
	var gt: float = k.call(v.gate())
	var open := v.mic_level > v.gate()
	draw_rect(Rect2(bar.position, Vector2(bar.size.x * lv, bar.size.y)), Color(0.45, 0.95, 0.5) if open else Color(ASH, 0.8))
	draw_rect(Rect2(bar.position.x + bar.size.x * gt - 1.5, bar.position.y - 4, 3, bar.size.y + 8), GOLD)
	if not v.testing and v._mic == null:
		text(Rect2(bar.position + Vector2(8, 0), bar.size), Loc.t("mic_idle"), 11, Color(BONE, 0.6), HORIZONTAL_ALIGNMENT_LEFT, false, true)


## The name other players see.
func _name_row(p: Rect2, y: float) -> void:
	text(Rect2(p.position.x + 24, y, p.size.x * 0.4, 40), Loc.t("set_name"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	if _name_box == null:
		_name_box = LineEdit.new()
		_name_box.max_length = 16
		_name_box.add_theme_font_override("font", bold)
		_name_box.add_theme_font_size_override("font_size", 16)
		_name_box.text = Settings.player_name
		_name_box.text_changed.connect(func(t: String) -> void:
			var clean := GameData.clean_name(t)
			if clean != "":
				Settings.player_name = clean
				main.net.my_name = clean
				Settings.save())
		var claim := func() -> void:   # signed in: the account keeps the name (checked by the database)
			if Accounts.signed_in() and Settings.player_name != Accounts.inst.username:
				Accounts.inst.claim_name(Settings.player_name)
		_name_box.text_submitted.connect(func(_t: String) -> void: claim.call())
		_name_box.focus_exited.connect(claim)
		add_child(_name_box)
	_name_box.visible = true
	_name_box.position = Vector2(p.position.x + p.size.x * 0.42, y)
	_name_box.size = Vector2(p.end.x - 24.0 - (p.position.x + p.size.x * 0.42), 40)


func _draw_feedback() -> void:
	var p := _panel_rect(640, 560)
	draw_rect(p, FELT)
	frame(p, LINE)
	hit(p, "panel:none")
	var x := p.position.x + 24.0
	var w := p.size.x - 48.0
	text(Rect2(x, p.position.y + 16, w, 40), Loc.t("feedback"), 30, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text_wrap(Rect2(x, p.position.y + 56, w, 40), Loc.t("fb_intro"), 13, ASH)
	var y := p.position.y + 92.0
	_choice_row(p, y, Loc.t("fb_kind"), [Loc.t("fb_bug"), Loc.t("fb_idea"), Loc.t("fb_other")], ["fb:kind:bug", "fb:kind:idea", "fb:kind:other"],
		["bug", "idea", "other"].find(_fb_kind))
	y += 52.0
	text(Rect2(x, y, p.size.x * 0.4, 40), Loc.t("fb_rating"), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
	var sx := p.position.x + p.size.x * 0.42
	for i in 5:
		var c := Vector2(sx + 22 + i * 46, y + 20)
		_star(c, 17.0, GOLD if i < _fb_rating else Color(BONE, 0.25))
		hit(Rect2(c - Vector2(22, 22), Vector2(44, 44)), "fb:rate:%d" % (i + 1))
	y += 54.0
	var box := Rect2(x, y, w, p.end.y - 84.0 - y - 22.0)
	_fb_box.visible = true
	_fb_box.position = box.position
	_fb_box.size = box.size
	hit(box, "panel:none")
	if _fb_status != "":
		text(Rect2(x, box.end.y + 2, w, 20), _fb_status, 13, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	var bw := (w - 12.0) / 2.0
	button(Rect2(x, p.end.y - 64, bw, 48), Loc.t("fb_send"), "fb:send", true, 18)
	button(Rect2(x + bw + 12, p.end.y - 64, bw, 48), Loc.t("close"), "panel:close", false, 18)


## The avatar grid (#49): every built-in avatar; a tap picks it and closes the grid.
func _draw_avatar_picker() -> void:
	var cols := 8
	var rows := ceili(Avatars.COUNT / float(cols))
	var cell := minf(84.0, (minf(vh, safe.size.y) - 170.0) / rows)
	var p := _panel_rect(cols * cell + 48.0, rows * cell + 150.0)
	draw_rect(p, FELT)
	frame(p, LINE)
	hit(p, "panel:none")
	text(Rect2(p.position.x + 24, p.position.y + 14, p.size.x - 48, 40), Loc.t("set_avatar"), 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var x0 := p.position.x + 24.0
	var y0 := p.position.y + 62.0
	for i in Avatars.COUNT:
		var c := Vector2(x0 + (i % cols + 0.5) * cell, y0 + (i / cols + 0.5) * cell)
		var on := i == Settings.avatar
		Avatars.draw(self, i, c, cell * 0.4, GOLD if on else Color(BONE, 0.25), 3.0 if on else 1.5)
		hit(Rect2(c - Vector2(cell, cell) * 0.5, Vector2(cell, cell)), "avatar:%d" % i)
	button(Rect2(p.end.x - 184, p.end.y - 64, 160, 48), Loc.t("close"), "panel:settings", false, 18)


func _star(c: Vector2, r: float, col: Color) -> void:
	var pts := PackedVector2Array()
	for i in 10:
		var a := -PI / 2.0 + i * PI / 5.0
		pts.append(c + Vector2(cos(a), sin(a)) * (r if i % 2 == 0 else r * 0.45))
	draw_colored_polygon(pts, col)


func _draw_story() -> void:
	var hero: Dictionary = main.chosen
	var p := _panel_rect(760, 640)
	draw_rect(p, FELT)
	frame(p, LINE)
	hit(p, "panel:none")
	var x := p.position.x + 28.0
	var w := p.size.x - 56.0
	var y := p.position.y + 18.0
	text(Rect2(x, y, w, 18), Loc.upper(GameData.txt(AbilityData.kit_for(hero), "role")), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 18.0
	token(hero.key, Vector2(x + 24, y + 24), 23, hero.color, 2.5)
	text(Rect2(x + 56, y, w - 56, 46), Loc.upper(String(hero.name)), 34, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	# matchups, top right: who this hero does well against, and who to watch out for
	var cn: Array = HeroStory.COUNTERS.get(hero.key, [[], []])
	for row in 2:
		var ry := p.position.y + 16.0 + row * 34.0
		text(Rect2(p.end.x - 250, ry + 6, 130, 18), Loc.t("vs_strong" if row == 0 else "vs_weak"), 11, Color(0.55, 1.0, 0.6) if row == 0 else RED, HORIZONTAL_ALIGNMENT_RIGHT, true)
		for j in cn[row].size():
			var hk: String = cn[row][j]
			var hc := Color.WHITE
			for h in GameData.HEROES:
				if h.key == hk:
					hc = h.color
			token(hk, Vector2(p.end.x - 100 + j * 34.0, ry + 15), 14, hc, 1.5)
	y += 54.0
	text(Rect2(x, y, w, 20), GameData.txt(hero, "title"), 14, ASH)
	y += 30.0
	var st := HeroStory.get_story(hero.key)
	text(Rect2(x, y, w, 18), Loc.t("story_myth"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 20.0
	y += text_wrap(Rect2(x, y, w, 300), st.story, 14, BONE) + 14.0
	text(Rect2(x, y, w, 18), Loc.t("story_play"), 12, GOLD, HORIZONTAL_ALIGNMENT_LEFT, true)
	y += 20.0
	for tip in st.tips:
		draw_circle(Vector2(x + 5, y + 9), 3.0, GOLD)
		y += text_wrap(Rect2(x + 16, y, w - 16, 80), tip, 13, BONE) + 6.0
	y += 6.0
	text(Rect2(x, y, w, 20), Loc.t("story_diff") % ["●".repeat(st.difficulty) + "○".repeat(3 - st.difficulty)], 13, ASH, HORIZONTAL_ALIGNMENT_LEFT, true)
	button(Rect2(x, p.end.y - 64, w, 48), Loc.t("close"), "panel:close", true, 18)


var _rebind := ""   ## the action waiting for its new key, "" when none


## Settings → Controls → Key bindings (#60): click an action, press the new key (Esc cancels).
func _draw_keys() -> void:
	var acts := ["fwd", "back", "left", "right", "jump", "skill", "skill2", "ult", "hero", "talk"]
	var p := _panel_rect(520, 120 + acts.size() * 44 + 70)
	draw_rect(p, FELT)
	frame(p, LINE)
	hit(p, "panel:none")
	var x := p.position.x + 24.0
	var w := p.size.x - 48.0
	text(Rect2(x, p.position.y + 14, w, 40), Loc.t("keys_title"), 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	text(Rect2(x, p.position.y + 52, w, 20), Loc.t("keys_hint"), 12, ASH)
	var y := p.position.y + 82.0
	for a in acts:
		text(Rect2(x, y, w * 0.5, 38), Loc.t("key_" + a), 15, BONE, HORIZONTAL_ALIGNMENT_LEFT, true, true)
		var waiting: bool = _rebind == a
		var lbl := "…" if waiting else OS.get_keycode_string(Settings.key(a))
		button(Rect2(x + w * 0.55, y, w * 0.45, 38), lbl, "keys:" + a, false, 15, waiting)
		y += 44.0
	var hw := (w - 8.0) / 2.0
	button(Rect2(x, p.end.y - 56, hw, 42), Loc.t("keys_reset"), "keys:reset", false, 15)
	button(Rect2(x + hw + 8.0, p.end.y - 56, hw, 42), Loc.t("close"), "panel:settings", true, 15)


## Admin and test menu (#59): only signed-in accounts with the developer role or higher (from the
## profiles table). Switches work only offline.
func admin_allowed() -> bool:
	return Accounts.signed_in() and Accounts.has_role("developer")


func _admin_match() -> Match:
	if main.match_node == null or main.match_node.demo or main.net.active():
		return null
	return main.match_node


func _draw_admin() -> void:
	var p := _panel_rect(460, 590)
	draw_rect(p, FELT)
	frame(p, LINE)
	hit(p, "panel:none")
	var x := p.position.x + 24.0
	var w := p.size.x - 48.0
	text(Rect2(x, p.position.y + 14, w, 40), "ADMIN / TEST", 28, BONE, HORIZONTAL_ALIGNMENT_LEFT, true)
	var m := _admin_match()
	var note := "Role: %s" % (Accounts.inst.role if Accounts.inst != null else "-")
	if m == null:
		note += "  ·  match switches need an offline match"
	text(Rect2(x, p.position.y + 52, w, 20), note, 12, ASH)
	var rows := [
		["God mode", "adm:god", m != null and m.cheat_god],
		["No cooldowns", "adm:cd", m != null and m.cheat_cd],
		["Full ultimate", "adm:ult", m != null and m.cheat_ult],
		["FPS / perf overlay", "adm:fps", Settings.perf > 0],
	]
	var y := p.position.y + 82.0
	for r in rows:
		button(Rect2(x, y, w, 40), "%s:  %s" % [r[0], "ON" if r[2] else "off"], r[1], r[2], 15)
		y += 48.0
	button(Rect2(x, y, w, 40), "Game speed:  %sx" % str(Engine.time_scale), "adm:speed", Engine.time_scale != 1.0, 15)
	y += 48.0
	var hw := (w - 8.0) / 2.0
	var mp := Maps.get_map(main.chosen_map)
	button(Rect2(x, y, w, 40), "Map / mode:  %s · %s" % [Maps.txt(mp, "name") if mp.has("name") and mp.name is Dictionary else str(mp.key), Maps.txt(mp, "mode_name")], "adm:map", false, 15)
	y += 48.0
	var na := Match.TEAM_SIZE - 1 if Match.admin_allies < 0 else Match.admin_allies
	var nf := Match.TEAM_SIZE if Match.admin_foes < 0 else Match.admin_foes
	button(Rect2(x, y, hw, 40), "Ally bots:  %d" % na, "adm:allies", false, 15)
	button(Rect2(x + hw + 8.0, y, hw, 40), "Enemy bots:  %d" % nf, "adm:foes", false, 15)
	y += 48.0
	text(Rect2(x, y - 6, w, 16), "map and bots apply on Restart match", 11, ASH)
	y += 14.0
	button(Rect2(x, y, hw, 40), "Kill all foes", "adm:kill", false, 15)
	button(Rect2(x + hw + 8.0, y, hw, 40), "Restart match", "adm:restart", false, 15)
	button(Rect2(x, p.end.y - 54, w, 40), "CLOSE", "panel:close", false, 15)


func _admin_button(id: String) -> void:
	var m := _admin_match()
	match id:
		"adm:open": open_panel("admin")
		"adm:god": if m != null: m.cheat_god = not m.cheat_god
		"adm:cd": if m != null: m.cheat_cd = not m.cheat_cd
		"adm:ult": if m != null: m.cheat_ult = not m.cheat_ult
		"adm:kill": if m != null: m.admin_kill_foes()
		"adm:fps":
			Settings.perf = 0 if Settings.perf > 0 else 2
			Settings.show_fps = Settings.perf > 0
		"adm:speed":
			if m != null:
				Engine.time_scale = {1.0: 0.5, 0.5: 2.0}.get(Engine.time_scale, 1.0)
		"adm:map":
			var i := 0
			for j in Maps.LIST.size():
				if Maps.LIST[j].key == main.chosen_map:
					i = j
			main.on_button("map:" + String(Maps.LIST[(i + 1) % Maps.LIST.size()].key))
		"adm:allies": Match.admin_allies = ((Match.TEAM_SIZE - 1 if Match.admin_allies < 0 else Match.admin_allies) + 1) % Match.TEAM_SIZE
		"adm:foes": Match.admin_foes = (Match.TEAM_SIZE if Match.admin_foes < 0 else Match.admin_foes) % Match.TEAM_SIZE + 1
		"adm:restart":
			if m != null:
				Engine.time_scale = 1.0
				close_panel()
				main.on_button("again")


func on_panel_button(id: String) -> void:
	if id.begins_with("keys:"):
		var a := id.get_slice(":", 1)
		if a == "reset":
			Settings.keys = Settings.KEY_DEFAULTS.duplicate()
			Settings.save()
		else:
			_rebind = a
		return
	if id.begins_with("adm:"):
		if admin_allowed():
			_admin_button(id)
		return
	var parts := id.split(":")
	match parts[0]:
		"panel":
			match parts[1]:
				"close": close_panel()
				"settings", "feedback", "story", "layout", "avatar", "keys": open_panel(parts[1])
		"set":
			match parts[1]:
				"view": Settings.third_person = parts[2] == "tps"
				"sens": Settings.sensitivity = clampf(snappedf(Settings.sensitivity + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.4, 2.0)
				"inv": Settings.invert_y = parts[2] == "1"
				"vol":
					Settings.volume = clampf(snappedf(Settings.volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.0)
					Settings.apply_audio()
					main.sfx.refresh_music()
				"mvol":
					Settings.music_volume = clampf(snappedf(Settings.music_volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.0)
					Settings.apply_audio()
					main.sfx.refresh_music()
				"svol":
					Settings.sfx_volume = clampf(snappedf(Settings.sfx_volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.0)
					Settings.apply_audio()
					main.sfx.refresh_music()
				"lvol":
					Settings.lines_volume = clampf(snappedf(Settings.lines_volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.0)
					Settings.apply_audio()
					main.sfx.refresh_music()
				"avol":
					Settings.ambience_volume = clampf(snappedf(Settings.ambience_volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.0)
					Settings.apply_audio()
					main.sfx.refresh_music()
				"bgm": Settings.bg_mute = parts[2] == "1"
				"subs": Settings.subtitles = parts[2] == "1"
				"tab":
					_set_tab = parts[2]
					return
				"none": return
				"logs":
					Log.flush()
					OS.shell_open(Log.folder())
					return
				"q": Settings.set_preset(int(parts[2]))
				"scale":
					Settings.render_scale = clampf(snappedf(Settings.render_scale + (0.05 if parts[2] == "+" else -0.05), 0.05), 0.5, 1.0)
					Settings.touch_up()
				"cap": Settings.fps_cap = int(parts[2])
				"sh":
					Settings.shadows = int(parts[2])
					Settings.touch_up()
				"gr":
					Settings.grass = int(parts[2])
					Settings.touch_up()
				"win": Settings.window_mode = int(parts[2])
				"res":
					var list: Array = Settings.RESOLUTIONS
					var i := list.find(Settings.resolution)
					if i < 0:
						i = list.find("1600x900")
					i = clampi(i + (1 if parts[2] == "+" else -1), 0, list.size() - 1)
					Settings.resolution = list[i]
					Settings.window_mode = 0
				"vs": Settings.vsync = parts[2] == "1"
				"hud": Settings.hud_scale = clampf(snappedf(Settings.hud_scale + (0.05 if parts[2] == "+" else -0.05), 0.05), 0.7, 1.4)
				"bop": Settings.button_opacity = clampf(snappedf(Settings.button_opacity + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.3, 1.0)
				"gyro": Settings.gyro = parts[2] == "1"
				"gsens": Settings.gyro_sens = clampf(snappedf(Settings.gyro_sens + (0.25 if parts[2] == "+" else -0.25), 0.25), 0.25, 3.0)
				"lsize":   # the selected button in the layout editor
					var l := btn_pos_mm(_lay_sel)
					var sc := clampf(snappedf((float(_lay(_lay_sel)[2]) if _lay(_lay_sel).size() > 2 else 1.0) + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.7, 1.6)
					Settings.touch_layout[_lay_sel] = [l.x, l.y, sc]
				"lbig": Settings.hud_scale = 1.0 if Settings.hud_scale >= 1.25 else 1.3
				"lreset":
					Settings.touch_layout = {}
					Settings.hud_scale = 1.0
					Settings.button_opacity = 0.8
				"voice":
					Settings.voice_mode = parts[2]
					main.voice.mic_failed = false   # try the microphone again
				"ns": Settings.noise_sup = clampi(int(parts[2]), 0, 2)
				"msens": Settings.mic_sens = clampf(snappedf(Settings.mic_sens + (0.25 if parts[2] == "+" else -0.25), 0.25), 0.5, 2.5)
				"mtest":
					main.voice.testing = not main.voice.testing
					main.voice.mic_failed = false
				"vvol":
					Settings.voice_volume = clampf(snappedf(Settings.voice_volume + (0.1 if parts[2] == "+" else -0.1), 0.1), 0.0, 1.5)
					Settings.apply_audio()
				"fps":
					Settings.perf = clampi(int(parts[2]), 0, 2)
					Settings.show_fps = Settings.perf > 0
				"dmg": Settings.damage_numbers = parts[2] == "1"
				"vib":
					Settings.vibration = parts[2] == "1"
					Settings.buzz(40)
				"lang": Loc.set_lang(parts[2])
			Settings.save()
			main.apply_settings()
		"avatar":
			Settings.avatar = clampi(int(parts[1]), 0, Avatars.COUNT - 1)
			Settings.save()
			if Accounts.signed_in():
				Accounts.inst.save_avatar(Settings.avatar)
			if login_gate() != "":
				close_panel()   # back to the sign-up page
			else:
				open_panel("settings")
		"acc":
			if Accounts.inst != null:
				if parts[1] == "out":
					Accounts.inst.sign_out()
					close_panel()   # back to the login page
				else:
					Accounts.inst.sign_in(parts[1])
		"login":
			match parts[1]:
				"google", "apple":
					if Accounts.inst != null:
						Accounts.inst.sign_in(parts[1])
				"cancel": Accounts.inst.cancel()
				"retry": Accounts.inst.retry()
				"terms": OS.shell_open("https://github.com/acar-murat/otuken/blob/godot/docs/TERMS.md")
				"privacy": OS.shell_open("https://github.com/acar-murat/otuken/blob/godot/docs/PRIVACY.md")
				"quit": get_tree().quit()
		"gate":
			var a := Accounts.inst
			if a == null:
				return
			match parts[1]:
				"email":
					_gate_mode = "email"
					a.status = ""
					a.notice = ""
				"tab":
					_email_tab = parts[2]
					a.status = ""
				"back":
					_gate_mode = "email" if _gate_mode in ["forgot", "reset", "check"] else ""
					a.status = ""
					a.notice = ""
				"forgot":
					_gate_mode = "forgot"
					a.status = ""
					a.notice = ""
				"resend":
					_resend_at = _now() + 60.0
					a.email_resend()
				"submit", "confirmed", "sendreset", "reset": _gate_submit()
				"verify":
					if _field_text("code") == "":
						a.status = Loc.t("em_code_bad")
					else:
						_gate_submit()
		"signup":
			match parts[1]:
				"out":
					Accounts.inst.sign_out()
				"go":
					if _signup_box == null or Accounts.inst.busy:
						return
					var n := _signup_box.text.strip_edges()
					Accounts.inst.claim_name(n, func(ok: bool) -> void:
						if ok:
							main.net.my_name = n
							_signup_box.release_focus()
							_signup_box.visible = false)
		"fb":
			match parts[1]:
				"kind": _fb_kind = parts[2]
				"rate": _fb_rating = int(parts[2])
				"send": _send_feedback()


func _send_feedback() -> void:
	var msg := _fb_box.text.strip_edges() if _fb_box != null else ""
	if msg == "" and _fb_rating == 0:
		_fb_status = Loc.t("fb_empty")
		return
	var m: Match = main.match_node
	var data := {
		kind = _fb_kind, rating = _fb_rating, text = msg,
		version = ProjectSettings.get_setting("application/config/version"),
		os = OS.get_name(), device = OS.get_model_name(), lang = Loc.lang,
		hero = String(main.chosen.key), in_match = m != null and not m.demo,
		quality = Settings.quality, view = "tps" if Settings.third_person else "fps",
		fps = Engine.get_frames_per_second(), time = Time.get_datetime_string_from_system(true),
		settings = Settings.describe(), log = Log.tail(200),
	}
	Log.i("feedback", "%s, rating %d, %d characters" % [_fb_kind, _fb_rating, msg.length()])
	DirAccess.make_dir_recursive_absolute("user://feedback")
	var f := FileAccess.open("user://feedback/%d.json" % Time.get_unix_time_from_system(), FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(data, "\t"))
		f.close()
	if Backend.configured():   # the feedback table on Supabase
		var req := HTTPRequest.new()
		add_child(req)
		req.request_completed.connect(func(_r: int, code: int, _h: PackedStringArray, _b: PackedByteArray) -> void:
			_fb_status = Loc.t("fb_sent") if code >= 200 and code < 300 else Loc.t("fb_saved")
			req.queue_free())
		var row := {kind = _fb_kind, rating = _fb_rating, text = msg, info = data}
		req.request(Backend.rest("feedback"), Backend.headers(Accounts.token()), HTTPClient.METHOD_POST, JSON.stringify(row))
		_fb_status = Loc.t("fb_sending")
	else:   # no backend yet: a filled-in GitHub issue in the browser, the player presses Submit there
		var info := "v%s · %s %s · %s · %s · %d FPS" % [data.version, data.os, data.device, data.lang, data.hero, data.fps]
		OS.shell_open(Backend.feedback_issue_url(_fb_kind, _fb_rating, msg, info))
		_fb_status = Loc.t("fb_browser")
	_fb_box.text = ""
	_fb_rating = 0
