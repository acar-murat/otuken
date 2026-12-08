class_name Brain
extends RefCounted
## Bot behaviour: pick the closest visible foe (weak ones first), keep the range that suits the
## kit, strafe, fall back to camp when hurt, otherwise contest the Kut Tree. Healers shadow the most
## wounded ally. Movement toward goals follows Recast navigation paths over the (changing) ground.

const M := GameData.M
const SIGHT := 7.6 * M
const PREF: Array[float] = [0.26 * M, 0.2 * M, 3.6 * M, 2.9 * M]


static func think(m: Match, u: Unit, dt: float) -> Dictionary:
	var A := u.ai
	var k: int = u.kit.id
	A.think -= dt
	A.strafe_t -= dt
	A.off_t -= dt
	if A.strafe_t <= 0.0:
		A.strafe = -A.strafe
		A.strafe_t = randf_range(0.7, 1.8)
	if A.off_t <= 0.0:
		A.off_t = randf_range(3.0, 6.0)
		A.off = Vector2(randf_range(-0.9, 0.9), randf_range(-0.9, 0.9)) * M

	if A.think <= 0.0:
		A.think = randf_range(0.18, 0.3)
		var best: Unit = null
		var bs := INF
		for e in m.units:
			if not e.alive or e.team == u.team:
				continue
			if e.pos2().distance_squared_to(Steppe.SPAWN[e.team]) < (2.0 * M) * (2.0 * M):
				continue  # do not dive into enemy camps
			var d := u.pos2().distance_to(e.pos2())
			if d > SIGHT:
				continue
			var s := d - (1.2 * M if e.hp_frac() < 0.4 else 0.0)
			if s < bs and m.world.line_of_sight(u.chest(), e.chest()):
				bs = s
				best = e
		if best != A.tgt:
			A.tgt = best
			A.seen = 0.0
		if k == GameData.Kit.HEALER:
			var w: Unit = null
			var wr := 2.0
			for a in m.units:
				if not a.alive or a.team != u.team or a == u:
					continue
				var rr := a.hp_frac() - (0.08 if a.is_player else 0.0)
				if u.pos2().distance_to(a.pos2()) < 11.0 * M and rr < wr:
					wr = rr
					w = a
			A.ward = w

	var t: Unit = A.tgt if A.tgt != null and A.tgt.alive else null
	if t != null:
		A.seen += dt
	var hp_r := u.hp_frac()
	var dist := u.pos2().distance_to(t.pos2()) if t != null else 0.0
	var ward: Unit = A.ward if A.ward != null and A.ward.alive else null
	var mv := Vector2.ZERO
	var goal := Vector2(INF, INF)
	var pref := PREF[k]

	if hp_r < 0.28 and k != GameData.Kit.TANK and u.pos2().distance_to(Steppe.SPAWN[u.team]) > 2.0 * M:
		goal = Steppe.SPAWN[u.team]
	elif t != null:
		var dir := (t.pos2() - u.pos2()) / maxf(dist, 0.001)
		if dist > pref + 0.5 * M:
			mv = _nav_dir(m, u, t.pos2(), dt) if dist > 4.0 else dir
		elif dist < pref - 0.7 * M:
			mv = -dir
		var sw := 0.35 if (k == GameData.Kit.TANK or k == GameData.Kit.WOLF) else 0.8
		mv += Vector2(-dir.y, dir.x) * (A.strafe * sw)
		if k == GameData.Kit.HEALER and ward != null and u.pos2().distance_to(ward.pos2()) > 1.8 * M:
			mv = mv * 0.4 + _nav_dir(m, u, ward.pos2(), dt)
	elif k == GameData.Kit.HEALER and ward != null and u.pos2().distance_to(ward.pos2()) > 1.6 * M and ward.hp_frac() < 0.95:
		goal = ward.pos2()
	else:
		goal = Steppe.POINT + A.off
	if goal.x != INF and u.pos2().distance_to(goal) > 0.24 * M:
		mv = _nav_dir(m, u, goal, dt)

	# Unstick: if we meant to move but barely did, wander off at a random angle for a moment.
	A.chk -= dt
	if A.chk <= 0.0:
		A.chk = 0.5
		if u.pos2().distance_to(A.last) < 0.14 * M and mv.length() > 0.5 and t == null:
			A.un_t = 0.7
			A.un_a = randf() * TAU
			A.path = PackedVector3Array()
		A.last = u.pos2()
	if A.un_t > 0.0:
		A.un_t -= dt
		mv = Vector2(cos(A.un_a), sin(A.un_a))
	if mv.length() > 1.0:
		mv = mv.normalized()

	var c := { move = mv, fire = false, skill = false, ult = false }
	if t != null:
		var aim := t.pos2()
		if not u.kit.melee:
			aim += t.vel2 * (dist / u.kit.proj_speed * 0.85)
		A.jit += (randf_range(-1.0, 1.0) * u.jitter - A.jit) * minf(1.0, dt * 4.0)
		u.ang = atan2(aim.y - u.pos2().y, aim.x - u.pos2().x) + A.jit
		var rng: float = (u.kit.range + u.r + t.r * 0.6) if u.kit.melee else u.kit.range * 0.92
		c.fire = A.seen > u.react and dist < rng
	elif mv.length_squared() > 0.0001:
		u.ang = rotate_toward(u.ang, atan2(mv.y, mv.x), dt * 8.0)

	if u.skill_t <= 0.0:
		match k:
			GameData.Kit.TANK: c.skill = t != null and dist < 3.2 * M and hp_r < 0.85
			GameData.Kit.WOLF: c.skill = t != null and dist > 0.9 * M and dist < 2.5 * M and A.seen > u.react
			GameData.Kit.ARCHER: c.skill = t != null and dist < 4.8 * M and A.seen > u.react
			GameData.Kit.HEALER: c.skill = hp_r < 0.55 or m.count_near(u, 2.4 * M, false, 0.6) > 0
	if u.ult >= 100.0:
		match k:
			GameData.Kit.TANK:
				var n := m.count_near(u, 2.3 * M, true)
				c.ult = n >= 2 or (n >= 1 and hp_r < 0.45)
			GameData.Kit.WOLF: c.ult = t != null and dist < 4.2 * M
			GameData.Kit.ARCHER: c.ult = t != null and A.seen > u.react + 0.3
			GameData.Kit.HEALER: c.ult = m.count_near(u, 3.2 * M, false, 0.5) >= 2 or hp_r < 0.3
	return c


## Direction toward `goal` along the navigation mesh; straight at it while no mesh is baked.
static func _nav_dir(m: Match, u: Unit, goal: Vector2, dt: float) -> Vector2:
	var A := u.ai
	A.path_t -= dt
	var stale := A.path_goal.distance_to(goal) > 1.5 or A.path_t <= 0.0 \
		or A.path_nav_version != m.world.nav_version or A.path_i >= A.path.size()
	if stale:
		A.path = m.world.path(u.global_position, Vector3(goal.x, Steppe.height(goal.x, goal.y), goal.y))
		A.path_i = 1
		A.path_goal = goal
		A.path_t = 0.6
		A.path_nav_version = m.world.nav_version
	while A.path_i < A.path.size() and Vector2(A.path[A.path_i].x, A.path[A.path_i].z).distance_to(u.pos2()) < 0.6:
		A.path_i += 1
	if A.path_i < A.path.size():
		var p := A.path[A.path_i]
		var d := Vector2(p.x, p.z) - u.pos2()
		if d.length_squared() > 0.0001:
			return d.normalized()
	var g := goal - u.pos2()
	return g.normalized() if g.length_squared() > 0.0001 else Vector2.ZERO
