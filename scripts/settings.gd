class_name Settings
extends RefCounted
## Player settings, saved in user://settings.cfg (section "game") next to the language.

enum Quality { LOW, MEDIUM, HIGH, CUSTOM }

const FILE := "user://settings.cfg"

static var third_person := true   ## default view; first person is an option
static var sensitivity := 1.0     ## look speed multiplier, 0.4 .. 2.0
static var invert_y := false
static var volume := 0.8          ## 0 .. 1
static var music_volume := 0.6    ## home music, 0 .. 1
static var sfx_volume := 1.0      ## weapons, abilities, footsteps, 0 .. 1
static var lines_volume := 1.0    ## hero voice lines, 0 .. 1
static var ambience_volume := 0.6 ## wind, fire, birds, 0 .. 1
static var tutorial_done := false  ## finished or skipped the practice round (#37)
static var modes_seen: Array = []  ## modes whose how-to-win note was shown
static var subtitles := true      ## captions for hero voice lines
static var bg_mute := true        ## silence the game while it is in the background
static var quality: int = Quality.HIGH
static var show_fps := false
static var perf := 0                 ## performance readout, top left: 0 off, 1 FPS, 2 full (#23)
static var map := "otuken"
static var player_name := ""      ## shown to other players; made up once if empty
static var last_hero := "alp"        ## the battlefield last chosen
static var damage_numbers := true   ## numbers over enemies you hit
static var vibration := true       ## a short buzz on headshots and kills (phones only)
## A random id made once on this device, so friends and groups know you again in another room.
## It says nothing about the player.
static var player_id := ""
static var friends := {}             ## player id -> the name they had when added
static var group_leader := ""        ## player id of your group's leader ("" = no group)
static var voice_mode := "ptt"       ## voice chat: "off", "ptt" (push to talk) or "open" (open mic)
static var noise_sup := 1           ## voice noise suppression: 0 off, 1 normal, 2 strong (#39)
static var mic_sens := 1.0           ## microphone sensitivity: higher opens the gate at quieter speech
static var voice_tips := 0          ## times the proximity-voice note was shown (it shows 3 times)
static var voice_volume := 1.0       ## other players' voices, 0 .. 1.5
## Graphics. A quality preset fills these in; changing one by hand makes the preset "custom".
static var render_scale := 1.0       ## 3D resolution, 0.5 .. 1.0 (the HUD always stays sharp)
static var fps_cap := 60             ## frames per second, 0 = no limit
static var shadows := 2              ## 0 off, 1 low (near, soft), 2 high
static var grass := 2                ## 0 off, 1 sparse, 2 full
static var window_mode := 0          ## PC: 0 window, 1 borderless full screen, 2 exclusive full screen
static var resolution := ""          ## PC window size "1920x1080"; "" = as it is
static var vsync := true             ## PC
static var hud_scale := 1.0          ## 0.7 .. 1.4 (phones: every button; 1.3 is the "large buttons" preset)
static var button_opacity := 0.8     ## phone buttons, 0.3 .. 1
static var gyro := false             ## phones: turn the view by turning the phone
static var gyro_sens := 1.0          ## 1 = the view turns as far as the phone, 0.25 .. 3
static var touch_layout := {}        ## phone button -> [x mm, y mm from the bottom-right corner, size]; empty = default

## Grass shown, as a fraction of the tufts built: off, sparse, full.
const GRASS := [0.0, 0.5, 1.0]
## What each quality preset sets: render scale, shadows, grass.
const PRESETS := [[0.67, 0, 1], [0.85, 1, 1], [1.0, 2, 2]]
const FPS_CAPS := [30, 60, 90, 120, 0]
const RESOLUTIONS := ["1280x720", "1600x900", "1920x1080", "2560x1440", "3840x2160"]


static func set_preset(q: int) -> void:
	quality = q
	if q < Quality.CUSTOM:
		render_scale = PRESETS[q][0]
		shadows = PRESETS[q][1]
		grass = PRESETS[q][2]


## The preset that matches the current values, or CUSTOM.
static func _match_preset() -> int:
	for q in PRESETS.size():
		if is_equal_approx(PRESETS[q][0], render_scale) and PRESETS[q][1] == shadows and PRESETS[q][2] == grass:
			return q
	return Quality.CUSTOM


static func touch_up() -> void:
	quality = _match_preset()


## The player's own face photo, if they chose one: a 256 px square kept only on this device
## (user://face.png). It is never sent to other players; they see the hero token.
const FACE_FILE := "user://face.png"
static var _face: Texture2D
static var _face_loaded := false


static func face() -> Texture2D:
	if not _face_loaded:
		_face_loaded = true
		var img := Image.new()
		if FileAccess.file_exists(FACE_FILE) and img.load(FACE_FILE) == OK:
			_face = ImageTexture.create_from_image(img)
	return _face


## Reads a picture (a file path, or a content:// address from the Android picker), crops the
## middle square, shrinks it and keeps it. Returns false if the file is not a readable image.
static func set_face_from(path: String) -> bool:
	var bytes := FileAccess.get_file_as_bytes(path)
	var img := Image.new()
	var ok := false
	if bytes.size() > 12:   # tell the format from the first bytes (the address may have no extension)
		if bytes[0] == 0x89 and bytes[1] == 0x50:
			ok = img.load_png_from_buffer(bytes) == OK
		elif bytes[0] == 0xFF and bytes[1] == 0xD8:
			ok = img.load_jpg_from_buffer(bytes) == OK
		elif bytes.slice(8, 12).get_string_from_ascii() == "WEBP":
			ok = img.load_webp_from_buffer(bytes) == OK
	if not ok:
		return false
	var side := mini(img.get_width(), img.get_height())
	if side < 16:
		return false
	img = img.get_region(Rect2i((img.get_width() - side) / 2, (img.get_height() - side) / 2, side, side))
	img.convert(Image.FORMAT_RGB8)
	img.resize(256, 256, Image.INTERPOLATE_LANCZOS)
	if img.save_png(FACE_FILE) != OK:
		return false
	_face = ImageTexture.create_from_image(img)
	_face_loaded = true
	return true


static func clear_face() -> void:
	if FileAccess.file_exists(FACE_FILE):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(FACE_FILE))
	_face = null
	_face_loaded = true


static func load_all() -> void:
	var mobile := OS.has_feature("mobile")
	set_preset(Quality.MEDIUM if mobile else Quality.HIGH)
	fps_cap = 30 if mobile else 0
	var cfg := ConfigFile.new()
	if cfg.load(FILE) != OK:
		return
	third_person = cfg.get_value("game", "third_person", third_person)
	sensitivity = clampf(cfg.get_value("game", "sensitivity", sensitivity), 0.4, 2.0)
	invert_y = cfg.get_value("game", "invert_y", invert_y)
	volume = clampf(cfg.get_value("game", "volume", volume), 0.0, 1.0)
	music_volume = clampf(cfg.get_value("game", "music_volume", music_volume), 0.0, 1.0)
	sfx_volume = clampf(cfg.get_value("game", "sfx_volume", sfx_volume), 0.0, 1.0)
	lines_volume = clampf(cfg.get_value("game", "lines_volume", lines_volume), 0.0, 1.0)
	ambience_volume = clampf(cfg.get_value("game", "ambience_volume", music_volume), 0.0, 1.0)   # the wind used to follow music
	bg_mute = cfg.get_value("game", "bg_mute", bg_mute)
	subtitles = cfg.get_value("game", "subtitles", subtitles)
	tutorial_done = cfg.get_value("game", "tutorial_done", tutorial_done)
	modes_seen = cfg.get_value("game", "modes_seen", [])
	set_preset(clampi(cfg.get_value("game", "quality", quality), Quality.LOW, Quality.CUSTOM))
	render_scale = clampf(cfg.get_value("game", "render_scale", render_scale), 0.5, 1.0)
	shadows = clampi(cfg.get_value("game", "shadows", shadows), 0, 2)
	grass = clampi(cfg.get_value("game", "grass", grass), 0, 2)
	fps_cap = cfg.get_value("game", "fps_cap", fps_cap)
	window_mode = clampi(cfg.get_value("game", "window_mode", window_mode), 0, 2)
	resolution = cfg.get_value("game", "resolution", resolution)
	vsync = cfg.get_value("game", "vsync", vsync)
	hud_scale = clampf(cfg.get_value("game", "hud_scale", hud_scale), 0.7, 1.4)
	button_opacity = clampf(cfg.get_value("game", "button_opacity", button_opacity), 0.3, 1.0)
	gyro = cfg.get_value("game", "gyro", gyro)
	gyro_sens = clampf(cfg.get_value("game", "gyro_sens", gyro_sens), 0.25, 3.0)
	touch_layout = cfg.get_value("game", "touch_layout", touch_layout)
	quality = _match_preset()
	if OS.get_environment("OTUKEN_QUALITY") != "":   # tests: 0 low, 1 medium, 2 high
		set_preset(OS.get_environment("OTUKEN_QUALITY").to_int())
	show_fps = cfg.get_value("game", "show_fps", show_fps)
	perf = clampi(cfg.get_value("game", "perf", 1 if show_fps else 0), 0, 2)
	if OS.get_environment("OTUKEN_PERFHUD") != "":   # test runs
		perf = clampi(int(OS.get_environment("OTUKEN_PERFHUD")), 0, 2)
	damage_numbers = cfg.get_value("game", "damage_numbers", damage_numbers)
	map = cfg.get_value("game", "map", map)
	player_name = cfg.get_value("game", "player_name", player_name)
	last_hero = cfg.get_value("game", "last_hero", last_hero)
	vibration = cfg.get_value("game", "vibration", vibration)
	if OS.get_environment("OTUKEN_PID") != "":
		return   # tests: each player starts with no friends and no group
	player_id = cfg.get_value("game", "player_id", player_id)
	friends = cfg.get_value("game", "friends", friends)
	group_leader = cfg.get_value("game", "group_leader", group_leader)
	voice_mode = cfg.get_value("game", "voice_mode", voice_mode)
	voice_volume = clampf(cfg.get_value("game", "voice_volume", voice_volume), 0.0, 1.5)
	voice_tips = int(cfg.get_value("game", "voice_tips", voice_tips))
	noise_sup = clampi(int(cfg.get_value("game", "noise_sup", noise_sup)), 0, 2)
	mic_sens = clampf(float(cfg.get_value("game", "mic_sens", mic_sens)), 0.5, 2.5)


static func save() -> void:
	if OS.get_environment("OTUKEN_PID") != "":   # tests: several players share this file
		return
	var cfg := ConfigFile.new()
	cfg.load(FILE)   # keep the language and anything else already there
	cfg.set_value("game", "third_person", third_person)
	cfg.set_value("game", "sensitivity", sensitivity)
	cfg.set_value("game", "invert_y", invert_y)
	cfg.set_value("game", "volume", volume)
	cfg.set_value("game", "music_volume", music_volume)
	cfg.set_value("game", "sfx_volume", sfx_volume)
	cfg.set_value("game", "lines_volume", lines_volume)
	cfg.set_value("game", "ambience_volume", ambience_volume)
	cfg.set_value("game", "bg_mute", bg_mute)
	cfg.set_value("game", "subtitles", subtitles)
	cfg.set_value("game", "tutorial_done", tutorial_done)
	cfg.set_value("game", "modes_seen", modes_seen)
	cfg.set_value("game", "quality", quality)
	cfg.set_value("game", "render_scale", render_scale)
	cfg.set_value("game", "shadows", shadows)
	cfg.set_value("game", "grass", grass)
	cfg.set_value("game", "fps_cap", fps_cap)
	cfg.set_value("game", "window_mode", window_mode)
	cfg.set_value("game", "resolution", resolution)
	cfg.set_value("game", "vsync", vsync)
	cfg.set_value("game", "hud_scale", hud_scale)
	cfg.set_value("game", "button_opacity", button_opacity)
	cfg.set_value("game", "gyro", gyro)
	cfg.set_value("game", "gyro_sens", gyro_sens)
	cfg.set_value("game", "touch_layout", touch_layout)
	cfg.set_value("game", "show_fps", show_fps)
	cfg.set_value("game", "perf", perf)
	cfg.set_value("game", "damage_numbers", damage_numbers)
	cfg.set_value("game", "map", map)
	cfg.set_value("game", "player_name", player_name)
	cfg.set_value("game", "last_hero", last_hero)
	cfg.set_value("game", "vibration", vibration)
	cfg.set_value("game", "player_id", player_id)
	cfg.set_value("game", "friends", friends)
	cfg.set_value("game", "group_leader", group_leader)
	cfg.set_value("game", "voice_mode", voice_mode)
	cfg.set_value("game", "voice_volume", voice_volume)
	cfg.set_value("game", "voice_tips", voice_tips)
	cfg.set_value("game", "noise_sup", noise_sup)
	cfg.set_value("game", "mic_sens", mic_sens)
	cfg.save(FILE)
	Log.d("settings", describe())


## One line for the log: the settings that change how the game runs.
static func describe() -> String:
	return "quality=%s scale=%.2f fps_cap=%d shadows=%d grass=%d window=%d res=%s vsync=%s hud=%.2f view=%s sens=%.1f voice=%s" % [
		["low", "medium", "high", "custom"][quality], render_scale, fps_cap, shadows, grass, window_mode,
		resolution if resolution != "" else "-", vsync, hud_scale, "tps" if third_person else "fps", sensitivity, voice_mode]


## This device's player id, made on first use.
static func my_id() -> String:
	if OS.get_environment("OTUKEN_PID") != "":   # tests: several players on one computer
		return OS.get_environment("OTUKEN_PID")
	if player_id == "":
		var c := Crypto.new()
		player_id = c.generate_random_bytes(8).hex_encode()
		save()
	return player_id


## The sound groups, each its own bus under Master, so each has its own slider (#40).
const BUSES := ["Music", "SFX", "Lines", "Voice", "Ambience"]


## Makes the buses once (idempotent) and sets every bus's volume from the settings.
static func apply_audio() -> void:
	for b in BUSES:
		if AudioServer.get_bus_index(b) < 0:
			AudioServer.add_bus()
			AudioServer.set_bus_name(AudioServer.bus_count - 1, b)
			AudioServer.set_bus_send(AudioServer.bus_count - 1, "Master")
	var vols := { Master = volume, Music = music_volume, SFX = sfx_volume, Lines = lines_volume, Voice = voice_volume, Ambience = ambience_volume }
	for b in vols:
		var i := AudioServer.get_bus_index(b)
		AudioServer.set_bus_mute(i, float(vols[b]) <= 0.001)
		AudioServer.set_bus_volume_db(i, linear_to_db(maxf(float(vols[b]), 0.001)))


## Volume, render resolution, shadows and grass. The view mode is applied by Main.
static func apply(viewport: Viewport, sun: DirectionalLight3D, scenery: Scenery) -> void:
	apply_audio()
	viewport.scaling_3d_scale = render_scale
	viewport.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR   # the only one the Compatibility renderer has
	Engine.max_fps = fps_cap
	if sun != null:
		var sh := 0 if OS.get_environment("OTUKEN_NO_SHADOW") == "1" else shadows
		sun.shadow_enabled = sh > 0
		sun.directional_shadow_max_distance = 35.0 if sh == 1 else 60.0
		sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL if sh == 1 else DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
		RenderingServer.directional_shadow_atlas_set_size(2048 if sh == 2 else 1024, true)
	if scenery != null:
		scenery.set_grass_density(0.0 if OS.get_environment("OTUKEN_NO_GRASS") == "1" else GRASS[grass])
	if not OS.has_feature("mobile") and not OS.has_feature("web"):
		_apply_window()


## PC window: mode, size and VSync. The command line --resolution wins (tests).
static func _apply_window() -> void:
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_ENABLED if vsync else DisplayServer.VSYNC_DISABLED)
	var want: int = [DisplayServer.WINDOW_MODE_WINDOWED, DisplayServer.WINDOW_MODE_FULLSCREEN, DisplayServer.WINDOW_MODE_EXCLUSIVE_FULLSCREEN][window_mode]
	var now := DisplayServer.window_get_mode()
	var maximized := now == DisplayServer.WINDOW_MODE_MAXIMIZED and want == DisplayServer.WINDOW_MODE_WINDOWED
	if now != want and not maximized:
		DisplayServer.window_set_mode(want)
	if want == DisplayServer.WINDOW_MODE_WINDOWED and resolution != "" and not OS.get_cmdline_args().has("--resolution"):
		var wh := resolution.split("x")
		var size := Vector2i(int(wh[0]), int(wh[1]))
		var screen := DisplayServer.screen_get_size()
		size = Vector2i(mini(size.x, screen.x), mini(size.y, screen.y))
		if DisplayServer.window_get_size() != size:
			DisplayServer.window_set_size(size)
			DisplayServer.window_set_position(DisplayServer.screen_get_position() + (screen - size) / 2)


## A short buzz on phones, if the player allows it. Needs the VIBRATE permission on Android.
static func buzz(ms: int, strength := 0.5) -> void:
	if vibration and OS.has_feature("mobile"):
		Input.vibrate_handheld(ms, strength)
