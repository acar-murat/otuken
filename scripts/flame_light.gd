class_name FlameLight
extends OmniLight3D
## The light of a brazier fire: warm, and flickering with two out-of-step waves plus a little
## noise so neighbouring fires never pulse together.

var base := 2.3
var flare := 0.0          ## a burst (1 = fresh) that fades over about a second: a hero was just picked
var _t := 0.0
var _seed := 0.0


func _ready() -> void:
	_seed = randf() * 100.0
	light_color = Color(1.0, 0.62, 0.28)
	omni_range = 5.0
	omni_attenuation = 1.4
	shadow_enabled = false
	distance_fade_enabled = true   # far fires are not drawn: each light is another pass in Compatibility
	distance_fade_begin = 40.0
	distance_fade_length = 8.0


func _process(dt: float) -> void:
	_t += dt
	var t := _t + _seed
	var f := 0.82 + 0.1 * sin(t * 9.3) + 0.07 * sin(t * 23.1 + 1.7) + randf_range(-0.04, 0.04)
	flare = maxf(flare - dt * 0.9, 0.0)
	light_energy = base * f * (1.0 + 1.6 * flare * flare)
