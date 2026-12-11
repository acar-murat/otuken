shader_type spatial;
render_mode cull_disabled;
// A banner hanging from its crossbar and moving in the wind: the top edge stays still, the
// cloth ripples more the lower it hangs.

uniform sampler2D tex : source_color, filter_linear_mipmap;
uniform float phase = 0.0;

void vertex() {
	float hang = UV.y;
	VERTEX.z += sin(TIME * 1.8 + phase + UV.y * 4.0 + UV.x * 2.0) * 0.07 * hang;
	VERTEX.x += sin(TIME * 1.1 + phase) * 0.03 * hang * hang;
}

void fragment() {
	vec4 c = texture(tex, UV);
	if (c.a < 0.5) discard;
	ALBEDO = c.rgb;
	EMISSION = c.rgb * 0.12;
	ROUGHNESS = 0.9;
}
