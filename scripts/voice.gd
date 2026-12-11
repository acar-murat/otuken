class_name Voice
extends Node3D
## Voice chat in player rooms and matches. The microphone is read through a muted "Mic" bus,
## brought down to 12 kHz mono and coded as 8-bit mu-law (12 kB/s while talking, nothing when
## silent). Packets go through Net (the host relays them, only to those in range). Each voice
## plays from its speaker's hero in 3D, so in a match you hear people near you and from where
## they stand; group mates and the lobby are heard as if beside you.
## Push to talk: hold V on a computer, tap the mic button on a phone. Open mic sends while you
## are louder than the room. Nothing is recorded or kept.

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
var _told := ""                   ## the mic state last sent to the host
var sent := 0                      ## packets sent (for the test log)
var heard := 0                     ## packets received


func _ready() -> void:
	net.voice_in.connect(_on_voice)


## Starts or stops the microphone to match the setting. Phones ask for permission once.
func refresh() -> void:
	var want := Settings.voice_mode != "off" and net.active() and not mic_failed \
		and OS.get_environment("OTUKEN_VOICE_TEST") == ""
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
			AudioServer.add_bus_effect(bus, AudioEffectCapture.new())
			AudioServer.set_bus_mute(bus, true)   # never play your own voice back
		_capture = AudioServer.get_bus_effect(bus, 0) as AudioEffectCapture
		_mic = AudioStreamPlayer.new()
		_mic.stream = AudioStreamMicrophone.new()
		_mic.bus = "Mic"
		add_child(_mic)
		_mic.play()
		_mic_wait = 0.0
		_mic_frames = 0
	elif not want and _mic != null:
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
		pl.volume_db = linear_to_db(maxf(Settings.voice_volume, 0.001)) + 4.0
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
	if not net.active() or Settings.voice_mode == "off":
		return
	var loud := 0.0
	for f in frames:
		loud = maxf(loud, absf(f.x + f.y) * 0.5)
	if Settings.voice_mode == "open":
		_hang = HANG if loud > OPEN_GATE else _hang - dt
		talking = _hang > 0.0
	else:
		talking = ptt_down
	if not talking:
		_out.clear()
		return
	my_level = maxf(my_level, clampf(loud * 4.0, 0.0, 1.0))
	# down to RATE with a box filter: average the input samples that fall in each output sample
	var step := AudioServer.get_mix_rate() / RATE
	for f in frames:
		_acc += (f.x + f.y) * 0.5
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
