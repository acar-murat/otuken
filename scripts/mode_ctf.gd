class_name ModeCtf
extends RefCounted
## Tuğ Kapma (capture the flag), best of three rounds. Each khanate's tuğ (horse-tail war standard)
## stands at its base. Touch the enemy tuğ to seize it, carry it to your own tuğ while yours is at
## home: that wins the round. A dropped tuğ goes home when its own side touches it, or after 12 s.

const ROUND_TIME := 180.0
const ROUNDS_TO_WIN := 2
const MAX_ROUNDS := 5
const TOUCH := 1.5            ## metres: pick up, return or score
const AUTO_RETURN := 12.0
const CARRY_SLOW := 0.85
const BREAK := 4.0            ## seconds between rounds

var m: Match
var flags: Array[Dictionary] = []   ## per team: home, pos, carrier, dropped_t, node
var rounds_won: Array[int] = [0, 0]
var round_no := 1
var round_start := 0.0
var break_until := -1.0


func setup(match_node: Match) -> void:
	m = match_node
	var homes: Array = Maps.get_map().flags
	for t in 2:
		var f := { home = homes[t] as Vector2, pos = homes[t] as Vector2, carrier = null, dropped_t = -1.0, node = _build_tug(t) }
		flags.append(f)
		_place_flag(f)
		var h: Vector2 = f.home   # the tuğ's home: a coloured disc that stays when the tuğ is taken
		Props.cylinder(m, Vector3(h.x, m.world.height_at(h.x, h.y) + 0.03, h.y), TOUCH + 0.6, 0.05, Color(GameData.TEAM_COLOR[t], 0.4), Vector3.ZERO, false)


func time_left() -> float:
	return maxf(0.0, ROUND_TIME - (m.time - round_start))


func update(dt: float) -> void:
	if break_until > 0.0:
		if m.time >= break_until:
			break_until = -1.0
			_start_round()
		return
	for t in 2:
		var f := flags[t]
		var c: Unit = f.carrier
		if c != null:
			if not c.alive or c.status("hidden") or c.status("swallowed"):
				_drop(t)
			else:
				f.pos = c.pos2()
		elif f.dropped_t >= 0.0 and m.time - f.dropped_t > AUTO_RETURN:
			_return(t, null)
		_place_flag(f)
	for u in m.units:
		if not u.alive or u.status("hidden") or u.status("swallowed") or u.status("disguise"):
			continue
		var own := flags[u.team]
		var foe := flags[1 - u.team]
		# return our own dropped tuğ
		if own.carrier == null and own.dropped_t >= 0.0 and u.pos2().distance_to(own.pos) < TOUCH:
			_return(u.team, u)
		# seize the enemy tuğ
		if foe.carrier == null and u.pos2().distance_to(foe.pos) < TOUCH:
			foe.carrier = u
			foe.dropped_t = -1.0
			m.feed.emit(Loc.t("feed_seized") % [u.hero.name], u.team)
			m.sound.emit("cap")
			if m.player != null and u.team == m.player.team:
				m.banner.emit(Loc.t("tug_seized"), Loc.t("tug_seized_sub"))
			elif m.player != null:
				m.banner.emit(Loc.t("tug_taken"), Loc.t("tug_taken_sub"))
		# score: carrying their tuğ to ours, with ours at home
		if foe.carrier == u and own.carrier == null and own.dropped_t < 0.0 and u.pos2().distance_to(own.home) < TOUCH + 0.6:
			_round_won(u.team, u)
			return
	if time_left() <= 0.0:
		_round_won(-1, null)


## Network: the state a client needs to show the flags and the rounds.
func snap() -> Array:
	var a := []
	for f in flags:
		a.append_array([f.pos, m.units.find(f.carrier) if f.carrier != null else -1, f.dropped_t])
	a.append_array([rounds_won[0], rounds_won[1], round_no, round_start, break_until])
	return a


func apply(a: Array) -> void:
	for t in 2:
		var f := flags[t]
		f.pos = a[t * 3]
		var ci: int = a[t * 3 + 1]
		f.carrier = m.units[ci] if ci >= 0 and ci < m.units.size() else null
		f.dropped_t = a[t * 3 + 2]
	rounds_won = [int(a[6]), int(a[7])]
	round_no = a[8]
	round_start = a[9]
	break_until = a[10]


func replica_tick(_dt: float) -> void:
	for f in flags:
		_place_flag(f)


func speed_mul(u: Unit) -> float:
	return CARRY_SLOW if carries(u) else 1.0


func carries(u: Unit) -> bool:
	return flags[0].carrier == u or flags[1].carrier == u


## Where a bot without a target should go. Half of each team (by off-set side) raids, the rest
## guards; everyone chases a carrier holding our tuğ.
func goal_for(u: Unit, off: Vector2) -> Vector2:
	var own := flags[u.team]
	var foe := flags[1 - u.team]
	if foe.carrier == u:
		return own.home
	if own.carrier != null:
		return (own.carrier as Unit).pos2()
	if own.dropped_t >= 0.0:
		return own.pos
	if foe.carrier != null:
		return (foe.carrier as Unit).pos2() + off * 0.6
	var raider: bool = off.y > 0.0 or float(u.kit.speed) > 5.0
	return (foe.pos + off * 0.5) if raider else (own.home + off * 0.7 + (Vector2.RIGHT if u.team == 0 else Vector2.LEFT) * 2.5)


func hud(viewer: int) -> Dictionary:
	var st := ""
	var col := Color(0.62, 0.6, 0.56)
	var own := flags[viewer]
	var foe := flags[1 - viewer]
	if break_until > 0.0:
		st = Loc.t("round_next") % (round_no + 1)
	elif foe.carrier != null and own.carrier != null:
		st = Loc.t("tug_both")
		col = Color(0.91, 0.71, 0.29)
	elif foe.carrier != null:
		st = Loc.t("tug_ours_have")
		col = GameData.TEAM_COLOR[viewer]
	elif own.carrier != null:
		st = Loc.t("tug_they_have")
		col = GameData.TEAM_COLOR[1 - viewer]
	else:
		st = Loc.t("round_n") % round_no
	return {
		big = [str(rounds_won[0]), str(rounds_won[1])],
		frac = [rounds_won[0] / float(ROUNDS_TO_WIN), rounds_won[1] / float(ROUNDS_TO_WIN)],
		status = st, status_col = col, time_left = time_left(),
	}


func marks() -> Array:
	var out := []
	for t in 2:
		var f := flags[t]
		var lbl := Loc.t("tug") if f.carrier == null else Loc.t("tug_carried")
		out.append({ pos = Vector3(f.pos.x, m.world.height_at(f.pos.x, f.pos.y) + 3.2, f.pos.y), label = lbl, col = GameData.TEAM_COLOR[t] })
	return out


# ------------------------------------------------------------------------------ rules

func _drop(t: int) -> void:
	var f := flags[t]
	var c: Unit = f.carrier
	f.carrier = null
	f.pos = c.pos2()
	f.dropped_t = m.time
	m.feed.emit(Loc.t("feed_dropped") % GameData.team_name(t), t)


func _return(t: int, by: Unit) -> void:
	var f := flags[t]
	f.carrier = null
	f.dropped_t = -1.0
	f.pos = f.home
	m.feed.emit(Loc.t("feed_returned") % GameData.team_name(t), t)
	if by != null:
		m.fx.ring(f.home, 0.3, 2.5, 0.6, GameData.TEAM_COLOR[t], 0.3)


func _round_won(w: int, by: Unit) -> void:
	if w >= 0:
		rounds_won[w] += 1
		m.score[w] = 100.0 * rounds_won[w] / ROUNDS_TO_WIN
		m.feed.emit(Loc.t("feed_captured") % [by.hero.name, GameData.team_name(w)], w)
		m.fx.ring(flags[w].home, 0.5, 5.0, 0.9, GameData.TEAM_COLOR[w], 0.4)
	m.sound.emit("cap")
	if rounds_won[0] >= ROUNDS_TO_WIN or rounds_won[1] >= ROUNDS_TO_WIN:
		m.end_match(0 if rounds_won[0] > rounds_won[1] else 1)
		return
	if round_no >= MAX_ROUNDS:
		m.end_match(-1 if rounds_won[0] == rounds_won[1] else (0 if rounds_won[0] > rounds_won[1] else 1))
		return
	if m.player != null:
		var title := Loc.t("round_draw") if w < 0 else (Loc.t("round_won") if w == m.player.team else Loc.t("round_lost"))
		m.banner.emit(title, "%d – %d" % [rounds_won[m.player.team], rounds_won[1 - m.player.team]])
	for t in 2:
		flags[t].carrier = null
		flags[t].dropped_t = -1.0
		flags[t].pos = flags[t].home
		_place_flag(flags[t])
	break_until = m.time + BREAK


func _start_round() -> void:
	round_no += 1
	round_start = m.time
	m.respawn_all()
	if m.player != null:
		m.banner.emit(Loc.t("round_n") % round_no, Loc.t("ctf_sub"))


# ------------------------------------------------------------------------------ the tuğ

func _place_flag(f: Dictionary) -> void:
	var n: Node3D = f.node
	var c: Unit = f.carrier
	if c != null:
		# on the carrier's back, leaning out over the left shoulder (the camera sits over the right)
		var back := Vector3(cos(c.ang), 0, sin(c.ang))
		var left := Vector3(sin(c.ang), 0, -cos(c.ang))
		n.global_position = c.global_position + Vector3(0, 0.3, 0) - back * 0.35 + left * 0.45
		n.rotation = Vector3(0, -c.ang, 0)
		n.rotate_object_local(Vector3.RIGHT, 0.35)
	else:
		n.global_position = Vector3(f.pos.x, m.world.height_at(f.pos.x, f.pos.y), f.pos.y)
		n.rotation = Vector3(0, m.time * 0.6, 0) if f.dropped_t >= 0.0 else Vector3.ZERO


## A tuğ: a tall pole topped with a gilded spike and a drooping horse-tail, a team-coloured banner.
func _build_tug(t: int) -> Node3D:
	var n := Node3D.new()
	n.name = "Tug%d" % t
	m.add_child(n)
	var tc: Color = GameData.TEAM_COLOR[t]
	Props.cylinder(n, Vector3(0, 1.6, 0), 0.05, 3.2, Color(0.35, 0.24, 0.14))
	Props.sphere(n, Vector3(0, 3.25, 0), Vector3(0.16, 0.16, 0.16), Color(0.91, 0.71, 0.29))
	Props.cylinder(n, Vector3(0, 3.42, 0), 0.025, 0.32, Color(0.91, 0.71, 0.29))
	for i in 9:   # the horse-tail
		var a := TAU * i / 9.0
		Props.cylinder(n, Vector3(cos(a) * 0.1, 2.75, sin(a) * 0.1), 0.045, 0.75, Color(0.92, 0.9, 0.86) if i % 2 == 0 else Color(0.12, 0.1, 0.09), Vector3(sin(a) * 8.0, 0, -cos(a) * 8.0), false)
	Props.box(n, Vector3(0.42, 2.25, 0), Vector3(0.78, 0.55, 0.03), tc)
	var l := OmniLight3D.new()
	l.distance_fade_enabled = true   # far lights are not drawn (each one costs a pass in Compatibility)
	l.distance_fade_begin = 40.0
	l.distance_fade_length = 8.0
	l.position = Vector3(0, 2.6, 0)
	l.light_color = tc
	l.light_energy = 1.2
	l.omni_range = 4.0
	n.add_child(l)
	return n
