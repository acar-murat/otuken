class_name Viewmodel
extends Node3D
## The player's own hands and weapon in first person, cut from the hero's model so they match
## what everyone else sees.
##
## The models are in a T-pose with the weapons already in the hands. For each hand we keep the
## forearm (skin, sleeve, bracer, glove) and the weapon it holds, move the hand to the origin of
## a pivot, and pose the pivot in front of the camera. Arm and weapon turn together, so the grip
## stays right.

## Per hero: which weapon meshes each hand holds, and where the hand sits in camera space
## (position, then extra rotation in degrees on top of "forearm pointing into the screen").
## A hand without an entry is not shown.
const POSE := {
	"alp": {
		r = { parts = ["sword"], pos = Vector3(0.24, -0.23, -0.42), rot = Vector3(28, 8, -70) },
		l = { parts = ["shield"], pos = Vector3(-0.3, -0.27, -0.5), rot = Vector3(15, -10, 40) },
	},
	"asena": {
		r = { parts = ["claws_r"], pos = Vector3(0.24, -0.2, -0.44), rot = Vector3(38, 4, -60), open = true },
		l = { parts = ["claws_l"], pos = Vector3(-0.24, -0.2, -0.44), rot = Vector3(38, -4, 60), open = true },
	},
	"albasti": {
		r = { parts = ["claws_r"], pos = Vector3(0.24, -0.2, -0.44), rot = Vector3(38, 4, -60), open = true },
		l = { parts = ["claws_l"], pos = Vector3(-0.24, -0.2, -0.44), rot = Vector3(38, -4, 60), open = true },
	},
	"mergen": {
		l = { parts = ["bow"], pos = Vector3(-0.06, -0.2, -0.5), rot = Vector3(4, 0, 15) },
		r = { parts = [], pos = Vector3(0.2, -0.22, -0.32), rot = Vector3(30, 10, -85) },
	},
	"umay": {
		r = { parts = ["staff"], pos = Vector3(0.24, -0.3, -0.65), rot = Vector3(30, 0, -50) },
	},
	"erlik": {
		r = { parts = ["staff"], pos = Vector3(0.24, -0.3, -0.65), rot = Vector3(30, 0, -50) },
	},
	"tepegoz": {
		r = { parts = ["club"], pos = Vector3(0.34, -0.4, -0.75), rot = Vector3(40, 10, -76) },
	},
	"sulmus": {
		r = { parts = ["orb"], pos = Vector3(0.2, -0.2, -0.42), rot = Vector3(35, 0, 180), open = true },
	},
}

## Model parts that never belong to a forearm even if they reach out that far.
const SKIP := ["wings", "cape", "cloak", "mantle", "hair", "long", "short", "braid", "skirt", "robe",
	"kilt", "loin", "dress", "veil", "eyes", "eyebrow", "eyelashes", "quiver", "beard", "horns", "head"]

## Finger curl for a closed grip, in degrees per joint (base, middle, tip), about the bones' local axis.
static var curl_axis := Vector3(1, 0, 0)
static var curl := Vector3(55, 70, 45)
static var thumb_curl := Vector3(20, 25, 20)

var hands: Dictionary = {}   # "r"/"l" -> pivot Node3D
var _rest: Dictionary = {}   # "r"/"l" -> pivot rest Transform3D


static func make(hero_key: String, fallback_color: Color) -> Viewmodel:
	var v := Viewmodel.new()
	v.name = "Viewmodel"
	v._build(hero_key, fallback_color)
	return v


func _build(key: String, fallback_color: Color) -> void:
	var path := "res://assets/heroes/%s.glb" % key
	var pose: Dictionary = POSE.get(key, {})
	if pose.is_empty() or not ResourceLoader.exists(path):
		Props.box(self, Vector3(0.25, -0.25, -0.5), Vector3(0.03, 0.03, 0.5), fallback_color, Vector3.ZERO, false)
		return
	var model: Node = (load(path) as PackedScene).instantiate()
	var skel := model.find_children("*", "Skeleton3D", true, false)
	if skel.is_empty():
		model.free()
		return
	var s: Skeleton3D = skel[0]
	var meshes := model.find_children("*", "MeshInstance3D", true, false)
	for side in pose:
		if not pose[side].get("open", false):
			_close_hand(s, side)
	s.force_update_all_bone_transforms()
	for side in pose:
		var cfg: Dictionary = pose[side]
		var hand := s.get_bone_global_rest(s.find_bone("hand_" + side)).origin
		var elbow := s.get_bone_global_rest(s.find_bone("lowerarm_" + side)).origin
		var pivot := Node3D.new()
		pivot.name = "Hand_" + side
		add_child(pivot)
		# Forearm pointing into the screen: the arm runs along -X (right) or +X (left) in the T-pose.
		var base := Basis(Vector3.UP, deg_to_rad(-90.0 if side == "r" else 90.0))
		var rot: Vector3 = cfg.rot
		pivot.transform = Transform3D(Basis.from_euler(rot * (PI / 180.0)) * base, cfg.pos)
		_rest[side] = pivot.transform
		hands[side] = pivot
		var weapons: Array = cfg.parts
		for node in meshes:
			var mi := node as MeshInstance3D
			var part := String(mi.name).trim_prefix(key + "_")
			var mesh: Mesh
			if weapons.has(part):
				mesh = mi.mesh
			elif _skip(part):
				continue
			else:
				mesh = _forearm(mi, s, side, elbow, hand)
			if mesh == null:
				continue
			var out := MeshInstance3D.new()
			out.mesh = mesh
			out.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			for i in mesh.get_surface_count():
				# Cut meshes name each surface after the source surface it came from.
				var j := i if mesh == mi.mesh else int((mesh as ArrayMesh).surface_get_name(i))
				var m := mi.get_surface_override_material(j)
				out.set_surface_override_material(i, m if m != null else mi.mesh.surface_get_material(j))
			out.position = -hand
			pivot.add_child(out)
	model.free()


## Curls one hand's fingers into a fist around the weapon grip.
static func _close_hand(s: Skeleton3D, side: String) -> void:
	for finger in ["index", "middle", "ring", "pinky", "thumb"]:
		var c: Vector3 = thumb_curl if finger == "thumb" else curl
		for j in 3:
			var b := s.find_bone("%s_0%d_%s" % [finger, j + 1, side])
			if b < 0:
				continue
			var q := Quaternion(curl_axis.normalized(), deg_to_rad(c[j]))
			s.set_bone_pose_rotation(b, s.get_bone_rest(b).basis.get_rotation_quaternion() * q)


static func _skip(part: String) -> bool:
	for w in SKIP:
		if part.contains(w):
			return true
	return false


## The triangles of a model part that lie past the elbow on one side, baked in the skeleton's
## current pose (closed fingers) as a static mesh.
static func _forearm(mi: MeshInstance3D, s: Skeleton3D, side: String, elbow: Vector3, hand: Vector3) -> ArrayMesh:
	var src := mi.mesh
	if not src is ArrayMesh:
		return null
	# Skin bind -> transform from the rest pose to the current pose.
	var moved: Array[Transform3D] = []
	if mi.skin != null:
		for b in mi.skin.get_bind_count():
			var bone := mi.skin.get_bind_bone(b)
			if bone < 0:
				bone = s.find_bone(mi.skin.get_bind_name(b))
			moved.append(s.get_bone_global_pose(bone) * mi.skin.get_bind_pose(b) if bone >= 0 else Transform3D.IDENTITY)
	var sgn := -1.0 if side == "r" else 1.0
	var cut := absf(elbow.x) - 0.12   # well up the arm, so the cut edge stays off screen
	var out := ArrayMesh.new()
	for i in src.get_surface_count():
		var arr := src.surface_get_arrays(i)
		var verts: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
		if idx.is_empty():
			continue
		var keep := PackedInt32Array()
		for t in range(0, idx.size(), 3):
			var ok := true
			for k in 3:
				var p := verts[idx[t + k]]
				if p.x * sgn < cut or absf(p.y - hand.y) > 0.3 or absf(p.z - hand.z) > 0.35:
					ok = false
					break
			if ok:
				keep.append(idx[t])
				keep.append(idx[t + 1])
				keep.append(idx[t + 2])
		if keep.is_empty():
			continue
		var a := []
		a.resize(Mesh.ARRAY_MAX)
		for c in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TANGENT, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_COLOR]:
			a[c] = arr[c]
		if not moved.is_empty() and arr[Mesh.ARRAY_BONES] != null:
			_pose(a, arr[Mesh.ARRAY_BONES], arr[Mesh.ARRAY_WEIGHTS], moved, keep)
		a[Mesh.ARRAY_INDEX] = keep
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a)
		out.surface_set_name(out.get_surface_count() - 1, str(i))
	return out if out.get_surface_count() > 0 else null


## Linear blend skinning on the CPU for the kept vertices.
static func _pose(a: Array, bones: PackedInt32Array, weights: PackedFloat32Array, moved: Array[Transform3D], keep: PackedInt32Array) -> void:
	var verts: PackedVector3Array = (a[Mesh.ARRAY_VERTEX] as PackedVector3Array).duplicate()
	var norms: PackedVector3Array = (a[Mesh.ARRAY_NORMAL] as PackedVector3Array).duplicate()
	var per := bones.size() / verts.size()
	var done := {}
	for v in keep:
		if done.has(v):
			continue
		done[v] = true
		var p := Vector3.ZERO
		var n := Vector3.ZERO
		var total := 0.0
		for k in per:
			var w := weights[v * per + k]
			if w <= 0.0:
				continue
			var t: Transform3D = moved[bones[v * per + k]]
			p += t * verts[v] * w
			n += t.basis * norms[v] * w
			total += w
		if total > 0.0:
			verts[v] = p / total
			norms[v] = n.normalized()
	a[Mesh.ARRAY_VERTEX] = verts
	a[Mesh.ARRAY_NORMAL] = norms


## Bob while moving, kick back on a shot, and a short diagonal cut for melee heroes.
func animate(kick: float, swing: float, bob: Vector3) -> void:
	position = bob + Vector3(0, 0, 0.06 * kick)
	rotation = Vector3(0.1 * kick, 0, 0)
	for side in hands:
		var p: Node3D = hands[side]
		var rest: Transform3D = _rest[side]
		if swing > 0.0 and side == "r":
			# Upper right to lower left and back.
			var s := sin(swing * PI)
			p.transform = Transform3D(rest.basis.rotated(Vector3(0.4, 0, 1).normalized(), 0.9 * s),
				rest.origin + Vector3(-0.12, 0.05, -0.05) * s)
		else:
			p.transform = rest
