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

const DIR := "res://assets/sounds/"
## Clip name -> [volume in dB, pitch spread]. Clips not listed play at 0 dB with no spread.
const MIX := {
	"swing": [-4.0, 0.08], "hit": [-5.0, 0.07], "arrowhit": [-5.0, 0.07], "bow": [-3.0, 0.06],
	"orb": [-6.0, 0.05], "strike": [-6.0, 0.05], "skill": [-5.0, 0.04], "ult": [-2.0, 0.0],
	"kill": [-7.0, 0.0], "hurt": [-4.0, 0.08], "boom": [-1.0, 0.06], "howl": [-6.0, 0.05],
	"fire": [-6.0, 0.05], "sparkle": [-6.0, 0.0], "tick": [-9.0, 0.0], "headshot": [-3.0, 0.0],
}


func _ready() -> void:
	_make("bow", 520, 240, 0.07, Wave.TRIANGLE, 0.35)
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
		var path: String = DIR + clip_name + ".ogg"
		if ResourceLoader.exists(path):
			_clips[clip_name] = load(path)
	for i in 12:
		var p := AudioStreamPlayer.new()
		add_child(p)
		_players.append(p)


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


## Two clips laid over each other (the shorter one at the start).
func _mix2(a: AudioStreamWAV, b: AudioStreamWAV) -> AudioStreamWAV:
	var d := a.data.duplicate()
	for i in range(0, mini(d.size(), b.data.size()), 2):
		d.encode_s16(i, clampi(d.decode_s16(i) + b.data.decode_s16(i), -32767, 32767))
	var s := a.duplicate() as AudioStreamWAV
	s.data = d
	return s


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
