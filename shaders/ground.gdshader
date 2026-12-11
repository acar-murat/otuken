shader_type spatial;
// Steppe ground from photo-scanned textures (ambientCG, CC0): steppe grass with dry, mossy
// patches, a worn road, dark soil inside craters, rock on steep banks. Textures are projected
// from above (and from the sides on steep ground), each sampled at two scales so the repeat does
// not show. The field's markings are painted in place (the OpenGL renderer has no decals): the
// rune-ringed sacred circle under the Kut Tree and a shanyrak emblem at each camp.
render_mode cull_back, diffuse_burley;

uniform sampler2D grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_nrm : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D moss_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D moss_nrm : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D soil_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil_nrm : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D rock_nrm : hint_normal, filter_linear_mipmap, repeat_enable;

uniform vec3 grass_tint : source_color = vec3(0.92, 0.94, 0.72);   // lawn green toward steppe gold
uniform vec3 dry_tint : source_color = vec3(1.14, 1.0, 0.74);
uniform vec3 soil_tint : source_color = vec3(0.46, 0.33, 0.24);
uniform vec3 road_tint : source_color = vec3(0.95, 0.8, 0.62);
uniform vec3 point_col : source_color = vec3(0.91, 0.71, 0.29);
uniform vec3 team0_col : source_color = vec3(0.25, 0.85, 0.8);
uniform vec3 team1_col : source_color = vec3(1.0, 0.36, 0.28);
uniform float point_r = 3.4;
uniform float spawn_x = 20.5;
uniform float spawn_r = 3.3;
uniform float normal_strength = 0.9;

varying vec3 wpos;
varying vec3 wnrm;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float line(float d, float w) { return 1.0 - smoothstep(w * 0.6, w, abs(d)); }

// Sacred circle: two gold rings with rune-like notches between them.
float sacred(vec2 q) {
	float d = length(q);
	float m = line(d - point_r, 0.09) + line(d - (point_r - 0.62), 0.06);
	if (d > point_r - 0.55 && d < point_r - 0.08) {
		float k = (atan(q.y, q.x) / 6.28318 + 0.5) * 48.0;
		float f = fract(k);
		float idx = floor(k);
		float s = mod(idx, 3.0) < 0.5 ? line(f - 0.5, 0.1) : max(line(f - 0.3, 0.08), line(f - 0.7, 0.08)) * step(point_r - 0.42, d);
		m = max(m, s * 0.85);
	}
	return clamp(m, 0.0, 1.0);
}

// Shanyrak, the crown of a yurt roof, in unit coordinates (radius 1 = emblem edge).
float shanyrak(vec2 p) {
	float d = length(p);
	if (d > 1.0) return 0.0;
	float m = max(line(d - 0.46, 0.035), line(d - 0.38, 0.025));
	if (d < 0.38) {
		for (int i = -1; i <= 1; i++) {
			float o = float(i) * 0.15;
			m = max(m, max(line(p.x - o, 0.02), line(p.y - o, 0.02)));
		}
	}
	if (d > 0.46 && d < 0.72) {
		float k = atan(p.y, p.x) / 6.28318 * 24.0;
		m = max(m, line(k - round(k), 0.035 / d));
	}
	m = max(m, line(d - 0.95, 0.015) * 0.7);
	return m;
}

// Two scales of the same texture, the larger turned, mixed by noise: no visible repeat.
vec3 two_scale(sampler2D t, vec2 q, float s, float k) {
	vec3 a = texture(t, q / s).rgb;
	vec2 r = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * q;
	vec3 b = texture(t, r / (s * 3.7)).rgb;
	return mix(a, b, k);
}
vec2 two_scale_n(sampler2D t, vec2 q, float s, float k) {
	vec2 a = texture(t, q / s).rg * 2.0 - 1.0;
	vec2 r = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * q;
	vec2 b = texture(t, r / (s * 3.7)).rg * 2.0 - 1.0;
	b = mat2(vec2(0.8, -0.6), vec2(0.6, 0.8)) * b;   // turn the larger sample's normals back
	return mix(a, b, k);
}

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 q = wpos.xz;
	float macro = vnoise(q * 0.07) * 0.6 + vnoise(q * 0.23) * 0.4;
	float k = smoothstep(0.3, 0.7, vnoise(q * 0.15 + 13.0));

	// Grass, drying to gold in patches, with mossy bare ground showing through.
	vec3 grass = two_scale(grass_tex, q, 2.6, k) * grass_tint;
	vec3 moss = two_scale(moss_tex, q, 2.2, k);
	float dry = smoothstep(0.45, 0.8, macro);
	vec3 c = mix(grass, grass * dry_tint, dry);
	float bare = smoothstep(0.62, 0.85, vnoise(q * 0.4 + 5.0) * 0.6 + macro * 0.5);
	c = mix(c, moss * dry_tint * 0.95, bare * 0.75);
	vec2 n2 = mix(two_scale_n(grass_nrm, q, 2.6, k), two_scale_n(moss_nrm, q, 2.2, k), bare * 0.75);
	c *= 0.9 + 0.2 * vnoise(q * 0.5);

	// A worn road from camp to camp through the sacred circle.
	float road_z = 1.9 * sin(q.x / spawn_x * 3.14159);
	float road = (1.0 - smoothstep(0.5, 1.3, abs(q.y - road_z + (vnoise(q * 0.8) - 0.5) * 0.5))) * 0.8 * step(abs(q.x), spawn_x);
	c = mix(c, moss * road_tint * 0.8, road);
	n2 = mix(n2, two_scale_n(moss_nrm, q, 2.2, k), road);

	// Dark soil where the ground has been dug out.
	float dug = clamp((-wpos.y - 0.2) * 1.4, 0.0, 1.0);
	if (dug > 0.0) {
		vec3 soil = two_scale(soil_tex, q, 1.6, k) * soil_tint;
		c = mix(c, soil, dug);
		n2 = mix(n2, two_scale_n(soil_nrm, q, 1.6, k), dug);
	}

	// Rock on steep banks, projected from the sides as well as from above.
	float steep = smoothstep(0.22, 0.5, 1.0 - wnrm.y);
	vec3 wn = normalize(wnrm + vec3(n2.x, 0.0, n2.y) * normal_strength);
	if (steep > 0.0) {
		vec3 bw = pow(abs(wnrm), vec3(4.0));
		bw /= bw.x + bw.y + bw.z;
		vec3 rx = texture(rock_tex, wpos.zy / 3.0).rgb;
		vec3 ry = texture(rock_tex, wpos.xz / 3.0).rgb;
		vec3 rz = texture(rock_tex, wpos.xy / 3.0).rgb;
		vec3 rock = (rx * bw.x + ry * bw.y + rz * bw.z) * vec3(1.02, 0.96, 0.88);
		vec2 nx = texture(rock_nrm, wpos.zy / 3.0).rg * 2.0 - 1.0;
		vec2 ny = texture(rock_nrm, wpos.xz / 3.0).rg * 2.0 - 1.0;
		vec2 nz = texture(rock_nrm, wpos.xy / 3.0).rg * 2.0 - 1.0;
		vec3 rn = normalize(wnrm + (vec3(0.0, nx.y, nx.x) * bw.x + vec3(ny.x, 0.0, ny.y) * bw.y + vec3(nz.x, nz.y, 0.0) * bw.z) * normal_strength);
		c = mix(c, rock * (0.85 + 0.3 * macro), steep);
		wn = normalize(mix(wn, rn, steep));
	}
	NORMAL = normalize((VIEW_MATRIX * vec4(wn, 0.0)).xyz);

	// Markings, only evaluated near where they are (they are costly per pixel on phones).
	float dp = length(q);
	if (dp < point_r + 0.2) {
		c = mix(c, point_col * 0.8, 0.12 * (1.0 - smoothstep(point_r - 0.1, point_r, dp)));
		c = mix(c, point_col, sacred(q));
	}
	float reach = spawn_r * 1.15;
	if (abs(abs(q.x) - spawn_x) < reach && abs(q.y) < reach) {
		bool east = q.x > 0.0;
		vec3 tc = east ? team1_col : team0_col;
		vec2 p = (q - vec2(east ? spawn_x : -spawn_x, 0.0)) / reach;
		c = mix(c, tc * 0.55, 0.3 * (1.0 - smoothstep(0.0, 1.0, length(p))));
		c = mix(c, tc, shanyrak(p) * 0.85);
	}
	ALBEDO = c;
	ROUGHNESS = 0.92;
	SPECULAR = 0.25;
}
