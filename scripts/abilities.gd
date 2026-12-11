class_name Abilities
extends RefCounted

const SWALLOW_TIME := 2.0   ## Tepegöz's Toll of Sheep: seconds inside the giant
## What every hero's alt fire, two skills and ultimate do, and the lasting effects they leave:
## zones on the ground, tethers, swallowed enemies, riders, comets on their way down, status
## effects ticking on heroes. Names, texts and cooldowns live in AbilityData; passives that change
## damage are applied in Match._damage and Match._kill.

const M := GameData.M

const GOLD := Color(1.0, 0.78, 0.35)
const STAR := Color(0.75, 0.88, 1.0)
const NIGHT := Color(0.45, 0.12, 0.35)
const CURSE := Color(0.62, 0.38, 1.0)
const TAMU := Color(1.0, 0.32, 0.18)
const COPPER := Color(0.95, 0.52, 0.22)
const EARTH := Color(0.42, 0.31, 0.2)
const LIFE := Color(1.0, 0.93, 0.7)


# ------------------------------------------------------------------ picking targets

## The hero (foe or ally) closest to where `u` is looking, within `max_d` metres and `cone` radians.
static func pick(m: Match, u: Unit, foes: bool, max_d: float, cone: float) -> Unit:
	var best: Unit = null
	var ba := cone
	var aim := u.aim_dir()
	for e in m.units:
		if not e.alive or e == u or (e.team != u.team) != foes:
			continue
		if foes and e.untouchable():
			continue
		var to := e.chest() - u.eye()
		if to.length() > max_d:
			continue
		var a := aim.angle_to(to)
		if a < ba and m.world.line_of_sight(u.eye(), e.chest()):
			ba = a
			best = e
	return best


static func _foes_in(m: Match, u: Unit, at: Vector2, radius: float) -> Array[Unit]:
	var out: Array[Unit] = []
	for e in m.units:
		if e.alive and e.team != u.team and not e.untouchable() and e.pos2().distance_to(at) < radius:
			out.append(e)
	return out


static func _allies_in(m: Match, u: Unit, at: Vector2, radius: float) -> Array[Unit]:
	var out: Array[Unit] = []
	for a in m.units:
		if a.alive and a.team == u.team and a.pos2().distance_to(at) < radius:
			out.append(a)
	return out


## Foes in front of `u`: within `radius` and `half` radians of where they face.
static func _foes_ahead(m: Match, u: Unit, radius: float, half: float) -> Array[Unit]:
	var out: Array[Unit] = []
	for e in _foes_in(m, u, u.pos2(), radius):
		var d := e.pos2() - u.pos2()
		if d.length() < u.r + e.r or Match._ang_diff(atan2(d.y, d.x), u.ang) < half:
			if m.world.line_of_sight(u.chest(), e.chest()):
				out.append(e)
	return out


static func _ground(p: Vector2, lift := 0.05) -> Vector3:
	return Vector3(p.x, Steppe.height(p.x, p.y) + lift, p.y)


# ------------------------------------------------------------------ alt fire, skills

## Uses an ability. Returns false when it could not be used (no target), so no cooldown starts.
static func use(m: Match, u: Unit, slot: String) -> bool:
	match slot:
		"alt": return _alt(m, u)
		"skill": return _skill(m, u)
		"skill2": return _skill2(m, u)
	return false


static func _alt(m: Match, u: Unit) -> bool:
	var col: Color = u.hero.color
	match String(u.hero.key):
		"alp":   # Short Axe: thrown in an arc
			m.shoot(u, (u.aim_dir() + Vector3(0, 0.1, 0)).normalized(), 50.0, 21.0, 32.0, 0.22, "axe")
		"asena":   # Sling
			m.shoot(u, u.aim_dir(), 20.0, 34.0, 26.0, 0.1, "stone")
		"mergen":   # Hunter's Snare: lobbed, sets where it lands
			m.shoot(u, (u.aim_dir() + Vector3(0, 0.2, 0)).normalized(), 0.0, 15.0, 24.0, 0.12, "snare")
		"umay":   # Mother's Blessing
			for a in _allies_in(m, u, u.pos2(), 4.4):
				m.heal(u, a, 90.0)
				m.vfx.pillar(a.global_position, LIFE, 2.4, 0.35, 0.6)
			m.vfx.shockwave(u.global_position, 4.4, LIFE, 0.55)
			m.vfx.glow(u.chest(), LIFE, 2.2, 0.4)
		"tepegoz":   # Stamp: a shockwave rolling ahead
			var fwd := Vector3(cos(u.ang), 0, sin(u.ang))
			for i in 4:
				var p := u.global_position + fwd * (1.2 + i * 1.4)
				m.fx.dirt(_ground(Vector2(p.x, p.z), 0.1), 0.6 + i * 0.15)
			m.vfx.shockwave(u.global_position + fwd * 2.5, 3.5, EARTH.lerp(Color.WHITE, 0.3), 0.45, 0.2)
			for e in _foes_ahead(m, u, 6.0, 0.7):
				m.damage(u, e, 35.0, u.pos2())
				e.give("slow", 2.0, 0.4)
			m.shake_near(u, 0.35, 9.0)
		"albasti":   # Lung Thief: a lunge that drinks the breath it takes
			_dash(u, "lunge", u.dir2(), 17.0, 0.2, 35.0)
			m.vfx.glow(u.chest(), col, 1.2, 0.25)
		"sulmus":   # Hex Fan
			for i in range(-2, 3):
				m.shoot(u, u.aim_dir().rotated(Vector3.UP, -i * 0.12), 28.0, 18.5, 11.0, 0.15, "curse")
		"erlik":   # Anvil Strike: hammer blow, knocks back
			var hit := u.chest() + u.aim_dir() * 1.4
			m.vfx.sparks(hit, COPPER, 22, 7.0, u.aim_dir(), 60.0, 0.1)
			m.vfx.glow(hit, COPPER, 1.6, 0.25)
			m.fx.swing(u.pos2(), u.ang, 1.8, 3.0, 0.18, COPPER)
			for e in _foes_ahead(m, u, 3.0, 0.9):
				m.damage(u, e, 40.0, u.pos2())
				var d := (e.pos2() - u.pos2()).normalized()
				e.velocity.y = 5.0
				e.global_position += Vector3(d.x, 0.2, d.y) * 1.6
			if u.is_player:
				m.sound.emit("swing")
	return true


static func _skill(m: Match, u: Unit) -> bool:
	var col: Color = u.hero.color
	match String(u.hero.key):
		"alp":   # Felt Shield
			u.shield_t = 3.0
			if u.is_player:
				m.sound.emit("shield")
			m.vfx.glow(u.chest() + Vector3(cos(u.ang), 0, sin(u.ang)) * 0.7, GOLD, 1.4, 0.3)
		"asena":   # Sirius: starlight blinds the foes in front of her
			var eye := u.eye() + u.aim_dir() * 0.6
			m.vfx.glow(eye, STAR, 3.2, 0.45)
			m.vfx.sparks(eye, STAR, 30, 12.0, u.aim_dir(), 28.0, 0.08)
			m.vfx.beam(eye, eye + u.aim_dir() * 12.0, STAR, 0.5, 0.35)
			for e in _foes_ahead(m, u, 12.0, 0.55):
				e.give("blind", 2.0)
				e.give("reveal", 4.0)
				m.vfx.glow(e.eye(), STAR, 1.2, 0.5)
		"mergen":   # Judgment: mark the foe in his sights
			var t := pick(m, u, true, 35.0, 0.2 if u.is_player else 0.4)
			if t == null:
				return false
			t.give("mark", 6.0)
			m.vfx.aura(t, col, 6.0, 0.55, 10)
			m.vfx.beam(u.eye() + u.aim_dir() * 0.5, t.chest(), col, 0.04, 0.35)
			m.vfx.glow(t.eye() + Vector3(0, 0.5, 0), col, 1.0, 0.6)
		"umay":   # Cradle String: tether an ally
			var a := pick(m, u, false, 18.0, 0.5)
			if a == null:
				var low := 0.98
				for b in _allies_in(m, u, u.pos2(), 15.0):
					if b != u and b.hp_frac() < low and m.world.line_of_sight(u.chest(), b.chest()):
						low = b.hp_frac()
						a = b
			if a == null:
				return false
			_end_tether(m, u)
			u.give("tether", 5.0, a)
			u.stv["tether_fx"] = m.vfx.beam(u.chest(), a.chest(), LIFE, 0.05, 5.0)
			m.vfx.glow(a.chest(), LIFE, 1.2, 0.4)
		"tepegoz":   # The Peri's Ring
			u.give("ring", 5.0)
			m.vfx.aura(u, GOLD, 5.0, 0.8, 16)
			m.vfx.glow(u.eye() + Vector3(0, 0.4, 0), GOLD, 2.0, 0.5)
		"albasti":   # Ride the Chest
			var t := pick(m, u, true, 9.0, 0.5 if u.is_player else 0.8)
			if t == null or t.status("pinned"):
				return false
			u.give("riding", 2.5, t)
			t.give("pinned", 2.5, u)
			u.set_ghost(true, false)
			m.vfx.glow(t.chest(), NIGHT, 2.0, 0.4)
			m.vfx.smoke(t.chest(), Color(0.1, 0.02, 0.06, 0.8), 1.2, 12, 1.2)
		"sulmus":   # Lead Astray
			m.shoot(u, u.aim_dir(), 20.0, 24.0, 22.0, 0.14, "astray")
		"erlik":   # Judge of the Dead: a fallen enemy's soul rises as his shade
			var at := u.pos2() + u.dir2() * 1.2
			var bd := 15.0
			var soul := {}   # the shade wears the fallen hero's own shape (#34)
			for e in m.units:
				if not e.alive and e.team != u.team:
					var d := Vector2(e.death_pos.x, e.death_pos.z).distance_to(u.pos2())
					if d < bd:
						bd = d
						at = Vector2(e.death_pos.x, e.death_pos.z)
						soul = e.hero
			m.vfx.pillar(_ground(at), TAMU, 3.5, 0.4, 0.8)
			m.vfx.smoke(_ground(at, 0.5), Color(0.08, 0.02, 0.02, 0.9), 1.0, 12, 1.4)
			m.add_wolf(u, at, u.ang, 8.0, true, soul)
	return true


static func _skill2(m: Match, u: Unit) -> bool:
	var col: Color = u.hero.color
	match String(u.hero.key):
		"alp":   # Tiger's Leap
			_dash(u, "leap", u.dir2(), 14.0, 0.9, 0.0)
			u.dash_jump = true
			m.vfx.sparks(u.global_position + Vector3(0, 0.2, 0), EARTH, 10, 4.0)
		"asena":   # The Way Out: a cutting dash that leaves a trail of speed
			_dash(u, "wolf", u.dir2(), 20.0, 0.26, 45.0)
			u.invuln = maxf(u.invuln, 0.2)
			m.vfx.glow(u.chest(), STAR, 1.4, 0.3)
		"mergen":   # White Horse
			var d := u.vel2.normalized() if u.vel2.length() > 0.5 else u.dir2()
			_dash(u, "horse", d, u.kit.speed * 2.9, 0.8, 0.0)
			m.vfx.glow(u.chest(), Color.WHITE, 1.6, 0.35)
			m.vfx.smoke(u.global_position + Vector3(0, 0.4, 0), Color(0.75, 0.68, 0.55, 0.7), 0.8, 10, 1.0)
		"umay":   # Od Ana's Spark: a lobbed ember
			m.shoot(u, (u.aim_dir() + Vector3(0, 0.18, 0)).normalized(), 0.0, 16.0, 24.0, 0.15, "ember")
		"tepegoz":   # Toll of Sheep: swallow a foe whole
			var t := pick(m, u, true, 3.8, 0.9)
			if t == null:
				return false
			t.give("swallowed", SWALLOW_TIME, u)
			t.set_ghost(true, false)
			t.dashing = false
			# Everyone sees it: a gulp, a red burst between them, the giant's belly swells, and the feed says who.
			m.vfx.glow(t.chest(), col, 1.6, 0.3)
			m.vfx.sparks(t.chest(), Color(0.6, 0.1, 0.08), 22, 5.0)
			m.vfx.smoke(u.chest(), Color(0.45, 0.08, 0.06, 0.6), 0.9, 10, 0.8)
			m.sound.emit("swallow")
			m.feed.emit(Loc.t("feed_swallowed") % [u.hero.name, t.hero.name], u.team)
		"albasti":   # Shapeshift: wear an enemy hero's shape
			var shapes: Array[Dictionary] = []
			for e in m.units:
				if e.team != u.team and e.hero.key != u.hero.key:
					shapes.append(e.hero)
			if shapes.is_empty():
				return false
			u.give("disguise", 6.0)
			u.give("haste", 6.0, 0.2)
			u.set_disguise(shapes.pick_random())
			m.vfx.smoke(u.chest(), Color(0.15, 0.04, 0.08, 0.85), 1.0, 14, 1.0)
		"sulmus":   # Up From Below: sink into the soil and move fast
			var d := u.vel2.normalized() if u.vel2.length() > 0.5 else u.dir2()
			_dash(u, "under", d, u.kit.speed * 2.0, 1.5, 0.0)
			u.give("under", 1.5)
			u.set_ghost(true)
			m.vfx.smoke(u.global_position + Vector3(0, 0.3, 0), Color(0.2, 0.15, 0.1, 0.9), 1.0, 14, 1.2)
			m.fx.dirt(u.global_position, 0.8)
		"erlik":   # Hidden Soil: hide an ally (or himself) in the earth
			var a := pick(m, u, false, 15.0, 0.4)
			if a == null:
				a = u
			a.give("hidden", 3.0, u)
			a.set_ghost(true)
			a.dashing = false
			m.fx.dirt(a.global_position, 1.0)
			m.vfx.pillar(a.global_position, EARTH.lerp(COPPER, 0.4), 2.0, 0.5, 0.6)
	return true


static func _dash(u: Unit, kind: String, dir: Vector2, speed: float, t: float, dmg: float) -> void:
	u.dashing = true
	if u.is_player and u.get_parent() is Match:
		(u.get_parent() as Match).sound.emit("dash")
	u.dash_kind = kind
	u.dash_t = t
	u.dash_vel = dir.normalized() * speed
	u.dash_dmg = dmg
	u.dash_hit.clear()
	u.dash_drop = 0.0


## Called every frame of a dash, after the move.
static func dash_tick(m: Match, u: Unit, dt: float, c: Dictionary) -> void:
	var kind := u.dash_kind
	if kind == "horse" or kind == "under":
		# Steered by the move stick (or where they look).
		var mv: Vector2 = c.get("move", Vector2.ZERO)
		var d := mv if mv.length() > 0.2 else u.dir2()
		u.dash_vel = d.normalized() * u.dash_vel.length()
	if kind == "wolf":
		u.dash_drop -= dt
		if u.dash_drop <= 0.0:
			u.dash_drop = 0.07
			m.add_zone("trail", u, u.pos2(), 1.4, 5.0, m.vfx.motes(_ground(u.pos2(), 0.3), STAR, 0.5, 5.0, 6))
	if kind == "horse" and randf() < dt * 14.0:
		m.vfx.smoke(u.global_position + Vector3(0, 0.2, 0), Color(0.7, 0.62, 0.5, 0.5), 0.5, 3, 0.8)
	if kind == "under" and randf() < dt * 16.0:
		m.vfx.sparks(_ground(u.pos2(), 0.1), EARTH, 4, 3.0)
	if u.dash_dmg > 0.0:
		for e in m.units:
			if not e.alive or e.team == u.team or u.dash_hit.has(e) or e.untouchable():
				continue
			if e.pos2().distance_to(u.pos2()) < u.r + e.r + 0.3:
				u.dash_hit[e] = true
				m.damage(u, e, u.dash_dmg, u.pos2() - u.dash_vel)
				if kind == "lunge":
					m.heal(u, u, u.dash_dmg)
					m.vfx.beam(e.chest(), u.chest(), Color(0.9, 0.2, 0.25), 0.04, 0.3)
	if kind == "leap" and u.dash_t < 0.7 and u.is_on_floor():
		u.dash_t = 0.0


## Called when a dash ends.
static func dash_end(m: Match, u: Unit) -> void:
	match u.dash_kind:
		"leap":   # the tiger lands
			m.fx.dirt(u.global_position, 1.4)
			m.vfx.shockwave(u.global_position, 3.0, GOLD, 0.45, 0.18)
			for e in _foes_in(m, u, u.pos2(), 2.8):
				m.damage(u, e, 40.0, u.pos2())
				e.stun = maxf(e.stun, 0.8)
			m.shake_near(u, 0.4, 8.0)
			if u.is_player:
				m.sound.emit("boom")
		"under":
			m.fx.dirt(u.global_position, 0.9)
	u.dash_kind = ""


# ------------------------------------------------------------------ ultimates

static func ult(m: Match, u: Unit) -> void:
	var col: Color = u.hero.color
	match String(u.hero.key):
		"alp":   # Lament of the Brave
			u.give("lament_src", 8.0)
			for a in _allies_in(m, u, u.pos2(), 12.0):
				a.give("lament", 8.0)
				a.over = maxf(a.over, 75.0)   # the lament steels them: overhealth
				m.vfx.aura(a, Color(1.0, 0.45, 0.2), 8.0, 0.55, 10)
			m.vfx.shockwave(u.global_position, 12.0, GOLD, 0.8, 0.06)
			m.vfx.glow(u.chest(), GOLD, 3.0, 0.5)
		"asena":   # Leader of the Pack
			for i in 3:
				var a := u.ang + (i - 1) * 0.7
				m.add_wolf(u, u.pos2() + Vector2(cos(a), sin(a)) * 0.6, a, 7.0, false)
			for a in _allies_in(m, u, u.pos2(), 15.0):
				a.give("haste", 8.0, 0.3)
				a.give("sight", 8.0)
			m.vfx.shockwave(u.global_position, 6.0, STAR, 0.6)
			m.vfx.glow(u.chest(), STAR, 3.0, 0.5)
		"mergen":   # Arrow of Tengri
			m.shoot(u, u.aim_dir(), 170.0, 28.0, 54.0, 0.26, "tengri", true, true)
			m.vfx.glow(u.eye() + u.aim_dir(), Color(0.85, 1.0, 0.7), 2.5, 0.4)
		"umay":   # Return of the Soul
			for a in m.units:
				if a.team != u.team:
					continue
				if not a.alive and Vector2(a.death_pos.x, a.death_pos.z).distance_to(u.pos2()) < 15.0:
					m.revive(a, u)
				elif a.alive and a.pos2().distance_to(u.pos2()) < 6.0:
					a.hp = a.max_hp
					a.invuln = maxf(a.invuln, 2.0)
					m.vfx.pillar(a.global_position, LIFE, 3.0, 0.4, 0.8)
			m.vfx.shockwave(u.global_position, 6.0, LIFE, 0.8)
			m.vfx.glow(u.chest() + Vector3(0, 0.6, 0), LIFE, 4.0, 0.7)
		"tepegoz":   # Earthshaker
			m.world.dig(u.pos2().x, u.pos2().y, Match.SLAM_CRATER)
			m.fx.dirt(u.global_position, Match.SLAM_CRATER)
			m.vfx.shockwave(u.global_position, 2.6 * M, EARTH.lerp(Color.WHITE, 0.4), 0.6, 0.1)
			m.vfx.smoke(u.global_position + Vector3(0, 0.6, 0), Color(0.45, 0.36, 0.26, 0.8), 2.5, 18, 1.8)
			m.sound.emit("boom")
			for e in _foes_in(m, u, u.pos2(), 2.5 * M):
				var d := e.pos2() - u.pos2()
				e.stun = 1.6
				e.velocity.y = 6.0
				e.global_position += Vector3(d.normalized().x, 0, d.normalized().y) * 0.8 * M
				m.damage(u, e, 70.0, u.pos2())
			m.shake_near(u, 0.7, 7.0 * M)
		"albasti":   # Nightmare
			for e in _foes_in(m, u, u.pos2(), 16.0):
				e.give("nightmare", 6.0)
				m.vfx.aura(e, NIGHT, 6.0, 0.5, 8)
			m.vfx.shockwave(u.global_position, 16.0, NIGHT, 0.9, 0.05)
			m.vfx.smoke(u.chest(), Color(0.06, 0.0, 0.04, 0.9), 3.0, 22, 2.0)
		"sulmus":   # Black Comet
			var at := u.pos2() + u.dir2() * 20.0
			if u.ai != null and u.ai.tgt != null and u.ai.tgt.alive:
				at = u.ai.tgt.pos2()
			else:
				var hit := m.world.ray_world(u.eye(), u.eye() + u.aim_dir() * 45.0)
				if not hit.is_empty():
					var hp: Vector3 = hit.position
					at = Vector2(hp.x, hp.z)
			at = Steppe.clamp_to_field(at, 1.0)
			var node := Node3D.new()
			m.add_child(node)
			node.global_position = _ground(at) + Vector3(-8, 30, 0)
			m.vfx.core(node, CURSE.lerp(Color.WHITE, 0.3), 2.2)
			m.vfx.trail(node, CURSE, 1.1, 60, 0.6)
			m.fx.ring(at, 4.5, 4.5, 1.2, Color(CURSE, 0.8), 0.2)
			m.add_zone("comet", u, at, 4.5, 1.2, node)
		"erlik":   # Copper Palace
			var node := m.vfx.dome(_ground(u.pos2(), 0.0), 6.5, COPPER, 8.0)
			m.add_zone("dome", u, u.pos2(), 6.5, 8.0, node)


# ------------------------------------------------------------------ projectile impacts

## Effects of special projectiles when they stop (on the ground or in a body).
static func impact(m: Match, src: Unit, kind: String, at: Vector3, hit_unit: Unit) -> void:
	match kind:
		"snare":
			var mine: Array[Dictionary] = []
			for z in m.zones:
				if z.kind == "snare" and z.src == src:
					mine.append(z)
			if mine.size() >= 2:
				mine[0].life = 0.0
			var p := Vector2(at.x, at.z)
			m.add_zone("snare", src, p, 1.3, 20.0, _snare_node(m, _ground(p, 0.02)))
		"ember":
			var p := Vector2(at.x, at.z)
			if src.is_player:
				m.sound.emit("fire")
			m.add_zone("ember", src, p, 3.0, 4.0, m.vfx.fire_zone(_ground(p, 0.1), 3.0, Color(1.0, 0.45, 0.12), 4.0))
		"tamu":   # sparks of black fire mend allies near the impact
			m.vfx.sparks(at, TAMU, 10, 4.0)
			for a in _allies_in(m, src, Vector2(at.x, at.z), 2.5):
				m.heal(src, a, 12.0)
		"astray":
			if hit_unit != null:
				hit_unit.give("astray", 2.5)
				m.vfx.aura(hit_unit, CURSE, 2.5, 0.45, 10)


static func _snare_node(m: Match, at: Vector3) -> Node3D:
	var root := Node3D.new()
	m.add_child(root)
	root.global_position = at
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.22, 0.16, 0.1)
	mat.roughness = 0.8
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.42
	tm.outer_radius = 0.5
	ring.mesh = tm
	ring.material_override = mat
	root.add_child(ring)
	var tooth := PrismMesh.new()
	tooth.size = Vector3(0.06, 0.16, 0.03)
	var steel := StandardMaterial3D.new()
	steel.albedo_color = Color(0.6, 0.6, 0.62)
	steel.metallic = 0.8
	steel.roughness = 0.35
	for i in 12:
		var t := MeshInstance3D.new()
		t.mesh = tooth
		t.material_override = steel
		var a := TAU * i / 12.0
		t.position = Vector3(cos(a) * 0.4, 0.08, sin(a) * 0.4)
		t.rotation.y = -a
		root.add_child(t)
	return root


# ------------------------------------------------------------------ zones and lasting effects

static func tick_zones(m: Match, dt: float) -> void:
	for i in range(m.zones.size() - 1, -1, -1):
		var z := m.zones[i]
		z.life -= dt
		z.tick -= dt
		var src: Unit = z.src
		var pulse: bool = z.tick <= 0.0
		if pulse:
			z.tick = 0.5
		match String(z.kind):
			"ember":
				for e in _foes_in(m, src, z.p, z.r):
					e.give("noheal", 0.6)
					if pulse:
						m.damage(src, e, 6.0, z.p, false, true)
			"dome":
				for a in _allies_in(m, src, z.p, z.r):
					if pulse:
						m.heal(src, a, 15.0)
				for e in _foes_in(m, src, z.p, z.r):
					e.give("slow", 0.3, 0.45)
					if pulse:
						m.damage(src, e, 5.0, z.p, false, true)
			"trail":
				for a in _allies_in(m, src, z.p, z.r):
					a.give("haste", 1.2, 0.35)
			"snare":
				for e in _foes_in(m, src, z.p, z.r):
					if e.is_on_floor():
						e.give("root", 1.5)
						e.dashing = false
						m.vfx.sparks(e.global_position + Vector3(0, 0.3, 0), Color(0.8, 0.8, 0.8), 12, 4.0)
						m.vfx.glow(e.global_position + Vector3(0, 0.4, 0), Color(0.6, 0.9, 0.5), 1.2, 0.3)
						z.life = 0.0
						if e.is_player:
							m.sound.emit("hurt")
						break
			"comet":
				var cn: Variant = z.node
				if is_instance_valid(cn):
					var k := clampf(1.0 - z.life / 1.2, 0.0, 1.0)
					(cn as Node3D).global_position = _ground(z.p).lerp(_ground(z.p) + Vector3(-8, 30, 0), 1.0 - k * k)
				if z.life <= 0.0:
					_comet_lands(m, z)
		if z.life <= 0.0:
			var n: Variant = z.node   # effects may already have freed themselves
			if is_instance_valid(n):
				if z.kind == "dome" or z.kind == "ember" or z.kind == "trail":
					m.vfx.stop(n as Node3D)
				else:
					(n as Node3D).queue_free()
			m.zones.remove_at(i)


static func _comet_lands(m: Match, z: Dictionary) -> void:
	var src: Unit = z.src
	var p: Vector2 = z.p
	m.world.dig(p.x, p.y, 3.0)
	var at := _ground(p, 0.3)
	m.fx.dirt(at, 3.0)
	m.vfx.glow(at + Vector3(0, 1, 0), CURSE.lerp(Color.WHITE, 0.4), 7.0, 0.5)
	m.vfx.sparks(at, CURSE, 50, 14.0, Vector3.UP, 80.0, 0.14)
	m.vfx.smoke(at + Vector3(0, 1, 0), Color(0.12, 0.06, 0.16, 0.9), 3.5, 24, 2.2)
	m.vfx.shockwave(at, 6.0, CURSE, 0.6, 0.1)
	m.sound.emit("boom")
	for e in _foes_in(m, src, p, z.r):
		var d := e.pos2().distance_to(p)
		m.damage(src, e, 130.0 * (1.0 - 0.6 * d / z.r), p)
		e.velocity.y = 5.0
	m.shake_at(p, 0.8, 22.0)


## Status effects on one hero, every frame: timers, damage and healing over time, being carried.
static func tick_unit(m: Match, u: Unit, dt: float) -> void:
	var ended: Array[String] = []
	for s in u.st.keys():
		u.st[s] -= dt
		if u.st[s] <= 0.0:
			ended.append(s)
	for s in ended:
		u.st.erase(s)
		_on_end(m, u, s)
		u.stv.erase(s)
	if not u.alive:
		return
	u.dot_t -= dt
	var pulse := u.dot_t <= 0.0
	if pulse:
		u.dot_t = 0.5
	if u.status("swallowed"):
		var g: Unit = u.stv.swallowed
		if is_instance_valid(g) and g.alive:
			u.global_position = g.global_position + Vector3(0, 0.6, 0)
			u.velocity = Vector3.ZERO
			g.belly = 1.0   # the giant's belly swells while someone is inside
			if pulse:
				m.damage(g, u, 15.0, g.pos2(), false, false, true)
	if u.status("riding"):
		var t: Unit = u.stv.riding
		if not is_instance_valid(t) or not t.alive or t.untouchable():
			u.st["riding"] = 0.0
		else:
			# Crouched on their chest, face to face (the camera stays out of their head).
			var f := t.dir2()
			u.global_position = t.global_position + Vector3(f.x * 0.75, 0.35, f.y * 0.75)
			u.velocity = Vector3.ZERO
			u.ang = t.ang + PI
			u.pitch = -0.25
			if pulse:
				m.damage(u, t, 12.5, u.pos2())
				m.vfx.sparks(t.chest() + Vector3(0, -0.2, 0), NIGHT.lerp(Color.RED, 0.4), 4, 2.0, Vector3.UP, 60.0, 0.05)
	if u.status("hidden") and pulse:
		var by: Unit = u.stv.get("hidden", u)
		m.heal(by if is_instance_valid(by) else u, u, 10.0)
	if u.status("burn") and pulse:
		var b: Unit = u.stv.get("burn", null)
		if is_instance_valid(b):
			m.damage(b, u, 2.5, b.pos2(), false, true)
			m.vfx.sparks(u.chest(), TAMU, 3, 2.0)
	if u.status("tether"):
		var a: Unit = u.stv.tether
		var bm: Variant = u.stv.get("tether_fx", null)
		if not is_instance_valid(a) or not a.alive or a.pos2().distance_to(u.pos2()) > 18.0:
			u.st["tether"] = 0.0
		else:
			if is_instance_valid(bm):
				m.vfx.place_beam(bm as MeshInstance3D, u.chest(), a.chest())
			if pulse:
				m.heal(u, a, 12.5)
			if a.pos2().distance_to(u.pos2()) > 5.0:
				a.give("pulled", 0.1, u.pos2())


static func _on_end(m: Match, u: Unit, s: String) -> void:
	match s:
		"swallowed":   # spat out in front of the giant
			u.set_ghost(false)
			var g: Unit = u.stv.get("swallowed", null)
			if is_instance_valid(g) and u.alive:
				var p := Steppe.clamp_to_field(g.pos2() + g.dir2() * 2.2, u.r)
				u.global_position = _ground(p, 0.6)
				u.velocity = Vector3(g.dir2().x * 6.0, 4.0, g.dir2().y * 6.0)
				u.stun = maxf(u.stun, 0.4)
				m.vfx.sparks(u.chest(), Color(0.55, 0.12, 0.08), 24, 6.0)
				m.vfx.smoke(u.chest(), Color(0.5, 0.42, 0.3, 0.7), 0.9, 12, 0.9)
				m.sound.emit("spit")
		"riding":
			u.set_ghost(false)
			u.velocity = Vector3(-u.dir2().x * 4.0, 5.0, -u.dir2().y * 4.0)
			var t: Unit = u.stv.get("riding", null)
			if is_instance_valid(t):
				t.st.erase("pinned")
				t.stv.erase("pinned")
		"disguise":
			u.clear_disguise()
			if u.alive:
				m.vfx.smoke(u.chest(), Color(0.15, 0.04, 0.08, 0.85), 1.0, 12, 1.0)
		"hidden", "under":
			u.set_ghost(false)
			if u.alive:
				m.fx.dirt(u.global_position, 0.8)
		"tether":
			_end_tether(m, u)


static func _end_tether(m: Match, u: Unit) -> void:
	var bm: Variant = u.stv.get("tether_fx", null)
	if is_instance_valid(bm):
		m.vfx.stop(bm as Node3D)
	u.stv.erase("tether_fx")


## Ends a disguise early (she attacked).
static func reveal_disguise(m: Match, u: Unit) -> void:
	if u.status("disguise"):
		u.st.erase("disguise")
		_on_end(m, u, "disguise")
		u.stv.erase("disguise")


## Death or respawn: every effect on the hero ends.
static func clear_all(m: Match, u: Unit) -> void:
	for s in u.st.keys():
		_on_end(m, u, s)
	u.st.clear()
	u.stv.clear()
	if u._ghost:
		u.set_ghost(false)
	u.clear_disguise()
	u.dashing = false
	u.dash_kind = ""
