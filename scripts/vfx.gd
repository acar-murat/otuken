class_name Vfx
extends Node3D

## Network play: on the host every effect call is recorded (name and arguments) and sent to the
## other players, who replay it with replay().
var recording := false
var rec: Array = []


func replay(calls: Array) -> void:
	for c: Array in calls:
		if has_method(c[0]):
			callv(c[0], c.slice(1))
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
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float d = length(p);
	// races out fast and settles (ease-out expo), white-hot at first, then breaks up into
	// fragments (noise erosion) instead of fading evenly
	float r = mix(0.15, 0.98, 1.0 - exp2(-10.0 * k));
	float ring = 1.0 - smoothstep(0.0, width, abs(d - r));
	float fill = (1.0 - smoothstep(0.0, r, d)) * 0.18 * (1.0 - k);
	float n = vnoise(vec2(atan(p.y, p.x) * 3.0, d * 6.0) + k * 1.5);
	float erode = smoothstep(k * 1.15 - 0.15, k * 1.15 + 0.05, n);
	float a = (ring + fill) * erode * (1.0 - k * k) * step(d, 1.0);
	float hot = pow(1.0 - k, 4.0);
	ALBEDO = mix(col.rgb, vec3(1.0), hot * 0.25);
	// never a wall of light in your own face: fade out within ~3 m of the camera
	ALPHA = clamp(a * col.a * 0.7 * smoothstep(0.8, 3.5, length(VERTEX)), 0.0, 1.0);
}
"""

const DOME_SHADER := """
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 col : source_color = vec4(1.0);
uniform float fade = 1.0;
uniform float erode = 0.0;      // 0..1 as it dies: holes eat through it
uniform float lines = 14.0;
varying vec3 lpos;
float hash(vec3 p) { return fract(sin(dot(p, vec3(127.1, 311.7, 74.7))) * 43758.5453); }
void vertex() { lpos = VERTEX; }
void fragment() {
	float rim = pow(1.0 - abs(dot(NORMAL, VIEW)), 2.5);
	float a = atan(lpos.z, lpos.x) * lines / 6.2832;
	float b = lpos.y * lines * 0.5;
	float grid = max(1.0 - smoothstep(0.0, 0.06, abs(fract(a) - 0.5) - 0.44), 1.0 - smoothstep(0.0, 0.06, abs(fract(b) - 0.5) - 0.44));
	float wave = 0.5 + 0.5 * sin(lpos.y * 9.0 - TIME * 3.0);
	ALBEDO = col.rgb * (0.85 + wave * 0.35 + rim * 0.4);
	vec3 cell = floor(lpos * 3.0);
	float holes = smoothstep(erode - 0.08, erode + 0.08, hash(cell));
	float edge = (1.0 - smoothstep(0.0, 0.12, abs(hash(cell) - erode))) * step(0.001, erode);
	ALBEDO += vec3(edge * 0.8);
	float near = smoothstep(0.6, 3.0, length(VERTEX));   // see through it when it is right in front of you
	ALPHA = clamp(((rim * 0.4 + grid * 0.13 + 0.02) * fade * holes + edge * 0.25) * col.a * near, 0.0, 1.0);
}
"""

const BEAM_SHADER := """
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 col : source_color = vec4(1.0);
uniform float fade = 1.0;
uniform float thick = 1.0;      // eases in when the beam appears
void vertex() { VERTEX.xz *= thick; }
void fragment() {
	// Brightest along the axis as seen from the camera, fading to nothing at the silhouette.
	float edge = pow(abs(dot(NORMAL, VIEW)), 2.0);
	float flow = 0.6 + 0.4 * sin(UV.y * 40.0 - TIME * 18.0);
	ALBEDO = col.rgb * (0.55 + edge * 0.35);
	ALPHA = clamp(edge * flow * fade * col.a * 0.4 * smoothstep(0.8, 4.0, length(VERTEX)), 0.0, 1.0);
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
	# effects right in front of the camera (your own casts in third person) fade away instead of
	# washing out half the screen
	_add_mat.distance_fade_mode = BaseMaterial3D.DISTANCE_FADE_PIXEL_ALPHA
	_add_mat.distance_fade_min_distance = 0.8
	_add_mat.distance_fade_max_distance = 3.2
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

## Colour over a particle's life: white-hot at birth, the true colour by a quarter of its life,
## then cooling darker as it fades (alpha holds, then falls), never a flat linear fade.
func _ramp(c: Color, end_alpha := 0.0, hot := 0.0) -> Gradient:
	c.a *= 0.75   # additive light clips to white fast: keep every particle a little dimmer
	var g := Gradient.new()
	g.set_color(0, c.lerp(Color(1, 1, 1, c.a), hot * 0.25))
	g.set_color(1, Color(c.r * 0.55, c.g * 0.5, c.b * 0.5, end_alpha))
	g.add_point(0.18, c)
	g.add_point(0.55, Color(c.r * 0.85, c.g * 0.8, c.b * 0.8, lerpf(end_alpha, c.a, 0.45)))
	return g


## Size over a particle's life. Growing eases out (swells fast, settles); shrinking holds, then
## goes (ease in). With a middle value c: rises to b by 40% of the life, then falls to c.
func _curve(a: float, b: float, c := -1.0) -> Curve:
	var cv := Curve.new()
	var top := maxf(maxf(a, b), maxf(c, 1.0))
	cv.max_value = top
	if c >= 0.0:
		cv.add_point(Vector2(0, a), 0.0, (b - a) * 5.0)
		cv.add_point(Vector2(0.4, b))
		cv.add_point(Vector2(1, c), (c - b) * 3.0, 0.0)
	elif b > a:
		cv.add_point(Vector2(0, a), 0.0, (b - a) * 3.0)
		cv.add_point(Vector2(1, b), 0.0, 0.0)
	else:
		cv.add_point(Vector2(0, a), 0.0, 0.0)
		cv.add_point(Vector2(1, b), (b - a) * 2.5, 0.0)
	return cv


static func ease_out_back(x: float) -> float:
	x = clampf(x, 0.0, 1.0)
	var c1 := 1.70158
	return 1.0 + (c1 + 1.0) * pow(x - 1.0, 3.0) + c1 * pow(x - 1.0, 2.0)


static func ease_out_expo(x: float) -> float:
	return 1.0 if x >= 1.0 else 1.0 - pow(2.0, -10.0 * x)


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
	if recording:
		rec.append(["glow", at, col, size, life])
	# Additive light clips to white over sunlit grass: keep glows modest so fights stay readable.
	size = minf(size * 0.6, 1.6) * _near_camera(at)
	col.a *= 0.3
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
	if recording:
		rec.append(["sparks", at, col, n, speed, dir, spread, size])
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
	if recording:
		rec.append(["smoke", at, col, radius, n, life])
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
	p.color_ramp = _ramp(Color(col.r * 0.85, col.g * 0.85, col.b * 0.85, col.a * 0.42), 0.0)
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
	if recording:
		rec.append(["shockwave", at, radius, col, life, width])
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
	m.set_shader_parameter("thick", 0.0)
	_track(mi, life, func(_n: Node3D, k: float) -> void:
		var t := k * life
		m.set_shader_parameter("thick", ease_out_back(t / 0.16) * (1.0 - k * k * k))
		m.set_shader_parameter("fade", 1.0 - k * k))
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
	if recording:
		rec.append(["pillar", at, col, height, radius, life])
	var was := recording
	recording = false
	beam(at, at + Vector3(0, height, 0), col, radius * 0.6, life)
	recording = was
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
	if recording:
		rec.append(["dome", at, radius, col, life])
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
	var was := recording
	recording = false
	shockwave(at, radius, col, 0.6, 0.08)
	recording = was
	mi.scale = Vector3.ONE * 0.5
	return _track(mi, life, func(n: Node3D, k: float) -> void:
		var t := k * life
		var left := (1.0 - k) * life
		# pops up with a little overshoot, then at the end is eaten away instead of fading
		n.scale = Vector3.ONE * lerpf(0.5, 1.0, ease_out_back(t / 0.35))
		m.set_shader_parameter("fade", minf(1.0, t / 0.15))
		m.set_shader_parameter("erode", clampf(1.0 - left / 0.6, 0.0, 1.0)))


## Burning ground: flames and embers over a disc for `life` seconds.
func fire_zone(at: Vector3, radius: float, col: Color, life: float) -> Node3D:
	if recording:
		rec.append(["fire_zone", at, radius, col, life])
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
	g.set_color(0, Color(1.0, 0.85, 0.55, 0.7))
	g.add_point(0.3, Color(col, col.a * 0.75))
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
	var was := recording
	recording = false
	shockwave(at, radius, col, 0.4, 0.2)
	recording = was
	return _track(root, life)


## Motes of light drifting up from a patch of ground (a trail, a snare's glint). No light source.
func motes(at: Vector3, col: Color, radius: float, life: float, rate := 10) -> Node3D:
	if recording:
		rec.append(["motes", at, col, radius, life, rate])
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
	m.albedo_color = Color(col, col.a * 0.5)
	q.material = m
	mi.mesh = q
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	target.add_child(mi)
	return mi
