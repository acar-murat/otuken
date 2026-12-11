"""Draws the textures of the home-screen podium (the Sun Dais) into assets/podium/.

Run from the project root:  python tools/podium_textures.py
Turquoise and gold after Göktürk and Kazakh/Kyrgyz felt and tile work: a sun with sixteen rays
in the middle, rings of Orkhon runes (Noto Sans Old Turkic, OFL), rhombus and ram's-horn bands.
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = "assets/podium"
FONT = "assets/fonts/NotoSansOldTurkic-Regular.ttf"
RUNES = "𐱅𐰭𐰼𐰃⁚𐰇𐱅𐰜𐰤⁚𐰴𐰍𐰣⁚"   # Tengri : Ötüken : kagan :
TURQ = (38, 170, 165)
TURQ_D = (18, 96, 100)
TURQ_L = (110, 220, 210)
GOLD = (214, 168, 74)
GOLD_D = (150, 108, 40)
STONE = (196, 188, 172)

random.seed(552)


def marble(size, base, dark, light, veins=40):
    """A turquoise stone with soft veins."""
    im = Image.new("RGB", (size, size), base)
    d = ImageDraw.Draw(im)
    for _ in range(veins):
        x, y = random.uniform(0, size), random.uniform(0, size)
        a = random.uniform(0, math.tau)
        pts = []
        for _s in range(30):
            pts.append((x, y))
            a += random.uniform(-0.35, 0.35)
            x += math.cos(a) * size / 40
            y += math.sin(a) * size / 40
        d.line(pts, fill=random.choice([dark, light]), width=random.randint(1, 3))
    im = im.filter(ImageFilter.GaussianBlur(size / 300))
    noise = Image.effect_noise((size, size), 18).convert("RGB")
    return Image.blend(im, noise, 0.06)


def ring(d, c, r0, r1, fill):
    d.ellipse([c - r1, c - r1, c + r1, c + r1], fill=fill)
    if r0 > 0:
        d.ellipse([c - r0, c - r0, c + r0, c + r0], fill=None)


def runes_round(im, c, r, size, colour, step_deg):
    font = ImageFont.truetype(FONT, size)
    i = 0
    a = 0.0
    while a < 360.0 - step_deg * 0.5:
        ch = RUNES[i % len(RUNES)]
        g = Image.new("RGBA", (size * 2, size * 2), (0, 0, 0, 0))
        ImageDraw.Draw(g).text((size, size), ch, font=font, fill=colour, anchor="mm")
        # upright for someone standing outside the dais: the foot of the letter faces out
        g = g.rotate(-a + 180.0, resample=Image.BICUBIC)
        rad = math.radians(a)
        x = c + math.sin(rad) * r
        y = c + math.cos(rad) * r
        im.alpha_composite(g, (int(x - size), int(y - size)))
        a += step_deg
        i += 1


def dais_top(n=1024):
    c = n / 2
    R = n / 2 - 2
    im = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    tq = marble(n, TURQ, TURQ_D, TURQ_L).convert("RGBA")
    st = marble(n, STONE, (160, 150, 135), (225, 220, 205), 25).convert("RGBA")

    def disc(r):
        m = Image.new("L", (n, n), 0)
        ImageDraw.Draw(m).ellipse([c - r, c - r, c + r, c + r], fill=255)
        return m

    def paste(src, r):
        im.paste(src, (0, 0), disc(r))

    def gold(r):
        paste(Image.new("RGBA", (n, n), GOLD + (255,)), r)

    gold(R)
    paste(tq, R * 0.965)
    runes_round(im, c, R * 0.885, int(n * 0.05), GOLD + (255,), 7.5)
    gold(R * 0.80)
    paste(st, R * 0.78)
    # a band of rhombi on the pale stone
    d = ImageDraw.Draw(im)
    for k in range(24):
        a = k * math.tau / 24
        cx, cy = c + math.sin(a) * R * 0.665, c + math.cos(a) * R * 0.665
        w, h = R * 0.07, R * 0.045
        ca, sa = math.cos(a), math.sin(a)
        pts = [(cx + sa * w, cy + ca * w), (cx + ca * h, cy - sa * h), (cx - sa * w, cy - ca * w), (cx - ca * h, cy + sa * h)]
        d.polygon(pts, fill=TURQ_D, outline=GOLD, width=3)
    gold(R * 0.55)
    paste(tq, R * 0.53)
    # the sun: sixteen rays, long and short in turn
    for k in range(16):
        a = k * math.tau / 16
        L = R * (0.5 if k % 2 == 0 else 0.4)
        wa = math.tau / 64
        pts = [(c + math.sin(a) * L, c + math.cos(a) * L),
               (c + math.sin(a + wa) * R * 0.19, c + math.cos(a + wa) * R * 0.19),
               (c + math.sin(a - wa) * R * 0.19, c + math.cos(a - wa) * R * 0.19)]
        d.polygon(pts, fill=GOLD, outline=GOLD_D)
    gold(R * 0.2)
    glow = Image.new("RGBA", (n, n), TURQ_L + (255,))
    paste(glow, R * 0.17)
    d = ImageDraw.Draw(im)
    d.ellipse([c - R * 0.08, c - R * 0.08, c + R * 0.08, c + R * 0.08], fill=(200, 255, 245))
    im.save(f"{OUT}/dais_top.png")


def band(w=1024, h=96):
    """The side of the top step: turquoise with a gold rhombus chain, gold edges."""
    im = marble(w, TURQ_D, (10, 60, 64), TURQ, 20).crop((0, 0, w, h)).convert("RGBA")
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, 8], fill=GOLD)
    d.rectangle([0, h - 9, w, h], fill=GOLD)
    step = w / 16
    for k in range(16):
        x = k * step + step / 2
        y = h / 2
        d.polygon([(x - step * 0.42, y), (x, y - h * 0.3), (x + step * 0.42, y), (x, y + h * 0.3)], outline=GOLD, width=4)
        d.polygon([(x - step * 0.14, y), (x, y - h * 0.1), (x + step * 0.14, y), (x, y + h * 0.1)], fill=GOLD)
    im.save(f"{OUT}/band.png")


def pillar(w=256, h=512):
    """A brazier pillar's face: turquoise with gold trim and a rhombus-and-horn ornament."""
    im = marble(h, TURQ, TURQ_D, TURQ_L, 15).crop((0, 0, w, h)).convert("RGBA")
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w - 1, h - 1], outline=GOLD, width=10)
    d.rectangle([18, 18, w - 19, h - 19], outline=GOLD_D, width=3)
    cx = w / 2
    for cy, s in ((h * 0.33, 1.0), (h * 0.67, 1.0)):
        for f in (1.0, 0.62, 0.28):
            r = w * 0.32 * s * f
            d.polygon([(cx, cy - r * 1.5), (cx + r, cy), (cx, cy + r * 1.5), (cx - r, cy)],
                      outline=GOLD, fill=None if f > 0.3 else GOLD, width=5)
    im.save(f"{OUT}/pillar.png")


def banner(name, emblem, w=256, h=640):
    """A hanging banner: turquoise cloth, gold border and fringe, an emblem in the middle."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    cloth = marble(h, TURQ, TURQ_D, TURQ_L, 10).crop((0, 0, w, h)).convert("RGBA")
    body = h - 90
    im.paste(cloth.crop((0, 0, w, body)), (0, 0))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w - 1, body], outline=GOLD, width=9)
    d.rectangle([16, 16, w - 17, body - 16], outline=GOLD_D, width=3)
    # rhombus chain along the bottom of the cloth
    for k in range(6):
        x = 21 + k * (w - 42) / 6 + (w - 42) / 12
        y = body - 42
        d.polygon([(x - 16, y), (x, y - 12), (x + 16, y), (x, y + 12)], fill=GOLD)
    # fringe: gold threads that end in a ragged line (transparent below)
    for x in range(4, w - 4, 7):
        L = random.randint(60, 86)
        d.line([(x, body), (x, body + L)], fill=GOLD if x % 14 else GOLD_D, width=4)
    ex, ey, er = w / 2, body * 0.42, w * 0.33
    if emblem == "star":   # eight-pointed star of two squares, a sun at its heart
        for rot in (0, 45):
            pts = []
            for k in range(4):
                a = math.radians(rot + 45 + k * 90)
                pts.append((ex + math.cos(a) * er, ey + math.sin(a) * er))
            d.polygon(pts, outline=GOLD, width=7)
        d.ellipse([ex - er * 0.35, ey - er * 0.35, ex + er * 0.35, ey + er * 0.35], fill=GOLD)
        d.ellipse([ex - er * 0.18, ey - er * 0.18, ex + er * 0.18, ey + er * 0.18], fill=TURQ_D)
    else:                  # the game's logo (rounded square) on a gold plate
        logo = Image.open("assets/app_icon/logo_512.png").convert("RGBA").resize((int(er * 2), int(er * 2)), Image.LANCZOS)
        d.rounded_rectangle([ex - er - 7, ey - er - 7, ex + er + 7, ey + er + 7], radius=int(er * 0.2), fill=GOLD)
        im.alpha_composite(logo, (int(ex - er), int(ey - er)))
    im.save(f"{OUT}/banner_{name}.png")


def flame(n=64):
    """A soft round puff for fire particles: white centre fading out (tinted by the particle)."""
    im = Image.new("RGBA", (n, n), (255, 255, 255, 0))
    px = im.load()
    for y in range(n):
        for x in range(n):
            r = math.hypot(x - n / 2 + 0.5, y - n / 2 + 0.5) / (n / 2)
            a = max(0.0, 1.0 - r) ** 1.6
            px[x, y] = (255, 255, 255, int(a * 255))
    im.save(f"{OUT}/flame.png")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    dais_top()
    band()
    pillar()
    banner("star", "star")
    banner("wolf", "wolf")
    flame()
    print("done")
