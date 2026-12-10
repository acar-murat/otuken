extends Node3D
## Destructible ground made with Voxel Tools: a smooth (Transvoxel) voxel terrain with collisions,
## carved by VoxelTool spheres. Only loaded when the Voxel Tools extension is present.

var terrain: VoxelTerrain
var _tool: VoxelTool


func setup(material: Material) -> void:
	terrain = VoxelTerrain.new()
	terrain.name = "VoxelGround"
	terrain.generator = load("res://scripts/ground/steppe_generator.gd").new()
	terrain.mesher = VoxelMesherTransvoxel.new()
	# Voxel units are metres. Bounds cover the field plus its banks, aligned to 16-voxel blocks.
	terrain.bounds = AABB(Vector3(-80, -32, -64), Vector3(160, 64, 128))
	terrain.max_view_distance = 160
	terrain.generate_collisions = true
	terrain.collision_layer = 1
	terrain.collision_mask = 0
	terrain.material_override = material
	add_child(terrain)
	var viewer := VoxelViewer.new()
	viewer.name = "FieldViewer"
	viewer.view_distance = 160
	viewer.requires_collisions = true
	viewer.requires_visuals = true
	add_child(viewer)
	_tool = terrain.get_voxel_tool()
	_tool.channel = VoxelBuffer.CHANNEL_SDF


## True once the ground around p has been meshed (and so has collision).
func is_ready_at(p: Vector3) -> bool:
	return terrain.is_area_meshed(AABB(p - Vector3(4, 4, 4), Vector3(8, 8, 8)))


func dig(sphere: Vector4) -> void:
	_tool.mode = VoxelTool.MODE_REMOVE
	_tool.do_sphere(Vector3(sphere.x, sphere.y, sphere.z), sphere.w)
