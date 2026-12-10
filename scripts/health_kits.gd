class_name HealthKits
extends Node3D
## Healing spots on the field, placed per map (Maps.kits). Small ones are a skin of kımız (fermented
## mare's milk) on a flat stone; big ones a bronze Hunnic cauldron of broth on three stones. A hero
## who is missing health and steps on one is healed; it returns after a while. The host decides who
## takes what; other players get the state in the snapshot (a bit per kit).

const SMALL_HEAL := 75.0
const BIG_HEAL := 250.0
const SMALL_BACK := 12.0     ## seconds until a small kit is back
const BIG_BACK := 25.0
const TOUCH := 1.2           ## metres
const HEAL_COL := Color(0.62, 1.0, 0.62)

var _m: Match
var _kits: Array[Dictionary] = []   ## pos, big, t (seconds until back; 0 = ready), nodes


func setup(m: Match) -> void:
	_m = m
	var was := m.vfx.recording
	m.vfx.recording = false
	for k: Vector3 in Steppe.kits:
		_kits.append(_build(Vector2(k.x, k.y), k.z > 0.5))
	m.vfx.recording = was


## Host: heal whoever steps on a ready kit; count down the empty ones.
func update(dt: float) -> void:
	for k in _kits:
		if k.t > 0.0:
			k.t = maxf(0.0, k.t - dt)
			continue
		for u: Unit in _m.units:
			if not u.alive or u.pos2().distance_to(k.pos) > TOUCH or u.total() >= u.total_max() - 1.0:
				continue
			_m.heal(null, u, BIG_HEAL if k.big else SMALL_HEAL)
			k.t = BIG_BACK if k.big else SMALL_BACK
			var at := Vector3(k.pos.x, Steppe.height(k.pos.x, k.pos.y) + 0.6, k.pos.y)
			_m.vfx.glow(at, HEAL_COL, 2.4 if k.big else 1.4, 0.45)
			_m.vfx.sparks(at, HEAL_COL, 14 if k.big else 8, 3.0, Vector3.UP, 40.0, 0.07)
			if u == _m.player:
				_m.sound.emit("sparkle")
			break


## The nearest ready kit to p (Vector2(INF, INF) if none): bots low on health go there.
func nearest(p: Vector2) -> Vector2:
	var best := Vector2(INF, INF)
	for k in _kits:
		if k.t <= 0.0 and p.distance_to(k.pos) < p.distance_to(best):
			best = k.pos
	return best


func mask() -> int:
	var b := 0
	for i in _kits.size():
		if _kits[i].t <= 0.0:
			b |= 1 << i
	return b


## Client: which kits are ready, from the host's snapshot.
func apply_mask(b: int) -> void:
	for i in _kits.size():
		var k := _kits[i]
		var ready := (b >> i) & 1 == 1
		if not ready and k.t <= 0.0:
			k.t = BIG_BACK if k.big else SMALL_BACK   # drives the refill ring; the host corrects it
			if _m.player != null and _m.player.pos2().distance_to(k.pos) < TOUCH + 0.6:
				_m.sound.emit("sparkle")
		elif ready:
			k.t = 0.0


func tick(dt: float, time: float) -> void:
	for k in _kits:
		var ready: bool = k.t <= 0.0
		if _m.replica and k.t > 0.0:   # clients count down themselves between snapshots
			k.t = maxf(0.0, k.t - dt)
		(k.item as Node3D).visible = ready
		(k.mark as Node3D).visible = ready
		if k.has("motes"):
			(k.motes as Node3D).visible = ready
		var item := k.item as Node3D
		if ready:
			item.position.y = k.item_y + (0.0 if k.big else sin(time * 2.0 + k.pos.x) * 0.04)
			if not k.big:
				item.rotation.y += dt * 0.6
		# the ring under the kit: bright when ready; while empty it grows back as it refills
		var back: float = BIG_BACK if k.big else SMALL_BACK
		var f: float = 1.0 if ready else 1.0 - float(k.t) / back
		var ring := k.ring as MeshInstance3D
		ring.scale = Vector3.ONE * lerpf(0.35, 1.0, f)
		var rm := ring.material_override as StandardMaterial3D
		rm.albedo_color = Color(HEAL_COL, (0.55 + 0.2 * sin(time * 3.0)) if ready else 0.18)


# ------------------------------------------------------------------------------ models

func _build(p: Vector2, big: bool) -> Dictionary:
	var root := Node3D.new()
	root.position = Vector3(p.x, Steppe.base_height(p.x, p.y), p.y)
	add_child(root)
	var k := { pos = p, big = big, t = 0.0 }
	var stone := Color(0.55, 0.53, 0.49)
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.9 if big else 0.55
	tm.outer_radius = tm.inner_radius + 0.07
	ring.mesh = tm
	var rm := StandardMaterial3D.new()
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	rm.albedo_color = Color(HEAL_COL, 0.6)
	ring.material_override = rm
	ring.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	ring.position.y = 0.06
	root.add_child(ring)
	k.ring = ring
	var item := Node3D.new()
	root.add_child(item)
	k.item = item
	if big:
		# three hearth stones, a bronze cauldron with ring handles, glowing broth and rising motes
		for i in 3:
			var a := TAU * i / 3.0 + 0.4
			Props.sphere(root, Vector3(cos(a) * 0.52, 0.1, sin(a) * 0.52), Vector3(0.42, 0.3, 0.38), stone.darkened(0.1 * i))
		var bronze := Color(0.7, 0.47, 0.22)
		var pot := Node3D.new()
		pot.position.y = 0.22
		root.add_child(pot)
		var body := Props.cylinder(pot, Vector3(0, 0.28, 0), 0.42, 0.56, bronze)
		var bm := body.material_override as StandardMaterial3D
		if bm != null:
			bm = bm.duplicate() as StandardMaterial3D
			bm.metallic = 0.7
			bm.roughness = 0.4
			body.material_override = bm
		Props.cylinder(pot, Vector3(0, -0.04, 0), 0.22, 0.14, bronze.darkened(0.2))   # the foot
		Props.cylinder(pot, Vector3(0, 0.57, 0), 0.47, 0.05, bronze.lightened(0.1))   # the rim
		for sx in [-1.0, 1.0]:
			var h := MeshInstance3D.new()
			var ht := TorusMesh.new()
			ht.inner_radius = 0.1
			ht.outer_radius = 0.14
			h.mesh = ht
			h.material_override = bm
			h.position = Vector3(sx * 0.3, 0.7, 0)
			h.rotation_degrees = Vector3(90, 0, 0)
			pot.add_child(h)
		var broth := Props.cylinder(item, Vector3.ZERO, 0.4, 0.02, HEAL_COL, Vector3.ZERO, false)
		var brm := StandardMaterial3D.new()
		brm.albedo_color = Color(0.75, 0.95, 0.6)
		brm.emission_enabled = true
		brm.emission = HEAL_COL
		brm.emission_energy_multiplier = 1.4
		broth.material_override = brm
		k.item_y = 0.22 + 0.53
		item.position.y = k.item_y
		var motes := _m.vfx.motes(root.position + Vector3(0, 0.8, 0), HEAL_COL, 0.3, 1.0e9, 6)
		k.motes = motes
	else:
		# a flat stone, a wooden bowl beside it, and on it the skin of kımız, tied at the neck
		Props.cylinder(root, Vector3(0, 0.09, 0), 0.42, 0.18, stone)
		Props.cylinder(root, Vector3(0.3, 0.22, 0.12), 0.11, 0.07, Color(0.48, 0.32, 0.18))
		var leather := Color(0.5, 0.31, 0.16)
		Props.sphere(item, Vector3(0, 0.0, 0), Vector3(0.36, 0.42, 0.3), leather)
		Props.cylinder(item, Vector3(0, 0.25, 0), 0.05, 0.12, leather.darkened(0.15))
		Props.cylinder(item, Vector3(0, 0.3, 0), 0.06, 0.03, Color(0.85, 0.8, 0.65))   # the cord
		k.item_y = 0.4
		item.position.y = k.item_y
	# a floating cross, so kits read from across the field
	var mark := Label3D.new()
	mark.text = "+"
	mark.font_size = 96
	mark.pixel_size = 0.006
	mark.outline_size = 18
	mark.modulate = HEAL_COL
	mark.outline_modulate = Color(0.1, 0.25, 0.1, 0.8)
	mark.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	mark.position.y = 1.9 if big else 1.3
	root.add_child(mark)
	k.mark = mark
	return k
