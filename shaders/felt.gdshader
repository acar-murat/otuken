shader_type spatial;
// Yurt (ger) felt: off-white pressed wool, dirtier toward the ground, held by dark hair ropes,
// with a band of ram's-horn (koshkar muyiz) ornament in the camp's colour under the roof line.
// UV.x runs once around the yurt, UV.y from the ground (0) over the roof to the crown (1);
// wall_top is where the wall meets the roof.
render_mode diffuse_burley;

uniform vec3 felt : source_color = vec3(0.86, 0.82, 0.72);
uniform vec3 rope : source_color = vec3(0.16, 0.12, 0.09);
uniform vec3 band : source_color = vec3(0.25, 0.85, 0.8);
uniform float wall_top = 0.42;
uniform float repeats = 22.0;

varying vec3 opos;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float line(float d, float w) { return 1.0 - smoothstep(w * 0.5, w, abs(d)); }

// Ram's horn curl pair in a unit cell: two mirrored spirals rising from a stem.
float horns(vec2 p) {
	p.x = abs(p.x - 0.5);
	vec2 c = vec2(0.2, 0.55);
	vec2 d = p - c;
	float r = length(d);
	float a = atan(d.y, d.x);
	float spiral = line(r - (0.06 + 0.045 * (a + 3.14159) / 6.28318), 0.035) * step(r, 0.17);
	float stem = line(p.x, 0.035) * step(p.y, 0.5) * step(0.12, p.y);
	return max(spiral, stem);
}

void vertex() {
	opos = VERTEX;
}

void fragment() {
	vec2 q = vec2(UV.x * 40.0, UV.y * 14.0);
	float n = vnoise(q * 1.7) * 0.5 + vnoise(q * 6.0) * 0.3 + vnoise(q * 22.0) * 0.2;
	vec3 c = felt * (0.82 + 0.3 * n);
	// Weather and dust: darker at the foot of the wall and in streaks below the roof.
	c *= mix(0.72, 1.0, smoothstep(0.0, 0.12, UV.y));
	c *= 1.0 - 0.12 * smoothstep(0.6, 1.0, vnoise(vec2(UV.x * 60.0, UV.y * 3.0)));
	float m = 0.0;
	// Ornament band just under the roof line.
	float b0 = wall_top - 0.1;
	if (UV.y > b0 && UV.y < wall_top - 0.02) {
		float v = (UV.y - b0) / 0.08;
		c = mix(c, band * 0.85, 0.85);
		float orn = horns(vec2(fract(UV.x * repeats), v));
		c = mix(c, felt * 1.05, orn);
		m = line(v - 0.02, 0.08) + line(v - 0.98, 0.08);
	}
	// Ropes: two around the wall, and the roof's binding bands running up to the crown.
	m = max(m, line(UV.y - wall_top * 0.33, 0.012) + line(UV.y - wall_top * 0.62, 0.012));
	if (UV.y > wall_top) {
		m = max(m, line(fract(UV.x * 8.0) - 0.5, 0.012 / max(1.0 - UV.y, 0.15)));
		m = max(m, line(UV.y - (wall_top + 0.02), 0.012));
	}
	c = mix(c, rope, clamp(m, 0.0, 1.0));
	ALBEDO = c;
	ROUGHNESS = 0.97;
}
