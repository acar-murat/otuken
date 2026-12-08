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
