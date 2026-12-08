class_name Match
extends Node3D
## One 4v4 match on the Ötüken plain: movement, combat, abilities, craters, spirit wolves, the
## capture point and scoring. Main feeds it input every physics frame and draws the HUD from it.

signal feed(text: String, team: int)
signal banner(title: String, sub: String)
signal ended(winner: int)
signal sound(clip: String)
signal shake(amount: float)

const M := GameData.M
const MATCH_TIME := 360.0
const CAPTURE_BASE := 16.0
const CAPTURE_PER_UNIT := 6.0
const SCORE_RATE := 1.4
const SLAM_CRATER := 3.0     ## metres across the bowl, radius
const TRENCH_CRATER := 1.1
const TRENCH_STEP := 2.2

class Proj:
	var pos: Vector3
	var vel: Vector3
	var ang := 0.0
	var speed := 0.0
	var dmg := 0.0
	var r := 0.0
	var max_range := 0.0
	var dist := 0.0
	var team := 0
	var src: Unit
	var pierce := false
	var ghost := false
	var big := false
	var trench_next := 0.0
	var hit := {}
	var node: Node3D
	var key := ""

class SpiritWolf:
	var p: Vector2
	var ang := 0.0
	var life := 0.0
	var bite := 0.0
	var team := 0
	var owner_unit: Unit
	var node: Node3D

var world: World
var fx: Fx
var units: Array[Unit] = []
var player: Unit
var demo := false
var over := false
var winner := -1
var time := 0.0
var prog := 0.0
var owner_team := -1
var score: Array[float] = [0.0, 0.0]
var on_point: Array[int] = [0, 0]

var _projs: Array[Proj] = []
var _wolves: Array[SpiritWolf] = []
var _pool := {}


func setup(w: World, effects: Fx, is_demo: bool, player_hero: Dictionary, difficulty: int) -> void:
	world = w
	fx = effects
	demo = is_demo
	if not demo:
		var s: int = player_hero.side
		player = _spawn(player_hero, s, true, 0, Vector3.ZERO)
		var i := 1
		for h in GameData.side(s):
			if h != player_hero:
				_spawn(h, s, false, i, GameData.ALLY)
				i += 1
		i = 0
		for h in GameData.side(1 - s):
			_spawn(h, 1 - s, false, i, GameData.DIFFICULTY[difficulty])
			i += 1
	else:
		for t in 2:
			var i := 0
			for h in GameData.side(t):
				_spawn(h, t, false, i, GameData.DIFFICULTY[1])
				i += 1
	world.set_point_owner(-1)


func _spawn(h: Dictionary, team: int, is_player: bool, slot: int, skill: Vector3) -> Unit:
	var u := Unit.new()
	add_child(u)
	u.setup(h, team, is_player, skill)
	_place_at_spawn(u, slot)
	units.append(u)
	return u


func _place_at_spawn(u: Unit, slot: int) -> void:
	var s: Vector2 = Steppe.SPAWN[u.team]
	var a := (randf() * 4.0 if slot < 0 else float(slot)) / 4.0 * PI - PI / 2.0 + PI / 8.0
	u.place(s + Vector2(cos(a) * 0.7 * M * (1.0 if u.team == 0 else -1.0), sin(a) * 0.7 * M))


# ------------------------------------------------------------------------------ tick

func step(dt: float, pc: Dictionary) -> void:
	time += dt
	for u in units:
		_update_unit(u, dt, pc)
	_update_wolves(dt)
	_update_projs(dt)
	if not over:
		_update_point(dt)
	tick_visuals(dt)


func tick_visuals(dt: float) -> void:
	fx.tick(dt)
	for u in units:
		u.sync_visuals(time)
	for p in _projs:
		p.node.global_position = p.pos
	for w in _wolves:
		w.node.global_position = Vector3(w.p.x, Steppe.height(w.p.x, w.p.y) + absf(sin(time * 14.0 + w.p.x)) * 0.12, w.p.y)
		w.node.rotation.y = atan2(-cos(w.ang), -sin(w.ang))


func _update_unit(u: Unit, dt: float, pc: Dictionary) -> void:
	if not u.alive:
		u.respawn -= dt
		if u.respawn <= 0.0:
			u.set_alive(true)
			u.hp = u.max_hp
			u.invuln = 1.5
			_place_at_spawn(u, -1)
			if u.ai != null:
				u.ai.tgt = null
		return
	u.fire_t -= dt
	u.skill_t -= dt
	u.stun -= dt
	u.shield_t -= dt
	u.invuln -= dt
	u.ult = minf(100.0, u.ult + dt * 0.9)
	if u.pos2().distance_to(Steppe.SPAWN[u.team]) < Steppe.SPAWN_R:
		_heal(null, u, 70.0 * dt)
	if u.kit.aura > 0.0:
		for a in units:
			if a.alive and a.team == u.team and a.pos2().distance_to(u.pos2()) < 1.7 * M:
				_heal(u, a, u.kit.aura * dt * (0.5 if a == u else 1.0))

	var c: Dictionary = _from_player(u, pc) if u.is_player and u.ai == null else Brain.think(self, u, dt)
	if u.stun > 0.0:
		c = { move = Vector2.ZERO, fire = false, skill = false, ult = false }

	if u.dashing:
		u.move_ground(u.dash_vel, dt)
		u.dash_t -= dt
		for e in units:
			if not e.alive or e.team == u.team or u.dash_hit.has(e):
				continue
			if e.pos2().distance_to(u.pos2()) < u.r + e.r + 0.15:
				u.dash_hit[e] = true
				_damage(u, e, 55.0, u.pos2() - u.dash_vel)
		if u.dash_t <= 0.0:
			u.dashing = false
	else:
		var sp: float = u.kit.speed * (0.6 if u.shield_t > 0.0 else 1.0)
		var target: Vector2 = c.move * sp
		u.move_ground(u.vel2 + (target - u.vel2) * minf(1.0, dt * 12.0), dt)
	if c.fire and u.stun <= 0.0:
		_try_fire(u)
	if c.skill:
		_try_skill(u)
	if c.ult:
		_try_ult(u)


func _from_player(u: Unit, p: Dictionary) -> Dictionary:
	var mv: Vector2 = p.get("move", Vector2.ZERO)
	var moving := mv.length_squared() > 0.01
	if p.get("has_aim", false):
		u.ang = p.aim
	elif p.get("auto_aim", false):
		var f := nearest_foe(u, (u.kit.range + 1.6 * M) if u.kit.melee else u.kit.range)
		if f != null:
			u.ang = atan2(f.pos2().y - u.pos2().y, f.pos2().x - u.pos2().x)
		elif moving:
			u.ang = atan2(mv.y, mv.x)
	elif moving:
		u.ang = atan2(mv.y, mv.x)
	return { move = mv, fire = p.get("fire", false), skill = p.get("skill", false), ult = p.get("ult", false) }


# ------------------------------------------------------------------------------ combat

func nearest_foe(u: Unit, max_range: float) -> Unit:
	var best: Unit = null
	var bd := max_range
	for e in units:
		if not e.alive or e.team == u.team:
			continue
		var d := u.pos2().distance_to(e.pos2())
		if d < bd and world.line_of_sight(u.chest(), e.chest()):
			bd = d
			best = e
	return best


func count_near(u: Unit, radius: float, foes: bool, below := 2.0) -> int:
	var n := 0
	for a in units:
		if not a.alive or a == u:
			continue
		if (a.team == u.team) == foes:
			continue
		if a.pos2().distance_to(u.pos2()) < radius and a.hp_frac() < below:
			n += 1
	return n


func _heal(src: Unit, t: Unit, amt: float) -> void:
	if not t.alive or amt <= 0.0:
		return
	var a := minf(amt, t.max_hp - t.hp)
	if a <= 0.0:
		return
	t.hp += a
	if src != null:
		src.healed += a
		src.ult = minf(100.0, src.ult + a / 5.0)


func _damage(src: Unit, t: Unit, amt: float, from: Vector2) -> void:
	if not t.alive or t.invuln > 0.0 or t.team == src.team:
		return
	amt *= src.dmg_mul
	if t.shield_t > 0.0 and t.kit.id == GameData.Kit.TANK and _ang_diff(atan2(from.y - t.pos2().y, from.x - t.pos2().x), t.ang) < 1.25:
		amt *= 0.15
		fx.ring(t.pos2() + t.dir2() * t.r * 1.9, 0.1, 0.5, 0.2, Color(0.94, 0.9, 0.82))
	t.hp -= amt
	src.dealt += amt
	src.ult = minf(100.0, src.ult + amt / 6.0)
	if not fx.effect("hit", t.chest(), 0.6):
		fx.burst(t.chest(), src.hero.color, 3, 3.5)
	if src.is_player:
		fx.text(t.global_position + Vector3(0, 2.6, 0), str(roundi(amt)), Color(0.94, 0.9, 0.82))
		sound.emit("hit")
	if t.is_player:
		fx.text(t.global_position + Vector3(0, 2.6, 0), str(roundi(amt)), Color(1.0, 0.48, 0.4))
		shake.emit(0.25)
		sound.emit("hurt")
	if t.hp <= 0.0:
		_kill(t, src)


func _kill(t: Unit, src: Unit) -> void:
	t.deaths += 1
	t.hp = 0.0
	t.respawn = 5.0 if t.is_player else 6.0
	t.dashing = false
	t.shield_t = 0.0
	t.stun = 0.0
	if not fx.effect("death", t.chest()):
		fx.burst(t.chest(), GameData.TEAM_COLOR[t.team], 14, 6.0)
		fx.burst(t.chest(), t.hero.color, 8, 4.5)
	fx.ring(t.pos2(), 0.3, 2.0, 0.5, GameData.TEAM_COLOR[t.team])
	t.set_alive(false)
	src.kills += 1
	src.ult = minf(100.0, src.ult + 10.0)
	feed.emit("%s defeated %s" % [src.hero.name, t.hero.name], src.team)
	if src.is_player:
		sound.emit("kill")


static func _ang_diff(a: float, b: float) -> float:
	return absf(wrapf(a - b, -PI, PI))


func _shoot(u: Unit, ang: float, dmg: float, speed: float, max_range: float, rad: float, pierce := false, ghost := false, big := false) -> void:
	var p := Proj.new()
	var d := Vector2(cos(ang), sin(ang))
	p.ang = ang
	p.speed = speed
	p.dmg = dmg
	p.r = rad
	p.max_range = max_range
	p.vel = Vector3(d.x, 0, d.y) * speed
	p.pos = u.chest() + Vector3(d.x, 0, d.y) * (u.r + 0.1)
	p.team = u.team
	p.src = u
	p.pierce = pierce
	p.ghost = ghost
	p.big = big
	p.trench_next = TRENCH_STEP
	p.key = "%s|%s" % [u.hero.key, big]
	p.node = _take_proj_node(u, big, p.key)
	p.node.global_position = p.pos
	p.node.rotation.y = atan2(-d.x, -d.y)
	_projs.append(p)


func _take_proj_node(u: Unit, big: bool, key: String) -> Node3D:
	if _pool.has(key) and not _pool[key].is_empty():
		var n: Node3D = _pool[key].pop_back()
		n.visible = true
		return n
	var holder := Node3D.new()
	add_child(holder)
	var c: Color = u.hero.color
	if big:
		Props.box(holder, Vector3.ZERO, Vector3(0.2, 0.2, 1.3) * M, c.lerp(Color.WHITE, 0.5), Vector3.ZERO, false)
	elif u.kit.id == GameData.Kit.ARCHER:
		Props.box(holder, Vector3.ZERO, Vector3(0.04, 0.04, 0.38) * M, c, Vector3.ZERO, false)
	else:
		Props.sphere(holder, Vector3.ZERO, Vector3.ONE * 0.2 * M, c, Vector3.ZERO, false)
	return holder


func _release(p: Proj) -> void:
	p.node.visible = false
	if not _pool.has(p.key):
		_pool[p.key] = []
	_pool[p.key].append(p.node)


func _try_fire(u: Unit) -> void:
	if u.fire_t > 0.0:
		return
	var k := u.kit
	u.fire_t = k.fire_cd
	if k.melee:
		fx.swing(u.pos2(), u.ang, k.arc, k.range + u.r, 0.15, u.hero.color)
		for e in units:
			if not e.alive or e.team == u.team:
				continue
			var d := u.pos2().distance_to(e.pos2())
			if d > k.range + u.r + e.r * 0.6:
				continue
			if d > u.r + e.r + 0.1 and _ang_diff(atan2(e.pos2().y - u.pos2().y, e.pos2().x - u.pos2().x), u.ang) > k.arc / 2.0:
				continue
			if not world.line_of_sight(u.chest(), e.chest()):
				continue
			_damage(u, e, k.damage, u.pos2())
		if u.is_player:
			sound.emit("swing")
	else:
		_shoot(u, u.ang, k.damage, k.proj_speed, k.range, k.proj_radius)
		if u.is_player:
			sound.emit("orb" if k.id == GameData.Kit.HEALER else "bow")


func _try_skill(u: Unit) -> void:
	if u.skill_t > 0.0 or not u.alive:
		return
	u.skill_t = u.kit.skill_cd
	match int(u.kit.id):
		GameData.Kit.TANK:
			u.shield_t = 3.0
		GameData.Kit.WOLF:
			u.dashing = true
			u.dash_t = 0.22
			u.dash_vel = u.dir2() * 11.5 * M
			u.dash_hit.clear()
			u.invuln = maxf(u.invuln, 0.18)
		GameData.Kit.ARCHER:
			for i in range(-2, 3):
				_shoot(u, u.ang + i * 0.12, 28.0, 10.0 * M, 5.8 * M, 0.08 * M)
		GameData.Kit.HEALER:
			for a in units:
				if a.alive and a.team == u.team and a.pos2().distance_to(u.pos2()) < 2.4 * M:
					_heal(u, a, 90.0)
					fx.burst(a.chest(), u.hero.color, 4, 2.5)
			if not fx.effect("heal", u.global_position):
				fx.ring(u.pos2(), 0.3, 2.4 * M, 0.45, u.hero.color)
	if u.is_player:
		sound.emit("skill")


func _try_ult(u: Unit) -> void:
	if u.ult < 100.0 or not u.alive or u.stun > 0.0:
		return
	u.ult = 0.0
	feed.emit("%s called %s" % [u.hero.name, u.hero.ult], u.team)
	if u.is_player:
		sound.emit("ult")
		banner.emit(u.hero.ult, u.hero.name)
	match int(u.kit.id):
		GameData.Kit.TANK:
			# Ground slam: the earth caves in around the hero.
			world.dig(u.pos2().x, u.pos2().y, SLAM_CRATER)
			fx.dirt(u.global_position, SLAM_CRATER)
			fx.ring(u.pos2(), 0.5, 2.6 * M, 0.5, u.hero.color, 0.3)
			sound.emit("boom")
			for e in units:
				if not e.alive or e.team == u.team:
					continue
				var d := e.pos2() - u.pos2()
				if d.length() > 2.5 * M:
					continue
				e.stun = 1.6
				e.velocity.y = 6.0
				e.global_position += Vector3(d.normalized().x, 0, d.normalized().y) * 0.8 * M
				_damage(u, e, 70.0, u.pos2())
			if player != null and player.pos2().distance_to(u.pos2()) < 7.0 * M:
				shake.emit(0.7)
		GameData.Kit.WOLF:
			for i in 3:
				var a := u.ang + (i - 1) * 0.7
				var w := SpiritWolf.new()
				w.team = u.team
				w.owner_unit = u
				w.p = u.pos2() + Vector2(cos(a), sin(a)) * 0.3 * M
				w.ang = a
				w.life = 7.0
				w.node = _build_wolf(u.hero.color)
				_wolves.append(w)
			fx.ring(u.pos2(), 0.2, 1.2 * M, 0.4, u.hero.color)
		GameData.Kit.ARCHER:
			_shoot(u, u.ang, 170.0, 15.0 * M, 29.0 * M, 0.14 * M, true, true, true)
		GameData.Kit.HEALER:
			for a in units:
				if a.alive and a.team == u.team and a.pos2().distance_to(u.pos2()) < 3.3 * M:
					a.hp = a.max_hp
					a.invuln = 3.0
					fx.burst(a.chest(), u.hero.color, 8, 3.5)
			if not fx.effect("wings", u.global_position):
				fx.ring(u.pos2(), 0.6, 3.3 * M, 0.7, u.hero.color, 0.3)


func _build_wolf(c: Color) -> Node3D:
	var t := Node3D.new()
	add_child(t)
	var m := Node3D.new()
	m.scale = Vector3.ONE * M
	m.rotation.y = PI
	t.add_child(m)
	var spirit := c.lerp(Color.WHITE, 0.35)
	Props.capsule(m, Vector3(0, 0.22, 0), 0.08, 0.4, spirit, Vector3(90, 0, 0), false)
	Props.sphere(m, Vector3(0, 0.3, 0.2), Vector3.ONE * 0.15, spirit, Vector3.ZERO, false)
	Props.box(m, Vector3(0, 0.28, 0.3), Vector3(0.07, 0.06, 0.12), spirit, Vector3.ZERO, false)
	return t


# ------------------------------------------------------------------------------ world

func _update_wolves(dt: float) -> void:
	for i in range(_wolves.size() - 1, -1, -1):
		var w := _wolves[i]
		w.life -= dt
		w.bite -= dt
		if w.life <= 0.0:
			fx.burst(Vector3(w.p.x, Steppe.height(w.p.x, w.p.y) + 0.5, w.p.y), w.owner_unit.hero.color, 5, 2.5)
			w.node.queue_free()
			_wolves.remove_at(i)
			continue
		var best: Unit = null
		var bd := 9.0 * M
		for e in units:
			if not e.alive or e.team == w.team:
				continue
			var d := e.pos2().distance_to(w.p)
			if d < bd:
				bd = d
				best = e
		if best == null:
			continue
		w.ang = rotate_toward(w.ang, atan2(best.pos2().y - w.p.y, best.pos2().x - w.p.x), dt * 10.0)
		if bd > best.r + 0.2:
			w.p = Steppe.clamp_to_field(w.p + Vector2(cos(w.ang), sin(w.ang)) * 2.9 * M * dt, 0.2)
		elif w.bite <= 0.0:
			w.bite = 0.45
			_damage(w.owner_unit, best, 14.0, w.p)


func _update_projs(dt: float) -> void:
	for i in range(_projs.size() - 1, -1, -1):
		var p := _projs[i]
		var from := p.pos
		var to := p.pos + p.vel * dt
		p.dist += p.speed * dt
		var dead := p.dist > p.max_range or absf(to.x) > Steppe.HX + 3.0 or absf(to.z) > Steppe.HZ + 3.0
		if not dead and not p.ghost:
			var hit := world.ray_world(from, to)
			if not hit.is_empty():
				fx.burst(hit.position, Color(0.6, 0.55, 0.45), 3, 2.0)
				dead = true
				to = hit.position
		if not dead:
			var a2 := Vector2(from.x, from.z)
			var b2 := Vector2(to.x, to.z)
			for u in units:
				if not u.alive or u.team == p.team or p.hit.has(u):
					continue
				var y0 := u.global_position.y - 0.2
				if p.pos.y < y0 or p.pos.y > y0 + 2.4:
					continue  # passes over a hero standing in a crater, or under one on a mound
				var closest := Geometry2D.get_closest_point_to_segment(u.pos2(), a2, b2)
				if closest.distance_to(u.pos2()) < u.r + p.r:
					_damage(p.src, u, p.dmg, Vector2(from.x, from.z))
					if p.pierce:
						p.hit[u] = true
					else:
						dead = true
						break
		if p.big and not dead:
			# The Arrow of Tengri ploughs a trench along its whole flight.
			while p.dist >= p.trench_next:
				var t := Vector2(to.x, to.z)
				if absf(t.x) < Steppe.HX - 1.0 and absf(t.y) < Steppe.HZ - 1.0:
					world.dig(t.x, t.y, TRENCH_CRATER)
					fx.burst(Vector3(t.x, Steppe.height(t.x, t.y) + 0.3, t.y), Color(0.38, 0.27, 0.17), 6, 4.0)
				p.trench_next += TRENCH_STEP
		p.pos = to
		if dead:
			_release(p)
			_projs.remove_at(i)


func _update_point(dt: float) -> void:
	on_point[0] = 0
	on_point[1] = 0
	for u in units:
		if u.alive and u.pos2().distance_to(Steppe.POINT) < Steppe.POINT_R:
			on_point[u.team] += 1
	var was := owner_team
	var n0 := on_point[0]
	var n1 := on_point[1]
	if n0 > 0 and n1 == 0:
		prog = minf(100.0, prog + dt * (CAPTURE_BASE + CAPTURE_PER_UNIT * n0))
	elif n1 > 0 and n0 == 0:
		prog = maxf(-100.0, prog - dt * (CAPTURE_BASE + CAPTURE_PER_UNIT * n1))
	elif n0 == 0 and n1 == 0:
		var home := 100.0 if owner_team == 0 else (-100.0 if owner_team == 1 else 0.0)
		prog = move_toward(prog, home, 12.0 * dt)
	if prog >= 100.0:
		owner_team = 0
	elif prog <= -100.0:
		owner_team = 1
	if owner_team != was:
		feed.emit("%s took the Kut Tree" % GameData.TEAM_NAME[owner_team], owner_team)
		world.set_point_owner(owner_team)
		if player != null:
			var ours := owner_team == player.team
			banner.emit("Tree taken" if ours else "Tree lost", "Hold it to raise your claim" if ours else "Stand under the branches to win it back")
			sound.emit("cap")
		fx.ring(Steppe.POINT, 0.5, Steppe.POINT_R + 1.0, 0.8, GameData.TEAM_COLOR[owner_team], 0.3)
	if owner_team >= 0:
		var cap := 99.0 if on_point[1 - owner_team] > 0 else 100.0
		if score[owner_team] < cap:
			score[owner_team] = minf(cap, score[owner_team] + dt * SCORE_RATE)
		if score[owner_team] >= 100.0:
			_end(owner_team)
	if not over and time >= MATCH_TIME:
		_end(owner_team if score[0] == score[1] else (0 if score[0] > score[1] else 1))


func _end(w: int) -> void:
	if over:
		return
	over = true
	winner = w
	ended.emit(w)
