class_name Match
extends Node3D
## One 5v5 match on the Ötüken plain: movement, combat, the six abilities of every hero (see
## Abilities and AbilityData), craters, spirit wolves and shades, the capture point and scoring.
## Main feeds it input every physics frame and draws the HUD from it.

signal hurt_from(from: Vector2, frac: float)   ## the player was hit from `from` (x, z) for `frac` of their health
signal feed(text: String, team: int)
## A kill, for the feed: each side is drawn in its own team colour so mirror picks stay clear.
signal assist(victim: String, victim_name: String)   ## the player hit someone an ally then took down
signal kill_feed(killer: String, killer_team: int, victim: String, victim_team: int, by_player: bool, of_player: bool, killer_name: String, victim_name: String)
signal banner(title: String, sub: String)
signal ended(winner: int)
signal sound(clip: String)
signal line(u: Unit, event: String)   ## a hero voice line: skill, skill2, ult, kill, death, spawn (#40)
signal footstep(kind: String, at: Vector3, unit: Unit)
signal shake(amount: float)
signal hit_confirm(headshot: bool, killed: bool)   ## the player's own hits, for hit markers
signal dealt(target: Unit, amount: float, headshot: bool, killed: bool)   ## the player's damage, for numbers over heads
signal net_hit(peer: int, target: int, amount: float, headshot: bool, killed: bool)   ## a remote player's hit (host)
var _tick_t := -1.0   ## when the last hit-confirmation sound played

const TEAM_SIZE := 5
const HEADSHOT_MUL := 1.5
const EYE_MUL := 3.0          ## Tepegöz's one eye

const M := GameData.M
const MATCH_TIME := 360.0
const CAPTURE_BASE := 16.0
const CAPTURE_PER_UNIT := 6.0
const SCORE_RATE := 1.4
const SLAM_CRATER := 3.0     ## metres across the bowl, radius
const TRENCH_CRATER := 1.1
const TRENCH_STEP := 2.2

class Proj:
	var id := 0
	var pos: Vector3
	var vel: Vector3
	var speed := 0.0
	var grav := 0.0
	var dmg := 0.0
	var r := 0.0
	var max_range := 0.0
	var dist := 0.0
	var team := 0
	var src: Unit
	var kind := ""
	var pierce := false
	var ghost := false
	var col := Color.WHITE
	var trench_next := 0.0
	var hit := {}
	var node: Node3D
	var key := ""

class SpiritWolf:
	var id := 0
	var p: Vector2
	var ang := 0.0
	var life := 0.0
	var bite := 0.0
	var team := 0
	var shade := false
	var soul := -1   ## a shade's hero, as an index into GameData.HEROES (sent to clients)
	var owner_unit: Unit
	var node: Node3D

var world: World
var fx: Fx
var vfx: Vfx
var units: Array[Unit] = []
var player: Unit
var _heal_snd_t := -10.0
var _dmg_log := OS.get_environment("OTUKEN_DMGLOG") == "1"
var next_hero := {}            ## picked by the player while dead; used at their next respawn
var hero_changed := false      ## set when the player respawned as another hero (main rebuilds the view)
var demo := false
var practice := false               ## the tutorial: bots stand still and the match never ends (#37)
var over := false
var winner := -1
var time := 0.0
var prog := 0.0
var owner_team := -1
var score: Array[float] = [0.0, 0.0]
var on_point: Array[int] = [0, 0]
var zones: Array[Dictionary] = []   ## lasting ground effects: kind, src, p, r, life, tick, node
var uses := {}                      ## "hero:slot" -> times used, for the self-test log
var mode := "control"               ## Maps mode: control, ctf, escort or deathmatch
var rules: RefCounted               ## ModeCtf or ModeEscort; null for control (the Kut Tree)
var kits: HealthKits
var replica := false                ## a network client: shows the host's match, simulates nothing
var inputs := {}                    ## host: remote players' input by peer id
var _proj_seq := 0
var _rprojs := {}                   ## replica: projectile id -> { node, pos, vel, key }
var _snap_units := PackedFloat32Array()

var _projs: Array[Proj] = []
var _wolves: Array[SpiritWolf] = []
var _pool := {}


func setup(w: World, effects: Fx, is_demo: bool, player_hero: Dictionary, difficulty: int) -> void:
	world = w
	fx = effects
	vfx = Vfx.new()
	vfx.name = "Vfx"
	add_child(vfx)
	demo = is_demo
	# 5v5. Any hero may fight on either team; within a team every hero is different.
	mode = Maps.mode()
	if not demo and mode == "ffa":   # everyone for themselves: side = index, 0 is the player
		player = _spawn(player_hero, 0, true, 0, Vector3.ZERO)
		var rivals := _pick_heroes(ModeFfa.SIZE - 1, [player_hero])
		for i in rivals.size():
			_spawn(rivals[i], i + 1, false, 0, GameData.DIFFICULTY[difficulty])
	elif not demo:
		player = _spawn(player_hero, 0, true, 0, Vector3.ZERO)
		var allies := _pick_heroes(TEAM_SIZE - 1 if admin_allies < 0 else admin_allies, [player_hero])
		for i in allies.size():
			_spawn(allies[i], 0, false, i + 1, GameData.ALLY)
		var foes := _pick_heroes(TEAM_SIZE if admin_foes < 0 else admin_foes, [])
		for i in foes.size():
			_spawn(foes[i], 1, false, i, GameData.DIFFICULTY[difficulty])
	else:   # the menu's demo: 2 v 2 is enough scenery, and a fifth of the work of a real match (#53)
		for t in 2:
			var team := _pick_heroes(2, [])
			for i in team.size():
				_spawn(team[i], t, false, i, GameData.DIFFICULTY[1])
	world.set_point_owner(-1)
	_name_units(randi())
	match mode:
		"ctf": rules = ModeCtf.new()
		"escort": rules = ModeEscort.new()
		"deathmatch": rules = ModeDeathmatch.new()
		"ffa": rules = ModeFfa.new()
	if rules != null:
		rules.setup(self)
	_add_kits()


func _add_kits() -> void:
	kits = HealthKits.new()
	kits.name = "HealthKits"
	add_child(kits)
	kits.setup(self)


func _pick_heroes(n: int, exclude: Array) -> Array[Dictionary]:
	var pool: Array[Dictionary] = []
	for h in GameData.HEROES:
		if not exclude.has(h):
			pool.append(h)
	pool.shuffle()
	return pool.slice(0, mini(n, pool.size()))


func _spawn(h: Dictionary, team: int, is_player: bool, slot: int, skill: Vector3) -> Unit:
	var u := Unit.new()
	add_child(u)
	u.setup(h, team, is_player, skill)
	_place_at_spawn(u, slot)
	units.append(u)
	return u


func _place_at_spawn(u: Unit, slot: int) -> void:
	if mode == "ffa":
		var p := _ffa_spot(u)
		u.place(p)
		u.home = p
		u.ang = (-p).angle()   # face the middle
		u.pitch = 0.0
		return
	var s: Vector2 = Steppe.SPAWN[u.team]
	u.home = s
	var a := (randf() * TEAM_SIZE if slot < 0 else float(slot)) / TEAM_SIZE * PI - PI / 2.0 + PI / (2.0 * TEAM_SIZE)
	u.place(s + Vector2(cos(a) * 0.8 * M * (1.0 if u.team == 0 else -1.0), sin(a) * 0.8 * M))
	u.ang = 0.0 if u.team == 0 else PI   # face the field
	u.pitch = 0.0


var _ffa_spots: Array[Vector2] = []


## Names for everyone: the player keeps their own, bots get old Turkic names (no repeats).
## Network matches pass the same seed to every peer, so everyone sees the same bot names.
func _name_units(seed: int) -> void:
	var i := 0
	for u in units:
		if u.is_player and u.peer <= 0 and not replica:
			u.player_name = Settings.player_name
		elif u.player_name == "":
			u.player_name = GameData.bot_name(i, seed)
		i += 1


## Free-for-all: of a ring of spots spread over the field (snapped onto the navigation mesh),
## the one furthest from every hero still standing, with a little chance so it is not predictable.
func _ffa_spot(u: Unit) -> Vector2:
	if _ffa_spots.is_empty():
		var nav := get_world_3d().navigation_map
		for i in 16:
			var inner := i >= 12
			var a: float = TAU * ((i - 12) + 0.5 if inner else float(i)) / (4.0 if inner else 12.0)
			var p := Vector2(cos(a) * Steppe.HX * (0.3 if inner else 0.7), sin(a) * Steppe.HZ * (0.35 if inner else 0.68))
			var q := NavigationServer3D.map_get_closest_point(nav, Vector3(p.x, Steppe.height(p.x, p.y), p.y))
			if q != Vector3.ZERO and Vector2(q.x, q.z).distance_to(p) < 8.0:
				p = Vector2(q.x, q.z)
			_ffa_spots.append(p)
	var best := _ffa_spots[0]
	var bs := -INF
	for p in _ffa_spots:
		var near := INF
		for e in units:
			if e != u and e.alive:
				near = minf(near, e.pos2().distance_to(p))
		var s := near + randf() * 6.0
		if s > bs:
			bs = s
			best = p
	return best


# ------------------------------------------------------------------------------ tick

var _team_rids: Array = [[], [], [], [], [], [], [], []]   ## per team: body RIDs, so shots pass through allies


const BRAIN_EVERY := 3   ## bots think every third tick (20 Hz at 60 ticks)
var _tick := 0
var _brain_last := {}    ## Unit -> its last decision
var prof := {}   ## OTUKEN_PERF: worst microseconds per step section
var _profiling := OS.get_environment("OTUKEN_PERF") == "1"
var _pt := 0
var _acc := {}


func _mark(name: String) -> void:
	if not _profiling:
		return
	var now := Time.get_ticks_usec()
	if name != "":
		prof[name] = maxi(prof.get(name, 0), now - _pt)
	_pt = now


func step(dt: float, pc: Dictionary) -> void:
	_mark("")
	time += dt
	_tick += 1
	for t in 2:
		_team_rids[t].clear()
	for u in units:
		_team_rids[u.team].append(u.get_rid())
	for u in units:
		_update_unit(u, dt, pc)
	_mark("units")
	for k in _acc:
		prof[k] = maxi(prof.get(k, 0), _acc[k])
	_acc.clear()
	Abilities.tick_zones(self, dt)
	_mark("zones")
	_update_wolves(dt)
	_update_projs(dt)
	_mark("projs")
	if not over:
		if rules != null:
			rules.update(dt)
		else:
			_update_point(dt)
		_mark("rules")
		kits.update(dt)
		_mark("kits")
	tick_visuals(dt)
	_mark("visuals")


func tick_visuals(dt: float) -> void:
	fx.tick(dt)
	vfx.tick(dt)
	if kits != null:
		kits.tick(dt, time)
	for u in units:
		u.sync_visuals(time)
		if u.step_due != "":
			if u.alive and u.ghost_code == 0:
				footstep.emit(u.step_due, u.global_position, u)
			u.step_due = ""
	for p in _projs:
		p.node.global_position = p.pos
		p.node.visible = p.dist > 1.4   # not in the shooter's face
		var d := p.vel.normalized()
		if absf(d.y) < 0.995:
			p.node.look_at(p.pos + d, Vector3.UP)
		if p.kind == "axe":
			var spin: Node3D = p.node.get_child(0)
			spin.rotation.x -= dt * 20.0
	for w in _wolves:
		var bob := 0.0 if w.shade else absf(sin(time * 14.0 + w.p.x)) * 0.12
		w.node.global_position = Vector3(w.p.x, Steppe.height(w.p.x, w.p.y) + bob, w.p.y)
		w.node.rotation.y = atan2(-cos(w.ang), -sin(w.ang))


## Admin test switches (#59), offline matches only: the player takes no damage, has no cooldowns,
## keeps a full ultimate.
var cheat_god := false
## Admin bot counts for the next offline team match (-1: the normal 4 allies and 5 foes).
static var admin_allies := -1
static var admin_foes := -1
var cheat_cd := false
var cheat_ult := false


func admin_kill_foes() -> void:
	for u in units:
		if u.alive and u.team != player.team:
			_kill(u, player)


func _update_unit(u: Unit, dt: float, pc: Dictionary) -> void:
	if u == player:
		if cheat_cd:
			u.skill_t = 0.0
			u.skill2_t = 0.0
		if cheat_ult:
			u.ult = 100.0
	if not u.alive:
		u.respawn -= dt
		if u.respawn <= 0.0:
			if u == player and not next_hero.is_empty() and next_hero.key != u.hero.key:
				u.change_hero(next_hero)
				hero_changed = true
				Log.i("match", "player respawns as " + String(next_hero.key))
			next_hero = {}
			_respawn(u, -1)
		return
	u.fire_t -= dt
	u.alt_t -= dt
	u.skill_t -= dt
	u.skill2_t -= dt
	u.since_fire += dt
	u.stun -= dt
	u.shield_t -= dt
	u.invuln -= dt
	var ta := Time.get_ticks_usec() if _profiling else 0
	Abilities.tick_unit(self, u, dt)
	if _profiling:
		_acc["abil"] = _acc.get("abil", 0) + Time.get_ticks_usec() - ta
	if not u.alive:
		return
	u.ult = minf(100.0, u.ult + dt * 0.9)
	u.tick_pools(dt)
	if mode != "ffa" and u.pos2().distance_to(Steppe.SPAWN[u.team]) < Steppe.SPAWN_R:
		heal(null, u, 70.0 * dt)
	if u.kit.aura > 0.0:   # Umay: She Is Near
		for a in units:
			if a.alive and a.team == u.team and a.pos2().distance_to(u.pos2()) < 1.7 * M:
				heal(u, a, u.kit.aura * dt * (0.5 if a == u else 1.0))

	var raw: Dictionary
	if u.is_player and u.ai == null:
		raw = _from_player(u, pc)
	elif u.peer > 0:
		raw = _from_player(u, inputs.get(u.peer, {}))
	elif practice and not u.is_player:
		raw = {}   # practice dummies: they stand and take it
	else:
		# Bots decide at 20 Hz, staggered so a third of them think each tick (#52); in between they
		# keep moving and firing on their last decision, and one-shot presses are not repeated.
		var slot := (_tick + units.find(u)) % BRAIN_EVERY
		if slot == 0 or not _brain_last.has(u):
			var t0 := Time.get_ticks_usec() if _profiling else 0
			raw = Brain.think(self, u, dt * BRAIN_EVERY)
			_brain_last[u] = raw
			if _profiling:
				_acc["brain"] = _acc.get("brain", 0) + Time.get_ticks_usec() - t0
		else:
			var last: Dictionary = _brain_last[u]
			raw = { move = last.get("move", Vector2.ZERO), fire = last.get("fire", false), alt = last.get("alt", false) }
	var c := { move = raw.get("move", Vector2.ZERO), jump = raw.get("jump", false), fire = raw.get("fire", false),
		alt = raw.get("alt", false), skill = raw.get("skill", false), skill2 = raw.get("skill2", false), ult = raw.get("ult", false) }
	if not u.can_act() or u.status("under"):
		c.fire = false
		c.alt = false
		c.skill = false
		c.skill2 = false
		c.ult = false
	if u.stun > 0.0 or u.status("root") or u.status("hidden"):
		c.move = Vector2.ZERO
		c.jump = false
	if u.status("astray"):
		# Led off the true path: the player's stick is turned around, a bot just wanders.
		var mv: Vector2 = c.move
		c.move = -mv if u.ai == null else Vector2(cos(time * 1.7 + u.r * 20.0), sin(time * 1.3 + u.r * 20.0))
		c.fire = false
		c.alt = false

	if u.status("swallowed") or u.status("riding"):
		pass   # carried: placed by Abilities.tick_unit
	elif u.dashing:
		u.move_ground(u.dash_vel, dt, u.dash_jump)
		u.dash_jump = false
		u.dash_t -= dt
		Abilities.dash_tick(self, u, dt, c)
		if u.dash_t <= 0.0:
			u.dashing = false
			Abilities.dash_end(self, u)
	else:
		var tm := Time.get_ticks_usec() if _profiling else 0
		var target: Vector2 = c.move * speed_of(u)
		if u.status("pulled"):
			var to: Vector2 = u.stv.pulled - u.pos2()
			target += to.normalized() * 6.0
		u.move_ground(u.vel2 + (target - u.vel2) * minf(1.0, dt * 12.0), dt, c.jump)
		if _profiling:
			_acc["move"] = _acc.get("move", 0) + Time.get_ticks_usec() - tm
	if c.fire:
		_try_fire(u)
	if c.alt:
		_try_slot(u, "alt")
	if c.skill:
		_try_slot(u, "skill")
	if c.skill2:
		_try_slot(u, "skill2")
	if c.ult:
		_try_ult(u)


func speed_of(u: Unit) -> float:
	var s: float = u.kit.speed
	if rules != null:
		s *= rules.speed_mul(u)
	if u.shield_t > 0.0:
		s *= 0.6
	s *= 1.0 + float(u.val("haste", 0.0)) - float(u.val("slow", 0.0))
	if u.status("pinned"):
		s *= 0.5
	return maxf(s, 0.3)


## First-person input: the view angles come straight from the player; the move stick is relative
## to where they look (x = strafe right, y = forward).
func _from_player(u: Unit, p: Dictionary) -> Dictionary:
	u.ang = p.get("yaw", u.ang)
	u.pitch = p.get("pitch", u.pitch)
	var local: Vector2 = p.get("move", Vector2.ZERO)
	var fwd := Vector2(cos(u.ang), sin(u.ang))
	var right := Vector2(-sin(u.ang), cos(u.ang))
	var mv := right * local.x + fwd * local.y
	if mv.length() > 1.0:
		mv = mv.normalized()
	return { move = mv, fire = p.get("fire", false), alt = p.get("alt", false), skill = p.get("skill", false),
		skill2 = p.get("skill2", false), ult = p.get("ult", false), jump = p.get("jump", false) }


# ------------------------------------------------------------------------------ combat

func nearest_foe(u: Unit, max_range: float) -> Unit:
	var best: Unit = null
	var bd := max_range
	for e in units:
		if not e.alive or e.team == u.team or e.untouchable():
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


func heal(src: Unit, t: Unit, amt: float) -> void:
	if not t.alive or amt <= 0.0 or t.status("noheal"):
		return
	# health first, then armour, then shields
	var a := minf(amt, t.max_hp - t.hp)
	if t.is_player and a >= 15.0 and time - _heal_snd_t > 1.5:   # a real heal, not the aura's trickle
		_heal_snd_t = time
		sound.emit("heal")
	t.hp += a
	var rest := amt - a
	var b := minf(rest, t.armor_max - t.armor)
	t.armor += b
	rest -= b
	var c := minf(rest, t.shield_max - t.shield)
	t.shield += c
	a += b + c
	if a <= 0.0:
		return
	if src != null:
		src.healed += a
		src.ult = minf(100.0, src.ult + a / 5.0)


## All damage goes through here, with every passive and status that changes it. `quiet` is for
## damage over time (no hit marker or burst), `pure` ignores untouchability (inside Tepegöz).
func damage(src: Unit, t: Unit, amt: float, from: Vector2, headshot := false, quiet := false, pure := false) -> void:
	if not t.alive or t.team == src.team or (cheat_god and t == player):
		return
	if src.is_player:
		t.set_meta("player_hit_t", time)   # for assists
	if not pure and t.untouchable():
		return
	if t.status("ring") and not headshot and not pure:
		# The Peri's Ring: only a blow to the eye wounds him.
		if not quiet:
			vfx.sparks(t.chest(), Abilities.GOLD, 6, 4.0)
		return
	amt *= src.dmg_mul
	if headshot:
		amt *= EYE_MUL if t.hero.key == "tepegoz" else HEADSHOT_MUL
	if src.status("lament2"):
		amt *= 1.5
	elif src.status("lament"):
		amt *= 1.25
	if src.status("nightmare"):
		amt *= 0.7
	if t.status("mark"):
		amt *= 1.25
	if src.hero.key == "mergen" and src.global_position.y - t.global_position.y > 1.0:
		amt *= 1.2   # Seventh Floor
	if src.hero.key == "albasti" and t.guilty[src.team] > time:
		amt *= 1.3   # Guilt
	var front := _ang_diff(atan2(from.y - t.pos2().y, from.x - t.pos2().x), t.ang) < 1.25
	if front and t.hero.key == "alp":
		amt *= 0.75   # Brave Man
	if front and t.shield_t > 0.0:
		amt *= 0.15
		fx.ring(t.pos2() + t.dir2() * t.r * 1.9, 0.1, 0.5, 0.2, Color(0.94, 0.9, 0.82))
	if _dmg_log and not t.has_meta("hit0"):
		t.set_meta("hit0", time)
	if _dmg_log and amt >= 80.0:   # tests: big single hits (balance)
		Log.i("dmg", "%s -> %s %d%s (hp %d/%d)" % [src.hero.key, t.hero.key, roundi(amt), " HEAD" if headshot else "", roundi(t.hp), roundi(t.kit.hp)])
	var hd := t.absorb(amt)   # what gets through overhealth, shields and armour
	if t.hp - hd <= 0.0:
		var g := _sole_survivor(t)
		if g != null:
			g.saved_used = true
			hd = maxf(0.0, t.hp - 1.0)
			t.invuln = maxf(t.invuln, 0.5)
			vfx.pillar(t.global_position, Abilities.STAR, 2.5, 0.4, 0.8)
			feed.emit(Loc.t("feed_saved") % [g.hero.name, t.hero.name], t.team)
	if src.is_player and not quiet:
		hit_confirm.emit(headshot, t.hp - hd <= 0.0)
	t.hp -= hd
	src.dealt += amt
	src.ult = minf(100.0, src.ult + amt / 6.0)
	if src.hero.key == "sulmus":
		t.ult = maxf(0.0, t.ult - 3.0)   # Tempter
	if not quiet and not fx.effect("hit", t.chest(), 0.6):
		vfx.sparks(t.chest(), src.hero.color, 7, 4.5, Vector3.UP, 80.0, 0.07)
		vfx.glow(t.chest(), src.hero.color, 0.5, 0.15)
	if src.peer > 0 and amt >= 0.5 and not quiet:
		net_hit.emit(src.peer, units.find(t), amt, headshot, t.hp <= 0.0)
	if src.is_player and amt >= 0.5:
		dealt.emit(t, amt, headshot, t.hp <= 0.0)
		if not quiet:
			sound.emit("hit" if src.kit.melee else "arrowhit")
			if time - _tick_t > 0.07:   # rapid hits share one confirmation sound
				_tick_t = time
				sound.emit("headshot" if headshot else "tick")
			if headshot and t.hp > 0.0:
				Settings.buzz(18, 0.4)
			t.flash(Color(1, 0.85, 0.35) if headshot else Color(1, 1, 1))
	if t.is_player and amt >= 0.5:
		fx.text(t.global_position + Vector3(0, 2.6, 0), str(roundi(amt)), Color(1.0, 0.48, 0.4))
		if not quiet:
			shake.emit(0.25)
			sound.emit("hurt")
			if hd >= 0.5:   # only when health was really lost (not blocked by shields or untouchable)
				hurt_from.emit(src.pos2(), hd / maxf(1.0, float(t.kit.hp)))
	if t.hp <= 0.0:
		_kill(t, src)


## Asena's Sole Survivor: an ally near her who would die lives on with 1 health, once per her life.
func _sole_survivor(t: Unit) -> Unit:
	for a in units:
		if a.alive and a != t and a.team == t.team and a.hero.key == "asena" and not a.saved_used \
				and a.pos2().distance_to(t.pos2()) < 12.0:
			return a
	return null


func _kill(t: Unit, src: Unit) -> void:
	t.deaths += 1
	t.hp = 0.0
	t.death_pos = t.global_position
	t.respawn = 5.0 if t.is_player else 6.0
	if t.status("lament_src"):
		# Lament of the Brave: if Alp falls while his allies mourn, their fury doubles.
		for a in units:
			if a.team == t.team and a.status("lament"):
				a.give("lament2", a.st.lament)
	for v in units:
		if v.status("swallowed") and v.stv.get("swallowed") == t:
			v.st.swallowed = 0.001
	Abilities.clear_all(self, t)
	t.dashing = false
	t.shield_t = 0.0
	t.stun = 0.0
	if not fx.effect("death", t.chest()):
		vfx.glow(t.chest(), GameData.TEAM_COLOR[t.team], 2.4, 0.4)
		vfx.sparks(t.chest(), GameData.TEAM_COLOR[t.team], 20, 6.0, Vector3.UP, 90.0, 0.1)
		vfx.smoke(t.chest(), Color(0.3, 0.28, 0.26, 0.7), 1.0, 10, 1.2)
	vfx.shockwave(t.global_position, 2.0, GameData.TEAM_COLOR[t.team], 0.5)
	t.set_alive(false)
	line.emit(t, "death")
	if t.is_player:
		sound.emit("death")
	if _dmg_log:   # tests: time from the first hit to the death (balance)
		Log.i("ttk", "%s killed %s in %.2f s%s" % [src.hero.key, t.hero.key, time - float(t.get_meta("hit0", time)), " (player)" if src.is_player else ""])
		t.remove_meta("hit0")
	src.kills += 1
	src.ult = minf(100.0, src.ult + 10.0)
	src.guilty[t.team] = time + 12.0
	for e in units:
		if e.alive and e.hero.key == "erlik" and e.pos2().distance_to(t.pos2()) < 15.0:
			e.ult = minf(100.0, e.ult + 8.0)   # Tribute
	kill_feed.emit(src.hero.name, src.team, t.hero.name, t.team, src.is_player, t.is_player, src.display_name(), t.display_name())
	if not src.is_player and player != null and t.team != player.team and time - float(t.get_meta("player_hit_t", -99.0)) < 8.0:
		assist.emit(t.hero.name, t.display_name())
	t.remove_meta("player_hit_t")
	line.emit(src, "kill")
	if src.is_player:
		sound.emit("kill")
		Settings.buzz(45, 0.8)


## Umay's Return of the Soul: back on their feet where they fell.
func revive(a: Unit, by: Unit) -> void:
	a.set_alive(true)
	a.global_position = a.death_pos + Vector3(0, 0.3, 0)
	a.velocity = Vector3.ZERO
	a.refill()
	a.hp = a.max_hp * 0.5
	a.over = 50.0   # Return of the Soul: they come back with a little extra
	a.invuln = 2.0
	a.respawn = 0.0
	a.saved_used = false
	if a.ai != null:
		a.ai.tgt = null
	vfx.pillar(a.death_pos, Abilities.LIFE, 4.0, 0.5, 1.2)
	feed.emit(Loc.t("feed_revived") % [by.hero.name, a.hero.name], a.team)
	if a.is_player or by.is_player:
		sound.emit("sparkle")


func shake_near(u: Unit, amount: float, radius: float) -> void:
	shake_at(u.pos2(), amount, radius)


func shake_at(p: Vector2, amount: float, radius: float) -> void:
	if player != null and player.alive and player.pos2().distance_to(p) < radius:
		shake.emit(amount)


static func _ang_diff(a: float, b: float) -> float:
	return absf(wrapf(a - b, -PI, PI))


# ------------------------------------------------------------------------------ weapons

## Fires a projectile from the eye along `dir`. Speed and range in metres; kinds with their own
## look and impact: arrow, tengri, axe, stone, snare, ember, light, curse, astray, tamu, orb.
func shoot(u: Unit, dir: Vector3, dmg: float, speed: float, max_range: float, rad: float, kind := "orb", pierce := false, ghost := false) -> void:
	var p := Proj.new()
	dir = dir.normalized()
	p.speed = speed
	p.dmg = dmg
	p.r = rad
	p.max_range = max_range
	p.vel = dir * speed
	p.grav = { "axe": 9.0, "stone": 3.0, "snare": 14.0, "ember": 14.0 }.get(kind, 0.0)
	# Leaves from the eye, slightly forward, so first-person shots start where the player looks.
	p.pos = u.eye() + dir * (u.r + 0.15)
	p.team = u.team
	p.src = u
	p.kind = kind
	p.pierce = pierce
	p.ghost = ghost
	p.col = _proj_color(u, kind)
	p.trench_next = TRENCH_STEP
	p.key = "%s|%s|%d" % [u.hero.key, kind, u.team]
	_proj_seq += 1
	p.id = _proj_seq
	p.node = _take_proj_node(u, kind, p.key)
	p.node.global_position = p.pos
	if absf(dir.y) < 0.995:
		p.node.look_at(p.pos + dir, Vector3.UP)
	_projs.append(p)
	# A small flash at the thrower's hand in their colour: you can see who it came from.
	if not kind in ["arrow", "tengri"] and not kind in PHYSICAL:   # thrown things are not magic: no flash
		vfx.glow(p.pos, p.col, 0.45, 0.14)


func _proj_color(u: Unit, kind: String) -> Color:
	match kind:
		"light": return Abilities.LIFE
		"curse": return Abilities.CURSE
		"astray": return Abilities.CURSE.lerp(Color(0.4, 1.0, 0.5), 0.4)
		"tamu": return Abilities.TAMU
		"ember": return Color(1.0, 0.55, 0.15)
		"tengri": return Color(0.85, 1.0, 0.7)
	return u.hero.color


func _take_proj_node(u: Unit, kind: String, key: String) -> Node3D:
	if _pool.has(key) and not _pool[key].is_empty():
		var n: Node3D = _pool[key].pop_back()
		n.visible = true
		for t in n.find_children("*", "CPUParticles3D", true, false):
			(t as CPUParticles3D).restart()
		return n
	var holder := Node3D.new()
	add_child(holder)
	var c := _proj_color(u, kind)
	match kind:
		"arrow", "tengri":
			_arrow(holder, c, kind == "tengri")
		"axe":
			var spin := Node3D.new()
			holder.add_child(spin)
			var handle := BoxMesh.new()
			handle.size = Vector3(0.035, 0.5, 0.035)
			_part(spin, handle, Color(0.36, 0.24, 0.13), Vector3.ZERO, Vector3.ZERO)
			var blade := PrismMesh.new()
			blade.size = Vector3(0.02, 0.18, 0.2)
			_part(spin, blade, Color(0.72, 0.72, 0.75), Vector3(0, 0.2, 0.08), Vector3(PI / 2.0, 0, 0), 0.6)
		"stone":
			var s := SphereMesh.new()
			s.radius = 0.05
			s.height = 0.1
			_part(holder, s, Color(0.5, 0.47, 0.42), Vector3.ZERO, Vector3.ZERO)
		"snare":
			var b := TorusMesh.new()
			b.inner_radius = 0.08
			b.outer_radius = 0.12
			_part(holder, b, Color(0.22, 0.16, 0.1), Vector3.ZERO, Vector3.ZERO)
		_:
			# A solid ball in the thrower's colour (it reads in sunlight, unlike a glow that burns to
			# white), a faint halo in their side's colour, and a thin trail back to where it came from.
			var size: float = { "light": 0.45, "curse": 0.55, "tamu": 0.6, "ember": 0.75, "astray": 0.6 }.get(kind, 0.5)
			var ball := SphereMesh.new()
			ball.radius = size * 0.16
			ball.height = size * 0.32
			ball.radial_segments = 12
			ball.rings = 6
			var bm := StandardMaterial3D.new()
			bm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			bm.albedo_color = c
			ball.material = bm
			var mi := MeshInstance3D.new()
			mi.mesh = ball
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			holder.add_child(mi)
			vfx.core(holder, Color(GameData.TEAM_COLOR[u.team], 0.55), size * 0.6)
			vfx.trail(holder, Color(c, 0.6), size * 0.16, 24, 0.25)
	return holder


func _arrow(holder: Node3D, c: Color, big: bool) -> void:
	var s := 2.2 if big else 1.0
	var shaft := CylinderMesh.new()
	shaft.top_radius = 0.011 * s
	shaft.bottom_radius = 0.011 * s
	shaft.height = 0.8 * s
	shaft.radial_segments = 6
	shaft.rings = 1
	_part(holder, shaft, Color(0.45, 0.32, 0.18), Vector3.ZERO, Vector3(-PI / 2.0, 0, 0))
	var head := CylinderMesh.new()
	head.top_radius = 0.0
	head.bottom_radius = 0.03 * s
	head.height = 0.12 * s
	head.radial_segments = 6
	head.rings = 1
	_part(holder, head, Color(0.75, 0.75, 0.78), Vector3(0, 0, -0.45 * s), Vector3(-PI / 2.0, 0, 0), 0.8)
	var fl := BoxMesh.new()
	fl.size = Vector3(0.004 * s, 0.06 * s, 0.14 * s)
	_part(holder, fl, c, Vector3(0, 0, 0.32 * s), Vector3.ZERO)
	_part(holder, fl, c, Vector3(0, 0, 0.32 * s), Vector3(0, 0, PI / 2.0))
	if big:
		vfx.core(holder, c.lerp(Color.WHITE, 0.5), 1.6)
		vfx.trail(holder, c, 0.5, 60, 0.7)
	else:
		vfx.trail(holder, Color(c, 0.6), 0.06, 16, 0.18)


func _part(parent: Node3D, mesh: Mesh, col: Color, pos: Vector3, rot: Vector3, metal := 0.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	var m := StandardMaterial3D.new()
	m.albedo_color = col
	m.metallic = metal
	m.roughness = 0.4 if metal > 0.0 else 0.8
	mi.material_override = m
	mi.position = pos
	mi.rotation = rot
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


func _release(p: Proj) -> void:
	p.node.visible = false
	for t in p.node.find_children("*", "CPUParticles3D", true, false):
		(t as CPUParticles3D).emitting = false
	if not _pool.has(p.key):
		_pool[p.key] = []
	_pool[p.key].append(p.node)


func _try_fire(u: Unit) -> void:
	if u.fire_t > 0.0:
		return
	var k := u.kit
	u.fire_t = k.fire_cd
	u.play_attack()
	Abilities.reveal_disguise(self, u)
	if k.melee:
		fx.swing(u.pos2(), u.ang, k.arc, k.range + u.r, 0.15, u.hero.color)
		for e in units:
			if not e.alive or e.team == u.team or e.untouchable():
				continue
			var d := u.pos2().distance_to(e.pos2())
			if d > k.range + u.r + e.r * 0.6:
				continue
			if absf(e.global_position.y - u.global_position.y) > 1.8:
				continue  # out of reach above or below (a mound, a crater)
			if d > u.r + e.r + 0.1 and _ang_diff(atan2(e.pos2().y - u.pos2().y, e.pos2().x - u.pos2().x), u.ang) > k.arc / 2.0:
				continue
			if not world.line_of_sight(u.chest(), e.chest()):
				continue
			# A swing aimed high at a target close by counts as a head hit.
			var head: bool = u.pitch > 0.05 and d < k.range + u.r
			damage(u, e, k.damage, u.pos2(), head)
		if u.is_player:
			sound.emit("swing")
	else:
		var dmg: float = k.damage
		var speed: float = k.proj_speed
		var kind := "orb"
		match String(u.hero.key):
			"mergen":
				kind = "arrow"
				# A patient draw hits harder; shooting down from high ground flies faster.
				dmg = lerpf(30.0, 60.0, clampf((u.since_fire - 0.4) / 1.0, 0.0, 1.0))
				if u.pitch < -0.05:
					speed *= 1.25
			"sulmus": kind = "curse"
			"umay": kind = "light"
			"erlik": kind = "tamu"
		u.since_fire = 0.0
		shoot(u, u.aim_dir(), dmg, speed, k.range, k.proj_radius, kind)
		if u.is_player:
			sound.emit({ "arrow": "bow", "curse": "strike", "tamu": "strike" }.get(kind, "orb"))


func _try_slot(u: Unit, slot: String) -> void:
	var timer := slot + "_t"
	if float(u.get(timer)) > 0.0 or not u.alive:
		return
	if not Abilities.use(self, u, slot):
		u.set(timer, 0.4)   # nothing to use it on; try again shortly
		return
	if not (slot == "skill2" and u.hero.key == "albasti"):
		Abilities.reveal_disguise(self, u)
	u.set(timer, AbilityData.cooldown(u.hero.key, slot))
	u.play_attack()
	_count(u, slot)
	line.emit(u, slot)
	if u.is_player:
		sound.emit("skill")


func _try_ult(u: Unit) -> void:
	if u.ult < 100.0 or not u.alive or not u.can_act():
		return
	u.ult = 0.0
	Abilities.reveal_disguise(self, u)
	var nm := AbilityData.name_of(u.hero.key, "ult")
	feed.emit(Loc.t("feed_ult") % [u.hero.name, nm], u.team)
	if u.is_player:
		sound.emit("ult")
		banner.emit(nm, u.hero.name)
	u.play_attack()
	Abilities.ult(self, u)
	_count(u, "ult")
	line.emit(u, "ult")


func _count(u: Unit, slot: String) -> void:
	var k := "%s:%s" % [u.hero.key, slot]
	uses[k] = int(uses.get(k, 0)) + 1


# ------------------------------------------------------------------------------ wolves and shades

func add_zone(kind: String, src: Unit, p: Vector2, r: float, life: float, node: Node3D) -> Dictionary:
	var z := { kind = kind, src = src, p = p, r = r, life = life, tick = 0.0, node = node }
	zones.append(z)
	return z


## A spirit wolf (Asena) or a shade of the dead (Erlik) that hunts the nearest foe.
## soul: for a shade, the fallen hero whose shape it takes.
func add_wolf(owner: Unit, p: Vector2, ang: float, life: float, shade: bool, soul := {}) -> void:
	var w := SpiritWolf.new()
	w.team = owner.team
	w.owner_unit = owner
	w.p = p
	w.ang = ang
	w.life = life
	w.shade = shade
	w.soul = GameData.HEROES.find(soul) if shade else -1
	if owner.is_player:
		sound.emit("howl" if not shade else "strike")
	w.node = _build_shade(soul, 1 - owner.team) if shade else _build_wolf(owner.hero.color)
	if shade and w.soul < 0:   # a random shape was chosen: remember it for the clients
		w.soul = GameData.HEROES.find(w.node.get_meta("soul", {}))
	_proj_seq += 1
	w.id = _proj_seq
	_wolves.append(w)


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
	var glow := Node3D.new()
	glow.position = Vector3(0, 0.45, 0)
	t.add_child(glow)
	vfx.core(glow, Abilities.STAR, 1.2)
	vfx.trail(glow, Abilities.STAR, 0.3, 24, 0.45)
	return t


## Erlik's shade (#34): the fallen hero themself, risen as a ghost. It is their own model, running,
## in a see-through dead-soul material: a pale glow at the edges, a dark smoky core, slow bands
## drifting up through it, and a faint ember of Erlik's red. With no fallen hero to hand, a random
## hero of the other side.
func _build_shade(soul: Dictionary, team: int) -> Node3D:
	var t := Node3D.new()
	add_child(t)
	if soul.is_empty():
		var pool := GameData.HEROES.filter(func(h: Dictionary) -> bool: return int(h.side) == team)
		soul = pool[randi() % pool.size()] if not pool.is_empty() else GameData.HEROES[0]
	t.set_meta("soul", soul)
	var holder := Unit.build_model(soul, team, 0.35, t)
	var mat := ShaderMaterial.new()
	mat.shader = _shade_shader()
	for mi: MeshInstance3D in holder.find_children("*", "MeshInstance3D", true, false):
		mi.material_override = mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	if holder.has_meta("anim"):
		var tree: AnimationTree = holder.get_meta("anim")
		tree.set("parameters/move/blend_amount", 1.0)   # it runs at its prey
		tree.set("parameters/pace/scale", 0.8)
	var ember := Node3D.new()
	ember.position.y = 0.9
	t.add_child(ember)
	vfx.trail(ember, Abilities.TAMU, 0.22, 24, 0.5)
	return t


static var _shade_sh: Shader

static func _shade_shader() -> Shader:
	if _shade_sh == null:
		_shade_sh = Shader.new()
		_shade_sh.code = """
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_opaque, blend_mix;
varying vec3 wpos;
void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
	float fres = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);
	float bands = 0.5 + 0.5 * sin(wpos.y * 10.0 - TIME * 2.6 + sin(wpos.x * 5.0 + TIME) * 1.7);
	float flick = 0.92 + 0.08 * sin(TIME * 13.0 + wpos.x * 3.0);
	vec3 core = vec3(0.07, 0.08, 0.10);
	vec3 rim = vec3(0.72, 0.84, 0.92);
	vec3 ember = vec3(0.85, 0.18, 0.12);
	ALBEDO = (mix(core, rim, fres) + rim * bands * 0.10 + ember * (1.0 - fres) * 0.08) * flick;
	ALPHA = clamp(0.30 + fres * 0.65 + bands * 0.08, 0.0, 0.92);
}
"""
	return _shade_sh


# ------------------------------------------------------------------------------ world

func _update_wolves(dt: float) -> void:
	for i in range(_wolves.size() - 1, -1, -1):
		var w := _wolves[i]
		w.life -= dt
		w.bite -= dt
		if w.life <= 0.0:
			var at := Vector3(w.p.x, Steppe.height(w.p.x, w.p.y) + 0.6, w.p.y)
			vfx.glow(at, Abilities.TAMU if w.shade else Abilities.STAR, 1.4, 0.35)
			vfx.smoke(at, Color(0.08, 0.04, 0.05, 0.8) if w.shade else Color(0.8, 0.85, 0.95, 0.5), 0.8, 10, 1.0)
			w.node.queue_free()
			_wolves.remove_at(i)
			continue
		var best: Unit = null
		var bd := 9.0 * M
		for e in units:
			if not e.alive or e.team == w.team or e.untouchable() or e.status("disguise"):
				continue
			var d := e.pos2().distance_to(w.p)
			if d < bd:
				bd = d
				best = e
		if best == null:
			continue
		w.ang = rotate_toward(w.ang, atan2(best.pos2().y - w.p.y, best.pos2().x - w.p.x), dt * 10.0)
		if bd > best.r + 0.2:
			var spd := 2.4 * M if w.shade else 2.9 * M
			w.p = Steppe.clamp_to_field(w.p + Vector2(cos(w.ang), sin(w.ang)) * spd * dt, 0.2)
		elif w.bite <= 0.0:
			w.bite = 0.5 if w.shade else 0.45
			damage(w.owner_unit, best, 18.0 if w.shade else 14.0, w.p)


func _update_projs(dt: float) -> void:
	var space := get_world_3d().direct_space_state
	for i in range(_projs.size() - 1, -1, -1):
		var p := _projs[i]
		if p.kind == "tengri":
			_home(p, dt)
		p.vel.y -= p.grav * dt
		var from := p.pos
		var to := p.pos + p.vel * dt
		p.dist += p.vel.length() * dt
		var out := absf(to.x) > Steppe.HX + 6.0 or absf(to.z) > Steppe.HZ + 6.0 or to.y < -20.0
		var dead := p.dist > p.max_range or out
		var hit_unit: Unit = null
		if not dead:
			# Ray along this frame's flight: the ground and stones stop a shot (unless it is a ghost
			# shot), allies are see-through (except to Umay's light, which mends them), enemy bodies
			# take the hit.
			var exclude: Array[RID] = []
			if p.kind == "light":
				exclude.append(p.src.get_rid())
			else:
				exclude.assign(_team_rids[p.team])
			for h in p.hit:
				if is_instance_valid(h):
					exclude.append((h as Unit).get_rid())
			var mask := World.LAYER_UNITS if p.ghost else (World.LAYER_UNITS | World.LAYER_WORLD)
			var seg_from := from
			for _cast in 4:
				var q := PhysicsRayQueryParameters3D.create(seg_from, to, mask, exclude)
				var hit := space.intersect_ray(q)
				if hit.is_empty():
					break
				var col: Object = hit.collider
				if col is Unit:
					var u: Unit = col
					if u.team == p.team:
						heal(p.src, u, 20.0)
						vfx.glow(hit.position, Abilities.LIFE, 0.9, 0.25)
						dead = true
						to = hit.position
						break
					var head: bool = hit.position.y - u.global_position.y > Unit.HEAD
					if p.dmg > 0.0:
						damage(p.src, u, p.dmg, Vector2(from.x, from.z), head)
					if p.kind == "tamu":
						u.give("burn", 3.0, p.src)
					hit_unit = u
					if p.kind in PHYSICAL:   # a dull chip, not coloured sparks
						vfx.sparks(hit.position, Color(0.45, 0.38, 0.32), 4, 2.5, -p.vel.normalized(), 60.0, 0.05)
					else:
						vfx.sparks(hit.position, p.col, 6, 3.5, -p.vel.normalized(), 60.0, 0.06)
					if p.pierce:
						p.hit[u] = true
						exclude.append(u.get_rid())
						seg_from = hit.position
						continue
					dead = true
					to = hit.position
				else:
					vfx.sparks(hit.position, Color(0.62, 0.55, 0.42), 5, 2.5, hit.normal, 50.0, 0.06)
					dead = true
					to = hit.position
				break
		if p.kind == "tengri" and not dead:
			# The Arrow of Tengri ploughs a trench along its whole flight.
			while p.dist >= p.trench_next:
				var t := Vector2(to.x, to.z)
				var low := to.y - Steppe.height(t.x, t.y) < 3.0   # only ploughs while skimming the ground
				if low and absf(t.x) < Steppe.HX - 1.0 and absf(t.y) < Steppe.HZ - 1.0:
					world.dig(t.x, t.y, TRENCH_CRATER)
					fx.dirt(Vector3(t.x, Steppe.height(t.x, t.y) + 0.3, t.y), TRENCH_CRATER * 0.6)
				p.trench_next += TRENCH_STEP
		p.pos = to
		if dead:
			if not out:
				Abilities.impact(self, p.src, p.kind, to, hit_unit)
			_release(p)
			_projs.remove_at(i)


## The Arrow of Tengri bends toward the foe it was meant for.
func _home(p: Proj, dt: float) -> void:
	var best: Unit = null
	var ba := 0.6
	for e in units:
		if not e.alive or e.team == p.team or e.untouchable() or p.hit.has(e):
			continue
		var to := e.chest() - p.pos
		if to.length() > 30.0:
			continue
		var a := p.vel.angle_to(to)
		if a < ba:
			ba = a
			best = e
	if best != null:
		var want := (best.chest() - p.pos).normalized() * p.speed
		p.vel = p.vel.lerp(want, minf(1.0, dt * 3.0)).normalized() * p.speed


func _update_point(dt: float) -> void:
	on_point[0] = 0
	on_point[1] = 0
	for u in units:
		if u.alive and not u.status("hidden") and not u.status("swallowed") and u.pos2().distance_to(Steppe.POINT) < Steppe.POINT_R:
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
		feed.emit(Loc.t("feed_took") % GameData.team_name(owner_team), owner_team)
		world.set_point_owner(owner_team)
		if player != null:
			var ours := owner_team == player.team
			banner.emit(Loc.t("taken_title") if ours else Loc.t("lost_title"), Loc.t("taken_sub") if ours else Loc.t("lost_sub2"))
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


func _respawn(u: Unit, slot: int) -> void:
	Abilities.clear_all(self, u)
	u.set_alive(true)
	u.refill()
	u.invuln = 1.5
	u.saved_used = false
	u.respawn = 0.0
	_place_at_spawn(u, slot)
	line.emit(u, "spawn")
	if u.is_player:
		sound.emit("respawn")
	if u.ai != null:
		u.ai.tgt = null


## A new round: everyone back to their camp at full health.
func respawn_all() -> void:
	var slot := [0, 0, 0, 0, 0, 0, 0, 0]
	for u in units:
		_respawn(u, slot[u.team])
		slot[u.team] += 1


func end_match(w: int) -> void:
	_end(w)


## Where a bot with no enemy in sight should go: the objective of this mode.
func goal_for(u: Unit, off: Vector2) -> Vector2:
	if rules != null:
		return rules.goal_for(u, off)
	return Steppe.POINT + off


func time_left() -> float:
	if rules != null:
		return rules.time_left()
	return maxf(0.0, MATCH_TIME - time)


## The score panel for a viewer on `viewer` team: two big values, two bars, a status line.
func hud(viewer: int) -> Dictionary:
	if rules != null:
		return rules.hud(viewer)
	var st := ""
	var col := Color(0.62, 0.6, 0.56)
	if on_point[0] > 0 and on_point[1] > 0:
		st = Loc.t("contested")
		col = Color(0.91, 0.71, 0.29)
	elif owner_team < 0:
		var p := roundi(absf(prog))
		st = Loc.t("claiming") % Loc.pct(p) if p > 1 else Loc.t("unclaimed")
	else:
		st = Loc.t("our_tree") if owner_team == viewer else Loc.t("enemy_tree")
		col = GameData.TEAM_COLOR[owner_team]
	return {
		big = [Loc.pct(int(score[0])), Loc.pct(int(score[1]))],
		frac = [score[0] / 100.0, score[1] / 100.0],
		status = st, status_col = col, time_left = time_left(),
	}


## Objective markers shown at the screen edge when off screen: pos, label, col.
func marks() -> Array:
	if rules != null:
		return rules.marks()
	return [{ pos = Vector3(0, 1.5, 0), label = Loc.t("kut_tree"), col = GameData.TEAM_COLOR[owner_team] if owner_team >= 0 else Color(0.91, 0.71, 0.29) }]


func _end(w: int) -> void:
	if over or practice:
		return
	over = true
	winner = w
	ended.emit(w)


# ------------------------------------------------------------------------------ network play

## A network match: the seats come from the roster (humans and bots, in the same order on every
## peer). On the host remote humans are driven by their input; on a client (replica) every unit
## is placed from the host's snapshots.
func setup_roster(w: World, effects: Fx, roster: Array, my_peer: int, is_replica: bool, difficulty: int) -> void:
	world = w
	fx = effects
	vfx = Vfx.new()
	vfx.name = "Vfx"
	add_child(vfx)
	replica = is_replica
	var slot := [0, 0]
	for r: Dictionary in roster:
		var h := GameData.HEROES[0]
		for hh in GameData.HEROES:
			if hh.key == r.hero:
				h = hh
		var t: int = r.team
		var mine: bool = r.peer == my_peer
		var human: bool = r.peer > 0
		var skill: Vector3 = GameData.ALLY if t == 0 else GameData.DIFFICULTY[difficulty]
		var u := _spawn(h, t, mine, slot[t], skill)
		slot[t] += 1
		u.player_name = r.name
		if mine:
			player = u
		elif human or replica:
			u.ai = null
			u.dmg_mul = 1.0
			u.peer = r.peer if (human and not replica) else 0
	world.set_point_owner(-1)
	var seed := 0
	for r: Dictionary in roster:
		seed += String(r.hero).hash() & 0xffff
	_name_units(seed)
	mode = Maps.mode()
	match mode:
		"ctf": rules = ModeCtf.new()
		"escort": rules = ModeEscort.new()
		"deathmatch": rules = ModeDeathmatch.new()
	if rules != null:
		rules.setup(self)
	_add_kits()


## Host: a remote player left mid-match; a bot takes their seat.
func seat_to_bot(peer_id: int) -> void:
	for u in units:
		if u.peer == peer_id:
			u.peer = 0
			u.player_name = GameData.bot_name(units.find(u), 0)
			u.ai = BotState.new()
			u.ai.strafe = 1.0


const SNAP_F := 18   ## floats per unit in every snapshot
const STAT_F := 10   ## floats per unit in the slower stats part
## Thrown objects: drawn solid, with no glow, flash or bright trail (they are not magic).
const PHYSICAL := ["axe", "stone", "snare"]
const PROJ_KINDS := ["orb", "arrow", "axe", "stone", "snare", "ember", "curse", "tamu", "light", "tengri", "astray"]
var _snap_n := 0


func snapshot() -> Dictionary:
	var us := PackedFloat32Array()
	us.resize(units.size() * SNAP_F)
	for i in units.size():
		var u := units[i]
		var p := u.global_position
		var o := i * SNAP_F
		var v := [p.x, p.y, p.z, u.ang, u.pitch, u.hp, 1.0 if u.alive else 0.0, u.vel2.x, u.vel2.y, u.shield_t, u.stun,
			u.invuln, float(u.attack_n), u.respawn, float(u.ghost_code + 4 * (_hero_index(u.disguise_key) + 1)), u.armor, u.shield, u.over]
		for k in SNAP_F:
			us[o + k] = v[k]
	var ps := PackedFloat32Array()
	for p in _projs:
		var ki := PROJ_KINDS.find(p.kind)
		ps.append_array([p.id, units.find(p.src), maxi(ki, 0), p.pos.x, p.pos.y, p.pos.z, p.vel.x, p.vel.y, p.vel.z])
	var ws := PackedFloat32Array()
	for w in _wolves:
		ws.append_array([w.id, w.p.x, w.p.y, w.ang, (2.0 + w.soul) if w.shade else 0.0, units.find(w.owner_unit)])   # shade: 2 + its hero (1 = unknown)
	var d := { t = time, u = us, p = ps, wo = ws, s = [score[0], score[1], owner_team, prog, on_point[0], on_point[1]], over = over, w = winner }
	_snap_n += 1
	if _snap_n % 8 == 1 or over:   # the slow part: about twice a second
		var st := PackedFloat32Array()
		for u in units:
			st.append_array([u.ult, float(u.kills), float(u.deaths), u.dealt, u.healed, u.alt_t, u.skill_t, u.skill2_t, u.fire_t, 0.0])
		d.st = st
	if rules != null:
		d.r = rules.snap()
	d.k = kits.mask()
	return d


## Client: the host's state. Positions are eased toward in step_replica.
func apply_snapshot(d: Dictionary) -> void:
	time = d.t
	_snap_units = d.u
	for i in units.size():
		var u := units[i]
		var o := i * SNAP_F
		if o + SNAP_F > _snap_units.size():
			break
		var alive_now := _snap_units[o + 6] > 0.5
		if alive_now != u.alive:
			u.set_alive(alive_now)
			if alive_now:
				u.global_position = Vector3(_snap_units[o], _snap_units[o + 1], _snap_units[o + 2])
		u.hp = _snap_units[o + 5]
		u.vel2 = Vector2(_snap_units[o + 7], _snap_units[o + 8])
		u.shield_t = _snap_units[o + 9]
		u.stun = _snap_units[o + 10]
		u.invuln = _snap_units[o + 11]
		u.respawn = _snap_units[o + 13]
		u.armor = _snap_units[o + 15]
		u.shield = _snap_units[o + 16]
		u.over = _snap_units[o + 17]
		var vis := int(_snap_units[o + 14])
		var gc := vis % 4
		if gc != u.ghost_code:
			u.set_ghost(gc != 0, gc == 1)
		var dk := "" if vis / 4 == 0 else String(GameData.HEROES[clampi(vis / 4 - 1, 0, GameData.HEROES.size() - 1)].key)
		if dk != u.disguise_key:
			if dk == "":
				u.clear_disguise()
			else:
				u.set_disguise(GameData.HEROES[vis / 4 - 1])
		var an := int(_snap_units[o + 12])
		if an > u.attack_n:
			u.play_attack()
			if u == player:
				sound.emit("swing" if u.kit.melee else "bow")
		u.attack_n = an
		if u != player:
			u.ang = _snap_units[o + 3]
			u.pitch = _snap_units[o + 4]
	if d.has("st"):
		apply_snapshot_stats(d.st)
	_apply_rest(d)


func apply_snapshot_stats(st: PackedFloat32Array) -> void:
	for i in mini(units.size(), st.size() / STAT_F):
		var u := units[i]
		var o := i * STAT_F
		u.ult = st[o]
		u.kills = int(st[o + 1])
		u.deaths = int(st[o + 2])
		u.dealt = st[o + 3]
		u.healed = st[o + 4]
		u.alt_t = st[o + 5]
		u.skill_t = st[o + 6]
		u.skill2_t = st[o + 7]
		u.fire_t = st[o + 8]


func _hero_index(key: String) -> int:
	for i in GameData.HEROES.size():
		if GameData.HEROES[i].key == key:
			return i
	return -1


## Client: spirit wolves and shades as the host has them.
func _apply_wolves(ws: PackedFloat32Array) -> void:
	var seen := {}
	for j in range(0, ws.size() - 5, 6):
		var id := int(ws[j])
		seen[id] = true
		var w: SpiritWolf = null
		for x in _wolves:
			if x.id == id:
				w = x
		if w == null:
			var oi := int(ws[j + 5])
			if oi < 0 or oi >= units.size():
				continue
			w = SpiritWolf.new()
			w.id = id
			w.shade = ws[j + 4] > 0.5
			w.soul = int(round(ws[j + 4])) - 2 if w.shade else -1
			w.owner_unit = units[oi]
			w.team = w.owner_unit.team
			var sh: Dictionary = GameData.HEROES[w.soul] if w.soul >= 0 and w.soul < GameData.HEROES.size() else {}
			w.node = _build_shade(sh, 1 - w.team) if w.shade else _build_wolf(w.owner_unit.hero.color)
			_wolves.append(w)
		w.p = Vector2(ws[j + 1], ws[j + 2])
		w.ang = ws[j + 3]
	for i in range(_wolves.size() - 1, -1, -1):
		if not seen.has(_wolves[i].id):
			_wolves[i].node.queue_free()
			_wolves.remove_at(i)


func _apply_rest(d: Dictionary) -> void:
	if d.has("k") and kits != null:
		kits.apply_mask(int(d.k))
	if d.has("wo"):
		_apply_wolves(d.wo)
	var s: Array = d.s
	score[0] = s[0]
	score[1] = s[1]
	if int(s[2]) != owner_team:
		owner_team = int(s[2])
		world.set_point_owner(owner_team)
	prog = s[3]
	on_point[0] = int(s[4])
	on_point[1] = int(s[5])
	# projectiles: show what the host has in flight
	var seen := {}
	var pa: PackedFloat32Array = d.p
	for j in range(0, pa.size() - 8, 9):
		var id := int(pa[j])
		seen[id] = true
		if not _rprojs.has(id):
			var si := int(pa[j + 1])
			if si < 0 or si >= units.size():
				continue
			var src := units[si]
			var kind: String = PROJ_KINDS[clampi(int(pa[j + 2]), 0, PROJ_KINDS.size() - 1)]
			var key := "%s|%s" % [src.hero.key, kind]
			_rprojs[id] = { node = _take_proj_node(src, kind, key), key = key }
		var rp: Dictionary = _rprojs[id]
		rp.pos = Vector3(pa[j + 3], pa[j + 4], pa[j + 5])
		rp.vel = Vector3(pa[j + 6], pa[j + 7], pa[j + 8])
	for id in _rprojs.keys():
		if not seen.has(id):
			var rp: Dictionary = _rprojs[id]
			var tmp := Proj.new()
			tmp.node = rp.node
			tmp.key = rp.key
			_release(tmp)
			_rprojs.erase(id)
	if rules != null and d.has("r"):
		rules.apply(d.r)
	if d.over and not over:
		over = true
		winner = d.w
		ended.emit(winner)


## Client frame: ease every unit toward its last known place, fly projectiles on, aim our own
## hero straight from the local input so the view never lags.
func step_replica(dt: float, pc: Dictionary) -> void:
	time += dt
	for i in units.size():
		var u := units[i]
		var o := i * SNAP_F
		if o + SNAP_F > _snap_units.size() or not u.alive:
			continue
		var want := Vector3(_snap_units[o], _snap_units[o + 1], _snap_units[o + 2]) + Vector3(u.vel2.x, 0, u.vel2.y) * 0.05
		want.y = maxf(want.y, Steppe.height(want.x, want.z))   # never drawn under the ground
		u.global_position = u.global_position.lerp(want, minf(1.0, dt * 14.0))
		if u == player:
			u.ang = pc.get("yaw", u.ang)
			u.pitch = pc.get("pitch", u.pitch)
	for rp in _rprojs.values():
		if rp.has("pos"):
			rp.pos += rp.vel * dt
			(rp.node as Node3D).global_position = rp.pos
	if rules != null:
		rules.replica_tick(dt)
	tick_visuals(dt)
