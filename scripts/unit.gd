class_name Unit
extends CharacterBody3D
## One hero on the field: state, Jolt character body and primitive-built model.

const GRAVITY := 24.0

var hero: Dictionary
var kit: Dictionary
var team := 0
var is_player := false
var ang := 0.0                ## facing on the ground plane: 0 = +x (east), PI/2 = +z (south)
var hp := 0.0
var max_hp := 0.0
var r := 0.5
var alive := true
var respawn := 0.0
var fire_t := 0.0
var skill_t := 2.0
var ult := 0.0
var shield_t := 0.0
var stun := 0.0
var invuln := 0.0
var dashing := false
var dash_vel := Vector2.ZERO
var dash_t := 0.0
var dash_hit := {}
var kills := 0
var deaths := 0
var dealt := 0.0
var healed := 0.0
var dmg_mul := 1.0
var jitter := 0.0
var react := 0.0
var ai: BotState              ## null for the human player
var vel2 := Vector2.ZERO      ## horizontal velocity, for aim leading

var _holder: Node3D
var _model_root: Node3D
var _shield: MeshInstance3D
var _ring: MeshInstance3D
var _ring_mat: StandardMaterial3D
var _shape: CollisionShape3D


func setup(h: Dictionary, t: int, player: bool, skill: Vector3) -> void:
	hero = h
	kit = GameData.kit_of(h)
	team = t
	is_player = player
	r = kit.radius
	max_hp = kit.hp
	hp = max_hp
	name = h.name + (" (player)" if player else "")
	if not player:
		dmg_mul = skill.x
		jitter = skill.y
		react = skill.z
		ai = BotState.new()
		ai.strafe = 1.0 if randf() < 0.5 else -1.0
	ang = 0.0 if t == 0 else PI
	collision_layer = World.LAYER_UNITS
	collision_mask = World.LAYER_WORLD | World.LAYER_UNITS
	floor_max_angle = deg_to_rad(48.0)
	floor_snap_length = 0.6
	wall_min_slide_angle = deg_to_rad(10.0)
	_shape = CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius = r
	cap.height = 2.0
	_shape.shape = cap
	_shape.position.y = 1.0
	add_child(_shape)
	_holder = build_model(h, t, r / GameData.M, self)
	_model_root = _holder.get_child(0)
	_build_rings()


func pos2() -> Vector2:
	return Vector2(global_position.x, global_position.z)


func chest() -> Vector3:
	return global_position + Vector3(0, 1.15, 0)


func hp_frac() -> float:
	return hp / max_hp


func dir2() -> Vector2:
	return Vector2(cos(ang), sin(ang))


func set_alive(v: bool) -> void:
	alive = v
	visible = v
	_shape.disabled = not v
	if not v:
		velocity = Vector3.ZERO


## Moves with Jolt: horizontal velocity from the game, gravity and slope handling from the body.
func move_ground(h_vel: Vector2, dt: float) -> void:
	velocity.x = h_vel.x
	velocity.z = h_vel.y
	if is_on_floor():
		velocity.y = minf(velocity.y, 0.0)
	else:
		velocity.y -= GRAVITY * dt
	move_and_slide()
	var p := Steppe.clamp_to_field(pos2(), r)
	if p != pos2():
		global_position.x = p.x
		global_position.z = p.y
	# Never fall through the world if the ground under us was rebuilt.
	var g := Steppe.height(global_position.x, global_position.z)
	if global_position.y < g - 1.5:
		global_position.y = g + 0.2
		velocity.y = 0.0
	vel2 = Vector2(velocity.x, velocity.z)


func place(p: Vector2) -> void:
	global_position = Vector3(p.x, Steppe.height(p.x, p.y) + 0.15, p.y)
	velocity = Vector3.ZERO
	vel2 = Vector2.ZERO


func sync_visuals(time: float) -> void:
	if not alive:
		return
	# The holder's -z must point along (cos ang, sin ang) on the ground; the model inside faces -z.
	_holder.rotation.y = atan2(-cos(ang), -sin(ang))
	var moving := vel2.length() > 0.3
	_model_root.position.y = absf(sin(time * 11.0)) * 0.05 if moving else 0.0
	_model_root.rotation.y = PI + (sin(time * 30.0) * 0.2 if stun > 0.0 else 0.0)
	_shield.visible = shield_t > 0.0
	var show := true
	if invuln > 0.0:
		_ring_mat.albedo_color = Color(0.96, 0.9, 0.72, 0.55 + 0.35 * sin(time * 12.0))
	elif stun > 0.0:
		_ring_mat.albedo_color = Color(1.0, 0.85, 0.2, 0.9)
	elif is_player:
		_ring_mat.albedo_color = Color(0.91, 0.71, 0.29, 0.95)
	else:
		show = false
	_ring.visible = show


func _build_rings() -> void:
	var r0 := r / GameData.M
	_ring_mat = StandardMaterial3D.new()
	_ring_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_ring_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_ring = MeshInstance3D.new()
	var torus := TorusMesh.new()
	torus.inner_radius = r0 * 1.55
	torus.outer_radius = r0 * 1.72
	torus.rings = 24
	torus.ring_segments = 4
	_ring.mesh = torus
	_ring.material_override = _ring_mat
	_ring.scale = Vector3(1, 0.15, 1)
	_ring.position.y = 0.04
	_ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_model_root.add_child(_ring)
	# Shield: a curved wall in front of the hero (authored facing +z inside the model root).
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rad := r0 * 1.9
	var seg := 14
	for i in seg:
		var a0 := PI / 2.0 - 1.2 + 2.4 * i / seg
		var a1 := PI / 2.0 - 1.2 + 2.4 * (i + 1) / seg
		var p0 := Vector3(cos(a0) * rad, 0.25, sin(a0) * rad)
		var p1 := Vector3(cos(a1) * rad, 0.25, sin(a1) * rad)
		var q0 := p0 + Vector3(0, 0.55, 0)
		var q1 := p1 + Vector3(0, 0.55, 0)
		for v in [p0, q0, p1, p1, q0, q1]:
			st.add_vertex(v)
	var sm := StandardMaterial3D.new()
	sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	sm.cull_mode = BaseMaterial3D.CULL_DISABLED
	var hc: Color = hero.color
	sm.albedo_color = Color(hc.r, hc.g, hc.b, 0.55)
	_shield = MeshInstance3D.new()
	_shield.mesh = st.commit()
	_shield.material_override = sm
	_shield.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_shield.visible = false
	_model_root.add_child(_shield)


## Builds a hero from primitives, authored facing +z at the first prototype's size (r0 = radius
## in those units), then scaled to metres. Shared by the battlefield and the hero-select pedestal.
static func build_model(h: Dictionary, team: int, r0: float, parent: Node3D) -> Node3D:
	var holder := Node3D.new()
	holder.name = "Model"
	holder.scale = Vector3.ONE * GameData.M
	parent.add_child(holder)
	var m := Node3D.new()
	m.rotation.y = PI
	holder.add_child(m)
	var hc: Color = h.color
	var tc: Color = GameData.TEAM_COLOR[team]
	var dark := Color(0.09, 0.11, 0.16)
	var body := hc.lerp(dark, 0.45)
	var bone := Color(0.94, 0.9, 0.82)
	var steel := Color(0.82, 0.84, 0.88)
	var wood := Color(0.36, 0.24, 0.14)
	var r := r0
	Props.cylinder(m, Vector3(0, 0.012, 0), r * 1.25, 0.024, tc, Vector3.ZERO, false)
	Props.capsule(m, Vector3(0, 0.42, 0), r * 0.85, 0.8, body)
	Props.cylinder(m, Vector3(0, 0.42, 0), r * 0.875, 0.07, tc)
	Props.sphere(m, Vector3(0, 0.92, 0), Vector3.ONE * r * 1.25, hc)
	match int(h.kit):
		GameData.Kit.TANK:
			if h.mark == "eye":
				Props.sphere(m, Vector3(0, 0.95, r * 0.5), Vector3.ONE * 0.22, bone)
				Props.sphere(m, Vector3(0, 0.95, r * 0.62), Vector3(0.11, 0.11, 0.05), Color(0.1, 0.06, 0.03))
				Props.cylinder(m, Vector3(r * 1.05, 0.5, r * 0.85), 0.06, 0.76, wood, Vector3(80, 0, 0))
			else:
				Props.box(m, Vector3(r * 1.05, 0.5, r * 0.75), Vector3(0.06, 0.05, 0.75), steel)
				Props.box(m, Vector3(r * 1.05, 0.5, r * 0.3), Vector3(0.18, 0.05, 0.05), hc)
				Props.cylinder(m, Vector3(-r * 1.0, 0.52, r * 0.55), r * 0.85, 0.07, hc, Vector3(90, -25, 0))
				Props.cylinder(m, Vector3(r * 0.45, 1.08, 0), 0.025, 0.26, bone, Vector3(0, 0, -35))
				Props.cylinder(m, Vector3(-r * 0.45, 1.08, 0), 0.025, 0.26, bone, Vector3(0, 0, 35))
		GameData.Kit.WOLF:
			Props.box(m, Vector3(0, 0.88, r * 0.8), Vector3(0.13, 0.11, 0.24), hc)
			Props.box(m, Vector3(-r * 0.8, 0.45, r * 0.7), Vector3(0.05, 0.05, 0.18), bone)
			Props.box(m, Vector3(r * 0.8, 0.45, r * 0.7), Vector3(0.05, 0.05, 0.18), bone)
			if h.mark == "hair":
				for i in 5:
					Props.box(m, Vector3(-0.1 + i * 0.05, 0.9, -r * 0.75), Vector3(0.035, 0.035, 0.42), hc, Vector3(25, (i - 2) * 6.0, 0))
			else:
				Props.box(m, Vector3(r * 0.38, 1.13, -r * 0.05), Vector3(0.07, 0.15, 0.05), hc, Vector3(0, 0, -15))
				Props.box(m, Vector3(-r * 0.38, 1.13, -r * 0.05), Vector3(0.07, 0.15, 0.05), hc, Vector3(0, 0, 15))
				Props.box(m, Vector3(0, 0.45, -r * 1.1), Vector3(0.08, 0.08, 0.35), hc, Vector3(-30, 0, 0))
		GameData.Kit.ARCHER:
			Props.cylinder(m, Vector3(r * 1.0, 0.6, r * 0.55), 0.0175, 0.72, hc)
			Props.box(m, Vector3(r * 0.9, 0.6, r * 0.45), Vector3(0.012, 0.68, 0.012), bone, Vector3.ZERO, false)
			Props.cylinder(m, Vector3(0, 0.6, -r * 0.95), 0.055, 0.4, wood, Vector3(25, 0, 0))
		GameData.Kit.HEALER:
			Props.box(m, Vector3(r * 1.35, 0.72, -r * 0.55), Vector3(0.55, 0.035, 0.24), hc, Vector3(0, -25, 18))
			Props.box(m, Vector3(-r * 1.35, 0.72, -r * 0.55), Vector3(0.55, 0.035, 0.24), hc, Vector3(0, 25, -18))
			Props.sphere(m, Vector3(0, 1.28, 0), Vector3.ONE * 0.12, bone)
			Props.cylinder(m, Vector3(r * 1.0, 0.55, r * 0.4), 0.02, 1.0, wood)
	if h.mark == "horns":
		var horn := Color(0.17, 0.05, 0.08)
		Props.cylinder(m, Vector3(r * 0.42, 1.1, 0), 0.0225, 0.32, horn, Vector3(0, 0, -40))
		Props.cylinder(m, Vector3(-r * 0.42, 1.1, 0), 0.0225, 0.32, horn, Vector3(0, 0, 40))
	return holder
