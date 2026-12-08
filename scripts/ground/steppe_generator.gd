extends VoxelGeneratorScript
## Fills voxel blocks from Steppe.base_height as a signed distance field (negative = ground).
## Runs on Voxel Tools worker threads.


func _get_used_channels_mask() -> int:
	return 1 << VoxelBuffer.CHANNEL_SDF


func _generate_block(out_buffer: VoxelBuffer, origin: Vector3i, lod: int) -> void:
	var size := out_buffer.get_size()
	var step := 1 << lod
	var heights := PackedFloat32Array()
	heights.resize(size.x * size.z)
	var hmin := INF
	var hmax := -INF
	for z in size.z:
		for x in size.x:
			var h := Steppe.base_height(origin.x + x * step, origin.z + z * step)
			heights[z * size.x + x] = h
			hmin = minf(hmin, h)
			hmax = maxf(hmax, h)
	var y_lo := float(origin.y)
	var y_hi := float(origin.y + (size.y - 1) * step)
	if y_lo > hmax + 2.0:
		out_buffer.fill_f(2.0, VoxelBuffer.CHANNEL_SDF)   # all air
		return
	if y_hi < hmin - 2.0:
		out_buffer.fill_f(-2.0, VoxelBuffer.CHANNEL_SDF)  # all ground
		return
	for z in size.z:
		for x in size.x:
			var h := heights[z * size.x + x]
			for y in size.y:
				out_buffer.set_voxel_f((origin.y + y * step) - h, x, y, z, VoxelBuffer.CHANNEL_SDF)
