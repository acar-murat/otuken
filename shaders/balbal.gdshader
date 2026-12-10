shader_type spatial;
// A balbal: an old Turkic standing stone carved as a man, face and moustache above, the right
// hand holding a cup to the chest, the left resting on the belt. Weathered rock (photo texture
// projected from three sides) with the carving cut into the front face (+z in object space).
render_mode diffuse_burley;

uniform sampler2D rock_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_nrm : hint_normal, filter_linear_mipmap, repeat_enable;
uniform vec3 tint : source_color = vec3(0.92, 0.9, 0.86);
uniform float height = 2.0;      // stone height (object units)
uniform float half_width = 0.6;

varying vec3 opos;
varying vec3 onrm;

float seg(vec2 p, vec2 a, vec2 b) {
	vec2 pa = p - a, ba = b - a;
	float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
	return length(pa - ba * h);
}
// A quadratic curve a-c-b as three short segments.
float curve(vec2 p, vec2 a, vec2 c, vec2 b) {
	vec2 m1 = mix(mix(a, c, 0.33), mix(c, b, 0.33), 0.33);
	vec2 m2 = mix(mix(a, c, 0.67), mix(c, b, 0.67), 0.67);
	return min(min(seg(p, a, m1), seg(p, m1, m2)), seg(p, m2, b));
}

// Distance to the carved lines, in (x across / half width, y up / height) coordinates.
float carving(vec2 p) {
	vec2 q = vec2(abs(p.x), p.y);
	float d = 1e3;
	// Brows running into the nose, eyes, nose, moustache, mouth.
	d = min(d, curve(q, vec2(0.0, 0.86), vec2(0.18, 0.9), vec2(0.42, 0.86)));
	d = min(d, curve(q, vec2(0.14, 0.83), vec2(0.27, 0.855), vec2(0.4, 0.83)));
	d = min(d, curve(q, vec2(0.14, 0.83), vec2(0.27, 0.81), vec2(0.4, 0.83)));
	d = min(d, seg(p, vec2(0.0, 0.86), vec2(0.0, 0.77)));
	d = min(d, curve(q, vec2(0.0, 0.76), vec2(0.22, 0.765), vec2(0.4, 0.71)));
	d = min(d, seg(p, vec2(-0.1, 0.725), vec2(0.1, 0.725)));
	// Face outline and the neck.
	d = min(d, abs(length((p - vec2(0.0, 0.81)) / vec2(0.62, 0.15)) - 1.0) * 0.12);
	// Right hand (viewer's left) brings a cup to the chest.
	d = min(d, curve(p, vec2(-0.82, 0.62), vec2(-0.78, 0.44), vec2(-0.6, 0.44)));
	d = min(d, curve(p, vec2(-0.6, 0.44), vec2(-0.3, 0.45), vec2(-0.12, 0.52)));
	d = min(d, seg(p, vec2(-0.12, 0.5), vec2(0.16, 0.5)));
	d = min(d, curve(p, vec2(-0.1, 0.5), vec2(0.02, 0.62), vec2(0.14, 0.5)));
	d = min(d, seg(p, vec2(0.02, 0.5), vec2(0.02, 0.45)));
	// Left hand rests on the belt, by a hanging sword.
	d = min(d, curve(p, vec2(0.82, 0.62), vec2(0.8, 0.42), vec2(0.6, 0.36)));
	d = min(d, curve(p, vec2(0.6, 0.36), vec2(0.45, 0.33), vec2(0.32, 0.36)));
	d = min(d, curve(p, vec2(-0.8, 0.33), vec2(0.0, 0.3), vec2(0.8, 0.33)));
	d = min(d, seg(p, vec2(0.55, 0.32), vec2(0.62, 0.1)));
	return d;
}

void vertex() {
	opos = VERTEX;
	onrm = NORMAL;
}

void fragment() {
	vec3 bw = pow(abs(onrm), vec3(4.0));
	bw /= bw.x + bw.y + bw.z;
	vec3 p = opos / 1.4;
	vec3 c = texture(rock_tex, p.zy).rgb * bw.x + texture(rock_tex, p.xz).rgb * bw.y + texture(rock_tex, p.xy).rgb * bw.z;
	vec2 nx = texture(rock_nrm, p.zy).rg * 2.0 - 1.0;
	vec2 ny = texture(rock_nrm, p.xz).rg * 2.0 - 1.0;
	vec2 nz = texture(rock_nrm, p.xy).rg * 2.0 - 1.0;
	vec3 n = normalize(onrm + (vec3(0.0, nx.y, nx.x) * bw.x + vec3(ny.x, 0.0, ny.y) * bw.y + vec3(nz.x, nz.y, 0.0) * bw.z) * 0.8);
	c = mix(vec3(dot(c, vec3(0.33))), c, 0.6) * tint;
	// Lichen on the upper, weather-facing side.
	c = mix(c, c * vec3(1.1, 1.05, 0.7), smoothstep(0.4, 0.9, onrm.y) * 0.5);
	if (onrm.z > 0.35) {
		vec2 f = vec2(opos.x / half_width, opos.y / height);
		float d = carving(f);
		float groove = 1.0 - smoothstep(0.012, 0.028, d);
		c *= 1.0 - groove * 0.5;
		// Tilt the normal across the groove so the carving catches the light.
		vec2 e = vec2(0.004, 0.0);
		vec2 g = vec2(carving(f + e.xy) - carving(f - e.xy), carving(f + e.yx) - carving(f - e.yx));
		n = normalize(n + vec3(-g.x, -g.y, 0.0) * groove * 40.0);
	}
	NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(n, 0.0)).xyz);
	ALBEDO = c;
	ROUGHNESS = 0.9;
}
