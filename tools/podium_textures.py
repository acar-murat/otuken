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


def spiral(d, cx, cy, r, turns, sign, colour, width):
    """A ram's-horn curl (koshkar muyuz): an Archimedean spiral winding in."""
    pts = []
    steps = int(60 * turns)
    for k in range(steps + 1):
        t = k / steps
        a = sign * t * turns * math.tau
        rr = r * (1.0 - t * 0.85)
        pts.append((cx + math.cos(a) * rr * sign, cy - math.sin(a) * rr))
    d.line(pts, fill=colour, width=width, joint="curve")


def horns(d, cx, cy, s, colour, width):
    """A pair of ram's horns facing each other over a small stem: the commonest Turkic felt motif."""
    d.line([(cx, cy + s * 0.9), (cx, cy - s * 0.1)], fill=colour, width=width)
    for sign in (-1, 1):
        d.arc([cx - s * 1.1 if sign < 0 else cx, cy - s * 0.9, cx if sign < 0 else cx + s * 1.1, cy + s * 0.2],
              200 if sign < 0 else 270, 340 if sign < 0 else 50 + 360, fill=colour, width=width)
        spiral(d, cx + sign * s * 1.05, cy - s * 0.05, s * 0.45, 1.3, sign, colour, width)


def kut_tree(d, cx, cy, s, colour):
    """The Kut tree (tree of life): roots, a stout trunk forking into branches, and a full round
    crown of leaves with the sun and the moon on either side, as on Altai shaman drums."""
    rnd = random.Random(7)
    w = max(4, int(s * 0.07))
    top = cy - s * 0.25
    d.polygon([(cx - w * 1.4, cy + s * 0.85), (cx + w * 1.4, cy + s * 0.85), (cx + w * 0.7, top), (cx - w * 0.7, top)], fill=colour)
    for sign in (-1, 1):   # roots
        pts = [(cx + sign * s * 0.55 * t, cy + s * (0.85 + 0.18 * math.sin(t * math.pi))) for t in [j / 12 for j in range(13)]]
        d.line(pts, fill=colour, width=w, joint="curve")
    crown = (cx, cy - s * 0.55)
    cr = s * 0.62
    for k in range(7):   # branches fanning from the fork into the crown
        a = math.radians(-160 + k * 23.3)
        ex, ey = crown[0] + math.cos(a) * cr * 0.8, crown[1] + math.sin(a) * cr * 0.8
        d.line([(cx, top), ((cx + ex) / 2, (top + ey) / 2 + 6), (ex, ey)], fill=colour, width=max(3, w - 1), joint="curve")
    for _ in range(110):   # leaves: a full round crown
        a = rnd.uniform(0, math.tau)
        r = cr * math.sqrt(rnd.uniform(0.15, 1.0))
        lx, ly = crown[0] + math.cos(a) * r, crown[1] + math.sin(a) * r * 0.85
        ang = rnd.uniform(0, math.tau)
        L, W = s * 0.09, s * 0.045
        ca, sa = math.cos(ang), math.sin(ang)
        d.polygon([(lx + ca * L, ly + sa * L), (lx - sa * W, ly + ca * W), (lx - ca * L, ly - sa * L), (lx + sa * W, ly - ca * W)], fill=colour)
    # sun (left) and crescent moon (right) above the crown
    sx, sy = cx - s * 1.08, cy - s * 0.55
    d.ellipse([sx - s * 0.13, sy - s * 0.13, sx + s * 0.13, sy + s * 0.13], fill=colour)
    for k in range(10):
        a = k * math.tau / 10
        d.line([(sx + math.cos(a) * s * 0.17, sy + math.sin(a) * s * 0.17), (sx + math.cos(a) * s * 0.24, sy + math.sin(a) * s * 0.24)], fill=colour, width=3)
    mx, my = cx + s * 1.08, cy - s * 0.55
    d.ellipse([mx - s * 0.15, my - s * 0.15, mx + s * 0.15, my + s * 0.15], fill=colour)
    d.ellipse([mx - s * 0.08, my - s * 0.17, mx + s * 0.2, my + s * 0.11], fill=TURQ)


def banner(name, emblem, w=384, h=960):
    """A hanging banner, after the reference: turquoise cloth with folds, a gold frame with a rhombus
    chain, ram's horns along the top, the emblem in a gold lozenge, Orkhon runes, a pointed hem with
    a gold fringe and beaded tassels."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    body = int(h * 0.84)          # where the cloth's straight sides end
    tip = int(h * 0.9)            # the points of the hem
    cloth = marble(h, TURQ, TURQ_D, TURQ_L, 10).crop((0, 0, w, h)).convert("RGBA")
    # folds: soft light and dark vertical bands, and a darker foot
    shade = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shade)
    for x in range(w):
        f = math.sin(x / w * math.tau * 2.5 + 0.6)
        sd.line([(x, 0), (x, h)], fill=(255, 255, 255, int(22 * f)) if f > 0 else (0, 0, 0, int(-40 * f)))
    for y in range(h):
        sd.line([(0, y), (w, y)], fill=(0, 0, 0, int(60 * (y / h) ** 2)))
    cloth = Image.alpha_composite(cloth, shade)
    # the cloth's outline: straight sides, a hem of three points
    mask = Image.new("L", (w, h), 0)
    hem = [(0, 0), (w, 0), (w, body), (w * 5 / 6, tip), (w * 4 / 6, body), (w / 2, tip), (w * 2 / 6, body), (w / 6, tip), (0, body)]
    ImageDraw.Draw(mask).polygon(hem, fill=255)
    im.paste(cloth, (0, 0), mask)
    d = ImageDraw.Draw(im)
    # fringe and tassels first, hanging from the hem
    for i in range(0, w, 6):
        x = i + 3
        seg = min(range(3), key=lambda k: abs(x - (w / 6 + k * w / 3)))
        px = w / 6 + seg * w / 3
        y0 = tip - abs(x - px) / (w / 6) * (tip - body)
        L = 30 + 10 * math.sin(i * 0.7)
        d.line([(x, y0), (x, y0 + L)], fill=GOLD if (i // 6) % 2 else GOLD_D, width=3)
    for k in range(3):
        px = w / 6 + k * w / 3
        d.line([(px, tip), (px, tip + 62)], fill=GOLD, width=6)
        d.ellipse([px - 11, tip + 14, px + 11, tip + 36], fill=TURQ, outline=GOLD, width=3)   # bead
        d.polygon([(px - 14, tip + 44), (px + 14, tip + 44), (px + 20, h - 4), (px - 20, h - 4)], fill=GOLD_D)
        for j in range(-18, 19, 5):
            d.line([(px + j * 0.7, tip + 46), (px + j, h - 4)], fill=GOLD, width=2)
    # gold edge along the outline
    d.line(hem + [hem[0]], fill=GOLD, width=10, joint="curve")
    # border band with a rhombus chain, inside the edge
    m = 14
    bw = 26
    d.rectangle([m, m, w - m, body - 8], outline=GOLD_D, width=3)
    d.rectangle([m + bw, m + bw + 70, w - m - bw, body - 8 - bw], outline=GOLD, width=3)
    for y in range(m + 18, body - 20, 26):
        for x in (m + bw / 2 + 1, w - m - bw / 2 - 1):
            d.polygon([(x, y - 9), (x + 7, y), (x, y + 9), (x - 7, y)], fill=GOLD)
    # top header: ram's horns between two gold lines
    hy0, hy1 = m + 6, m + bw + 64
    d.rectangle([m + bw, hy0 + 4, w - m - bw, hy1], fill=TURQ_D)
    d.line([(m + bw, hy1), (w - m - bw, hy1)], fill=GOLD, width=4)
    for k, cx in enumerate((w * 0.3, w * 0.7)):
        horns(d, cx, (hy0 + hy1) / 2 + 6, 24, GOLD, 5)
    d.polygon([(w / 2, hy0 + 20), (w / 2 + 12, (hy0 + hy1) / 2 + 4), (w / 2, hy1 - 12), (w / 2 - 12, (hy0 + hy1) / 2 + 4)], fill=GOLD)
    # the emblem inside a gold lozenge
    ex, ey = w / 2, h * 0.36
    R = w * 0.4
    for g, col, wd in ((0, GOLD, 8), (14, GOLD_D, 3)):
        r = R - g
        d.polygon([(ex, ey - r * 1.3), (ex + r, ey), (ex, ey + r * 1.3), (ex - r, ey)], outline=col, width=wd)
    for sx, sy in ((ex, ey - R * 1.3), (ex + R, ey), (ex, ey + R * 1.3), (ex - R, ey)):
        d.ellipse([sx - 9, sy - 9, sx + 9, sy + 9], fill=TURQ_L, outline=GOLD, width=3)
    if emblem == "tree":
        kut_tree(d, ex, ey + 18, R * 0.62, GOLD)
    else:   # the game's logo (rounded square) on a gold plate
        er = R * 0.52
        logo = Image.open("assets/app_icon/logo_512.png").convert("RGBA").resize((int(er * 2), int(er * 2)), Image.LANCZOS)
        d.rounded_rectangle([ex - er - 6, ey - er - 6, ex + er + 6, ey + er + 6], radius=int(er * 0.2), fill=GOLD)
        im.alpha_composite(logo, (int(ex - er), int(ey - er)))
        d = ImageDraw.Draw(im)
    # Ötüken in Orkhon runes, between two rows of rhombi
    ry = h * 0.635
    font = ImageFont.truetype(FONT, 46)
    d.text((w / 2, ry), "𐰇𐱅𐰜𐰤", font=font, fill=GOLD, anchor="mm")
    for row in (ry - 40, ry + 40):
        for k in range(7):
            x = w * 0.2 + k * w * 0.6 / 6
            d.polygon([(x - 9, row), (x, row - 6), (x + 9, row), (x, row + 6)], fill=GOLD)
    # a band of triangles above the hem
    ty = body - 8 - bw - 34
    for k in range(10):
        x0 = m + bw + 4 + k * (w - 2 * (m + bw) - 8) / 10
        x1 = x0 + (w - 2 * (m + bw) - 8) / 10
        d.polygon([(x0, ty + 26), ((x0 + x1) / 2, ty), (x1, ty + 26)], fill=GOLD if k % 2 else GOLD_D)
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
    banner("tree", "tree")
    banner("wolf", "wolf")
    flame()
    print("done")
