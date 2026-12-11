class_name Steppe
extends RefCounted
## The shape of the Ötüken plain. One height function drives the voxel generator, the fallback
## ground mesh, craters, spawning and the navigation mesh, so they always agree.
## Called from voxel worker threads: everything here must stay read-only after init().

const S := 1.6          ## the old field was 48 x 28 m times this; a few old landmark offsets still use it
const HX := 56.0        ## half width of the playable field (x): 112 m, 56 grid cells (Maps.layout)
const HZ := 36.0        ## half depth of the playable field (z): 72 m, 36 grid cells
const POINT := Vector2.ZERO
const POINT_R := 3.4
const SPAWN: Array[Vector2] = [Vector2(-50.0, 0.0), Vector2(50.0, 0.0)]
const SPAWN_R := 3.3

enum Ob { BALBAL, ROCK, TREE, LARCH, BIRCH, YURT, TENT }
## Kurgans (x, z, radius, height) and static obstacles (x, z, radius, type) come from the map:
## see Maps.LIST.

static var kurgans: Array[Vector4] = []
static var obstacles: Array[Vector4] = []
static var kits: Array[Vector3] = []  ## healing spots: x, z, big (see Maps.kits)
static var walls: Array = []          ## [x, z, length, direction (deg), height]: see Maps.walls
const WALL_T := 0.8                   ## wall thickness, metres
## Craters dug during a match: x, y (sphere centre height), z, radius.
static var craters: Array[Vector4] = []
static var _noise: FastNoiseLite
static var map_key := ""
static var _flat: Array[Vector2] = []   ## flattened circles: the sacred point or the tuğ bases
static var _path: Array = []            ## the cart road, flattened into a track

## Height grid over the field and its banks (0.5 m cells): craters update only the cells they
## touch, so height() costs the same however many craters there are.
const GRID := 0.5
const GX0 := -HX - 8.0
const GZ0 := -HZ - 8.0
const GW := int((HX * 2.0 + 16.0) / GRID) + 1
const GH := int((HZ * 2.0 + 16.0) / GRID) + 1
static var _grid := PackedFloat32Array()


static func init() -> void:
	if _noise != null and map_key == Maps.current:
		return
	if _noise == null:
		_noise = FastNoiseLite.new()
		_noise.frequency = 0.05
		_noise.fractal_octaves = 3
	var m := Maps.get_map()
	map_key = m.key
	_noise.seed = 7 + (0 if m.key in ["olum", "herkes"] else Maps.LIST.find(m)) * 31   # Ölüm Maçı shares Ötüken's ground
	kurgans = Maps.kurgans(m)
	obstacles = Maps.obstacles(m)
	walls = Maps.walls(m)
	kits = Maps.kits(m)
	_flat.clear()
	if m.mode == "control":
		_flat.append(POINT)
	for f in m.get("flags", []):
		_flat.append(f)
	_path = m.get("path", [])
	reset_craters()


## Forgets all craters and rebuilds the height grid from the unbroken ground.
static func reset_craters() -> void:
	craters = []   # a new list, never edited in place: the navigation worker may be reading the old one
	_grid.resize(GW * GH)
	for iz in GH:
		for ix in GW:
			_grid[iz * GW + ix] = base_height(GX0 + ix * GRID, GZ0 + iz * GRID)


static func add_crater(c: Vector4) -> void:
	var more := craters.duplicate()
	more.append(c)
	craters = more
	var ix0 := maxi(0, int(floor((c.x - c.w - GX0) / GRID)))
	var ix1 := mini(GW - 1, int(ceil((c.x + c.w - GX0) / GRID)))
	var iz0 := maxi(0, int(floor((c.z - c.w - GZ0) / GRID)))
	var iz1 := mini(GH - 1, int(ceil((c.z + c.w - GZ0) / GRID)))
	for iz in range(iz0, iz1 + 1):
		for ix in range(ix0, ix1 + 1):
			var x := GX0 + ix * GRID
			var z := GZ0 + iz * GRID
			var d2 := (x - c.x) * (x - c.x) + (z - c.z) * (z - c.z)
			if d2 < c.w * c.w:
				var i := iz * GW + ix
				_grid[i] = minf(_grid[i], c.y - sqrt(c.w * c.w - d2))


## Ground height before any craters.
static func base_height(x: float, z: float) -> float:
	var h := _noise.get_noise_2d(x, z) * 0.35
	for k in kurgans:
		var d := Vector2(x - k.x, z - k.y).length()
		if d < k.z:
			h += k.w * (0.5 + 0.5 * cos(PI * d / k.z))
	# Flat camps and a flat sacred circle.
	for s in SPAWN:
		var ds := Vector2(x, z).distance_to(s)
		if ds < SPAWN_R + 1.5:
			h = lerpf(0.0, h, smoothstep(SPAWN_R, SPAWN_R + 1.5, ds))
	for f in _flat:
		var dp := Vector2(x, z).distance_to(f)
		if dp < POINT_R + 1.0:
			h = lerpf(0.0, h, smoothstep(POINT_R, POINT_R + 1.0, dp))
	if not _path.is_empty():
		var dr := Maps.path_distance(_path, Vector2(x, z))
		if dr < 3.2:
			h = lerpf(h * 0.12, h, smoothstep(1.6, 3.2, dr))
	# The field rises into steep banks at its edges.
	var e := maxf(absf(x) - HX, absf(z) - HZ)
	if e > -1.0:
		h += smoothstep(-1.0, 3.5, e) * 7.0
	return h


## Ground height including craters (bilinear over the grid; the plain function outside it).
static func height(x: float, z: float) -> float:
	var fx := (x - GX0) / GRID
	var fz := (z - GZ0) / GRID
	if fx < 0.0 or fz < 0.0 or fx >= GW - 1 or fz >= GH - 1 or _grid.is_empty():
		return base_height(x, z)
	var ix := int(fx)
	var iz := int(fz)
	var tx := fx - ix
	var tz := fz - iz
	var i := iz * GW + ix
	var a := lerpf(_grid[i], _grid[i + 1], tx)
	var b := lerpf(_grid[i + GW], _grid[i + GW + 1], tx)
	return lerpf(a, b, tz)


## A crater as a big sphere sunk 80% of its radius above the ground: a shallow bowl whose rim
## stays below ~37 degrees, so heroes can always walk back out.
## The carving sphere for a crater: its centre sits 0.8 r above the ground, so it cuts a shallow
## bowl (6 m across and 1 m deep for a 3 m crater, walls about 37°). Blasts on the same spot used
## to stack, each a metre deeper, until the bowl was a pit nobody could leave (#35). Now the sphere
## never reaches more than MAX_CRATER_DEPTH below the unbroken ground: once at the floor, more blasts
## widen the bowl instead of deepening it.
const MAX_CRATER_DEPTH := 1.2

static func crater_sphere(x: float, z: float, radius: float) -> Vector4:
	var floor_y := base_height(x, z) - MAX_CRATER_DEPTH
	return Vector4(x, maxf(height(x, z) + 0.8 * radius, floor_y + radius), z, radius)


## Distance from p to the nearest wall's surface (negative inside one); INF with no walls.
static func wall_distance(p: Vector2) -> float:
	var best := INF
	for w: Array in walls:
		var dir := Vector2.from_angle(deg_to_rad(float(w[3])))
		var c := Vector2(w[0], w[1])
		var half: float = float(w[2]) * 0.5
		var a := c - dir * half
		var t := clampf((p - a).dot(dir), 0.0, float(w[2]))
		best = minf(best, p.distance_to(a + dir * t) - WALL_T * 0.5)
	return best


static func clamp_to_field(p: Vector2, r: float) -> Vector2:
	return Vector2(clampf(p.x, -HX + r, HX - r), clampf(p.y, -HZ + r, HZ - r))
