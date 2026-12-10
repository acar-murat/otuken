class_name Scenery
extends Node3D
## The field's living detail, all built in code from photo textures (assets/textures) and small
## shaders: steppe grass, sculpted rocks and pebbles, carved balbal stones, the Kut Tree (a
## sacred birch hung with wishing rags) and felt yurts with their banners. Craters cut the grass
## and pebbles away where they land.

const TEX := "res://assets/textures/%s.jpg"
const RAG_COLORS: Array[Color] = [Color(0.93, 0.92, 0.86), Color(0.24, 0.5, 0.86), Color(0.78, 0.2, 0.16),
	Color(0.92, 0.72, 0.26), Color(0.3, 0.55, 0.3)]

var _grass: MultiMeshInstance3D
var _grass_pos := PackedVector3Array()
var _grass_xf: Array[Transform3D] = []
var _pebbles: MultiMeshInstance3D
var _pebble_pos := PackedVector3Array()
var _pebble_xf: Array[Transform3D] = []
var _rock_mat: StandardMaterial3D
var _rng := RandomNumberGenerator.new()


func build() -> void:
	_rng.seed = 1071   # Malazgirt: the same field every time
	_rock_mat = StandardMaterial3D.new()
	_rock_mat.albedo_texture = load(TEX % "rock_col")
	_rock_mat.normal_enabled = true
	_rock_mat.normal_texture = load(TEX % "rock_nrm")
	_rock_mat.uv1_triplanar = true
	_rock_mat.uv1_world_triplanar = true
	_rock_mat.uv1_scale = Vector3.ONE * 0.45
	_rock_mat.albedo_color = Color(0.9, 0.88, 0.84)
	_rock_mat.roughness = 0.9
	_build_grass()
	_build_pebbles()


## Removes grass and pebbles inside a crater (they were blown away with the earth).
func cut(x: float, z: float, radius: float) -> void:
	_cut(_grass, _grass_pos, x, z, radius * 1.1)
	_cut(_pebbles, _pebble_pos, x, z, radius * 1.1)


## Fresh ground for a new match: everything grows back.
func restore() -> void:
	for i in _grass_xf.size():
		_grass.multimesh.set_instance_transform(i, _grass_xf[i])
	for i in _pebble_xf.size():
		_pebbles.multimesh.set_instance_transform(i, _pebble_xf[i])


func _cut(mmi: MultiMeshInstance3D, pos: PackedVector3Array, x: float, z: float, r: float) -> void:
	if mmi == null:
		return
	var mm := mmi.multimesh
	var r2 := r * r
	for i in pos.size():
		var p := pos[i]
		if (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r2:
			mm.set_instance_transform(i, Transform3D(Basis().scaled(Vector3.ZERO), p))


# ------------------------------------------------------------------------------ grass

## Free of grass: camps, the sacred circle's centre, around stones, the steep banks.
func _bare(x: float, z: float, pad: float) -> bool:
	if absf(x) > Steppe.HX + 1.5 or absf(z) > Steppe.HZ + 1.5:
		return true
	for s in Steppe.SPAWN:
		if Vector2(x, z).distance_to(s) < Steppe.SPAWN_R * 0.95:
			return true
	if Maps.mode() == "control" and Vector2(x, z).length() < Steppe.POINT_R * 0.55:
		return true
	for o in Steppe.obstacles:
		if Vector2(x, z).distance_to(Vector2(o.x, o.y)) < o.z + pad:
			return true
	if Steppe.wall_distance(Vector2(x, z)) < pad + 0.1:
		return true
	for k in Steppe.kits:
		if Vector2(x, z).distance_to(Vector2(k.x, k.y)) < 1.1 + k.z * 0.5:
			return true
	var e := 0.4
	var gx := Steppe.height(x + e, z) - Steppe.height(x - e, z)
	var gz := Steppe.height(x, z + e) - Steppe.height(x, z - e)
	return Vector2(gx, gz).length() / (2.0 * e) > 0.9   # steeper than ~42 degrees


func _build_grass() -> void:
	var spacing := 0.58   # full density (sparser since the field grew); Settings shows a fraction per quality level
	var cart_road: Array = Maps.get_map().get("path", [])
	var road := func(x: float, z: float) -> float:
		if not cart_road.is_empty():
			return Maps.path_distance(cart_road, Vector2(x, z)) * 0.55   # the cart track is wider
		return absf(z - 1.9 * sin(x / Steppe.SPAWN[1].x * PI))
	var xforms: Array[Transform3D] = []
	var cols: Array[Color] = []
	var x := -Steppe.HX - 1.5
	while x < Steppe.HX + 1.5:
		var z := -Steppe.HZ - 1.5
		while z < Steppe.HZ + 1.5:
			var px := x + _rng.randf_range(-0.45, 0.45) * spacing
			var pz := z + _rng.randf_range(-0.45, 0.45) * spacing
			z += spacing
			if _bare(px, pz, 0.25):
				continue
			if not cart_road.is_empty() and Maps.path_distance(cart_road, Vector2(px, pz)) < 1.5:
				continue   # the cart track: bare, so the guide line reads
			if road.call(px, pz) < 0.9 and absf(px) < Steppe.SPAWN[1].x and _rng.randf() < 0.85:
				continue   # the worn road
			var kind := _rng.randf()
			var s := _rng.randf_range(0.75, 1.25)
			var col := Color(1.0, 1.0, 1.0)
			if kind < 0.12:
				# Feather grass (Stipa): tall, pale, silver-gold, the steppe's own.
				s *= 1.4
				col = Color(1.25, 1.18, 0.98)
			elif kind < 0.45:
				col = Color(1.12, 1.0, 0.8)   # drying
			else:
				col = Color(0.95, 1.05, 0.85)
			var b := Basis(Vector3.UP, _rng.randf() * TAU).scaled(Vector3(s, s * _rng.randf_range(0.85, 1.2), s))
			var p := Vector3(px, Steppe.height(px, pz) - 0.02, pz)
			xforms.append(Transform3D(b, p))
			cols.append(col)
			_grass_pos.append(p)
		x += spacing
	# Shuffle (same order for all three arrays) so showing only the first N tufts thins the grass
	# evenly instead of cutting off a strip of the field.
	for i in range(xforms.size() - 1, 0, -1):
		var j := _rng.randi_range(0, i)
		var t := xforms[i]; xforms[i] = xforms[j]; xforms[j] = t
		var c := cols[i]; cols[i] = cols[j]; cols[j] = c
		var q := _grass_pos[i]; _grass_pos[i] = _grass_pos[j]; _grass_pos[j] = q
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_colors = true
	mm.mesh = _tuft_mesh()
	mm.instance_count = xforms.size()
	for i in xforms.size():
		mm.set_instance_transform(i, xforms[i])
		mm.set_instance_color(i, cols[i])
	_grass_xf = xforms
	_grass = MultiMeshInstance3D.new()
	_grass.name = "Grass"
	_grass.multimesh = mm
	_grass.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/grass.gdshader")
	_grass.material_override = mat
	add_child(_grass)
	print("[OTUKEN] scenery: %d grass tufts" % xforms.size())


## Shows a fraction (0..1) of the grass tufts; set from the graphics quality setting.
func set_grass_density(f: float) -> void:
	if _grass != null:
		var mm := _grass.multimesh
		mm.visible_instance_count = clampi(int(mm.instance_count * f), 0, mm.instance_count)


## Three crossed cards, 0.5 m wide and 0.3 m tall.
func _tuft_mesh() -> ArrayMesh:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for k in 3:
		var a := PI * k / 3.0
		var d := Vector3(cos(a), 0, sin(a)) * 0.25
		var h := 0.3
		var v := [-d, d, d + Vector3(0, h, 0), -d + Vector3(0, h, 0)]
		var uv := [Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 0)]
		for i in [0, 1, 2, 0, 2, 3]:
			st.set_uv(uv[i])
			st.set_normal(Vector3.UP)
			st.add_vertex(v[i])
	return st.commit()


# ------------------------------------------------------------------------------ rocks

## A weathered stone: a sphere pushed about by noise, squashed and scaled.
func rock_mesh(seed_value: int, size: Vector3, rough := 0.28, rings := 12) -> ArrayMesh:
	var noise := FastNoiseLite.new()
	noise.seed = seed_value
	noise.frequency = 1.4
	noise.fractal_octaves = 4
	var sm := SphereMesh.new()
	sm.radius = 0.5
	sm.height = 1.0
	sm.radial_segments = rings * 2
	sm.rings = rings
	var arrays := sm.get_mesh_arrays()
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var idx: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for i in idx:
		var d := verts[i].normalized()
		var n := noise.get_noise_3dv(d * 1.2)
		# Flatter underneath, with a few sharp shelves from a stepped noise.
		var shelf := floorf(n * 4.0) / 4.0
		var p := d * 0.5 * (1.0 + (n * 0.7 + shelf * 0.3) * rough * 2.0)
		if p.y < -0.15:
			p.y = lerpf(p.y, -0.15, 0.6)
		st.add_vertex(Vector3(p.x * size.x, p.y * size.y, p.z * size.z))
	st.index()
	st.generate_normals()
	return st.commit()


## A big rock (an obstacle). Its collision is made by World.
func add_rock(parent: Node3D, r: float, seed_value: int) -> void:
	var main := MeshInstance3D.new()
	main.mesh = rock_mesh(seed_value, Vector3(r * 2.2, r * 1.7, r * 1.9))
	main.material_override = _rock_mat
	main.position.y = r * 0.45
	main.rotation.y = float(seed_value % 360)
	parent.add_child(main)
	var side := MeshInstance3D.new()
	side.mesh = rock_mesh(seed_value + 7, Vector3(r * 1.2, r * 0.9, r * 1.1))
	side.material_override = _rock_mat
	side.position = Vector3(r * 0.9, r * 0.15, r * 0.4)
	parent.add_child(side)


func _build_pebbles() -> void:
	var meshes: Array[ArrayMesh] = []
	for i in 3:
		meshes.append(rock_mesh(40 + i, Vector3(1.0, 0.6, 0.85), 0.32, 6))
	var count := 90 if OS.has_feature("mobile") else 160
	var root := Node3D.new()
	root.name = "Pebbles"
	add_child(root)
	# One MultiMesh for the scattered stones; craters clear them like the grass.
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = meshes[0]
	var xf: Array[Transform3D] = []
	var tries := 0
	while xf.size() < count and tries < count * 10:
		tries += 1
		var x := _rng.randf_range(-Steppe.HX, Steppe.HX)
		var z := _rng.randf_range(-Steppe.HZ, Steppe.HZ)
		if _bare(x, z, 0.4):
			continue
		var s := _rng.randf_range(0.08, 0.32) * (2.2 if _rng.randf() < 0.1 else 1.0)
		var b := Basis(Vector3(_rng.randf(), 1.0, _rng.randf()).normalized(), _rng.randf() * TAU).scaled(Vector3.ONE * s)
		var p := Vector3(x, Steppe.height(x, z) + s * 0.12, z)
		xf.append(Transform3D(b, p))
		_pebble_pos.append(p)
	mm.instance_count = xf.size()
	for i in xf.size():
		mm.set_instance_transform(i, xf[i])
	_pebble_xf = xf
	_pebbles = MultiMeshInstance3D.new()
	_pebbles.multimesh = mm
	_pebbles.material_override = _rock_mat
	root.add_child(_pebbles)


# ------------------------------------------------------------------------------ balbal

## A carved standing stone, its face turned toward `look`.
func add_balbal(parent: Node3D, r: float, look: Vector3) -> void:
	var h := 1.55 + r * 0.6
	var hw := r * 0.72
	var hd := r * 0.4
	var noise := FastNoiseLite.new()
	noise.seed = int(r * 1000.0)
	noise.frequency = 2.0
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var sides := 24
	var rows := 22
	var ring := []
	for j in rows + 1:
		var v := float(j) / rows
		var y := v * h
		# Shoulders, a neck, a rounded head; the stone narrows a little toward the foot.
		var w := lerpf(0.92, 1.0, smoothstep(0.0, 0.5, v))
		w *= 1.0 - 0.1 * exp(-pow((v - 0.69) / 0.035, 2.0))
		var dome := 1.0
		if v > 0.88:
			dome = sqrt(maxf(0.0, 1.0 - pow((v - 0.88) / 0.12, 2.0)))
		var pts := []
		for i in sides:
			var a := TAU * i / sides
			# A rounded rectangle (superellipse) section.
			var cx := cos(a)
			var cz := sin(a)
			var px := signf(cx) * pow(absf(cx), 0.4) * hw * w * maxf(dome, 0.04)
			var pz := signf(cz) * pow(absf(cz), 0.4) * hd * w * maxf(dome, 0.04)
			var chip := noise.get_noise_3d(px * 3.0, y * 2.0, pz * 3.0) * 0.03
			pts.append(Vector3(px * (1.0 + chip), y, pz * (1.0 + chip)))
		ring.append(pts)
	for j in rows:
		for i in sides:
			var i2 := (i + 1) % sides
			var a: Vector3 = ring[j][i]
			var b: Vector3 = ring[j][i2]
			var c: Vector3 = ring[j + 1][i]
			var d: Vector3 = ring[j + 1][i2]
			for p in [a, b, c, b, d, c]:   # clockwise seen from outside (Godot's front face)
				st.add_vertex(p)
	st.index()
	st.generate_normals()
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	var mat := ShaderMaterial.new()
	mat.shader = load("res://shaders/balbal.gdshader")
	mat.set_shader_parameter("rock_tex", load(TEX % "rock_col"))
	mat.set_shader_parameter("rock_nrm", load(TEX % "rock_nrm"))
	mat.set_shader_parameter("height", h)
	mat.set_shader_parameter("half_width", hw)
	mi.material_override = mat
	mi.position.y = -0.15
	parent.add_child(mi)
	var dir := look - parent.global_position
	mi.rotation.y = atan2(dir.x, dir.z)


# ------------------------------------------------------------------------------ the Kut Tree

## A sacred birch: a pale trunk that splits into crooked limbs, sprays of leaves, gold among
## the green, and rags of every colour tied to the lower branches for wishes.
func add_kut_tree(parent: Node3D) -> void:
	var bark := StandardMaterial3D.new()
	bark.albedo_texture = load(TEX % "bark_col")
	bark.normal_enabled = true
	bark.normal_texture = load(TEX % "bark_nrm")
	bark.albedo_color = Color(1.0, 0.98, 0.94)
	bark.roughness = 0.85
	var wood := SurfaceTool.new()
	wood.begin(Mesh.PRIMITIVE_TRIANGLES)
	var tips: Array[Vector3] = []
	var ties: Array[Vector3] = []
	# Root flare and trunk.
	var trunk_top := Vector3(0.15, 3.0, -0.1)
	_limb(wood, Vector3(0, -0.3, 0), Vector3(0.02, 1.2, 0.0), 0.62, 0.36, 0.0)
	_limb(wood, Vector3(0.02, 1.2, 0.0), trunk_top, 0.36, 0.3, 1.2)
	for i in 5:
		var a := TAU * i / 5.0 + _rng.randf_range(-0.3, 0.3)
		var out := Vector3(cos(a), 0, sin(a))
		var dir := (out * _rng.randf_range(0.6, 0.9) + Vector3.UP).normalized()
		var start := trunk_top + Vector3(0, _rng.randf_range(-0.6, 0.3), 0)
		_branch(wood, start, dir, _rng.randf_range(2.4, 3.0), 0.2, 3, tips, ties)
	_limb(wood, trunk_top, trunk_top + Vector3(-0.1, 2.6, 0.1), 0.24, 0.06, 3.0)
	tips.append(trunk_top + Vector3(-0.1, 2.6, 0.1))
	var trunk := MeshInstance3D.new()
	trunk.name = "Wood"
	wood.index()
	wood.generate_normals()
	trunk.mesh = wood.commit()
	trunk.material_override = bark
	parent.add_child(trunk)

	# Leaves: a few cards around every tip, facing every way.
	var leaves := SurfaceTool.new()
	leaves.begin(Mesh.PRIMITIVE_TRIANGLES)
	for t in tips:
		for k in 4:
			var c := t + Vector3(_rng.randf_range(-0.5, 0.5), _rng.randf_range(-0.3, 0.4), _rng.randf_range(-0.5, 0.5))
			var b := Basis(Vector3(_rng.randf() - 0.5, _rng.randf() - 0.5, _rng.randf() - 0.5).normalized(), _rng.randf() * TAU)
			_card(leaves, c, b.x * 0.8, b.y * 0.8)
	var crown := MeshInstance3D.new()
	crown.name = "Leaves"
	crown.mesh = leaves.commit()
	var lm := ShaderMaterial.new()
	lm.shader = load("res://shaders/leaves.gdshader")
	crown.material_override = lm
	parent.add_child(crown)

	# Wishing rags tied along the lower limbs.
	var cloth := SurfaceTool.new()
	cloth.begin(Mesh.PRIMITIVE_TRIANGLES)
	for p in ties:
		var c := RAG_COLORS[_rng.randi() % RAG_COLORS.size()]
		var yaw := _rng.randf() * TAU
		var w := Vector3(cos(yaw), 0, sin(yaw)) * _rng.randf_range(0.05, 0.08)
		_strip(cloth, p, w, _rng.randf_range(0.35, 0.7), c)
	var rags := MeshInstance3D.new()
	rags.name = "Rags"
	rags.mesh = cloth.commit()
	var rm := ShaderMaterial.new()
	rm.shader = load("res://shaders/cloth.gdshader")
	rags.material_override = rm
	rags.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(rags)

	# An ovoo of offering stones around the foot of the tree.
	var stones := Node3D.new()
	parent.add_child(stones)
	for i in 14:
		var a := TAU * i / 14.0 + _rng.randf_range(-0.1, 0.1)
		var s := _rng.randf_range(0.14, 0.26)
		var m := MeshInstance3D.new()
		m.mesh = rock_mesh(90 + i, Vector3(s * 1.3, s, s * 1.1), 0.3, 6)
		m.material_override = _rock_mat
		m.position = Vector3(cos(a) * 0.95, s * 0.2, sin(a) * 0.95)
		stones.add_child(m)


func _branch(st: SurfaceTool, start: Vector3, dir: Vector3, length: float, radius: float, depth: int,
		tips: Array[Vector3], ties: Array[Vector3]) -> void:
	# A crooked limb in three bends.
	var p := start
	var d := dir
	var r := radius
	var v := 0.0
	for k in 3:
		d = (d + Vector3(_rng.randf_range(-0.3, 0.3), _rng.randf_range(-0.1, 0.25), _rng.randf_range(-0.3, 0.3))).normalized()
		var q := p + d * length / 3.0
		var r2 := r * 0.8
		_limb(st, p, q, r, r2, v)
		v += length / 3.0
		if p.y < 4.6 and p.y > 2.2 and depth >= 2:
			for n in 3:
				ties.append(p.lerp(q, _rng.randf()) + Vector3(0, -r, 0))
		p = q
		r = r2
	if depth <= 0:
		tips.append(p)
		return
	var kids := 2 if depth > 1 else 3
	for i in kids:
		var side := d.cross(Vector3.UP).normalized().rotated(d, _rng.randf() * TAU)
		var nd := (d * 0.7 + side * _rng.randf_range(0.4, 0.8) + Vector3.UP * 0.2).normalized()
		_branch(st, p, nd, length * _rng.randf_range(0.55, 0.7), r * 0.85, depth - 1, tips, ties)
	tips.append(p)


## A tapered tube from a to b (radius ra to rb), with bark UVs: u around, v along (metres).
func _limb(st: SurfaceTool, a: Vector3, b: Vector3, ra: float, rb: float, v0: float) -> void:
	var axis := (b - a).normalized()
	var side := axis.cross(Vector3.FORWARD if absf(axis.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT).normalized()
	var up := axis.cross(side)
	var sides := 10 if ra > 0.12 else 6
	var span := a.distance_to(b)
	for i in sides:
		var a0 := TAU * i / sides
		var a1 := TAU * (i + 1) / sides
		var d0 := side * cos(a0) + up * sin(a0)
		var d1 := side * cos(a1) + up * sin(a1)
		var u0 := float(i) / sides * maxf(1.0, ra * 6.0)
		var u1 := float(i + 1) / sides * maxf(1.0, ra * 6.0)
		var quad := [[a + d0 * ra, Vector2(u0, v0)], [a + d1 * ra, Vector2(u1, v0)],
			[b + d1 * rb, Vector2(u1, v0 + span)], [b + d0 * rb, Vector2(u0, v0 + span)]]
		for k in [0, 2, 1, 0, 3, 2]:
			st.set_uv(quad[k][1] * Vector2(1.0, 0.6))
			st.add_vertex(quad[k][0])


func _card(st: SurfaceTool, c: Vector3, ax: Vector3, ay: Vector3) -> void:
	var v := [c - ax - ay, c + ax - ay, c + ax + ay, c - ax + ay]
	var uv := [Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 0)]
	var n := ax.cross(ay).normalized()
	for i in [0, 1, 2, 0, 2, 3]:
		st.set_uv(uv[i])
		st.set_normal(n)
		st.add_vertex(v[i])


## A hanging strip of cloth tied at `top`.
func _strip(st: SurfaceTool, top: Vector3, w: Vector3, span: float, col: Color) -> void:
	var bend := Vector3(_rng.randf_range(-0.08, 0.08), 0, _rng.randf_range(-0.08, 0.08))
	var v := [top - w, top + w, top + w + Vector3(0, -span, 0) + bend, top - w + Vector3(0, -span, 0) + bend]
	var uv := [Vector2(0, 0), Vector2(1, 0), Vector2(1, 1), Vector2(0, 1)]
	for i in [0, 1, 2, 0, 2, 3]:
		st.set_color(col)
		st.set_uv(uv[i])
		st.add_vertex(v[i])


# ------------------------------------------------------------------------------ yurts

## A felt yurt facing `look`: lattice wall and domed roof under one felt cover, a painted wooden
## door, the shanyrak crown, and a horsetail banner (tug) beside it in the camp's colour.
func add_yurt(at: Vector3, look: Vector3, team_col: Color) -> void:
	var root := Node3D.new()
	root.name = "Yurt"
	add_child(root)
	root.position = at
	var dir := look - at
	root.rotation.y = atan2(dir.x, dir.z)
	var R := 2.2
	var wall := 1.5
	var crown := 0.42
	var top := 2.75
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var prof: Array[Vector2] = []   # (radius, height) from the foot to the crown
	for j in 6:
		prof.append(Vector2(R * (1.0 + 0.015 * j / 5.0), wall * j / 5.0))
	for j in range(1, 13):
		var t := j / 12.0
		prof.append(Vector2(lerpf(R * 1.015, crown, t), wall + (top - wall) * (1.0 - pow(1.0 - t, 1.5))))
	var lens: Array[float] = [0.0]
	for j in range(1, prof.size()):
		lens.append(lens[j - 1] + prof[j].distance_to(prof[j - 1]))
	var total: float = lens[lens.size() - 1]
	var seg := 48
	for j in prof.size() - 1:
		for i in seg:
			var a0 := TAU * i / seg
			var a1 := TAU * (i + 1) / seg
			var p := [[a0, j], [a1, j], [a1, j + 1], [a0, j + 1]]
			for k in [0, 1, 2, 0, 2, 3]:   # clockwise seen from outside
				var ang: float = p[k][0]
				var row: int = p[k][1]
				var pr := prof[row]
				st.set_uv(Vector2(ang / TAU, lens[row] / total))
				st.add_vertex(Vector3(cos(ang) * pr.x, pr.y, sin(ang) * pr.x))
	st.generate_normals()
	var shell := MeshInstance3D.new()
	shell.mesh = st.commit()
	var felt := ShaderMaterial.new()
	felt.shader = load("res://shaders/felt.gdshader")
	felt.set_shader_parameter("band", team_col)
	felt.set_shader_parameter("wall_top", lens[5] / total)
	shell.material_override = felt
	root.add_child(shell)
	# Crown: a felt cap and the wooden shanyrak ring with its crossed bars.
	var wood := Color(0.42, 0.26, 0.14)
	Props.cylinder(root, Vector3(0, top - 0.02, 0), crown + 0.04, 0.06, Color(0.8, 0.76, 0.66))
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = crown - 0.04
	tm.outer_radius = crown + 0.04
	ring.mesh = tm
	ring.material_override = Props.material(wood)
	ring.position.y = top + 0.03
	root.add_child(ring)
	for k in 2:
		Props.box(root, Vector3(0, top + 0.06, 0), Vector3(crown * 2.0, 0.04, 0.05), wood, Vector3(0, 45 + k * 90, 0))
	# Door: a painted wooden door in its frame, under a felt flap rolled above it.
	var door_col := Color(0.66, 0.24, 0.1)
	Props.box(root, Vector3(0, 0.66, R + 0.02), Vector3(0.95, 1.32, 0.08), wood)
	Props.box(root, Vector3(0, 0.62, R + 0.06), Vector3(0.78, 1.18, 0.04), door_col)
	for k in 2:
		Props.box(root, Vector3(0, 0.35 + k * 0.55, R + 0.085), Vector3(0.6, 0.04, 0.02), Color(0.9, 0.72, 0.3))
	Props.cylinder(root, Vector3(0, 1.38, R + 0.08), 0.09, 1.0, Color(0.78, 0.74, 0.64), Vector3(0, 0, 90))
	# The tug: a horsetail banner on a spear-topped pole.
	var pole := Vector3(R + 0.9, 0, R * 0.5)
	Props.cylinder(root, pole + Vector3(0, 1.9, 0), 0.04, 3.8, wood)
	Props.sphere(root, pole + Vector3(0, 3.82, 0), Vector3.ONE * 0.12, Color(0.85, 0.7, 0.3))
	Props.cylinder(root, pole + Vector3(0, 4.0, 0), 0.025, 0.3, Color(0.75, 0.75, 0.78))
	var tail := SurfaceTool.new()
	tail.begin(Mesh.PRIMITIVE_TRIANGLES)
	for k in 10:
		var a := TAU * k / 10.0
		var w := Vector3(cos(a), 0, sin(a)) * 0.05
		_strip(tail, pole + Vector3(cos(a) * 0.05, 3.72, sin(a) * 0.05), w.rotated(Vector3.UP, PI / 2.0), 0.9, team_col.darkened(0.15) if k % 2 == 0 else Color(0.12, 0.1, 0.09))
	var flag := MeshInstance3D.new()
	flag.mesh = tail.commit()
	var cm := ShaderMaterial.new()
	cm.shader = load("res://shaders/cloth.gdshader")
	flag.material_override = cm
	root.add_child(flag)
