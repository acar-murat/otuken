class_name ModeEscort
extends RefCounted
## Göç (escort), on the pattern of Overwatch's payload:
## - the attackers (team 0) move the kağnı (ox cart with the smith's fire) by standing beside it;
##   more escorts push faster, up to three;
## - any defender beside it stops it (contested);
## - it heals attackers beside it;
## - left alone for 10 s it rolls back slowly, but never past a checkpoint it has reached;
## - three checkpoints along the road add time;
## - when the clock runs out with an attacker on the cart, overtime goes on while they stay;
## - the attackers win at the pass in the iron mountain, the defenders when time runs out.

const ATTACK := 0
const START_TIME := 240.0
const CHECKPOINT_TIME := 90.0
const CHECKPOINTS := [0.3, 0.62]      ## of the road; the end is the last
const NEAR := 4.0                     ## metres from the cart: escorting or blocking
const SPEED := [0.0, 0.95, 1.1, 1.25] ## metres per second by escorts (0..3+)
const HEAL := 12.0                    ## health per second to escorts
const ROLLBACK := 0.4
const ROLLBACK_DELAY := 10.0
const OVERTIME_GRACE := 3.0           ## overtime ends this long after the last attacker steps off

var m: Match
var path: Array = []
var length := 0.0
var dist := 0.0
var floor_d := 0.0                    ## the last checkpoint reached: no rolling back past it
var next_cp := 0
var deadline := START_TIME
var overtime := false
var _ot_left := 0.0
var escorts := 0
var blockers := 0
var _idle := 0.0
var _spark_t := 0.0
var cart: Node3D
var _fire: Node3D
var _wheels: Array[Node3D] = []
var _route_mat: ShaderMaterial
var _cp_lamps: Array[MeshInstance3D] = []
var _legs: Array[Node3D] = []          ## oxen leg pivots (hip joints)
var _heads: Array[Node3D] = []
var _tails: Array[Node3D] = []
var _bed: Node3D                       ## everything that rocks with the road (not the oxen)
var _lantern_mat: StandardMaterial3D
var _ring_mat: StandardMaterial3D
var _walk := 0.0                       ## the oxen's stride, advanced by the distance moved
var _shown_d := 0.0                    ## the distance drawn last frame (for wheel and leg motion)
var _smoke_t := 0.0


func setup(match_node: Match) -> void:
	m = match_node
	path = Maps.get_map().path
	length = Maps.path_length(path)
	_build_route()
	_build_gates()
	cart = _build_cart()
	Props.trim_shadows(cart, 6)   # the body, wheels and oxen; small trappings cast none
	_place_cart()


func checkpoint_dists() -> Array[float]:
	var out: Array[float] = []
	for f in CHECKPOINTS:
		out.append(length * f)
	return out


func time_left() -> float:
	return maxf(0.0, deadline - m.time)


func update(dt: float) -> void:
	escorts = 0
	blockers = 0
	var at: Vector2 = Maps.path_point(path, dist)[0]
	for u in m.units:
		if not u.alive or u.status("hidden") or u.status("swallowed"):
			continue
		if u.pos2().distance_to(at) < NEAR:
			if u.team == ATTACK:
				escorts += 1
				m.heal(null, u, HEAL * dt)
			else:
				blockers += 1
	var before := dist
	if escorts > 0 and blockers == 0:
		dist = minf(length, dist + dt * SPEED[mini(escorts, 3)])
	if escorts > 0:
		_idle = 0.0
	else:
		_idle += dt
		if _idle > ROLLBACK_DELAY:
			dist = maxf(floor_d, dist - dt * ROLLBACK)
	_animate(dt)
	# the smith's fire throws sparks, more when it moves
	_spark_t -= dt
	if _spark_t <= 0.0:
		_spark_t = 0.25 if dist != before else 0.6
		m.vfx.sparks(_fire.global_position, Color(1.0, 0.55, 0.2), 4, 2.0, Vector3.UP, 30.0, 0.05)
	# checkpoints
	var cps := checkpoint_dists()
	if next_cp < cps.size() and dist >= cps[next_cp]:
		floor_d = cps[next_cp]
		deadline = maxf(deadline, m.time) + CHECKPOINT_TIME
		_cp_lamps[next_cp].material_override = Props.material(GameData.TEAM_COLOR[ATTACK].lightened(0.3))
		next_cp += 1
		overtime = false
		m.feed.emit(Loc.t("feed_checkpoint") % next_cp, ATTACK)
		m.sound.emit("cap")
		m.fx.ring(at, 0.5, 5.0, 0.9, GameData.TEAM_COLOR[ATTACK], 0.4)
		if m.player != null:
			m.banner.emit(Loc.t("checkpoint") % next_cp, Loc.t("checkpoint_sub") % int(CHECKPOINT_TIME))
	m.score[ATTACK] = 100.0 * dist / length
	m.score[1 - ATTACK] = 100.0 * time_left() / START_TIME
	if dist >= length:
		m.end_match(ATTACK)
		return
	if m.time >= deadline:
		if escorts > 0:
			if not overtime:
				overtime = true
				m.sound.emit("skill")
			_ot_left = OVERTIME_GRACE
		elif overtime:
			_ot_left -= dt
			if _ot_left <= 0.0:
				m.end_match(1 - ATTACK)
		else:
			m.end_match(1 - ATTACK)


## Network: the state a client needs to show the cart.
func snap() -> Array:
	return [dist, next_cp, deadline, overtime, escorts, blockers, _idle]


func apply(a: Array) -> void:
	var before := dist
	dist = a[0]
	while next_cp < int(a[1]):
		_cp_lamps[next_cp].material_override = Props.material(GameData.TEAM_COLOR[ATTACK].lightened(0.3))
		next_cp += 1
	floor_d = checkpoint_dists()[next_cp - 1] if next_cp > 0 else 0.0
	deadline = a[2]
	overtime = a[3]
	escorts = a[4]
	blockers = a[5]
	_idle = a[6]


func replica_tick(dt: float) -> void:
	_animate(dt)


## Everything that moves with the cart: wheels, oxen, rocking, the fire, the state colours.
## Driven by the distance drawn, so it looks the same on the host and on every client.
func _animate(dt: float) -> void:
	var moved := dist - _shown_d
	_shown_d = dist
	for w in _wheels:
		w.rotate_object_local(Vector3.UP, -moved / 0.62)
	_place_cart()
	_route_mat.set_shader_parameter("progress", dist)
	_fire.scale = Vector3.ONE * (1.0 + 0.1 * sin(m.time * 17.0) + 0.06 * sin(m.time * 29.0))
	var going := absf(moved) > 0.0001
	# the oxen walk: diagonal legs together, heads nod with each step, tails swish
	_walk += moved * 2.6
	var k := 1.0 - exp(-dt * 8.0)
	for i in _legs.size():
		var ph := _walk + (PI if i % 2 == 1 else 0.0) + (PI * 0.5 if i >= 4 else 0.0)
		var want := sin(ph) * 0.42 if going else 0.0
		_legs[i].rotation.z = lerpf(_legs[i].rotation.z, want, k)
	for i in _heads.size():
		var nod := (sin(_walk * 2.0 + i) * 0.08 if going else sin(m.time * 0.7 + i * 2.0) * 0.05)
		_heads[i].rotation.z = lerpf(_heads[i].rotation.z, nod, k)
	for i in _tails.size():
		_tails[i].rotation.x = sin(m.time * (2.2 + i * 0.4) + i) * 0.35
	# the bed rocks on the rough road while it rolls
	var rock := (sin(dist * 5.3) * 0.035 + sin(dist * 2.1) * 0.02) if going else 0.0
	_bed.rotation.x = lerpf(_bed.rotation.x, rock, k)
	_bed.position.y = lerpf(_bed.position.y, absf(sin(dist * 4.0)) * 0.025 if going else 0.0, k)
	# the lantern and the ring say what the cart is doing
	var col := Color(0.85, 0.82, 0.76)
	if escorts > 0 and blockers > 0:
		col = Color(1.0, 0.78, 0.25)
	elif escorts > 0:
		col = GameData.TEAM_COLOR[ATTACK].lightened(0.25)
	elif _idle > ROLLBACK_DELAY and dist > floor_d:
		col = GameData.TEAM_COLOR[1 - ATTACK].lightened(0.2)
	_lantern_mat.albedo_color = _lantern_mat.albedo_color.lerp(col, k)
	_lantern_mat.emission = _lantern_mat.albedo_color
	_ring_mat.albedo_color = Color(_lantern_mat.albedo_color, 0.16 + (0.08 * sin(m.time * 4.0) if escorts > 0 and blockers > 0 else 0.0))
	# smoke from the fire pot drifts up now and then
	_smoke_t -= dt
	if _smoke_t <= 0.0:
		_smoke_t = 1.4
		var was := m.vfx.recording
		m.vfx.recording = false   # every player draws their own smoke
		m.vfx.smoke(_fire.global_position + Vector3(0, 0.3, 0), Color(0.35, 0.33, 0.32), 0.35, 4, 2.2)
		m.vfx.recording = was


func speed_mul(_u: Unit) -> float:
	return 1.0


## Attackers gather around the cart; defenders stand on the road just ahead of it.
func goal_for(u: Unit, off: Vector2) -> Vector2:
	var at: Vector2 = Maps.path_point(path, dist)[0]
	if u.team == ATTACK:
		return at + off * 0.45
	var ahead: Vector2 = Maps.path_point(path, minf(length, dist + 3.5))[0]
	return ahead + off * 0.6


func hud(viewer: int) -> Dictionary:
	var attacking := viewer == ATTACK
	var st := ""
	var col := Color(0.62, 0.6, 0.56)
	if overtime:
		st = Loc.t("overtime")
		col = Color(1.0, 0.45, 0.35)
	elif escorts > 0 and blockers > 0:
		st = Loc.t("cart_contested")
		col = Color(0.91, 0.71, 0.29)
	elif escorts > 0:
		st = Loc.t("cart_moving") + " " + "›".repeat(mini(escorts, 3))
		col = GameData.TEAM_COLOR[ATTACK]
	elif _idle > ROLLBACK_DELAY and dist > floor_d:
		st = Loc.t("cart_back")
		col = GameData.TEAM_COLOR[1 - ATTACK]
	else:
		st = Loc.t("cart_attack") if attacking else Loc.t("cart_defend")
	return {
		big = [Loc.pct(roundi(100.0 * dist / length)), Loc.t("cp_n") % [next_cp, CHECKPOINTS.size()]],
		frac = [dist / length, float(next_cp) / CHECKPOINTS.size()],
		status = st, status_col = col, time_left = time_left(),
		route = { frac = dist / length, cps = CHECKPOINTS, contested = escorts > 0 and blockers > 0, moving = escorts > 0 and blockers == 0 },
	}


func marks() -> Array:
	var label := Loc.t("cart")
	if escorts > 0 and blockers == 0:
		label += " " + "›".repeat(mini(escorts, 3))
	return [{ pos = cart.global_position + Vector3(0, 3.0, 0), label = label, col = _lantern_mat.albedo_color }]


func _place_cart() -> void:
	var pd: Array = Maps.path_point(path, dist)
	var p: Vector2 = pd[0]
	# face along the road a little ahead, so it turns smoothly through bends
	var ahead: Vector2 = Maps.path_point(path, minf(length, dist + 1.2))[0]
	var behind: Vector2 = Maps.path_point(path, maxf(0.0, dist - 1.2))[0]
	var d := (ahead - behind).normalized()
	cart.global_position = Vector3(p.x, m.world.height_at(p.x, p.y), p.y)
	cart.rotation.y = atan2(-d.y, d.x)


# ------------------------------------------------------------------------------ the road

## The guide line: a track laid over the ground along the whole road.
func _build_route() -> void:
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var half := 1.15
	var step := 0.4
	var n := int(ceil(length / step))
	var prev_l := Vector3.ZERO
	var prev_r := Vector3.ZERO
	for i in n + 1:
		var d := minf(length, i * step)
		var pd: Array = Maps.path_point(path, d)
		var p: Vector2 = pd[0]
		var a: Vector2 = Maps.path_point(path, maxf(0.0, d - 0.6))[0]
		var b: Vector2 = Maps.path_point(path, minf(length, d + 0.6))[0]
		var dir := (b - a).normalized()
		var side := Vector2(-dir.y, dir.x) * half
		var l := Vector3(p.x + side.x, 0.0, p.y + side.y)
		var r := Vector3(p.x - side.x, 0.0, p.y - side.y)
		l.y = m.world.height_at(l.x, l.z) + 0.1
		r.y = m.world.height_at(r.x, r.z) + 0.1
		if i > 0:
			var d0 := d - step
			st.set_uv(Vector2(d0, -1)); st.add_vertex(prev_l)
			st.set_uv(Vector2(d, -1)); st.add_vertex(l)
			st.set_uv(Vector2(d0, 1)); st.add_vertex(prev_r)
			st.set_uv(Vector2(d, -1)); st.add_vertex(l)
			st.set_uv(Vector2(d, 1)); st.add_vertex(r)
			st.set_uv(Vector2(d0, 1)); st.add_vertex(prev_r)
		prev_l = l
		prev_r = r
	var mi := MeshInstance3D.new()
	mi.name = "Route"
	mi.mesh = st.commit()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_route_mat = ShaderMaterial.new()
	_route_mat.shader = load("res://shaders/route.gdshader")
	_route_mat.set_shader_parameter("done_col", Color(GameData.TEAM_COLOR[ATTACK], 0.85))
	mi.material_override = _route_mat
	m.add_child(mi)


## The start gate at the forge, a lamp-post pair at each checkpoint, the pass at the end.
func _build_gates() -> void:
	_gate(0.0, Loc.t("cart_start"), Color(0.91, 0.71, 0.29), true)
	for f in CHECKPOINTS:
		_cp_lamps.append(_gate(length * f, "", Color(0.85, 0.82, 0.76), false))
	_gate(length, "", Color(1.0, 0.45, 0.15), true)


func _gate(d: float, _label: String, lamp_col: Color, arch: bool) -> MeshInstance3D:
	var pd: Array = Maps.path_point(path, d)
	var p: Vector2 = pd[0]
	var dir: Vector2 = pd[1]
	var side := Vector2(-dir.y, dir.x)
	var n := Node3D.new()
	m.add_child(n)
	var stone := Color(0.5, 0.48, 0.45)
	var lamp: MeshInstance3D
	for sgn in [-1.0, 1.0]:
		var q: Vector2 = p + side * 1.9 * sgn
		var base := Vector3(q.x, m.world.height_at(q.x, q.y), q.y)
		var h := 3.2 if arch else 2.2
		Props.box(n, base + Vector3(0, h * 0.5, 0), Vector3(0.45, h, 0.45), stone)
		Props.box(n, base + Vector3(0, h + 0.08, 0), Vector3(0.6, 0.16, 0.6), stone.darkened(0.2))
		lamp = Props.sphere(n, base + Vector3(0, h + 0.38, 0), Vector3(0.36, 0.36, 0.36), lamp_col, Vector3.ZERO, false)
		var pole := Props.cylinder(n, base + Vector3(0, 0.6, 0) + Vector3(dir.x, 0, dir.y) * 0.3, 0.03, 1.2, Color(0.3, 0.2, 0.12))
		pole.visible = arch
	if arch:
		var mid := Vector3(p.x, m.world.height_at(p.x, p.y) + 3.45, p.y)
		Props.box(n, mid, Vector3(0.5, 0.35, 4.4), Color(0.4, 0.28, 0.16), Vector3(0, rad_to_deg(atan2(-dir.y, dir.x)), 0))
		# felt banners hanging from the beam
		for sgn in [-0.7, 0.7]:
			var q: Vector2 = p + side * sgn
			Props.box(n, Vector3(q.x, mid.y - 0.65, q.y), Vector3(0.05, 1.0, 0.6), GameData.TEAM_COLOR[ATTACK].darkened(0.1), Vector3(0, rad_to_deg(atan2(-dir.y, dir.x)), 0), false)
	return lamp


# ------------------------------------------------------------------------------ the kağnı

## A two-wheeled ox cart with big iron-banded wheels, a slatted bed with side rails and a striped
## felt canopy, the smith's anvil, bellows, sacks and iron, the fire in a clay pot, a shaman's drum,
## water skins, a lantern that shows the cart's state and a tuğ (horse-tail standard) at the back;
## two oxen with jointed legs under a yoke carved with wolf heads. Solid: it blocks shots and
## heroes, so it is cover to fight around.
func _build_cart() -> Node3D:
	var n := Node3D.new()
	n.name = "Kagni"
	m.add_child(n)
	var wood := Color(0.45, 0.31, 0.18)
	var dark := wood.darkened(0.35)
	var iron := Color(0.24, 0.24, 0.26)
	var felt := Color(0.86, 0.8, 0.68)
	var team_c: Color = GameData.TEAM_COLOR[ATTACK]
	# the solid part: the bed and wheels (the oxen do not block)
	var body := AnimatableBody3D.new()
	body.collision_layer = World.LAYER_WORLD
	body.collision_mask = 0
	body.sync_to_physics = false
	n.add_child(body)
	var col := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(3.0, 1.9, 1.9)
	col.shape = box
	col.position = Vector3(-0.1, 1.0, 0)
	body.add_child(col)
	_bed = Node3D.new()
	n.add_child(_bed)
	var b := _bed
	# bed: slats over two beams, iron corner straps
	for z in [-0.5, 0.5]:
		Props.box(b, Vector3(-0.1, 0.92, z), Vector3(2.6, 0.12, 0.12), dark)
	for i in 9:
		Props.box(b, Vector3(-1.25 + i * 0.29, 1.0, 0), Vector3(0.25, 0.06, 1.35), wood.lightened(0.05 * (i % 2)))
	for x in [-1.3, 1.1]:
		for z in [-0.66, 0.66]:
			Props.box(b, Vector3(x, 1.05, z), Vector3(0.14, 0.2, 0.09), iron)
	# side rails on posts, lashed with rope
	for z in [-0.66, 0.66]:
		for i in 5:
			Props.box(b, Vector3(-1.25 + i * 0.6, 1.25, z), Vector3(0.07, 0.5, 0.07), dark)
			Props.cylinder(b, Vector3(-1.25 + i * 0.6, 1.47, z), 0.06, 0.06, Color(0.78, 0.7, 0.52))
		Props.box(b, Vector3(-0.05, 1.5, z), Vector3(2.55, 0.07, 0.07), wood)
		Props.box(b, Vector3(-0.05, 1.22, z), Vector3(2.55, 0.05, 0.05), wood)
	# the wheels: wooden felloes, an iron tyre, hub with an iron cap, eight spokes
	for z in [-0.82, 0.82]:
		var w := Node3D.new()
		w.position = Vector3(-0.1, 0.62, z)
		w.rotation_degrees = Vector3(90, 0, 0)
		n.add_child(w)
		for i in 12:
			var a := TAU * i / 12.0
			Props.box(w, Vector3(cos(a) * 0.56, 0, sin(a) * 0.56), Vector3(0.31, 0.12, 0.09), dark, Vector3(0, -rad_to_deg(a) - 90.0, 0))
			Props.box(w, Vector3(cos(a) * 0.62, 0, sin(a) * 0.62), Vector3(0.33, 0.13, 0.03), iron, Vector3(0, -rad_to_deg(a) - 90.0, 0))
		Props.cylinder(w, Vector3.ZERO, 0.13, 0.22, dark.darkened(0.2))
		Props.cylinder(w, Vector3(0, 0.13 * signf(z), 0), 0.09, 0.06, iron)
		for i in 8:
			var a := TAU * i / 8.0
			Props.box(w, Vector3(cos(a) * 0.3, 0, sin(a) * 0.3), Vector3(0.5, 0.05, 0.05), wood, Vector3(0, -rad_to_deg(a), 0))
		_wheels.append(w)
	Props.cylinder(n, Vector3(-0.1, 0.62, 0), 0.05, 1.8, dark, Vector3(90, 0, 0))   # axle
	# the shaft and the yoke, its ends carved as wolf heads
	for z in [-0.28, 0.28]:
		Props.box(n, Vector3(1.75, 0.98, z), Vector3(1.9, 0.08, 0.08), wood)
	Props.box(n, Vector3(2.65, 1.25, 0), Vector3(0.14, 0.12, 1.7), dark)
	for z in [-0.9, 0.9]:
		Props.box(n, Vector3(2.68, 1.3, z), Vector3(0.18, 0.16, 0.14), dark)
		Props.box(n, Vector3(2.8, 1.27, z), Vector3(0.14, 0.08, 0.09), dark.darkened(0.1))   # muzzle
		for e in [-0.04, 0.04]:
			Props.box(n, Vector3(2.64, 1.42, z + e), Vector3(0.04, 0.08, 0.03), dark)   # ears
	# two oxen: body, shoulders, a nodding head, jointed legs, a swishing tail
	var hide := [Color(0.36, 0.26, 0.18), Color(0.55, 0.5, 0.45)]
	for i in 2:
		var z := -0.45 if i == 0 else 0.45
		var c: Color = hide[i]
		var o := Node3D.new()
		o.position = Vector3(3.3, 0, z)
		n.add_child(o)
		Props.capsule(o, Vector3(0, 1.05, 0), 0.38, 1.6, c, Vector3(0, 0, 90))
		Props.sphere(o, Vector3(0.45, 1.2, 0), Vector3(0.75, 0.7, 0.7), c)   # shoulders
		Props.box(o, Vector3(0.0, 1.43, 0), Vector3(0.9, 0.06, 0.62), Color(0.6, 0.18, 0.15))   # a felt saddle cloth
		var head := Node3D.new()
		head.position = Vector3(0.78, 1.2, 0)
		o.add_child(head)
		Props.box(head, Vector3(0.17, -0.08, 0), Vector3(0.45, 0.32, 0.3), c.darkened(0.1))
		Props.box(head, Vector3(0.39, -0.15, 0), Vector3(0.12, 0.2, 0.24), Color(0.25, 0.2, 0.18))   # muzzle
		for sgn in [-1.0, 1.0]:
			Props.cylinder(head, Vector3(0.12, 0.13, 0.2 * sgn), 0.03, 0.32, Color(0.92, 0.88, 0.78), Vector3(60.0 * sgn, 0, -20))   # horns
			Props.box(head, Vector3(0.04, 0.0, 0.2 * sgn), Vector3(0.08, 0.1, 0.12), c.darkened(0.2))   # ears
		_heads.append(head)
		for lx in [-0.5, 0.45]:
			for lz in [-0.16, 0.16]:
				var hip := Node3D.new()
				hip.position = Vector3(lx, 0.8, lz)
				o.add_child(hip)
				Props.cylinder(hip, Vector3(0, -0.38, 0), 0.07, 0.8, c.darkened(0.25))
				Props.cylinder(hip, Vector3(0, -0.76, 0), 0.08, 0.08, Color(0.15, 0.13, 0.12))   # hoof
				_legs.append(hip)
		var tail := Node3D.new()
		tail.position = Vector3(-0.82, 1.15, 0)
		o.add_child(tail)
		Props.cylinder(tail, Vector3(-0.05, -0.32, 0), 0.025, 0.65, c.darkened(0.3), Vector3(0, 0, 15))
		Props.sphere(tail, Vector3(-0.12, -0.66, 0), Vector3(0.08, 0.14, 0.08), c.darkened(0.45))
		_tails.append(tail)
	# cargo: anvil, bellows, sacks, a bundle of iron bars, water skins, a shaman's drum
	Props.box(b, Vector3(-0.85, 1.15, -0.25), Vector3(0.3, 0.25, 0.3), Color(0.3, 0.28, 0.26))
	Props.box(b, Vector3(-0.85, 1.35, -0.25), Vector3(0.55, 0.14, 0.22), Color(0.2, 0.2, 0.22))
	Props.sphere(b, Vector3(-0.8, 1.2, 0.3), Vector3(0.6, 0.3, 0.42), Color(0.4, 0.27, 0.17))
	Props.box(b, Vector3(-0.42, 1.22, 0.3), Vector3(0.35, 0.08, 0.1), wood)
	for i in 3:
		Props.sphere(b, Vector3(0.55 + i * 0.32, 1.2, -0.38 + (i % 2) * 0.1), Vector3(0.38, 0.36, 0.34), Color(0.78, 0.7, 0.55))
	for i in 4:
		Props.box(b, Vector3(0.75, 1.1 + i * 0.05, 0.32), Vector3(0.9, 0.04, 0.06), Color(0.32, 0.3, 0.3))
	for x in [-0.9, 0.2]:
		Props.sphere(b, Vector3(x, 1.15, -0.78), Vector3(0.26, 0.34, 0.16), Color(0.5, 0.33, 0.18))   # water skins on the rail
	var drum := Props.cylinder(b, Vector3(1.0, 1.38, 0.75), 0.24, 0.08, Color(0.88, 0.8, 0.62), Vector3(90, 0, 0))
	drum.rotation_degrees.y = 10.0
	Props.box(b, Vector3(1.0, 1.38, 0.8), Vector3(0.05, 0.3, 0.01), Color(0.55, 0.15, 0.12))   # painted mark
	# felt canopy over the back half, with woven stripes along its edges
	for sgn in [-1.0, 1.0]:
		Props.box(b, Vector3(-0.6, 1.95, 0.36 * sgn), Vector3(1.3, 0.05, 0.85), felt, Vector3(-28.0 * sgn, 0, 0))
		Props.box(b, Vector3(-0.6, 1.76, 0.73 * sgn), Vector3(1.32, 0.06, 0.08), Color(0.62, 0.18, 0.14), Vector3(-28.0 * sgn, 0, 0))
		Props.box(b, Vector3(-0.6, 1.83, 0.6 * sgn), Vector3(1.32, 0.03, 0.05), team_c, Vector3(-28.0 * sgn, 0, 0))
	Props.box(b, Vector3(-0.6, 2.13, 0), Vector3(1.32, 0.06, 0.12), team_c)
	# the tuğ: a pole at the back with a gilded tip, a horse-tail tuft and felt streamers
	Props.cylinder(b, Vector3(-1.3, 2.1, 0.5), 0.035, 2.2, dark)
	Props.sphere(b, Vector3(-1.3, 3.25, 0.5), Vector3(0.1, 0.16, 0.1), Color(0.91, 0.71, 0.29))
	Props.sphere(b, Vector3(-1.3, 2.95, 0.5), Vector3(0.2, 0.42, 0.2), Color(0.22, 0.17, 0.13))
	for i in 3:
		Props.box(b, Vector3(-1.38 - i * 0.02, 2.55 - i * 0.12, 0.5), Vector3(0.03, 0.55, 0.1), [team_c, felt, Color(0.62, 0.18, 0.14)][i], Vector3(0, 0, -8.0 - i * 6.0), false)
	# the lantern at the front, the colour of the cart's state
	Props.cylinder(b, Vector3(1.15, 1.75, -0.55), 0.03, 1.0, dark)
	Props.box(b, Vector3(1.2, 2.25, -0.55), Vector3(0.2, 0.04, 0.04), dark)
	var lantern := Props.sphere(b, Vector3(1.28, 2.05, -0.55), Vector3(0.2, 0.26, 0.2), Color(0.85, 0.82, 0.76), Vector3.ZERO, false)
	_lantern_mat = StandardMaterial3D.new()
	_lantern_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_lantern_mat.albedo_color = Color(0.85, 0.82, 0.76)
	_lantern_mat.emission_enabled = true
	lantern.material_override = _lantern_mat
	# the smith's fire in a clay pot
	Props.cylinder(b, Vector3(0.2, 1.3, 0), 0.3, 0.5, Color(0.6, 0.36, 0.22))
	Props.cylinder(b, Vector3(0.2, 1.57, 0), 0.34, 0.06, Color(0.5, 0.3, 0.18))
	_fire = Node3D.new()
	_fire.position = Vector3(0.2, 1.7, 0)
	b.add_child(_fire)
	for i in 3:
		var f := Props.sphere(_fire, Vector3(0, i * 0.14, 0), Vector3(0.42 - i * 0.12, 0.34 - i * 0.06, 0.42 - i * 0.12), [Color(1.0, 0.45, 0.1), Color(1.0, 0.65, 0.2), Color(1.0, 0.9, 0.55)][i], Vector3.ZERO, false)
		var fm := (f.material_override as StandardMaterial3D).duplicate() as StandardMaterial3D
		fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		f.material_override = fm
	var l := OmniLight3D.new()
	l.distance_fade_enabled = true   # far lights are not drawn (each one costs a pass in Compatibility)
	l.distance_fade_begin = 40.0
	l.distance_fade_length = 8.0
	l.position = Vector3(0.2, 2.2, 0)
	l.light_color = Color(1.0, 0.55, 0.2)
	l.light_energy = 1.6
	l.omni_range = 6.0
	n.add_child(l)
	# the escort ring on the ground, in the state colour
	var ring := Props.cylinder(n, Vector3(0, 0.04, 0), NEAR, 0.03, Color(team_c, 0.14), Vector3.ZERO, false)
	_ring_mat = StandardMaterial3D.new()
	_ring_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_ring_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_ring_mat.albedo_color = Color(team_c, 0.14)
	ring.material_override = _ring_mat
	return n
