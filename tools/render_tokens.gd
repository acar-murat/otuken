extends SceneTree
## Renders a round portrait token for each hero from its model into assets/tokens/<key>.png.
## Run windowed (it needs a GPU):  godot --path . -s tools/render_tokens.gd

const SIZE := 256
const KEYS := ["alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik"]

var _i := -1
var _frames := 0
var _vp: SubViewport
var _cam: Camera3D
var _model: Node3D


func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://assets/tokens"))
	_vp = SubViewport.new()
	_vp.size = Vector2i(SIZE, SIZE)
	_vp.transparent_bg = true
	_vp.own_world_3d = true
	_vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(_vp)
	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_CLEAR_COLOR
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.75, 0.72, 0.7)
	env.environment.ambient_light_energy = 0.7
	_vp.add_child(env)
	var key_l := DirectionalLight3D.new()
	key_l.rotation_degrees = Vector3(-25, 30, 0)
	key_l.light_energy = 1.3
	_vp.add_child(key_l)
	var rim := DirectionalLight3D.new()
	rim.rotation_degrees = Vector3(-10, 200, 0)
	rim.light_energy = 0.8
	rim.light_color = Color(1.0, 0.85, 0.6)
	_vp.add_child(rim)
	_cam = Camera3D.new()
	_cam.fov = 26.0
	_vp.add_child(_cam)
	_next()


func _next() -> void:
	if _model != null:
		_model.queue_free()
	_i += 1
	if _i >= KEYS.size():
		quit()
		return
	_model = (load("res://assets/heroes/%s.glb" % KEYS[_i]) as PackedScene).instantiate()
	_vp.add_child(_model)
	_frames = 0


func _process(_dt: float) -> bool:
	if _i >= KEYS.size():
		return true
	_frames += 1
	if _frames == 2:
		# Frame the head: the head bone if there is one, else the top of the model's bounds.
		var head := _head_pos()
		_cam.global_position = head + Vector3(0.14, 0.1, 1.25)
		_cam.look_at(head + Vector3(0, 0.03, 0), Vector3.UP)
	if _frames == 6:
		var img := _vp.get_texture().get_image()
		img.convert(Image.FORMAT_RGBA8)
		img.save_png(ProjectSettings.globalize_path("res://assets/tokens/%s.png" % KEYS[_i]))
		print("token ", KEYS[_i])
		_next()
	return false


func _head_pos() -> Vector3:
	for sk in _model.find_children("*", "Skeleton3D", true, false):
		var s := sk as Skeleton3D
		for name in ["head", "Head", "DEF-head", "mixamorig:Head"]:
			var b := s.find_bone(name)
			if b >= 0:
				return s.global_transform * s.get_bone_global_pose(b).origin + Vector3(0, 0.06, 0)
	var top := 0.0
	for mi in _model.find_children("*", "MeshInstance3D", true, false):
		var a := (mi as MeshInstance3D).global_transform * (mi as MeshInstance3D).get_aabb()
		top = maxf(top, a.end.y)
	return Vector3(0, top - 0.15, 0)
