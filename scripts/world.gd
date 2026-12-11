class_name World
extends Node3D
## Builds the Ötüken field and owns its ground, scenery, obstacles, craters and navigation.

const LAYER_WORLD := 1
const LAYER_UNITS := 2

var ground: Node3D            ## ground_voxel.gd or ground_mesh.gd (both: setup, is_ready_at, dig)
var uses_voxels := false
var uses_terrain3d := false
var nav_region: NavigationRegion3D
var nav_ready := false
var nav_version := 0
var point_light: OmniLight3D
var ground_material: ShaderMaterial
var scenery: Scenery

signal dug(x: float, z: float, radius_flat: float)   ## a crater, for network play

var _nav_mesh: NavigationMesh
var _nav_dirty := false
var _nav_baking := false
var _nav_wait := 0.0
var _bake_task := -1


const BUILD_STEPS := 6


## Builds everything at once (boot). The loading screen calls build_step(0..BUILD_STEPS-1) instead,
## one per frame, so its progress bar moves while the map is put together.
func build() -> void:
	for i in BUILD_STEPS:
		build_step(i)


func build_step(i: int) -> void:
	match i:
		0: _build_ground()
		1:
			scenery = Scenery.new()
			scenery.name = "Scenery"
			add_child(scenery)
			scenery.build()
		2:
			_build_obstacles()
			_build_walls()
		3:
			if Maps.mode() == "control":
				_build_tree()
			_build_landmarks()
			_build_camps()
			_build_herd()
		4:
			# one mesh per kind of stone, wood and felt instead of hundreds of parts (draw calls, shadows)
			var merged := Props.merge(self)
			Log.i("world", "voxels=%s terrain3d=%s physics=%s merged=%d parts" % [uses_voxels, uses_terrain3d, ProjectSettings.get_setting("physics/3d/physics_engine"), merged])
		5: _setup_navigation()


func _build_ground() -> void:
	Steppe.init()
	Steppe.reset_craters()
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/ground.gdshader")
	mat.set_shader_parameter("point_r", Steppe.POINT_R if Maps.mode() == "control" else 0.0)
	mat.set_shader_parameter("spawn_x", absf(Steppe.SPAWN[1].x))
	mat.set_shader_parameter("spawn_r", Steppe.SPAWN_R)
	mat.set_shader_parameter("team0_col", GameData.TEAM_COLOR[0])
	mat.set_shader_parameter("team1_col", GameData.TEAM_COLOR[1])
	for k in ["grass", "moss", "soil", "rock"]:
		mat.set_shader_parameter(k + "_tex", load("res://assets/textures/%s_col.jpg" % k))
		mat.set_shader_parameter(k + "_nrm", load("res://assets/textures/%s_nrm.jpg" % k))
	ground_material = mat
	uses_voxels = ClassDB.class_exists("VoxelTerrain") and not OS.has_feature("no_voxels") and OS.get_environment("OTUKEN_NO_VOXELS") != "1"
	ground = (load("res://scripts/ground/ground_voxel.gd") if uses_voxels else load("res://scripts/ground/ground_mesh.gd")).new()
	ground.name = "Ground"
	add_child(ground)
	ground.setup(mat)

	# not on Android: its shader is too big for Mali GPUs ("Max uniform block size exceeded"), and a
	# material whose shader failed to link crashed the game during matches (Huawei P30, Mali-G76)
	uses_terrain3d = ClassDB.class_exists("Terrain3D") and not OS.has_feature("no_terrain3d") and not OS.has_feature("android") \
		and OS.get_environment("OTUKEN_NO_T3D") != "1"
	var backdrop: Node3D = (load("res://scripts/ground/backdrop_terrain3d.gd") if uses_terrain3d else load("res://scripts/ground/backdrop_simple.gd")).new()
	backdrop.name = "Backdrop"
	add_child(backdrop)
	backdrop.setup()  # Terrain3D setup is async (texture generation); it fills in when ready



## Replaces the ground with fresh, unbroken ground (craters gone) and re-bakes navigation.
func reset_ground() -> void:
	Steppe.reset_craters()
	var mat: Material = ground_material
	ground.queue_free()
	ground = (load("res://scripts/ground/ground_voxel.gd") if uses_voxels else load("res://scripts/ground/ground_mesh.gd")).new()
	ground.name = "Ground"
	add_child(ground)
	ground.setup(mat)
	scenery.restore()
	nav_ready = false
	_nav_dirty = true
	_nav_wait = 0.0


## Ground height (including craters) at x, z.
func height_at(x: float, z: float) -> float:
	return Steppe.height(x, z)


## How much of the ground around the spawns and the centre is ready, 0..1 (loading bar).
func ground_progress() -> float:
	var pts: Array[Vector3] = [Vector3.ZERO]
	for sp in Steppe.SPAWN:
		pts.append(Vector3(sp.x, 0.0, sp.y))
	var n := 0
	for p in pts:
		if ground.is_ready_at(p):
			n += 1
	return float(n) / pts.size()


func ground_ready() -> bool:
	for s in Steppe.SPAWN:
		if not ground.is_ready_at(Vector3(s.x, 0.0, s.y)):
			return false
	return ground.is_ready_at(Vector3.ZERO)


## Blasts a crater: a bowl `radius_flat` metres across at the ground surface.
func dig(x: float, z: float, radius_flat: float) -> void:
	var r := radius_flat / 0.6
	var s := Steppe.crater_sphere(x, z, r)
	Steppe.add_crater(s)
	ground.dig(s)
	scenery.cut(x, z, radius_flat)
	dug.emit(x, z, radius_flat)
	_nav_dirty = true
	_nav_wait = 0.6


## Line of sight between two points over the ground and obstacles (not units).
func line_of_sight(a: Vector3, b: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(a, b, LAYER_WORLD)
	return get_world_3d().direct_space_state.intersect_ray(q).is_empty()


## First point where the segment a→b hits the ground or an obstacle, or an empty dictionary.
func ray_world(a: Vector3, b: Vector3) -> Dictionary:
	var q := PhysicsRayQueryParameters3D.create(a, b, LAYER_WORLD)
	return get_world_3d().direct_space_state.intersect_ray(q)


## Path over the navigation mesh, or an empty array while it is still being baked.
func path(from: Vector3, to: Vector3) -> PackedVector3Array:
	if not nav_ready:
		return PackedVector3Array()
	return NavigationServer3D.map_get_path(get_world_3d().navigation_map, from, to, true)


func _process(delta: float) -> void:
	_animate_herd(delta)
	if _nav_dirty and not _nav_baking:
		_nav_wait -= delta
		if _nav_wait <= 0.0:
			_bake_navigation()


# ------------------------------------------------------------------------------ herds and bushes

var _herd: Array[Dictionary] = []
var _herd_t := 0.0


## Horses and cows grazing in the corrals and by the camps, and caragana bushes.
func _build_herd() -> void:
	var m := Maps.get_map()
	var i := 0
	for a: Vector3 in Maps.herd(m):
		var base := Steppe.base_height(a.x, a.y)
		var yaw := float((i * 137) % 360)
		var at := Vector3(a.x, base, a.y)
		_herd.append(scenery.add_horse(self, at, deg_to_rad(yaw), i * 7 + 1) if a.z < 0.5 else scenery.add_cow(self, at, deg_to_rad(yaw), i * 7 + 2))
		i += 1
	var k := 0
	for b: Vector2 in Maps.bushes(m):
		scenery.add_bush(self, Vector3(b.x, Steppe.base_height(b.x, b.y), b.y), 300 + k)
		k += 1


## Grazing: the neck dips to the grass and comes up to look about; tails swish. A few animals at a
## time, and only every other frame, so a big herd costs next to nothing.
func _animate_herd(dt: float) -> void:
	if _herd.is_empty():
		return
	_herd_t += dt
	for h in _herd:
		var t: float = _herd_t * 0.35 + h.phase
		var graze := smoothstep(0.2, 0.6, sin(t) * 0.5 + 0.5)   # long spells with the head down
		(h.neck as Node3D).rotation.z = h.rest - graze * (1.0 if h.kind == 0 else 0.5)
		(h.tail as Node3D).rotation.x = sin(_herd_t * 2.3 + h.phase * 3.0) * 0.35


# ------------------------------------------------------------------------------ navigation (Recast)

func _setup_navigation() -> void:
	nav_region = NavigationRegion3D.new()
	nav_region.name = "FieldNavigation"
	add_child(nav_region)
	_nav_mesh = NavigationMesh.new()
	_nav_mesh.cell_size = 0.25
	_nav_mesh.cell_height = 0.25
	_nav_mesh.agent_radius = 0.5
	_nav_mesh.agent_height = 1.75   # a whole number of cell heights
	_nav_mesh.agent_max_climb = 0.5
	_nav_mesh.agent_max_slope = 42.0
	_nav_mesh.region_min_size = 4.0
	_nav_dirty = true
	_nav_wait = 0.0


## Recast bakes from triangles sampled off Steppe.height (craters included) plus the stones as
## obstructions, on a worker thread; the region swaps meshes when it finishes.
func _bake_navigation() -> void:
	_nav_dirty = false
	_nav_baking = true
	# the whole job runs on a worker thread: sampling the ground is ~40k points, too slow for a frame
	_bake_task = WorkerThreadPool.add_task(_bake_job.bind(_nav_mesh.duplicate() as NavigationMesh, Steppe.obstacles.duplicate(), Steppe.walls.duplicate()))


## Waits for a navigation bake still running on a worker thread. Call before freeing the world:
## the job uses this node, and finishing on a freed world crashed (slow phones, quick map changes).
func finish_jobs() -> void:
	if _bake_task >= 0:
		WorkerThreadPool.wait_for_task_completion(_bake_task)
		_bake_task = -1


func _bake_job(mesh: NavigationMesh, obstacles: Array, walls: Array) -> void:
	var src := NavigationMeshSourceGeometryData3D.new()
	var faces := PackedVector3Array()
	var step := 0.75
	var x0 := -Steppe.HX - 0.5
	var z0 := -Steppe.HZ - 0.5
	var nx := int((Steppe.HX * 2.0 + 1.0) / step) + 1
	var nz := int((Steppe.HZ * 2.0 + 1.0) / step) + 1
	var pts := PackedVector3Array()
	pts.resize(nx * nz)
	for iz in nz:
		for ix in nx:
			var x := x0 + ix * step
			var z := z0 + iz * step
			pts[iz * nx + ix] = Vector3(x, Steppe.height(x, z), z)
	faces.resize((nx - 1) * (nz - 1) * 6)
	var f := 0
	for iz in nz - 1:
		for ix in nx - 1:
			var i := iz * nx + ix
			faces[f] = pts[i]
			faces[f + 1] = pts[i + 1]
			faces[f + 2] = pts[i + nx]
			faces[f + 3] = pts[i + 1]
			faces[f + 4] = pts[i + nx + 1]
			faces[f + 5] = pts[i + nx]
			f += 6
	src.add_faces(faces, Transform3D.IDENTITY)
	for o: Vector4 in obstacles:
		var outline := PackedVector3Array()
		var r: float = o.z + 0.15
		for i in 8:
			var ang := TAU * i / 8.0
			outline.append(Vector3(o.x + cos(ang) * r, 0.0, o.y + sin(ang) * r))
		src.add_projected_obstruction(outline, Steppe.height(o.x, o.y) - 1.0, 4.0, true)
	for w: Array in walls:
		var dir := Vector2.from_angle(deg_to_rad(float(w[3])))
		var side := Vector2(-dir.y, dir.x) * (_wall_t(w) * 0.5 + 0.15)
		var along := dir * (float(w[2]) * 0.5 + 0.15)
		var c := Vector2(w[0], w[1])
		var outline := PackedVector3Array()
		for q in [c - along - side, c + along - side, c + along + side, c - along + side]:
			outline.append(Vector3(q.x, 0.0, q.y))
		src.add_projected_obstruction(outline, Steppe.height(c.x, c.y) - 1.0, 4.0, true)
	NavigationServer3D.bake_from_source_geometry_data(mesh, src)
	call_deferred("_apply_nav", mesh)


func _on_baked(mesh: NavigationMesh) -> void:
	call_deferred("_apply_nav", mesh)


func _apply_nav(mesh: NavigationMesh) -> void:
	if _bake_task >= 0 and WorkerThreadPool.is_task_completed(_bake_task):
		WorkerThreadPool.wait_for_task_completion(_bake_task)   # releases the finished task
		_bake_task = -1
	nav_region.navigation_mesh = mesh
	_nav_baking = false
	nav_ready = mesh.get_polygon_count() > 0
	nav_version += 1
	if nav_version == 1:
		Log.i("world", "navmesh baked: %d polygons" % mesh.get_polygon_count())


# ------------------------------------------------------------------------------ props

func _build_obstacles() -> void:
	for o in Steppe.obstacles:
		var t: int = int(o.w)
		if t == Steppe.Ob.TREE:
			continue
		var base := Steppe.base_height(o.x, o.y)
		var body := StaticBody3D.new()
		body.collision_layer = LAYER_WORLD
		body.collision_mask = 0
		body.position = Vector3(o.x, base, o.y)
		add_child(body)
		var col := CollisionShape3D.new()
		var cyl := CylinderShape3D.new()
		cyl.radius = o.z
		var seed_value := int(absf(o.x * 13.0 + o.y * 7.0)) + (1 if o.x > 0 else 0)
		if t == Steppe.Ob.BALBAL:
			cyl.height = 2.4
			col.position.y = 0.6
			scenery.add_balbal(body, o.z, Vector3(0, base, 0))
		elif t == Steppe.Ob.LARCH or t == Steppe.Ob.BIRCH:
			cyl.height = 6.0   # the trunk stops shots and sight; the crown is high enough to see under
			col.position.y = 2.0
			scenery.add_tree(body, t == Steppe.Ob.BIRCH, seed_value)
		elif t == Steppe.Ob.TENT:
			cyl.height = 4.0   # a whole yurt: full cover
			col.position.y = 0.8
			scenery.add_yurt(Vector3(o.x, base, o.y), Vector3(o.x + cos(seed_value) * 5.0, base, o.y + sin(seed_value) * 5.0), Color(0.62, 0.2, 0.14))
		elif t == Steppe.Ob.YURT:
			cyl.height = 3.0   # a ruined yurt: about 2 m of felt heap and standing lattice, full cover
			col.position.y = 0.5
			scenery.add_ruined_yurt(body, o.z, seed_value)
		else:
			cyl.height = 3.0
			col.position.y = 0.4
			scenery.add_rock(body, o.z, seed_value)
		col.shape = cyl
		body.add_child(col)


## Dry-stone walls and ruined ramparts: a box collider along the wall, drawn as a row of rough
## stones whose tops follow the ground, so the wall sits on the steppe instead of floating.
static func _wall_t(w: Array) -> float:
	return float(w[5]) if w.size() > 5 and float(w[5]) > 0.0 else Steppe.WALL_T


func _build_walls() -> void:
	var stone := Color(0.56, 0.53, 0.48)
	var rng := RandomNumberGenerator.new()
	rng.seed = 911
	for w: Array in Steppe.walls:
		var len: float = w[2]
		var h: float = w[4]
		var dir := Vector2.from_angle(deg_to_rad(float(w[3])))
		var c := Vector2(w[0], w[1])
		var base := INF
		for k: float in [-0.5, 0.0, 0.5]:
			var q := c + dir * len * k
			base = minf(base, Steppe.base_height(q.x, q.y))
		var body := StaticBody3D.new()
		body.collision_layer = LAYER_WORLD
		body.collision_mask = 0
		body.position = Vector3(c.x, base, c.y)
		body.rotation.y = -deg_to_rad(float(w[3]))
		add_child(body)
		var col := CollisionShape3D.new()
		var box := BoxShape3D.new()
		var thick := _wall_t(w)
		box.size = Vector3(len, h + 1.0, thick)
		col.shape = box
		col.position.y = (h + 1.0) * 0.5 - 1.0
		body.add_child(col)
		if w.size() > 6:   # a wreck, not a wall: Scenery draws it inside the collider
			scenery.add_wreck(body, String(w[6]), len, h, thick, rng.randi(), base)
			continue
		# stones: courses of rough blocks, the top course broken for ruins
		var x := -len * 0.5
		while x < len * 0.5 - 0.05:
			var bw := minf(rng.randf_range(0.6, 1.1) * (2.0 if thick >= 2.0 else 1.0), len * 0.5 - x)   # big blocks on thick walls
			var q := c + dir * (x + bw * 0.5)
			var g := Steppe.base_height(q.x, q.y) - base
			var top := h * (rng.randf_range(0.7, 1.0) if h > 1.5 else rng.randf_range(0.88, 1.06))
			var tint := stone.lightened(rng.randf_range(-0.08, 0.1))
			var m := Props.box(body, Vector3(x + bw * 0.5, (g - 0.4 + top) * 0.5, 0), Vector3(bw * 1.02, top - g + 0.4, thick * rng.randf_range(0.94, 1.03)), tint,
				Vector3(rng.randf_range(-2.0, 2.0), rng.randf_range(-4.0, 4.0), rng.randf_range(-2.0, 2.0)))
			var mm := _own_mat(m)
			mm.albedo_texture = load("res://assets/textures/rock_col.jpg")
			mm.uv1_triplanar = true
			mm.uv1_scale = Vector3.ONE * 0.6
			if h > 1.5 and rng.randf() < 0.5:   # a loose block lying at the foot of a ruin
				Props.box(body, Vector3(x + bw * 0.5, g + 0.15, (thick * 0.5 + 0.3) * (1.0 if rng.randf() < 0.5 else -1.0)), Vector3(0.5, 0.3, 0.4), tint, Vector3(0, rng.randf_range(0, 90), 8))
			x += bw


func _build_tree() -> void:
	# The Kut Tree: the world tree at the heart of the field, hung with wishing rags.
	var t := StaticBody3D.new()
	t.name = "KutTree"
	t.collision_layer = LAYER_WORLD
	add_child(t)
	var col := CollisionShape3D.new()
	var cyl := CylinderShape3D.new()
	cyl.radius = 0.55
	cyl.height = 3.0
	col.shape = cyl
	col.position.y = 1.0
	t.add_child(col)
	scenery.add_kut_tree(t)
	point_light = OmniLight3D.new()
	point_light.distance_fade_enabled = true   # far lights are not drawn (each one costs a pass in Compatibility)
	point_light.distance_fade_begin = 40.0
	point_light.distance_fade_length = 8.0
	point_light.position = Vector3(0, 3.4, 0)
	point_light.omni_range = 8.0
	point_light.light_energy = 1.4
	point_light.light_color = Color(0.91, 0.71, 0.29)
	t.add_child(point_light)


## Each map's own landmarks (the tuğ flags and the cart belong to the game mode).
const S := Steppe.S


func _build_landmarks() -> void:
	match Maps.current:
		"orhun":
			# Kül Tigin's and Bilge Kagan's steles on their stone turtles, behind each tuğ, with the
			# altar and the carved couples of their enclosures; kurgan stone rings; the Orkhon river.
			for team in 2:
				var sx := -1.0 if team == 0 else 1.0
				# inside each khanate's fortress: the stele behind its tuğ, the altar and the couples by the walls
				_stele(Vector3(sx * 54.5, Steppe.base_height(sx * 54.5, 0.0), 0.0), team)
				_altar(Vector3(sx * 39.0, 0.0, 0.0))
				for z in [-12.0, 12.0]:
					_couple(Vector3(sx * 46.0, 0.0, z), sx)
			for k in Steppe.kurgans:
				_stone_ring(Vector2(k.x, k.y), k.z * 0.75)
			_river()
		"ergenekon":
			_forge(Vector3(-52.0, Steppe.base_height(-52.0, 9.0), 9.0))
			_iron_mountain()
			_cliffs()
			_road_dressing()
			_wolf_stone(Vector3(52.0, 0.0, -10.0))


func _stele(p: Vector3, team: int) -> void:
	var body := StaticBody3D.new()
	body.collision_layer = LAYER_WORLD
	body.collision_mask = 0
	body.position = p
	body.rotation.y = PI / 2.0
	add_child(body)
	var col := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(1.6, 4.2, 1.4)
	col.shape = box
	col.position.y = 2.0
	body.add_child(col)
	var stone := Color(0.55, 0.53, 0.5)
	# the turtle: shell, head and four feet
	Props.sphere(body, Vector3(0, 0.25, 0), Vector3(1.7, 0.75, 2.2), stone.darkened(0.15))
	Props.sphere(body, Vector3(0, 0.3, 1.25), Vector3(0.5, 0.42, 0.6), stone.darkened(0.15))
	for f in [Vector2(-0.7, 0.75), Vector2(0.7, 0.75), Vector2(-0.7, -0.75), Vector2(0.7, -0.75)]:
		Props.sphere(body, Vector3(f.x, 0.1, f.y), Vector3(0.45, 0.25, 0.5), stone.darkened(0.2))
	# the stele: 3.3 m tall, 1.3 m wide, with a rounded crown and the khagan's ibex emblem
	Props.box(body, Vector3(0, 2.25, 0), Vector3(1.3, 3.3, 0.42), stone)
	Props.cylinder(body, Vector3(0, 3.9, 0), 0.65, 0.42, stone, Vector3(90, 0, 0))
	Props.box(body, Vector3(0, 3.55, 0.22), Vector3(0.55, 0.4, 0.04), GameData.TEAM_COLOR[team].darkened(0.2))
	for i in 7:   # rows of runes
		Props.box(body, Vector3(0, 1.0 + i * 0.32, 0.215), Vector3(0.95, 0.05, 0.02), stone.darkened(0.45), Vector3.ZERO, false)


## The smith's forge where the exodus begins: anvil, bellows and a fire.
func _forge(p: Vector3) -> void:
	var n := Node3D.new()
	n.position = p
	add_child(n)
	Props.box(n, Vector3(0, 0.35, 0), Vector3(1.4, 0.7, 1.4), Color(0.35, 0.33, 0.3))
	Props.box(n, Vector3(0, 0.85, 0), Vector3(0.7, 0.3, 0.35), Color(0.18, 0.18, 0.2))
	Props.sphere(n, Vector3(0.9, 0.5, 0.0), Vector3(0.9, 0.5, 0.7), Color(0.42, 0.28, 0.18))
	var fire := Props.sphere(n, Vector3(-0.3, 0.95, 0.0), Vector3(0.45, 0.35, 0.45), Color(1.0, 0.45, 0.1), Vector3.ZERO, false)
	var fm := _own_mat(fire)
	fm.emission_enabled = true
	fm.emission = Color(1.0, 0.5, 0.15)
	fm.emission_energy_multiplier = 3.0
	var l := OmniLight3D.new()
	l.distance_fade_enabled = true   # far lights are not drawn (each one costs a pass in Compatibility)
	l.distance_fade_begin = 40.0
	l.distance_fade_length = 8.0
	l.position = Vector3(-0.3, 1.4, 0)
	l.light_color = Color(1.0, 0.55, 0.2)
	l.light_energy = 1.6
	l.omni_range = 6.0
	n.add_child(l)


## The iron mountain beyond the east camp, with the molten pass the cart must reach.
func _iron_mountain() -> void:
	var n := Node3D.new()
	n.name = "IronMountain"
	add_child(n)
	var iron := Color(0.24, 0.23, 0.25)
	var rng := RandomNumberGenerator.new()
	rng.seed = 840
	for i in 20:
		var z := -40.0 + i * 4.2
		if absf(z) < 2.5:
			continue   # the pass
		var h := rng.randf_range(12.0, 22.0)
		var x := Steppe.HX + 7.0 + rng.randf_range(0.0, 5.0)
		var rock := Props.box(n, Vector3(x, h * 0.5 - 1.0, z), Vector3(rng.randf_range(5.0, 8.0), h, rng.randf_range(4.0, 6.0)), iron.lightened(rng.randf_range(0.0, 0.12)),
			Vector3(rng.randf_range(-6.0, 6.0), rng.randf_range(0.0, 40.0), rng.randf_range(-5.0, 5.0)))
		var rm := _own_mat(rock)
		rm.metallic = 0.7
		rm.roughness = 0.45
	# the melted cleft: glowing iron in the pass
	var glow := Props.box(n, Vector3(Steppe.HX + 9.0, 3.0, 0.0), Vector3(6.0, 6.0, 1.6), Color(1.0, 0.4, 0.1), Vector3.ZERO, false)
	var gm := _own_mat(glow)
	gm.emission_enabled = true
	gm.emission = Color(1.0, 0.42, 0.12)
	gm.emission_energy_multiplier = 2.0
	var l := OmniLight3D.new()
	l.distance_fade_enabled = true   # far lights are not drawn (each one costs a pass in Compatibility)
	l.distance_fade_begin = 40.0
	l.distance_fade_length = 8.0
	l.position = Vector3(Steppe.HX + 5.0, 3.0, 0.0)
	l.light_color = Color(1.0, 0.5, 0.2)
	l.light_energy = 2.0
	l.omni_range = 12.0
	n.add_child(l)


func _build_camps() -> void:
	# The shanyrak emblems are painted by the ground shader; here the yurts, doors to the field.
	for team in 2:
		var sx := -1.0 if team == 0 else 1.0
		for z in [-4.5, 4.5]:
			var p := Vector3(sx * (Steppe.HX + 3.5), Steppe.base_height(sx * (Steppe.HX + 3.5), z), z)
			scenery.add_yurt(p, Vector3(0, p.y, 0), GameData.TEAM_COLOR[team])


func set_point_owner(owner_team: int) -> void:
	if point_light == null:
		return
	var c := GameData.TEAM_COLOR[owner_team] if owner_team >= 0 else Color(0.91, 0.71, 0.29)
	point_light.light_color = c
	ground_material.set_shader_parameter("point_col", c)


func _ground(x: float, z: float) -> Vector3:
	return Vector3(x, Steppe.base_height(x, z), z)


func _altar(p: Vector3) -> void:
	p = _ground(p.x, p.z)
	var stone := Color(0.6, 0.57, 0.52)
	Props.box(self, p + Vector3(0, 0.3, 0), Vector3(1.2, 0.6, 0.8), stone)
	Props.box(self, p + Vector3(0, 0.65, 0), Vector3(1.4, 0.1, 1.0), stone.darkened(0.15))
	Props.cylinder(self, p + Vector3(0, 0.76, 0), 0.18, 0.12, Color(0.55, 0.4, 0.25))   # offering bowl


## A carved couple: two small stone figures side by side, as found in the khagans' enclosures.
func _couple(p: Vector3, face: float) -> void:
	for dz in [-0.32, 0.32]:
		var q := _ground(p.x, p.z + dz)
		var n := Node3D.new()
		n.position = q
		add_child(n)
		scenery.add_balbal(n, 0.32, Vector3(-face * 5.0, 0, 0))


func _stone_ring(c: Vector2, r: float) -> void:
	for i in 12:
		var a := TAU * i / 12.0
		var q := _ground(c.x + cos(a) * r, c.y + sin(a) * r)
		Props.box(self, q + Vector3(0, 0.08, 0), Vector3(0.35, 0.22, 0.28), Color(0.62, 0.6, 0.56), Vector3(0, rad_to_deg(a) * 1.7, 0), false)


func _river() -> void:
	var water := Props.box(self, Vector3(0, 0.4, -Steppe.HZ - 10.5), Vector3(130.0, 0.1, 5.0), Color(0.3, 0.5, 0.62, 0.85), Vector3.ZERO, false)
	var wm := _own_mat(water)
	wm.roughness = 0.08
	wm.metallic = 0.3
	for i in 14:
		var n := Node3D.new()
		n.position = Vector3(-60.0 + i * 9.0, 0.2, -Steppe.HZ - 7.5 - (i % 3) * 0.7)
		add_child(n)
		scenery.add_rock(n, 0.7 + (i % 3) * 0.3, 300 + i)


## Ergenekon is a green valley ringed by sheer cliffs.
func _cliffs() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 552
	for side in [-1.0, 1.0]:
		var x := -Steppe.HX - 10.0
		while x < Steppe.HX + 6.0:
			var h := rng.randf_range(9.0, 17.0)
			# the north wall stands back past the menu camera (the hero showcase is on the north bank)
			var z: float = Steppe.HZ + rng.randf_range(17.0, 20.0) if side > 0.0 else -Steppe.HZ - rng.randf_range(6.5, 9.0)
			var c := Props.box(self, Vector3(x, h * 0.5 - 1.0, z), Vector3(rng.randf_range(5.0, 8.0), h, rng.randf_range(3.0, 5.0)), Color(0.5, 0.47, 0.42).lightened(rng.randf_range(0.0, 0.1)),
				Vector3(rng.randf_range(-4.0, 4.0), rng.randf_range(-25.0, 25.0), side * rng.randf_range(2.0, 8.0)))
			var cm := _own_mat(c)
			cm.albedo_texture = load("res://assets/textures/rock_col.jpg")
			cm.uv1_triplanar = true
			cm.uv1_world_triplanar = true
			cm.uv1_scale = Vector3.ONE * 0.12
			x += rng.randf_range(4.5, 6.5)


## Torches and fences along the cart road, so the way is easy to read from anywhere.
func _road_dressing() -> void:
	var path: Array = Maps.get_map().path
	var length := Maps.path_length(path)
	var d := 3.0
	var i := 0
	while d < length - 2.0:
		var pd := Maps.path_point(path, d)
		var p: Vector2 = pd[0]
		var dir: Vector2 = pd[1]
		var side := Vector2(-dir.y, dir.x) * (2.7 if i % 2 == 0 else -2.7)
		var q := _ground(p.x + side.x, p.y + side.y)
		if not _blocked(Vector2(q.x, q.z), 1.0):
			Props.cylinder(self, q + Vector3(0, 0.8, 0), 0.06, 1.6, Color(0.3, 0.2, 0.12))
			Props.cylinder(self, q + Vector3(0, 1.65, 0), 0.12, 0.18, Color(0.25, 0.2, 0.18))
			var flame := Props.sphere(self, q + Vector3(0, 1.85, 0), Vector3(0.22, 0.32, 0.22), Color(1.0, 0.6, 0.2), Vector3.ZERO, false)
			_own_mat(flame).shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		# a short rail fence on the other side
		var fs := -side
		var f0 := _ground(p.x + fs.x * 1.05, p.y + fs.y * 1.05)
		if i % 3 == 1 and not _blocked(Vector2(f0.x, f0.z), 1.2):
			var yaw := rad_to_deg(atan2(-dir.y, dir.x))
			for k in [-0.9, 0.9]:
				Props.box(self, f0 + Vector3(dir.x * k, 0.45, dir.y * k), Vector3(0.1, 0.9, 0.1), Color(0.36, 0.25, 0.15))
			Props.box(self, f0 + Vector3(0, 0.7, 0), Vector3(2.0, 0.07, 0.06), Color(0.42, 0.3, 0.18), Vector3(0, yaw, 0))
			Props.box(self, f0 + Vector3(0, 0.4, 0), Vector3(2.0, 0.07, 0.06), Color(0.42, 0.3, 0.18), Vector3(0, yaw, 0))
		d += 3.6
		i += 1


func _blocked(p: Vector2, pad: float) -> bool:
	for o in Steppe.obstacles:
		if p.distance_to(Vector2(o.x, o.y)) < o.z + pad:
			return true
	if Steppe.wall_distance(p) < pad:
		return true
	return absf(p.x) > Steppe.HX - 0.5 or absf(p.y) > Steppe.HZ - 0.5


## The gray wolf that led the people out, carved in stone above the pass: the wolf trail's end.
func _wolf_stone(p: Vector3) -> void:
	p = _ground(p.x, p.z)
	var n := Node3D.new()
	n.position = p
	n.rotation.y = PI * 0.15
	add_child(n)
	var rock := Node3D.new()
	n.add_child(rock)
	scenery.add_rock(rock, 1.0, 77)
	var g := Color(0.62, 0.62, 0.64)
	var w := Node3D.new()
	w.position = Vector3(0, 1.55, 0)
	n.add_child(w)
	Props.capsule(w, Vector3(0, 0.45, 0), 0.26, 1.1, g, Vector3(0, 0, 90))
	Props.sphere(w, Vector3(0.55, 0.62, 0), Vector3(0.36, 0.38, 0.32), g)
	Props.box(w, Vector3(0.82, 0.58, 0), Vector3(0.3, 0.16, 0.16), g.darkened(0.1))
	for z in [-0.09, 0.09]:
		Props.box(w, Vector3(0.52, 0.86, z), Vector3(0.08, 0.18, 0.06), g.darkened(0.15), Vector3(0, 0, -10))
	for x in [-0.35, 0.35]:
		for z in [-0.12, 0.12]:
			Props.cylinder(w, Vector3(x, 0.12, z), 0.05, 0.5, g.darkened(0.1))
	Props.cylinder(w, Vector3(-0.68, 0.5, 0), 0.07, 0.55, g, Vector3(0, 0, 55))


## A private copy of a mesh's (shared, cached) material, safe to change.
func _own_mat(mi: MeshInstance3D) -> StandardMaterial3D:
	var m := (mi.material_override as StandardMaterial3D).duplicate() as StandardMaterial3D
	mi.material_override = m
	return m
