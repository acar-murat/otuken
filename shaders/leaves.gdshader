shader_type spatial;
// Birch leaf clusters on the Kut Tree: each card is a loose spray of small leaves cut out by
// hashing a grid, coloured from green to the gold of the sacred tree, stirring in the wind.
render_mode cull_disabled, diffuse_lambert, specular_disabled;

uniform vec3 leaf_a : source_color = vec3(0.30, 0.42, 0.14);
uniform vec3 leaf_b : source_color = vec3(0.78, 0.66, 0.22);
uniform float gold = 0.35;
uniform float cells = 7.0;

varying vec3 wseed;

float h2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	wseed = world;
	float t = TIME * 1.3 + world.x * 0.4 + world.z * 0.3;
	VERTEX += vec3(sin(t), sin(t * 1.7) * 0.5, cos(t * 0.8)) * 0.04 * (1.0 - UV.y * 0.5);
}

void fragment() {
	vec2 p = UV * cells;
	vec2 cell = floor(p);
	float best = 0.0;
	float pick = 0.0;
	// Each cell and its neighbours may hold a leaf: an oval at a random angle.
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 c = cell + vec2(float(i), float(j));
			float r = h2(c);
			if (r < 0.3) continue;
			vec2 centre = c + vec2(h2(c + 1.7), h2(c + 4.3));
			float ang = h2(c + 9.1) * 6.28318;
			vec2 d = p - centre;
			d = mat2(vec2(cos(ang), sin(ang)), vec2(-sin(ang), cos(ang))) * d;
			float leaf = 1.0 - smoothstep(0.85, 1.0, length(d / vec2(0.42, 0.25)));
			if (leaf > best) { best = leaf; pick = r; }
		}
	}
	// A loose round spray, thinning toward the card's edge.
	float edge = length(UV - 0.5) * 2.0;
	if (best < 0.5 || edge > 0.95 - pick * 0.15) discard;
	vec3 c = mix(leaf_a, leaf_b, step(1.0 - gold, fract(pick * 7.3)));
	c *= 0.75 + 0.45 * fract(pick * 13.7);
	ALBEDO = c;
	ROUGHNESS = 0.7;
	BACKLIGHT = c * 0.6;
}
