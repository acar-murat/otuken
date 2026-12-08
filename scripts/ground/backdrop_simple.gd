extends Node3D
## Fallback scenery where Terrain3D can't load: one low-poly mesh of rolling steppe and the mountain.


func setup() -> void:
	var noise := FastNoiseLite.new()
	noise.seed = 11
	noise.frequency = 0.012
	var step := 8.0
	var half := 256.0
	var n := int(half * 2.0 / step) + 1
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var pts := PackedVector3Array()
	pts.resize(n * n)
	for iz in n:
		for ix in n:
			var x := -half + ix * step
			var z := -half + iz * step
			var e := maxf(absf(x) - Steppe.HX - 6.0, absf(z) - Steppe.HZ - 6.0)
			var h := -12.0
			if e >= 0.0:
				var rise := smoothstep(0.0, 40.0, e)
				h = 4.0 + 6.0 * rise + noise.get_noise_2d(x, z) * 9.0 * (0.4 + rise)
				var dm := Vector2(x, z + 170.0).length()
				h += 70.0 * exp(-dm * dm / (2.0 * 55.0 * 55.0))
				h = lerpf(-12.0, h, smoothstep(0.0, 6.0, e))
			pts[iz * n + ix] = Vector3(x, h, z)
	for iz in n - 1:
		for ix in n - 1:
			var a := pts[iz * n + ix]
			var b := pts[iz * n + ix + 1]
			var c := pts[(iz + 1) * n + ix]
			var d := pts[(iz + 1) * n + ix + 1]
			for v in [a, c, b, b, c, d]:
				st.add_vertex(v)
	st.generate_normals()
	var mi := MeshInstance3D.new()
	mi.name = "SteppeBackdrop"
	mi.mesh = st.commit()
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.36, 0.40, 0.26)
	mat.roughness = 1.0
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
