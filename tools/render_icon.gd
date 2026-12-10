extends SceneTree
## Renders the app icons from assets/app_icon/bg.svg (background) and fg.svg (foreground):
## - icon.svg at the project root (the editor and desktop icon), both layers in one file
## - assets/app_icon/icon_192.png: the Android launcher icon (rounded square)
## - assets/app_icon/fg_432.png and bg_432.png: Android adaptive icon layers. The phone masks
##   them to its own shape and only the middle 66% is always shown, so the art is shrunk.
## - assets/app_icon/icon_1024.png: the iPhone icon, square and opaque (iOS rounds the corners).
## Run: godot --headless --path . -s tools/render_icon.gd

const DIR := "res://assets/app_icon/"


func _initialize() -> void:
	var bg := FileAccess.get_file_as_string(DIR + "bg.svg")
	var fg := FileAccess.get_file_as_string(DIR + "fg.svg")
	_layer(bg, 432, 1.0).save_png(ProjectSettings.globalize_path(DIR + "bg_432.png"))
	_layer(fg, 432, 0.7).save_png(ProjectSettings.globalize_path(DIR + "fg_432.png"))
	var full := _layer(bg, 192, 1.0)
	full.blend_rect(_layer(fg, 192, 0.9), Rect2i(0, 0, 192, 192), Vector2i.ZERO)
	_round(full, 34)
	full.save_png(ProjectSettings.globalize_path(DIR + "icon_192.png"))
	var ios := _layer(bg, 1024, 1.0)
	ios.blend_rect(_layer(fg, 1024, 0.9), Rect2i(0, 0, 1024, 1024), Vector2i.ZERO)
	ios.convert(Image.FORMAT_RGB8)   # App Store icons must have no alpha
	ios.save_png(ProjectSettings.globalize_path(DIR + "icon_1024.png"))
	# one SVG for the project icon: the background in a rounded square, then the foreground
	var inner := fg.substr(fg.find(">") + 1, fg.rfind("</svg>") - fg.find(">") - 1)
	var sky := bg.substr(bg.find("<defs>"), bg.find("</defs>") + 7 - bg.find("<defs>"))
	var svg := '<svg xmlns="http://www.w3.org/2000/svg" width="512" height="512" viewBox="0 0 512 512">\n' + sky \
		+ '\n<rect width="512" height="512" rx="92" fill="url(#sky)"/>\n<g transform="translate(25.6 25.6) scale(0.9)">' + inner + '</g>\n</svg>\n'
	var f := FileAccess.open("res://icon.svg", FileAccess.WRITE)
	f.store_string(svg)
	f.close()
	print("icons rendered")
	quit()


## An SVG drawn at `size` pixels, its art scaled by `art` about the centre.
func _layer(svg: String, size: int, art: float) -> Image:
	var img := Image.new()
	img.load_svg_from_string(svg, size / 512.0 * art)
	img.convert(Image.FORMAT_RGBA8)
	if art >= 1.0:
		return img
	var out := Image.create(size, size, false, Image.FORMAT_RGBA8)
	var off := (size - img.get_width()) / 2
	out.blit_rect(img, Rect2i(Vector2i.ZERO, img.get_size()), Vector2i(off, off))
	return out


func _round(img: Image, r: int) -> void:
	var s := img.get_width()
	for y in s:
		for x in s:
			var cx := clampi(x, r, s - 1 - r)
			var cy := clampi(y, r, s - 1 - r)
			var d := Vector2(x - cx, y - cy).length()
			if d > r:
				var c := img.get_pixel(x, y)
				c.a *= clampf(1.0 - (d - r), 0.0, 1.0)
				img.set_pixel(x, y, c)
