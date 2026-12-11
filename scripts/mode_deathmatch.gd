class_name ModeDeathmatch
extends RefCounted
## Ölüm Maçı (Team Deathmatch) on the Ötüken plain: no objective, every takedown scores one for
## your side. The first side to KILLS_TO_WIN, or the side ahead when time runs out, wins.

const MATCH_TIME := 480.0
const KILLS_TO_WIN := 30

var m: Match


func setup(match_node: Match) -> void:
	m = match_node


func time_left() -> float:
	return maxf(0.0, MATCH_TIME - m.time)


func team_kills() -> Array[int]:
	var k: Array[int] = [0, 0]
	for u in m.units:
		k[u.team] += u.kills
	return k


func update(_dt: float) -> void:
	var k := team_kills()
	for t in 2:
		if k[t] >= KILLS_TO_WIN:
			m.end_match(t)
			return
	if time_left() <= 0.0:
		m.end_match(-1 if k[0] == k[1] else (0 if k[0] > k[1] else 1))


# kills travel with the units in network snapshots, so the rules have nothing of their own to send
func snap() -> Array:
	return []


func apply(_a: Array) -> void:
	pass


func replica_tick(_dt: float) -> void:
	pass


func speed_mul(_u: Unit) -> float:
	return 1.0


## No objective: bots with nobody in sight sweep through the middle towards the enemy camp.
func goal_for(u: Unit, off: Vector2) -> Vector2:
	var foe: Vector2 = Steppe.SPAWN[1 - u.team]
	return foe * 0.35 + off * 1.6


func hud(_viewer: int) -> Dictionary:
	var k := team_kills()
	return {
		big = [str(k[0]), str(k[1])],
		frac = [k[0] / float(KILLS_TO_WIN), k[1] / float(KILLS_TO_WIN)],
		status = Loc.t("dm_status") % KILLS_TO_WIN, status_col = Color(0.62, 0.6, 0.56), time_left = time_left(),
	}


func marks() -> Array:
	return []
