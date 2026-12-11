class_name Stats
extends RefCounted
## Your statistics (#21), kept on this device in user://stats.cfg: the career totals, each hero's
## and each mode's record. Written once at the end of every real match (not the menu's demo or the
## tutorial). Later these can be sent to the server profile once accounts exist.

const PATH := "user://stats.cfg"
const CAREER_KEYS := ["matches", "wins", "losses", "draws", "kills", "deaths", "assists", "dealt", "healed", "best_streak", "time"]

static var career := {}
static var heroes := {}          ## hero key -> { matches, wins, kills, deaths, time }
static var modes := {}           ## mode -> { matches, wins }
static var _loaded := false


static func load_all() -> void:
	if _loaded:
		return
	_loaded = true
	var cfg := ConfigFile.new()
	if cfg.load(PATH) == OK:
		career = cfg.get_value("stats", "career", {})
		heroes = cfg.get_value("stats", "heroes", {})
		modes = cfg.get_value("stats", "modes", {})
	for k in CAREER_KEYS:
		if not career.has(k):
			career[k] = 0


static func save() -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("stats", "career", career)
	cfg.set_value("stats", "heroes", heroes)
	cfg.set_value("stats", "modes", modes)
	cfg.save(PATH)


## One finished match. `result`: 1 won, 0 draw, -1 lost.
static func record(hero_key: String, mode: String, result: int, kills: int, deaths: int, assists: int,
		dealt: float, healed: float, best_streak: int, seconds: float) -> void:
	load_all()
	career.matches += 1
	career.wins += 1 if result > 0 else 0
	career.losses += 1 if result < 0 else 0
	career.draws += 1 if result == 0 else 0
	career.kills += kills
	career.deaths += deaths
	career.assists += assists
	career.dealt += int(dealt)
	career.healed += int(healed)
	career.best_streak = maxi(int(career.best_streak), best_streak)
	career.time += int(seconds)
	var h: Dictionary = heroes.get(hero_key, { matches = 0, wins = 0, kills = 0, deaths = 0, time = 0 })
	h.matches += 1
	h.wins += 1 if result > 0 else 0
	h.kills += kills
	h.deaths += deaths
	h.time += int(seconds)
	heroes[hero_key] = h
	var md: Dictionary = modes.get(mode, { matches = 0, wins = 0 })
	md.matches += 1
	md.wins += 1 if result > 0 else 0
	modes[mode] = md
	save()
	Log.i("stats", "recorded %s in %s: result %d, %d/%d/%d, %d dealt, %d healed, streak %d, %ds" % [hero_key, mode, result, kills, deaths, assists, int(dealt), int(healed), best_streak, int(seconds)])


## The hero with the most matches, or "" before the first match.
static func most_played() -> String:
	load_all()
	var best := ""
	var n := 0
	for k in heroes:
		if int(heroes[k].matches) > n:
			n = int(heroes[k].matches)
			best = k
	return best


static func win_rate(wins: int, matches: int) -> int:
	return roundi(100.0 * wins / matches) if matches > 0 else 0


static func kd(kills: int, deaths: int) -> String:
	return "%.2f" % (float(kills) / maxf(deaths, 1.0))


## 1 h 05 m, or 12 m.
static func duration(seconds: int) -> String:
	var m := seconds / 60
	return "%d h %02d m" % [m / 60, m % 60] if m >= 60 else "%d m" % m
