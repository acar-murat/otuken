"""Makes every logo and icon size from assets/app_icon/logo_source_v2.png (the rounded-square
medallion: wolf in the turquoise crescent, gold frame). Run from the project root:
    python tools/make_logo.py
"""
from PIL import Image, ImageDraw

SRC = "assets/app_icon/logo_source_v2.png"
OUT = "assets/app_icon/"
BG = (14, 25, 30)          # the dark blue-green behind the frame in the source
BOX = (84, 80, 938, 942)   # the gold frame plus a few pixels


def square_crop(im, box):
    x0, y0, x1, y1 = box
    s = max(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    return im.crop((int(cx - s / 2), int(cy - s / 2), int(cx + s / 2), int(cy + s / 2)))


def rounded_mask(n, radius):
    m = Image.new("L", (n, n), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, n - 1, n - 1], radius=radius, fill=255)
    return m


src = Image.open(SRC).convert("RGBA")
logo = square_crop(src, BOX)
n = logo.size[0]
# the logo alone, transparent outside its rounded frame (top bar, banners)
cut = logo.copy()
cut.putalpha(rounded_mask(n, int(n * 0.085)))
cut.resize((256, 256), Image.LANCZOS).save(OUT + "logo_256.png")
cut.resize((512, 512), Image.LANCZOS).save(OUT + "logo_512.png")
# app icons: the frame fills the square on the source's own dark ground (stores round the corners)
full = Image.new("RGBA", logo.size, BG + (255,))
full.alpha_composite(cut)
for s in (1024, 256, 192):
    full.resize((s, s), Image.LANCZOS).convert("RGB").save(OUT + f"icon_{s}.png")
# Android adaptive icon: the medallion inside the safe zone on a flat background
fg = Image.new("RGBA", (432, 432), (0, 0, 0, 0))
m = cut.resize((280, 280), Image.LANCZOS)
fg.alpha_composite(m, (76, 76))
fg.save(OUT + "fg_432.png")
Image.new("RGB", (432, 432), BG).save(OUT + "bg_432.png")
# splash: the medallion on the boot colour
sp = Image.new("RGBA", (720, 720), (0, 0, 0, 0))
sp.alpha_composite(cut.resize((420, 420), Image.LANCZOS), (150, 150))
sp.save(OUT + "splash.png")
print("logo sizes written")
