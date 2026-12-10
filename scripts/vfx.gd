class_name Vfx
extends Node3D
## Ability effects built from Godot particles and small shaders, so they run on every renderer
## (including Compatibility on phones): soft glows, sparks, smoke, flames, ground shockwaves,
## light beams and pillars, domes, burning ground, auras and projectile trails.
## Every effect cleans itself up; long ones return a handle you can end early with stop().

const SHOCK_SHADER := """
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 col : source_color = vec4(1.0);
uniform float k = 0.0;          // 0..1 over the effect's life
uniform float width = 0.12;
void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float d = length(p);
	float ring = 1.0 - smoothstep(0.0, width, abs(d - mix(0.15, 0.98, sqrt(k))));
	float fill = (1.0 - smoothstep(0.0, mix(0.15, 0.98, sqrt(k)), d)) * 0.18;
	float a = (ring + fill) * (1.0 - k) * step(d, 1.0);
	ALBEDO = col.rgb * 1.6;
	ALPHA = clamp(a * col.a, 0.0, 1.0);
}
"""

const DOME_SHADER := """
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 col : source_color = vec4(1.0);
uniform float fade = 1.0;
uniform float lines = 14.0;
varying vec3 lpos;
void vertex() { lpos = VERTEX; }
void fragment() {
	float rim = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.5);
	float a = atan(lpos.z, lpos.x) * lines / 6.2832;
	float b = lpos.y * lines * 0.5;
	float grid = max(1.0 - smoothstep(0.0, 0.06, abs(fract(a) - 0.5) - 0.44), 1.0 - smoothstep(0.0, 0.06, abs(fract(b) - 0.5) - 0.44));
	float wave = 0.5 + 0.5 * sin(lpos.y * 9.0 - TIME * 3.0);
	ALBEDO = col.rgb * (0.85 + wave * 0.35 + rim * 0.4);
	ALPHA = clamp((rim * 0.5 + grid * 0.16 + 0.025) * fade * col.a, 0.0, 1.0);
}
"""

const BEAM_SHADER := """
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 col : source_color = vec4(1.0);
uniform float fade = 1.0;
void fragment() {
	// Brightest along the axis as seen from the camera, fading to nothing at the silhouette.
	float edge = pow(abs(dot(NORMAL, VIEW)), 2.0);
	float flow = 0.6 + 0.4 * sin(UV.y * 40.0 - TIME * 18.0);
	ALBEDO = col.rgb * (0.7 + edge * 0.6);
	ALPHA = clamp(edge * flow * fade * col.a * 0.6, 0.0, 1.0);
}
"""

var _soft: Texture2D
var _add_mat: StandardMaterial3D
var _quad: QuadMesh
var _shock_shader: Shader
var _dome_shader: Shader
var _beam_shader: Shader
var _live: Array[Dictionary] = []   ## timed effects: node, life, max, update (Callable or null)


func _ready() -> void:
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 1))
	g.set_color(1, Color(1, 1, 1, 0))
	g.add_point(0.35, Color(1, 1, 1, 0.55))
	var gt := GradientTexture2D.new()
	gt.gradient = g
	gt.fill = GradientTexture2D.FILL_RADIAL
	gt.fill_from = Vector2(0.5, 0.5)
	gt.fill_to = Vector2(1.0, 0.5)
	gt.width = 64
	gt.height = 64
	_soft = gt
	_add_mat = StandardMaterial3D.new()
	_add_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_add_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_add_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	_add_mat.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	_add_mat.vertex_color_use_as_albedo = true
	_add_mat.albedo_texture = _soft
	_add_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	_add_mat.disable_receive_shadows = true
	_quad = QuadMesh.new()
	_quad.size = Vector2.ONE
	_quad.material = _add_mat
	_shock_shader = Shader.new()
	_shock_shader.code = SHOCK_SHADER
	_dome_shader = Shader.new()
	_dome_shader.code = DOME_SHADER
	_beam_shader = Shader.new()
	_beam_shader.code = BEAM_SHADER


func tick(dt: float) -> void:
	for i in range(_live.size() - 1, -1, -1):
		var e := _live[i]
		e.life -= dt
		var n: Node3D = e.node
		if e.life <= 0.0 or not is_instance_valid(n):
			if is_instance_valid(n):
				n.queue_free()
			_live.remove_at(i)
			continue
		if e.update != null:
			(e.update as Callable).call(n, 1.0 - e.life / e.max)


func _track(n: Node3D, life: float, update = null) -> Node3D:
	_live.append({ node = n, life = life, max = life, update = update })
	return n


## Ends a long effect early (a dome when its owner dies, an aura when it is cleansed).
func stop(n: Node3D) -> void:
	for e in _live:
		if e.node == n:
			e.life = minf(e.life, 0.01)


# ------------------------------------------------------------------ particles

## Shrinks a flash that would go off in the viewer's face (their own first-person casts).
func _near_camera(at: Vector3) -> float:
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return 1.0
	return clampf((cam.global_position.distance_to(at) - 0.5) / 3.5, 0.12, 1.0)

func _ramp(c: Color, end_alpha := 0.0, hot := 0.0) -> Gradient:
	var g := Gradient.new()
	g.set_color(0, c.lerp(Color.WHITE, hot))
	g.set_color(1, Color(c.r, c.g, c.b, end_alpha))
	return g


func _curve(a: float, b: float, c := -1.0) -> Curve:
	var cv := Curve.new()
	cv.add_point(Vector2(0, a))
	if c >= 0.0:
		cv.add_point(Vector2(0.4, b))
		cv.add_point(Vector2(1, c))
	else:
		cv.add_point(Vector2(1, b))
	return cv


func _emitter(at: Vector3, amount: int, life: float, one_shot := true) -> CPUParticles3D:
	var p := CPUParticles3D.new()
	p.mesh = _quad
	p.amount = maxi(1, amount)
	p.lifetime = life
	p.one_shot = one_shot
	p.explosiveness = 1.0 if one_shot else 0.0
	p.local_coords = false
	p.position = at
	add_child(p)
	return p


## A flash of light that swells and fades.
func glow(at: Vector3, col: Color, size: float, life := 0.35) -> void:
	size *= 0.7 * _near_camera(at)
	col.a *= 0.55
	var p := _emitter(at, 1, life)
	p.gravity = Vector3.ZERO
	p.initial_velocity_min = 0.0
	p.initial_velocity_max = 0.0
	p.scale_amount_min = size
	p.scale_amount_max = size
	p.scale_amount_curve = _curve(0.3, 1.0)
	p.color_ramp = _ramp(col, 0.0, 0.25)
	p.emitting = true
	_track(p, life + 0.1)


## Hot sparks thrown out, falling under gravity.
func sparks(at: Vector3, col: Color, n: int, speed: float, dir := Vector3.UP, spread := 70.0, size := 0.09) -> void:
	var p := _emitter(at, n, 0.6)
	p.direction = dir
	p.spread = spread
	p.initial_velocity_min = speed * 0.4
	p.initial_velocity_max = speed
	p.gravity = Vector3(0, -9.8, 0)
	p.scale_amount_min = size * 0.6
	p.scale_amount_max = size * 1.3
	p.scale_amount_curve = _curve(1.0, 0.2)
	p.color_ramp = _ramp(col, 0.0, 0.6)
	p.emitting = true
	_track(p, 0.8)


## Billowing smoke or dust.
func smoke(at: Vector3, col: Color, radius: float, n := 14, life := 1.4) -> void:
	var p := _emitter(at, n, life)
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = radius * 0.5
	p.direction = Vector3.UP
	p.spread = 60.0
	p.initial_velocity_min = 0.4
	p.initial_velocity_max = 1.6
	p.gravity = Vector3(0, 0.3, 0)
	p.damping_min = 0.8
	p.damping_max = 1.6
	p.scale_amount_min = radius * 0.7
	p.scale_amount_max = radius * 1.3
	p.scale_amount_curve = _curve(0.4, 1.0)
	p.color_ramp = _ramp(Color(col.r, col.g, col.b, col.a * 0.6), 0.0)
	p.emitting = true
	_track(p, life + 0.2)
	# Smoke is not light: draw it blended, not added.
	var m := _add_mat.duplicate() as StandardMaterial3D
	m.blend_mode = BaseMaterial3D.BLEND_MODE_MIX
	var q := _quad.duplicate() as QuadMesh
	q.material = m
	p.mesh = q


## A ring of light racing over the ground.
func shockwave(at: Vector3, radius: float, col: Color, life := 0.5, width := 0.12) -> void:
	var mi := MeshInstance3D.new()
	var q := PlaneMesh.new()
	q.size = Vector2(radius * 2.0, radius * 2.0)
	mi.mesh = q
	var m := ShaderMaterial.new()
	m.shader = _shock_shader
	m.set_shader_parameter("col", col)
	m.set_shader_parameter("width", width)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = at + Vector3(0, 0.08, 0)
	add_child(mi)
	_track(mi, life, func(_n: Node3D, k: float) -> void: m.set_shader_parameter("k", k))


## A shaft of light between two points (tethers, tracers, the Arrow of Tengri's wake).
func beam(a: Vector3, b: Vector3, col: Color, width: float, life: float) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var c := CylinderMesh.new()
	c.top_radius = width
	c.bottom_radius = width
	c.height = 1.0
	c.radial_segments = 8
	c.rings = 1
	mi.mesh = c
	var m := ShaderMaterial.new()
	m.shader = _beam_shader
	m.set_shader_parameter("col", col)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	place_beam(mi, a, b)
	_track(mi, life, func(_n: Node3D, k: float) -> void: m.set_shader_parameter("fade", 1.0 - k * k))
	return mi


func place_beam(mi: MeshInstance3D, a: Vector3, b: Vector3) -> void:
	var d := b - a
	var len := maxf(d.length(), 0.01)
	mi.global_position = (a + b) * 0.5
	var up := d / len
	var side := up.cross(Vector3.FORWARD if absf(up.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT).normalized()
	mi.global_basis = Basis(side, up, side.cross(up)).scaled(Vector3(1, len, 1))


## A pillar of light rising from the ground (a soul returning, an ally sinking into the soil).
func pillar(at: Vector3, col: Color, height: float, radius: float, life: float) -> void:
	beam(at, at + Vector3(0, height, 0), col, radius * 0.6, life)
	var p := _emitter(at, 24, 1.2)
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_RING
	p.emission_ring_axis = Vector3.UP
	p.emission_ring_radius = radius * 1.4
	p.emission_ring_inner_radius = radius * 0.5
	p.emission_ring_height = 0.1
	p.direction = Vector3.UP
	p.spread = 8.0
	p.initial_velocity_min = height * 0.5
	p.initial_velocity_max = height * 0.9
	p.gravity = Vector3.ZERO
	p.scale_amount_min = 0.12
	p.scale_amount_max = 0.25
	p.color_ramp = _ramp(col, 0.0, 0.5)
	p.emitting = true
	_track(p, 1.5)


## A dome of light (Erlik's Copper Palace). Returns the node; it fades in and out over `life`.
func dome(at: Vector3, radius: float, col: Color, life: float) -> Node3D:
	var mi := MeshInstance3D.new()
	var s := SphereMesh.new()
	s.radius = radius
	s.height = radius * 2.0
	s.is_hemisphere = true
	s.radial_segments = 32
	s.rings = 12
	mi.mesh = s
	var m := ShaderMaterial.new()
	m.shader = _dome_shader
	m.set_shader_parameter("col", col)
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = at
	add_child(mi)
	shockwave(at, radius, col, 0.6, 0.08)
	return _track(mi, life, func(n: Node3D, k: float) -> void:
		var f := minf(1.0, minf(k / 0.08, (1.0 - k) / 0.12))
		m.set_shader_parameter("fade", f)
		n.scale = Vector3.ONE * (0.6 + 0.4 * minf(1.0, k / 0.08)))


## Burning ground: flames and embers over a disc for `life` seconds.
func fire_zone(at: Vector3, radius: float, col: Color, life: float) -> Node3D:
	var root := Node3D.new()
	root.position = at
	add_child(root)
	var p := CPUParticles3D.new()
	p.mesh = _quad
	p.amount = int(clampf(radius * radius * 10.0, 16, 70))
	p.lifetime = 0.7
	p.local_coords = false
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = radius * 0.85
	p.direction = Vector3.UP
	p.spread = 12.0
	p.initial_velocity_min = 1.0
	p.initial_velocity_max = 2.4
	p.gravity = Vector3(0, 1.5, 0)
	p.scale_amount_min = 0.35
	p.scale_amount_max = 0.7
	p.scale_amount_curve = _curve(0.6, 1.0, 0.0)
	var g := Gradient.new()
	g.set_color(0, Color(1.0, 0.95, 0.7, 1.0))
	g.add_point(0.3, col)
	g.set_color(g.get_point_count() - 1, Color(col.r * 0.3, col.g * 0.2, col.b * 0.2, 0.0))
	p.color_ramp = g
	p.position = Vector3(0, -radius * 0.7, 0)
	p.emitting = true
	root.add_child(p)
	var light := OmniLight3D.new()
	light.light_color = col
	light.omni_range = radius * 2.5
	light.light_energy = 1.2
	light.position = Vector3(0, 0.8, 0)
	root.add_child(light)
	shockwave(at, radius, col, 0.4, 0.2)
	return _track(root, life)


## Motes of light drifting up from a patch of ground (a trail, a snare's glint). No light source.
func motes(at: Vector3, col: Color, radius: float, life: float, rate := 10) -> Node3D:
	var p := _emitter(at, rate, 0.8, false)
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = radius
	p.direction = Vector3.UP
	p.spread = 15.0
	p.initial_velocity_min = 0.4
	p.initial_velocity_max = 1.2
	p.gravity = Vector3.ZERO
	p.scale_amount_min = 0.08
	p.scale_amount_max = 0.18
	p.color_ramp = _ramp(col, 0.0, 0.3)
	p.emitting = true
	return _track(p, life)


## Motes of light rising around a hero for `life` seconds (buffs, marks, tethers).
func aura(target: Node3D, col: Color, life: float, radius := 0.6, rate := 14) -> Node3D:
	var p := CPUParticles3D.new()
	p.mesh = _quad
	p.amount = rate
	p.lifetime = 0.9
	p.local_coords = false
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_RING
	p.emission_ring_axis = Vector3.UP
	p.emission_ring_radius = radius
	p.emission_ring_inner_radius = radius * 0.6
	p.emission_ring_height = 0.2
	p.direction = Vector3.UP
	p.spread = 10.0
	p.initial_velocity_min = 1.0
	p.initial_velocity_max = 2.2
	p.gravity = Vector3.ZERO
	p.scale_amount_min = 0.1
	p.scale_amount_max = 0.2
	p.color_ramp = _ramp(col, 0.0, 0.4)
	p.position = Vector3(0, 0.2, 0)
	p.emitting = true
	target.add_child(p)
	return _track(p, life)


## A glowing trail that follows a moving node (projectiles, dashes, comets).
func trail(target: Node3D, col: Color, size := 0.18, rate := 30, life := 0.35) -> CPUParticles3D:
	var p := CPUParticles3D.new()
	p.mesh = _quad
	p.amount = rate
	p.lifetime = life
	p.local_coords = false
	p.direction = Vector3.ZERO
	p.spread = 180.0
	p.initial_velocity_min = 0.0
	p.initial_velocity_max = 0.3
	p.gravity = Vector3.ZERO
	p.scale_amount_min = size * 0.7
	p.scale_amount_max = size
	p.scale_amount_curve = _curve(1.0, 0.0)
	p.color_ramp = _ramp(col, 0.0, 0.3)
	p.emitting = true
	target.add_child(p)
	return p


## A soft additive sprite (the glowing core of an orb or bolt).
func core(target: Node3D, col: Color, size: float) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(size, size)
	var m := _add_mat.duplicate() as StandardMaterial3D
	m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	m.vertex_color_use_as_albedo = false
	m.albedo_color = Color(col, col.a * 0.7)
	q.material = m
	mi.mesh = q
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	target.add_child(mi)
	return mi
