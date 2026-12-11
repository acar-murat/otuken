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
	Log.i("scenery", "%d grass tufts" % xforms.size())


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


# ------------------------------------------------------------------------------ cover props
# Trees, ruined yurts and caravan wrecks: the field's cover besides rocks and walls. All built
# from primitives with flat colours so World's merge folds each kind into a few meshes.

const FELT := Color(0.76, 0.72, 0.63)
const FELT_DARK := Color(0.5, 0.46, 0.4)
const CHAR := Color(0.17, 0.15, 0.13)
const WOOD := Color(0.43, 0.29, 0.17)
const WOOD_OLD := Color(0.52, 0.43, 0.33)
const WOOD_DARK := Color(0.27, 0.19, 0.12)
const BRASS := Color(0.78, 0.6, 0.28)
var _cone: CylinderMesh
var _wheel: CylinderMesh


func _cone_mesh() -> CylinderMesh:
	if _cone == null:
		_cone = CylinderMesh.new()
		_cone.top_radius = 0.0
		_cone.bottom_radius = 0.5
		_cone.height = 1.0
		_cone.radial_segments = 9
		_cone.rings = 1
	return _cone


func _wheel_mesh() -> CylinderMesh:
	if _wheel == null:
		_wheel = CylinderMesh.new()
		_wheel.top_radius = 0.5
		_wheel.bottom_radius = 0.5
		_wheel.height = 1.0
		_wheel.radial_segments = 16
		_wheel.rings = 1
	return _wheel


## A steppe tree: a Siberian larch (a narrow spire of tiers, now and then gone autumn-gold) or a
## white birch with a rounded crown. The trunk is bare up to about 2.4 m, so heroes read clearly
## under the crown; World gives the trunk its collider.
func add_tree(parent: Node3D, birch: bool, seed_value: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value * 7 + 3
	var tall := rng.randf_range(0.85, 1.15)
	var lean := Vector3(rng.randf_range(-3, 3), rng.randf_range(0, 360), rng.randf_range(-3, 3))
	var tree := Node3D.new()
	tree.rotation_degrees = lean
	parent.add_child(tree)
	if birch:
		var bark := Color(0.9, 0.88, 0.82)
		Props.cylinder(tree, Vector3(0, 2.6 * tall, 0), 0.2, 5.4 * tall, bark)
		for k in 5:   # dark bands of birch bark
			Props.cylinder(tree, Vector3(0, (0.5 + k * 0.85) * tall, 0), 0.205, 0.12, Color(0.2, 0.19, 0.17), Vector3.ZERO, false)
		var leaf := Color(0.47, 0.6, 0.27).lerp(Color(0.86, 0.74, 0.3), 0.35 if seed_value % 4 == 0 else 0.0)
		for k in 4:
			var a := TAU * k / 4.0 + rng.randf()
			var c := Vector3(cos(a) * 0.7, (4.2 + rng.randf_range(0.0, 1.4)) * tall, sin(a) * 0.7)
			Props.sphere(tree, c, Vector3(2.0, 1.6, 2.0) * rng.randf_range(0.85, 1.15), leaf.lightened(rng.randf_range(-0.06, 0.08)))
		Props.sphere(tree, Vector3(0, 6.0 * tall, 0), Vector3(1.6, 1.8, 1.6), leaf)
	else:
		Props.cylinder(tree, Vector3(0, 3.6 * tall, 0), 0.26, 7.2 * tall, WOOD_DARK.lightened(0.1))
		Props.cylinder(tree, Vector3(0, 0.25, 0), 0.4, 0.5, WOOD_DARK, Vector3.ZERO, false)   # root flare
		var gold := seed_value % 5 == 0
		var needles := Color(0.78, 0.6, 0.2) if gold else Color(0.3, 0.44, 0.22)
		var tiers := 4
		for k in tiers:   # wide at the bottom, a spire on top; the lowest tier starts at ~2.6 m
			var t := float(k) / (tiers - 1)
			var w := lerpf(3.2, 1.2, t) * rng.randf_range(0.9, 1.1)
			var y := (2.6 + k * 1.35) * tall
			Props._add(tree, _cone_mesh(), Vector3(0, y + 1.0, 0), Vector3(w, 2.2, w), needles.lightened(rng.randf_range(-0.05, 0.06) + t * 0.05), Vector3.ZERO, true)
		for k in 3:   # a few bare dead limbs low on the trunk
			var a := rng.randf() * TAU
			Props.cylinder(tree, Vector3(cos(a) * 0.4, (1.6 + k * 0.4) * tall, sin(a) * 0.4), 0.04, 0.9, WOOD_DARK,
				Vector3(rad_to_deg(sin(a)) * 1.2, 0, -rad_to_deg(cos(a)) * 1.2), false)


## A yurt wrecked in a raid. The lattice wall (kerege) still stands, crossed laths you can see
## through, with a gap where it was smashed in. Some roof poles (uuk) still reach for the crown,
## others are snapped or fallen. The crown ring (shanyrak) has dropped and leans inside. What is
## left of the felt hangs in torn, partly burnt sheets on one side of the roof and the wall, and
## lies in the grass with the door.
func add_ruined_yurt(parent: Node3D, r: float, seed_value: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value * 11 + 5
	var root := Node3D.new()
	root.rotation.y = rng.randf() * TAU
	parent.add_child(root)
	var R := r * 0.95
	var wall := 1.45
	var top := 2.6
	var crown := 0.45
	var burnt := seed_value % 3 == 0
	var lath := WOOD_OLD.lerp(CHAR, 0.6) if burnt else WOOD_OLD
	var felt := FELT.lerp(CHAR, 0.5) if burnt else FELT
	var smash := rng.randf() * TAU   # where the wall was broken in
	var panels := 22
	var door := PI * 0.5             # the doorway faces +z
	for i in panels:
		var a0 := TAU * i / panels
		var a1 := TAU * (i + 1) / panels
		var mid := (a0 + a1) * 0.5
		if absf(angle_difference(mid, door)) < 0.2:
			continue
		var broken := absf(angle_difference(mid, smash)) < 0.55
		var h := wall * (rng.randf_range(0.25, 0.6) if broken else 1.0)
		var p0 := Vector3(cos(a0) * R, 0.0, sin(a0) * R)
		var p1 := Vector3(cos(a1) * R, 0.0, sin(a1) * R)
		# two crossed laths per panel and a top rail
		_beam(root, p0, p1 + Vector3(0, h, 0), 0.045, lath)
		_beam(root, p1, p0 + Vector3(0, h, 0), 0.045, lath)
		if not broken:
			_beam(root, p0 + Vector3(0, h, 0), p1 + Vector3(0, h, 0), 0.05, lath)
	# door posts
	for s in [-0.2, 0.2]:
		_beam(root, Vector3(cos(door + s) * R, 0, sin(door + s) * R), Vector3(cos(door + s) * R, wall, sin(door + s) * R), 0.09, WOOD)
	# roof poles: most still reach the crown's old place, some snapped short, some fallen in the grass
	var poles := 18
	var hub := Vector3(0, top, 0)
	for i in poles:
		var a := TAU * i / poles + rng.randf_range(-0.05, 0.05)
		var foot := Vector3(cos(a) * R, wall, sin(a) * R)
		var head := hub + Vector3(cos(a) * crown, 0, sin(a) * crown)
		if absf(angle_difference(a, smash)) < 0.6:
			var lie := Vector3(cos(a) * (R + 1.6), 0.05, sin(a) * (R + 1.6))   # fallen outward
			_beam(root, Vector3(cos(a) * R, 0.05, sin(a) * R) + Vector3(sin(a), 0, -cos(a)) * rng.randf_range(-0.6, 0.6), lie, 0.05, WOOD)
			continue
		var t := 1.0 if rng.randf() < 0.55 else rng.randf_range(0.35, 0.7)
		_beam(root, foot, foot.lerp(head, t) + Vector3(0, -0.35 * (1.0 - t), 0), 0.05, WOOD)
	# the crown ring has dropped in and leans against the far wall
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = crown - 0.06
	tm.outer_radius = crown + 0.05
	tm.rings = 18
	tm.ring_segments = 6
	ring.mesh = tm
	ring.material_override = Props.material(WOOD)
	ring.position = Vector3(cos(smash + PI) * R * 0.45, 0.55, sin(smash + PI) * R * 0.45)
	ring.rotation = Vector3(deg_to_rad(65), -(smash + PI), 0)
	root.add_child(ring)
	for k in 2:
		Props.box(ring, Vector3.ZERO, Vector3(crown * 2.0, 0.06, 0.06), WOOD, Vector3(0, 45 + k * 90, 0), false)
	# torn felt: sheets still on the roof on the side away from the smash, ragged in width and
	# length, and a sheet hanging down the outside of the wall
	var keep := smash + PI
	for i in 4:
		var a := keep + (i - 1.5) * 0.42 + rng.randf_range(-0.08, 0.08)
		var foot := Vector3(cos(a) * (R + 0.05), wall + 0.05, sin(a) * (R + 0.05))
		var head := Vector3(cos(a) * crown, top + 0.05, sin(a) * crown)
		var reach := rng.randf_range(0.45, 0.85)
		var tone := felt.darkened(rng.randf_range(0.0, 0.2))
		if burnt and i % 2 == 0:
			tone = CHAR
		_sheet(root, foot, foot.lerp(head, reach), rng.randf_range(0.9, 1.3), tone)
		if i % 2 == 1:
			var low := Vector3(cos(a) * (R + 0.07), rng.randf_range(0.35, 0.8), sin(a) * (R + 0.07))
			_sheet(root, foot, low, rng.randf_range(0.8, 1.1), tone)
	# what lies in the grass: a felt sheet, the painted door, a pot
	Props.box(root, Vector3(cos(smash) * (R + 1.0), 0.04, sin(smash) * (R + 1.0)), Vector3(1.6, 0.05, 1.1), felt.darkened(0.12), Vector3(0, rng.randf_range(0, 180), 3), false)
	Props.box(root, Vector3(cos(door) * (R + 0.8), 0.05, sin(door) * (R + 0.8)), Vector3(0.9, 0.08, 1.3), Color(0.62, 0.24, 0.1), Vector3(0, rng.randf_range(-25, 25), 6), false)
	Props.cylinder(root, Vector3(0.3, 0.2, -0.2), 0.25, 0.4, Color(0.3, 0.27, 0.24), Vector3(80, rng.randf_range(0, 180), 0), false)


## A thin beam (a lath or pole) from a to b.
func _beam(parent: Node3D, a: Vector3, b: Vector3, thick: float, col: Color) -> void:
	var d := b - a
	if d.length() < 0.01:
		return
	var z := d.normalized()
	var x := z.cross(Vector3.UP if absf(z.y) < 0.95 else Vector3.RIGHT).normalized()
	var y := z.cross(x)
	var mi := Props.box(parent, Vector3.ZERO, Vector3.ONE, col, Vector3.ZERO, false)
	mi.transform = Transform3D(Basis(x * thick, y * thick, z * d.length()), (a + b) * 0.5)


## A felt sheet from a to b, `width` wide, lying across the line from the yurt's centre.
func _sheet(parent: Node3D, a: Vector3, b: Vector3, width: float, col: Color) -> void:
	var d := b - a
	var z := d.normalized()
	var side := Vector3(a.x, 0, a.z).normalized().cross(Vector3.UP)
	var x := (side - z * side.dot(z)).normalized()
	var y := z.cross(x)
	var mi := Props.box(parent, Vector3.ZERO, Vector3.ONE, col)
	mi.transform = Transform3D(Basis(x * width, y * 0.04, z * d.length()), (a + b) * 0.5 + y * 0.03)


## Caravan wrecks inside a wall collider (length along x, thickness along z, height h):
## "cart" a two-wheeled arba down on one axle with its load spilled; "wagon" a covered nomad
## wagon tipped on its side; "crates" a pile of chests, bales and sacks.
func add_wreck(body: Node3D, kind: String, len: float, h: float, thick: float, seed_value: int, base: float) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value
	var root := Node3D.new()
	body.add_child(root)
	# the collider's centre sits at the lowest ground point under it; lift the prop to the ground here
	var g := Steppe.base_height(body.position.x, body.position.z) - base
	root.position.y = g
	var flip := 1.0 if rng.randf() < 0.5 else -1.0
	match kind:
		"hut":
			add_hut(root, len, thick, h, seed_value)
		"fence":
			add_fence(body, len, h, seed_value, base)
			root.queue_free()
		"cart":
			# bed tipped down to the ground at the broken end
			Props.box(root, Vector3(0, 0.55, 0), Vector3(len * 0.8, 0.14, thick * 0.85), WOOD_OLD, Vector3(0, 0, 14.0 * flip))
			for s in [-1.0, 1.0]:   # side rails
				Props.box(root, Vector3(0, 0.78, s * thick * 0.4), Vector3(len * 0.78, 0.32, 0.08), WOOD, Vector3(0, 0, 14.0 * flip), false)
			# the good wheel upright (1.5 m), the broken one flat in the grass
			spoked_wheel(root, Vector3(len * 0.12 * flip, 0.75, thick * 0.5 + 0.06), 0.75, Vector3(90, 0, 0), WOOD)
			Props.cylinder(root, Vector3(len * 0.12 * flip, 0.75, thick * 0.5 + 0.13), 0.12, 0.12, BRASS.darkened(0.3), Vector3(90, 0, 0), false)
			spoked_wheel(root, Vector3(-len * 0.2 * flip, 0.07, -thick * 0.5 - 0.7), 0.75, Vector3(0, 0, 4), WOOD, false)
			for k in 3:   # two spokes broken out of it
				Props.box(root, Vector3(-len * 0.2 * flip + 0.9 + k * 0.3, 0.04, -thick * 0.5 - 0.2 - k * 0.2), Vector3(0.6, 0.05, 0.05), WOOD, Vector3(0, k * 40.0, 0), false)
			# shafts pointing at the sky
			for s in [-1.0, 1.0]:
				Props.cylinder(root, Vector3(len * 0.5 * flip, 1.0, s * 0.45), 0.05, 2.4, WOOD, Vector3(0, 0, 55.0 * flip), false)
			# spilled sacks
			for i in 3:
				Props.capsule(root, Vector3(-len * 0.45 * flip + rng.randf_range(-0.4, 0.4), 0.28, rng.randf_range(-0.6, 0.6)), 0.28, 0.9,
					Color(0.72, 0.62, 0.45).darkened(rng.randf_range(0, 0.15)), Vector3(90, rng.randf_range(0, 180), 0), false)
		"wagon":
			# a covered wagon lying on its side: floor facing us, felt hood to the other side
			Props.box(root, Vector3(0, 1.0, -thick * 0.15), Vector3(len * 0.85, 1.9, 0.16), WOOD_OLD)   # the floor, now a wall
			var hood := Props._add(root, _wheel_mesh(), Vector3(0, 0.8, -thick * 0.05), Vector3(1.8, len * 0.8, 1.6), FELT_DARK, Vector3(0, 0, 90), true)
			hood.scale = Vector3(1.6, len * 0.8, 1.8)
			for i in 4:   # the hoops through the torn felt
				Props.box(root, Vector3(lerpf(-len * 0.35, len * 0.35, i / 3.0), 1.55, 0.2), Vector3(0.08, 0.08, 1.3), WOOD, Vector3.ZERO, false)
			for s in [-1.0, 1.0]:   # wheels up in the air on the floor side
				spoked_wheel(root, Vector3(s * len * 0.3, 1.3 + 0.35 * s * flip, thick * 0.5), 0.7, Vector3(90, 0, 0), WOOD)
				Props.cylinder(root, Vector3(s * len * 0.3, 1.3 + 0.35 * s * flip, thick * 0.5 + 0.08), 0.13, 0.1, BRASS.darkened(0.3), Vector3(90, 0, 0), false)
			Props.box(root, Vector3(0, 1.3, thick * 0.42), Vector3(len * 0.7, 0.12, 0.12), WOOD_DARK, Vector3.ZERO, false)   # axle beam
			# a spilled chest and a bale beside it
			Props.box(root, Vector3(len * 0.5 * flip, 0.3, thick * 0.6), Vector3(0.9, 0.6, 0.6), WOOD_DARK, Vector3(0, 25, 0), false)
			Props.capsule(root, Vector3(-len * 0.45 * flip, 0.32, thick * 0.55), 0.32, 1.1, Color(0.7, 0.6, 0.42), Vector3(90, 60, 0), false)
		_:
			# chests with brass bands, a bale and sacks: low cover about 1 m high
			for i in 2:
				var x := (i - 0.5) * len * 0.5
				var ch := Props.box(root, Vector3(x, 0.32, 0), Vector3(len * 0.45, 0.64, thick * 0.8), WOOD_DARK if i == 0 else WOOD, Vector3(0, rng.randf_range(-8, 8), 0))
				for b in [-1.0, 1.0]:
					Props.box(root, Vector3(x + b * len * 0.13, 0.32, 0), Vector3(0.06, 0.66, thick * 0.82), BRASS, ch.rotation_degrees, false)
			Props.box(root, Vector3(len * 0.1, 0.84, 0), Vector3(len * 0.42, 0.4, thick * 0.65), WOOD_OLD, Vector3(0, rng.randf_range(10, 30), 0))
			Props.capsule(root, Vector3(-len * 0.3, 0.86, thick * 0.1), 0.2, 0.8, Color(0.74, 0.64, 0.46), Vector3(90, rng.randf_range(0, 180), 0), false)
			Props.capsule(root, Vector3(len * 0.6, 0.25, thick * 0.3), 0.25, 0.8, Color(0.62, 0.32, 0.2), Vector3(90, rng.randf_range(0, 180), 0), false)


# ------------------------------------------------------------------------------ camp life
# Spoked wheels, whole yurts' neighbours, adobe huts, wattle fences, caragana bushes, and the
# herds: horses and cows grazing (their heads and tails move, see World._animate_herd).

const ADOBE := Color(0.6, 0.48, 0.34)
const IRON := Color(0.25, 0.24, 0.25)
const HORSE_COATS: Array[Color] = [Color(0.33, 0.2, 0.12), Color(0.46, 0.28, 0.15), Color(0.6, 0.58, 0.55), Color(0.13, 0.11, 0.1), Color(0.58, 0.47, 0.31)]
const COW_COATS: Array[Color] = [Color(0.4, 0.27, 0.18), Color(0.18, 0.15, 0.13), Color(0.66, 0.52, 0.36)]


## A spoked cartwheel: twelve felloes under an iron tyre, eight spokes, a hub. `rot_deg` turns the
## wheel (90, 0, 0) stands it upright facing z; (0, 0, 0) lays it flat.
func spoked_wheel(parent: Node3D, centre: Vector3, radius: float, rot_deg: Vector3, wood: Color, shadows := true) -> Node3D:
	var w := Node3D.new()
	w.position = centre
	w.rotation_degrees = rot_deg
	parent.add_child(w)
	var seg := 2.0 * PI * radius / 12.0
	for i in 12:
		var a := TAU * i / 12.0
		Props.box(w, Vector3(cos(a) * radius * 0.9, 0, sin(a) * radius * 0.9), Vector3(seg * 1.05, 0.1, radius * 0.16), wood.darkened(0.2),
			Vector3(0, -rad_to_deg(a) - 90.0, 0), shadows)
		Props.box(w, Vector3(cos(a) * radius, 0, sin(a) * radius), Vector3(seg * 1.08, 0.11, 0.03), IRON, Vector3(0, -rad_to_deg(a) - 90.0, 0), false)
	for i in 8:
		var a := TAU * i / 8.0
		Props.box(w, Vector3(cos(a) * radius * 0.45, 0, sin(a) * radius * 0.45), Vector3(radius * 0.85, 0.05, 0.05), wood, Vector3(0, -rad_to_deg(a), 0), false)
	Props.cylinder(w, Vector3.ZERO, radius * 0.2, 0.24, wood.darkened(0.35), Vector3.ZERO, false)
	Props.cylinder(w, Vector3(0, 0.13, 0), radius * 0.12, 0.05, IRON, Vector3.ZERO, false)
	return w


## A ruined mud-brick hut (Sculta model, assets/models/src/hut.sculta): door, window, roof beams,
## a sagging reed roof, a fallen corner and rubble. Sized to the map's footprint; door faces +z.
func add_hut(parent: Node3D, len: float, depth: float, h: float, seed_value: int) -> void:
	if not _animal_scenes.has("hut"):
		_animal_scenes["hut"] = load("res://assets/models/hut.glb")
	var model: Node3D = (_animal_scenes["hut"] as PackedScene).instantiate()
	var root := Node3D.new()
	root.scale = Vector3(len / 4.2, h / 2.5, depth / 3.6)
	if seed_value % 2 == 1:
		root.rotation.y = PI   # door on the other side, fallen corner moves with it
	parent.add_child(root)
	for part: Node in model.get_children():
		if not part is MeshInstance3D:
			continue
		var mi := part as MeshInstance3D
		var xf := mi.transform
		model.remove_child(mi)
		mi.owner = null
		var mat := mi.mesh.surface_get_material(0)
		if mat != null and mat.resource_name == "adobe":
			mi.material_override = _adobe()
		root.add_child(mi)
		mi.transform = xf
	model.free()


var _adobe_mat: StandardMaterial3D


## Sun-dried mud: the soil photo, tinted and laid on in world space so blocks join up.
func _adobe() -> StandardMaterial3D:
	if _adobe_mat == null:
		_adobe_mat = StandardMaterial3D.new()
		_adobe_mat.albedo_texture = load(TEX % "soil_col")
		_adobe_mat.albedo_color = ADOBE.lightened(0.25)
		_adobe_mat.uv1_triplanar = true
		_adobe_mat.uv1_world_triplanar = true
		_adobe_mat.uv1_scale = Vector3.ONE * 0.35
		_adobe_mat.roughness = 0.95
	return _adobe_mat


## A wattle fence: stakes with willow rods woven between them, a bit uneven, about 1 m high.
func add_fence(parent: Node3D, len: float, h: float, seed_value: int, base: float) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value
	var root := Node3D.new()
	root.position.y = Steppe.base_height(parent.position.x, parent.position.z) - base
	parent.add_child(root)
	var n := maxi(2, int(len / 0.9) + 1)
	for i in n:
		var x := lerpf(-len * 0.5, len * 0.5, float(i) / (n - 1))
		Props.cylinder(root, Vector3(x, h * 0.55, 0), 0.05, h * 1.1 + rng.randf_range(-0.05, 0.1), WOOD_DARK, Vector3(rng.randf_range(-4, 4), 0, rng.randf_range(-4, 4)), false)
	var bands := int(h / 0.13)
	for k in bands:
		var y := 0.12 + k * 0.13
		Props.box(root, Vector3(0, y, 0.03 if k % 2 == 0 else -0.03), Vector3(len, 0.1, 0.05), Color(0.55, 0.43, 0.28).darkened(rng.randf_range(0, 0.15)), Vector3(0, 0, rng.randf_range(-0.6, 0.6)), k == 2)


## A caragana bush: a low thorny mound of olive leaves dotted with small yellow flowers.
func add_bush(parent: Node3D, at: Vector3, seed_value: int) -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value
	var leaf := Color(0.33, 0.4, 0.2).lightened(rng.randf_range(-0.05, 0.05))
	var s := rng.randf_range(0.75, 1.05)
	# bare woody stems fanning out from the root, small leafy clumps along and at their ends
	for k in 7:
		var a := TAU * k / 7.0 + rng.randf_range(-0.3, 0.3)
		var out := Vector3(cos(a), 0, sin(a))
		var lean := rng.randf_range(25.0, 45.0)
		var top := at + out * 0.45 * s + Vector3(0, 0.8 * s, 0)
		Props.cylinder(parent, at.lerp(top, 0.5), 0.025, 0.95 * s, WOOD_DARK, Vector3(lean * out.z, 0, -lean * out.x), false)
		for j in 2:
			var c := at.lerp(top, 0.6 + j * 0.4) + Vector3(rng.randf_range(-0.1, 0.1), 0, rng.randf_range(-0.1, 0.1))
			Props.sphere(parent, c, Vector3(0.42, 0.3, 0.42) * rng.randf_range(0.8, 1.2) * s, leaf.darkened(rng.randf_range(0, 0.15)), Vector3(0, rng.randf() * 90, 0), j == 1 and k % 3 == 0)
	for k in 10:
		var a := rng.randf() * TAU
		Props.sphere(parent, at + Vector3(cos(a) * 0.5 * s, rng.randf_range(0.55, 0.95) * s, sin(a) * 0.5 * s), Vector3.ONE * 0.07, Color(0.95, 0.78, 0.2), Vector3.ZERO, false)


var _animal_scenes := {}


## An animal modelled in Sculta (assets/models/src/*.sculta, exported to GLB). Its parts are named
## body_* / neck_* / tail*: they are moved under a root, a neck pivot and a tail pivot, and every
## "coat" surface takes this animal's colour. Returns the herd entry.
func _add_animal(parent: Node3D, file: String, at: Vector3, yaw: float, coat: Color, neck_at: Vector3, tail_at: Vector3, kind: int, seed_value: int) -> Dictionary:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_value
	if not _animal_scenes.has(file):
		_animal_scenes[file] = load("res://assets/models/%s.glb" % file)
	var model: Node3D = (_animal_scenes[file] as PackedScene).instantiate()
	var root := Marker3D.new()
	root.position = at
	root.rotation.y = yaw
	parent.add_child(root)
	var neck := Marker3D.new()
	neck.position = neck_at
	root.add_child(neck)
	var tail := Marker3D.new()
	tail.position = tail_at
	root.add_child(tail)
	var coat_mat := StandardMaterial3D.new()
	coat_mat.albedo_color = coat
	coat_mat.roughness = 0.9
	for part: Node in model.get_children():
		if not part is MeshInstance3D:
			continue
		var mi := part as MeshInstance3D
		var xf := mi.transform
		model.remove_child(mi)
		mi.owner = null
		var mat := mi.mesh.surface_get_material(0)
		if mat != null and mat.resource_name == "coat":
			mi.material_override = coat_mat
		var holder: Node3D = root
		if String(mi.name).begins_with("neck"):
			holder = neck
		elif String(mi.name).begins_with("tail"):
			holder = tail
		holder.add_child(mi)
		mi.transform = holder.transform.affine_inverse() * xf if holder != root else xf
	model.free()
	return { root = root, neck = neck, tail = tail, rng = rng, kind = kind }


## A steppe horse (Sculta model): about 1.5 m at the withers; some saddled.
func add_horse(parent: Node3D, at: Vector3, yaw: float, seed_value: int) -> Dictionary:
	var coat: Color = HORSE_COATS[seed_value % HORSE_COATS.size()]
	var a := _add_animal(parent, "horse", at, yaw, coat, Vector3(0.62, 1.32, 0), Vector3(-0.92, 1.3, 0), 0, seed_value)
	var root: Node3D = a.root
	if seed_value % 3 == 0:   # saddled: a red felt cloth, a wooden saddle with high bows, stirrups
		Props.box(root, Vector3(0.05, 1.54, 0), Vector3(0.62, 0.04, 0.6), Color(0.55, 0.14, 0.11), Vector3(0, 0, -3))
		Props.box(root, Vector3(0.05, 1.6, 0), Vector3(0.45, 0.08, 0.32), WOOD)
		for x in [-0.2, 0.28]:
			Props.box(root, Vector3(x, 1.67, 0), Vector3(0.06, 0.16, 0.3), WOOD_DARK)
		for sd in [-1.0, 1.0]:
			Props.box(root, Vector3(0.05, 1.27, 0.3 * sd), Vector3(0.015, 0.5, 0.015), Color(0.28, 0.18, 0.1))
			Props.box(root, Vector3(0.05, 1.01, 0.31 * sd), Vector3(0.1, 0.025, 0.07), IRON)
	return _herd_entry(root, a.neck, a.tail, a.rng, 0)


## A steppe cow (Sculta model): deep body, short legs, curved horns, white patches, a tufted tail.
func add_cow(parent: Node3D, at: Vector3, yaw: float, seed_value: int) -> Dictionary:
	var coat: Color = COW_COATS[seed_value % COW_COATS.size()]
	var a := _add_animal(parent, "cow", at, yaw, coat, Vector3(0.65, 1.08, 0), Vector3(-0.84, 1.22, 0), 1, seed_value)
	return _herd_entry(a.root, a.neck, a.tail, a.rng, 1)


## Each animal is merged into three meshes (body, neck with head, tail) so a herd costs a few
## draws, yet the neck and tail still move.
func _herd_entry(root: Node3D, neck: Node3D, tail: Node3D, rng: RandomNumberGenerator, kind: int) -> Dictionary:
	Props.merge(root)
	Props.merge(neck)
	Props.merge(tail)
	return { root = root, neck = neck, tail = tail, phase = rng.randf() * TAU, kind = kind, rest = neck.rotation.z }
