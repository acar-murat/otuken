extends Node3D
## The steppe beyond the field and Ötüken mountain, made with Terrain3D. Scenery only: the field
## itself is the destructible voxel ground. Only loaded when the Terrain3D extension is present.

const SIZE := 512           ## metres covered by the heightmap
const SPACING := 4.0        ## metres between terrain vertices: it is distant scenery, so keep it coarse
const FIELD_PAD := 6.0      ## Terrain3D stays this far outside the field, under its banks

var terrain: Terrain3D


func setup() -> void:
	var grass := Gradient.new()
	grass.set_color(0, Color.from_hsv(80.0 / 360.0, 0.38, 0.30))
	grass.set_color(1, Color.from_hsv(95.0 / 360.0, 0.40, 0.40))
	var grass_ta := await _texture_asset("Steppe", grass, 256)
	grass_ta.uv_scale = 0.05
	var rock := Gradient.new()
	rock.set_color(0, Color.from_hsv(30.0 / 360.0, 0.25, 0.30))
	rock.set_color(1, Color.from_hsv(35.0 / 360.0, 0.20, 0.45))
	var rock_ta := await _texture_asset("Rock", rock, 256)
	rock_ta.uv_scale = 0.04

	terrain = Terrain3D.new()
	terrain.name = "SteppeTerrain"
	terrain.free_editor_textures = false   # our textures are generated at runtime, never saved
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
	terrain.material.set_shader_param("auto_slope", 8)
	terrain.material.set_shader_param("blend_sharpness", 0.9)
	terrain.assets.set_texture_asset(0, grass_ta)
	terrain.assets.set_texture_asset(1, rock_ta)

	var n := int(SIZE / SPACING)   # one heightmap pixel per vertex
	var img := Image.create_empty(n, n, false, Image.FORMAT_RF)
	var noise := FastNoiseLite.new()
	noise.seed = 11
	noise.frequency = 0.012
	noise.fractal_octaves = 4
	for py in n:
		for px in n:
			var x := (px - n * 0.5) * SPACING
			var z := (py - n * 0.5) * SPACING
			img.set_pixel(px, py, Color(_height(x, z, noise), 0.0, 0.0, 1.0))
	terrain.region_size = Terrain3D.SIZE_256
	terrain.data.import_images([img, null, null], Vector3(-n * 0.5, 0.0, -n * 0.5), 0.0, 1.0)


func _height(x: float, z: float, noise: FastNoiseLite) -> float:
	# Inside the field (plus a margin) the terrain sinks out of sight below the voxel ground.
	var e := maxf(absf(x) - Steppe.HX - FIELD_PAD, absf(z) - Steppe.HZ - FIELD_PAD)
	if e < 0.0:
		return -12.0
	var rise := smoothstep(0.0, 40.0, e)
	var h := 4.0 + 6.0 * rise + noise.get_noise_2d(x, z) * 9.0 * (0.4 + rise)
	# Ötüken, the sacred mountain, to the north.
	var dm := Vector2(x, z - -170.0).length()
	h += 70.0 * exp(-dm * dm / (2.0 * 55.0 * 55.0))
	return h * smoothstep(0.0, 6.0, e) + -12.0 * (1.0 - smoothstep(0.0, 6.0, e))


func _texture_asset(asset_name: String, gradient: Gradient, size: int) -> Terrain3DTextureAsset:
	var fnl := FastNoiseLite.new()
	fnl.frequency = 0.01
	var alb_tex := NoiseTexture2D.new()
	alb_tex.width = size
	alb_tex.height = size
	alb_tex.seamless = true
	alb_tex.noise = fnl
	alb_tex.color_ramp = gradient
	await alb_tex.changed
	var alb := alb_tex.get_image()
	alb.convert(Image.FORMAT_RGBA8)
	for x in alb.get_width():
		for y in alb.get_height():
			var c := alb.get_pixel(x, y)
			c.a = c.v
			alb.set_pixel(x, y, c)
	alb.generate_mipmaps()
	var nrm_tex := NoiseTexture2D.new()
	nrm_tex.width = size
	nrm_tex.height = size
	nrm_tex.as_normal_map = true
	nrm_tex.seamless = true
	nrm_tex.noise = fnl
	await nrm_tex.changed
	var nrm := nrm_tex.get_image()
	nrm.convert(Image.FORMAT_RGBA8)
	for x in nrm.get_width():
		for y in nrm.get_height():
			var c := nrm.get_pixel(x, y)
			c.a = 0.85
			nrm.set_pixel(x, y, c)
	nrm.generate_mipmaps()
	var ta := Terrain3DTextureAsset.new()
	ta.name = asset_name
	ta.albedo_texture = ImageTexture.create_from_image(alb)
	ta.normal_texture = ImageTexture.create_from_image(nrm)
	return ta
