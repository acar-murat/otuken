shader_type spatial;
// The cart road guide: a glowing track on the ground with chevrons pointing the way.
// UV.x = metres along the route, UV.y = -1 (left edge) .. 1 (right edge).
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_mix;

uniform float progress = 0.0;                                  // metres the cart has travelled
uniform vec4 done_col : source_color = vec4(0.36, 0.62, 1.0, 0.85);
uniform vec4 todo_col : source_color = vec4(1.0, 0.84, 0.4, 0.95);

void fragment() {
	float d = UV.x;
	float s = abs(UV.y);
	float edge = smoothstep(0.72, 0.84, s) * (1.0 - smoothstep(0.92, 1.0, s));
	// chevrons (>) every 2.2 m, sliding forward slowly on the part still to go
	float slide = d < progress ? 0.0 : TIME * 0.35;
	float c = fract((d - s * 0.7) / 2.2 - slide);
	float chev = smoothstep(0.0, 0.05, c) * (1.0 - smoothstep(0.14, 0.2, c)) * (1.0 - step(0.62, s));
	vec4 col = d < progress ? done_col : todo_col;
	float head = 1.0 - smoothstep(0.0, 1.2, abs(d - progress));   // a bright band at the cart
	ALBEDO = mix(col.rgb, vec3(1.0), head * 0.6);
	ALPHA = clamp(max(edge, chev * 0.85) * col.a + head * 0.35 * step(s, 0.95), 0.0, 1.0);
}
