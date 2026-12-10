class_name Settings
extends RefCounted
## Player settings, saved in user://settings.cfg (section "game") next to the language.

enum Quality { LOW, MEDIUM, HIGH }

const FILE := "user://settings.cfg"

static var third_person := true   ## default view; first person is an option
static var sensitivity := 1.0     ## look speed multiplier, 0.4 .. 2.0
static var invert_y := false
static var volume := 0.8          ## 0 .. 1
static var quality: int = Quality.HIGH
static var show_fps := false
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
static var voice_volume := 1.0       ## other players' voices, 0 .. 1.5

## Grass shown, as a fraction of the tufts built, per quality level.
const GRASS := [0.3, 0.6, 1.0]
## 3D render resolution per quality level (the HUD always stays sharp).
const RENDER_SCALE := [0.67, 0.85, 1.0]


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
	quality = Quality.MEDIUM if OS.has_feature("mobile") else Quality.HIGH
	var cfg := ConfigFile.new()
	if cfg.load(FILE) != OK:
		return
	third_person = cfg.get_value("game", "third_person", third_person)
	sensitivity = clampf(cfg.get_value("game", "sensitivity", sensitivity), 0.4, 2.0)
	invert_y = cfg.get_value("game", "invert_y", invert_y)
	volume = clampf(cfg.get_value("game", "volume", volume), 0.0, 1.0)
	quality = clampi(cfg.get_value("game", "quality", quality), Quality.LOW, Quality.HIGH)
	show_fps = cfg.get_value("game", "show_fps", show_fps)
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


static func save() -> void:
	if OS.get_environment("OTUKEN_PID") != "":   # tests: several players share this file
		return
	var cfg := ConfigFile.new()
	cfg.load(FILE)   # keep the language and anything else already there
	cfg.set_value("game", "third_person", third_person)
	cfg.set_value("game", "sensitivity", sensitivity)
	cfg.set_value("game", "invert_y", invert_y)
	cfg.set_value("game", "volume", volume)
	cfg.set_value("game", "quality", quality)
	cfg.set_value("game", "show_fps", show_fps)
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
	cfg.save(FILE)


## This device's player id, made on first use.
static func my_id() -> String:
	if OS.get_environment("OTUKEN_PID") != "":   # tests: several players on one computer
		return OS.get_environment("OTUKEN_PID")
	if player_id == "":
		var c := Crypto.new()
		player_id = c.generate_random_bytes(8).hex_encode()
		save()
	return player_id


## Volume, render resolution, shadows and grass. The view mode is applied by Main.
static func apply(viewport: Viewport, sun: DirectionalLight3D, scenery: Scenery) -> void:
	var bus := AudioServer.get_bus_index("Master")
	AudioServer.set_bus_mute(bus, volume <= 0.001)
	AudioServer.set_bus_volume_db(bus, linear_to_db(maxf(volume, 0.001)))
	viewport.scaling_3d_scale = RENDER_SCALE[quality]
	if sun != null:
		sun.shadow_enabled = quality != Quality.LOW
	if scenery != null:
		scenery.set_grass_density(GRASS[quality])


## A short buzz on phones, if the player allows it. Needs the VIBRATE permission on Android.
static func buzz(ms: int, strength := 0.5) -> void:
	if vibration and OS.has_feature("mobile"):
		Input.vibrate_handheld(ms, strength)
