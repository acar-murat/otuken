extends Node3D
## Boots Ötüken: environment, the field, menu with a bot demo behind it, matches, pause and results.

enum State { LOADING, MENU, PLAYING, PAUSED, ENDED }

var state := State.LOADING
var world: World
var fx: Fx
var sfx: Sfx
var camera: Camera3D
var screen: GameScreen
var match_node: Match
var side := 0
var chosen: Dictionary
var difficulty := 1
var menu_hero_vx := 0.5
var feed_items: Array[Dictionary] = []
var banner_title := ""
var banner_sub := ""
var banner_time := -10.0
var team_label: Array[String] = ["", ""]
var end_rows: Array = []
var tech_line := ""

var _pending := ""            ## what to start once the ground is ready: "demo" or "match"
var _showcase: Node3D
var _showcase_model: Node3D
var _showcase_key := ""
var _shake := 0.0
var _demo_restart := -1.0
var _end_delay := -1.0
var _loading_t := 0.0

# Automated test mode (simulator/emulator/CI): export feature "autotest", env OTUKEN_AUTOTEST=1,
# or `-- --autotest` on the command line. OTUKEN_SHOTS=<dir> saves screenshots, OTUKEN_QUIT=<s> quits.
var _autotest := false
var _auto_t := 0.0
var _auto_next := 0.0
var _auto_dug := false
var _auto_nav_seen := 0
var _shots_dir := ""
var _shot_next := 1.0
var _quit_after := 0.0
var _errors := 0


func _ready() -> void:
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
	fx = Fx.new()
	fx.name = "Fx"
	add_child(fx)
	sfx = Sfx.new()
	sfx.name = "Sfx"
	add_child(sfx)
	var layer := CanvasLayer.new()
	add_child(layer)
	screen = GameScreen.new()
	screen.main = self
	layer.add_child(screen)
	chosen = GameData.HEROES[0]
	_build_showcase()
	_set_showcase(chosen)
	var vt := Engine.get_version_info()
	tech_line = "Godot %s.%s · Jolt · %s · %s · Recast · %s" % [vt.major, vt.minor,
		"Voxel Tools" if world.uses_voxels else "heightfield ground",
		"Terrain3D" if world.uses_terrain3d else "simple backdrop",
		"Effekseer" if fx.effekseer_ok else "particles"]
	print("[OTUKEN] boot version=%s autotest=%s os=%s device=%s gfx=%s %s" % [ProjectSettings.get_setting("application/config/version"), _autotest,
		OS.get_name(), OS.get_model_name(), RenderingServer.get_current_rendering_driver_name(), tech_line])
	_pending = "demo"
	state = State.LOADING
	_place_menu_camera(true)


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
	var we := WorldEnvironment.new()
	we.environment = env
	add_child(we)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-48, -35, 0)
	sun.light_color = Color(1.0, 0.92, 0.8)
	sun.light_energy = 1.15
	sun.shadow_enabled = true
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
	sun.directional_shadow_max_distance = 70.0
	add_child(sun)


# ------------------------------------------------------------------------------ flow

func _start_pending() -> void:
	if match_node != null:
		match_node.queue_free()
		match_node = null
	match_node = Match.new()
	match_node.name = "Match"
	add_child(match_node)
	match_node.feed.connect(_on_feed)
	match_node.banner.connect(_on_banner)
	match_node.ended.connect(_on_ended)
	match_node.sound.connect(func(c: String) -> void: if not match_node.demo: sfx.play(c))
	match_node.shake.connect(func(a: float) -> void: _shake = maxf(_shake, a))
	if _pending == "demo":
		match_node.setup(world, fx, true, {}, 1)
		state = State.MENU
		_showcase.visible = true
		_demo_restart = -1.0
	else:
		match_node.setup(world, fx, false, chosen, difficulty)
		var p := match_node.player
		for t in 2:
			team_label[t] = GameData.TEAM_NAME[t].to_upper() + (" (YOU)" if t == p.team else "")
		feed_items.clear()
		screen.reset_input()
		_end_delay = -1.0
		_shake = 0.0
		_on_banner("Hold the Kut Tree", "Stand under its branches. Break the ground if you must.")
		_showcase.visible = false
		state = State.PLAYING
	_pending = ""


## Fresh, unbroken ground for every match: rebuild the field, then start once it has loaded.
func _reset_and_start(what: String) -> void:
	if match_node != null:
		match_node.queue_free()
		match_node = null
	world.reset_ground()
	_pending = what
	_loading_t = 0.0
	state = State.LOADING


func on_button(id: String) -> void:
	sfx.play("tap")
	if id.begins_with("side:"):
		side = int(id.get_slice(":", 1))
		if chosen.side != side:
			chosen = GameData.side(side)[0]
		_set_showcase(chosen)
	elif id.begins_with("hero:"):
		for h in GameData.HEROES:
			if h.key == id.get_slice(":", 1):
				chosen = h
		_set_showcase(chosen)
	elif id.begins_with("diff:"):
		difficulty = int(id.get_slice(":", 1))
	elif id == "ride" or id == "again":
		_reset_and_start("match")
	elif id == "menu" or id == "quit":
		_reset_and_start("demo")
	elif id == "pause":
		if state == State.PLAYING and not match_node.over:
			state = State.PAUSED
			screen.reset_input()
	elif id == "pause_toggle":
		if state == State.PLAYING and not match_node.over:
			state = State.PAUSED
			screen.reset_input()
		elif state == State.PAUSED:
			state = State.PLAYING
	elif id == "resume":
		state = State.PLAYING
		screen.reset_input()
	elif id == "sound":
		sfx.muted = not sfx.muted


func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_PAUSED or what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		if state == State.PLAYING and not _autotest:
			on_button("pause")


func _on_feed(text: String, team: int) -> void:
	if match_node == null or match_node.demo:
		return
	feed_items.push_front({ text = text, team = team, born = Time.get_ticks_msec() / 1000.0 })
	if feed_items.size() > 5:
		feed_items.pop_back()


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
	print("[OTUKEN] match ended, winner=%d score=%d/%d" % [w, int(match_node.score[0]), int(match_node.score[1])])


# ------------------------------------------------------------------------------ frame

func _physics_process(dt: float) -> void:
	dt = minf(dt, 0.05)
	match state:
		State.LOADING:
			_loading_t += dt
			if world.ground_ready() or _loading_t > 12.0:
				if _loading_t > 12.0:
					push_warning("ground not reported ready after 12 s; starting anyway")
				_start_pending()
		State.MENU:
			match_node.step(dt, {})
			if match_node.over:
				_demo_restart -= dt
				if _demo_restart <= 0.0:
					_reset_and_start("demo")
		State.PLAYING:
			var cmd := screen.read_player(match_node.player, camera)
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
	var now := Time.get_ticks_msec() / 1000.0
	for i in range(feed_items.size() - 1, -1, -1):
		if now - feed_items[i].born > 6.0:
			feed_items.remove_at(i)
	if _showcase_model != null and _showcase.visible:
		_showcase_model.rotation.y = PI + deg_to_rad(20.0 + sin(now * 0.7) * 40.0)
	if state == State.MENU or (state == State.LOADING and _pending == "demo"):
		_place_menu_camera(false, dt)
	elif match_node != null and match_node.player != null:
		_place_game_camera(dt)
	if _autotest or _shots_dir != "":
		_auto_tick(dt)


func _enter_end() -> void:
	state = State.ENDED
	end_rows = match_node.units.duplicate()
	end_rows.sort_custom(func(a: Unit, b: Unit) -> bool: return a.team < b.team if a.team != b.team else a.kills > b.kills)


# ------------------------------------------------------------------------------ camera

func _place_game_camera(dt: float) -> void:
	var p := match_node.player.global_position
	var aspect := get_viewport().get_visible_rect().size.aspect()
	var k := clampf(1.75 / maxf(0.3, aspect), 1.0, 2.2)
	var want := p + Vector3(0, 19.0, 10.5) * k
	camera.global_position = camera.global_position.lerp(want, 1.0 - exp(-dt * 8.0))
	camera.look_at(camera.global_position + (p + Vector3(0, 0, -0.8) - want), Vector3.UP)
	if _shake > 0.0:
		camera.global_position += Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * _shake * 0.35
		_shake = maxf(0.0, _shake - dt * 2.5)


func _showcase_pos() -> Vector3:
	return Vector3(0, Steppe.base_height(0.0, 19.5), 19.5)


func _place_menu_camera(snap: bool, dt := 0.016) -> void:
	var dist := 8.5
	var tan_h := tan(deg_to_rad(camera.fov) * 0.5) * get_viewport().get_visible_rect().size.aspect()
	var shift := (2.0 * menu_hero_vx - 1.0) * tan_h * dist
	var focus := _showcase_pos() + Vector3(-shift, 1.25, 0)
	var want := focus + Vector3(0, 1.4, dist)
	camera.global_position = want if snap else camera.global_position.lerp(want, 1.0 - exp(-dt * 5.0))
	camera.look_at(camera.global_position + (focus - want), Vector3.UP)


func _build_showcase() -> void:
	_showcase = Node3D.new()
	_showcase.name = "Showcase"
	add_child(_showcase)
	_showcase.global_position = _showcase_pos()
	Props.cylinder(_showcase, Vector3(0, -0.1, 0), 1.4, 0.3, Color(0.36, 0.34, 0.31))
	Props.cylinder(_showcase, Vector3(0, -0.35, 0), 1.75, 0.3, Color(0.22, 0.21, 0.2))
	Props.cylinder(_showcase, Vector3(0, 0.06, 0), 1.42, 0.02, Color(0.91, 0.71, 0.29), Vector3.ZERO, false)
	Props.cylinder(_showcase, Vector3(0, 0.07, 0), 1.3, 0.02, Color(0.36, 0.34, 0.31), Vector3.ZERO, false)


func _set_showcase(h: Dictionary) -> void:
	if _showcase_key == h.key:
		return
	_showcase_key = h.key
	if _showcase_model != null:
		_showcase_model.queue_free()
	_showcase_model = Unit.build_model(h, h.side, GameData.kit_of(h).radius / GameData.M, _showcase)
	_showcase_model.position.y = 0.06


# ------------------------------------------------------------------------------ automated test

func _auto_tick(dt: float) -> void:
	_auto_t += dt
	if _shots_dir != "" and _auto_t >= _shot_next:
		_shot_next += 6.0
		var img := get_viewport().get_texture().get_image()
		DirAccess.make_dir_recursive_absolute(_shots_dir)
		img.save_png("%s/shot_%03ds.png" % [_shots_dir, int(_auto_t)])
	if _quit_after > 0.0 and _auto_t >= _quit_after:
		print("[OTUKEN] autotest: done after %ds" % int(_auto_t))
		get_tree().quit()
	if not _autotest:
		return
	if state == State.MENU and _auto_t > 20.0 and _pending == "":
		chosen = GameData.HEROES[0]   # Alp Er Tunga: a tank, whose ultimate digs craters
		_set_showcase(chosen)
		_reset_and_start("match")
		print("[OTUKEN] autotest: starting a match as " + chosen.name)
	if state == State.PLAYING and match_node.player.ai == null:
		match_node.player.ai = BotState.new()
	if state == State.PLAYING and not _auto_dug and match_node.time > 4.0:
		_auto_dug = true
		_auto_nav_seen = world.nav_version
		world.dig(-6.0, 1.5, 3.0)
		fx.dirt(Vector3(-6.0, Steppe.height(-6.0, 1.5), 1.5), 3.0)
		print("[OTUKEN] autotest: dug a crater at (-6, 1.5); ground height there now %.2f" % Steppe.height(-6.0, 1.5))
	if _auto_dug and world.nav_version > _auto_nav_seen and _auto_nav_seen >= 0:
		print("[OTUKEN] autotest: navmesh re-baked after the crater: %d polygons (version %d)" % [world.nav_region.navigation_mesh.get_polygon_count(), world.nav_version])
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
			line += " score=%d/%d owner=%d prog=%d alive=%d/8 kills=%d player=%s hp=%d pos=(%.1f,%.1f,%.1f) craters=%d nav=%s" % [
				int(match_node.score[0]), int(match_node.score[1]), match_node.owner_team, int(match_node.prog), alive, kills,
				p.hero.name, int(p.hp), p.global_position.x, p.global_position.y, p.global_position.z, Steppe.craters.size(), world.nav_ready]
		print(line)
