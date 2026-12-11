class_name ModeFfa
extends RefCounted
## Herkes Herkese (Free-for-all) on the Ötüken plain: eight heroes, every one on their own side.
## The first to KILLS_TO_WIN takedowns, or the one ahead when time runs out, wins.
## Each unit's `team` is its own index (0 is the player), so every "same team" check in the
## game means "the same hero" here; spawns are spread over the field (Match._ffa_spot).

const MATCH_TIME := 420.0
const KILLS_TO_WIN := 20
const SIZE := 8

var m: Match


func setup(match_node: Match) -> void:
	m = match_node


func time_left() -> float:
	return maxf(0.0, MATCH_TIME - m.time)


## The best score and whose it is (-1 when two or more share it).
func leader() -> Vector2i:
	var best := -1
	var who := -1
	for u in m.units:
		if u.kills > best:
			best = u.kills
			who = u.team
		elif u.kills == best:
			who = -1
	return Vector2i(who, best)


func update(_dt: float) -> void:
	var l := leader()
	if l.y >= KILLS_TO_WIN and l.x >= 0:
		m.end_match(l.x)
	elif time_left() <= 0.0:
		m.end_match(l.x)


func snap() -> Array:
	return []


func apply(_a: Array) -> void:
	pass


func replica_tick(_dt: float) -> void:
	pass


func speed_mul(_u: Unit) -> float:
	return 1.0


## No objective: bots with nobody in sight hunt the nearest hero still standing.
func goal_for(u: Unit, off: Vector2) -> Vector2:
	var best := Vector2.ZERO
	var bd := INF
	for e in m.units:
		if e.alive and e != u:
			var d := u.pos2().distance_squared_to(e.pos2())
			if d < bd:
				bd = d
				best = e.pos2()
	return best + off * 0.5 if bd < INF else off * 1.6


## Your rank among everyone (1 = leading; ties share the better rank).
func rank_of(team: int) -> int:
	var mine := 0
	for u in m.units:
		if u.team == team:
			mine = u.kills
	var r := 1
	for u in m.units:
		if u.kills > mine:
			r += 1
	return r


func hud(viewer: int) -> Dictionary:
	var mine := 0
	var top := 0
	for u in m.units:
		if u.team == viewer:
			mine = u.kills
		else:
			top = maxi(top, u.kills)
	return {
		big = [str(mine), str(top)],
		frac = [mine / float(KILLS_TO_WIN), top / float(KILLS_TO_WIN)],
		status = Loc.t("ffa_status") % [KILLS_TO_WIN, rank_of(viewer), m.units.size()], status_col = Color(0.62, 0.6, 0.56),
		time_left = time_left(),
	}


func marks() -> Array:
	return []
