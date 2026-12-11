class_name Showcase
extends RefCounted
## The home-screen hero stand, the "Kurgan Dais", after the Göktürk memorial enclosures (Khoshoo
## Tsaidam): a two-step octagonal stone platform, a band of Orkhon runes glowing turquoise round
## the top step, felt-red top with an ochre border, and leaning balbal stones in an arc behind.
## The runes are real Old Turkic words (Noto Sans Old Turkic, OFL): 𐱅𐰭𐰼𐰃 Tengri and 𐰇𐱅𐰜𐰤 Ötüken.
## Also: a small ambient effect per hero (Erlik's smoke, Umay's gold motes...).

const RUNES := "𐱅𐰭𐰼𐰃 ⁚ 𐰇𐱅𐰜𐰤"
const STONE := Color(0.55, 0.53, 0.5)
const FELT := Color(0.5, 0.12, 0.09)
const OCHRE := Color(0.78, 0.56, 0.22)
const TURQ := Color(0.3, 0.95, 0.88)


static func _stone_mat(tint: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = load("res://assets/textures/rock_col.jpg")
	m.uv1_triplanar = true
	m.uv1_scale = Vector3.ONE * 1.4
	m.albedo_color = tint
	m.roughness = 0.92
	return m


static func _octagon(parent: Node3D, r: float, h: float, y: float, mat: Material) -> MeshInstance3D:
	var cm := CylinderMesh.new()
	cm.top_radius = r
	cm.bottom_radius = r
	cm.height = h
	cm.radial_segments = 8
	cm.rings = 1
	var mi := MeshInstance3D.new()
	mi.mesh = cm
	mi.material_override = mat
	mi.position.y = y
	parent.add_child(mi)
	return mi


static func build_dais(root: Node3D) -> void:
	var stone := _stone_mat(STONE)
	_octagon(root, 1.9, 0.3, -0.36, _stone_mat(STONE.darkened(0.25)))
	var top := 1.45
	_octagon(root, top, 0.3, -0.1, stone)
	_octagon(root, 1.43, 0.014, 0.057, Props.material(OCHRE))
	_octagon(root, 1.2, 0.014, 0.066, Props.material(FELT))
	# the rune band: lying on the ochre border, one word pair along every edge, letters upright
	# for someone standing outside the stand (Orkhon script runs right to left)
	var font: Font = load("res://assets/fonts/NotoSansOldTurkic-Regular.ttf")
	var mid := 1.315 * cos(PI / 8.0)
	for i in 8:
		var phi := (i + 0.5) * TAU / 8.0
		var n := Vector3(sin(phi), 0.0, cos(phi))
		var l := Label3D.new()
		l.font = font
		l.text = RUNES
		l.font_size = 48
		l.pixel_size = 0.0019
		l.modulate = TURQ
		l.outline_size = 0
		l.shaded = false
		l.double_sided = false
		var x := (-n).cross(Vector3.UP)
		l.transform = Transform3D(Basis(x, -n, Vector3.UP), n * mid + Vector3(0, 0.066, 0))
		root.add_child(l)
	# balbal stones: an arc behind the hero, leaning a little, each a different height
	var balbal := _stone_mat(Color(0.78, 0.76, 0.72))
	var rng := RandomNumberGenerator.new()
	rng.seed = 552   # the Göktürk khaganate's founding year
	for i in 7:
		var phi := deg_to_rad(118.0 + i * 20.7)
		var h := rng.randf_range(0.75, 1.15)
		var b := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(rng.randf_range(0.24, 0.32), h, 0.2)
		b.mesh = bm
		b.material_override = balbal
		b.position = Vector3(sin(phi), 0.0, cos(phi)) * 2.25 + Vector3(0, -0.5 + h * 0.5, 0)
		b.rotation = Vector3(deg_to_rad(rng.randf_range(-6.0, 6.0)), phi, deg_to_rad(rng.randf_range(-5.0, 5.0)))
		root.add_child(b)


## A light ambient effect around the hero on the stand, from their story. Returns null for none.
static func ambience(key: String) -> CPUParticles3D:
	var p := CPUParticles3D.new()
	var mesh := QuadMesh.new()
	mesh.size = Vector2(0.05, 0.05)
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	mat.vertex_color_use_as_albedo = true
	mesh.material = mat
	p.mesh = mesh
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = 0.8
	p.gravity = Vector3.ZERO
	p.position.y = 0.9
	var ramp := Gradient.new()
	match key:
		"erlik":   # black smoke from the underworld, curling up from his feet
			p.amount = 18
			p.lifetime = 3.0
			p.position.y = 0.15
			p.emission_sphere_radius = 0.55
			p.direction = Vector3.UP
			p.initial_velocity_min = 0.15
			p.initial_velocity_max = 0.35
			p.scale_amount_min = 4.0
			p.scale_amount_max = 8.0
			ramp.colors = PackedColorArray([Color(0.05, 0.04, 0.06, 0.0), Color(0.05, 0.04, 0.06, 0.45), Color(0.1, 0.08, 0.12, 0.0)])
		"umay":    # gold motes, the mother goddess's blessing
			p.amount = 16
			p.lifetime = 3.5
			p.direction = Vector3.UP
			p.initial_velocity_min = 0.05
			p.initial_velocity_max = 0.15
			ramp.colors = PackedColorArray([Color(1.0, 0.85, 0.4, 0.0), Color(1.0, 0.85, 0.4, 0.9), Color(1.0, 0.9, 0.5, 0.0)])
		"albasti": # red embers
			p.amount = 12
			p.lifetime = 2.5
			p.direction = Vector3.UP
			p.initial_velocity_min = 0.1
			p.initial_velocity_max = 0.3
			ramp.colors = PackedColorArray([Color(1.0, 0.25, 0.15, 0.0), Color(1.0, 0.3, 0.2, 0.85), Color(0.6, 0.1, 0.1, 0.0)])
		"asena":   # snow on the wind of the steppe
			p.amount = 20
			p.lifetime = 3.0
			p.position.y = 1.6
			p.direction = Vector3(1, -0.6, 0)
			p.spread = 20.0
			p.initial_velocity_min = 0.3
			p.initial_velocity_max = 0.6
			ramp.colors = PackedColorArray([Color(1, 1, 1, 0.0), Color(0.95, 0.97, 1.0, 0.8), Color(1, 1, 1, 0.0)])
		"tepegoz": # dust shaken loose round the giant's feet
			p.amount = 10
			p.lifetime = 2.5
			p.position.y = 0.1
			p.direction = Vector3.UP
			p.initial_velocity_min = 0.05
			p.initial_velocity_max = 0.2
			p.scale_amount_min = 3.0
			p.scale_amount_max = 6.0
			ramp.colors = PackedColorArray([Color(0.55, 0.45, 0.32, 0.0), Color(0.55, 0.45, 0.32, 0.35), Color(0.55, 0.45, 0.32, 0.0)])
		"sulmus":  # violet wisps that never settle
			p.amount = 10
			p.lifetime = 2.0
			p.direction = Vector3(0, 1, 0)
			p.spread = 180.0
			p.initial_velocity_min = 0.1
			p.initial_velocity_max = 0.3
			ramp.colors = PackedColorArray([Color(0.6, 0.3, 1.0, 0.0), Color(0.65, 0.35, 1.0, 0.7), Color(0.6, 0.3, 1.0, 0.0)])
		_:
			return null
	p.color_ramp = ramp
	return p
