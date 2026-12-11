class_name Tutorial
extends RefCounted
## The practice round for new players (#37): your hero on the first map's field, bots that stand
## still, and one step at a time: move, look, jump, attack, the three abilities, the ultimate, a
## takedown. Each step says how on a phone and on a computer and ends when you have done it.
## Skippable at any time, replayable from Settings → Game.

const STEPS := ["move", "look", "jump", "fire", "alt", "skill", "skill2", "ult", "takedown", "done"]

var step := 0
var t := 0.0                  ## seconds in this step
var _from := Vector2.ZERO     ## where the player started the step
var _yaw0 := 0.0
var _turned := 0.0
var _hits := 0
var _uses0 := 0
var _kills0 := 0
var dummy: Unit


func key() -> String:
	return STEPS[step]


func finished() -> bool:
	return key() == "done"


## How far along the current step is, 0 .. 1 (drawn as a bar under the prompt).
var progress := 0.0


func begin(m: Match) -> void:
	step = 0
	# your own side's bots wait in a row behind you, out of the way of the view
	var p := m.player
	var aim := p.aim_dir()
	var fwd := Vector2(aim.x, aim.z).normalized()
	var side := Vector2(-fwd.y, fwd.x)
	var i := 0
	for u in m.units:
		if u != p and u.team == p.team:
			var at := p.pos2() - fwd * 6.0 + side * (i - 1.5) * 2.2
			u.global_position = Vector3(at.x, Steppe.height(at.x, at.y) + 0.2, at.y)
			i += 1
	_enter(m)


func on_hit() -> void:
	_hits += 1


func update(m: Match, screen: GameScreen, dt: float) -> void:
	if finished():
		return
	t += dt
	var p := m.player
	if not p.alive:
		return
	match key():
		"move":
			progress = clampf(p.pos2().distance_to(_from) / 8.0, 0.0, 1.0)
		"look":
			_turned += absf(wrapf(screen.look_yaw - _yaw0, -PI, PI))
			_yaw0 = screen.look_yaw
			progress = clampf(_turned / 4.0, 0.0, 1.0)
		"jump":
			progress = 1.0 if p.velocity.y > 1.5 and not p.is_on_floor() else progress
		"fire":
			_keep_dummy(m)
			progress = clampf(_hits / 3.0, 0.0, 1.0)
		"alt", "skill", "skill2", "ult":
			if key() == "ult":
				p.ult = maxf(p.ult, 100.0 if t < 0.2 or _used(m) == _uses0 else p.ult)
			_keep_dummy(m)
			progress = 1.0 if _used(m) > _uses0 else 0.0
		"takedown":
			_keep_dummy(m)
			progress = 1.0 if p.kills > _kills0 else clampf(1.0 - dummy.hp / dummy.max_hp, 0.0, 0.95) if dummy != null else 0.0
	if OS.get_environment("OTUKEN_TUTORIAL") == "walk" and t > 3.0:
		progress = 1.0   # tests: walk through every step for screenshots
	if progress >= 1.0 and t > 0.6:
		step += 1
		_enter(m)
		m.sound.emit("cap")


func _enter(m: Match) -> void:
	t = 0.0
	progress = 0.0
	var p := m.player
	_from = p.pos2()
	_turned = 0.0
	_hits = 0
	_kills0 = p.kills
	_uses0 = _used(m)
	Log.i("tutorial", "step %d: %s" % [step + 1, key()])
	if key() == "takedown" and dummy != null and dummy.alive:
		dummy.hp = dummy.max_hp * 0.35   # a short fight: the point is to see a takedown


func _used(m: Match) -> int:
	return int(m.uses.get("%s:%s" % [m.player.hero.key, key()], 0))


## An enemy that stands a few metres in front of you while you practise on it.
func _keep_dummy(m: Match) -> void:
	var p := m.player
	if dummy == null or not is_instance_valid(dummy) or not dummy.alive:
		dummy = null
		for u in m.units:
			if u.alive and u.team != p.team:
				dummy = u
				break
		if dummy == null:
			return
		var aim := p.aim_dir()
		var fwd := Vector2(aim.x, aim.z).normalized()
		var at := p.pos2() + fwd * 7.0
		dummy.global_position = Vector3(at.x, Steppe.height(at.x, at.y) + 0.2, at.y)
		dummy.velocity = Vector3.ZERO
	if dummy.pos2().distance_to(p.pos2()) > 25.0:
		dummy = null   # wandered off or knocked away: bring another next frame
