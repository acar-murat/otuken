class_name ShowcasePose
extends SkeletonModifier3D
## The home-screen hero comes alive on top of their idle clip: breathing at their own tempo, an
## idle glance around, and every 6-12 s a short move from their story (Asena sniffs the wind and
## howls, Mergen draws his bow, Tepegöz looms, Şulmus shrugs and beckons...). Bones are turned
## about axes of the model (Y up, facing +Z), so it works on every hero's skeleton.
## OTUKEN_FIDGET=<name> repeats one move (tests and screenshots).

## breath period (s), breath (deg), glance (deg), moves
const STYLE := {
	alp = [3.5, 2.0, 10.0, ["flourish", "look", "chest"]],
	asena = [3.0, 2.5, 14.0, ["sniff", "look", "howl"]],
	mergen = [3.5, 1.8, 12.0, ["draw", "scan", "look"]],
	umay = [4.0, 1.6, 8.0, ["bless", "nod", "look"]],
	tepegoz = [5.0, 3.2, 8.0, ["loom", "chest", "look"]],
	albasti = [3.0, 2.0, 16.0, ["flicker", "lean", "look"]],
	sulmus = [2.0, 1.5, 20.0, ["shrug", "beckon", "look"]],
	erlik = [5.0, 2.4, 6.0, ["loom", "raise", "nod"]],
}
## The move a hero greets you with when picked (#30): their signature, from the story.
const INTRO := { alp = "flourish", asena = "howl", mergen = "draw", umay = "bless", tepegoz = "loom", albasti = "lean", sulmus = "beckon", erlik = "raise" }
const LEN := { howl = 2.6, draw = 2.2, loom = 2.8, bless = 2.6, flicker = 1.4, scan = 2.4 }

signal move(name: String)   ## a move starts (the showcase adds its effect)

var hero := "alp"
var intro := false            ## play the greeting first (set when the hero was just picked)
var _t := 0.0
var _last := -1.0
var _next := 3.0
var _move := ""
var _move_t := 0.0
var _move_len := 2.0
var _side := 1.0
var _bag: Array = []
var _forced := OS.get_environment("OTUKEN_FIDGET")


func _process_modification() -> void:
	var sk := get_skeleton()
	if sk == null:
		return
	var now := Time.get_ticks_msec() / 1000.0
	var dt := clampf(now - _last, 0.0, 0.1) if _last >= 0.0 else 0.0
	_last = now
	_t += dt
	var st: Array = STYLE.get(hero, STYLE.alp)
	_tick_move(dt, st)
	var e := 0.0   # the move's envelope: 0 -> 1 -> 0
	var u := 0.0
	if _move != "":
		u = clampf(_move_t / _move_len, 0.0, 1.0)
		e = sin(PI * u)
		e = e * e * (3.0 - 2.0 * e)
	var breath := sin(_t * TAU / float(st[0]))
	var glance := float(st[2]) * (0.7 * sin(_t * 0.41) + 0.3 * sin(_t * 0.93 + 1.3))
	var pitch_spine := -float(st[1]) * breath   # chest rises: lean back a touch
	var pitch_head := float(st[1]) * 0.5 * breath
	var yaw_head := glance
	var roll_spine := 0.0
	var arm_r := Vector3.ZERO   # degrees about model X, Y, Z
	var arm_l := Vector3.ZERO
	var fore_r := Vector3.ZERO
	var fore_l := Vector3.ZERO
	var shrug := 0.0
	match _move:
		"look": yaw_head += 35.0 * e * _side
		"sniff":
			pitch_head -= 14.0 * e + 3.5 * sin(_t * 19.0) * e
		"howl":
			pitch_head -= 38.0 * e
			pitch_spine -= 9.0 * e
		"chest":
			pitch_spine -= 9.0 * e
			shrug += 6.0 * e
		"flourish":
			arm_r += Vector3(-55.0, 0.0, 0.0) * e
			fore_r += Vector3(-30.0, 0.0, 0.0) * e
		"draw":
			arm_l += Vector3(-70.0, 0.0, 0.0) * e
			arm_r += Vector3(-60.0, 20.0, 0.0) * e
			fore_r += Vector3(0.0, -60.0, 0.0) * e
			yaw_head -= 25.0 * e
		"scan": yaw_head += 32.0 * sin(TAU * u) * minf(1.0, e * 3.0)
		"bless":
			arm_r += Vector3(-35.0, 0.0, -25.0) * e
			arm_l += Vector3(-35.0, 0.0, 25.0) * e
			pitch_head -= 12.0 * e
		"nod": pitch_head += 16.0 * e
		"loom":
			pitch_spine += 14.0 * e
			pitch_head -= 10.0 * e
		"lean":
			roll_spine += 10.0 * e * _side
			yaw_head -= 15.0 * e * _side
		"flicker":   # a shapeshifter's shiver: a slow uneasy sway, not a strobe
			roll_spine += 3.0 * sin(_t * 7.0) * e
			yaw_head += 12.0 * sin(_t * 3.1) * e
		"shrug":
			shrug += 14.0 * e * absf(sin(TAU * u * 2.0))
			roll_spine += 5.0 * e * _side
		"beckon":
			arm_l += Vector3(-50.0, 0.0, 0.0) * e
			fore_l += Vector3(-40.0 - 25.0 * sin(_t * 9.0), 0.0, 0.0) * e
			yaw_head += 20.0 * e
		"raise":
			arm_r += Vector3(0.0, 0.0, -45.0) * e
			arm_l += Vector3(0.0, 0.0, 45.0) * e
			pitch_head -= 8.0 * e
	_turn(sk, "spine_03", Vector3(pitch_spine, 0.0, roll_spine))
	_turn(sk, "clavicle_l", Vector3(0.0, 0.0, -shrug))
	_turn(sk, "clavicle_r", Vector3(0.0, 0.0, shrug))
	_turn(sk, "upperarm_r", arm_r)
	_turn(sk, "upperarm_l", arm_l)
	_turn(sk, "lowerarm_r", fore_r)
	_turn(sk, "lowerarm_l", fore_l)
	_turn(sk, "neck_01", Vector3(pitch_head * 0.4, yaw_head * 0.35, 0.0))
	_turn(sk, "head", Vector3(pitch_head * 0.6, yaw_head * 0.65, 0.0))


## Turns a bone by `deg` (about the model's X, Y and Z axes) around its own origin.
func _turn(sk: Skeleton3D, bone: String, deg: Vector3) -> void:
	if deg.is_zero_approx():
		return
	var b := sk.find_bone(bone)
	if b < 0:
		return
	var p := sk.get_bone_parent(b)
	var pg := sk.get_bone_global_pose(p).basis if p >= 0 else Basis.IDENTITY
	var g := sk.get_bone_global_pose(b).basis
	var r := Basis.from_euler(Vector3(deg_to_rad(deg.x), deg_to_rad(deg.y), deg_to_rad(deg.z)))
	sk.set_bone_pose_rotation(b, (pg.inverse() * (r * g)).get_rotation_quaternion())


func _tick_move(dt: float, st: Array) -> void:
	if _move != "":
		_move_t += dt
		if _move_t >= _move_len:
			_move = ""
			_next = _t + (0.6 if _forced != "" else randf_range(6.0, 12.0))
		return
	if _t < _next:
		return
	if _forced != "":
		_move = _forced
	elif intro:
		intro = false
		_move = INTRO.get(hero, "look")
	else:
		if _bag.is_empty():   # every move once before any repeats
			_bag = (st[3] as Array).duplicate()
			_bag.shuffle()
		_move = _bag.pop_back()
	_move_t = 0.0
	_move_len = LEN.get(_move, 1.8)
	_side = -1.0 if randf() < 0.5 else 1.0
	move.emit(_move)
