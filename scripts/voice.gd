class_name Voice
extends Node3D
## Voice chat in player rooms and matches. The microphone is read through a muted "Mic" bus,
## brought down to 12 kHz mono and coded as 8-bit mu-law (12 kB/s while talking, nothing when
## silent). Packets go through Net (the host relays them, only to those in range). Each voice
## plays from its speaker's hero in 3D, so in a match you hear people near you and from where
## they stand; group mates and the lobby are heard as if beside you.
## Push to talk: hold V on a computer, tap the mic button on a phone. Open mic sends while you
## are louder than the room. Nothing is recorded or kept.
## Noise suppression (#39): the Mic bus cuts rumble (high-pass) and hiss (low-pass), and a gate
## that learns the room's noise floor silences what is quieter than speech: with push to talk it
## turns the background down between words, with open mic it decides when you are talking.

const RATE := 12000
const PACKET := 720                ## samples per packet (60 ms)
const OPEN_GATE := 0.025           ## open mic: loudness that counts as talking
const HANG := 0.35                 ## open mic: seconds to keep sending after you stop

var net: Net
var talking := false               ## this device is sending now
var ptt_down := false              ## push to talk held (or toggled on, on phones)
var speaking := {}                 ## peer id -> seconds since their last packet
var muted := {}                    ## peer id -> true: their voice is not played
var level := {}                    ## peer id -> how loud they are now, 0 .. 1 (drives the pulsing mic icon)
var my_level := 0.0                ## the same for you
## Where a peer's voice comes from in the match, or null to hear it beside you.
var place_of: Callable
var listener_pos := Vector3.ZERO

var _mic: AudioStreamPlayer
var _capture: AudioEffectCapture
var _phase := 0.0
var _acc := 0.0
var _acc_n := 0.0
var _out := PackedFloat32Array()
var _hang := 0.0
var _players := {}                 ## peer id -> AudioStreamPlayer3D
var _asked_permission := false
var _test_t := 0.0
var _mic_wait := 0.0
var _mic_frames := 0
## The microphone gave no sound (missing, refused, or a kind the engine cannot read).
var mic_failed := false
var testing := false              ## the mic test in Settings: you hear yourself, through the same filters
var mic_level := 0.0               ## your raw microphone level, for the meter
var floor_level := 0.01            ## the room's noise as learned by the gate
var _gain := 1.0
var _loop: AudioStreamPlayer
var _filters_for := -1
var _told := ""                   ## the mic state last sent to the host
var sent := 0                      ## packets sent (for the test log)
var heard := 0                     ## packets received


func _ready() -> void:
	net.voice_in.connect(_on_voice)


## Starts or stops the microphone to match the setting. Phones ask for permission once.
func refresh() -> void:
	var want := (testing or (Settings.voice_mode != "off" and net.active())) and not mic_failed \
		and OS.get_environment("OTUKEN_VOICE_TEST") == ""
	if not testing and _loop != null:
		_loop.queue_free()
		_loop = null
	if want and _mic == null:
		if OS.has_feature("android") and not "android.permission.RECORD_AUDIO" in OS.get_granted_permissions():
			if not _asked_permission:   # ask once; the mic starts on a later frame, once allowed
				_asked_permission = true
				Log.i("voice", "asking for the microphone permission")
				OS.request_permission("android.permission.RECORD_AUDIO")
			return
		var bus := AudioServer.get_bus_index("Mic")
		if bus < 0:
			AudioServer.add_bus()
			bus = AudioServer.bus_count - 1
			AudioServer.set_bus_name(bus, "Mic")
			AudioServer.add_bus_effect(bus, AudioEffectHighPassFilter.new())
			AudioServer.add_bus_effect(bus, AudioEffectLowPassFilter.new())
			AudioServer.add_bus_effect(bus, AudioEffectCapture.new())
			AudioServer.set_bus_mute(bus, true)   # never play your own voice back
		for i in AudioServer.get_bus_effect_count(bus):
			if AudioServer.get_bus_effect(bus, i) is AudioEffectCapture:
				_capture = AudioServer.get_bus_effect(bus, i)
		_mic = AudioStreamPlayer.new()
		_mic.stream = AudioStreamMicrophone.new()
		_mic.bus = "Mic"
		add_child(_mic)
		_mic.play()
		_mic_wait = 0.0
		_mic_frames = 0
	if want and _mic != null and _filters_for != Settings.noise_sup:
		_filters_for = Settings.noise_sup
		_apply_filters()
	if not want and _mic != null:
		_mic.queue_free()
		_mic = null
		_capture = null
		talking = false


func _process(dt: float) -> void:
	for id in speaking.keys():
		speaking[id] += dt
		if speaking[id] > 0.4:
			speaking.erase(id)
	for id in level.keys():
		level[id] = move_toward(level[id], 0.0, dt * 2.5)
		if level[id] <= 0.0 and not speaking.has(id):
			level.erase(id)
	my_level = move_toward(my_level, 0.0, dt * 2.5)
	var state := mic_state()
	if net.active() and state != _told and net.players.has(net.my_id()):
		_told = state
		net.set_mic(state)
	elif not net.active():
		_told = ""
	for id in _players.keys():
		var pl: AudioStreamPlayer3D = _players[id]
		if not net.players.has(id):
			pl.queue_free()
			_players.erase(id)
			continue
		var at: Variant = place_of.call(id) if place_of.is_valid() else null
		pl.global_position = (at as Vector3) + Vector3.UP * 1.6 if at is Vector3 else listener_pos
		pl.volume_db = 4.0   # the Voice bus carries the player's volume setting
	if OS.get_environment("OTUKEN_VOICE_TEST") != "" and net.in_match:   # tests: a tone instead of a mic
		_test_t += dt
		if _test_t >= float(PACKET) / RATE:
			_test_t = 0.0
			var pkt := PackedByteArray()
			pkt.resize(PACKET)
			for i in PACKET:
				pkt[i] = _mulaw(0.3 * sin(TAU * 440.0 * i / RATE))
			talking = true
			sent += 1
			net.send_voice(pkt)
		return
	if _capture == null:
		return
	var n := _capture.get_frames_available()
	_mic_frames += n
	_mic_wait += dt
	if _mic_wait > 2.5 and _mic_frames == 0:
		mic_failed = true   # no sound at all from the microphone: stop trying until settings change
		Log.w("voice", "no sound from the microphone in 2.5 s (input device: %s); voice chat sends nothing" % AudioServer.input_device)
		refresh()
		return
	if n <= 0:
		return
	var frames := _capture.get_buffer(n)
	var loud := 0.0
	for f in frames:
		loud = maxf(loud, absf(f.x + f.y) * 0.5)
	mic_level = maxf(loud, move_toward(mic_level, 0.0, dt * 0.6))
	# the noise floor: follows quiet moments quickly, loud ones only slowly (so speech barely moves it)
	floor_level = clampf(lerpf(floor_level, loud, minf(1.0, dt * (4.0 if loud < floor_level else 0.05))), 0.002, 0.2)
	_hang = HANG if loud > gate() else _hang - dt
	var target := 1.0 if _hang > 0.0 or Settings.noise_sup == 0 else (0.25 if Settings.noise_sup == 1 else 0.0)
	var g0 := _gain
	_gain = move_toward(_gain, target, dt * 12.0)
	if testing:
		_loopback(frames, g0)
	if not net.active() or Settings.voice_mode == "off":
		return
	if Settings.voice_mode == "open":
		talking = _hang > 0.0
	else:
		talking = ptt_down
	if not talking:
		_out.clear()
		return
	my_level = maxf(my_level, clampf(loud * 4.0, 0.0, 1.0))
	var gi := 0
	var gstep := (_gain - g0) / maxf(frames.size(), 1.0)
	# down to RATE with a box filter: average the input samples that fall in each output sample
	var step := AudioServer.get_mix_rate() / RATE
	for f in frames:
		_acc += (f.x + f.y) * 0.5 * (g0 + gstep * gi)
		gi += 1
		_acc_n += 1.0
		_phase += 1.0
		if _phase >= step:
			_phase -= step
			_out.append(_acc / _acc_n)
			_acc = 0.0
			_acc_n = 0.0
	while _out.size() >= PACKET:
		var pkt := PackedByteArray()
		pkt.resize(PACKET)
		for i in PACKET:
			pkt[i] = _mulaw(_out[i])
		_out = _out.slice(PACKET)
		sent += 1
		net.send_voice(pkt)


func _on_voice(from_id: int, data: PackedByteArray) -> void:
	speaking[from_id] = 0.0
	heard += 1
	var peak := 0.0
	for i in range(0, data.size(), 6):
		peak = maxf(peak, absf(_unmulaw(data[i])))
	level[from_id] = maxf(level.get(from_id, 0.0), clampf(peak * 3.0, 0.0, 1.0))
	if muted.get(from_id, false):
		return
	var pl: AudioStreamPlayer3D = _players.get(from_id)
	if pl == null:
		pl = AudioStreamPlayer3D.new()
		var gen := AudioStreamGenerator.new()
		gen.mix_rate = RATE
		gen.buffer_length = 0.5
		pl.stream = gen
		pl.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
		pl.unit_size = 6.0
		pl.max_distance = Net.VOICE_RANGE
		pl.panning_strength = 0.8
		pl.bus = "Voice"
		add_child(pl)
		pl.global_position = listener_pos
		pl.play()
		_players[from_id] = pl
	var pb := pl.get_stream_playback() as AudioStreamGeneratorPlayback
	if pb == null:
		return
	if pb.get_frames_available() < data.size():
		return   # far behind: drop this packet rather than lag
	var buf := PackedVector2Array()
	buf.resize(data.size())
	for i in data.size():
		var v := _unmulaw(data[i])
		buf[i] = Vector2(v, v)
	pb.push_buffer(buf)


func set_muted(id: int, on: bool) -> void:
	muted[id] = on
	if on and _players.has(id):
		_players[id].queue_free()
		_players.erase(id)


## The level the gate opens at: your sensitivity setting, and with noise suppression on, also
## comfortably above the room's learned noise.
func gate() -> float:
	var base := OPEN_GATE / maxf(Settings.mic_sens, 0.1)
	if Settings.noise_sup == 0:
		return base
	return maxf(base, floor_level * (2.0 if Settings.noise_sup == 1 else 3.2))


## High-pass (rumble, wind, desk knocks) and low-pass (hiss) on the Mic bus; stronger when asked.
func _apply_filters() -> void:
	var bus := AudioServer.get_bus_index("Mic")
	if bus < 0:
		return
	for i in AudioServer.get_bus_effect_count(bus):
		var e := AudioServer.get_bus_effect(bus, i)
		if e is AudioEffectHighPassFilter:
			e.cutoff_hz = 180.0 if Settings.noise_sup == 2 else 100.0
			AudioServer.set_bus_effect_enabled(bus, i, Settings.noise_sup > 0)
		elif e is AudioEffectLowPassFilter:
			e.cutoff_hz = 4000.0 if Settings.noise_sup == 2 else 5500.0
			AudioServer.set_bus_effect_enabled(bus, i, Settings.noise_sup > 0)


## The mic test: plays what would be sent back to you, after the filters and the gate.
func _loopback(frames: PackedVector2Array, g0: float) -> void:
	if _loop == null:
		_loop = AudioStreamPlayer.new()
		var gen := AudioStreamGenerator.new()
		gen.mix_rate = AudioServer.get_mix_rate()
		gen.buffer_length = 0.3
		_loop.stream = gen
		_loop.bus = "Voice"
		add_child(_loop)
		_loop.play()
	var pb := _loop.get_stream_playback() as AudioStreamGeneratorPlayback
	if pb == null or pb.get_frames_available() < frames.size():
		return
	var step := (_gain - g0) / maxf(frames.size(), 1.0)
	var out := PackedVector2Array()
	out.resize(frames.size())
	for i in frames.size():
		var v := (frames[i].x + frames[i].y) * 0.5 * (g0 + step * i)
		out[i] = Vector2(v, v)
	pb.push_buffer(out)


## Your microphone as others see it: "off" (voice off or no sound from the mic), "ptt" or "open".
func mic_state() -> String:
	return "off" if Settings.voice_mode == "off" or mic_failed else Settings.voice_mode


func is_speaking(id: int) -> bool:
	return speaking.has(id) or (id == net.my_id() and talking)


static func _mulaw(x: float) -> int:
	x = clampf(x * 1.6, -1.0, 1.0)   # a little gain: phone mics are quiet
	var y := signf(x) * log(1.0 + 255.0 * absf(x)) / log(256.0)
	return clampi(roundi((y + 1.0) * 127.5), 0, 255)


static func _unmulaw(b: int) -> float:
	var y := b / 127.5 - 1.0
	return signf(y) * (pow(256.0, absf(y)) - 1.0) / 255.0
