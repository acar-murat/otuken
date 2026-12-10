shader_type spatial;
// Steppe grass tufts (one MultiMesh over the field): blades cut out of crossed cards, swaying in
// the wind, shrinking into the ground texture with distance so there is no visible edge.
// Instance colour tints each tuft (greener, drier, the tall pale feather grass).
render_mode cull_disabled, diffuse_lambert, specular_disabled;

uniform vec3 root_col : source_color = vec3(0.13, 0.16, 0.07);
uniform vec3 tip_col : source_color = vec3(0.52, 0.54, 0.30);
uniform float fade_start = 15.0;
uniform float fade_end = 25.0;
uniform float wind = 1.0;
uniform int blades = 5;

varying vec3 tint;

float h1(float n) { return fract(sin(n * 12.9898) * 43758.5453); }

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 origin = MODEL_MATRIX[3].xyz;
	float h = 1.0 - UV.y;   // 0 at the root, 1 at the tip
	float shrink = 1.0 - smoothstep(fade_start, fade_end, distance(origin, CAMERA_POSITION_WORLD));
	VERTEX.y *= shrink;
	float t = TIME * 1.5 + origin.x * 0.31 + origin.z * 0.17;
	float gust = 0.6 + 0.4 * sin(TIME * 0.35 + origin.x * 0.05);
	float sway = (sin(t) * 0.7 + sin(t * 2.7 + origin.z) * 0.3) * wind * gust * h * h * 0.16;
	VERTEX.x += sway;
	VERTEX.z += sway * 0.4;
	tint = COLOR.rgb;
	NORMAL = vec3(0.0, 1.0, 0.0);
}

void fragment() {
	float h = 1.0 - UV.y;
	float a = 0.0;
	float which = 0.0;
	for (int i = 0; i < blades; i++) {
		float fi = float(i) + 1.0;
		float len = 0.5 + 0.5 * h1(fi * 7.31);
		if (h < len) {
			float x = 0.1 + 0.8 * h1(fi) + (h1(fi * 3.7) - 0.5) * 0.45 * h * h;
			float w = 0.05 * (1.0 - h / len) + 0.004;
			float b = 1.0 - smoothstep(w * 0.6, w, abs(UV.x - x));
			if (b > a) { a = b; which = h1(fi * 5.1); }
		}
	}
	if (a < 0.5) discard;
	vec3 c = mix(root_col, tip_col * (0.85 + 0.3 * which), smoothstep(0.0, 0.9, h)) * tint;
	ALBEDO = c;
	ROUGHNESS = 0.9;
	AO = mix(0.35, 1.0, h);
	AO_LIGHT_AFFECT = 0.5;
}
