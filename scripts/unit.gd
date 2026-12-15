class_name Unit
extends CharacterBody3D
## One hero on the field: state, Jolt character body and model (a rigged, animated glTF from
## tools/heroes when there is one, otherwise a primitive-built stand-in).

const HERO_SCENE := "res://assets/heroes/%s.glb"
const RUN_PACE := 2.6         ## m/s at which the run clip plays at normal speed

## How each hero carries their body. pace: m/s at which their run clip plays at normal speed
## (a longer stride plays slower, so the feet stay planted); lean: share of the physical lean
## into acceleration and turns; steps: footstep sound (light, medium, heavy, armored; "" for none);
## hover: floats above the ground instead of walking. Everyone keeps the same ground speed rules.
const GAIT := {
	alp = { pace = 2.6, lean = 0.45, steps = "armored", hover = false },      # trained, upright soldier
	asena = { pace = 2.2, lean = 0.75, steps = "light", hover = false },      # quick, low, wolf-like
	mergen = { pace = 2.5, lean = 0.5, steps = "light", hover = false },      # a hunter's quiet tread
	umay = { pace = 2.4, lean = 0.3, steps = "medium", hover = false },       # calm, unhurried
	tepegoz = { pace = 3.3, lean = 0.2, steps = "heavy", hover = false },     # long, slow, heavy strides
	albasti = { pace = 2.2, lean = 0.6, steps = "", hover = true },           # drifts; no footfalls
	sulmus = { pace = 2.4, lean = 0.65, steps = "light", hover = false },     # light, restless trickster
	erlik = { pace = 2.8, lean = 0.25, steps = "heavy", hover = false },      # slow, lordly weight
}
const GAIT_DEFAULT := { pace = 2.6, lean = 0.45, steps = "medium", hover = false }

const GRAVITY := 24.0
const EYE := 1.62            ## eye height above the feet, metres
const HEAD := 1.5            ## hits above this height (from the feet) are headshots
const JUMP := 7.5

var hero: Dictionary
var kit: Dictionary
var team := 0
var is_player := false
var peer := 0                 ## a remote human's network id (host only); 0 for the local player and bots
var player_name := ""         ## the name shown in the kill feed, the end table and over the head (players and bots)


## The name to show: the player's or bot's name, or the hero's if it has none.
func display_name() -> String:
	return player_name if player_name != "" else String(hero.name)
var ghost_code := 0           ## 0 in the world, 1 sunk into the ground, 2 hidden (for network replicas)
var disguise_key := ""        ## the hero shape worn (Albastı), for network replicas
var attack_n := 0             ## attacks played, so a network replica can play them too
var ang := 0.0                ## facing (yaw) on the ground plane: 0 = +x (east), PI/2 = +z (south)
var pitch := 0.0              ## look up (+) / down (-), radians
var hp := 0.0
var max_hp := 0.0             ## health only; armour and shields are separate pools on top
var armor := 0.0
var armor_max := 0.0
var shield := 0.0
var shield_max := 0.0
var over := 0.0               ## overhealth: temporary, on top of everything, wears off
var since_hurt := 9.0         ## seconds since the last damage (shields refill after 3)

## Armour and shields per hero, taken out of the kit's total so balance stays the same.
## Armour takes 30% less damage from each hit; shields refill on their own.
const POOLS := { "alp": [150.0, 0.0], "tepegoz": [200.0, 0.0], "erlik": [75.0, 0.0],
	"umay": [0.0, 75.0], "sulmus": [0.0, 75.0], "albasti": [0.0, 50.0] }
const ARMOR_CUT := 0.3
var r := 0.5
var alive := true
var respawn := 0.0
var fire_t := 0.0
var alt_t := 0.0
var skill_t := 2.0
var skill2_t := 1.0
var since_fire := 9.0         ## seconds since the last primary shot (Mergen's draw)
var ult := 0.0
## Status effects: name -> seconds left, and name -> value (a strength, or the unit that caused it).
## blind, astray, nightmare, pinned, root, slow, haste, mark, reveal, sight, ring, lament, lament2,
## lament_src, noheal, burn, swallowed, riding, tether, pulled, hidden, under, disguise.
var st := {}
var stv := {}
var dot_t := 0.0
var guilty: Array[float] = [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]   ## match time until which this unit "recently killed" a member of team i
var saved_used := false       ## Asena's Sole Survivor, once per life
var death_pos := Vector3.ZERO
var dash_kind := ""
var dash_dmg := 0.0
var dash_jump := false
var dash_drop := 0.0
var shield_t := 0.0
var stun := 0.0
var invuln := 0.0
var belly := 0.0   ## Tepegöz: 1 while someone is swallowed, eases back to 0 (the belly bulge)
var dashing := false
var dash_vel := Vector2.ZERO
var dash_t := 0.0
var dash_hit := {}
var kills := 0
var home := Vector2.ZERO      ## where this unit last spawned (its camp, or a Free-for-all spot)
var deaths := 0
var dealt := 0.0
var healed := 0.0
var dmg_mul := 1.0
var jitter := 0.0
var react := 0.0
var ai: BotState              ## null for the human player
var vel2 := Vector2.ZERO      ## horizontal velocity, for aim leading

var _holder: Node3D
var _flash_mat: StandardMaterial3D
var _flash_meshes: Array = []
var _flash_n := 0
var _model_root: Node3D
var _shield: MeshInstance3D
var _ring: MeshInstance3D
var _ring_mat: StandardMaterial3D
var _anim_acc := 0.0
var _shape: CollisionShape3D
var _anim: AnimationTree
var _move := 0.0
var _gait := 0.0               ## walk cycle position (one cycle = two footfalls)
var _yaw_vis := 0.0            ## the body's facing as drawn (eases after the true facing)
var _acc := Vector2.ZERO       ## smoothed horizontal acceleration, for leaning
var _prev_vel := Vector2.ZERO
var _lean := Vector2.ZERO      ## forward and sideways tilt, radians
var _run_len := 0.0            ## length of the run clip, seconds
var step_due := ""             ## a footfall happened this frame: its sound kind (read by Match)
var _fp := false
var _ghost := false
var _true_holder: Node3D       ## the real model while a disguise is worn
var _true_anim: AnimationTree


func setup(h: Dictionary, t: int, player: bool, skill: Vector3) -> void:
	hero = h
	kit = AbilityData.kit_for(h)
	team = t
	is_player = player
	r = kit.radius
	var pool: Array = POOLS.get(String(h.key), [0.0, 0.0])
	armor_max = pool[0]
	shield_max = pool[1]
	max_hp = kit.hp - armor_max - shield_max
	refill()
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
	_anim = _holder.get_meta("anim") if _holder.has_meta("anim") else null
	_run_len = float(_anim.get_meta("run_len", 0.0)) if _anim != null else 0.0
	_build_rings()


## Turns this unit into another hero: the player picked a new one while waiting to respawn.
## The same node stays, so nothing that points at it (bots' targets, the scoreboard) goes stale.
func change_hero(h: Dictionary) -> void:
	for n: Node in [_shape, _holder, _ring, _true_holder]:
		if n != null and is_instance_valid(n):
			n.queue_free()
	_shape = null
	_holder = null
	_ring = null
	_shield = null
	_true_holder = null
	_true_anim = null
	_flash_meshes.clear()
	disguise_key = ""
	ult = 0.0
	var fp := _fp
	setup(h, team, is_player, Vector3(dmg_mul, jitter, react))
	if fp:
		set_first_person(true)


## A short bright flash over the whole model when the player hits this unit.
func flash(c: Color) -> void:
	if _holder == null or not _holder.visible:
		return
	if _flash_mat == null:
		_flash_mat = StandardMaterial3D.new()
		_flash_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_flash_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_flash_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	_flash_mat.albedo_color = Color(c, 0.75)
	if _flash_meshes.is_empty() or not is_instance_valid(_flash_meshes[0]):
		_flash_meshes.clear()
		var root := _holder.get_child(0)
		for g in _holder.find_children("*", "GeometryInstance3D", true, false):
			if g.get_parent() != root:   # the hero, not the team disc under the feet
				_flash_meshes.append(g)
	for g in _flash_meshes:
		(g as GeometryInstance3D).material_overlay = _flash_mat
	_flash_n += 1
	var n := _flash_n
	get_tree().create_timer(0.09, false).timeout.connect(func() -> void:
		if n == _flash_n:
			for g in _flash_meshes:
				if is_instance_valid(g):
					(g as GeometryInstance3D).material_overlay = null)


func pos2() -> Vector2:
	return Vector2(global_position.x, global_position.z)


func chest() -> Vector3:
	return global_position + Vector3(0, 1.15, 0)


func eye() -> Vector3:
	return global_position + Vector3(0, EYE, 0)


## Where the hero is looking, in 3D.
func aim_dir() -> Vector3:
	var c := cos(pitch)
	return Vector3(cos(ang) * c, sin(pitch), sin(ang) * c)


## Hides the hero's own body (the local player sees through their own eyes).
func set_first_person(on: bool) -> void:
	_fp = on
	_holder.visible = not on


# ------------------------------------------------------------------ status effects

func status(s: String) -> bool:
	return st.get(s, 0.0) > 0.0


func give(s: String, t: float, v: Variant = null) -> void:
	st[s] = maxf(st.get(s, 0.0), t)
	if v != null:
		stv[s] = v


func val(s: String, fallback: Variant = 0.0) -> Variant:
	return stv.get(s, fallback) if status(s) else fallback


## Nothing can hit them: just respawned, hidden underground, swallowed.
func untouchable() -> bool:
	return invuln > 0.0 or status("hidden") or status("under") or status("swallowed")


## Can they fire and use abilities?
func can_act() -> bool:
	return stun <= 0.0 and not (status("hidden") or status("swallowed") or status("pinned") or status("riding"))


## Out of the world's physics for a while: shots pass through, bodies do not collide. `sink` puts
## the model under the ground (hidden in the soil), otherwise it is hidden outright (swallowed).
func set_ghost(on: bool, sink := true) -> void:
	_ghost = on
	ghost_code = (1 if sink else 2) if on else 0
	collision_layer = 0 if on else World.LAYER_UNITS
	collision_mask = World.LAYER_WORLD if on else (World.LAYER_WORLD | World.LAYER_UNITS)
	_holder.position.y = -1.9 if (on and sink) else 0.0
	_holder.visible = not _fp and not (on and not sink)


## Wears another hero's shape, with the other team's colour under the feet (Albastı's Shapeshift).
func set_disguise(h: Dictionary) -> void:
	clear_disguise()
	if h.is_empty():
		return
	disguise_key = h.key
	_true_holder = _holder
	_true_anim = _anim
	_true_holder.visible = false
	_holder = build_model(h, int(team == 0), r / GameData.M, self)
	_flash_meshes.clear()
	_holder.visible = not _fp
	_anim = _holder.get_meta("anim") if _holder.has_meta("anim") else null
	_run_len = float(_anim.get_meta("run_len", 0.0)) if _anim != null else 0.0


func clear_disguise() -> void:
	disguise_key = ""
	if _true_holder == null:
		return
	_holder.queue_free()
	_holder = _true_holder
	_flash_meshes.clear()
	_anim = _true_anim
	_run_len = float(_anim.get_meta("run_len", 0.0)) if _anim != null else 0.0
	_true_holder = null
	_holder.visible = not _fp


func hp_frac() -> float:
	return minf(1.0, (hp + armor + shield) / total_max())


func total_max() -> float:
	return max_hp + armor_max + shield_max


func total() -> float:
	return hp + armor + shield + over


func refill() -> void:
	hp = max_hp
	armor = armor_max
	shield = shield_max
	over = 0.0


## Damage soaks into overhealth, then shields, then armour (which cuts each hit by 30%).
## Returns what is left for health.
func absorb(amt: float) -> float:
	since_hurt = 0.0
	var t := minf(over, amt)
	over -= t
	amt -= t
	t = minf(shield, amt)
	shield -= t
	amt -= t
	if armor > 0.0 and amt > 0.0:
		var cut := amt * (1.0 - ARMOR_CUT)
		t = minf(armor, cut)
		armor -= t
		amt = (cut - t) / (1.0 - ARMOR_CUT)
	return amt


## Shields refill 3 s after the last hit; overhealth wears off slowly.
func tick_pools(dt: float) -> void:
	since_hurt += dt
	if since_hurt > 3.0 and shield < shield_max:
		shield = minf(shield_max, shield + 35.0 * dt)
	if over > 0.0:
		over = maxf(0.0, over - 3.0 * dt)


func dir2() -> Vector2:
	return Vector2(cos(ang), sin(ang))


func set_alive(v: bool) -> void:
	alive = v
	visible = v
	_shape.disabled = not v
	if not v:
		velocity = Vector3.ZERO


## Moves with Jolt: horizontal velocity from the game, gravity and slope handling from the body.
func move_ground(h_vel: Vector2, dt: float, jump := false) -> void:
	velocity.x = h_vel.x
	velocity.z = h_vel.y
	if is_on_floor():
		velocity.y = JUMP if jump else minf(velocity.y, 0.0)
	else:
		velocity.y -= GRAVITY * dt
	move_and_slide()
	_unstick(h_vel, dt)
	var p := Steppe.clamp_to_field(pos2(), r)
	if p != pos2():
		global_position.x = p.x
		global_position.z = p.y
	# Never sink into the world (ground rebuilt, a big hero's collider pushed through a slope, a fast
	# fall): the feet are put back on top as soon as they are clearly under the ground.
	var g := Steppe.height(global_position.x, global_position.z)
	if global_position.y < g - 0.35:
		global_position.y = g + 0.1
		velocity.y = maxf(velocity.y, 0.0)
	vel2 = Vector2(velocity.x, velocity.z)


var _stuck_t := 0.0


## The escape hop (#35): someone pushing to move who barely moves while standing below the unbroken
## ground (in a crater, not against a hill) for 0.6 s gets a jump a little higher than a normal one,
## enough to clear a crater's rim. Works the same for players and bots.
func _unstick(h_vel: Vector2, dt: float) -> void:
	var want := h_vel.length()
	var rv := get_real_velocity()
	var got := Vector2(rv.x, rv.z).length()
	var low := global_position.y < Steppe.base_height(global_position.x, global_position.z) - 0.4
	if want > 1.0 and got < want * 0.3 and low and (is_on_floor() or is_on_wall()):
		_stuck_t += dt
		if _stuck_t > 0.6:
			_stuck_t = -0.6   # a short rest before the next hop
			velocity = Vector3(h_vel.x, JUMP * 1.2, h_vel.y)
			move_and_slide()
	elif _stuck_t > 0.0:
		_stuck_t = 0.0
	else:
		_stuck_t = minf(_stuck_t + dt, 0.0)


func place(p: Vector2) -> void:
	global_position = Vector3(p.x, Steppe.height(p.x, p.y) + 0.15, p.y)
	velocity = Vector3.ZERO
	vel2 = Vector2.ZERO


func sync_visuals(time: float) -> void:
	if not alive:
		return
	# The holder's -z must point along (cos ang, sin ang) on the ground; the model inside faces -z.
	var dt := get_physics_process_delta_time()
	# Albastı in disguise walks (and steps) like the hero she imitates, so her gait does not give her away.
	var g: Dictionary = GAIT.get(disguise_key if disguise_key != "" else String(hero.key), GAIT_DEFAULT)
	# Facing: the player's own body follows their aim exactly; everyone else turns smoothly.
	var yaw := atan2(-cos(ang), -sin(ang))
	_yaw_vis = yaw if is_player else lerp_angle(_yaw_vis, yaw, 1.0 - exp(-dt * 20.0))
	_holder.rotation.y = _yaw_vis
	var moving := vel2.length() > 0.3
	if _anim != null:
		_animate(moving, g)
	else:
		_model_root.position.y = absf(sin(time * 11.0)) * 0.05 if moving else 0.0
	_body_lean(dt, g)
	if g.hover:
		_model_root.position.y = 0.14 + sin(time * 2.1 + float(get_instance_id() % 7)) * 0.05
	_footfalls(dt, g, moving)
	_model_root.rotation.y = PI + (sin(time * 30.0) * 0.2 if stun > 0.0 else 0.0)
	_shield.visible = shield_t > 0.0
	var show := true
	if invuln > 0.0:
		_ring_mat.albedo_color = Color(0.96, 0.9, 0.72, 0.55 + 0.35 * sin(time * 12.0))
	elif stun > 0.0:
		_ring_mat.albedo_color = Color(1.0, 0.85, 0.2, 0.9)
	else:   # no permanent "this is you" ring: only spawn protection and stuns show one
		show = false
	_ring.visible = show
	# A swallowed hero bulges the giant's middle, with a slow gulping throb.
	if belly > 0.001 or _model_root.scale.x != 1.0:
		belly = maxf(0.0, belly - dt * 2.5)
		var k := 1.0 + belly * (0.14 + 0.04 * sin(time * 9.0))
		_model_root.scale = Vector3(k, 1.0 + belly * 0.03, k)


## Plays the attack clip (a swing, a shot, a cast) on the upper body, over the run or idle.
func play_attack() -> void:
	attack_n += 1
	if _anim != null:
		_anim.set("parameters/shot/request", AnimationNodeOneShot.ONE_SHOT_REQUEST_FIRE)


func _animate(moving: bool, g: Dictionary) -> void:
	var dt := get_physics_process_delta_time()
	# Eases into the run quickly and out of it a little faster (a stop is quicker than a start).
	_move = lerpf(_move, 1.0 if moving else 0.0, 1.0 - exp(-dt * (9.0 if moving else 12.0)))
	_anim.set("parameters/move/blend_amount", _move)
	_anim.set("parameters/pace/scale", _pace_scale(g) if moving else 1.0)
	# Animation LOD: heroes far from the camera pose fewer times a second.
	_anim_acc += dt
	var every := 0.0
	var cam := get_viewport().get_camera_3d()
	if cam != null and not is_player:
		var d2 := cam.global_position.distance_squared_to(global_position)
		every = 0.0 if d2 < 25.0 * 25.0 else (1.0 / 20.0 if d2 < 50.0 * 50.0 else 1.0 / 10.0)
	if _anim_acc >= every:
		_anim.advance(_anim_acc)
		_anim_acc = 0.0


## Run clip speed: the stride stays the same length, so faster movement means quicker steps.
func _pace_scale(g: Dictionary) -> float:
	return clampf(vel2.length() / float(g.pace), 0.7, 1.8)


## Leans into acceleration and turns (a share of the physical angle, atan(a / g)), springing back.
func _body_lean(dt: float, g: Dictionary) -> void:
	if dt <= 0.0:
		return
	var a := (vel2 - _prev_vel) / dt
	_prev_vel = vel2
	_acc = _acc.lerp(a.limit_length(30.0), 1.0 - exp(-dt * 8.0))
	var fwd := Vector2(cos(ang), sin(ang))
	var right := Vector2(-fwd.y, fwd.x)
	var want := Vector2(atan(_acc.dot(fwd) / 9.8), atan(_acc.dot(right) / 9.8)) * float(g.lean)
	want = want.clamp(Vector2(-0.22, -0.22), Vector2(0.22, 0.22))
	if absf(want.x) < 0.01 and absf(want.y) < 0.01:
		want = Vector2.ZERO
	_lean = _lean.lerp(want, 1.0 - exp(-dt * 10.0))
	_model_root.rotation.x = _lean.x
	_model_root.rotation.z = _lean.y


## Two footfalls per run cycle, kept in step with the run clip (same speed as the animation).
func _footfalls(dt: float, g: Dictionary, moving: bool) -> void:
	if not moving or g.steps == "" or _move < 0.5 or global_position.y - Steppe.height(global_position.x, global_position.z) > 0.4:
		return
	var cycle := _run_len if _run_len > 0.0 else 0.75
	var before := floori(_gait * 2.0)
	_gait += dt * _pace_scale(g) / cycle
	if floori(_gait * 2.0) != before:
		step_due = g.steps


const UPPER_BONES := ["spine_02", "spine_03", "neck_01", "head", "clavicle", "upperarm", "lowerarm", "hand",
	"thumb", "index", "middle", "ring", "pinky"]


## idle <-> run (scaled to the pace), with the attack as a one-shot on the upper body only.
static func _anim_tree(ap: AnimationPlayer, root: Node) -> AnimationTree:
	for clip in ["idle", "run", "attack"]:
		if not ap.has_animation(clip):
			return null
	ap.get_animation("idle").loop_mode = Animation.LOOP_LINEAR
	ap.get_animation("run").loop_mode = Animation.LOOP_LINEAR
	var bt := AnimationNodeBlendTree.new()
	var idle := AnimationNodeAnimation.new()
	idle.animation = "idle"
	var run := AnimationNodeAnimation.new()
	run.animation = "run"
	var atk := AnimationNodeAnimation.new()
	atk.animation = "attack"
	var pace := AnimationNodeTimeScale.new()
	var move := AnimationNodeBlend2.new()
	var shot := AnimationNodeOneShot.new()
	shot.fadein_time = 0.05
	shot.fadeout_time = 0.15
	shot.filter_enabled = true
	var a := ap.get_animation("attack")
	for i in a.get_track_count():
		var path := a.track_get_path(i)
		var bone := String(path.get_concatenated_subnames())
		for prefix in UPPER_BONES:
			if bone.begins_with(prefix):
				shot.set_filter_path(path, true)
				break
	bt.add_node("idle", idle)
	bt.add_node("run", run)
	bt.add_node("atk", atk)
	bt.add_node("pace", pace)
	bt.add_node("move", move)
	bt.add_node("shot", shot)
	bt.connect_node("pace", 0, "run")
	bt.connect_node("move", 0, "idle")
	bt.connect_node("move", 1, "pace")
	bt.connect_node("shot", 0, "move")
	bt.connect_node("shot", 1, "atk")
	bt.connect_node("output", 0, "shot")
	var tree := AnimationTree.new()
	tree.set_meta("run_len", ap.get_animation("run").length)
	tree.name = "AnimationTree"
	root.add_child(tree)
	tree.anim_player = tree.get_path_to(ap)
	tree.tree_root = bt
	tree.active = OS.get_environment("OTUKEN_NO_ANIM") != "1"   # tests: measure what animation costs
	tree.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL   # advanced by Unit._animate
	return tree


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
	if OS.get_environment("OTUKEN_NO_HEROES") == "" and ResourceLoader.exists(HERO_SCENE % h.key):
		# The hero in metres (the holder is scaled by M). No team disc under the feet any more:
		# the owner found the coloured circles distracting; names and health bars show the side.
		var hero_scene: Node3D = (load(HERO_SCENE % h.key) as PackedScene).instantiate()
		hero_scene.scale = Vector3.ONE / GameData.M
		m.add_child(hero_scene)
		Props.trim_shadows(hero_scene, 0 if OS.get_environment("OTUKEN_HERO_SHADOWS") == "0" else 2)
		var players := hero_scene.find_children("*", "AnimationPlayer", true, false)
		if not players.is_empty():
			var tree := _anim_tree(players[0] as AnimationPlayer, hero_scene)
			if tree != null:
				holder.set_meta("anim", tree)
		return holder
	var dark := Color(0.09, 0.11, 0.16)
	var body := hc.lerp(dark, 0.45)
	var bone := Color(0.94, 0.9, 0.82)
	var steel := Color(0.82, 0.84, 0.88)
	var wood := Color(0.36, 0.24, 0.14)
	var r := r0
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
