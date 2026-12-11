class_name Showcase
extends RefCounted
## The home-screen hero stand, the "Sun Dais" (textures drawn by tools/podium_textures.py).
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


static func _tex_mat(path: String, emit := 0.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = load(path)
	m.roughness = 0.75
	if emit > 0.0:   # the turquoise and gold catch the light a little on their own, at dusk too
		m.emission_enabled = true
		m.emission_texture = m.albedo_texture
		m.emission_energy_multiplier = emit
	return m


static func _box(parent: Node3D, size: Vector3, pos: Vector3, mat: Material, rot_y := 0.0) -> MeshInstance3D:
	var bm := BoxMesh.new()
	bm.size = size
	var mi := MeshInstance3D.new()
	mi.mesh = bm
	mi.material_override = mat
	mi.position = pos
	mi.rotation.y = rot_y
	parent.add_child(mi)
	return mi


static func _round(parent: Node3D, r: float, h: float, top_y: float, mat: Material) -> MeshInstance3D:
	var mi := _octagon(parent, r, h, top_y - h * 0.5, mat)
	(mi.mesh as CylinderMesh).radial_segments = 48
	return mi


## The Sun Dais: a round stepped stone platform with a turquoise-and-gold sun inlaid in the top,
## rings of Orkhon runes, braziers with live fire on ornamented pillars, banners of the wolf and
## the Kut tree (tree of life), and a low stone wall behind. The hero stands on its centre (y 0.06).
static func build_dais(root: Node3D) -> void:
	var stone := _stone_mat(STONE)
	var stone_d := _stone_mat(STONE.darkened(0.2))
	_round(root, 2.55, 0.7, -0.18, stone_d)   # deep, so it never floats over uneven ground
	_round(root, 2.1, 0.12, -0.06, stone)
	_round(root, 1.7, 0.12, 0.06, stone)
	# the side of the top step: a turquoise band with a gold rhombus chain
	var band := CylinderMesh.new()
	band.top_radius = 1.705
	band.bottom_radius = 1.705
	band.height = 0.1
	band.radial_segments = 48
	band.rings = 1
	band.cap_top = false
	band.cap_bottom = false
	var bm := _tex_mat("res://assets/podium/band.png", 0.25)
	bm.uv1_scale = Vector3(4, 1, 1)
	var bi := MeshInstance3D.new()
	bi.mesh = band
	bi.material_override = bm
	bi.position.y = 0.005
	root.add_child(bi)
	# the inlaid top
	var top := PlaneMesh.new()
	top.size = Vector2(3.36, 3.36)
	var tm := _tex_mat("res://assets/podium/dais_top.png", 0.35)
	tm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	tm.roughness = 0.45
	var ti := MeshInstance3D.new()
	ti.mesh = top
	ti.material_override = tm
	ti.position.y = 0.062
	root.add_child(ti)
	# braziers on pillars, three a side, none straight in front of the hero
	var pmat := _tex_mat("res://assets/podium/pillar.png", 0.15)
	var gold := Props.material(Color(0.78, 0.6, 0.27))
	gold.metallic = 0.7
	gold.roughness = 0.35
	var bronze := Props.material(Color(0.42, 0.26, 0.14))
	bronze.metallic = 0.6
	bronze.roughness = 0.5
	for deg: float in [62.0, -62.0, 112.0, -112.0, 158.0, -158.0]:
		var a := deg_to_rad(deg)
		var at := Vector3(sin(a), 0.0, cos(a)) * 3.05
		var p := Node3D.new()
		p.position = at + Vector3(0, -0.3, 0)
		p.rotation.y = a
		root.add_child(p)
		_box(p, Vector3(0.56, 0.2, 0.56), Vector3(0, 0.1, 0), stone)
		_box(p, Vector3(0.4, 1.0, 0.4), Vector3(0, 0.7, 0), pmat)
		_box(p, Vector3(0.5, 0.08, 0.5), Vector3(0, 1.24, 0), gold)
		var bowl := CylinderMesh.new()
		bowl.top_radius = 0.34
		bowl.bottom_radius = 0.16
		bowl.height = 0.22
		bowl.radial_segments = 20
		var bw := MeshInstance3D.new()
		bw.mesh = bowl
		bw.material_override = bronze
		bw.position.y = 1.39
		p.add_child(bw)
		var fire := _fire()
		fire.position.y = 1.5
		p.add_child(fire)
		var light := FlameLight.new()
		light.position.y = 1.85
		p.add_child(light)
	# banners on spears, outside the braziers
	var sway := load("res://shaders/banner.gdshader") as Shader
	var pole := Props.material(Color(0.3, 0.2, 0.12))
	var i := 0
	for deg: float in [88.0, -88.0, 136.0, -136.0]:
		var a := deg_to_rad(deg)
		var b := Node3D.new()
		b.position = Vector3(sin(a), 0.0, cos(a)) * 3.75 + Vector3(0, -0.3, 0)
		b.rotation.y = a + PI   # cloth faces the middle
		root.add_child(b)
		var shaft := CylinderMesh.new()
		shaft.top_radius = 0.035
		shaft.bottom_radius = 0.045
		shaft.height = 3.2
		shaft.radial_segments = 8
		var s := MeshInstance3D.new()
		s.mesh = shaft
		s.material_override = pole
		s.position.y = 1.6
		b.add_child(s)
		var tip := CylinderMesh.new()
		tip.top_radius = 0.0
		tip.bottom_radius = 0.06
		tip.height = 0.28
		tip.radial_segments = 6
		var ti2 := MeshInstance3D.new()
		ti2.mesh = tip
		ti2.material_override = gold
		ti2.position.y = 3.34
		b.add_child(ti2)
		_box(b, Vector3(0.82, 0.04, 0.04), Vector3(0, 2.95, 0), gold)
		var q := QuadMesh.new()
		q.size = Vector2(0.72, 1.8)
		var sm := ShaderMaterial.new()
		sm.shader = sway
		sm.set_shader_parameter("tex", load("res://assets/podium/banner_%s.png" % ("wolf" if i % 2 == 0 else "tree")))
		sm.set_shader_parameter("phase", float(i) * 1.3)
		var cl := MeshInstance3D.new()
		cl.mesh = q
		cl.material_override = sm
		cl.position = Vector3(0, 2.03, 0.06)
		b.add_child(cl)
		i += 1
	# a low stone wall behind, with capstones
	var wall := _stone_mat(Color(0.62, 0.6, 0.56))
	for k in 13:
		var a := deg_to_rad(124.0 + k * 9.33)
		var at := Vector3(sin(a), 0.0, cos(a)) * 4.7
		_box(root, Vector3(0.82, 0.75, 0.34), at + Vector3(0, -0.05, 0), wall, a)
		_box(root, Vector3(0.88, 0.1, 0.42), at + Vector3(0, 0.36, 0), stone, a)


## Fire in a brazier bowl: soft puffs rising and burning from yellow to red to nothing.
static func _fire() -> CPUParticles3D:
	var p := CPUParticles3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(0.32, 0.32)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.vertex_color_use_as_albedo = true
	m.albedo_texture = load("res://assets/podium/flame.png")
	q.material = m
	p.mesh = q
	p.amount = 30
	p.lifetime = 0.65
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = 0.13
	p.direction = Vector3.UP
	p.spread = 10.0
	p.gravity = Vector3(0, 1.4, 0)
	p.initial_velocity_min = 0.25
	p.initial_velocity_max = 0.55
	p.scale_amount_min = 0.7
	p.scale_amount_max = 1.2
	var c := Curve.new()
	c.add_point(Vector2(0, 0.7))
	c.add_point(Vector2(0.3, 1.0))
	c.add_point(Vector2(1, 0.15))
	p.scale_amount_curve = c
	var ramp := Gradient.new()
	ramp.offsets = PackedFloat32Array([0.0, 0.3, 0.7, 1.0])
	ramp.colors = PackedColorArray([Color(1.0, 0.8, 0.4, 0.55), Color(1.0, 0.45, 0.08, 0.5), Color(0.75, 0.15, 0.03, 0.3), Color(0.3, 0.05, 0.02, 0.0)])
	p.color_ramp = ramp
	return p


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
