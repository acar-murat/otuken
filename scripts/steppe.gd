class_name Steppe
extends RefCounted
## The shape of the Ötüken plain. One height function drives the voxel generator, the fallback
## ground mesh, craters, spawning and the navigation mesh, so they always agree.
## Called from voxel worker threads: everything here must stay read-only after init().

const HX := 24.0        ## half width of the playable field (x)
const HZ := 14.0        ## half depth of the playable field (z)
const POINT := Vector2.ZERO
const POINT_R := 3.4
const SPAWN: Array[Vector2] = [Vector2(-20.5, 0.0), Vector2(20.5, 0.0)]
const SPAWN_R := 3.3

## Kurgans: burial mounds made of voxels, so they can be blasted away. x, z, radius, height.
const KURGANS_WEST: Array[Vector4] = [Vector4(-10.0, 0.0, 2.6, 2.3), Vector4(-7.4, 8.3, 3.0, 2.7), Vector4(-7.4, -8.3, 3.0, 2.7)]

enum Ob { BALBAL, ROCK, TREE }
## Static obstacles (indestructible stone): x, z, radius, type.
const OBSTACLES_WEST: Array[Vector4] = [
	Vector4(-14.4, 6.8, 0.85, Ob.BALBAL), Vector4(-14.4, -6.8, 0.85, Ob.BALBAL),
	Vector4(-4.6, 3.5, 0.67, Ob.BALBAL), Vector4(-4.6, -3.5, 0.67, Ob.BALBAL),
	Vector4(-12.2, 3.0, 0.52, Ob.BALBAL), Vector4(-12.2, -3.0, 0.52, Ob.BALBAL),
	Vector4(-2.2, 10.5, 1.1, Ob.ROCK), Vector4(-2.2, -10.5, 1.1, Ob.ROCK),
	Vector4(-17.6, 9.25, 1.0, Ob.ROCK), Vector4(-17.6, -9.25, 1.0, Ob.ROCK),
]

static var kurgans: Array[Vector4] = []
static var obstacles: Array[Vector4] = []
## Craters dug during a match: x, y (sphere centre height), z, radius.
static var craters: Array[Vector4] = []
static var _noise: FastNoiseLite

## Height grid over the field and its banks (0.5 m cells): craters update only the cells they
## touch, so height() costs the same however many craters there are.
const GRID := 0.5
const GX0 := -HX - 8.0
const GZ0 := -HZ - 8.0
const GW := int((HX * 2.0 + 16.0) / GRID) + 1
const GH := int((HZ * 2.0 + 16.0) / GRID) + 1
static var _grid := PackedFloat32Array()


static func init() -> void:
	if _noise != null:
		return
	_noise = FastNoiseLite.new()
	_noise.seed = 7
	_noise.frequency = 0.05
	_noise.fractal_octaves = 3
	for k in KURGANS_WEST:
		kurgans.append(k)
		if k.x != 0.0:
			kurgans.append(Vector4(-k.x, k.y, k.z, k.w))
	for o in OBSTACLES_WEST:
		obstacles.append(o)
		obstacles.append(Vector4(-o.x, o.y, o.z, o.w))
	obstacles.append(Vector4(0.0, 0.0, 0.55, Ob.TREE))
	reset_craters()


## Forgets all craters and rebuilds the height grid from the unbroken ground.
static func reset_craters() -> void:
	craters.clear()
	_grid.resize(GW * GH)
	for iz in GH:
		for ix in GW:
			_grid[iz * GW + ix] = base_height(GX0 + ix * GRID, GZ0 + iz * GRID)


static func add_crater(c: Vector4) -> void:
	craters.append(c)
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
	var dp := Vector2(x, z).length()
	if dp < POINT_R + 1.0:
		h = lerpf(0.0, h, smoothstep(POINT_R, POINT_R + 1.0, dp))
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
static func crater_sphere(x: float, z: float, radius: float) -> Vector4:
	return Vector4(x, height(x, z) + 0.8 * radius, z, radius)


static func clamp_to_field(p: Vector2, r: float) -> Vector2:
	return Vector2(clampf(p.x, -HX + r, HX - r), clampf(p.y, -HZ + r, HZ - r))
