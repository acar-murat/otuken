"""Builds assets/fonts/OtukenOrkhon-Display.ttf, Ötüken's own display face.

A tall, narrow, monoline capital alphabet drawn from straight chisel strokes: every curve is a
45-degree chamfer, every stroke end is cut with a small fork, cap height is uniform. Latin A-Z with
the Turkish letters (Ö Ü Ç Ş Ğ İ, and dotless I), digits and common punctuation, plus the real Orkhon
runes (U+10C00 block) taken from Noto Sans Old Turkic (SIL OFL) and scaled to the same cap height.
Lowercase maps to the capitals (i -> İ, ı -> I), so it is a display face for titles only.

Needs: pip install fonttools shapely
Run:   python tools/font/build_orkhon_display.py
"""
import os
import sys
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont
from shapely.geometry import LineString, Polygon, MultiPolygon, box
from shapely.ops import unary_union
from shapely import affinity

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "assets", "fonts", "OtukenOrkhon-Display.ttf")
RUNES = os.path.join(ROOT, "assets", "fonts", "NotoSansOldTurkic-Regular.ttf")

U = 50          # font units per grid step; cap height 14 steps = 700
STROKE = 2.1    # stroke width in grid steps (medium-bold)
SIDE = 1.1      # side bearing in grid steps
UPM = 1000
CAP = 14

# Glyphs as polylines on a grid: x 0..width, y 0..14 (cap height). Curves are 45-degree chamfers.
OVAL = [(1.5, 0), (4.5, 0), (6, 1.5), (6, 12.5), (4.5, 14), (1.5, 14), (0, 12.5), (0, 1.5), (1.5, 0)]
G = {
    "A": (6, [[(0, 0), (0, 11), (3, 14), (6, 11), (6, 0)], [(0, 6.5), (6, 6.5)]]),
    "B": (6, [[(0, 0), (0, 14), (4.5, 14), (6, 12.5), (6, 9), (4.5, 7.5), (0, 7.5)],
              [(4.5, 7.5), (6, 6), (6, 1.5), (4.5, 0), (0, 0)]]),
    "C": (6, [[(6, 12), (4, 14), (1.5, 14), (0, 12.5), (0, 1.5), (1.5, 0), (4, 0), (6, 2)]]),
    "D": (6, [[(0, 0), (0, 14), (3.5, 14), (6, 11.5), (6, 2.5), (3.5, 0), (0, 0)]]),
    "E": (5.5, [[(5.5, 14), (0, 14), (0, 0), (5.5, 0)], [(0, 7.3), (4.2, 7.3)]]),
    "F": (5.5, [[(5.5, 14), (0, 14), (0, 0)], [(0, 7.3), (4.2, 7.3)]]),
    "G": (6, [[(6, 12), (4, 14), (1.5, 14), (0, 12.5), (0, 1.5), (1.5, 0), (4.5, 0), (6, 1.5), (6, 6.5), (3.2, 6.5)]]),
    "H": (6, [[(0, 0), (0, 14)], [(6, 0), (6, 14)], [(0, 7.3), (6, 7.3)]]),
    "I": (0, [[(0, 0), (0, 14)]]),
    "J": (5.5, [[(5.5, 14), (5.5, 1.5), (4, 0), (1.5, 0), (0, 1.5), (0, 3.5)]]),
    "K": (6, [[(0, 0), (0, 14)], [(6, 14), (0, 7.3)], [(1.8, 9.3), (6, 0)]]),
    "L": (5.5, [[(0, 14), (0, 0), (5.5, 0)]]),
    "M": (7, [[(0, 0), (0, 14), (3.5, 8.5), (7, 14), (7, 0)]]),
    "N": (6, [[(0, 0), (0, 14), (6, 0), (6, 14)]]),
    "O": (6, [OVAL]),
    "P": (6, [[(0, 0), (0, 14), (4.5, 14), (6, 12.5), (6, 8.5), (4.5, 7), (0, 7)]]),
    "Q": (6, [OVAL, [(3.6, 3), (6.6, -1.4)]]),
    "R": (6, [[(0, 0), (0, 14), (4.5, 14), (6, 12.5), (6, 8.5), (4.5, 7), (0, 7)], [(2.6, 7), (6, 0)]]),
    "S": (6, [[(6, 12), (4, 14), (1.5, 14), (0, 12.5), (0, 9.4), (6, 4.6), (6, 1.5), (4.5, 0), (2, 0), (0, 2)]]),
    "T": (6, [[(0, 14), (6, 14)], [(3, 14), (3, 0)]]),
    "U": (6, [[(0, 14), (0, 1.5), (1.5, 0), (4.5, 0), (6, 1.5), (6, 14)]]),
    "V": (6, [[(0, 14), (3, 0), (6, 14)]]),
    "W": (8, [[(0, 14), (2, 0), (4, 9), (6, 0), (8, 14)]]),
    "X": (6, [[(0, 14), (6, 0)], [(0, 0), (6, 14)]]),
    "Y": (6, [[(0, 14), (3, 7.5), (6, 14)], [(3, 7.5), (3, 0)]]),
    "Z": (6, [[(0, 14), (6, 14), (0, 0), (6, 0)]]),
    "0": (6, [OVAL, [(1.2, 3), (4.8, 11)]]),
    "1": (4, [[(0.5, 11.5), (3, 14), (3, 0)], [(0.5, 0), (4, 0)]]),
    "2": (6, [[(0, 12), (2, 14), (4.5, 14), (6, 12.5), (6, 9), (0, 2.5), (0, 0), (6, 0)]]),
    "3": (6, [[(0, 14), (6, 14), (2.8, 8.3), (4.5, 8.3), (6, 6.8), (6, 1.5), (4.5, 0), (1.5, 0), (0, 1.5)]]),
    "4": (6, [[(4.5, 0), (4.5, 14), (0, 4.5), (6, 4.5)]]),
    "5": (6, [[(6, 14), (0.5, 14), (0, 7.8), (4.5, 7.8), (6, 6.3), (6, 1.5), (4.5, 0), (1.5, 0), (0, 1.5)]]),
    "6": (6, [[(5, 14), (1.5, 14), (0, 12.5), (0, 1.5), (1.5, 0), (4.5, 0), (6, 1.5), (6, 6), (4.5, 7.5), (0, 7.5)]]),
    "7": (6, [[(0, 14), (6, 14), (2, 0)]]),
    "8": (6, [[(1.5, 7.5), (0, 9), (0, 12.5), (1.5, 14), (4.5, 14), (6, 12.5), (6, 9), (4.5, 7.5), (1.5, 7.5),
               (0, 6), (0, 1.5), (1.5, 0), (4.5, 0), (6, 1.5), (6, 6), (4.5, 7.5)]]),
    "9": (6, [[(1, 0), (4.5, 0), (6, 1.5), (6, 12.5), (4.5, 14), (1.5, 14), (0, 12.5), (0, 8), (1.5, 6.5), (6, 6.5)]]),
    "-": (4, [[(0, 6.5), (4, 6.5)]]),
    ".": (0, [[(0, 0), (0, 1.2)]]),
    ",": (0.8, [[(0.8, 1.2), (0.8, 0), (0, -1.6)]]),
    ":": (0, [[(0, 0), (0, 1.2)], [(0, 7), (0, 8.2)]]),
    "'": (0, [[(0, 14), (0, 11)]]),
    "!": (0, [[(0, 14), (0, 4)], [(0, 0), (0, 1.2)]]),
    "?": (5.5, [[(0, 12), (2, 14), (4, 14), (5.5, 12.5), (5.5, 9.5), (2.7, 6.5), (2.7, 4)], [(2.7, 0), (2.7, 1.2)]]),
    "/": (5, [[(0, 0), (5, 14)]]),
    "+": (5, [[(0, 6.5), (5, 6.5)], [(2.5, 4), (2.5, 9)]]),
    "·": (0, [[(0, 6.5), (0, 7.7)]]),
    "(": (2.5, [[(2.5, 15), (0, 12.5), (0, 1.5), (2.5, -1)]]),
    ")": (2.5, [[(0, 15), (2.5, 12.5), (2.5, 1.5), (0, -1)]]),
    "&": (6.5, [[(6.5, 0), (0.5, 9), (0.5, 12.5), (2, 14), (3.5, 14), (5, 12.5), (5, 10.5), (0, 5.5), (0, 1.5),
                 (1.5, 0), (3.5, 0), (6, 4)]]),
    "%": (6, [[(0, 0), (6, 14)], [(0, 14), (0, 10.5)], [(6, 0), (6, 3.5)]]),
}
# Turkish letters: marks above the cap height and below the baseline, cut the same way
DOTS2 = [[(1.2, 15.6), (1.2, 17.2)], [(4.8, 15.6), (4.8, 17.2)]]
MARKS = {
    "Ö": ("O", DOTS2), "Ü": ("U", DOTS2),
    "İ": ("I", [[(0, 15.6), (0, 17.2)]]),
    "Ğ": ("G", [[(1.4, 17.4), (3, 15.8), (4.6, 17.4)]]),
    "Ç": ("C", [[(3, 0), (3, -1.4), (1.6, -2.8)]]),
    "Ş": ("S", [[(3, 0), (3, -1.4), (1.6, -2.8)]]),
}
# Letters open at the sides sit closer to their neighbours: (left, right) in grid steps taken off
TIGHT = {"T": (1.0, 1.0), "Y": (0.7, 0.7), "V": (0.5, 0.5), "W": (0.4, 0.4), "A": (0.2, 0.2), "L": (0, 1.0),
         "7": (0, 0.6), "\u0130": (0, 0)}
LOWER = {c.lower(): c for c in "ABCDEFGHJKLMNOPQRSTUVWXYZÖÜĞÇŞ"}
LOWER["i"] = "İ"
LOWER["ı"] = "I"


def stroke(lines):
    """Polylines -> one chisel-cut shape: mitred joins, flat ends with a small fork notch."""
    w = STROKE
    parts = []
    notches = []
    for pts in lines:
        line = LineString(pts)
        parts.append(line.buffer(w / 2, cap_style="flat", join_style="mitre", mitre_limit=1.6))   # sharp joins are bevelled: a chisel cut, never a spike past the cap height
        if pts[0] == pts[-1] or line.length < 2.5:
            continue   # a closed loop has no ends; dots and short marks stay solid
        for a, b in ((pts[0], pts[1]), (pts[-1], pts[-2])):
            # a V notch cut into the end: the forked terminal of a chisel stroke
            dx, dy = a[0] - b[0], a[1] - b[1]
            n = (dx * dx + dy * dy) ** 0.5
            if n == 0:
                continue
            ux, uy = dx / n, dy / n
            px, py = -uy, ux
            depth = w * 0.42
            half = w * 0.22
            notches.append(Polygon([(a[0] + ux * 0.05 + px * half, a[1] + uy * 0.05 + py * half),
                                    (a[0] - ux * depth, a[1] - uy * depth),
                                    (a[0] + ux * 0.05 - px * half, a[1] + uy * 0.05 - py * half)]))
    shape = unary_union(parts)
    if notches:
        shape = shape.difference(unary_union(notches))
    return shape


def draw_shape(shape, pen, dx):
    polys = list(shape.geoms) if isinstance(shape, MultiPolygon) else [shape]
    for poly in polys:
        poly = poly.simplify(0.01)
        rings = [(poly.exterior, True)] + [(r, False) for r in poly.interiors]
        for ring, outer in rings:
            pts = list(ring.coords)[:-1]
            # TrueType: outer contours clockwise, holes counter-clockwise
            ccw = ring.is_ccw
            if (outer and ccw) or (not outer and not ccw):
                pts.reverse()
            pen.moveTo((round((pts[0][0] + dx) * U), round(pts[0][1] * U)))
            for p in pts[1:]:
                pen.lineTo((round((p[0] + dx) * U), round(p[1] * U)))
            pen.closePath()


def main():
    glyphs = {}
    advances = {}
    cmap = {}
    order = [".notdef", "space"]
    pen = TTGlyphPen(None)
    glyphs[".notdef"] = pen.glyph()
    advances[".notdef"] = (300, 0)
    glyphs["space"] = TTGlyphPen(None).glyph()
    advances["space"] = (int(5.0 * U), 0)
    cmap[0x20] = "space"
    cmap[0xA0] = "space"

    def add(ch, width, lines, extra=()):
        name = "uni%04X" % ord(ch)
        shape = stroke(lines)
        if ch not in "Q,()":   # square the ends of diagonals off at the baseline and cap height
            shape = shape.intersection(box(-5, 0, 30, CAP))
        if extra:
            shape = unary_union([shape, stroke(extra)])
        left, right = SIDE - TIGHT.get(ch, (0, 0))[0], SIDE - TIGHT.get(ch, (0, 0))[1]
        pen = TTGlyphPen(None)
        draw_shape(shape, pen, left + STROKE / 2)
        glyphs[name] = pen.glyph()
        advances[name] = (int(round((width + STROKE + left + right) * U)), int(round(left * U)))
        order.append(name)
        cmap[ord(ch)] = name
        return name

    for ch, (w, lines) in G.items():
        add(ch, w, lines)
    for ch, (base, extra) in MARKS.items():
        w, lines = G[base]
        if base == "I":
            extra = [[(0, 15.6), (0, 17.2)]]
        add(ch, w, lines, extra)
    for lo, up in LOWER.items():
        cmap[ord(lo)] = "uni%04X" % ord(up)

    # The Orkhon runes, from Noto Sans Old Turkic, scaled to this cap height and thickened a little
    src = TTFont(RUNES)
    sset = src.getGlyphSet()
    scmap = src.getBestCmap()
    s_upm = src["head"].unitsPerEm
    caps = [g for cp, g in scmap.items() if 0x10C00 <= cp <= 0x10C48]
    ys = []
    for g in caps:
        gl = src["glyf"][g]
        if hasattr(gl, "yMax") and gl.numberOfContours:
            ys.append(gl.yMax)
    rune_h = sorted(ys)[len(ys) // 2] if ys else s_upm * 0.7
    k = (CAP * U) / rune_h
    for cp, g in sorted(scmap.items()):
        if not (0x10C00 <= cp <= 0x10C48):
            continue
        name = "u%05X" % cp
        pen = TTGlyphPen(None)
        sset[g].draw(TransformPen(pen, (k, 0, 0, k, 0, 0)))
        glyphs[name] = pen.glyph()
        adv = int(src["hmtx"][g][0] * k)
        advances[name] = (adv, int(src["hmtx"][g][1] * k))
        order.append(name)
        cmap[cp] = name

    fb = FontBuilder(UPM, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(advances)
    fb.setupHorizontalHeader(ascent=900, descent=-220)
    fb.setupNameTable({
        "familyName": "Otuken Orkhon",
        "styleName": "Display",
        "copyright": "Copyright 2026 the Ötüken project. Runes from Noto Sans Old Turkic (Google, SIL OFL 1.1).",
        "licenseDescription": "This Font Software is licensed under the SIL Open Font License, Version 1.1.",
        "licenseInfoURL": "https://openfontlicense.org",
    })
    fb.setupOS2(sTypoAscender=900, sTypoDescender=-220, usWinAscent=950, usWinDescent=250,
                sCapHeight=CAP * U, sxHeight=CAP * U, achVendID="OTKN")
    fb.setupPost()
    fb.save(OUT)
    print("wrote", OUT, len(order), "glyphs")


if __name__ == "__main__":
    sys.exit(main())
