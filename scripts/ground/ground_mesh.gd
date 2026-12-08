extends Node3D
## Fallback ground used where Voxel Tools isn't available (for example the iOS Simulator):
## a heightfield mesh with matching trimesh collision, rebuilt from Steppe.height after each crater.

const STEP := 0.5
const X0 := -Steppe.HX - 6.0
const X1 := Steppe.HX + 6.0
const Z0 := -Steppe.HZ - 6.0
const Z1 := Steppe.HZ + 6.0

var _mesh_instance: MeshInstance3D
var _shape: CollisionShape3D
var _material: Material


func setup(material: Material) -> void:
	_material = material
	_mesh_instance = MeshInstance3D.new()
	_mesh_instance.name = "GroundMesh"
	add_child(_mesh_instance)
	var body := StaticBody3D.new()
	body.collision_layer = 1
	body.collision_mask = 0
	_shape = CollisionShape3D.new()
	body.add_child(_shape)
	add_child(body)
	_rebuild()


func is_ready_at(_p: Vector3) -> bool:
	return true


func dig(_sphere: Vector4) -> void:
	_rebuild()  # Steppe.craters already holds the new crater


func _rebuild() -> void:
	var nx := int((X1 - X0) / STEP) + 1
	var nz := int((Z1 - Z0) / STEP) + 1
	var verts := PackedVector3Array()
	verts.resize(nx * nz)
	for iz in nz:
		for ix in nx:
			var x := X0 + ix * STEP
			var z := Z0 + iz * STEP
			verts[iz * nx + ix] = Vector3(x, Steppe.height(x, z), z)
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var faces := PackedVector3Array()
	for iz in nz - 1:
		for ix in nx - 1:
			var a := verts[iz * nx + ix]
			var b := verts[iz * nx + ix + 1]
			var c := verts[(iz + 1) * nx + ix]
			var d := verts[(iz + 1) * nx + ix + 1]
			for v in [a, c, b, b, c, d]:
				st.add_vertex(v)
				faces.append(v)
	st.generate_normals()
	var mesh := st.commit()
	mesh.surface_set_material(0, _material)
	_mesh_instance.mesh = mesh
	var shape := ConcavePolygonShape3D.new()
	shape.set_faces(faces)
	_shape.shape = shape
