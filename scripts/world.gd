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

var _nav_mesh: NavigationMesh
var _nav_dirty := false
var _nav_baking := false
var _nav_wait := 0.0


func build() -> void:
	Steppe.init()
	Steppe.reset_craters()
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/ground.gdshader")
	mat.set_shader_parameter("point_r", Steppe.POINT_R)
	mat.set_shader_parameter("spawn_x", absf(Steppe.SPAWN[1].x))
	mat.set_shader_parameter("spawn_r", Steppe.SPAWN_R)
	mat.set_shader_parameter("team0_col", GameData.TEAM_COLOR[0])
	mat.set_shader_parameter("team1_col", GameData.TEAM_COLOR[1])
	ground_material = mat
	uses_voxels = ClassDB.class_exists("VoxelTerrain") and not OS.has_feature("no_voxels") and OS.get_environment("OTUKEN_NO_VOXELS") != "1"
	ground = (load("res://scripts/ground/ground_voxel.gd") if uses_voxels else load("res://scripts/ground/ground_mesh.gd")).new()
	ground.name = "Ground"
	add_child(ground)
	ground.setup(mat)

	uses_terrain3d = ClassDB.class_exists("Terrain3D") and not OS.has_feature("no_terrain3d") and OS.get_environment("OTUKEN_NO_T3D") != "1"
	var backdrop: Node3D = (load("res://scripts/ground/backdrop_terrain3d.gd") if uses_terrain3d else load("res://scripts/ground/backdrop_simple.gd")).new()
	backdrop.name = "Backdrop"
	add_child(backdrop)
	backdrop.setup()  # Terrain3D setup is async (texture generation); it fills in when ready

	_build_obstacles()
	_build_tree()
	_build_camps()
	_setup_navigation()
	print("[OTUKEN] world: voxels=%s terrain3d=%s physics=%s" % [uses_voxels, uses_terrain3d, ProjectSettings.get_setting("physics/3d/physics_engine")])


## Replaces the ground with fresh, unbroken ground (craters gone) and re-bakes navigation.
func reset_ground() -> void:
	Steppe.reset_craters()
	var mat: Material = ground_material
	ground.queue_free()
	ground = (load("res://scripts/ground/ground_voxel.gd") if uses_voxels else load("res://scripts/ground/ground_mesh.gd")).new()
	ground.name = "Ground"
	add_child(ground)
	ground.setup(mat)
	nav_ready = false
	_nav_dirty = true
	_nav_wait = 0.0


## Ground height (including craters) at x, z.
func height_at(x: float, z: float) -> float:
	return Steppe.height(x, z)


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
	if _nav_dirty and not _nav_baking:
		_nav_wait -= delta
		if _nav_wait <= 0.0:
			_bake_navigation()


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
	for iz in nz - 1:
		for ix in nx - 1:
			var a := pts[iz * nx + ix]
			var b := pts[iz * nx + ix + 1]
			var c := pts[(iz + 1) * nx + ix]
			var d := pts[(iz + 1) * nx + ix + 1]
			faces.append_array([a, b, c, b, d, c])
	src.add_faces(faces, Transform3D.IDENTITY)
	for o in Steppe.obstacles:
		var outline := PackedVector3Array()
		var r: float = o.z + 0.15
		for i in 8:
			var ang := TAU * i / 8.0
			outline.append(Vector3(o.x + cos(ang) * r, 0.0, o.y + sin(ang) * r))
		src.add_projected_obstruction(outline, Steppe.height(o.x, o.y) - 1.0, 4.0, true)
	var mesh := _nav_mesh.duplicate() as NavigationMesh
	NavigationServer3D.bake_from_source_geometry_data_async(mesh, src, _on_baked.bind(mesh))


func _on_baked(mesh: NavigationMesh) -> void:
	call_deferred("_apply_nav", mesh)


func _apply_nav(mesh: NavigationMesh) -> void:
	nav_region.navigation_mesh = mesh
	_nav_baking = false
	nav_ready = mesh.get_polygon_count() > 0
	nav_version += 1
	if nav_version == 1:
		print("[OTUKEN] navmesh baked: %d polygons" % mesh.get_polygon_count())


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
		if t == Steppe.Ob.BALBAL:
			cyl.height = 2.4
			col.position.y = 0.6
			_balbal(body, o.z)
		else:
			cyl.height = 3.0
			col.position.y = 0.4
			_rock(body, o.z, o.x * 13.0 + o.y * 7.0)
		col.shape = cyl
		body.add_child(col)


func _balbal(parent: Node3D, r: float) -> void:
	# A carved standing stone (balbal) with a face turned toward the camera (south, +z).
	var grey := Color(0.55, 0.56, 0.59)
	var carve := Color(0.2, 0.2, 0.23)
	Props.box(parent, Vector3(0, 0.7, 0), Vector3(r * 1.5, 1.4, r * 1.05), grey)
	Props.sphere(parent, Vector3(0, 1.4, 0), Vector3(r * 1.5, 0.5, r * 1.05), grey)
	var f := r * 0.53
	Props.box(parent, Vector3(-r * 0.3, 1.18, f), Vector3(r * 0.35, 0.06, 0.05), carve)
	Props.box(parent, Vector3(r * 0.3, 1.18, f), Vector3(r * 0.35, 0.06, 0.05), carve)
	Props.box(parent, Vector3(0, 1.04, f), Vector3(0.05, 0.2, 0.05), carve)
	Props.box(parent, Vector3(-r * 0.2, 0.86, f), Vector3(r * 0.45, 0.05, 0.05), carve, Vector3(0, 0, 14))
	Props.box(parent, Vector3(r * 0.2, 0.86, f), Vector3(r * 0.45, 0.05, 0.05), carve, Vector3(0, 0, -14))


func _rock(parent: Node3D, r: float, seed_value: float) -> void:
	var rock := Color(0.34, 0.36, 0.41)
	Props.box(parent, Vector3(0, 0.45, 0), Vector3(r * 1.6, 1.1, r * 1.4), rock, Vector3(4, fmod(seed_value, 90.0), 3))
	Props.box(parent, Vector3(r * 0.25, 0.8, -r * 0.1), Vector3(r, 0.9, r), rock.lightened(0.12), Vector3(9, fmod(seed_value * 3.0, 90.0), -6))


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
	var bark := Color(0.27, 0.19, 0.12)
	Props.cylinder(t, Vector3(0, 1.0, 0), 0.5, 2.0, bark)
	for i in 5:
		var a := TAU * i / 5.0 + 0.4
		Props.cylinder(t, Vector3(cos(a) * 0.55, 2.0, sin(a) * 0.55), 0.09, 1.1, bark, Vector3(rad_to_deg(sin(a)) * 0.9, 0, rad_to_deg(-cos(a)) * 0.9))
	var leaf_a := Color(0.42, 0.55, 0.25)
	var leaf_b := Color(0.78, 0.64, 0.27)
	for i in 6:
		var a := TAU * i / 6.0
		Props.sphere(t, Vector3(cos(a) * 0.8, 2.5 + (i % 2) * 0.15, sin(a) * 0.8), Vector3.ONE * 0.95, leaf_b if i % 3 == 0 else leaf_a)
	Props.sphere(t, Vector3(0, 2.75, 0), Vector3.ONE * 1.15, leaf_a)
	var rags: Array[Color] = [Color(0.91, 0.89, 0.82), Color(0.76, 0.25, 0.18), Color(0.24, 0.48, 0.84), Color(0.91, 0.71, 0.29)]
	for i in 10:
		var a := TAU * i / 10.0 + 0.2
		var rr := 1.15 + (i % 2) * 0.1
		Props.box(t, Vector3(cos(a) * rr, 1.95 - (i % 2) * 0.15, sin(a) * rr), Vector3(0.09, 0.4, 0.03), rags[i % 4], Vector3(0, -rad_to_deg(a), 0), false)
	point_light = OmniLight3D.new()
	point_light.position = Vector3(0, 2.6, 0)
	point_light.omni_range = 8.0
	point_light.light_energy = 1.4
	point_light.light_color = Color(0.91, 0.71, 0.29)
	t.add_child(point_light)


func _build_camps() -> void:
	# The shanyrak emblems are painted by the ground shader; here only the yurts.
	for team in 2:
		var sx := -1.0 if team == 0 else 1.0
		for z in [-4.5, 4.5]:
			var p := Vector3(sx * 27.5, Steppe.base_height(sx * 27.5, z), z)
			Props.cylinder(self, p + Vector3(0, 0.7, 0), 1.5, 1.4, Color(0.86, 0.82, 0.72))
			Props.sphere(self, p + Vector3(0, 1.4, 0), Vector3(3.0, 1.3, 3.0), Color(0.8, 0.76, 0.66))
			Props.cylinder(self, p + Vector3(0, 1.42, 0), 1.52, 0.1, GameData.TEAM_COLOR[team])


func set_point_owner(owner_team: int) -> void:
	var c := GameData.TEAM_COLOR[owner_team] if owner_team >= 0 else Color(0.91, 0.71, 0.29)
	point_light.light_color = c
	ground_material.set_shader_parameter("point_col", c)
