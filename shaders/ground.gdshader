shader_type spatial;
// Steppe ground: grass and ochre patches, bare earth inside craters and on steep banks, and the
// field's markings painted in place (the OpenGL renderer has no decals): the rune-ringed sacred
// circle under the Kut Tree and a shanyrak emblem at each camp.
render_mode cull_back, diffuse_burley;

uniform vec3 grass : source_color = vec3(0.27, 0.36, 0.20);
uniform vec3 ochre : source_color = vec3(0.46, 0.40, 0.24);
uniform vec3 earth : source_color = vec3(0.32, 0.22, 0.14);
uniform vec3 road : source_color = vec3(0.43, 0.37, 0.27);
uniform vec3 point_col : source_color = vec3(0.91, 0.71, 0.29);
uniform vec3 team0_col : source_color = vec3(0.37, 0.69, 1.0);
uniform vec3 team1_col : source_color = vec3(1.0, 0.36, 0.28);
uniform float point_r = 3.4;
uniform float spawn_x = 20.5;
uniform float spawn_r = 3.3;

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

void vertex() {
	wpos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wnrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec2 q = wpos.xz;
	float n = vnoise(q * 0.12) * 0.65 + vnoise(q * 0.6) * 0.35;
	vec3 c = mix(grass, ochre, smoothstep(0.42, 0.78, n));
	c *= 0.93 + 0.14 * vnoise(q * 0.33);
	// A worn road from camp to camp through the sacred circle.
	float road_z = 1.9 * sin(q.x / spawn_x * 3.14159);
	c = mix(c, road, (1.0 - smoothstep(0.4, 1.1, abs(q.y - road_z))) * 0.5);
	// Bare earth where the ground has been dug out or is steep.
	float dug = clamp((-wpos.y - 0.25) * 1.6, 0.0, 1.0);
	float steep = smoothstep(0.2, 0.55, 1.0 - wnrm.y);
	c = mix(c, earth * (0.8 + 0.4 * n), max(dug, steep));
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
	ROUGHNESS = 0.95;
}
