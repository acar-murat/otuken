shader_type spatial;
// Hanging cloth that moves in the wind: wishing rags on the Kut Tree, the camp banners.
// UV.y = 0 where it is tied, 1 at the free end; vertex colour gives each strip its colour.
render_mode cull_disabled, diffuse_lambert;

uniform float flutter = 1.0;

void vertex() {
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float free = UV.y * UV.y;
	float t = TIME * 2.6 + world.x * 1.3 + world.z * 0.9;
	VERTEX.x += (sin(t) * 0.09 + sin(t * 2.9) * 0.03) * free * flutter;
	VERTEX.z += cos(t * 1.3) * 0.07 * free * flutter;
	VERTEX.y += sin(t * 1.9) * 0.02 * free * flutter;
}

void fragment() {
	float weave = 0.92 + 0.08 * sin(UV.x * 120.0) * sin(UV.y * 160.0);
	ALBEDO = COLOR.rgb * weave * (0.85 + 0.15 * (1.0 - UV.y));
	ROUGHNESS = 0.95;
	BACKLIGHT = COLOR.rgb * 0.35;
}
