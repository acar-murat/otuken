extends Node3D
## Boots Ötüken: environment, the field, menu with a bot demo behind it, matches, pause and results.

enum State { LOADING, MENU, PLAYING, PAUSED, ENDED }

var state := State.LOADING
var world: World
var fx: Fx
var sfx: Sfx
var camera: Camera3D
var sun: DirectionalLight3D
var _env: Environment
var _sky_mat: ProceduralSkyMaterial
var _dusk := -1.0          ## 0 = the match's daylight, 1 = the home screen's dusk (braziers lit)
var screen: GameScreen
var match_node: Match
var side := 0
var chosen: Dictionary
var difficulty := 1
var _swallow_done := false
var menu_hero_vx := 0.5
var menu_zoom := 1.0   ## the player's zoom on the menu hero (#48): under 1 is closer; back to 1 on a new page
var _zoom_tab := ""
var menu_hero_dist := 8.5   ## how far the menu camera stands from the hero (closer on the home screen)
var feed_items: Array[Dictionary] = []
var banner_title := ""
var banner_sub := ""
var banner_time := -10.0
var team_label: Array[String] = ["", ""]
var end_rows: Array = []
var tech_line := ""

var _pending := ""            ## what to start once the ground is ready: "demo", "match" or "net"
var net: Net
var net_msg := ""             ## why the last network match ended early, shown in the lobby
var voice: Voice
var notes: Array[Dictionary] = []   ## group and friend requests waiting for an answer: { kind, from, name }
var _net_roster: Array = []
var _net_diff := 1
var _snap_t := 0.0
var _wait_t := 0.0
var _last_hp := 0.0
var _viewmodel: Node3D
var _vm_swing := 0.0
var _vm_kick := 0.0
var _player_was_alive := true
var _showcase: Node3D
var _showcase_model: Node3D
var _showcase_key := ""
var _spin := 0.0          ## how far a drag has turned the hero on the dais
var _spin_idle := 10.0
var _shake := 0.0
var _demo_restart := -1.0
var _end_delay := -1.0
var _loading_t := 0.0
var _build_step := -1          ## next World.build_step while loading a new map, -1 when built
var chosen_map := "otuken"     ## the mode picked on the home screen; built when a match starts
var load_progress := 0.0       ## 0..1, shown by the loading screen

# Automated test mode (simulator/emulator/CI): export feature "autotest", env OTUKEN_AUTOTEST=1,
# or `-- --autotest` on the command line. OTUKEN_SHOTS=<dir> saves screenshots
# (every OTUKEN_SHOT_EVERY seconds, default 6), OTUKEN_QUIT=<s> quits.
var _autotest := false
var _auto_t := 0.0
var _stuck_last := -1
var _auto_next := 0.0
var _pit_t := -1.0
var _cast_i := -1
var _picked_once := false
var _vnote_once := false
var _tut_once := false
var _pick_once := false
const MENU_FAR := 45.0
var _showcase_h := 1.8      ## the home-screen hero's height (m), for framing
var lines: VoiceLines
var tutorial: Tutorial          ## the practice round, while it runs (#37)
var _tk_step := -1
var _auto_dug := false
var _auto_nav_seen := 0
var _shots_dir := ""
var _shot_next := 1.0
var _quit_after := 0.0
var _errors := 0


func _ready() -> void:
	Log.start()
	Loc.load_settings()
	Settings.load_all()
	Log.header({ settings = Settings.describe(), language = Loc.lang })
	if OS.get_environment("OTUKEN_LOG_SELFTEST") == "1":   # tests: a warning, an error and a script error reach the log
		push_warning("log self-test warning")
		push_error("log self-test error")
		_log_selftest.call_deferred()
	Maps.current = Maps.get_map(Settings.map).key
	if OS.get_environment("OTUKEN_MAP") != "":
		Maps.current = Maps.get_map(OS.get_environment("OTUKEN_MAP")).key
	chosen_map = Maps.current
	var args := OS.get_cmdline_user_args()
	_autotest = OS.has_feature("autotest") or OS.get_environment("OTUKEN_AUTOTEST") == "1" or args.has("--autotest")
	_shots_dir = OS.get_environment("OTUKEN_SHOTS")
	_quit_after = float(OS.get_environment("OTUKEN_QUIT")) if OS.get_environment("OTUKEN_QUIT") != "" else 0.0
	_setup_environment()
	camera = Camera3D.new()   # before the world: Terrain3D follows the active camera for its LODs
	camera.fov = 40.0
	camera.far = 700.0
	add_child(camera)
	camera.current = true
	world = World.new()
	world.name = "World"
	add_child(world)
	world.build()
	apply_settings()
	fx = Fx.new()
	fx.name = "Fx"
	add_child(fx)
	sfx = Sfx.new()
	sfx.name = "Sfx"
	add_child(sfx)
	if Settings.player_name == "":   # first launch: a name to start with, and the box to change it
		Settings.player_name = "%s%d" % [["Alp", "Bögü", "Kaya", "Tonga", "Bilge", "Ilteriş", "Toygar", "Ayaz"][randi() % 8], 10 + randi() % 90]
		Settings.save()
		if not _autotest and OS.get_environment("OTUKEN_PANEL") == "":
			(func() -> void:
				screen._set_tab = "game"
				screen.open_panel("settings")).call_deferred()
	net = Net.new()
	net.name = "Net"
	add_child(net)
	net.my_name = Settings.player_name
	net.start.connect(_on_net_start)
	net.snapshot.connect(func(d: Dictionary) -> void:
		if match_node != null and match_node.replica and state != State.LOADING:
			_snaps += 1
			match_node.apply_snapshot(d))
	net.event.connect(_on_net_event)
	net.hit.connect(_on_net_hit)
	net.notice.connect(func(kind: String, from_id: int, from_name: String) -> void:
		notes = notes.filter(func(n: Dictionary) -> bool: return not (n.kind == kind and n.from == from_id))
		notes.append({ kind = kind, from = from_id, name = from_name })
		sfx.play("tap"))
	lines = VoiceLines.new()
	lines.name = "Lines"
	add_child(lines)
	voice = Voice.new()
	voice.name = "Voice"
	voice.net = net
	add_child(voice)
	var accounts := Accounts.new()   # Google / Apple sign-in through Supabase, once backend.cfg exists
	accounts.name = "Accounts"
	add_child(accounts)
	voice.place_of = _voice_place
	net.voice_targets = _voice_targets
	net.left.connect(func(reason: String) -> void:
		net_msg = reason
		Log.i("net", "left (%s)" % reason)
		if match_node != null and not match_node.demo:
			_reset_and_start("demo")
		screen.open_panel("lobby"))
	world.dug.connect(_on_dug)
	var layer := CanvasLayer.new()
	add_child(layer)
	screen = GameScreen.new()
	screen.main = self
	layer.add_child(screen)
	chosen = GameData.HEROES[0]
	for h in GameData.HEROES:   # tests and screenshots: OTUKEN_SHOWCASE=<hero> stands that hero on the home screen
		if h.key == OS.get_environment("OTUKEN_SHOWCASE"):
			chosen = h
	_build_showcase()
	_set_showcase(chosen)
	var vt := Engine.get_version_info()
	tech_line = "Godot %s.%s · Jolt · %s · %s · Recast · %s" % [vt.major, vt.minor,
		"Voxel Tools" if world.uses_voxels else "heightfield ground",
		"Terrain3D" if world.uses_terrain3d else "simple backdrop",
		"Effekseer" if fx.effekseer_ok else "particles"]
	Log.i("game", "boot version=%s autotest=%s os=%s device=%s gfx=%s %s" % [ProjectSettings.get_setting("application/config/version"), _autotest,
		OS.get_name(), OS.get_model_name(), RenderingServer.get_current_rendering_driver_name(), tech_line])
	_pending = "demo"
	state = State.LOADING
	_place_menu_camera(true)
	if OS.get_environment("OTUKEN_MENU_TAB") != "":   # tests and screenshots: open a menu page
		screen.menu_tab = OS.get_environment("OTUKEN_MENU_TAB")
	if OS.get_environment("OTUKEN_PANEL") != "":   # tests and screenshots: open a panel (settings, story, feedback)
		(func() -> void:
			screen.open_panel(OS.get_environment("OTUKEN_PANEL"))
			if OS.get_environment("OTUKEN_SET_TAB") != "":
				screen._set_tab = OS.get_environment("OTUKEN_SET_TAB")
			voice.testing = OS.get_environment("OTUKEN_MICTEST") != "").call_deferred()   # tests: start the mic test
	if OS.get_environment("OTUKEN_LANG") != "":
		Loc.set_lang(OS.get_environment("OTUKEN_LANG"))


func _log_selftest() -> void:
	var n: Node = null
	n.get_name()   # a deliberate script error, to see its backtrace in the log


func _setup_environment() -> void:
	var env := Environment.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.22, 0.42, 0.72)
	sky_mat.sky_horizon_color = Color(0.78, 0.74, 0.62)
	sky_mat.ground_horizon_color = Color(0.5, 0.45, 0.35)
	sky_mat.ground_bottom_color = Color(0.2, 0.18, 0.15)
	sky_mat.sun_angle_max = 20.0
	var sky := Sky.new()
	sky.sky_material = sky_mat
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 0.8
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	env.fog_enabled = true
	env.fog_light_color = Color(0.72, 0.7, 0.62)
	env.fog_density = 0.0035
	env.fog_sky_affect = 0.15
	_env = env
	_sky_mat = sky_mat
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	sun = DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-48, -35, 0)
	sun.light_color = Color(1.0, 0.92, 0.8)
	sun.light_energy = 1.15
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 70.0
	add_child(sun)


# ------------------------------------------------------------------------------ flow

func _start_pending() -> void:
	Log.i("match", "starting %s on %s as %s (difficulty %d)" % [_pending, Maps.current, chosen.key if chosen else "?", difficulty])
	if match_node != null:
		match_node.queue_free()
		match_node = null
	match_node = Match.new()
	match_node.name = "Match"
	add_child(match_node)
	match_node.feed.connect(_on_feed)
	match_node.kill_feed.connect(_on_kill_feed)
	match_node.assist.connect(func(v: String, vn: String) -> void:
		if not match_node.demo:
			_push_notice(vn, v, true))
	takedowns.clear()
	killed_by = {}
	_life_kills = 0
	_best_streak = 0
	_assists = 0
	match_node.banner.connect(_on_banner)
	match_node.ended.connect(_on_ended)
	match_node.sound.connect(func(c: String) -> void: if not match_node.demo: sfx.play(c))
	match_node.line.connect(func(lu: Unit, ev: String) -> void:
		if not match_node.demo and match_node.player != null:
			lines.say(lu, ev, match_node.player, match_node.time))
	match_node.footstep.connect(func(kind: String, at: Vector3, u: Unit) -> void:
		if not match_node.demo:
			sfx.step(kind, at, 0 if u == match_node.player else (1 if u.team == match_node.player.team else 2)))
	match_node.shake.connect(func(a: float) -> void: _shake = maxf(_shake, a))
	if _pending == "net":
		match_node.setup_roster(world, fx, _net_roster, net.my_id(), not net.is_host(), _net_diff)
		match_node.inputs = net.inputs
		match_node.net_hit.connect(func(peer: int, t: int, a: float, h: bool, k: bool) -> void: net.send_hit(peer, t, a, h, k))
		_wait_t = 0.0
		_last_hp = match_node.player.max_hp
		match_node.vfx.recording = net.is_host()
		fx.recording = net.is_host()
		net.report_loaded()
	if _pending == "demo":
		if _showcase != null:
			_showcase.global_position = _showcase_pos()   # this map's ground, not the first one's
		match_node.setup(world, fx, true, {}, 1)
		state = State.MENU
		sfx.set_music(true)
		_showcase.visible = true
		_demo_restart = -1.0
	else:
		if _pending == "match" or _pending == "tutorial":
			match_node.setup(world, fx, false, chosen, difficulty)
		if _pending == "tutorial":
			match_node.practice = true
			tutorial = Tutorial.new()
			tutorial.begin(match_node)
			match_node.dealt.connect(func(_t: Unit, _a: float, _h: bool, _k: bool) -> void:
				if tutorial != null:
					tutorial.on_hit())
		elif not Maps.mode() in Settings.modes_seen:   # first time in this mode: say how it is won
			Settings.modes_seen.append(Maps.mode())
			Settings.save()
			screen.mode_note_t = 12.0
		var p := match_node.player
		for t in 2:
			team_label[t] = Loc.upper(GameData.team_name(t)) + (Loc.t("you") if t == p.team else "")
		if Maps.mode() == "ffa":
			team_label = [Loc.t("ffa_you"), Loc.t("ffa_leader")]
		feed_items.clear()
		screen.reset_input()
		_end_delay = -1.0
		_shake = 0.0
		match "tutorial" if tutorial != null else Maps.mode():
			"tutorial": _on_banner(Loc.t("tut_title"), Loc.t("tut_sub"))
			"ctf": _on_banner(Loc.t("start_ctf"), Maps.txt(Maps.get_map(), "desc"))
			"deathmatch": _on_banner(Loc.t("start_dm"), Maps.txt(Maps.get_map(), "desc"))
			"ffa": _on_banner(Loc.t("start_ffa"), Maps.txt(Maps.get_map(), "desc"))
			"escort": _on_banner(Loc.t("start_escort_a") if p.team == ModeEscort.ATTACK else Loc.t("start_escort_d"), Loc.t("start_escort_sub"))
			_: _on_banner(Loc.t("start_title"), Loc.t("start_sub"))
		_showcase.visible = false
		_face_player_view()
		_apply_view()
		match_node.hit_confirm.connect(screen.show_hit)
		match_node.dealt.connect(screen.show_damage)
		match_node.shake.connect(func(_a: float) -> void: screen.show_hurt())
		match_node.hurt_from.connect(screen.add_hit_dir)
		state = State.PLAYING
		sfx.set_music(false)
		sfx.play("horn")   # the war horn: the fight begins
		capture_mouse()
	_pending = ""


## Fresh, unbroken ground for every match: rebuild the field, then start once it has loaded.
func _reset_and_start(what: String) -> void:
	release_mouse()
	if _viewmodel != null:
		_viewmodel.queue_free()
		_viewmodel = null
	if match_node != null:
		match_node.queue_free()
		match_node = null
	if what == "match":
		Maps.current = chosen_map
	if what == "tutorial":
		Maps.current = "otuken"   # the first map, open field, no objective to explain yet
	else:
		tutorial = null
	_build_step = 0 if Steppe.map_key != Maps.current else -1
	if _build_step < 0:
		world.reset_ground()
	fx.recording = false
	fx.rec = []
	_pending = what
	_loading_t = 0.0
	load_progress = 0.0
	state = State.LOADING


## Lobby actions: host or join a room, change team or hero, get ready, start, leave.
func _lobby_button(a: String) -> void:
	net_msg = ""
	if a == "host":
		var err := net.host(chosen.key, screen.lobby_pass(), chosen_map)
		if err != OK:
			net_msg = Loc.t("net_cant_host") % error_string(err)
	elif a.begins_with("join:"):
		if net.join(a.substr(5), screen.lobby_pass()) != OK:
			net_msg = Loc.t("net_failed")
	elif a == "join_ip":
		var ip := screen.lobby_ip().strip_edges()
		if ip != "" and net.join(ip, screen.lobby_pass()) != OK:
			net_msg = Loc.t("net_failed")
	elif a == "team":
		var me: Dictionary = net.players.get(net.my_id(), {})
		if not me.is_empty():
			net.set_me(chosen.key, 1 - int(me.team), me.ready)
	elif a == "ready":
		var me: Dictionary = net.players.get(net.my_id(), {})
		if not me.is_empty():
			net.set_me(chosen.key, me.team, not me.ready)
	elif a.begins_with("map:"):
		net.set_room(a.substr(4), net.difficulty)
	elif a == "start":
		if net.is_host() and net.all_ready():
			net.start_match()
	elif a.begins_with("group:"):
		net.request("group", int(a.substr(6)))
		net_msg = Loc.t("net_asked")
	elif a.begins_with("friend:"):
		net.request("friend", int(a.substr(7)))
		net_msg = Loc.t("net_friend_added")
	elif a.begins_with("mute:"):
		var id := int(a.substr(5))
		voice.set_muted(id, not voice.muted.get(id, false))
	elif a == "ungroup":
		net.leave_group()
	elif a.begins_with("yes:") or a.begins_with("no:"):
		var i := int(a.get_slice(":", 1))
		if i < notes.size():
			var n: Dictionary = notes[i]
			notes.remove_at(i)
			if a.begins_with("yes:"):
				if n.kind == "group":
					net.accept_group(n.from)
				else:
					net.add_friend(n.from)
	elif a.begins_with("unfriend:"):
		Net.remove_friend(a.substr(9))
	elif a.begins_with("tab:"):
		screen.lobby_tab = a.substr(4)
	elif a == "leave":
		net.leave()
	elif a == "close":
		net.leave()
		net.browse(false)
		screen.close_panel()


## A different map: a whole new field (ground, mounds, cover, landmarks, navigation).
func _rebuild_world() -> void:
	world.finish_jobs()
	world.name = "OldWorld"
	world.queue_free()
	world = World.new()
	world.name = "World"
	add_child(world)
	world.build()
	apply_settings()


func on_button(id: String) -> void:
	if id == "quit" or id == "menu" or id == "again":
		Engine.time_scale = 1.0   # the admin menu's game speed ends with the match
	sfx.play("tap")
	if id in ["resume", "quit", "menu", "ride", "again", "pause", "pause_toggle"]:
		screen.close_panel()
		screen.hero_pick = false
	if id.begins_with("side:"):
		side = int(id.get_slice(":", 1))
		if chosen.side != side:
			chosen = GameData.side(side)[0]
		_set_showcase(chosen)
	elif id == "hero_pick":   # in a match, in your base: the hero picker over the live game
		if state == State.PLAYING and not match_node.over and can_change_now() and not match_node.demo:
			screen.hero_pick = true
			screen.reset_input()
			release_mouse()
	elif id == "hero_back":
		screen.hero_pick = false
		if state == State.PLAYING:
			capture_mouse()
	elif id.begins_with("dead_hero:"):   # pick the hero to come back as
		for h in GameData.HEROES:
			if h.key == id.get_slice(":", 1) and match_node != null:
				chosen = h
				var p := match_node.player
				if p.alive and can_change_now() and h.key != p.hero.key:
					p.change_hero(h)   # in the spawn area: right away, as in Overwatch
					match_node.hero_changed = true
					match_node.next_hero = {}
					Log.i("match", "player changed to %s in the spawn area" % h.key)
				else:
					match_node.next_hero = h if h.key != p.hero.key else {}
		if screen.hero_pick:   # picked from the in-match picker: back to playing
			screen.hero_pick = false
			if state == State.PLAYING:
				capture_mouse()
	elif id.begins_with("hero:"):
		for h in GameData.HEROES:
			if h.key == id.get_slice(":", 1):
				chosen = h
		_set_showcase(chosen)
		if net.active():
			var me: Dictionary = net.players.get(net.my_id(), {})
			if not me.is_empty():
				net.set_me(chosen.key, me.team, me.ready)
	elif id.begins_with("tab:"):
		screen.menu_tab = id.get_slice(":", 1)
	elif id == "ui_show":
		screen.ui_hidden = false
	elif id == "lang":
		Loc.set_lang("en" if Loc.lang == "tr" else "tr")
	elif id.begins_with("map:"):
		var key := id.get_slice(":", 1)
		if key != chosen_map:   # remembered only; the map is built when the match starts (no restart)
			chosen_map = key
			Settings.map = key
			Settings.save()
	elif id.begins_with("diff:"):
		difficulty = int(id.get_slice(":", 1))
	elif (id == "again" or id == "menu" or id == "quit") and net.active():
		if id == "again" and net.in_match:
			net.end_match()   # back to the room for the next match
		else:
			net.leave()
		_reset_and_start("demo")
		if id == "again":
			screen.open_panel("lobby")
	elif id.begins_with("tut:"):   # the tutorial: start, skip, finish
		var a := id.substr(4)
		Log.i("tutorial", "button " + a)
		if a == "start":
			Settings.last_hero = chosen.key
			screen.close_panel()
			_reset_and_start("tutorial")
			return
		Settings.tutorial_done = true
		Settings.save()
		if a == "play":
			_reset_and_start("match")
		elif a == "skip" or a == "home":
			_reset_and_start("demo")
	elif id == "ride" or id == "again":
		_reset_and_start("match")
	elif id == "menu" or id == "quit":
		_reset_and_start("demo")
	elif id == "vs_players":
		Settings.last_hero = chosen.key
		Settings.save()
		net_msg = ""
		net.browse(true)
		screen.open_panel("lobby")
	elif id.begins_with("lob:"):
		_lobby_button(id.substr(4))
	elif id == "pause":
		if state == State.PLAYING and not match_node.over:
			state = State.PAUSED
			screen.reset_input()
			release_mouse()
	elif id == "pause_toggle":
		if state == State.PLAYING and not match_node.over:
			state = State.PAUSED
			screen.reset_input()
			release_mouse()
		elif state == State.PAUSED:
			state = State.PLAYING
			capture_mouse()
	elif id == "resume":
		state = State.PLAYING
		screen.reset_input()
		capture_mouse()
	elif id == "sound":
		sfx.muted = not sfx.muted
	elif id.begins_with("set:") or id.begins_with("panel:") or id.begins_with("fb:") or id.begins_with("acc:") \
			or id.begins_with("avatar:") or id.begins_with("login:") or id.begins_with("signup:") or id.begins_with("gate:") or id.begins_with("adm:") or id.begins_with("keys:"):
		screen.on_panel_button(id)


## Applies saved settings: volume, render resolution, shadows, grass, and the camera view.
func apply_settings() -> void:
	if sun != null:
		sun.light_color = Maps.get_map().sun
	Settings.apply(get_viewport(), sun, world.scenery if world != null else null)
	_apply_view()


## Third person (default) shows your hero from over the shoulder; first person shows hands and weapon.
func _apply_view() -> void:
	if match_node == null or match_node.demo or match_node.player == null:
		return
	var p := match_node.player
	p.set_first_person(not Settings.third_person)
	if Settings.third_person:
		if _viewmodel != null:
			_viewmodel.queue_free()
			_viewmodel = null
	elif _viewmodel == null:
		_build_viewmodel(p)


## Settings → Sound → "Mute in background": silence everything while the game is not in front.
func _bg_mute(away: bool) -> void:
	if OS.get_environment("OTUKEN_AUTOTEST") != "" or OS.get_environment("OTUKEN_NET") != "":
		return   # test runs sit in the background
	AudioServer.set_bus_mute(0, (away and Settings.bg_mute) or Settings.volume <= 0.001)


func _notification(what: int) -> void:
	match what:
		NOTIFICATION_APPLICATION_PAUSED:
			Log.i("app", "sent to the background")
			Log.flush()
			_bg_mute(true)
		NOTIFICATION_APPLICATION_RESUMED:
			Log.i("app", "back in front")
			_bg_mute(false)
		NOTIFICATION_APPLICATION_FOCUS_OUT:
			_bg_mute(true)
		NOTIFICATION_APPLICATION_FOCUS_IN:
			_bg_mute(false)
		NOTIFICATION_WM_GO_BACK_REQUEST:   # Android back button: close, go back a page, or pause
			if screen.panel != "":
				screen.close_panel()
			elif state == State.MENU:
				if screen.ui_hidden:
					screen.ui_hidden = false
				elif screen.menu_tab != "home":
					screen.menu_tab = "home"
			elif state == State.PLAYING or state == State.PAUSED:
				on_button("pause_toggle")
		NOTIFICATION_WM_CLOSE_REQUEST, NOTIFICATION_CRASH, NOTIFICATION_PREDELETE:
			Log.flush()
	if what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		# a player match goes on for everyone else: only pause the view when the app is sent away
		var away := what == NOTIFICATION_APPLICATION_PAUSED or not net.active()
		if state == State.PLAYING and not _autotest and away and OS.get_environment("OTUKEN_NET") == "":
			on_button("pause")


func _on_feed(text: String, team: int) -> void:
	if match_node == null or match_node.demo:
		return
	if net.is_host() and not match_node.replica:
		net.send_event("feed", [text, team])
	feed_items.push_front({ text = text, team = team, born = Time.get_ticks_msec() / 1000.0 })
	if feed_items.size() > 5:
		feed_items.pop_back()


func _on_kill_feed(killer: String, killer_team: int, victim: String, victim_team: int, by_player: bool, of_player: bool, killer_name := "", victim_name := "") -> void:
	if match_node == null or match_node.demo:
		return
	if net.is_host() and not match_node.replica:
		net.send_event("kill", [killer, killer_team, victim, victim_team, killer_name, victim_name])
	feed_items.push_front({ text = "", team = killer_team, born = Time.get_ticks_msec() / 1000.0,
		a = (killer_name if killer_name != "" else killer) + (Loc.t("you_lower") if by_player else ""), at = killer_team, ah = killer,
		b = (victim_name if victim_name != "" else victim) + (Loc.t("you_lower") if of_player else ""), bt = victim_team, bh = victim,
		mine = by_player or of_player })
	if feed_items.size() > 5:
		feed_items.pop_back()
	if by_player and not of_player:
		_push_notice(victim_name if victim_name != "" else victim, victim, false)
		_life_kills += 1
		_best_streak = maxi(_best_streak, _life_kills)
	if of_player:
		_life_kills = 0
	if of_player and not by_player:
		killed_by = { name = killer_name if killer_name != "" else killer, hero = killer }


var takedowns: Array[Dictionary] = []   ## your recent takedowns/assists under the crosshair (#22)
var killed_by := {}                      ## who took you down last (the death screen)
var _streak := 0
var _life_kills := 0      ## takedowns since the player last fell (for the best streak, #21)
var _best_streak := 0
var _assists := 0
var _streak_t := -99.0


## A takedown (or assist) notice under the crosshair; takedowns within 4 s of each other make a
## streak (double, triple...).
func _push_notice(victim_name: String, victim_hero: String, assist: bool) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	if not assist:
		_streak = _streak + 1 if now - _streak_t < 4.0 else 1
		_streak_t = now
	else:
		_assists += 1
	takedowns.push_front({ name = victim_name, hero = victim_hero, assist = assist, born = now, streak = 0 if assist else _streak })
	Log.i("match", "%s: %s (%s), streak %d" % ["assist" if assist else "takedown", victim_name, victim_hero, _streak])
	if takedowns.size() > 3:
		takedowns.pop_back()


func _on_banner(title: String, sub: String) -> void:
	banner_title = title
	banner_sub = sub
	banner_time = Time.get_ticks_msec() / 1000.0


func _on_ended(w: int) -> void:
	if match_node.demo:
		_demo_restart = 3.0
		return
	_end_delay = 1.3
	sfx.play("win" if w == match_node.player.team else "lose")
	Log.i("match", "ended, winner=%d score=%d/%d" % [w, int(match_node.score[0]), int(match_node.score[1])])


# ------------------------------------------------------------------------------ frame

func _physics_process(dt: float) -> void:
	dt = minf(dt, 0.05)
	match state:
		State.LOADING:
			if _build_step >= 0:
				# one build step per frame so the loading bar is drawn and moves
				if _build_step == 0:
					world.finish_jobs()
					world.name = "OldWorld"
					world.queue_free()
					world = World.new()
					world.name = "World"
					add_child(world)
				world.build_step(_build_step)
				_build_step += 1
				load_progress = 0.6 * _build_step / World.BUILD_STEPS
				if _build_step >= World.BUILD_STEPS:
					_build_step = -1
					apply_settings()
				return
			_loading_t += dt
			# the ground first, then the bots' navigation mesh (without it bots walk straight into the
			# camp's yurts and fences; on phones it takes several seconds)
			var gp := world.ground_progress()
			load_progress = maxf(load_progress, 0.6 + 0.3 * maxf(gp, minf(_loading_t / 12.0, 0.9)) + (0.1 if world.nav_ready else 0.0))
			var ready := world.ground_ready() and (world.nav_ready or _pending == "demo")
			if ready or _loading_t > 20.0:
				if _loading_t > 20.0:
					push_warning("ground or navigation not ready after 20 s; starting anyway")
				_start_pending()
		State.MENU:
			match_node.step(dt, {})
			if match_node.over:
				_demo_restart -= dt
				if _demo_restart <= 0.0:
					_reset_and_start("demo")
		State.PLAYING, State.PAUSED when net.active() and match_node != null and not match_node.demo:
			_net_physics(dt)
		State.PLAYING:
			var p := match_node.player
			if p.alive and not _player_was_alive:
				_face_player_view()   # just respawned: look out over the field again
			_player_was_alive = p.alive
			var cmd := screen.read_player()
			if Settings.third_person and p.alive and p.ai == null:
				_tps_aim(p, cmd)
			if p.ai != null:
				cmd.erase("yaw")   # autopilot (self-test) aims for itself
				cmd.erase("pitch")
			if not match_node.over:
				match_node.step(dt, cmd)
			else:
				match_node.tick_visuals(dt)
				_end_delay -= dt
				if _end_delay <= 0.0:
					_enter_end()
		State.ENDED:
			match_node.tick_visuals(dt)


func _process(dt: float) -> void:
	var t0 := Time.get_ticks_usec()
	_process_main(dt)
	screen.prof["TOTAL main"] = screen.prof.get("TOTAL main", 0) + Time.get_ticks_usec() - t0


func _process_main(dt: float) -> void:
	var now := Time.get_ticks_msec() / 1000.0
	if match_node != null and match_node.hero_changed:   # respawned as the hero picked while dead
		match_node.hero_changed = false
		if _viewmodel != null:
			_viewmodel.queue_free()
			_viewmodel = null
		_apply_view()
	for i in range(feed_items.size() - 1, -1, -1):
		if now - feed_items[i].born > 6.0:
			feed_items.remove_at(i)
	_apply_dusk(dt)
	if tutorial != null and state == State.PLAYING and match_node != null:
		tutorial.update(match_node, screen, dt)
		if tutorial.finished() and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
			release_mouse()   # the end card has buttons
	if screen != null and screen.hero_pick and (state != State.PLAYING or not can_change_now()):
		screen.hero_pick = false   # left the base (or died, or the match ended): the picker closes
	if _showcase_model != null and _showcase.visible:
		# the hero sways gently on their own; a drag turns them, and they drift back after a while
		_spin_idle += dt
		if _spin_idle > 5.0:
			_spin = lerp_angle(_spin, 0.0, 1.0 - exp(-dt * 1.5))
		var sway := clampf((_spin_idle - 2.0) / 3.0, 0.0, 1.0) * sin(now * 0.7) * deg_to_rad(40.0)
		_showcase_model.rotation.y = PI + deg_to_rad(20.0) + _spin + sway
	if state == State.MENU or (state == State.LOADING and _pending == "demo"):
		_place_menu_camera(false, dt)
	elif match_node != null and match_node.player != null:
		_place_game_camera(dt)
	if _autotest or _shots_dir != "":
		_auto_tick(dt)
	voice.refresh()
	if camera != null:
		voice.listener_pos = camera.global_position
	if not OS.has_feature("mobile") and Settings.voice_mode == "ptt":
		var typing := get_viewport().gui_get_focus_owner() is LineEdit
		voice.ptt_down = Input.is_physical_key_pressed(Settings.key("talk")) and not typing
	notes = notes.filter(func(n: Dictionary) -> bool: return net.players.has(n.from))


## The unit a player (peer) is seated in, in a network match. Seats follow the roster order.
func _peer_unit(id: int) -> Unit:
	if match_node == null or match_node.demo or not net.in_match:
		return null
	for i in mini(_net_roster.size(), match_node.units.size()):
		if int(_net_roster[i].peer) == id:
			return match_node.units[i]
	return null


## The player (peer id) seated in a unit in a network match, or 0 for bots and outside network matches.
func unit_peer(v: Unit) -> int:
	if match_node == null or match_node.demo or not net.in_match:
		return 0
	var i := match_node.units.find(v)
	return int(_net_roster[i].peer) if i >= 0 and i < _net_roster.size() else 0


## Where a voice is heard from: the speaker's hero, or beside you for your group and the lobby.
func _voice_place(id: int) -> Variant:
	if id in net.group_mates(net.my_id()):
		return null
	var u := _peer_unit(id)
	return u.global_position if u != null else null


## Host: who hears this player. Their group always does; anyone else only within VOICE_RANGE.
func _voice_targets(from_id: int) -> Array:
	var src := _peer_unit(from_id)
	var mates := net.group_mates(from_id)
	var out := []
	for id: int in net.players:
		if id == from_id:
			continue
		var u := _peer_unit(id)
		if id in mates or (src != null and u != null and u.global_position.distance_to(src.global_position) <= Net.VOICE_RANGE):
			out.append(id)
	return out


## A network match frame. Host: run the match with everyone's input, send snapshots. Client: send
## our input, show the host's state.
func _net_physics(dt: float) -> void:
	var p := match_node.player
	if p.alive and not _player_was_alive:
		_face_player_view()
	_player_was_alive = p.alive
	var cmd := screen.read_player() if state == State.PLAYING else {}
	if Settings.third_person and p.alive and state == State.PLAYING:
		_tps_aim(p, cmd)
	if net.is_host():
		if not net.everyone_loaded() and _wait_t < 25.0:
			_wait_t += dt   # wait for slower phones to finish loading the field
			match_node.tick_visuals(dt)
			return
		if not match_node.over:
			match_node.step(dt, cmd)
		else:
			match_node.tick_visuals(dt)
		_snap_t -= dt
		if _snap_t <= 0.0:
			_snap_t = 1.0 / Net.SNAP_RATE
			var snap := match_node.snapshot()
			if snap.has("st"):   # the slow stats go on their own, so each packet stays small
				net.send_event("stats", [snap.st])
				snap.erase("st")
			net.send_snapshot(snap)
			if not match_node.vfx.rec.is_empty() or not fx.rec.is_empty():
				net.send_event("fx", [match_node.vfx.rec, fx.rec])
				match_node.vfx.rec = []
				fx.rec = []
	else:
		if OS.get_environment("OTUKEN_NET") != "":   # self-test: walk the field and shoot
			cmd = { move = Vector2(0.3 * sin(match_node.time * 0.7), 1.0), fire = true, yaw = sin(match_node.time * 0.25) * 0.9 + (0.0 if p.team == 0 else PI), pitch = 0.0,
				skill = fmod(match_node.time, 9.0) < 0.1 }
		if not match_node.over:
			net.send_input(cmd)
		match_node.step_replica(dt, cmd)
		if p.hp < _last_hp - 0.5 and p.alive:
			_shake = maxf(_shake, 0.25)
			screen.show_hurt()
			sfx.play("hurt")
		_last_hp = p.hp
	if match_node.over and state == State.PLAYING:
		_end_delay -= dt
		if _end_delay <= 0.0:
			_enter_end()


## Network self-test: OTUKEN_NET=host opens a room and starts when someone has joined and is
## ready; OTUKEN_NET=join:<address> joins it and gets ready. Both play on autopilot.
var _net_tried := false
var _asked_group := false
var _net_log := 0.0
var _snaps := 0


func _auto_net(how: String) -> void:
	if state == State.MENU and not net.active() and not _net_tried and _auto_t > 6.0:
		_net_tried = true
		screen.open_panel("lobby")
		if how == "browse":
			net.browse(true)
			net.rooms_changed.connect(func() -> void: Log.i("net", "rooms seen %s (%s)" % [net.rooms.size(), Net.platform()]))
			return
		_lobby_button("host" if how == "host" else "join:" + how.substr(5))
		Log.i("net", "%s -> %s" % [how, "ok" if net.active() else net_msg])
	if net.active() and not net.in_match:
		if not notes.is_empty():
			Log.i("net", "request %s from %s -> yes" % [notes[0].kind, notes[0].name])
			_lobby_button("yes:0")
		if not net.is_host() and net.players.size() > 1 and not _asked_group and OS.get_environment("OTUKEN_GROUP") != "":
			_asked_group = true
			_lobby_button("group:1")
			_lobby_button("friend:1")
		var me: Dictionary = net.players.get(net.my_id(), {})
		if not me.is_empty() and not me.ready:
			_lobby_button("ready")
		if net.is_host() and net.players.size() >= int(OS.get_environment("OTUKEN_NET_MIN") if OS.get_environment("OTUKEN_NET_MIN") != "" else "2") and net.all_ready():
			Log.i("net", "starting with %d players on %s" % [net.players.size(), net.map_key])
			_lobby_button("start")
	if state == State.PLAYING and net.is_host() and match_node.player.ai == null:
		match_node.player.ai = BotState.new()
	_net_log -= get_physics_process_delta_time()
	if _net_log <= 0.0 and match_node != null and not match_node.demo:
		_net_log = 5.0
		var p := match_node.player
		Log.d("net", "t=%.0f role=%s players=%d loaded=%s state=%d score=%d/%d me=%s hp=%d pos=(%.1f,%.1f) units=%d snaps=%d" % [match_node.time,
			"host" if net.is_host() else "client", net.players.size(), net.everyone_loaded(), state, int(match_node.score[0]), int(match_node.score[1]),
			p.hero.key, int(p.hp), p.pos2().x, p.pos2().y, match_node.units.size(), _snaps])
		var groups := []
		for id in net.players:
			groups.append("%s:t%d:%s" % [net.players[id].name, net.players[id].team, String(net.players[id].get("group", "")).left(6)])
		Log.d("net", "voice sent=%d heard=%d groups=%s friends=%d" % [voice.sent, voice.heard, groups, Settings.friends.size()])


func _on_net_start(roster: Array, map_key: String, diff: int) -> void:
	_net_roster = roster
	_net_diff = diff
	if Settings.voice_tips < 3:   # the first few online matches: explain proximity voice (#38)
		Settings.voice_tips += 1
		Settings.save()
		screen.voice_note_t = 9.0
	Maps.current = map_key
	screen.close_panel()
	_reset_and_start("net")


func _on_net_event(kind: String, args: Array) -> void:
	match kind:
		"feed":
			_on_feed(args[0], args[1])
		"kill":
			var p := match_node.player if match_node != null else null
			if p == null:
				return
			var by: bool = args[0] == String(p.hero.name) and args[1] == p.team
			var of: bool = args[2] == String(p.hero.name) and args[3] == p.team
			_on_kill_feed(args[0], args[1], args[2], args[3], by, of, String(args[4]) if args.size() > 4 else "", String(args[5]) if args.size() > 5 else "")
			if by:
				sfx.play("kill")
		"fx":
			if match_node != null and match_node.replica:
				match_node.vfx.replay(args[0])
				fx.replay(args[1])
		"stats":
			if match_node != null and match_node.replica:
				match_node.apply_snapshot_stats(args[0])
		"dig":
			if not net.is_host():
				world.dig(args[0], args[1], args[2])
		"left":
			if net.is_host() and match_node != null:
				match_node.seat_to_bot(args[0])


## Client: our own hit, confirmed by the host.
func _on_net_hit(target: int, amount: float, headshot: bool, killed: bool) -> void:
	if match_node == null or target < 0 or target >= match_node.units.size():
		return
	var t := match_node.units[target]
	screen.show_hit(headshot, killed)
	screen.show_damage(t, amount, headshot, killed)
	sfx.play("headshot" if headshot else "tick")
	t.flash(Color(1, 0.85, 0.35) if headshot else Color(1, 1, 1))
	if headshot or killed:
		Settings.buzz(45 if killed else 18, 0.8 if killed else 0.4)


func _on_dug(x: float, z: float, r: float) -> void:
	if net.is_host() and match_node != null and not match_node.demo:
		net.send_event("dig", [x, z, r])


func _enter_end() -> void:
	release_mouse()
	state = State.ENDED
	end_rows = match_node.units.duplicate()
	end_rows.sort_custom(func(a: Unit, b: Unit) -> bool: return a.team < b.team if a.team != b.team else a.kills > b.kills)
	var p := match_node.player
	if not match_node.demo and tutorial == null and p != null:   # your statistics (#21)
		var res := 0 if match_node.winner < 0 else (1 if match_node.winner == p.team else -1)
		Stats.record(String(p.hero.key), Maps.mode(), res, p.kills, p.deaths, _assists, p.dealt, p.healed, _best_streak, match_node.time)


# ------------------------------------------------------------------------------ camera

## First person: the camera sits at the player's eyes and turns with their view. While they are
## down, it rises over the spot where they fell.
func _place_game_camera(dt: float) -> void:
	var p := match_node.player
	camera.fov = 72.0
	camera.near = 0.05
	camera.far = 700.0
	if p.ai != null:
		screen.look_yaw = p.ang     # autopilot: the view follows the bot's aim
		screen.look_pitch = p.pitch
	var yaw := screen.look_yaw
	var pitch := screen.look_pitch
	var eater: Unit = p.stv.get("swallowed", null) if p.status("swallowed") else null
	if p.alive and eater != null and is_instance_valid(eater):
		# Swallowed: the view is pulled out in front of the giant, looking it in the eye, so you see
		# who has you (inside its belly there is nothing to see).
		var f := eater.dir2()
		var want := eater.global_position + Vector3(f.x * 4.2, 2.6, f.y * 4.2)
		camera.global_position = camera.global_position.lerp(want, 1.0 - exp(-dt * 8.0))
		camera.look_at(eater.global_position + Vector3(0, 1.7, 0), Vector3.UP)
		_animate_viewmodel(dt, p)
		return
	if p.alive and Settings.third_person:
		camera.rotation = Vector3(pitch, atan2(-cos(yaw), -sin(yaw)), 0.0)
		camera.global_position = _shoulder_cam(p, dt)
	elif p.alive:
		camera.global_position = p.eye()
	else:
		camera.global_position = camera.global_position.lerp(p.global_position + Vector3(0, 5.0, 0), 1.0 - exp(-dt * 2.0))
		pitch = -0.9
	camera.rotation = Vector3(pitch, atan2(-cos(yaw), -sin(yaw)), 0.0)
	if _shake > 0.0:
		camera.rotation += Vector3(randf_range(-1, 1), randf_range(-1, 1), 0) * _shake * 0.02
		_shake = maxf(0.0, _shake - dt * 2.5)
	_animate_viewmodel(dt, p)


## Over the right shoulder, pulled in front of anything solid between the hero and the camera.
const TPS_BACK := 1.5 * GameData.M
const TPS_RIGHT := 0.36 * GameData.M
const TPS_UP := 0.14 * GameData.M
var _tps_dist := TPS_BACK


func _shoulder_cam(p: Unit, dt: float) -> Vector3:
	var b := camera.global_basis
	var pivot := p.eye() + b.x * TPS_RIGHT + Vector3.UP * TPS_UP
	var want := TPS_BACK
	var q := PhysicsRayQueryParameters3D.create(p.eye(), pivot + b.z * TPS_BACK, World.LAYER_WORLD)
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	if not hit.is_empty():
		want = maxf(0.3, (hit.position as Vector3).distance_to(pivot) - 0.25)
	# Snap in fast when something blocks the view, ease back out when it clears.
	_tps_dist = want if want < _tps_dist else lerpf(_tps_dist, want, 1.0 - exp(-dt * 4.0))
	return pivot + b.z * _tps_dist


## In third person the crosshair sits on the camera's line, not the hero's eye line: aim the hero
## at whatever the crosshair is on, so shots land where the player points.
func _tps_aim(p: Unit, cmd: Dictionary) -> void:
	var fwd := -camera.global_basis.z
	var from := camera.global_position + fwd * (_tps_dist + 0.5)
	var to := from + fwd * 120.0
	var q := PhysicsRayQueryParameters3D.create(from, to, World.LAYER_WORLD | World.LAYER_UNITS, [p.get_rid()])
	var hit := get_world_3d().direct_space_state.intersect_ray(q)
	var target: Vector3 = hit.position if not hit.is_empty() else to
	var d := (target - p.eye()).normalized()
	cmd.yaw = atan2(d.z, d.x)
	cmd.pitch = asin(clampf(d.y, -1.0, 1.0))


func _face_player_view() -> void:
	screen.look_yaw = match_node.player.ang
	screen.look_pitch = -0.05


func capture_mouse() -> void:
	if not _autotest and not OS.has_feature("mobile") and state == State.PLAYING:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func release_mouse() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE


# ------------------------------------------------------------------------------ viewmodel

## The player's hands and weapon, cut from their hero's model (see Viewmodel).
func _build_viewmodel(u: Unit) -> void:
	if _viewmodel != null:
		_viewmodel.queue_free()
	_viewmodel = Viewmodel.make(u.hero.key, u.hero.color)
	camera.add_child(_viewmodel)
	_vm_kick = 0.0
	_vm_swing = 0.0


func _animate_viewmodel(dt: float, u: Unit) -> void:
	if _viewmodel == null:
		return
	_viewmodel.visible = u.alive
	if u.fire_t > u.kit.fire_cd - 0.06:
		_vm_kick = 1.0
		if u.kit.melee and _vm_swing <= 0.0:
			_vm_swing = 1.0
	_vm_kick = move_toward(_vm_kick, 0.0, dt * 8.0)
	_vm_swing = move_toward(_vm_swing, 0.0, dt * 4.0)
	var t := Time.get_ticks_msec() / 1000.0
	var moving := u.vel2.length() > 0.5
	var bob := Vector3(sin(t * 9.0) * 0.012, absf(cos(t * 9.0)) * 0.014, 0.0) if moving else Vector3.ZERO
	(_viewmodel as Viewmodel).animate(0.0 if u.kit.melee else _vm_kick, 1.0 - _vm_swing if _vm_swing > 0.0 else 0.0, bob)


## Turn the hero on the dais by a drag of dx pixels (screen.gd calls this).
func spin_showcase(dx: float) -> void:
	_spin = wrapf(_spin + dx * 0.01, -PI, PI)
	_spin_idle = 0.0


## The home screen sits at dusk so the dais fires light the hero; matches are in daylight.
## Blends over a second rather than snapping.
func _apply_dusk(dt: float) -> void:
	if _env == null:
		return
	var want := 1.0 if _showcase != null and _showcase.visible else 0.0
	if _dusk == want:
		return
	_dusk = want if _dusk < 0.0 else move_toward(_dusk, want, dt)
	var k := _dusk
	# the home screen has no sky: behind the scene is one flat night colour (no gradient, no horizon),
	# so nothing shows as a band at the top of wide phone screens
	var night := Color(0.07, 0.1, 0.13)
	_sky_mat.sky_top_color = Color(0.22, 0.42, 0.72).lerp(night, k)
	_sky_mat.sky_horizon_color = Color(0.78, 0.74, 0.62).lerp(night, k)
	_sky_mat.ground_horizon_color = Color(0.5, 0.45, 0.35).lerp(night, k)
	_sky_mat.ground_bottom_color = Color(0.2, 0.18, 0.15).lerp(night, k)
	_sky_mat.sun_angle_max = lerpf(20.0, 0.0, k)
	_env.ambient_light_energy = lerpf(0.8, 0.45, k)
	_env.fog_light_color = Color(0.72, 0.7, 0.62).lerp(Color(0.13, 0.18, 0.25), k)
	sun.light_energy = lerpf(1.15, 0.3, k)
	sun.light_color = Color(1.0, 0.92, 0.8).lerp(Color(0.62, 0.72, 1.0), k)


## The player may swap hero on the spot while standing in their own spawn area (or when there is
## no match running); elsewhere the pick waits for the next respawn.
func can_change_now() -> bool:
	if match_node == null or match_node.player == null:
		return true
	var p := match_node.player
	return p.alive and p.pos2().distance_to(p.home) < 10.0


## Wheel or pinch on the menu hero (#48): factor under 1 moves closer. From a full-body view down to
## the face, and out to a little wider than the page's own framing.
func zoom_menu(factor: float) -> void:
	menu_zoom = clampf(menu_zoom * factor, 0.35, 1.5)


## On the north bank, at the height of the ground actually there: the highest point under the dais,
## so no slope or bump of the current map pokes through its top (its lower tier hides the drop on
## the low side). Maps differ, so this is worked out again whenever the home screen loads.
func _showcase_pos() -> Vector3:
	var c := Vector2(0.0, Steppe.HZ + 5.5)
	var top := Steppe.height(c.x, c.y)
	for r in [1.0, 1.8, 2.6]:
		for i in 16:
			var a := TAU * i / 16.0
			top = maxf(top, Steppe.height(c.x + cos(a) * r, c.y + sin(a) * r))
	return Vector3(c.x, top + 0.02, c.y)


func _place_menu_camera(snap: bool, dt := 0.016) -> void:
	camera.fov = 40.0
	camera.near = 0.1
	# Behind the dais only the near grove shows; drawing the whole map there cost phones most of
	# their frame rate (18 FPS, 800+ draw calls). The game camera puts the far plane back.
	camera.far = float(OS.get_environment("OTUKEN_MENU_FAR")) if OS.get_environment("OTUKEN_MENU_FAR") != "" else MENU_FAR
	if OS.get_environment("OTUKEN_OVERVIEW") != "":   # tests: the whole field from above
		camera.fov = 62.0
		camera.global_position = Vector3(0, 62.0, 18.0)
		camera.look_at(Vector3(0, 0, 1.5), Vector3.UP)
		screen.visible = false
		return
	var look := OS.get_environment("OTUKEN_LOOK")   # tests: "x,y,z>tx,ty,tz" puts the camera there
	if look.contains(">"):
		var a := look.get_slice(">", 0).split_floats(",")
		var b := look.get_slice(">", 1).split_floats(",")
		camera.fov = 55.0
		camera.global_position = Vector3(a[0], a[1], a[2])
		camera.look_at(Vector3(b[0], b[1], b[2]), Vector3.UP)
		screen.visible = false
		return
	var k := clampf(_showcase_h / 1.8, 0.8, 2.2)   # giants need the camera further back and higher
	if screen.menu_tab != _zoom_tab:   # a new page starts at its own framing
		_zoom_tab = screen.menu_tab
		menu_zoom = 1.0
		if OS.get_environment("OTUKEN_ZOOM") != "":   # tests: start the page at this zoom
			menu_zoom = clampf(float(OS.get_environment("OTUKEN_ZOOM")), 0.35, 1.5)
	var dist := menu_hero_dist * k * menu_zoom
	var tan_h := tan(deg_to_rad(camera.fov) * 0.5) * get_viewport().get_visible_rect().size.aspect()
	var shift := (2.0 * menu_hero_vx - 1.0) * tan_h * dist
	var focus := (_showcase.global_position if _showcase != null else _showcase_pos()) + Vector3(-shift, lerpf(1.25 * minf(k, 1.6), _showcase_h * 0.86, clampf((1.0 - menu_zoom) / 0.65, 0.0, 1.0)), 0)   # zooming in aims up at the face
	# every page sees the hero from the front, near eye level (the owner did not want a view from above)
	var want := focus + Vector3(0, 1.4 * clampf(dist / 6.6, 0.4, 1.3), dist)
	camera.global_position = want if snap else camera.global_position.lerp(want, 1.0 - exp(-dt * 5.0))
	camera.look_at(camera.global_position + (focus - want), Vector3.UP)


func _build_showcase() -> void:
	_showcase = Node3D.new()
	_showcase.name = "Showcase"
	add_child(_showcase)
	_showcase.global_position = _showcase_pos()
	Showcase.build_dais(_showcase)


func _set_showcase(h: Dictionary) -> void:
	if _showcase_key == h.key:
		return
	_showcase_key = h.key
	var first := _showcase_model == null
	if _showcase_model != null:
		_showcase_model.queue_free()
	_showcase_model = Unit.build_model(h, h.side, GameData.kit_of(h).radius / GameData.M, _showcase)
	_showcase_model.position.y = 0.073
	_showcase_h = _model_height(_showcase_model)
	if _showcase_model.has_meta("anim"):   # units advance their own trees; the showcase plays by itself
		(_showcase_model.get_meta("anim") as AnimationTree).callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_IDLE
	# a living idle from their story on top of the idle clip, and their ambient effect
	var sks := _showcase_model.find_children("*", "Skeleton3D", true, false)
	if not sks.is_empty():
		var pose := ShowcasePose.new()
		pose.hero = h.key
		if not first:   # just picked: greet with their signature move half a second in
			pose.intro = true
			pose._next = 0.5
		pose.move.connect(_on_showcase_move)
		(sks[0] as Skeleton3D).add_child(pose)
	var amb := Showcase.ambience(h.key)
	if amb != null:
		_showcase_model.add_child(amb)
	if not first:
		_showcase_intro(h)


## How tall a built hero model stands, in metres (from its meshes), so the menu camera can frame it.
func _model_height(root: Node3D) -> float:
	var top := 0.0
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		if m.mesh == null or not m.is_visible_in_tree():
			continue
		var box := m.get_global_transform() * m.get_aabb()
		top = maxf(top, box.end.y - root.global_position.y)
	return top if top > 0.5 else 1.8


## A hero was picked (#30): they turn in to face you and rise onto the dais in a flash of their colour,
## and the dais fires flare up. Two to three seconds, then the idle takes over.
func _showcase_intro(h: Dictionary) -> void:
	var m := _showcase_model
	_spin = -PI * 0.55   # facing away; the drift back turns them toward the camera
	_spin_idle = 5.0
	var size := m.scale   # each hero's model has its own size: grow back to it, not to 1
	m.scale = size * 0.9
	m.position.y = -0.35
	var tw := create_tween().set_parallel().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(m, "scale", size, 0.6)
	tw.tween_property(m, "position:y", 0.073, 0.6)
	var flash := OmniLight3D.new()
	flash.light_color = Color(h.color).lerp(Color.WHITE, 0.3)
	flash.omni_range = 5.0
	flash.light_energy = 4.0
	flash.position = Vector3(0, 1.0, 0.6)
	_showcase.add_child(flash)
	var tf := create_tween()
	tf.tween_property(flash, "light_energy", 0.0, 1.4).set_ease(Tween.EASE_IN)
	tf.tween_callback(flash.queue_free)
	for f in _showcase.find_children("*", "FlameLight", true, false):
		(f as FlameLight).flare = 1.0


## A showcase move started: Albastı flickers out of sight for a moment, as if changing shape.
func _on_showcase_move(name: String) -> void:
	if true or name != "flicker" or _showcase_model == null:
		return   # the on/off blink read as a rendering glitch; the pose's shiver is enough
	var tw := create_tween()
	var m := _showcase_model
	for i in 3:
		tw.tween_callback(func() -> void: if is_instance_valid(m): m.visible = false)
		tw.tween_interval(0.06)
		tw.tween_callback(func() -> void: if is_instance_valid(m): m.visible = true)
		tw.tween_interval(0.12 + i * 0.05)


# ------------------------------------------------------------------------------ automated test

func _auto_tick(dt: float) -> void:
	_auto_t += dt
	if _shots_dir != "" and _auto_t >= _shot_next:
		var every := OS.get_environment("OTUKEN_SHOT_EVERY").to_float()
		_shot_next += every if every > 0.0 else 6.0
		var img := get_viewport().get_texture().get_image()
		DirAccess.make_dir_recursive_absolute(_shots_dir)
		img.save_png("%s/shot_%05.1fs.png" % [_shots_dir, _auto_t])
	if _quit_after > 0.0 and _auto_t >= _quit_after:
		Log.i("autotest", "done after %ds" % int(_auto_t))
		if match_node != null:
			var keys := match_node.uses.keys()
			keys.sort()
			Log.i("autotest", "abilities used %s" % ", ".join(keys.map(func(k: String) -> String: return "%s=%d" % [k, match_node.uses[k]])))
		get_tree().quit()
	if OS.get_environment("OTUKEN_NET") != "":
		_auto_net(OS.get_environment("OTUKEN_NET"))
	if OS.get_environment("OTUKEN_PERF") == "1":
		_perf_log(dt)
	# tests: an enemy giant swallows the player 8 s into the match (screenshots of what that looks like)
	if OS.get_environment("OTUKEN_SWALLOW") == "1" and state == State.PLAYING and match_node != null and not match_node.demo \
			and match_node.time > 8.0 and not _swallow_done and match_node.player.alive:
		for e in match_node.units:
			if e.team != match_node.player.team and e.alive:
				_swallow_done = true
				var pl := match_node.player
				pl.give("swallowed", Abilities.SWALLOW_TIME, e)
				pl.set_ghost(true, false)
				match_node.feed.emit(Loc.t("feed_swallowed") % [e.hero.name, pl.hero.name], e.team)
				Log.i("autotest", "%s swallows the player" % e.hero.key)
				break
	var want_panel := OS.get_environment("OTUKEN_PANEL")   # tests: "settings:video" opens that tab
	if want_panel != "" and state == State.MENU and screen.panel == "":
		screen.open_panel(want_panel.get_slice(":", 0))
		if want_panel.contains(":"):
			screen.on_panel_button("set:tab:" + want_panel.get_slice(":", 1))

	# OTUKEN_PICK=<hero> (tests, #30): pick that hero on the home screen at 6 s, to see the intro
	if OS.get_environment("OTUKEN_PICK") != "" and state == State.MENU and _auto_t > 6.0 and not _pick_once:
		_pick_once = true
		on_button("hero:" + OS.get_environment("OTUKEN_PICK"))
	# OTUKEN_TUTORIAL=1|walk (tests, #37): start the practice round from the menu
	if OS.get_environment("OTUKEN_TUTORIAL") != "" and state == State.MENU and _auto_t > 4.0 and not _tut_once:
		_tut_once = true
		on_button("tut:start")
	if not _autotest:
		return
	if state == State.MENU and _auto_t > 20.0 and _pending == "":
		chosen = GameData.HEROES[0]   # Alp Er Tunga: a tank, whose ultimate digs craters
		for h in GameData.HEROES:
			if h.key == OS.get_environment("OTUKEN_HERO"):
				chosen = h
		_set_showcase(chosen)
		if OS.get_environment("OTUKEN_SWITCH_MAP") != "":   # tests: pick another mode on the home screen first
			on_button("map:" + Maps.get_map(OS.get_environment("OTUKEN_SWITCH_MAP")).key)
		_reset_and_start("match")
		Log.i("autotest", "starting a match as " + chosen.name)
	if state == State.PLAYING and OS.get_environment("OTUKEN_FAKE_HIT") == "1" and match_node.player.alive:
		var fp: Unit = match_node.player   # tests: hits from the left and from behind (damage arcs)
		screen.add_hit_dir(fp.pos2() + Vector2(cos(fp.ang + PI * 0.5), sin(fp.ang + PI * 0.5)) * 6.0, 0.05)
		screen.add_hit_dir(fp.pos2() - Vector2(cos(fp.ang), sin(fp.ang)) * 6.0, 0.25)
	if state == State.PLAYING and OS.get_environment("OTUKEN_STUCK") == "1" and int(match_node.time) % 5 == 0 and int(match_node.time) != _stuck_last:
		_stuck_last = int(match_node.time)   # tests: bots that have not left their camp
		var near := []
		for u in match_node.units:
			if u.alive and u.ai != null and u.pos2().distance_to(u.home) < Steppe.SPAWN_R + 4.0:
				near.append("%s(t%d)@%s" % [u.hero.key, u.team, u.pos2().snapped(Vector2(0.1, 0.1))])
		Log.i("stuck", "t=%ds near spawn: %s" % [_stuck_last, " ".join(near)])
	if state == State.PLAYING and not match_node.player.alive and match_node.next_hero.is_empty() and OS.get_environment("OTUKEN_DEAD_HERO") != "":
		on_button("dead_hero:" + OS.get_environment("OTUKEN_DEAD_HERO"))   # tests: change hero while dead
		Log.i("autotest", "dead: picked %s for the respawn" % OS.get_environment("OTUKEN_DEAD_HERO"))
	if state == State.PLAYING and match_node.player.ai == null:
		match_node.player.ai = BotState.new()
	if state == State.PLAYING and not _auto_dug and match_node.time > 4.0:
		_auto_dug = true
		_auto_nav_seen = world.nav_version
		# OTUKEN_PIT=1 (tests, #35): ten blasts on one spot and the player dropped into the bottom;
		# logs how deep it got and whether the player walks out
		for i in (10 if OS.get_environment("OTUKEN_PIT") != "" else 1):
			world.dig(-6.0, 1.5, 3.0)
		fx.dirt(Vector3(-6.0, Steppe.height(-6.0, 1.5), 1.5), 3.0)
		Log.i("autotest", "dug a crater at (-6, 1.5); ground height there now %.2f, %.2f below the unbroken ground" % [Steppe.height(-6.0, 1.5), Steppe.base_height(-6.0, 1.5) - Steppe.height(-6.0, 1.5)])
		if OS.get_environment("OTUKEN_PIT") != "":
			match_node.player.place(Vector2(-6.0, 1.5))
			_pit_t = match_node.time
	# OTUKEN_HEROPICK=<hero> (tests): opens the hero picker in the base 1 s in (the match keeps
	# running), then picks that hero 2 s later
	if OS.get_environment("OTUKEN_HEROPICK") != "" and state == State.PLAYING and match_node.time > 1.0 and not _picked_once:
		_picked_once = true
		on_button("hero_pick")
		Log.i("autotest", "hero picker open: %s, state %s" % [screen.hero_pick, State.keys()[state]])
	if _picked_once and screen.hero_pick and match_node.time > 3.0:
		on_button("dead_hero:" + OS.get_environment("OTUKEN_HEROPICK"))
		Log.i("autotest", "picked in the base: now %s, match time %.1f, state %s" % [match_node.player.hero.key, match_node.time, State.keys()[state]])
	# OTUKEN_END=<s> (tests, #21): the player's side wins after that many seconds of match time
	if OS.get_environment("OTUKEN_END") != "" and state == State.PLAYING and not match_node.demo and not match_node.over \
			and match_node.time > OS.get_environment("OTUKEN_END").to_float():
		match_node.end_match(match_node.player.team)
	# OTUKEN_VOICENOTE=1 (tests, #38): show the proximity-voice note once the match is on
	if OS.get_environment("OTUKEN_VOICENOTE") != "" and state == State.PLAYING and not match_node.demo and not _vnote_once:
		_vnote_once = true
		screen.voice_note_t = 9.0
	# OTUKEN_TAKEDOWN=1 (tests, #22): the player takes down three foes in a row (a triple), then
	# helps an ally take one (an assist), then is taken down, for screenshots of every notice
	if OS.get_environment("OTUKEN_TAKEDOWN") != "" and state == State.PLAYING and not match_node.demo:
		var step := int(match_node.time - 4.0)
		if step >= 0 and step != _tk_step and step <= 8:
			_tk_step = step
			var pl := match_node.player
			var foes := match_node.units.filter(func(e: Unit) -> bool: return e.alive and e.team != pl.team)
			var mates := match_node.units.filter(func(e: Unit) -> bool: return e.alive and e.team == pl.team and e != pl)
			if step <= 2 and not foes.is_empty():
				match_node.damage(pl, foes[0], 99999.0, pl.pos2(), false, false, true)
			elif step == 4 and not foes.is_empty() and not mates.is_empty():
				match_node.damage(pl, foes[0], 10.0, pl.pos2(), false, false, true)
				match_node.damage(mates[0], foes[0], 99999.0, mates[0].pos2(), false, false, true)
			elif step == 7 and not foes.is_empty():
				match_node.damage(foes[0], pl, 99999.0, foes[0].pos2(), false, false, true)
	# OTUKEN_CAST=1 (tests): the player casts alt, skill, skill2 and ult in turn every 2 s, ignoring
	# cooldowns, so screenshots catch every effect from the player's own view
	if OS.get_environment("OTUKEN_CAST") != "" and state == State.PLAYING and match_node.player.alive and match_node.time > 3.0:
		var slot_i := int((match_node.time - 3.0) / 2.0)
		if slot_i != _cast_i:
			_cast_i = slot_i
			var slot: String = ["alt", "skill", "skill2", "ult"][slot_i % 4]
			if slot == "ult":
				Abilities.ult(match_node, match_node.player)
			else:
				Abilities.use(match_node, match_node.player, slot)
			if slot != "alt":
				match_node.line.emit(match_node.player, slot)
			Log.i("autotest", "cast %s at %.1f s" % [slot, match_node.time])
	if _pit_t > 0.0 and match_node.time - _pit_t > 0.5:
		var pp: Vector2 = match_node.player.pos2()
		if pp.distance_to(Vector2(-6.0, 1.5)) > 4.5:
			Log.i("autotest", "pit: the player walked out after %.1f s" % (match_node.time - _pit_t))
			_pit_t = -1.0
		elif match_node.time - _pit_t > 20.0:
			Log.i("autotest", "pit: the player is STILL in the pit after 20 s (y %.2f)" % match_node.player.global_position.y)
			_pit_t = -1.0
	if _auto_dug and world.nav_version > _auto_nav_seen and _auto_nav_seen >= 0:
		Log.i("autotest", "navmesh re-baked after the crater: %d polygons (version %d)" % [world.nav_region.navigation_mesh.get_polygon_count(), world.nav_version])
		_auto_nav_seen = -1
	if _auto_t >= _auto_next:
		_auto_next = _auto_t + 5.0
		var line := "[OTUKEN] t=%ds state=%s fps=%d" % [int(_auto_t), State.keys()[state], Engine.get_frames_per_second()]
		if match_node != null and not match_node.demo:
			var alive := 0
			var kills := 0
			for u in match_node.units:
				alive += 1 if u.alive else 0
				kills += u.kills
			var p := match_node.player
			line += " score=%d/%d owner=%d prog=%d alive=%d/%d kills=%d player=%s hp=%d pos=(%.1f,%.1f,%.1f) craters=%d nav=%s" % [
				int(match_node.score[0]), int(match_node.score[1]), match_node.owner_team, int(match_node.prog), alive, match_node.units.size(), kills,
				p.hero.name, int(p.hp), p.global_position.x, p.global_position.y, p.global_position.z, Steppe.craters.size(), world.nav_ready]
		Log.i("autotest", line.trim_prefix("[OTUKEN] "))


## Test runs (OTUKEN_PERF=1): every 5 s, frame rate and where the time goes.
var _perf_t := 0.0
var _perf_frames := 0
var _perf_worst := 0.0


func _perf_log(dt: float) -> void:
	_perf_t += dt
	_perf_frames += 1
	_perf_worst = maxf(_perf_worst, dt)
	if _perf_t < 5.0:
		return
	Log.i("perf", "state=%d fps=%.1f worst=%.0fms process=%.1fms physics=%.1fms draws=%d prims=%dk objs=%d nodes=%d mem=%dMB" % [state,
		_perf_frames / _perf_t, _perf_worst * 1000.0,
		Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0, Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0,
		Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME), Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME) / 1000,
		Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME), Performance.get_monitor(Performance.OBJECT_NODE_COUNT),
		Performance.get_monitor(Performance.MEMORY_STATIC) / 1048576])
	var parts: Array = screen.prof.keys().filter(func(k: String) -> bool: return k != "")
	parts.sort_custom(func(a: String, b: String) -> bool: return screen.prof[a] > screen.prof[b])
	Log.i("perf", "hud ms/frame: " + ", ".join(parts.slice(0, 6).map(func(k: String) -> String: return "%s=%.2f" % [k.left(14), screen.prof[k] / 1000.0 / maxf(_perf_frames, 1)])))
	screen.prof.clear()
	if match_node != null and not match_node.prof.is_empty():
		var mp: Dictionary = match_node.prof
		Log.i("perf", "step worst us: " + ", ".join(mp.keys().map(func(k: String) -> String: return "%s=%d" % [k, mp[k]])))
		mp.clear()
	_perf_t = 0.0
	_perf_frames = 0
	_perf_worst = 0.0
