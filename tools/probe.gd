extends SceneTree
# Prints which extensions loaded and the API names this game relies on. Run with:
#   godot --headless --path . --script res://tools/probe.gd

func _init() -> void:
	print("engine: ", Engine.get_version_info().string, "  physics: ", ProjectSettings.get_setting("physics/3d/physics_engine"))
	for c in ["VoxelTerrain", "VoxelLodTerrain", "VoxelGeneratorScript", "VoxelMesherTransvoxel", "VoxelViewer", "VoxelTool", "VoxelBuffer",
			"Terrain3D", "Terrain3DTextureAsset", "Terrain3DMaterial", "EffekseerEmitter3D", "EffekseerEffect", "EffekseerSystem"]:
		print("class ", c, ": ", ClassDB.class_exists(c))
	if ClassDB.class_exists("VoxelTerrain"):
		var names := []
		for p in ClassDB.class_get_property_list("VoxelTerrain", true):
			names.append(p.name)
		print("VoxelTerrain props: ", names)
		print("VoxelTerrain methods: ", ClassDB.class_get_method_list("VoxelTerrain", true).map(func(m): return m.name))
		print("VoxelTool methods: ", ClassDB.class_get_method_list("VoxelTool", true).map(func(m): return m.name))
		print("VoxelTool consts: ", ClassDB.class_get_integer_constant_list("VoxelTool", true))
		print("VoxelBuffer CHANNEL_SDF=", ClassDB.class_get_integer_constant("VoxelBuffer", "CHANNEL_SDF"))
		print("VoxelGeneratorScript methods: ", ClassDB.class_get_method_list("VoxelGeneratorScript", true).map(func(m): return m.name))
		print("VoxelBuffer methods: ", ClassDB.class_get_method_list("VoxelBuffer", true).map(func(m): return m.name))
		print("VoxelViewer props: ", ClassDB.class_get_property_list("VoxelViewer", true).map(func(p): return p.name))
	if ClassDB.class_exists("EffekseerEmitter3D"):
		print("EffekseerEmitter3D props: ", ClassDB.class_get_property_list("EffekseerEmitter3D", true).map(func(p): return p.name))
		print("EffekseerEmitter3D methods: ", ClassDB.class_get_method_list("EffekseerEmitter3D", true).map(func(m): return m.name))
	quit()
