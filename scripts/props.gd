class_name Props
extends RefCounted
## Primitive-built props with shared meshes and one cached material per colour.

static var _mats := {}
static var _box: BoxMesh
static var _sphere: SphereMesh
static var _cyl: CylinderMesh
static var _capsule: CapsuleMesh


static func material(c: Color) -> StandardMaterial3D:
	var key := c.to_html()
	if _mats.has(key):
		return _mats[key]
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.roughness = 0.85
	if c.a < 1.0:
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_mats[key] = m
	return m


static func _meshes() -> void:
	if _box != null:
		return
	_box = BoxMesh.new()
	_sphere = SphereMesh.new()
	_sphere.radius = 0.5
	_sphere.height = 1.0
	_sphere.radial_segments = 16
	_sphere.rings = 8
	_cyl = CylinderMesh.new()
	_cyl.top_radius = 0.5
	_cyl.bottom_radius = 0.5
	_cyl.height = 1.0
	_cyl.radial_segments = 14
	_capsule = CapsuleMesh.new()
	_capsule.radius = 0.5
	_capsule.height = 2.0
	_capsule.radial_segments = 14
	_capsule.rings = 4


static func _add(parent: Node, mesh: Mesh, pos: Vector3, scale: Vector3, c: Color, rot_deg: Vector3, shadows: bool) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = material(c)
	mi.position = pos
	mi.rotation_degrees = rot_deg
	mi.scale = scale
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if shadows else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi)
	return mi


static func box(parent: Node, pos: Vector3, size: Vector3, c: Color, rot_deg := Vector3.ZERO, shadows := true) -> MeshInstance3D:
	_meshes()
	return _add(parent, _box, pos, size, c, rot_deg, shadows)


static func sphere(parent: Node, pos: Vector3, size: Vector3, c: Color, rot_deg := Vector3.ZERO, shadows := true) -> MeshInstance3D:
	_meshes()
	return _add(parent, _sphere, pos, size, c, rot_deg, shadows)


static func cylinder(parent: Node, pos: Vector3, radius: float, height: float, c: Color, rot_deg := Vector3.ZERO, shadows := true) -> MeshInstance3D:
	_meshes()
	return _add(parent, _cyl, pos, Vector3(radius * 2.0, height, radius * 2.0), c, rot_deg, shadows)


static func capsule(parent: Node, pos: Vector3, radius: float, height: float, c: Color, rot_deg := Vector3.ZERO, shadows := true) -> MeshInstance3D:
	_meshes()
	return _add(parent, _capsule, pos, Vector3(radius * 2.0, height * 0.5, radius * 2.0), c, rot_deg, shadows)


## Merges the static meshes under `root` into one mesh per kind of material, so a wall of forty
## stones is one draw call (and one shadow) instead of forty. Each part keeps its own colour as
## vertex colour. Only opaque StandardMaterial3D parts without glow are merged; anything else
## (shaders, transparent or glowing parts, skinned meshes) is left as it was. Nothing under
## `root` may move afterwards. Returns how many parts were merged.
static func merge(root: Node3D) -> int:
	var groups := {}   # key -> { mat, shadow, pos, nrm, uv, col, idx }
	var used: Array[MeshInstance3D] = []
	_gather(root, root, Transform3D.IDENTITY, groups, used)
	if used.size() < 2:
		return 0
	for key: String in groups:
		var g: Dictionary = groups[key]
		var arrays := []
		arrays.resize(Mesh.ARRAY_MAX)
		arrays[Mesh.ARRAY_VERTEX] = g.pos
		arrays[Mesh.ARRAY_NORMAL] = g.nrm
		arrays[Mesh.ARRAY_TEX_UV] = g.uv
		arrays[Mesh.ARRAY_COLOR] = g.col
		arrays[Mesh.ARRAY_INDEX] = g.idx
		var mesh := ArrayMesh.new()
		mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
		var mi := MeshInstance3D.new()
		mi.name = "Merged"
		mi.mesh = mesh
		mi.material_override = g.mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if g.shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		root.add_child(mi)
	for mi in used:
		mi.get_parent().remove_child(mi)
		mi.free()
	return used.size()


static func _gather(root: Node3D, node: Node, xf: Transform3D, groups: Dictionary, used: Array[MeshInstance3D]) -> void:
	for c in node.get_children():
		if not c is Node3D or (c as Node3D).name == "Merged":
			continue
		var cxf := xf * (c as Node3D).transform
		if c is MeshInstance3D and _mergeable(c):
			_take(c, cxf, groups)
			used.append(c)
		elif c.get_class() in ["Node3D", "StaticBody3D", "MeshInstance3D"]:
			_gather(root, c, cxf, groups, used)


static func _mat_of(mi: MeshInstance3D, s: int) -> Material:
	if mi.material_override != null:
		return mi.material_override
	if mi.get_surface_override_material(s) != null:
		return mi.get_surface_override_material(s)
	return mi.mesh.surface_get_material(s)


static func _mergeable(mi: MeshInstance3D) -> bool:
	if mi.mesh == null or mi.skin != null or mi.get_child_count() > 0 or not mi.visible:
		return false
	for s in mi.mesh.get_surface_count():
		if mi.mesh is ArrayMesh and (mi.mesh as ArrayMesh).surface_get_primitive_type(s) != Mesh.PRIMITIVE_TRIANGLES:
			return false
		var m := _mat_of(mi, s) as StandardMaterial3D
		if m == null or m.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or m.emission_enabled \
				or m.billboard_mode != BaseMaterial3D.BILLBOARD_DISABLED or m.vertex_color_use_as_albedo or m.normal_enabled:
			return false
	return true


static func _take(mi: MeshInstance3D, xf: Transform3D, groups: Dictionary) -> void:
	var shadow := mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var nb := xf.basis.inverse().transposed()
	for s in mi.mesh.get_surface_count():
		var m := _mat_of(mi, s) as StandardMaterial3D
		var tex := m.albedo_texture.resource_path if m.albedo_texture != null else ""
		var key := "%s|%s|%s|%.2f|%.2f|%d|%s" % [tex, m.uv1_triplanar, m.uv1_scale, m.roughness, m.metallic, m.shading_mode, shadow]
		if not groups.has(key):
			var gm := m.duplicate() as StandardMaterial3D
			gm.albedo_color = Color.WHITE
			gm.vertex_color_use_as_albedo = true
			gm.vertex_color_is_srgb = true
			groups[key] = { mat = gm, shadow = shadow, pos = PackedVector3Array(), nrm = PackedVector3Array(),
				uv = PackedVector2Array(), col = PackedColorArray(), idx = PackedInt32Array() }
		var g: Dictionary = groups[key]
		var a := mi.mesh.surface_get_arrays(s)
		var verts: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var nrms: PackedVector3Array = a[Mesh.ARRAY_NORMAL] if a[Mesh.ARRAY_NORMAL] != null else PackedVector3Array()
		var uvs: PackedVector2Array = a[Mesh.ARRAY_TEX_UV] if a[Mesh.ARRAY_TEX_UV] != null else PackedVector2Array()
		var base: int = g.pos.size()
		var col := m.albedo_color
		for i in verts.size():
			g.pos.append(xf * verts[i])
			g.nrm.append((nb * nrms[i]).normalized() if i < nrms.size() else Vector3.UP)
			g.uv.append(uvs[i] if i < uvs.size() else Vector2.ZERO)
			g.col.append(col)
		if a[Mesh.ARRAY_INDEX] != null and (a[Mesh.ARRAY_INDEX] as PackedInt32Array).size() > 0:
			for ix: int in a[Mesh.ARRAY_INDEX]:
				g.idx.append(base + ix)
		else:
			for i in verts.size():
				g.idx.append(base + i)


## Only the `keep` largest meshes under `root` cast shadows; small parts (buckles, tassels, straps)
## do not. Each shadow-casting part is drawn again per shadow split, so this saves many draws.
static func trim_shadows(root: Node, keep: int) -> void:
	var parts: Array = []
	for mi: MeshInstance3D in root.find_children("*", "MeshInstance3D", true, false):
		if mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF and mi.mesh != null:
			var s := mi.mesh.get_aabb().size * mi.global_transform.basis.get_scale() if mi.is_inside_tree() else mi.mesh.get_aabb().size
			parts.append([s.x * s.y * s.z, mi])
	parts.sort_custom(func(a: Array, b: Array) -> bool: return a[0] > b[0])
	for i in range(keep, parts.size()):
		(parts[i][1] as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
