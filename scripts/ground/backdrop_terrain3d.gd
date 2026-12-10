extends Node3D
## The steppe beyond the field and Ötüken mountain, made with Terrain3D. Scenery only: the field
## itself is the destructible voxel ground. Only loaded when the Terrain3D extension is present.
## Textures: grass and rock photo scans (assets/textures/terrain, packed by
## tools/textures/pack_terrain.py); snow lies on Ötüken's summit, painted by height.

const SIZE := 512           ## metres covered by the heightmap
const SPACING := 4.0        ## metres between terrain vertices: it is distant scenery, so keep it coarse
const FIELD_PAD := 6.0      ## Terrain3D stays this far outside the field, under its banks
const PEAK := Vector2(-20.0, -175.0)   ## Ötüken, to the north
const SNOW_LINE := 62.0

const TEX := "res://assets/textures/terrain/%s.png"

var terrain: Terrain3D


func setup() -> void:
	terrain = Terrain3D.new()
	terrain.name = "SteppeTerrain"
	terrain.free_editor_textures = false   # textures are assembled at runtime, never saved
	# Scenery only, tuned for phones: coarse mesh, few LOD rings, no shadows, no collision.
	terrain.vertex_spacing = SPACING
	terrain.mesh_lods = 4
	terrain.mesh_size = 32
	terrain.tessellation_level = 0
	terrain.cast_shadows = RenderingServer.SHADOW_CASTING_SETTING_OFF
	terrain.collision_mode = 0
	add_child(terrain, true)
	var cam := get_viewport().get_camera_3d()
	if cam != null:
		terrain.set_camera(cam)
	terrain.material.world_background = Terrain3DMaterial.NONE
	terrain.material.auto_shader_enabled = true
	terrain.material.set_shader_param("auto_slope", 4.0)
	terrain.material.set_shader_param("auto_height_reduction", 0.1)
	terrain.material.set_shader_param("auto_base_texture", 0)
	terrain.material.set_shader_param("auto_overlay_texture", 1)
	terrain.material.set_shader_param("blend_sharpness", 0.85)
	terrain.assets.set_texture_asset(0, _asset("Steppe", "grass", 0.12))
	terrain.assets.set_texture_asset(1, _asset("Rock", "rock", 0.06))
	terrain.assets.set_texture_asset(2, _asset("Snow", "snow", 0.06))

	var n := int(SIZE / SPACING)   # one map pixel per vertex
	var hmap := Image.create_empty(n, n, false, Image.FORMAT_RF)
	var control := Image.create_empty(n, n, false, Image.FORMAT_RF)
	var color := Image.create_empty(n, n, false, Image.FORMAT_RGBA8)
	var noise := FastNoiseLite.new()
	noise.seed = 11
	noise.frequency = 0.012
	noise.fractal_octaves = 4
	var ridge := FastNoiseLite.new()
	ridge.seed = 5
	ridge.frequency = 0.02
	ridge.fractal_type = FastNoiseLite.FRACTAL_RIDGED
	ridge.fractal_octaves = 4
	var tint := FastNoiseLite.new()
	tint.seed = 3
	tint.frequency = 0.008
	var auto := Terrain3DUtil.as_float(Terrain3DUtil.enc_auto(true))
	for py in n:
		for px in n:
			var x := (px - n * 0.5) * SPACING
			var z := (py - n * 0.5) * SPACING
			var h := _height(x, z, noise, ridge)
			hmap.set_pixel(px, py, Color(h, 0.0, 0.0, 1.0))
			# Snow above the snow line on the mountain (rock under it, snow over it).
			var snow := smoothstep(SNOW_LINE - 8.0, SNOW_LINE + 10.0, h + noise.get_noise_2d(x * 3.0, z * 3.0) * 6.0)
			if snow > 0.02:
				var bits := Terrain3DUtil.enc_base(1) | Terrain3DUtil.enc_overlay(2) | Terrain3DUtil.enc_blend(int(snow * 255.0))
				control.set_pixel(px, py, Color(Terrain3DUtil.as_float(bits), 0.0, 0.0, 1.0))
			else:
				control.set_pixel(px, py, Color(auto, 0.0, 0.0, 1.0))
			# The distant steppe dries to gold in broad sweeps, like the field.
			var t := 0.5 + 0.5 * tint.get_noise_2d(x, z)
			var c := Color(0.86, 0.9, 0.72).lerp(Color(1.0, 0.94, 0.74), t) * 0.8
			color.set_pixel(px, py, Color.WHITE.lerp(c, 1.0 - snow))
	terrain.region_size = Terrain3D.SIZE_256
	# The position is in world metres: the images cover SIZE x SIZE metres centred on the field.
	terrain.data.import_images([hmap, control, color], Vector3(-SIZE * 0.5, 0.0, -SIZE * 0.5), 0.0, 1.0)


func _height(x: float, z: float, noise: FastNoiseLite, ridge: FastNoiseLite) -> float:
	# Inside the field (plus a margin) the terrain sinks out of sight below the voxel ground.
	var e := maxf(absf(x) - Steppe.HX - FIELD_PAD, absf(z) - Steppe.HZ - FIELD_PAD)
	if e < 0.0:
		return -12.0
	var rise := smoothstep(0.0, 40.0, e)
	var h := 4.0 + 6.0 * rise + noise.get_noise_2d(x, z) * 9.0 * (0.4 + rise)
	# Ötüken, the sacred mountain: a broad massif with a rugged, ridged summit, and its range
	# running east and west along the northern horizon.
	var dm := Vector2(x, z).distance_to(PEAK)
	var mass := exp(-dm * dm / (2.0 * 62.0 * 62.0))
	h += 105.0 * mass + (0.5 + 0.5 * ridge.get_noise_2d(x, z)) * 38.0 * mass
	var north := smoothstep(-110.0, -200.0, z)
	h += north * (30.0 + 25.0 * (0.5 + 0.5 * ridge.get_noise_2d(x * 0.7, z * 0.7)))
	return h * smoothstep(0.0, 6.0, e) + -12.0 * (1.0 - smoothstep(0.0, 6.0, e))


func _asset(asset_name: String, key: String, uv_scale: float) -> Terrain3DTextureAsset:
	var ta := Terrain3DTextureAsset.new()
	ta.name = asset_name
	ta.albedo_texture = _image_texture(TEX % (key + "_alb"))
	ta.normal_texture = _image_texture(TEX % (key + "_nrm"))
	ta.uv_scale = uv_scale
	ta.detiling_rotation = 0.3
	ta.detiling_shift = 0.3
	return ta


## Terrain3D builds texture arrays from the images, so hand it plain RGBA images with mipmaps.
func _image_texture(path: String) -> ImageTexture:
	var img := (load(path) as Texture2D).get_image()
	if img.is_compressed():
		img.decompress()
	img.convert(Image.FORMAT_RGBA8)
	if not img.has_mipmaps():
		img.generate_mipmaps()
	return ImageTexture.create_from_image(img)
