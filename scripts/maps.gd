class_name Maps
extends RefCounted
## The battlefields and the game mode each one is built for. Every map uses the same field
## (Steppe.HX x Steppe.HZ, team camps at the ends, a few seconds' run from the goal) with its own mounds, cover, landmarks and goal.
## Lore: docs/lore/maps.md.

enum Ob { BALBAL, ROCK, TREE, LARCH, BIRCH, YURT, TENT }   # same values as Steppe.Ob

static var LIST := [
	{
		key = "otuken", mode = "control",
		name = { tr = "Ötüken", en = "Ötüken" },
		mode_name = { tr = "Kut Ağacı", en = "Kut Tree" },
		desc = {
			tr = "Kutsal ovada Kut Ağacı'nı tut. Tarafının hâkimiyeti %100'e ulaşan kazanır.",
			en = "Hold the Kut Tree on the sacred plain. The first side to reach 100% control wins.",
		},
		# The layout on a 2 m grid, 56 x 36 cells (see Maps.layout and tools/maps/design.py): # tall wall,
		# = low wall, R rock, B balbal, T tree, Y ruined yurt, U whole yurt (y the rest of either),
		# H ruined adobe hut (_ the rest of it), : wattle fence, * bush, A horse, O cow, C/c broken cart
		# and W/w overturned wagon along x/z (- and + their second cell), X chests and bales,
		# k skin of kımız, K cauldron of broth. Rows run north to south, columns west to east.
		grid = [
			"........................................................",
			"......H_..............*..........*.............._H......",
			"..yyy.__..T.......#.####........####.#.......T..__.yyy..",
			"..yUy.......T...#.........K..K.........#...T.......yUy..",
			"..yyy....T...............c....c...............T....yyy..",
			".............T.........#.-....-.#.........T.............",
			".::::::.*..T....###...##........##...###....T..*.::::::.",
			".:AO......k.R.*..........B....B..........*.R.k......OA:.",
			".:..A.:.........X..*................*..X.........:.A..:.",
			".::::::W+...T........T..*......*..T........T...+W::::::.",
			"...yyy........T..R.....T........T.....R..T........yyy...",
			"...yYy..X..T........c..............c........T..X..yYy...",
			"...yyy.......yyy....-.===......===.-....yyy.......yyy...",
			"........w....yYy..W+..=B........B=..+W..yYy....w........",
			"........+*...yyy......=...*..*...=......yyy...*+........",
			"...........R...*.X.......X....X.......X.*...R...........",
			"............*......X................X......*............",
			".................B..R..............R..B.................",
			".................B..R..............R..B.................",
			"............*......X................X......*............",
			"...........R...*.X.......X....X.......X.*...R...........",
			"........+*...yyy......=...*..*...=......yyy...*+........",
			"........w....yYy..W+..=B........B=..+W..yYy....w........",
			"...yyy.......yyy....-.===......===.-....yyy.......yyy...",
			"...yYy..X..T........c..............c........T..X..yYy...",
			"...yyy........T..R.....T........T.....R..T........yyy...",
			".::::::W+...T........T..*......*..T........T...+W::::::.",
			".:..A.:.........X..*................*..X.........:.A..:.",
			".:AO......k.R.*..........B....B..........*.R.k......OA:.",
			".::::::.*..T....###...##........##...###....T..*.::::::.",
			".............T.........#.-....-.#.........T.............",
			"..yyy....T...............c....c...............T....yyy..",
			"..yUy.......T...#.........K..K.........#...T.......yUy..",
			"..yyy.__..T.......#.####........####.#.......T..__.yyy..",
			"......H_..............*..........*.............._H......",
			"........................................................",
		],
		kurgans = [Vector4(-36.0, -24.0, 4.0, 2.2), Vector4(-20.0, 0.0, 3.5, 1.6), Vector4(-29.0, -16.0, 5.5, 2.8), Vector4(-12.0, -16.0, 4.5, 2.4), Vector4(-36.0, 24.0, 4.0, 2.2), Vector4(-29.0, 16.0, 5.5, 2.8), Vector4(-12.0, 16.0, 4.5, 2.4), Vector4(36.0, -24.0, 4.0, 2.2), Vector4(20.0, 0.0, 3.5, 1.6), Vector4(29.0, -16.0, 5.5, 2.8), Vector4(12.0, -16.0, 4.5, 2.4), Vector4(36.0, 24.0, 4.0, 2.2), Vector4(29.0, 16.0, 5.5, 2.8), Vector4(12.0, 16.0, 4.5, 2.4)],
		mirror = false,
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
		# The layout on a 2 m grid, 56 x 36 cells (see Maps.layout and tools/maps/design.py): # tall wall,
		# = low wall, R rock, B balbal, T tree, Y ruined yurt, U whole yurt (y the rest of either),
		# H ruined adobe hut (_ the rest of it), : wattle fence, * bush, A horse, O cow, C/c broken cart
		# and W/w overturned wagon along x/z (- and + their second cell), X chests and bales,
		# k skin of kımız, K cauldron of broth. Rows run north to south, columns west to east.
		grid = [
			"........................................................",
			"............T......c......K..K......c......T............",
			"..............yyy..-..yyy......yyy..-..yyy..............",
			"..............yYy.....yUy......yUy.....yYy..............",
			"...........T..yyy.H_..yyy......yyy.._H.yyy..T...........",
			".........*........__................__........*.........",
			".............R..:::...T....TT....T...:::..R.............",
			".............T...A..A..............A..A...T.............",
			"...............T...R.O..T......T..O.R...T...............",
			"#######...##.............*....*.............##...#######",
			"...........#..*.k...*..............*...k.*..#...........",
			"...........#............B.B..B.B............#...........",
			".........B.#...w......=..........=......w...#.B.........",
			"...........#.*.+...B..=...*..*...=..B...+.*.#...........",
			"......=....#..........=.T......T.=..........#....=......",
			"......=..........X....................X..........=......",
			".........................T....T.........................",
			"..................R...B..........B...R..................",
			"..................R...B..........B...R..................",
			".........................T....T.........................",
			"......=..........X....................X..........=......",
			"......=....#..........=.T......T.=..........#....=......",
			"...........#.*.+...B..=...*..*...=..B...+.*.#...........",
			".........B.#...w......=..........=......w...#.B.........",
			"...........#............B.B..B.B............#...........",
			"...........#..*.k...*..............*...k.*..#...........",
			"#######...##.............*....*.............##...#######",
			"...............T...R.O..T......T..O.R...T...............",
			".............T...A..A..............A..A...T.............",
			".............R..:::...T....TT....T...:::..R.............",
			".........*........__................__........*.........",
			"...........T..yyy.H_..yyy......yyy.._H.yyy..T...........",
			"..............yYy.....yUy......yUy.....yYy..............",
			"..............yyy..-..yyy......yyy..-..yyy..............",
			"............T......c......K..K......c......T............",
			"........................................................",
		],
		kurgans = [Vector4(0.0, 0.0, 4.4, 2.0), Vector4(-30.0, -27.0, 3.5, 2.0), Vector4(-36.0, -20.0, 5.0, 2.6), Vector4(-16.0, -21.0, 5.0, 2.6), Vector4(-30.0, 27.0, 3.5, 2.0), Vector4(-36.0, 20.0, 5.0, 2.6), Vector4(-16.0, 21.0, 5.0, 2.6), Vector4(30.0, -27.0, 3.5, 2.0), Vector4(36.0, -20.0, 5.0, 2.6), Vector4(16.0, -21.0, 5.0, 2.6), Vector4(30.0, 27.0, 3.5, 2.0), Vector4(36.0, 20.0, 5.0, 2.6), Vector4(16.0, 21.0, 5.0, 2.6)],
		mirror = false,
		flags = [Vector2(-43.0, 0.0), Vector2(43.0, 0.0)],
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
		# The layout on a 2 m grid, 56 x 36 cells (see Maps.layout and tools/maps/design.py): # tall wall,
		# = low wall, R rock, B balbal, T tree, Y ruined yurt, U whole yurt (y the rest of either),
		# H ruined adobe hut (_ the rest of it), : wattle fence, * bush, A horse, O cow, C/c broken cart
		# and W/w overturned wagon along x/z (- and + their second cell), X chests and bales,
		# k skin of kımız, K cauldron of broth. Rows run north to south, columns west to east.
		grid = [
			"........................................................",
			"........................................................",
			".......................A.yyy............................",
			".........................yUy..........*.................",
			"......T.T.T...T...T.T....yyy.O..........................",
			".....T.T.T........*T.T...........T.T.T...T...T.T........",
			"....T.T...............T.........T.T.........T.T.T.......",
			"..........c............T.......T...............T.T......",
			"..T.....##-....#####....T.....T...................T.....",
			".T.....#.........##.#...XT........###....#####..*T.T....",
			"......#.....B........#...........#....R....##.#...T.T.T.",
			".....#...............#.....T....#..............#...T.T.T",
			"....k.................K...T.T..##..............#........",
			".............X.................#..............R.........",
			"..............................##........................",
			"...............#.##....##...............................",
			"..........#......##.....#............#..w#.##...........",
			".........#..............#..##.##.....#..+..##...........",
			"..............==..............##........................",
			".................##.....................................",
			"............T.....#.....................T...#...........",
			"...................#........................#C-.........",
			"..*.......T........#......B.......#.*.T......#....##....",
			".......T.T.....T....#............#...T...T....####.....T",
			"T.T.T.T.T............R#....######.........T...........T.",
			".T.T.T.yyy......*.............##...........T...........T",
			".......yYy..........................k.......T.T.T.T.T...",
			".......yyy...................................T.T.T.T....",
			"........................T...Tyyy.H_.....................",
			"...:::::::...................yYy.__.....................",
			"...:.A.O.:...................yyy........................",
			"...:....................................................",
			"...:.O.A.:..............................................",
			"...:::::::..............................................",
			"........................................................",
			"........................................................",
		],
		kurgans = [Vector4(-6.0, -22.0, 4.0, 2.5), Vector4(14.0, 20.0, 4.5, 3.0), Vector4(-30.0, 20.0, 3.5, 2.0), Vector4(-44.0, -24.0, 5.0, 2.6), Vector4(-24.0, -28.0, 5.0, 2.4), Vector4(-24.0, 6.0, 5.0, 2.6), Vector4(24.0, 22.0, 5.0, 2.4), Vector4(24.0, -26.0, 5.0, 2.6), Vector4(44.0, 20.0, 5.0, 2.4), Vector4(0.0, 22.0, 4.0, 2.0)],
		mirror = false,
		# the cart's road from the smith's forge (west) to the pass in the iron mountain (east)
		path = [Vector2(-48.0, 0.0), Vector2(-36.0, -12.0), Vector2(-20.0, -12.0), Vector2(-10.0, 6.0), Vector2(6.0, 6.0),
			Vector2(16.0, -10.0), Vector2(32.0, -10.0), Vector2(40.0, 4.0), Vector2(48.0, 0.0)],
		sun = Color(0.92, 0.97, 1.0),
	},
]

static var current := "otuken"


## Ölüm Maçı (Team Deathmatch) is fought on the Ötüken plain without its Kut Tree.
static func _static_init() -> void:
	LIST.append((LIST[0] as Dictionary).merged({
		key = "olum", mode = "deathmatch",
		mode_name = { tr = "Ölüm Maçı", en = "Team Deathmatch" },
		desc = {
			tr = "Hedef yok: her düşürdüğün düşman tarafına bir sayı. 30'a ilk ulaşan ya da süre bitince önde olan kazanır.",
			en = "No objective: every enemy you take down scores one for your side. First to 30, or ahead when time runs out, wins.",
		},
	}, true))
	LIST.append((LIST[0] as Dictionary).merged({
		key = "herkes", mode = "ffa",
		mode_name = { tr = "Herkes Herkese", en = "Free-for-all" },
		desc = {
			tr = "Sekiz kahraman, herkes tek başına. 20 düşürmeye ilk ulaşan ya da süre bitince önde olan kazanır.",
			en = "Eight heroes, everyone on their own. First to 20 takedowns, or ahead when time runs out, wins.",
		},
	}, true))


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
	var out := _mirrored(m.get("obstacles", []), m.mirror, false)
	out.append_array(layout(m).obstacles)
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
	out.append_array(layout(m).kits)
	return out


## Horses and cows grazing: (x, z, 0 horse / 1 cow), from the grid only.
static func herd(m: Dictionary) -> Array[Vector3]:
	return layout(m).herd


## Bushes (concealment, no collision), from the grid only.
static func bushes(m: Dictionary) -> Array[Vector2]:
	return layout(m).bushes


## Walls: [x, z, length, direction in degrees (0 = along +x, 90 = along +z), height, thickness, kind].
## No kind: a stone wall. "cart", "wagon", "crates": a wreck with a box collider (Scenery draws it).
## Low walls (about 1.1 m) can be shot over; tall ones block sight. Mirrored like obstacles.
static func walls(m: Dictionary) -> Array:
	var out: Array = []
	for w: Array in m.get("walls", []):
		out.append(w)
		if m.mirror and float(w[0]) != 0.0:
			out.append([-float(w[0]), w[1], w[2], 180.0 - float(w[3]), w[4]])
	out.append_array(layout(m).walls)
	return out


const CELL := 2.0    ## metres per grid cell
const TALL := 3.2    ## tall walls: over a hero's head, they block sight
const LOW := 1.1     ## low walls: cover to shoot over

static var _layouts := {}


## What a map's grid holds: walls (wall cells merged into as few boxes as possible), stones and
## healing spots. Read once per map.
static func layout(m: Dictionary) -> Dictionary:
	if _layouts.has(m.key):
		return _layouts[m.key]
	var rows: Array = m.get("grid", [])
	var out := { walls = [], obstacles = [] as Array[Vector4], kits = [] as Array[Vector3], herd = [] as Array[Vector3], bushes = [] as Array[Vector2] }
	_layouts[m.key] = out
	if rows.is_empty():
		return out
	var h := rows.size()
	var w := (rows[0] as String).length()
	var x0 := -w * CELL * 0.5
	var z0 := -h * CELL * 0.5
	var centre := func(c: float, r: float) -> Vector2: return Vector2(x0 + (c + 0.5) * CELL, z0 + (r + 0.5) * CELL)
	for r in h:
		for c in w:
			var p: Vector2 = centre.call(c, r)
			match (rows[r] as String)[c]:
				"R": out.obstacles.append(Vector4(p.x, p.y, 0.95, Ob.ROCK))
				"B": out.obstacles.append(Vector4(p.x, p.y, 0.6, Ob.BALBAL))
				"T":   # a tree: larch mostly, now and then a birch; nudged off the grid so groves look grown
					var hh := (c * 73 + r * 151) % 97
					var j := Vector2((hh % 7 - 3) * 0.12, (hh % 5 - 2) * 0.15)
					out.obstacles.append(Vector4(p.x + j.x, p.y + j.y, 0.42, Ob.BIRCH if hh % 3 == 0 else Ob.LARCH))
				"Y": out.obstacles.append(Vector4(p.x, p.y, 2.2, Ob.YURT))   # a ruined yurt filling the 3 x 3 cells around it
				"C", "W":   # broken cart / overturned wagon over this cell and its "-" / "+" neighbour (east or west)
					var cart := (rows[r] as String)[c] == "C"
					var mate := "-" if cart else "+"
					var dx := 1.0 if c + 1 < w and (rows[r] as String)[c + 1] == mate else -1.0
					out.walls.append([p.x + CELL * 0.5 * dx, p.y, 3.4 if cart else 4.2, 0.0, 1.25 if cart else 2.3, 1.6 if cart else 2.0, "cart" if cart else "wagon"])
				"c", "w":   # the same lying north-south, its neighbour south or north
					var cart := (rows[r] as String)[c] == "c"
					var mate := "-" if cart else "+"
					var dz := 1.0 if r + 1 < h and (rows[r + 1] as String)[c] == mate else -1.0
					out.walls.append([p.x, p.y + CELL * 0.5 * dz, 3.4 if cart else 4.2, 90.0, 1.25 if cart else 2.3, 1.6 if cart else 2.0, "cart" if cart else "wagon"])
				"U": out.obstacles.append(Vector4(p.x, p.y, 2.3, Ob.TENT))   # a whole yurt (y around it)
				"H":   # a ruined adobe hut over this cell and the "_" cells beside and below/above it
					var hx := 1.0 if c + 1 < w and (rows[r] as String)[c + 1] == "_" else -1.0
					var hz := 1.0 if r + 1 < h and (rows[r + 1] as String)[c] == "_" else -1.0
					out.walls.append([p.x + CELL * 0.5 * hx, p.y + CELL * 0.5 * hz, 4.2, 0.0, 2.5, 3.6, "hut"])
				"*": out.bushes.append(p)
				"A": out.herd.append(Vector3(p.x, p.y, 0))   # a horse
				"O": out.herd.append(Vector3(p.x, p.y, 1))   # a cow
				"X": out.walls.append([p.x, p.y, 1.7, float((c * 37 + r * 11) % 60) - 30.0, 1.05, 1.3, "crates"])   # chests, bales and sacks
				"k": out.kits.append(Vector3(p.x, p.y, 0))
				"K": out.kits.append(Vector3(p.x, p.y, 1))
	for rect in _wall_rects(rows, ":"):   # wattle fences: runs of fence cells, one fence each
		var fm: Vector2 = centre.call((rect.x + rect.z) * 0.5, (rect.y + rect.w) * 0.5)
		var fw := (rect.z - rect.x + 1) * CELL
		var fd := (rect.w - rect.y + 1) * CELL
		out.walls.append([fm.x, fm.y, fw if fw >= fd else fd, 0.0 if fw >= fd else 90.0, 1.0, 0.3, "fence"])
	for ch in ["#", "="]:
		for rect in _wall_rects(rows, ch):
			var cmid: Vector2 = centre.call((rect.x + rect.z) * 0.5, (rect.y + rect.w) * 0.5)
			var cw := (rect.z - rect.x + 1) * CELL
			var ch_ := (rect.w - rect.y + 1) * CELL
			var height := TALL if ch == "#" else LOW
			var thick := 0.8 if ch == "=" else 0.0   # low walls are a dry-stone line, not a block
			if cw >= ch_:
				out.walls.append([cmid.x, cmid.y, cw, 0.0, height, thick if thick > 0.0 else ch_])
			else:
				out.walls.append([cmid.x, cmid.y, ch_, 90.0, height, thick if thick > 0.0 else cw])
	return out


## Wall cells of one kind merged into rectangles (c0, r0, c1, r1): runs along each row, stacked
## where the rows below repeat them; what is left joins up down the columns.
static func _wall_rects(rows: Array, ch: String) -> Array[Vector4i]:
	var h := rows.size()
	var w := (rows[0] as String).length()
	var used := {}
	var rects: Array[Vector4i] = []
	var open := {}   # "c0,c1" -> index of the rect that ended on the row above
	for r in h:
		var row: String = rows[r]
		var next_open := {}
		var c := 0
		while c < w:
			if row[c] != ch:
				c += 1
				continue
			var c1 := c
			while c1 + 1 < w and row[c1 + 1] == ch:
				c1 += 1
			if c1 > c:
				var k := "%d,%d" % [c, c1]
				if open.has(k):
					var i: int = open[k]
					rects[i].w = r
					next_open[k] = i
				else:
					rects.append(Vector4i(c, r, c1, r))
					next_open[k] = rects.size() - 1
				for x in range(c, c1 + 1):
					used[Vector2i(x, r)] = true
			c = c1 + 1
		open = next_open
	for c in w:
		var r := 0
		while r < h:
			if (rows[r] as String)[c] != ch or used.has(Vector2i(c, r)):
				r += 1
				continue
			var r1 := r
			while r1 + 1 < h and (rows[r1 + 1] as String)[c] == ch and not used.has(Vector2i(c, r1 + 1)):
				r1 += 1
			rects.append(Vector4i(c, r, c, r1))
			r = r1 + 1
	return rects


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
