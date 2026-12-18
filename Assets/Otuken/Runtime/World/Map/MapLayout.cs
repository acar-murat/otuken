using System;
using System.Collections.Generic;

namespace Otuken.World
{
    public enum WallKind { Tall, Low, Fence, Cart, Wagon, Hut, Crates }
    public enum ObstacleKind { Balbal, Rock, Larch, Birch, RuinedYurt, Yurt, KutTree }

    /// <summary>A box: centre, length along its direction, height, thickness. Dir 0 = along +x, 90 = along +z.</summary>
    public struct WallDef
    {
        public float X, Z, Length, DirDeg, Height, Thick;
        public WallKind Kind;
        public WallDef(float x, float z, float len, float dir, float h, float t, WallKind k)
        { X = x; Z = z; Length = len; DirDeg = dir; Height = h; Thick = t; Kind = k; }
        public bool IsStone => Kind == WallKind.Tall || Kind == WallKind.Low;
    }

    /// <summary>A round obstacle (vertical cylinder collider, SPEC 6.4.2).</summary>
    public struct ObstacleDef
    {
        public float X, Z, Radius;
        public ObstacleKind Kind;
        public ObstacleDef(float x, float z, float r, ObstacleKind k) { X = x; Z = z; Radius = r; Kind = k; }

        /// <summary>Collider height and centre height above the ground, from the SPEC 6.4.2 table.</summary>
        public void Collider(out float height, out float centreY)
        {
            switch (Kind)
            {
                case ObstacleKind.Rock: height = 3.0f; centreY = 0.4f; break;
                case ObstacleKind.Balbal: height = 2.4f; centreY = 0.6f; break;
                case ObstacleKind.RuinedYurt: height = 3.0f; centreY = 0.5f; break;
                case ObstacleKind.Yurt: height = 4.0f; centreY = 0.8f; break;
                case ObstacleKind.KutTree: height = 3.0f; centreY = 1.0f; break;
                default: height = 6.0f; centreY = 2.0f; break;   // trees
            }
        }
    }

    public struct KitDef { public float X, Z; public bool Big; public KitDef(float x, float z, bool big) { X = x; Z = z; Big = big; } }
    public struct HerdDef { public float X, Z; public bool Cow; public HerdDef(float x, float z, bool cow) { X = x; Z = z; Cow = cow; } }

    /// <summary>
    /// What a 56 x 36 map grid holds (SPEC 6.4): merged walls, wrecks, round obstacles, kits, herd and bushes.
    /// Port of Godot's Maps.layout() and _wall_rects(). Engine-free.
    /// </summary>
    public sealed class MapLayout
    {
        public const float Cell = 2f, Tall = 3.2f, Low = 1.1f;

        public readonly List<WallDef> Walls = new List<WallDef>();
        public readonly List<ObstacleDef> Obstacles = new List<ObstacleDef>();
        public readonly List<KitDef> Kits = new List<KitDef>();
        public readonly List<HerdDef> Herd = new List<HerdDef>();
        public readonly List<P2> Bushes = new List<P2>();

        public static float CellX(float c) => -56f + Cell * c + 1f;
        public static float CellZ(float r) => -36f + Cell * r + 1f;

        public static MapLayout Parse(string[] rows, bool kutTree)
        {
            var o = new MapLayout();
            int h = rows.Length, w = rows[0].Length;
            for (int r = 0; r < h; r++)
                for (int c = 0; c < w; c++)
                {
                    float x = CellX(c), z = CellZ(r);
                    char ch = rows[r][c];
                    switch (ch)
                    {
                        case 'R': o.Obstacles.Add(new ObstacleDef(x, z, 0.95f, ObstacleKind.Rock)); break;
                        case 'B': o.Obstacles.Add(new ObstacleDef(x, z, 0.6f, ObstacleKind.Balbal)); break;
                        case 'T':
                            // Larch mostly, now and then a birch; nudged off the grid so groves look grown.
                            int hh = (c * 73 + r * 151) % 97;
                            o.Obstacles.Add(new ObstacleDef(x + (hh % 7 - 3) * 0.12f, z + (hh % 5 - 2) * 0.15f, 0.42f,
                                hh % 3 == 0 ? ObstacleKind.Birch : ObstacleKind.Larch));
                            break;
                        case 'Y': o.Obstacles.Add(new ObstacleDef(x, z, 2.2f, ObstacleKind.RuinedYurt)); break;
                        case 'U': o.Obstacles.Add(new ObstacleDef(x, z, 2.3f, ObstacleKind.Yurt)); break;
                        case 'C':
                        case 'W':
                        {
                            bool cart = ch == 'C';
                            float dx = c + 1 < w && rows[r][c + 1] == (cart ? '-' : '+') ? 1f : -1f;
                            o.Walls.Add(Wreck(x + Cell * 0.5f * dx, z, 0f, cart));
                            break;
                        }
                        case 'c':
                        case 'w':
                        {
                            bool cart = ch == 'c';
                            float dz = r + 1 < h && rows[r + 1][c] == (cart ? '-' : '+') ? 1f : -1f;
                            o.Walls.Add(Wreck(x, z + Cell * 0.5f * dz, 90f, cart));
                            break;
                        }
                        case 'H':
                        {
                            float hx = c + 1 < w && rows[r][c + 1] == '_' ? 1f : -1f;
                            float hz = r + 1 < h && rows[r + 1][c] == '_' ? 1f : -1f;
                            o.Walls.Add(new WallDef(x + Cell * 0.5f * hx, z + Cell * 0.5f * hz, 4.2f, 0f, 2.5f, 3.6f, WallKind.Hut));
                            break;
                        }
                        case 'X': o.Walls.Add(new WallDef(x, z, 1.7f, (c * 37 + r * 11) % 60 - 30f, 1.05f, 1.3f, WallKind.Crates)); break;
                        case '*': o.Bushes.Add(new P2(x, z)); break;
                        case 'A': o.Herd.Add(new HerdDef(x, z, false)); break;
                        case 'O': o.Herd.Add(new HerdDef(x, z, true)); break;
                        case 'k': o.Kits.Add(new KitDef(x, z, false)); break;
                        case 'K': o.Kits.Add(new KitDef(x, z, true)); break;
                    }
                }
            foreach (var q in Rects(rows, ':'))
            {
                float fw = (q.C1 - q.C0 + 1) * Cell, fd = (q.R1 - q.R0 + 1) * Cell;
                o.Walls.Add(new WallDef(CellX((q.C0 + q.C1) * 0.5f), CellZ((q.R0 + q.R1) * 0.5f),
                    Math.Max(fw, fd), fw >= fd ? 0f : 90f, 1.0f, 0.3f, WallKind.Fence));
            }
            foreach (char wc in new[] { '#', '=' })
                foreach (var q in Rects(rows, wc))
                {
                    float cw = (q.C1 - q.C0 + 1) * Cell, chh = (q.R1 - q.R0 + 1) * Cell;
                    bool tall = wc == '#';
                    float thick = tall ? Math.Min(cw, chh) : 0.8f;   // low walls are a dry-stone line, not a block
                    o.Walls.Add(new WallDef(CellX((q.C0 + q.C1) * 0.5f), CellZ((q.R0 + q.R1) * 0.5f), Math.Max(cw, chh),
                        cw >= chh ? 0f : 90f, tall ? Tall : Low, thick, tall ? WallKind.Tall : WallKind.Low));
                }
            if (kutTree) o.Obstacles.Add(new ObstacleDef(0f, 0f, 0.55f, ObstacleKind.KutTree));
            return o;
        }

        static WallDef Wreck(float x, float z, float dir, bool cart) =>
            new WallDef(x, z, cart ? 3.4f : 4.2f, dir, cart ? 1.25f : 2.3f, cart ? 1.6f : 2.0f, cart ? WallKind.Cart : WallKind.Wagon);

        public struct Rect { public int C0, R0, C1, R1; }

        /// <summary>
        /// Cells of one kind merged into rectangles (SPEC 6.4.3): runs of two or more along each row, stacked where
        /// the rows below repeat them; leftover single cells join up down each column.
        /// </summary>
        public static List<Rect> Rects(string[] rows, char ch)
        {
            int h = rows.Length, w = rows[0].Length;
            var used = new bool[w, h];
            var rects = new List<Rect>();
            var open = new Dictionary<long, int>();
            for (int r = 0; r < h; r++)
            {
                var next = new Dictionary<long, int>();
                for (int c = 0; c < w;)
                {
                    if (rows[r][c] != ch) { c++; continue; }
                    int c1 = c;
                    while (c1 + 1 < w && rows[r][c1 + 1] == ch) c1++;
                    if (c1 > c)
                    {
                        long k = ((long)c << 32) | (uint)c1;
                        if (open.TryGetValue(k, out int i))
                        {
                            var q = rects[i]; q.R1 = r; rects[i] = q;
                            next[k] = i;
                        }
                        else
                        {
                            rects.Add(new Rect { C0 = c, R0 = r, C1 = c1, R1 = r });
                            next[k] = rects.Count - 1;
                        }
                        for (int x = c; x <= c1; x++) used[x, r] = true;
                    }
                    c = c1 + 1;
                }
                open = next;
            }
            for (int c = 0; c < w; c++)
                for (int r = 0; r < h;)
                {
                    if (rows[r][c] != ch || used[c, r]) { r++; continue; }
                    int r1 = r;
                    while (r1 + 1 < h && rows[r1 + 1][c] == ch && !used[c, r1 + 1]) r1++;
                    rects.Add(new Rect { C0 = c, R0 = r, C1 = c, R1 = r1 });
                    r = r1 + 1;
                }
            return rects;
        }
    }
}
