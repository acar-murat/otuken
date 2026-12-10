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

## Grass shown, as a fraction of the tufts built, per quality level.
const GRASS := [0.3, 0.6, 1.0]
## 3D render resolution per quality level (the HUD always stays sharp).
const RENDER_SCALE := [0.67, 0.85, 1.0]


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


static func save() -> void:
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
	cfg.save(FILE)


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
