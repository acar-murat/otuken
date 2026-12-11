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

	var fresh := A.think <= 0.0
	if fresh:
		A.think = randf_range(0.18, 0.3)
		var best: Unit = null
		var bs := INF
		# Blinded by Sirius: sees no one. In a nightmare: only what is close.
		var sight := 0.0 if u.status("blind") else (6.0 if u.status("nightmare") else SIGHT)
		for e in m.units:
			if not e.alive or e.team == u.team:
				continue
			if e.untouchable() or e.status("disguise"):
				continue  # hidden, swallowed, or wearing a friendly face
			if e.pos2().distance_squared_to(e.home) < (0.0 if m.mode == "ffa" else 1.0) * (2.0 * M) * (2.0 * M):
				continue  # do not dive into enemy camps
			var d := u.pos2().distance_to(e.pos2())
			if d > sight:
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

	var t: Unit = A.tgt if A.tgt != null and A.tgt.alive and not A.tgt.untouchable() and not A.tgt.status("disguise") else null
	if u.status("blind"):
		t = null
	if t != null:
		A.seen += dt
	var hp_r := u.hp_frac()
	var dist := u.pos2().distance_to(t.pos2()) if t != null else 0.0
	var ward: Unit = A.ward if A.ward != null and A.ward.alive else null
	var mv := Vector2.ZERO
	var goal := Vector2(INF, INF)
	var pref := PREF[k]

	# Hurt: a healing kit if one is near (or badly hurt and nothing better), else back to camp.
	var kit := m.kits.nearest(u.pos2()) if m.kits != null and hp_r < 0.5 else Vector2(INF, INF)
	if kit.x != INF and (u.pos2().distance_to(kit) < 9.0 or (hp_r < 0.28 and u.pos2().distance_to(kit) < u.pos2().distance_to(u.home))):
		goal = kit
	elif hp_r < 0.28 and k != GameData.Kit.TANK and m.mode != "ffa" and u.pos2().distance_to(u.home) > 2.0 * M:
		goal = u.home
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
		goal = m.goal_for(u, A.off)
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

	var c := { move = mv, fire = false, alt = false, skill = false, skill2 = false, ult = false }
	if t != null:
		# Aim in 3D at the chest, leading moving targets for projectiles; jitter blurs both angles.
		var aim := t.chest()
		if not u.kit.melee:
			var lead: Vector2 = t.vel2 * (dist / u.kit.proj_speed * 0.85)
			aim += Vector3(lead.x, 0.0, lead.y)
		var to := aim - u.eye()
		A.jit += (randf_range(-1.0, 1.0) * u.jitter - A.jit) * minf(1.0, dt * 4.0)
		u.ang = atan2(to.z, to.x) + A.jit
		u.pitch = atan2(to.y, Vector2(to.x, to.z).length()) + A.jit * 0.4
		var rng: float = (u.kit.range + u.r + t.r * 0.6) if u.kit.melee else u.kit.range * 0.92
		c.fire = A.seen > u.react and dist < rng
	elif mv.length_squared() > 0.0001:
		u.ang = rotate_toward(u.ang, atan2(mv.y, mv.x), dt * 8.0)
		u.pitch = move_toward(u.pitch, 0.0, dt)

	# Ability choices are made on think ticks only (a few times a second); the cooldown check is live.
	if fresh or A.abil.is_empty():
		var choice := { alt = false, skill = false, skill2 = false, ult = false }
		_abilities(m, u, choice, t, dist, hp_r)
		A.abil = choice
	c.alt = A.abil.alt and u.alt_t <= 0.0
	c.skill = A.abil.skill and u.skill_t <= 0.0
	c.skill2 = A.abil.skill2 and u.skill2_t <= 0.0
	c.ult = A.abil.ult and u.ult >= 100.0
	return c


## When each hero reaches for each ability. `t` is the foe in sight (or null), `dist` how far.
static func _abilities(m: Match, u: Unit, c: Dictionary, t: Unit, dist: float, hp_r: float) -> void:
	var ready := t != null and u.ai.seen > u.react
	var hurt_allies := m.count_near(u, 15.0, false, 0.5)
	var foes_near := m.count_near(u, 6.0, true)
	match String(u.hero.key):
		"alp":
			c.alt = ready and dist > 4.0 and dist < 16.0
			c.skill = t != null and dist < 3.2 * M and hp_r < 0.85
			c.skill2 = ready and dist > 5.0 and dist < 10.0
			c.ult = foes_near >= 1 and m.count_near(u, 12.0, false) >= 2
		"asena":
			c.alt = ready and dist > 3.0 and dist < 22.0
			c.skill = ready and dist < 10.0
			c.skill2 = ready and dist > 1.7 and dist < 4.8
			c.ult = t != null and dist < 4.2 * M
		"mergen":
			c.alt = t != null and dist < 6.0
			c.skill = ready and dist < 30.0 and not t.status("mark")
			c.skill2 = t != null and (hp_r < 0.4 or dist < 2.5)
			c.ult = ready and u.ai.seen > u.react + 0.3
		"umay":
			c.alt = hp_r < 0.55 or m.count_near(u, 4.4, false, 0.6) > 0
			c.skill = hurt_allies > 0
			c.skill2 = ready and dist < 12.0
			var fallen := 0
			for a in m.units:
				if a.team == u.team and not a.alive and Vector2(a.death_pos.x, a.death_pos.z).distance_to(u.pos2()) < 15.0:
					fallen += 1
			c.ult = fallen >= 1 or m.count_near(u, 6.0, false, 0.5) >= 2 or hp_r < 0.3
		"tepegoz":
			c.alt = ready and dist < 5.5
			c.skill = t != null and hp_r < 0.75 and dist < 8.0
			c.skill2 = t != null and dist < 3.6
			var n := m.count_near(u, 2.3 * M, true)
			c.ult = n >= 2 or (n >= 1 and hp_r < 0.45)
		"albasti":
			c.alt = ready and dist > 1.5 and dist < 4.0
			c.skill = ready and dist < 8.0 and t.kit.id != GameData.Kit.TANK
			c.skill2 = t == null or dist > 9.0
			c.ult = m.count_near(u, 16.0, true) >= 2
		"sulmus":
			c.alt = ready and dist < 9.0
			c.skill = ready and dist < 15.0
			c.skill2 = t != null and hp_r < 0.45
			c.ult = ready and dist < 35.0
		"erlik":
			c.alt = ready and dist < 2.8
			c.skill = t != null
			var low := false
			for a in m.units:
				if a.alive and a.team == u.team and a.hp_frac() < 0.3 and a.pos2().distance_to(u.pos2()) < 15.0:
					low = true
			c.skill2 = low
			c.ult = foes_near >= 2 or hurt_allies >= 2
	c.alt = c.alt and u.alt_t <= 0.0
	c.skill = c.skill and u.skill_t <= 0.0
	c.skill2 = c.skill2 and u.skill2_t <= 0.0
	c.ult = c.ult and u.ult >= 100.0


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
