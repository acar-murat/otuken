class_name Maps
extends RefCounted
## The battlefields and the game mode each one is built for. Every map uses the same field
## (Steppe.HX x Steppe.HZ, team camps at the ends, a few seconds' run from the goal) with its own mounds, cover, landmarks and goal.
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
		kurgans = [Vector4(-16.0, 0.0, 3.4, 2.6), Vector4(-11.8, 13.3, 3.9, 3.1), Vector4(-11.8, -13.3, 3.9, 3.1)],
		obstacles = [
			Vector4(-23.0, 10.9, 0.85, Ob.BALBAL), Vector4(-23.0, -10.9, 0.85, Ob.BALBAL),
			Vector4(-7.4, 5.6, 0.67, Ob.BALBAL), Vector4(-7.4, -5.6, 0.67, Ob.BALBAL),
			Vector4(-19.5, 4.8, 0.52, Ob.BALBAL), Vector4(-19.5, -4.8, 0.52, Ob.BALBAL),
			Vector4(-3.5, 16.8, 1.1, Ob.ROCK), Vector4(-3.5, -16.8, 1.1, Ob.ROCK),
			Vector4(-28.2, 14.8, 1.0, Ob.ROCK), Vector4(-28.2, -14.8, 1.0, Ob.ROCK),
			# a boulder shields each camp's door from the tree; the flanks have their own cover
			Vector4(-25.5, 0.0, 1.4, Ob.ROCK),
			Vector4(-13.0, 6.8, 1.0, Ob.ROCK), Vector4(-13.0, -6.8, 1.0, Ob.ROCK),
			Vector4(-31.0, 8.5, 0.7, Ob.BALBAL), Vector4(-31.0, -8.5, 0.7, Ob.BALBAL),
			Vector4(-20.0, 19.0, 1.2, Ob.ROCK), Vector4(-20.0, -19.0, 1.2, Ob.ROCK),
		],
		# [x, z, length, direction, height]. Each camp opens into a walled yard (two exits past the
		# boulder); three ways lead to the tree (the middle over the kurgan, a lane along each edge);
		# low walls ring the tree so it can be held and taken from several sides.
		walls = [
			[-28.5, 6.8, 4.5, 90.0, 2.6], [-28.5, -6.8, 4.5, 90.0, 2.6],
			[-6.5, 0.0, 3.5, 90.0, 1.1], [0.0, 8.5, 4.0, 0.0, 1.1], [0.0, -8.5, 4.0, 0.0, 1.1],
			[-5.5, 14.0, 4.0, 0.0, 2.6], [-5.5, -14.0, 4.0, 0.0, 2.6],
			[-20.0, 15.5, 3.5, 30.0, 1.1], [-20.0, -15.5, 3.5, -30.0, 1.1],
		],
		# small skins of kımız on the way out of each camp; a cauldron on each flank lane
		kits = [Vector3(-17.0, 9.0, 0), Vector3(-17.0, -9.0, 0), Vector3(0.0, 15.5, 1), Vector3(0.0, -15.5, 1)],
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
		kurgans = [Vector4(0.0, 0.0, 4.4, 2.0), Vector4(-11.2, 13.6, 3.9, 2.8), Vector4(-11.2, -13.6, 3.9, 2.8)],
		obstacles = [
			# the stele enclosure around each tuğ: balbal rows with gaps
			Vector4(-25.3, 5.8, 0.6, Ob.BALBAL), Vector4(-25.3, -5.8, 0.6, Ob.BALBAL),
			Vector4(-21.4, 7.4, 0.6, Ob.BALBAL), Vector4(-21.4, -7.4, 0.6, Ob.BALBAL),
			Vector4(-17.6, 3.2, 0.9, Ob.ROCK), Vector4(-17.6, -3.2, 0.9, Ob.ROCK),
			Vector4(-6.4, 8.0, 0.8, Ob.ROCK), Vector4(-6.4, -8.0, 0.8, Ob.ROCK),
			Vector4(-20.8, 16.8, 1.0, Ob.ROCK), Vector4(-20.8, -16.8, 1.0, Ob.ROCK),
			Vector4(-3.2, 17.6, 0.7, Ob.BALBAL), Vector4(-3.2, -17.6, 0.7, Ob.BALBAL),
			# cover between the camps and the middle mound
			Vector4(-12.5, 0.0, 1.2, Ob.ROCK),
			Vector4(-14.0, 11.5, 1.0, Ob.ROCK), Vector4(-14.0, -11.5, 1.0, Ob.ROCK),
			Vector4(-29.5, 9.0, 0.7, Ob.BALBAL), Vector4(-29.5, -9.0, 0.7, Ob.BALBAL),
		],
		# Ruined walls close the front of each khanate's enclosure, leaving three ways in (the
		# middle between the rocks and one round each end); low walls give the open middle cover.
		walls = [
			[-18.5, 7.8, 3.5, 90.0, 2.6], [-18.5, -7.8, 3.5, 90.0, 2.6],
			[-24.0, 13.0, 4.0, 0.0, 1.1], [-24.0, -13.0, 4.0, 0.0, 1.1],
			[-8.0, 3.8, 3.0, 60.0, 1.1], [-8.0, -3.8, 3.0, -60.0, 1.1],
			[-4.5, 13.5, 4.0, 0.0, 2.6], [-4.5, -13.5, 4.0, 0.0, 2.6],
		],
		kits = [Vector3(-14.5, 6.0, 0), Vector3(-14.5, -6.0, 0), Vector3(0.0, 12.0, 1), Vector3(0.0, -12.0, 1)],
		mirror = true,
		flags = [Vector2(-24.0, 0.0), Vector2(24.0, 0.0)],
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
		kurgans = [Vector4(-6.4, -15.2, 3.9, 2.8), Vector4(12.8, 13.6, 4.2, 3.0), Vector4(-21.6, -15.2, 3.2, 2.3)],
		obstacles = [
			Vector4(-20.8, -4.8, 0.9, Ob.ROCK), Vector4(-9.6, 2.1, 0.9, Ob.ROCK), Vector4(-9.6, 15.0, 1.0, Ob.ROCK),
			Vector4(8.0, 0.3, 0.9, Ob.ROCK), Vector4(-4.8, -4.5, 0.8, Ob.ROCK), Vector4(12.8, -14.7, 1.0, Ob.ROCK),
			Vector4(22.4, -12.8, 0.9, Ob.ROCK), Vector4(20.2, 5.4, 0.9, Ob.ROCK), Vector4(-19.2, 14.7, 1.0, Ob.ROCK),
			Vector4(-13.6, -9.0, 0.6, Ob.BALBAL), Vector4(3.2, 14.7, 0.6, Ob.BALBAL), Vector4(16.0, -1.6, 0.6, Ob.BALBAL),
			Vector4(-25.0, -9.0, 1.1, Ob.ROCK), Vector4(-28.0, 7.0, 1.0, Ob.ROCK), Vector4(-26.0, 13.0, 0.7, Ob.BALBAL),
			Vector4(26.0, 8.0, 1.1, Ob.ROCK), Vector4(28.0, -6.0, 1.0, Ob.ROCK),
			Vector4(4.0, -16.0, 1.0, Ob.ROCK), Vector4(0.0, -14.0, 0.6, Ob.BALBAL),
		],
		# A gate of ruined walls squeezes the road at the first stop; the defenders hold low walls
		# before the last stretch; each flank has its own cover for going round the fight.
		walls = [
			[-10.0, 12.5, 4.0, 0.0, 2.6], [-12.0, 3.6, 3.5, 0.0, 2.6],
			[12.0, 2.5, 4.0, 20.0, 1.1], [16.0, 4.0, 3.5, 0.0, 2.6],
			[2.0, -11.5, 3.5, 0.0, 1.1], [-1.0, 17.0, 4.0, 0.0, 2.6],
		],
		kits = [Vector3(-22.0, -3.0, 0), Vector3(8.0, 6.0, 0), Vector3(24.0, -10.0, 0),
			Vector3(0.0, -6.0, 1), Vector3(-8.0, 17.0, 1)],
		mirror = false,
		# the cart's road from the smith's forge (west) to the pass in the iron mountain (east)
		path = [Vector2(-27.2, 0.0), Vector2(-16.0, 8.0), Vector2(-3.2, 8.0), Vector2(6.4, -8.0), Vector2(17.6, -8.0), Vector2(24.0, 0.0)],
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


## Healing spots: (x, z, 1 for a big cauldron / 0 for a small skin of kımız). Mirrored like obstacles.
static func kits(m: Dictionary) -> Array[Vector3]:
	var out: Array[Vector3] = []
	for k: Vector3 in m.get("kits", []):
		out.append(k)
		if m.mirror and k.x != 0.0:
			out.append(Vector3(-k.x, k.y, k.z))
	return out


## Walls: [x, z, length, direction in degrees (0 = along +x, 90 = along +z), height]. Low walls
## (about 1.1 m) can be shot over; tall ones (about 2.6 m) block sight. Mirrored like obstacles.
static func walls(m: Dictionary) -> Array:
	var out: Array = []
	for w: Array in m.get("walls", []):
		out.append(w)
		if m.mirror and float(w[0]) != 0.0:
			out.append([-float(w[0]), w[1], w[2], 180.0 - float(w[3]), w[4]])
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
