class_name Fx
extends Node3D

## Network play: on the host every effect call is recorded (name and arguments) and sent to the
## other players, who replay it with replay().
var recording := false
var rec: Array = []


func replay(calls: Array) -> void:
	for c: Array in calls:
		if has_method(c[0]):
			callv(c[0], c.slice(1))
## Visual effects. Effekseer effects play when a matching res://effects/<name>.efkefc exists;
## otherwise (and on platforms without the Effekseer extension) Godot particles and rings stand in.

var effekseer_ok := false
var texts: Array[Dictionary] = []   ## floating numbers, drawn by the HUD: pos, text, col, life

var _shapes: Array[Dictionary] = []
var _mat: StandardMaterial3D
var _bit_mesh: BoxMesh
var _effects := {}


func _ready() -> void:
	effekseer_ok = ClassDB.class_exists("EffekseerEmitter3D") and not OS.has_feature("no_effekseer") and OS.get_environment("OTUKEN_NO_EFK") != "1"
	_mat = StandardMaterial3D.new()
	_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	_mat.vertex_color_use_as_albedo = true
	_mat.no_depth_test = false
	_bit_mesh = BoxMesh.new()
	_bit_mesh.size = Vector3.ONE * 0.12
	var bit_mat := StandardMaterial3D.new()
	bit_mat.vertex_color_use_as_albedo = true
	bit_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_bit_mesh.material = bit_mat


## Plays an Effekseer effect by name if its file exists. Returns false when the caller should fall back.
func effect(effect_name: String, at: Vector3, scale_mul := 1.0) -> bool:
	if recording:
		rec.append(["effect", effect_name, at, scale_mul])
	if not effekseer_ok:
		return false
	if not _effects.has(effect_name):
		var path := "res://effects/%s.efkefc" % effect_name
		_effects[effect_name] = load(path) if ResourceLoader.exists(path) else null
	var res = _effects[effect_name]
	if res == null:
		return false
	var e: Node3D = ClassDB.instantiate("EffekseerEmitter3D")
	e.set("effect", res)
	e.set("autofree", true)
	add_child(e)
	e.global_position = at
	# Effects were filling the screen: smaller overall, and smaller still right in front of the camera.
	var cam := get_viewport().get_camera_3d()
	var near := 1.0 if cam == null else clampf((cam.global_position.distance_to(at) - 1.0) / 4.0, 0.35, 1.0)
	e.scale = Vector3.ONE * scale_mul * 0.75 * near
	e.call("play")
	return true


func ring(p: Vector2, r0: float, r1: float, life: float, col: Color, width := 0.14) -> void:
	if recording:
		rec.append(["ring", p, r0, r1, life, col, width])
	_add_shape({ kind = "ring", p = p, r0 = r0, r1 = r1, life = life, max = life, col = col, w = width })


func swing(p: Vector2, ang: float, arc: float, radius: float, life: float, col: Color) -> void:
	if recording:
		rec.append(["swing", p, ang, arc, radius, life, col])
	_add_shape({ kind = "arc", p = p, ang = ang, arc = arc, r0 = radius * 0.65, r1 = radius, life = life, max = life, col = col, w = 0.0 })


func _add_shape(s: Dictionary) -> void:
	var im := ImmediateMesh.new()
	var mi := MeshInstance3D.new()
	mi.mesh = im
	mi.material_override = _mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	s.node = mi
	s.mesh = im
	_shapes.append(s)
	_draw_shape(s)


func burst(at: Vector3, col: Color, n: int, speed: float) -> void:
	if recording:
		rec.append(["burst", at, col, n, speed])
	var p := CPUParticles3D.new()
	p.mesh = _bit_mesh
	p.amount = maxi(1, n)
	p.lifetime = 0.55
	p.one_shot = true
	p.explosiveness = 1.0
	p.direction = Vector3.UP
	p.spread = 70.0
	p.initial_velocity_min = speed * 0.4
	p.initial_velocity_max = speed
	p.gravity = Vector3(0, -12, 0)
	p.scale_amount_min = 0.5
	p.scale_amount_max = 1.2
	p.color = col
	p.position = at
	add_child(p)
	p.emitting = true
	get_tree().create_timer(1.0).timeout.connect(p.queue_free)


## Earth thrown up by a crater.
func dirt(at: Vector3, radius: float) -> void:
	if recording:
		rec.append(["dirt", at, radius])
	var was := recording
	recording = false
	if effect("crater", at, radius / 3.0):
		recording = was
		return
	burst(at + Vector3(0, 0.3, 0), Color(0.38, 0.27, 0.17), int(14 * radius), 6.0 + radius)
	ring(Vector2(at.x, at.z), radius * 0.4, radius * 1.4, 0.6, Color(0.6, 0.5, 0.35, 0.8), 0.3)
	recording = was


func text(at: Vector3, s: String, col: Color) -> void:
	if texts.size() > 40:
		texts.remove_at(0)
	texts.append({ pos = at + Vector3(randf_range(-0.2, 0.2), 0, 0), text = s, col = col, life = 0.8 })


func tick(dt: float) -> void:
	for i in range(_shapes.size() - 1, -1, -1):
		var s := _shapes[i]
		s.life -= dt
		if s.life <= 0.0:
			s.node.queue_free()
			_shapes.remove_at(i)
			continue
		_draw_shape(s)
	for i in range(texts.size() - 1, -1, -1):
		texts[i].life -= dt
		texts[i].pos.y += 1.1 * dt
		if texts[i].life <= 0.0:
			texts.remove_at(i)


func _draw_shape(s: Dictionary) -> void:
	var k: float = 1.0 - s.life / s.max
	var c: Color = s.col
	c = c.lerp(Color(1, 1, 1, c.a), pow(1.0 - k, 4.0) * 0.5)   # white-hot at first
	c.a *= 1.0 - k * k                                         # holds, then fades
	var im: ImmediateMesh = s.mesh
	im.clear_surfaces()
	im.surface_begin(Mesh.PRIMITIVE_TRIANGLE_STRIP)
	var p: Vector2 = s.p
	var y := Steppe.height(p.x, p.y) + 0.12
	if s.kind == "ring":
		var rad: float = lerpf(s.r0, s.r1, Vfx.ease_out_expo(k))   # races out, then settles
		var w: float = s.w
		for i in 41:
			var a := TAU * i / 40.0
			var d := Vector2(cos(a), sin(a))
			im.surface_set_color(c)
			im.surface_add_vertex(Vector3(p.x + d.x * (rad - w), y, p.y + d.y * (rad - w)))
			im.surface_set_color(c)
			im.surface_add_vertex(Vector3(p.x + d.x * (rad + w), y, p.y + d.y * (rad + w)))
	else:
		# a sweep: the blade's edge crosses the arc in the first third of the life (fast, then
		# slowing), the trail behind it thins and the tail catches up with the head to finish
		var a0: float = s.ang - s.arc * 0.5
		var head := Vfx.ease_out_expo(k / 0.35)
		var tail := pow(clampf((k - 0.2) / 0.8, 0.0, 1.0), 1.6)
		for i in 15:
			var f := lerpf(tail, head, i / 14.0)
			var a: float = a0 + s.arc * f
			var d := Vector2(cos(a), sin(a))
			var lead := pow(i / 14.0, 2.0)            # brightest at the leading edge
			var cc := Color(c.r, c.g, c.b, c.a * (0.25 + 0.75 * lead))
			im.surface_set_color(Color(cc.r, cc.g, cc.b, cc.a * 0.15))
			im.surface_add_vertex(Vector3(p.x + d.x * s.r0, y + 0.9, p.y + d.y * s.r0))
			im.surface_set_color(cc)
			im.surface_add_vertex(Vector3(p.x + d.x * s.r1, y + 0.9, p.y + d.y * s.r1))
	im.surface_end()
