class_name Sfx
extends Node
## Sound effects. Recorded clips from res://assets/sounds/ (CC0, see its README) are used where
## they exist; the rest are small tones synthesised once at start.

enum Wave { SINE, TRIANGLE, SQUARE, SAW }

const RATE := 22050

var muted := false
var _clips := {}
var _players: Array[AudioStreamPlayer] = []
var _next := 0
var _players3d: Array[AudioStreamPlayer3D] = []
var _next3d := 0
var _last_step := {}           ## kind -> last variant played, so the same one never plays twice in a row

## Footsteps: thump (Hz, level), grass/dirt noise (level, brightness 0..1), length (s), metal jingle
## level, low "weight" layer level (heard on phone speakers, which cannot play deep bass).
const STEPS := {
	light = [130.0, 0.12, 0.34, 0.45, 0.08, 0.0, 0.0],
	medium = [95.0, 0.3, 0.3, 0.3, 0.11, 0.0, 0.05],
	armored = [90.0, 0.3, 0.28, 0.3, 0.12, 0.09, 0.05],
	heavy = [52.0, 0.75, 0.24, 0.14, 0.24, 0.0, 0.3],
}
const STEP_VARIANTS := 5
## How loud and how far: [dB, audible metres]. Enemies are loud (you need to hear them coming);
## allies and your own steps sit back so they do not mask them.
const STEP_MIX := { light = [-9.0, 18.0], medium = [-8.0, 22.0], armored = [-7.0, 24.0], heavy = [-4.0, 30.0] }
const STEP_REL_DB := [-10.0, -7.0, 0.0]   ## self, ally, enemy

const DIR := "res://assets/sounds/"
## Clip name -> [volume in dB, pitch spread]. Clips not listed play at 0 dB with no spread.
const MIX := {
	"swing": [-4.0, 0.08], "hit": [-5.0, 0.07], "arrowhit": [-5.0, 0.07], "bow": [-3.0, 0.06],
	"orb": [-6.0, 0.05], "strike": [-6.0, 0.05], "skill": [-5.0, 0.04], "ult": [-2.0, 0.0],
	"kill": [-7.0, 0.0], "hurt": [-4.0, 0.08], "boom": [-1.0, 0.06], "howl": [-6.0, 0.05],
	"fire": [-6.0, 0.05], "sparkle": [-6.0, 0.0], "tick": [-9.0, 0.0], "headshot": [-3.0, 0.0],
	"tap": [-8.0, 0.03], "win": [-4.0, 0.0], "lose": [-5.0, 0.0], "cap": [-6.0, 0.0], "horn": [-5.0, 0.0],
	"death": [-4.0, 0.05], "respawn": [-7.0, 0.0], "shield": [-5.0, 0.05], "dash": [-5.0, 0.06],
	"heal": [-9.0, 0.03], "jump": [-9.0, 0.08],
}
## Clips whose file has another name (CC0 sounds fetched by tools/freesound_fetch.py).
const FILE := { "tap": "ui_click", "cap": "gong" }

var _music: AudioStreamPlayer
var _wind: AudioStreamPlayer
var _music_on := false


func _ready() -> void:
	_make("bow", 520, 240, 0.07, Wave.TRIANGLE, 0.35)
	_make("swallow", 240, 55, 0.38, Wave.SINE, 0.7)    # a deep gulp
	_make("spit", 80, 320, 0.22, Wave.SAW, 0.45)       # coughed back up
	_make("orb", 700, 900, 0.08, Wave.SINE, 0.3)
	_make("swing", 180, 90, 0.08, Wave.SAW, 0.25)
	_make("hit", 140, 60, 0.1, Wave.SQUARE, 0.2)
	_make("hurt", 90, 50, 0.15, Wave.SAW, 0.35)
	_make("skill", 300, 600, 0.2, Wave.TRIANGLE, 0.4)
	_make("ult", 110, 440, 0.6, Wave.SAW, 0.4)
	_make("kill", 660, 990, 0.18, Wave.TRIANGLE, 0.4)
	_make("cap", 440, 880, 0.4, Wave.SINE, 0.4)
	_make("win", 330, 660, 0.9, Wave.TRIANGLE, 0.45)
	_make("lose", 330, 110, 0.9, Wave.TRIANGLE, 0.45)
	_make("tap", 900, 700, 0.04, Wave.SINE, 0.25)
	_make("boom", 70, 30, 0.45, Wave.SAW, 0.5)
	# Hit confirmation: a dry tick on every hit, a bright two-note ding on a headshot. Their pitch
	# never changes, so the ear learns them.
	_make("tick", 2300, 1900, 0.035, Wave.SINE, 0.3)
	_make("headshot", 1760, 1660, 0.16, Wave.SINE, 0.45)
	_clips["headshot"] = _mix2(_clips["headshot"], _clips["tick"])
	for clip_name in MIX:
		var path: String = DIR + String(FILE.get(clip_name, clip_name)) + ".ogg"
		if ResourceLoader.exists(path):
			_clips[clip_name] = load(path)
	Settings.apply_audio()   # the buses must exist before players are put on them
	for i in 12:
		var p := AudioStreamPlayer.new()
		p.bus = "SFX"
		add_child(p)
		_players.append(p)
	var rng := RandomNumberGenerator.new()
	rng.seed = 2207
	for kind in STEPS:
		for v in STEP_VARIANTS:
			_make_step("step_%s_%d" % [kind, v], STEPS[kind], rng)
	for i in 14:
		var p3 := AudioStreamPlayer3D.new()
		p3.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
		p3.unit_size = 4.0
		p3.bus = "SFX"
		add_child(p3)
		_players3d.append(p3)


func _make(clip_name: String, f0: float, f1: float, dur: float, wave: Wave, vol: float) -> void:
	var n := maxi(1, int(RATE * dur))
	var data := PackedByteArray()
	data.resize(n * 2)
	var phase := 0.0
	for i in n:
		var t := float(i) / n
		var f := f0 * pow(f1 / f0, t)
		phase += f / RATE
		var p := phase - floorf(phase)
		var x := 0.0
		match wave:
			Wave.SINE: x = sin(p * TAU)
			Wave.TRIANGLE: x = 1.0 - 4.0 * absf(p - 0.5)
			Wave.SQUARE: x = 1.0 if p < 0.5 else -1.0
			_: x = 2.0 * p - 1.0
		var env := (1.0 - t) * (1.0 - t) * minf(1.0, i / 100.0)
		data.encode_s16(i * 2, int(clampf(x * env * vol, -1.0, 1.0) * 32767.0))
	var s := AudioStreamWAV.new()
	s.format = AudioStreamWAV.FORMAT_16_BITS
	s.mix_rate = RATE
	s.stereo = false
	s.data = data
	_clips[clip_name] = s


## One footfall: a low thump, a heel-then-toe burst of grass and dirt noise, and for some heroes a
## jingle of armour or a deeper weight layer. Every variant differs a little in pitch and timing.
func _make_step(clip_name: String, k: Array, rng: RandomNumberGenerator) -> void:
	var f: float = k[0] * rng.randf_range(0.9, 1.1)
	var dur: float = k[4] * rng.randf_range(0.9, 1.15)
	var n := int(RATE * (dur + 0.06))
	var toe := rng.randf_range(0.018, 0.03)
	var bright: float = k[3] * rng.randf_range(0.85, 1.15)
	var data := PackedByteArray()
	data.resize(n * 2)
	var lp := 0.0
	var ph := 0.0
	var bells := [rng.randf_range(2700, 3000), rng.randf_range(3500, 3900), rng.randf_range(4300, 4700)]
	for i in n:
		var t := float(i) / RATE
		var att := minf(1.0, t / 0.002)
		ph += f * (1.0 - 0.35 * minf(1.0, t / dur)) / RATE
		var thump: float = sin(ph * TAU) * exp(-t / (dur * 0.3)) * k[1]
		lp += bright * (rng.randf_range(-1.0, 1.0) - lp)
		var heel := exp(-t / (dur * 0.22))
		var toe_env := exp(-maxf(0.0, t - toe) / (dur * 0.3)) * (1.0 if t >= toe else 0.0) * 0.7
		var grit: float = lp * (heel + toe_env) * k[2] * 2.2
		var jingle := 0.0
		if k[5] > 0.0 and t > 0.008:
			for b in bells:
				jingle += sin(t * float(b) * TAU) * exp(-(t - 0.008) / 0.07)
			jingle *= k[5] / 3.0
		var weight: float = sin(t * 150.0 * TAU) * exp(-t / (dur * 0.25)) * k[6]
		var x := (thump + grit + jingle + weight) * att
		data.encode_s16(i * 2, int(clampf(x, -1.0, 1.0) * 32767.0))
	var st := AudioStreamWAV.new()
	st.format = AudioStreamWAV.FORMAT_16_BITS
	st.mix_rate = RATE
	st.stereo = false
	st.data = data
	_clips[clip_name] = st


## A footstep at a place in the world. rel: 0 your own, 1 an ally's, 2 an enemy's.
func step(kind: String, at: Vector3, rel: int) -> void:
	if muted or not STEPS.has(kind):
		return
	var v := randi() % STEP_VARIANTS
	if v == int(_last_step.get(kind, -1)):
		v = (v + 1) % STEP_VARIANTS
	_last_step[kind] = v
	var p := _players3d[_next3d]
	_next3d = (_next3d + 1) % _players3d.size()
	var mix: Array = STEP_MIX[kind]
	p.stream = _clips["step_%s_%d" % [kind, v]]
	p.volume_db = float(mix[0]) + STEP_REL_DB[clampi(rel, 0, 2)]
	p.max_distance = mix[1]
	p.pitch_scale = randf_range(0.94, 1.06)
	p.global_position = at
	p.play()


## Two clips laid over each other (the shorter one at the start).
func _mix2(a: AudioStreamWAV, b: AudioStreamWAV) -> AudioStreamWAV:
	var d := a.data.duplicate()
	for i in range(0, mini(d.size(), b.data.size()), 2):
		d.encode_s16(i, clampi(d.decode_s16(i) + b.data.decode_s16(i), -32767, 32767))
	var s := a.duplicate() as AudioStreamWAV
	s.data = d
	return s


## Home screen: throat singing over the steppe wind. In a match: only the wind, quieter.
## Both loop; the music plays on the Music bus and the wind on the Ambience bus.
func set_music(menu: bool) -> void:
	if _music == null:
		_music = AudioStreamPlayer.new()
		_wind = AudioStreamPlayer.new()
		_music.bus = "Music"
		_wind.bus = "Ambience"
		for pair in [[_music, "menu_music"], [_wind, "wind"]]:
			var path: String = DIR + String(pair[1]) + ".ogg"
			if ResourceLoader.exists(path):
				var st: AudioStreamOggVorbis = load(path)
				st.loop = true
				(pair[0] as AudioStreamPlayer).stream = st
			add_child(pair[0])
	_music_on = menu
	_apply_music()


func _apply_music() -> void:
	if _music == null:
		return
	var off := muted or Settings.music_volume <= 0.001
	_music.volume_db = -8.0
	_wind.volume_db = -14.0 if _music_on else -20.0
	if _music_on and not off and _music.stream != null:
		if not _music.playing:
			_music.play()
	elif _music.playing:
		_music.stop()
	if not muted and Settings.ambience_volume > 0.001 and _wind.stream != null:
		if not _wind.playing:
			_wind.play()
	elif _wind.playing:
		_wind.stop()


func refresh_music() -> void:
	_apply_music()


func play(clip_name: String) -> void:
	if muted or not _clips.has(clip_name):
		return
	var p := _players[_next]
	_next = (_next + 1) % _players.size()
	p.stream = _clips[clip_name]
	var mix: Array = MIX.get(clip_name, [0.0, 0.0])
	p.volume_db = mix[0]
	p.pitch_scale = 1.0 + randf_range(-mix[1], mix[1])
	p.play()
