class_name Maps
extends RefCounted
## The battlefields and the game mode each one is built for. Every map uses the same field
## (Steppe.HX x Steppe.HZ, team camps at the ends) with its own mounds, cover, landmarks and goal.
## Lore: docs/lore/maps.md.

enum Ob { BALBAL, ROCK, TREE }   # same values as Steppe.Ob

const LIST := [
	{
		key = "otuken", mode = "control",
		name = { tr = "Ötüken", en = "Ötüken" },
		mode_name = { tr = "Kut Ağacı", en = "Kut Tree" },
		desc = {
			tr = "Kutsal ovada Kut Ağacı'nı tut. Tarafının hâkimiyeti %100'e ulaşan kazanır.",
			en = "Hold the Kut Tree on the sacred plain. The first side to reach 100% control wins.",
		},
		# x, z, radius, height (west half; mirrored)
		kurgans = [Vector4(-10.0, 0.0, 2.6, 2.3), Vector4(-7.4, 8.3, 3.0, 2.7), Vector4(-7.4, -8.3, 3.0, 2.7)],
		obstacles = [
			Vector4(-14.4, 6.8, 0.85, Ob.BALBAL), Vector4(-14.4, -6.8, 0.85, Ob.BALBAL),
			Vector4(-4.6, 3.5, 0.67, Ob.BALBAL), Vector4(-4.6, -3.5, 0.67, Ob.BALBAL),
			Vector4(-12.2, 3.0, 0.52, Ob.BALBAL), Vector4(-12.2, -3.0, 0.52, Ob.BALBAL),
			Vector4(-2.2, 10.5, 1.1, Ob.ROCK), Vector4(-2.2, -10.5, 1.1, Ob.ROCK),
			Vector4(-17.6, 9.25, 1.0, Ob.ROCK), Vector4(-17.6, -9.25, 1.0, Ob.ROCK),
		],
		mirror = true,
		sun = Color(1.0, 0.95, 0.85),
	},
	{
		key = "orhun", mode = "ctf",
		name = { tr = "Orhun Yazıtları", en = "Orkhon Steles" },
		mode_name = { tr = "Tuğ Kapma", en = "Seize the Tuğ" },
		desc = {
			tr = "Her hanlığın tuğu kendi yazıtının yanında dikili. Düşman tuğunu kap ve kendi tuğunun yanına getir. Üç raundun ikisini alan kazanır.",
			en = "Each khanate's horse-tail standard stands by its stele. Seize the enemy tuğ and bring it to your own. Best of three rounds.",
		},
		kurgans = [Vector4(0.0, 0.0, 3.4, 1.7), Vector4(-7.0, 8.5, 3.0, 2.4), Vector4(-7.0, -8.5, 3.0, 2.4)],
		obstacles = [
			# the stele enclosure around each tuğ: balbal rows with gaps
			Vector4(-15.8, 3.6, 0.6, Ob.BALBAL), Vector4(-15.8, -3.6, 0.6, Ob.BALBAL),
			Vector4(-13.4, 4.6, 0.6, Ob.BALBAL), Vector4(-13.4, -4.6, 0.6, Ob.BALBAL),
			Vector4(-11.0, 2.0, 0.9, Ob.ROCK), Vector4(-11.0, -2.0, 0.9, Ob.ROCK),
			Vector4(-4.0, 5.0, 0.8, Ob.ROCK), Vector4(-4.0, -5.0, 0.8, Ob.ROCK),
			Vector4(-13.0, 10.5, 1.0, Ob.ROCK), Vector4(-13.0, -10.5, 1.0, Ob.ROCK),
			Vector4(-2.0, 11.0, 0.7, Ob.BALBAL), Vector4(-2.0, -11.0, 0.7, Ob.BALBAL),
		],
		mirror = true,
		flags = [Vector2(-15.0, 0.0), Vector2(15.0, 0.0)],
		sun = Color(1.0, 0.86, 0.66),
	},
	{
		key = "ergenekon", mode = "escort",
		name = { tr = "Ergenekon", en = "Ergenekon" },
		mode_name = { tr = "Göç", en = "The Exodus" },
		desc = {
			tr = "Demirci demir dağı eritti. Saldıranlar demircinin ateşini taşıyan kağnıyı dağdaki geçide götürür; savunanlar süre bitene dek durdurur.",
			en = "The smith melted the iron mountain. Attackers escort the ox cart with the smith's fire to the pass; defenders stop it until time runs out.",
		},
		kurgans = [Vector4(-4.0, -9.5, 3.0, 2.4), Vector4(8.0, 8.5, 3.2, 2.6), Vector4(-13.5, -9.5, 2.5, 2.0)],
		obstacles = [
			Vector4(-13.0, -3.0, 0.9, Ob.ROCK), Vector4(-6.0, 1.3, 0.9, Ob.ROCK), Vector4(-6.0, 9.4, 1.0, Ob.ROCK),
			Vector4(5.0, 0.2, 0.9, Ob.ROCK), Vector4(-3.0, -2.8, 0.8, Ob.ROCK), Vector4(8.0, -9.2, 1.0, Ob.ROCK),
			Vector4(14.0, -8.0, 0.9, Ob.ROCK), Vector4(12.6, 3.4, 0.9, Ob.ROCK), Vector4(-12.0, 9.2, 1.0, Ob.ROCK),
			Vector4(-8.5, -5.6, 0.6, Ob.BALBAL), Vector4(2.0, 9.2, 0.6, Ob.BALBAL), Vector4(10.0, -1.0, 0.6, Ob.BALBAL),
		],
		mirror = false,
		# the cart's road from the smith's forge (west) to the pass in the iron mountain (east)
		path = [Vector2(-17.0, 0.0), Vector2(-10.0, 5.0), Vector2(-2.0, 5.0), Vector2(4.0, -5.0), Vector2(11.0, -5.0), Vector2(15.0, 0.0)],
		sun = Color(0.92, 0.97, 1.0),
	},
]

static var current := "otuken"


static func get_map(key: String = "") -> Dictionary:
	if key == "":
		key = current
	for m in LIST:
		if m.key == key:
			return m
	return LIST[0]


static func mode() -> String:
	return get_map().mode


static func txt(m: Dictionary, field: String) -> String:
	var d: Dictionary = m[field]
	return d.get(Loc.lang, d.en)


static func kurgans(m: Dictionary) -> Array[Vector4]:
	return _mirrored(m.kurgans, m.mirror, true)


static func obstacles(m: Dictionary) -> Array[Vector4]:
	var out := _mirrored(m.obstacles, m.mirror, false)
	if m.mode == "control":
		out.append(Vector4(0.0, 0.0, 0.55, Ob.TREE))
	return out


static func _mirrored(src: Array, mirror: bool, skip_centre: bool) -> Array[Vector4]:
	var out: Array[Vector4] = []
	for v: Vector4 in src:
		out.append(v)
		if mirror and not (skip_centre and v.x == 0.0):
			out.append(Vector4(-v.x, v.y, v.z, v.w))
	return out


## Total length of a polyline.
static func path_length(path: Array) -> float:
	var l := 0.0
	for i in range(1, path.size()):
		l += (path[i] as Vector2).distance_to(path[i - 1])
	return l


## Point at distance d along a polyline, and the direction there.
static func path_point(path: Array, d: float) -> Array:
	for i in range(1, path.size()):
		var a: Vector2 = path[i - 1]
		var b: Vector2 = path[i]
		var l := a.distance_to(b)
		if d <= l or i == path.size() - 1:
			var dir := (b - a) / maxf(l, 0.001)
			return [a + dir * clampf(d, 0.0, l), dir]
		d -= l
	return [path[0], Vector2.RIGHT]


## Distance from p to the nearest point of a polyline.
static func path_distance(path: Array, p: Vector2) -> float:
	var best := INF
	for i in range(1, path.size()):
		var a: Vector2 = path[i - 1]
		var b: Vector2 = path[i]
		var ab := b - a
		var t := clampf((p - a).dot(ab) / maxf(ab.length_squared(), 0.0001), 0.0, 1.0)
		best = minf(best, p.distance_to(a + ab * t))
	return best
