class_name Avatars
## The built-in player avatars (#49; photo uploads were removed): the 8 hero portraits, then
## 40 Orkhon rune emblems, each its own rune on its own colour, in the game's turquoise, gold
## and felt tones. Drawn at any size, so there are no picture files to keep.

const HEROES := ["alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik"]
const RUNES := 40
const COUNT := 48   # HEROES.size() + RUNES

## background, rune colour
const PALETTES := [
	[Color(0.075, 0.300, 0.310), Color(0.957, 0.780, 0.353)],   # turquoise stone, gold
	[Color(0.420, 0.110, 0.090), Color(0.960, 0.900, 0.780)],   # blood red, bone
	[Color(0.090, 0.130, 0.220), Color(0.400, 0.850, 0.830)],   # night sky, turquoise
	[Color(0.520, 0.360, 0.120), Color(0.110, 0.090, 0.070)],   # bronze, ink
	[Color(0.150, 0.250, 0.130), Color(0.930, 0.840, 0.560)],   # steppe grass, straw
	[Color(0.300, 0.150, 0.330), Color(0.957, 0.780, 0.353)],   # dusk violet, gold
	[Color(0.880, 0.830, 0.700), Color(0.420, 0.110, 0.090)],   # felt white, red
	[Color(0.100, 0.100, 0.110), Color(0.900, 0.400, 0.200)],   # iron, fire
]

static var _font: Font
static var _tex := {}


static func is_hero(id: int) -> bool:
	return id < HEROES.size()


## Old Turkic letters (U+10C00…), spaced out so neighbours look different.
static func rune(id: int) -> String:
	var i := id - HEROES.size()
	return char(0x10C00 + (i * 7) % 73)


static func draw(ci: CanvasItem, id: int, c: Vector2, r: float, ring: Color, ring_w := 2.0) -> void:
	id = clampi(id, 0, COUNT - 1)
	ci.draw_circle(c, r + ring_w, ring)
	if is_hero(id):
		var k: String = HEROES[id]
		if not _tex.has(k):
			var path := "res://assets/tokens/%s.png" % k
			_tex[k] = load(path) if ResourceLoader.exists(path) else null
		ci.draw_circle(c, r, Color(0.100, 0.143, 0.150))
		if _tex[k] == null:
			return
		var pts := PackedVector2Array()
		var uvs := PackedVector2Array()
		for i in 32:
			var d := Vector2(cos(TAU * i / 32.0), sin(TAU * i / 32.0))
			pts.append(c + d * r)
			uvs.append(Vector2(0.5, 0.5) + d * 0.5)
		ci.draw_polygon(pts, PackedColorArray([Color.WHITE]), uvs, _tex[k])
		return
	var i := id - HEROES.size()
	var pal: Array = PALETTES[i % PALETTES.size()]
	var bg: Color = pal[0]
	var fg: Color = pal[1]
	ci.draw_circle(c, r, bg.darkened(0.25))
	ci.draw_circle(c - Vector2(0, r * 0.12), r * 0.9, bg)
	# a ring of notches, a different count for each band of eight, like a tamga seal
	var notches := 6 + 2 * (i / PALETTES.size())
	for n in notches:
		var a := TAU * n / notches - PI / 2.0
		ci.draw_circle(c + Vector2(cos(a), sin(a)) * r * 0.8, maxf(1.0, r * 0.055), Color(fg, 0.55))
	if _font == null:
		var f: FontFile = load("res://assets/fonts/NotoSansOldTurkic-Regular.ttf")
		_font = f
	var size := int(r * 1.05)
	var s := rune(id)
	var w := _font.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size)
	var asc := _font.get_ascent(size)
	var desc := _font.get_descent(size)
	var pos := c + Vector2(-w.x / 2.0, (asc - desc) / 2.0)
	ci.draw_string(_font, pos + Vector2(0, maxf(1.0, r * 0.04)), s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color(0, 0, 0, 0.35))
	ci.draw_string(_font, pos, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, fg)
