"""Design the three Ötüken maps on a 2 m grid (56 x 36 cells = 112 x 72 m), check them, and
print the rows for maps.gd plus a preview PNG.

Cells: '.' open, '#' tall stone wall (blocks sight), '=' low wall (cover), 'R' rock, 'B' balbal,
'T' tree (larch or birch), 'Y' ruined yurt (centre; 'y' the rest of its 3 x 3), 'C'/'c' broken cart
along x/z (its other cell '-'), 'W'/'w' overturned wagon along x/z (its other cell '+'), 'X' chests
and bales, 'k' small kit, 'K' big kit, 'S' spawn, 'F' flag, 'P' cart road (preview only).
Hills (x, z, radius, height in metres) are listed beside the grid and become kurgans in maps.gd.
Cell (c, r) has its centre at x = -56 + 2c + 1, z = -36 + 2r + 1.
"""
import sys, random, math
from collections import deque

W, H = 56, 36


class Grid:
    def __init__(self):
        self.g = [['.'] * W for _ in range(H)]
        self.hills = []

    def hill(self, x, z, rad, h):
        self.hills.append((x, z, rad, h))

    def trees(self, cells):
        for c, r in cells:
            self.put(c, r, 'T')

    def yurt(self, c, r):
        self.rect(c - 1, r - 1, c + 1, r + 1, 'y')
        self.put(c, r, 'Y')

    def tent(self, c, r):
        self.rect(c - 1, r - 1, c + 1, r + 1, 'y')
        self.put(c, r, 'U')

    def hut(self, c, r):
        self.rect(c, r, c + 1, r + 1, '_')
        self.put(c, r, 'H')

    def corral(self, c0, r0, c1, r1, gate):
        '''A wattle fence ring with one gap (c, r) to walk in.'''
        self.box(c0, r0, c1, r1, ':')
        self.put(gate[0], gate[1], '.')

    def cart(self, c, r, along_x=True):
        self.put(c, r, 'C' if along_x else 'c')
        self.put(c + 1, r, '-') if along_x else self.put(c, r + 1, '-')

    def wagon(self, c, r, along_x=True):
        self.put(c, r, 'W' if along_x else 'w')
        self.put(c + 1, r, '+') if along_x else self.put(c, r + 1, '+')

    def hill_height(self, x, z):
        h = 0.0
        for hx, hz, rad, hh in self.hills:
            d = math.hypot(x - hx, z - hz)
            if d < rad:
                h += hh * (0.5 + 0.5 * math.cos(math.pi * d / rad))
        return h

    def put(self, c, r, ch):
        if 0 <= c < W and 0 <= r < H:
            self.g[r][c] = ch

    def rect(self, c0, r0, c1, r1, ch='#'):
        for r in range(r0, r1 + 1):
            for c in range(c0, c1 + 1):
                self.put(c, r, ch)

    def box(self, c0, r0, c1, r1, ch='#'):
        self.rect(c0, r0, c1, r0, ch); self.rect(c0, r1, c1, r1, ch)
        self.rect(c0, r0, c0, r1, ch); self.rect(c1, r0, c1, r1, ch)

    def gap(self, c0, r0, c1, r1):
        self.rect(c0, r0, c1, r1, '.')

    def mirror_x(self):
        for r in range(H):
            for c in range(W // 2):
                self.g[r][W - 1 - c] = self.g[r][c]
        self.hills += [(-x, z, rad, h) for x, z, rad, h in self.hills if x != 0]

    def mirror_z(self):
        for r in range(H // 2):
            self.g[H - 1 - r] = list(self.g[r])
        self.hills += [(x, -z, rad, h) for x, z, rad, h in self.hills if z != 0]

    def carve_path(self, pts, half):
        """Clear a road (metres) of the given half width."""
        for r in range(H):
            for c in range(W):
                x, z = -56 + 2 * c + 1, -36 + 2 * r + 1
                if seg_dist(pts, x, z) < half and self.g[r][c] in '#=RB':
                    self.g[r][c] = '.'

    def rows(self):
        return [''.join(row) for row in self.g]


def seg_dist(pts, x, z):
    best = 1e9
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        dx, dz = bx - ax, bz - az
        t = max(0.0, min(1.0, ((x - ax) * dx + (z - az) * dz) / max(dx * dx + dz * dz, 1e-6)))
        best = min(best, math.hypot(x - ax - dx * t, z - az - dz * t))
    return best


def solid(ch):
    return ch in '#TYyWw+UH_'


def walk(ch):
    return ch not in '#=RBTYyCcWwX-+UH_:'


def check(name, g, spawns):
    rows = g.rows()
    hilltop = {(c, r) for r in range(H) for c in range(W) if g.hill_height(-56 + 2 * c + 1, -36 + 2 * r + 1) > 1.9}
    # connectivity from the first spawn
    sc, sr = spawns[0]
    seen = {(sc, sr)}
    q = deque([(sc, sr)])
    while q:
        c, r = q.popleft()
        for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c + dc, r + dr)
            if 0 <= n[0] < W and 0 <= n[1] < H and n not in seen and walk(rows[n[1]][n[0]]):
                seen.add(n)
                q.append(n)
    opens = [(c, r) for r in range(H) for c in range(W) if walk(rows[r][c])]
    cut = [p for p in opens if p not in seen]
    # loops: cycle rank of the open-cell graph, coarsened to 2x2 blocks (rooms count once)
    blocks = {}
    for c, r in opens:
        blocks[(c // 3, r // 3)] = True
    edges = 0
    for (bc, br) in blocks:
        for d in ((1, 0), (0, 1)):
            n = (bc + d[0], br + d[1])
            if n in blocks:
                # connected if any open cell pair crosses the boundary
                ok = False
                for i in range(3):
                    if d == (1, 0):
                        a, b = (bc * 3 + 2, br * 3 + i), (bc * 3 + 3, br * 3 + i)
                    else:
                        a, b = (bc * 3 + i, br * 3 + 2), (bc * 3 + i, br * 3 + 3)
                    if a in seen and b in seen:
                        ok = True
                if ok:
                    edges += 1
    loops = edges - len(blocks) + 1
    # sightlines: random pairs of open cells more than 40 m apart that can see each other
    random.seed(7)
    long_los = 0
    tries = 0
    for _ in range(20000):
        a = random.choice(opens); b = random.choice(opens)
        d = math.hypot((a[0] - b[0]) * 2, (a[1] - b[1]) * 2)
        if d <= 40:
            continue
        tries += 1
        n = int(d * 2)
        clear = True
        for i in range(1, n):
            t = i / n
            c = int(round(a[0] + (b[0] - a[0]) * t)); r = int(round(a[1] + (b[1] - a[1]) * t))
            if solid(rows[r][c]) or (c, r) in hilltop:
                clear = False
                break
        if clear:
            long_los += 1
    # spawn to spawn path length (metres)
    dist = {(sc, sr): 0}
    q = deque([(sc, sr)])
    while q:
        c, r = q.popleft()
        for dc, dr in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            n = (c + dc, r + dr)
            if n in seen and n not in dist:
                dist[n] = dist[(c, r)] + 1
                q.append(n)
    s2s = dist.get(spawns[1], -1) * 2
    print(f"{name}: unreachable={len(cut)} loops~{loops} long-sight={100.0 * long_los / max(tries, 1):.1f}% of >40 m pairs, spawn-to-spawn walk={s2s} m")
    return cut


def png(name, g, path):
    from PIL import Image, ImageDraw
    k = 12
    img = Image.new('RGB', (W * k, H * k), (120, 150, 80))
    d = ImageDraw.Draw(img)
    cols = {'#': (70, 60, 50), '=': (170, 150, 110), 'R': (120, 120, 125), 'B': (220, 220, 210), 'k': (240, 120, 120),
            'K': (255, 60, 60), 'S': (90, 140, 220), 'F': (255, 210, 60), 'T': (30, 90, 30), 'P': (200, 170, 120),
            'Y': (235, 225, 200), 'y': (200, 190, 165), 'C': (150, 95, 50), 'c': (150, 95, 50), '-': (150, 95, 50),
            'W': (110, 70, 40), 'w': (110, 70, 40), '+': (110, 70, 40), 'X': (190, 130, 60),
            'U': (250, 245, 230), 'H': (200, 160, 110), '_': (200, 160, 110), ':': (120, 90, 50), '*': (70, 110, 40),
            'A': (140, 80, 40), 'O': (60, 40, 30)}
    for r, row in enumerate(g.rows()):
        for c, ch in enumerate(row):
            hh = g.hill_height(-56 + 2 * c + 1, -36 + 2 * r + 1)
            if hh > 0.3 and ch == '.':
                v = int(min(hh, 3.0) / 3.0 * 70)
                d.rectangle([c * k, r * k, c * k + k - 1, r * k + k - 1], fill=(120 + v, 150 + v // 2, 80 - v // 3))
            if ch in cols:
                d.rectangle([c * k, r * k, c * k + k - 1, r * k + k - 1], fill=cols[ch])
    for i in range(0, W, 5):
        d.line([i * k, 0, i * k, 3], fill=(0, 0, 0))
    img.save(path)


# ------------------------------------------------------------------------- Ötüken (control)
def otuken():
    g = Grid()
    g.hill(-36.0, -24.0, 4.0, 2.2); g.hill(-20.0, 0.0, 3.5, 1.6)
    # Spawn camp: a laager of overturned wagons and a raided yurt, open toward the field.
    g.yurt(4, 11); g.wagon(7, 9); g.wagon(8, 13, False); g.put(8, 11, 'X')
    # Lane ridges instead of the old rammed-earth dividers: two grassy rises with larches on the
    # crests and a 7 m saddle between them.
    g.hill(-29.0, -16.0, 5.5, 2.8); g.hill(-12.0, -16.0, 4.5, 2.4)
    g.trees([(12, 9), (14, 10), (11, 11), (21, 9), (23, 10)])
    g.put(17, 10, 'R'); g.put(16, 8, 'X')
    # North ruin: the roofless stone hall stays (a landmark), more broken than before.
    g.box(16, 2, 23, 6); g.gap(16, 4, 16, 5); g.gap(19, 6, 21, 6); g.gap(23, 3, 23, 4); g.gap(19, 2, 19, 2)
    g.gap(16, 2, 17, 2)
    # A birch grove on the far flank and the old wall line as a broken fence of carts.
    g.trees([(10, 2), (12, 3), (9, 4), (11, 6), (13, 5)])
    g.cart(25, 4, False); g.put(12, 7, 'R'); g.put(25, 7, 'B')
    # Mid lane: a ruined yurt where the fortress gate stood, a burned caravan before the courtyard.
    g.yurt(14, 13)
    g.wagon(18, 13); g.cart(20, 11, False); g.put(17, 15, 'X'); g.put(19, 16, 'X')
    # Courtyard around the Kut Tree: a dry-stone ring with balbals at its corners.
    g.rect(22, 12, 24, 12, '='); g.rect(22, 13, 22, 14, '='); g.put(23, 13, 'B'); g.put(25, 15, 'X')
    g.put(20, 17, 'R'); g.put(11, 15, 'R'); g.put(17, 17, 'B')
    g.put(10, 7, 'k'); g.put(26, 3, 'K')
    # Herders' camp on the flank: a whole yurt, a ruined adobe hut, a wattle corral with the herd.
    g.tent(3, 3); g.hut(6, 1)
    g.corral(1, 6, 6, 9, (6, 7)); g.put(2, 7, 'A'); g.put(4, 8, 'A'); g.put(3, 7, 'O')
    for c, r in ((15, 15), (9, 14), (24, 9), (19, 8), (26, 14), (12, 16), (8, 6), (22, 1), (14, 7)):
        if g.g[r][c] == '.':
            g.put(c, r, '*')
    g.mirror_z()
    g.put(10, 29, '.'); g.put(10, 28, 'k'); g.put(10, 7, 'k')
    g.mirror_x()
    for c, r in ((3, 17), (3, 18), (52, 17), (52, 18)):
        g.put(c, r, 'S')
    return g


# ------------------------------------------------------------------------- Orhun (seize the tuğ)
def orhun():
    g = Grid()
    g.hill(0.0, 0.0, 4.4, 2.0); g.hill(-30.0, -27.0, 3.5, 2.0)
    # Khanate fortress: its stone walls stay (spawn at the back, the tuğ in the yard, three gates).
    g.rect(0, 9, 11, 9); g.rect(0, 26, 11, 26); g.rect(11, 9, 11, 26)
    g.gap(11, 15, 11, 20); g.gap(7, 9, 9, 9); g.gap(7, 26, 9, 26)
    g.rect(6, 14, 6, 15, '='); g.rect(6, 20, 6, 21, '=')
    g.put(9, 12, 'B'); g.put(9, 23, 'B')
    # Lane ridges with larch crests instead of the long dividers.
    g.hill(-36.0, -20.0, 5.0, 2.6); g.hill(-16.0, -21.0, 5.0, 2.6)
    g.trees([(13, 7), (15, 8), (22, 6), (24, 8)])
    g.put(19, 8, 'R')
    # The steles' ring around the central mound: balbal rows and low walls, no tall ring.
    g.rect(22, 12, 22, 14, '='); g.rect(22, 21, 22, 23, '=')
    for c in (24, 26):
        g.put(c, 11, 'B')
    g.put(22, 17, 'B'); g.trees([(24, 14), (25, 16)])
    # Before the fortress gate: an overturned wagon and spilled chests.
    g.wagon(15, 12, False); g.put(17, 15, 'X'); g.put(18, 17, 'R')
    # Flank: a herders' camp, two raided yurts, a cart and a birch stand.
    g.yurt(15, 3); g.tent(23, 3); g.hut(18, 4); g.cart(19, 1, False); g.trees([(11, 4), (12, 1), (27, 6)])
    g.put(20, 7, 'A'); g.put(17, 7, 'A'); g.put(21, 8, 'O'); g.rect(16, 6, 18, 6, ':')
    for c, r in ((14, 10), (20, 10), (26, 13), (13, 13), (25, 9), (9, 5)):
        if g.g[r][c] == '.':
            g.put(c, r, '*')
    g.put(13, 6, 'R'); g.put(19, 13, 'B'); g.put(16, 10, 'k'); g.put(26, 1, 'K')
    g.mirror_z()
    g.mirror_x()
    for c, r in ((2, 17), (2, 18), (53, 17), (53, 18)):
        g.put(c, r, 'S')
    g.put(6, 17, 'F'); g.put(49, 17, 'F')
    return g


# ------------------------------------------------------------------------- Ergenekon (escort)
ERG_PATH = [(-48.0, 0.0), (-36.0, -12.0), (-20.0, -12.0), (-10.0, 6.0), (6.0, 6.0), (16.0, -10.0), (32.0, -10.0), (40.0, 4.0), (48.0, 0.0)]


def along(pts, x, z):
    """Distance to the polyline and the arc length of the nearest point."""
    best, best_t, run = 1e9, 0.0, 0.0
    for (ax, az), (bx, bz) in zip(pts, pts[1:]):
        dx, dz = bx - ax, bz - az
        l = math.hypot(dx, dz)
        t = max(0.0, min(1.0, ((x - ax) * dx + (z - az) * dz) / max(l * l, 1e-6)))
        d = math.hypot(x - ax - dx * t, z - az - dz * t)
        if d < best:
            best, best_t = d, run + t * l
        run += l
    return best, best_t


def ergenekon():
    g = Grid()
    for x, z, rad, h in ((-6.0, -22.0, 4.0, 2.5), (14.0, 20.0, 4.5, 3.0), (-30.0, 20.0, 3.5, 2.0)):
        g.hill(x, z, rad, h)
    for r in range(H):
        for c in range(W):
            x, z = -56 + 2 * c + 1, -36 + 2 * r + 1
            d, t = along(ERG_PATH, x, z)
            # The pass: crags line the road in short stretches with wide breaks for the side ways.
            if 6.0 < d < 8.2 and (t % 18.0) > 8.0:
                g.put(c, r, '#')
            # Outside it, a band of wooded slopes instead of a second rock wall.
            elif 13.0 < d < 17.0 and (t % 8.0) < 4.0 and (c + r) % 2 == 0 and 1 < r < H - 2:
                g.put(c, r, 'T')
    # Hills along the outer band so the flank routes rise and fall.
    for (x, z, rad, h) in ((-44.0, -24.0, 5.0, 2.6), (-24.0, -28.0, 5.0, 2.4), (-24.0, 6.0, 5.0, 2.6), (24.0, 22.0, 5.0, 2.4),
                           (24.0, -26.0, 5.0, 2.6), (44.0, 20.0, 5.0, 2.4), (0.0, 22.0, 4.0, 2.0)):
        g.hill(x, z, rad, h)
    # Gate towers at the stops squeeze the road to 6 m.
    for (x, z) in ((-20.0, -12.0), (6.0, 6.0), (32.0, -10.0)):
        c, r = int((x + 56) // 2), int((z + 36) // 2)
        g.rect(c - 1, r - 4, c, r - 3); g.rect(c - 1, r + 3, c, r + 4)
    # A plundered caravan strung along the road: carts, a wagon, chests.
    g.cart(10, 7, False); g.put(13, 13, 'X'); g.wagon(19, 15); g.cart(30, 19); g.put(33, 18, 'X')
    g.wagon(40, 16, False); g.cart(45, 21); g.put(24, 9, 'X')
    # Ruined camps off the road.
    g.yurt(8, 26); g.yurt(30, 29); g.tent(26, 3); g.hut(33, 28)
    g.corral(3, 29, 9, 33, (9, 31)); g.put(5, 30, 'A'); g.put(7, 32, 'A'); g.put(5, 32, 'O'); g.put(7, 30, 'O')
    g.put(23, 2, 'A'); g.put(29, 4, 'O')
    for c, r in ((16, 25), (36, 22), (44, 26), (12, 20), (48, 9), (18, 5), (38, 3), (2, 22), (52, 26)):
        if g.g[r][c] == '.':
            g.put(c, r, '*')
    g.put(12, 10, 'B'); g.put(38, 10, 'R'); g.put(26, 22, 'B'); g.put(21, 24, 'R'); g.put(46, 13, 'R')
    g.rect(14, 18, 15, 18, '=')
    g.put(4, 12, 'k'); g.put(22, 12, 'K'); g.put(36, 26, 'k'); g.put(46, 19, 'k')
    # Camps stay clear.
    for (sx, sz) in ((-50.0, 0.0), (50.0, 0.0)):
        for r in range(H):
            for c in range(W):
                if math.hypot(-56 + 2 * c + 1 - sx, -36 + 2 * r + 1 - sz) < 7.0:
                    g.put(c, r, '.')
    # Keep the road itself open (the cart must pass).
    for r in range(H):
        for c in range(W):
            if along(ERG_PATH, -56 + 2 * c + 1, -36 + 2 * r + 1)[0] < 2.6 and g.g[r][c] not in '.#':
                g.put(c, r, '.')
    for c, r in ((3, 17), (3, 18), (52, 17), (52, 18)):
        g.put(c, r, 'S')
    for (x, z) in ERG_PATH:
        c, r = int((x + 56) // 2), int((z + 36) // 2)
        if g.g[r][c] == '.':
            g.put(c, r, 'P')
    return g


if __name__ == '__main__':
    out = sys.argv[1]
    for name, fn in (('otuken', otuken), ('orhun', orhun), ('ergenekon', ergenekon)):
        g = fn()
        check(name, g, [(3, 17), (52, 17)])
        png(name, g, f"{out}/{name}.png")
        with open(f"{out}/{name}.txt", 'w') as f:
            f.write('\n'.join(g.rows()))
            f.write('\nHILLS ' + ', '.join(f"Vector4({x:.1f}, {z:.1f}, {rad:.1f}, {h:.1f})" for x, z, rad, h in g.hills))
