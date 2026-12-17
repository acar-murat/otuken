using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public enum PropKind { Balbal = 0, Rock = 1, Tree = 2, Larch = 3, Birch = 4, Yurt = 5, Tent = 6 }

    public struct WallDef
    {
        public float X, Z, Length, AngleDeg, Height, Thickness;
        public string Kind; // "", "cart", "wagon", "hut", "crates", "fence"
    }

    public sealed class MapLayout
    {
        public readonly List<WallDef> Walls = new List<WallDef>();
        public readonly List<Vector4> Obstacles = new List<Vector4>(); // x, z, radius, PropKind
        public readonly List<Vector3> Kits = new List<Vector3>();      // x, z, big (0 or 1)
        public readonly List<Vector3> Herd = new List<Vector3>();      // x, z, cow (0 horse, 1 cow)
        public readonly List<Vector2> Bushes = new List<Vector2>();
    }

    public sealed class MapDef
    {
        public string Key, Mode;
        public string NameTr, NameEn, ModeNameTr, ModeNameEn, DescTr, DescEn;
        public string[] Grid;
        public Vector4[] Kurgans;
        public Vector2[] Flags;
        public Vector2[] Path;
        public Color Sun;

        public string GetName() => Loc.Lang == "tr" ? NameTr : NameEn;
        public string GetModeName() => Loc.Lang == "tr" ? ModeNameTr : ModeNameEn;
        public string GetDesc() => Loc.Lang == "tr" ? DescTr : DescEn;
    }

    /// <summary>The five battlefields/modes and 2 m grid parser, ported from scripts/maps.gd.</summary>
    public static class Maps
    {
        public const float Cell = 2.0f;
        public const float TallWall = 3.2f;
        public const float LowWall = 1.1f;

        public static string Current = "otuken";

        static readonly string[] OtukenGrid =
        {
            "........................................................",
            "......H_..............*..........*.............._H......",
            "..yyy.__..T.......#.####........####.#.......T..__.yyy..",
            "..yUy.......T...#.........K..K.........#...T.......yUy..",
            "..yyy....T...............c....c...............T....yyy..",
            ".............T.........#.-....-.#.........T.............",
            ".::::::.*..T....###...##........##...###....T..*.::::::.",
            ".:AO......k.R.*..........B....B..........*.R.k......OA:.",
            ".:..A.:.........X..*................*..X.........:.A..:.",
            ".::::::W+...T........T..*......*..T........T...+W::::::.",
            "...yyy........T..R.....T........T.....R..T........yyy...",
            "...yYy..X..T........c..............c........T..X..yYy...",
            "...yyy.......yyy....-.===......===.-....yyy.......yyy...",
            "........w....yYy..W+..=B........B=..+W..yYy....w........",
            "........+*...yyy......=...*..*...=......yyy...*+........",
            "...........R...*.X.......X....X.......X.*...R...........",
            "............*......X................X......*............",
            ".................B..R..............R..B.................",
            ".................B..R..............R..B.................",
            "............*......X................X......*............",
            "...........R...*.X.......X....X.......X.*...R...........",
            "........+*...yyy......=...*..*...=......yyy...*+........",
            "........w....yYy..W+..=B........B=..+W..yYy....w........",
            "...yyy.......yyy....-.===......===.-....yyy.......yyy...",
            "...yYy..X..T........c..............c........T..X..yYy...",
            "...yyy........T..R.....T........T.....R..T........yyy...",
            ".::::::W+...T........T..*......*..T........T...+W::::::.",
            ".:..A.:.........X..*................*..X.........:.A..:.",
            ".:AO......k.R.*..........B....B..........*.R.k......OA:.",
            ".::::::.*..T....###...##........##...###....T..*.::::::.",
            ".............T.........#.-....-.#.........T.............",
            "..yyy....T...............c....c...............T....yyy..",
            "..yUy.......T...#.........K..K.........#...T.......yUy..",
            "..yyy.__..T.......#.####........####.#.......T..__.yyy..",
            "......H_..............*..........*.............._H......",
            "........................................................",
        };

        static readonly Vector4[] OtukenKurgans =
        {
            new Vector4(-36f, -24f, 4.0f, 2.2f), new Vector4(-20f, 0f, 3.5f, 1.6f), new Vector4(-29f, -16f, 5.5f, 2.8f),
            new Vector4(-12f, -16f, 4.5f, 2.4f), new Vector4(-36f, 24f, 4.0f, 2.2f), new Vector4(-29f, 16f, 5.5f, 2.8f),
            new Vector4(-12f, 16f, 4.5f, 2.4f), new Vector4(36f, -24f, 4.0f, 2.2f), new Vector4(20f, 0f, 3.5f, 1.6f),
            new Vector4(29f, -16f, 5.5f, 2.8f), new Vector4(12f, -16f, 4.5f, 2.4f), new Vector4(36f, 24f, 4.0f, 2.2f),
            new Vector4(29f, 16f, 5.5f, 2.8f), new Vector4(12f, 16f, 4.5f, 2.4f),
        };

        static readonly string[] OrhunGrid =
        {
            "........................................................",
            "............T......c......K..K......c......T............",
            "..............yyy..-..yyy......yyy..-..yyy..............",
            "..............yYy.....yUy......yUy.....yYy..............",
            "...........T..yyy.H_..yyy......yyy.._H.yyy..T...........",
            ".........*........__................__........*.........",
            ".............R..:::...T....TT....T...:::..R.............",
            ".............T...A..A..............A..A...T.............",
            "...............T...R.O..T......T..O.R...T...............",
            "#######...##.............*....*.............##...#######",
            "...........#..*.k...*..............*...k.*..#...........",
            "...........#............B.B..B.B............#...........",
            ".........B.#...w......=..........=......w...#.B.........",
            "...........#.*.+...B..=...*..*...=..B...+.*.#...........",
            "......=....#..........=.T......T.=..........#....=......",
            "......=..........X....................X..........=......",
            ".........................T....T.........................",
            "..................R...B..........B...R..................",
            "..................R...B..........B...R..................",
            ".........................T....T.........................",
            "......=..........X....................X..........=......",
            "......=....#..........=.T......T.=..........#....=......",
            "...........#.*.+...B..=...*..*...=..B...+.*.#...........",
            ".........B.#...w......=..........=......w...#.B.........",
            "...........#............B.B..B.B............#...........",
            "...........#..*.k...*..............*...k.*..#...........",
            "#######...##.............*....*.............##...#######",
            "...............T...R.O..T......T..O.R...T...............",
            ".............T...A..A..............A..A...T.............",
            ".............R..:::...T....TT....T...:::..R.............",
            ".........*........__................__........*.........",
            "...........T..yyy.H_..yyy......yyy.._H.yyy..T...........",
            "..............yYy.....yUy......yUy.....yYy..............",
            "..............yyy..-..yyy......yyy..-..yyy..............",
            "............T......c......K..K......c......T............",
            "........................................................",
        };

        static readonly Vector4[] OrhunKurgans =
        {
            new Vector4(0f, 0f, 4.4f, 2.0f), new Vector4(-30f, -27f, 3.5f, 2.0f), new Vector4(-36f, -20f, 5.0f, 2.6f),
            new Vector4(-16f, -21f, 5.0f, 2.6f), new Vector4(-30f, 27f, 3.5f, 2.0f), new Vector4(-36f, 20f, 5.0f, 2.6f),
            new Vector4(-16f, 21f, 5.0f, 2.6f), new Vector4(30f, -27f, 3.5f, 2.0f), new Vector4(36f, -20f, 5.0f, 2.6f),
            new Vector4(16f, -21f, 5.0f, 2.6f), new Vector4(30f, 27f, 3.5f, 2.0f), new Vector4(36f, 20f, 5.0f, 2.6f),
            new Vector4(16f, 21f, 5.0f, 2.6f),
        };

        static readonly string[] ErgenekonGrid =
        {
            "........................................................",
            "........................................................",
            ".......................A.yyy............................",
            ".........................yUy..........*.................",
            "......T.T.T...T...T.T....yyy.O..........................",
            ".....T.T.T........*T.T...........T.T.T...T...T.T........",
            "....T.T...............T.........T.T.........T.T.T.......",
            "..........c............T.......T...............T.T......",
            "..T.....##-....#####....T.....T...................T.....",
            ".T.....#.........##.#...XT........###....#####..*T.T....",
            "......#.....B........#...........#....R....##.#...T.T.T.",
            ".....#...............#.....T....#..............#...T.T.T",
            "....k.................K...T.T..##..............#........",
            ".............X.................#..............R.........",
            "..............................##........................",
            "...............#.##....##...............................",
            "..........#......##.....#............#..w#.##...........",
            ".........#..............#..##.##.....#..+..##...........",
            "..............==..............##........................",
            ".................##.....................................",
            "............T.....#.....................T...#...........",
            "...................#........................#C-.........",
            "..*.......T........#......B.......#.*.T......#....##....",
            ".......T.T.....T....#............#...T...T....####.....T",
            "T.T.T.T.T............R#....######.........T...........T.",
            ".T.T.T.yyy......*.............##...........T...........T",
            ".......yYy..........................k.......T.T.T.T.T...",
            ".......yyy...................................T.T.T.T....",
            "........................T...Tyyy.H_.....................",
            "...:::::::...................yYy.__.....................",
            "...:.A.O.:...................yyy........................",
            "...:....................................................",
            "...:.O.A.:..............................................",
            "...:::::::..............................................",
            "........................................................",
            "........................................................",
        };

        static readonly Vector4[] ErgenekonKurgans =
        {
            new Vector4(-6f, -22f, 4.0f, 2.5f), new Vector4(14f, 20f, 4.5f, 3.0f), new Vector4(-30f, 20f, 3.5f, 2.0f),
            new Vector4(-44f, -24f, 5.0f, 2.6f), new Vector4(-24f, -28f, 5.0f, 2.4f), new Vector4(-24f, 6f, 5.0f, 2.6f),
            new Vector4(24f, 22f, 5.0f, 2.4f), new Vector4(24f, -26f, 5.0f, 2.6f), new Vector4(44f, 20f, 5.0f, 2.4f),
            new Vector4(0f, 22f, 4.0f, 2.0f),
        };

        public static readonly MapDef[] List =
        {
            new MapDef
            {
                Key = "otuken", Mode = "control",
                NameTr = "Ötüken", NameEn = "Ötüken",
                ModeNameTr = "Kut Ağacı", ModeNameEn = "Kut Tree",
                DescTr = "Kutsal ovada Kut Ağacı'nı tut. Tarafının hâkimiyeti %100'e ulaşan kazanır.",
                DescEn = "Hold the Kut Tree on the sacred plain. The first side to reach 100% control wins.",
                Grid = OtukenGrid, Kurgans = OtukenKurgans,
                Sun = new Color(1.0f, 0.95f, 0.85f),
            },
            new MapDef
            {
                Key = "orhun", Mode = "ctf",
                NameTr = "Orhun Yazıtları", NameEn = "Orkhon Steles",
                ModeNameTr = "Tuğ Kapma", ModeNameEn = "Seize the Tuğ",
                DescTr = "Her hanlığın tuğu kendi yazıtının yanında dikili. Düşman tuğunu kap ve kendi tuğunun yanına getir. Üç raundun ikisini alan kazanır.",
                DescEn = "Each khanate's horse-tail standard stands by its stele. Seize the enemy tuğ and bring it to your own. Best of three rounds.",
                Grid = OrhunGrid, Kurgans = OrhunKurgans,
                Flags = new[] { new Vector2(-43f, 0f), new Vector2(43f, 0f) },
                Sun = new Color(1.0f, 0.86f, 0.66f),
            },
            new MapDef
            {
                Key = "ergenekon", Mode = "escort",
                NameTr = "Ergenekon", NameEn = "Ergenekon",
                ModeNameTr = "Göç", ModeNameEn = "The Exodus",
                DescTr = "Demirci demir dağı eritti. Saldıranlar demircinin ateşini taşıyan kağnıyı dağdaki geçide götürür; savunanlar süre bitene dek durdurur.",
                DescEn = "The smith melted the iron mountain. Attackers escort the ox cart with the smith's fire to the pass; defenders stop it until time runs out.",
                Grid = ErgenekonGrid, Kurgans = ErgenekonKurgans,
                Path = new[]
                {
                    new Vector2(-48f, 0f), new Vector2(-36f, -12f), new Vector2(-20f, -12f),
                    new Vector2(-10f, 6f), new Vector2(6f, 6f), new Vector2(16f, -10f),
                    new Vector2(32f, -10f), new Vector2(40f, 4f), new Vector2(48f, 0f)
                },
                Sun = new Color(0.92f, 0.97f, 1.0f),
            },
            new MapDef
            {
                Key = "olum", Mode = "deathmatch",
                NameTr = "Ötüken", NameEn = "Ötüken",
                ModeNameTr = "Ölüm Maçı", ModeNameEn = "Team Deathmatch",
                DescTr = "Hedef yok: her düşürdüğün düşman tarafına bir sayı. 30'a ilk ulaşan ya da süre bitince önde olan kazanır.",
                DescEn = "No objective: every enemy you take down scores one for your side. First to 30, or ahead when time runs out, wins.",
                Grid = OtukenGrid, Kurgans = OtukenKurgans,
                Sun = new Color(1.0f, 0.95f, 0.85f),
            },
            new MapDef
            {
                Key = "herkes", Mode = "ffa",
                NameTr = "Ötüken", NameEn = "Ötüken",
                ModeNameTr = "Herkes Herkese", ModeNameEn = "Free-for-all",
                DescTr = "Sekiz kahraman, herkes tek başına. 20 düşürmeye ilk ulaşan ya da süre bitince önde olan kazanır.",
                DescEn = "Eight heroes, everyone on their own. First to 20 takedowns, or ahead when time runs out, wins.",
                Grid = OtukenGrid, Kurgans = OtukenKurgans,
                Sun = new Color(1.0f, 0.95f, 0.85f),
            },
        };

        static readonly Dictionary<string, MapLayout> Layouts = new Dictionary<string, MapLayout>();

        public static MapDef GetMap(string key = null)
        {
            if (string.IsNullOrEmpty(key)) key = Current;
            for (int i = 0; i < List.Length; i++)
                if (List[i].Key == key) return List[i];
            return List[0];
        }

        public static int IndexOf(string key)
        {
            for (int i = 0; i < List.Length; i++)
                if (List[i].Key == key) return i;
            return 0;
        }

        public static string Mode => GetMap().Mode;

        public static MapLayout Layout(MapDef m)
        {
            if (Layouts.TryGetValue(m.Key, out var cached)) return cached;
            var outL = new MapLayout();
            Layouts[m.Key] = outL;
            var rows = m.Grid;
            if (rows == null || rows.Length == 0) return outL;

            int h = rows.Length;
            int w = rows[0].Length;
            float x0 = -w * Cell * 0.5f;
            float z0 = -h * Cell * 0.5f;
            Vector2 Centre(float c, float r) => new Vector2(x0 + (c + 0.5f) * Cell, z0 + (r + 0.5f) * Cell);

            for (int r = 0; r < h; r++)
            {
                string row = rows[r];
                for (int c = 0; c < w; c++)
                {
                    Vector2 p = Centre(c, r);
                    char ch = row[c];
                    switch (ch)
                    {
                        case 'R': outL.Obstacles.Add(new Vector4(p.x, p.y, 0.95f, (float)PropKind.Rock)); break;
                        case 'B': outL.Obstacles.Add(new Vector4(p.x, p.y, 0.60f, (float)PropKind.Balbal)); break;
                        case 'T':
                        {
                            int hh = (c * 73 + r * 151) % 97;
                            Vector2 j = new Vector2((hh % 7 - 3) * 0.12f, (hh % 5 - 2) * 0.15f);
                            outL.Obstacles.Add(new Vector4(p.x + j.x, p.y + j.y, 0.42f, (float)(hh % 3 == 0 ? PropKind.Birch : PropKind.Larch)));
                            break;
                        }
                        case 'Y': outL.Obstacles.Add(new Vector4(p.x, p.y, 2.2f, (float)PropKind.Yurt)); break;
                        case 'U': outL.Obstacles.Add(new Vector4(p.x, p.y, 2.3f, (float)PropKind.Tent)); break;
                        case 'C':
                        case 'W':
                        {
                            bool cart = ch == 'C';
                            char mate = cart ? '-' : '+';
                            float dx = (c + 1 < w && row[c + 1] == mate) ? 1f : -1f;
                            outL.Walls.Add(new WallDef { X = p.x + Cell * 0.5f * dx, Z = p.y, Length = cart ? 3.4f : 4.2f, AngleDeg = 0f, Height = cart ? 1.25f : 2.3f, Thickness = cart ? 1.6f : 2.0f, Kind = cart ? "cart" : "wagon" });
                            break;
                        }
                        case 'c':
                        case 'w':
                        {
                            bool cart = ch == 'c';
                            char mate = cart ? '-' : '+';
                            float dz = (r + 1 < h && rows[r + 1][c] == mate) ? 1f : -1f;
                            outL.Walls.Add(new WallDef { X = p.x, Z = p.y + Cell * 0.5f * dz, Length = cart ? 3.4f : 4.2f, AngleDeg = 90f, Height = cart ? 1.25f : 2.3f, Thickness = cart ? 1.6f : 2.0f, Kind = cart ? "cart" : "wagon" });
                            break;
                        }
                        case 'H':
                        {
                            float hx = (c + 1 < w && row[c + 1] == '_') ? 1f : -1f;
                            float hz = (r + 1 < h && rows[r + 1][c] == '_') ? 1f : -1f;
                            outL.Walls.Add(new WallDef { X = p.x + Cell * 0.5f * hx, Z = p.y + Cell * 0.5f * hz, Length = 4.2f, AngleDeg = 0f, Height = 2.5f, Thickness = 3.6f, Kind = "hut" });
                            break;
                        }
                        case '*': outL.Bushes.Add(p); break;
                        case 'A': outL.Herd.Add(new Vector3(p.x, p.y, 0f)); break;
                        case 'O': outL.Herd.Add(new Vector3(p.x, p.y, 1f)); break;
                        case 'X': outL.Walls.Add(new WallDef { X = p.x, Z = p.y, Length = 1.7f, AngleDeg = ((c * 37 + r * 11) % 60) - 30f, Height = 1.05f, Thickness = 1.3f, Kind = "crates" }); break;
                        case 'k': outL.Kits.Add(new Vector3(p.x, p.y, 0f)); break;
                        case 'K': outL.Kits.Add(new Vector3(p.x, p.y, 1f)); break;
                    }
                }
            }

            if (m.Mode == "control")
                outL.Obstacles.Add(new Vector4(0f, 0f, 0.55f, (float)PropKind.Tree));

            foreach (var rect in MergeWallRects(rows, ':'))
            {
                Vector2 fm = Centre((rect.x + rect.z) * 0.5f, (rect.y + rect.w) * 0.5f);
                float fw = (rect.z - rect.x + 1) * Cell;
                float fd = (rect.w - rect.y + 1) * Cell;
                outL.Walls.Add(new WallDef { X = fm.x, Z = fm.y, Length = fw >= fd ? fw : fd, AngleDeg = fw >= fd ? 0f : 90f, Height = 1.0f, Thickness = 0.3f, Kind = "fence" });
            }

            foreach (char wch in new[] { '#', '=' })
            {
                foreach (var rect in MergeWallRects(rows, wch))
                {
                    Vector2 cmid = Centre((rect.x + rect.z) * 0.5f, (rect.y + rect.w) * 0.5f);
                    float cw = (rect.z - rect.x + 1) * Cell;
                    float ch = (rect.w - rect.y + 1) * Cell;
                    float height = wch == '#' ? TallWall : LowWall;
                    float thick = wch == '=' ? 0.8f : 0f;
                    if (cw >= ch)
                        outL.Walls.Add(new WallDef { X = cmid.x, Z = cmid.y, Length = cw, AngleDeg = 0f, Height = height, Thickness = thick > 0f ? thick : ch, Kind = "" });
                    else
                        outL.Walls.Add(new WallDef { X = cmid.x, Z = cmid.y, Length = ch, AngleDeg = 90f, Height = height, Thickness = thick > 0f ? thick : cw, Kind = "" });
                }
            }

            return outL;
        }

        static List<Vector4> MergeWallRects(string[] rows, char ch)
        {
            int h = rows.Length, w = rows[0].Length;
            var used = new bool[w, h];
            var rects = new List<Vector4>();
            var open = new Dictionary<string, int>();

            for (int r = 0; r < h; r++)
            {
                string row = rows[r];
                var nextOpen = new Dictionary<string, int>();
                int c = 0;
                while (c < w)
                {
                    if (row[c] != ch) { c++; continue; }
                    int c1 = c;
                    while (c1 + 1 < w && row[c1 + 1] == ch) c1++;
                    if (c1 > c)
                    {
                        string k = c + "," + c1;
                        if (open.TryGetValue(k, out int idx))
                        {
                            var rc = rects[idx];
                            rc.w = r;
                            rects[idx] = rc;
                            nextOpen[k] = idx;
                        }
                        else
                        {
                            rects.Add(new Vector4(c, r, c1, r));
                            nextOpen[k] = rects.Count - 1;
                        }
                        for (int x = c; x <= c1; x++) used[x, r] = true;
                    }
                    c = c1 + 1;
                }
                open = nextOpen;
            }

            for (int c = 0; c < w; c++)
            {
                int r = 0;
                while (r < h)
                {
                    if (rows[r][c] != ch || used[c, r]) { r++; continue; }
                    int r1 = r;
                    while (r1 + 1 < h && rows[r1 + 1][c] == ch && !used[c, r1 + 1]) r1++;
                    rects.Add(new Vector4(c, r, c, r1));
                    r = r1 + 1;
                }
            }
            return rects;
        }

        public static float PathLength(Vector2[] path)
        {
            if (path == null || path.Length < 2) return 0f;
            float l = 0f;
            for (int i = 1; i < path.Length; i++) l += Vector2.Distance(path[i], path[i - 1]);
            return l;
        }

        public static void PathPoint(Vector2[] path, float d, out Vector2 pos, out Vector2 dir)
        {
            if (path == null || path.Length == 0) { pos = Vector2.zero; dir = Vector2.right; return; }
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 a = path[i - 1], b = path[i];
                float l = Vector2.Distance(a, b);
                if (d <= l || i == path.Length - 1)
                {
                    dir = (b - a) / Mathf.Max(l, 0.001f);
                    pos = a + dir * Mathf.Clamp(d, 0f, l);
                    return;
                }
                d -= l;
            }
            pos = path[0];
            dir = Vector2.right;
        }

        public static float PathDistance(Vector2[] path, Vector2 p)
        {
            if (path == null || path.Length < 2) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 1; i < path.Length; i++)
            {
                Vector2 a = path[i - 1], b = path[i], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
    }
}
