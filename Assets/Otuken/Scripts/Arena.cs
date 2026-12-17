using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken
{
    /// <summary>
    /// The shape of the Ötüken plain (112 x 72 m) with kurgans, flattened camps/objectives, and destructible craters.
    /// Ported from scripts/steppe.gd.
    /// </summary>
    public static class Steppe
    {
        public const float HX = 56f, HZ = 36f;
        public const float PointR = 3.4f, SpawnR = 3.3f;
        public const float MaxCraterDepth = 1.2f;
        public static readonly Vector2 Point = Vector2.zero;
        public static readonly Vector2[] Spawn = { new Vector2(-50f, 0f), new Vector2(50f, 0f) };

        const float Grid = 0.5f;
        const float GX0 = -HX - 8f, GZ0 = -HZ - 8f;
        const int GW = (int)((HX * 2f + 16f) / Grid) + 1;
        const int GH = (int)((HZ * 2f + 16f) / Grid) + 1;

        static float[] grid;
        static string mapKey = "";
        static float seedOffset;
        public static Vector4[] Kurgans = System.Array.Empty<Vector4>();
        public static List<Vector4> Obstacles = new List<Vector4>();
        public static List<WallDef> Walls = new List<WallDef>();
        public static List<Vector3> Kits = new List<Vector3>();
        public static readonly List<Vector4> Craters = new List<Vector4>();
        static readonly List<Vector2> Flat = new List<Vector2>();
        static Vector2[] escortPath;

        public static void Init(bool force = false)
        {
            if (!force && grid != null && mapKey == Maps.Current) return;
            var m = Maps.GetMap();
            mapKey = m.Key;
            int idx = (m.Key == "olum" || m.Key == "herkes") ? 0 : Maps.IndexOf(m.Key);
            seedOffset = (7 + idx * 31) * 13.7f;
            Kurgans = m.Kurgans ?? System.Array.Empty<Vector4>();
            var layout = Maps.Layout(m);
            Obstacles = layout.Obstacles;
            Walls = layout.Walls;
            Kits = layout.Kits;
            Flat.Clear();
            if (m.Mode == "control") Flat.Add(Point);
            if (m.Flags != null) Flat.AddRange(m.Flags);
            escortPath = m.Path;
            ResetCraters();
        }

        public static void ResetCraters()
        {
            Craters.Clear();
            if (grid == null || grid.Length != GW * GH) grid = new float[GW * GH];
            for (int iz = 0; iz < GH; iz++)
                for (int ix = 0; ix < GW; ix++)
                    grid[iz * GW + ix] = BaseHeight(GX0 + ix * Grid, GZ0 + iz * Grid);
        }

        public static Vector4 CraterSphere(float x, float z, float radius)
        {
            float floorY = BaseHeight(x, z) - MaxCraterDepth;
            return new Vector4(x, Mathf.Max(Height(x, z) + 0.8f * radius, floorY + radius), z, radius);
        }

        public static void AddCrater(Vector4 c)
        {
            Craters.Add(c);
            int ix0 = Mathf.Max(0, Mathf.FloorToInt((c.x - c.w - GX0) / Grid));
            int ix1 = Mathf.Min(GW - 1, Mathf.CeilToInt((c.x + c.w - GX0) / Grid));
            int iz0 = Mathf.Max(0, Mathf.FloorToInt((c.z - c.w - GZ0) / Grid));
            int iz1 = Mathf.Min(GH - 1, Mathf.CeilToInt((c.z + c.w - GZ0) / Grid));
            float r2 = c.w * c.w;
            for (int iz = iz0; iz <= iz1; iz++)
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float x = GX0 + ix * Grid;
                    float z = GZ0 + iz * Grid;
                    float d2 = (x - c.x) * (x - c.x) + (z - c.z) * (z - c.z);
                    if (d2 < r2)
                    {
                        int i = iz * GW + ix;
                        grid[i] = Mathf.Min(grid[i], c.y - Mathf.Sqrt(r2 - d2));
                    }
                }
        }

        static float Fbm(float x, float z)
        {
            float n = 0f, amp = 0.5f, freq = 0.05f;
            for (int o = 0; o < 3; o++)
            {
                n += (Mathf.PerlinNoise(x * freq + seedOffset + 100f, z * freq + seedOffset + 100f) * 2f - 1f) * amp;
                freq *= 2f;
                amp *= 0.5f;
            }
            return n;
        }

        static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        public static float BaseHeight(float x, float z)
        {
            float h = Fbm(x, z) * 0.35f;
            for (int i = 0; i < Kurgans.Length; i++)
            {
                var k = Kurgans[i];
                float dx = x - k.x, dz = z - k.y;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < k.z) h += k.w * (0.5f + 0.5f * Mathf.Cos(Mathf.PI * d / k.z));
            }
            var p = new Vector2(x, z);
            for (int i = 0; i < Spawn.Length; i++)
            {
                float ds = Vector2.Distance(p, Spawn[i]);
                if (ds < SpawnR + 1.5f) h = Mathf.Lerp(0f, h, SmoothStep(SpawnR, SpawnR + 1.5f, ds));
            }
            for (int i = 0; i < Flat.Count; i++)
            {
                float dp = Vector2.Distance(p, Flat[i]);
                if (dp < PointR + 1f) h = Mathf.Lerp(0f, h, SmoothStep(PointR, PointR + 1f, dp));
            }
            if (escortPath != null && escortPath.Length > 1)
            {
                float dr = Maps.PathDistance(escortPath, p);
                if (dr < 3.2f) h = Mathf.Lerp(h * 0.12f, h, SmoothStep(1.6f, 3.2f, dr));
            }
            float e = Mathf.Max(Mathf.Abs(x) - HX, Mathf.Abs(z) - HZ);
            if (e > -1f) h += SmoothStep(-1f, 3.5f, e) * 7f;
            return h;
        }

        public static float Height(float x, float z)
        {
            if (grid == null) Init();
            float fx = (x - GX0) / Grid;
            float fz = (z - GZ0) / Grid;
            if (fx < 0f || fz < 0f || fx >= GW - 1 || fz >= GH - 1) return BaseHeight(x, z);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int i = iz * GW + ix;
            float a = Mathf.Lerp(grid[i], grid[i + 1], tx);
            float b = Mathf.Lerp(grid[i + GW], grid[i + GW + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        public static float WallDistance(Vector2 p)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < Walls.Count; i++)
            {
                var w = Walls[i];
                float rad = w.AngleDeg * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                var c = new Vector2(w.X, w.Z);
                Vector2 a = c - dir * (w.Length * 0.5f);
                float t = Mathf.Clamp(Vector2.Dot(p - a, dir), 0f, w.Length);
                best = Mathf.Min(best, Vector2.Distance(p, a + dir * t) - Mathf.Max(0.4f, w.Thickness * 0.5f));
            }
            return best;
        }

        public static Vector2 ClampToField(Vector2 p, float r)
            => new Vector2(Mathf.Clamp(p.x, -HX + r, HX - r), Mathf.Clamp(p.y, -HZ + r, HZ - r));
    }

    /// <summary>Lightweight 1.5 m A* grid navigator over Steppe walls, props, and craters.</summary>
    public sealed class SteppeNav
    {
        const float Cell = 1.5f;
        const int NX = (int)(Steppe.HX * 2f / Cell) + 1;
        const int NZ = (int)(Steppe.HZ * 2f / Cell) + 1;

        readonly byte[] cost = new byte[NX * NZ]; // 0 = blocked, 1 = normal, 4 = crater/steep
        readonly float[] gScore = new float[NX * NZ];
        readonly int[] cameFrom = new int[NX * NZ];
        readonly int[] stamp = new int[NX * NZ];
        int curStamp = 1;
        public int Version { get; private set; } = 1;

        public void Rebuild()
        {
            for (int iz = 0; iz < NZ; iz++)
                for (int ix = 0; ix < NX; ix++)
                    cost[iz * NX + ix] = EvalCell(ToWorld(ix, iz));
            Version++;
        }

        public void TouchArea(float x, float z, float radius)
        {
            int ix0 = Mathf.Clamp(Mathf.FloorToInt((x - radius + Steppe.HX) / Cell), 0, NX - 1);
            int ix1 = Mathf.Clamp(Mathf.CeilToInt((x + radius + Steppe.HX) / Cell), 0, NX - 1);
            int iz0 = Mathf.Clamp(Mathf.FloorToInt((z - radius + Steppe.HZ) / Cell), 0, NZ - 1);
            int iz1 = Mathf.Clamp(Mathf.CeilToInt((z + radius + Steppe.HZ) / Cell), 0, NZ - 1);
            for (int iz = iz0; iz <= iz1; iz++)
                for (int ix = ix0; ix <= ix1; ix++)
                    cost[iz * NX + ix] = EvalCell(ToWorld(ix, iz));
            Version++;
        }

        static Vector2 ToWorld(int ix, int iz) => new Vector2(-Steppe.HX + ix * Cell, -Steppe.HZ + iz * Cell);

        static byte EvalCell(Vector2 p)
        {
            if (Mathf.Abs(p.x) > Steppe.HX - 1f || Mathf.Abs(p.y) > Steppe.HZ - 1f) return 0;
            if (Steppe.WallDistance(p) < 0.55f) return 0;
            for (int i = 0; i < Steppe.Obstacles.Count; i++)
            {
                var o = Steppe.Obstacles[i];
                if (Vector2.Distance(p, new Vector2(o.x, o.y)) < o.z + 0.45f) return 0;
            }
            float h = Steppe.Height(p.x, p.y);
            float bh = Steppe.BaseHeight(p.x, p.y);
            return (byte)(h < bh - 0.35f ? 3 : 1);
        }

        int NearestWalkable(Vector2 p)
        {
            int cx = Mathf.Clamp(Mathf.RoundToInt((p.x + Steppe.HX) / Cell), 0, NX - 1);
            int cz = Mathf.Clamp(Mathf.RoundToInt((p.y + Steppe.HZ) / Cell), 0, NZ - 1);
            if (cost[cz * NX + cx] > 0) return cz * NX + cx;
            for (int r = 1; r <= 4; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int x = cx + dx, z = cz + dz;
                        if (x >= 0 && x < NX && z >= 0 && z < NZ && cost[z * NX + x] > 0)
                            return z * NX + x;
                    }
            return cz * NX + cx;
        }

        public void FindPath(Vector2 from, Vector2 to, List<Vector2> outPts)
        {
            outPts.Clear();
            int start = NearestWalkable(from);
            int goal = NearestWalkable(to);
            if (start == goal) { outPts.Add(to); return; }

            curStamp++;
            if (curStamp > 1000000) { System.Array.Clear(stamp, 0, stamp.Length); curStamp = 1; }

            var open = new List<int>(128) { start };
            stamp[start] = curStamp;
            gScore[start] = 0f;
            cameFrom[start] = -1;

            int gx = goal % NX, gz = goal / NX;
            int bestNode = start;
            float bestH = Mathf.Abs(start % NX - gx) + Mathf.Abs(start / NX - gz);
            int steps = 0;

            while (open.Count > 0 && steps++ < 900)
            {
                int bi = 0;
                int cur = open[0];
                float bf = gScore[cur] + Heuristic(cur % NX, cur / NX, gx, gz);
                for (int i = 1; i < open.Count; i++)
                {
                    int c = open[i];
                    float f = gScore[c] + Heuristic(c % NX, c / NX, gx, gz);
                    if (f < bf) { bf = f; bi = i; cur = c; }
                }
                open[bi] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);

                if (cur == goal) { bestNode = goal; break; }

                int cx = cur % NX, cz = cur / NX;
                float hCur = Heuristic(cx, cz, gx, gz);
                if (hCur < bestH) { bestH = hCur; bestNode = cur; }

                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nx >= NX || nz < 0 || nz >= NZ) continue;
                        int ni = nz * NX + nx;
                        byte c = cost[ni];
                        if (c == 0) continue;
                        if (dx != 0 && dz != 0 && (cost[cz * NX + nx] == 0 || cost[nz * NX + cx] == 0)) continue;
                        float stepCost = ((dx != 0 && dz != 0) ? 1.414f : 1f) * c;
                        float ng = gScore[cur] + stepCost;
                        if (stamp[ni] != curStamp || ng < gScore[ni])
                        {
                            stamp[ni] = curStamp;
                            gScore[ni] = ng;
                            cameFrom[ni] = cur;
                            open.Add(ni);
                        }
                    }
            }

            int walk = bestNode;
            int guard = 0;
            while (walk >= 0 && walk != start && guard++ < 400)
            {
                outPts.Add(ToWorld(walk % NX, walk / NX));
                walk = cameFrom[walk];
            }
            outPts.Reverse();
            outPts.Add(to);
        }

        static float Heuristic(int ax, int az, int bx, int bz)
        {
            int dx = Mathf.Abs(ax - bx), dz = Mathf.Abs(az - bz);
            return (dx + dz) + (1.414f - 2f) * Mathf.Min(dx, dz);
        }
    }

    /// <summary>
    /// Builds the battlefield: chunked destructible terrain, backdrop mountains, walls, wrecks, yurts, trees,
    /// GLB huts/horses/cows, the Kut Tree, and instanced steppe grass.
    /// </summary>
    public sealed class World
    {
        public const int LayerWorld = 1 << 0; // Default layer

        sealed class Chunk
        {
            public int CX, CZ;
            public float X0, Z0, X1, Z1;
            public Mesh Mesh;
            public MeshCollider Collider;
        }

        sealed class AnimalAnim
        {
            public Transform Root;
            public float Phase;
            public float BaseY;
        }

        public Transform Root { get; private set; }
        public readonly SteppeNav Nav = new SteppeNav();

        const int ChunksX = 8, ChunksZ = 6, SubDiv = 16;
        readonly List<Chunk> chunks = new List<Chunk>();
        readonly List<AnimalAnim> animals = new List<AnimalAnim>();
        LineRenderer pointRing;
        Renderer pointBeacon;

        Mesh grassMesh;
        Material grassMat;
        Matrix4x4[][] grassBatches;
        Vector3[] grassPos;
        Matrix4x4[] grassOrig;
        int grassTotal, grassVisible;
        DenseGrass dense;   // GPU grass blades on the High grass setting (compute-capable devices only)
        bool denseOn;
        MapDef grassMap;

        Material terrainMat, rockMat, barkMat, woodMat, feltMat;

        public static World Build(Transform parent)
        {
            Steppe.Init(true);
            var w = new World();
            w.BuildInternal(parent);
            return w;
        }

        void BuildInternal(Transform parent)
        {
            Root = new GameObject("World_" + Maps.Current).transform;
            if (parent != null) Root.SetParent(parent, false);

            InitMaterials();
            BuildTerrainChunks();
            BuildBackdrop();

            var map = Maps.GetMap();
            var layout = Maps.Layout(map);
            BuildWallsAndWrecks(layout);
            BuildObstacles(layout);
            BuildHerdAndBushes(layout);
            if (map.Mode == "control") BuildKutTree();
            BuildGrass(map);
            Nav.Rebuild();
        }

        void InitMaterials()
        {
            var grassTex = Resources.Load<Texture2D>("Textures/Terrain/grass_alb") ?? Resources.Load<Texture2D>("Textures/grass_col");
            var rockTex = Resources.Load<Texture2D>("Textures/rock_col");
            var barkTex = Resources.Load<Texture2D>("Textures/bark_col");

            terrainMat = new Material(Prim.Lit(new Color(0.55f, 0.58f, 0.40f)));
            if (grassTex != null)
            {
                terrainMat.mainTexture = grassTex;
                terrainMat.mainTextureScale = new Vector2(28f, 18f);
                if (terrainMat.HasProperty("_BaseMap")) { terrainMat.SetTexture("_BaseMap", grassTex); terrainMat.SetTextureScale("_BaseMap", new Vector2(28f, 18f)); }
                terrainMat.color = new Color(0.86f, 0.84f, 0.72f);
                if (terrainMat.HasProperty("_BaseColor")) terrainMat.SetColor("_BaseColor", terrainMat.color);
            }

            rockMat = new Material(Prim.Lit(new Color(0.56f, 0.54f, 0.50f)));
            if (rockTex != null)
            {
                rockMat.mainTexture = rockTex;
                rockMat.mainTextureScale = new Vector2(2f, 2f);
                if (rockMat.HasProperty("_BaseMap")) rockMat.SetTexture("_BaseMap", rockTex);
            }

            barkMat = new Material(Prim.Lit(new Color(0.38f, 0.28f, 0.19f)));
            if (barkTex != null)
            {
                barkMat.mainTexture = barkTex;
                if (barkMat.HasProperty("_BaseMap")) barkMat.SetTexture("_BaseMap", barkTex);
            }

            woodMat = Prim.Lit(new Color(0.42f, 0.29f, 0.17f));
            feltMat = Prim.Lit(new Color(0.86f, 0.81f, 0.70f));
        }

        void BuildTerrainChunks()
        {
            float minX = -Steppe.HX - 6f, maxX = Steppe.HX + 6f;
            float minZ = -Steppe.HZ - 6f, maxZ = Steppe.HZ + 6f;
            float cw = (maxX - minX) / ChunksX;
            float cd = (maxZ - minZ) / ChunksZ;

            var tRoot = new GameObject("Terrain").transform;
            tRoot.SetParent(Root, false);

            for (int cz = 0; cz < ChunksZ; cz++)
                for (int cx = 0; cx < ChunksX; cx++)
                {
                    var ch = new Chunk
                    {
                        CX = cx, CZ = cz,
                        X0 = minX + cx * cw, X1 = minX + (cx + 1) * cw,
                        Z0 = minZ + cz * cd, Z1 = minZ + (cz + 1) * cd,
                        Mesh = new Mesh { name = $"Chunk_{cx}_{cz}" }
                    };
                    var go = new GameObject(ch.Mesh.name);
                    go.transform.SetParent(tRoot, false);
                    go.AddComponent<MeshFilter>().sharedMesh = ch.Mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = terrainMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    ch.Collider = go.AddComponent<MeshCollider>();
                    RebuildChunk(ch);
                    chunks.Add(ch);
                }
        }

        void RebuildChunk(Chunk ch)
        {
            int n = SubDiv + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var cols = new Color[n * n];
            var tris = new int[SubDiv * SubDiv * 6];

            for (int iz = 0; iz < n; iz++)
            {
                float fz = iz / (float)SubDiv;
                float z = Mathf.Lerp(ch.Z0, ch.Z1, fz);
                for (int ix = 0; ix < n; ix++)
                {
                    float fx = ix / (float)SubDiv;
                    float x = Mathf.Lerp(ch.X0, ch.X1, fx);
                    float y = Steppe.Height(x, z);
                    int i = iz * n + ix;
                    verts[i] = new Vector3(x, y, z);
                    uvs[i] = new Vector2((x + Steppe.HX) / (Steppe.HX * 2f), (z + Steppe.HZ) / (Steppe.HZ * 2f));
                    float craterTint = Mathf.Clamp01((Steppe.BaseHeight(x, z) - y) * 0.9f);
                    cols[i] = Color.Lerp(Color.white, new Color(0.42f, 0.31f, 0.22f), craterTint);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < SubDiv; iz++)
                for (int ix = 0; ix < SubDiv; ix++)
                {
                    int i0 = iz * n + ix, i1 = i0 + 1, i2 = i0 + n, i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }

            ch.Mesh.Clear();
            ch.Mesh.vertices = verts;
            ch.Mesh.uv = uvs;
            ch.Mesh.colors = cols;
            ch.Mesh.triangles = tris;
            ch.Mesh.RecalculateNormals();
            ch.Mesh.RecalculateBounds();
            ch.Collider.sharedMesh = null;
            ch.Collider.sharedMesh = ch.Mesh;
        }

        void BuildBackdrop()
        {
            if (System.Environment.GetEnvironmentVariable("OTUKEN_NO_T3D") == "1") return;
            var bd = new GameObject("Backdrop").transform;
            bd.SetParent(Root, false);

            // Distant steppe apron and mountain ring
            var apron = Prim.Make(PrimitiveType.Cube, bd, new Vector3(0f, -1.5f, 0f), new Vector3(480f, 2f, 480f), new Color(0.24f, 0.26f, 0.20f), shadows: false);
            apron.GetComponent<Renderer>().receiveShadows = false;

            int peaks = 28;
            for (int i = 0; i < peaks; i++)
            {
                float a = Util.Tau * i / peaks;
                float dist = 145f + (i % 3) * 28f;
                float h = 22f + ((i * 17) % 19) * 1.8f;
                float w = 42f + ((i * 11) % 13) * 2.5f;
                var col = Color.Lerp(new Color(0.24f, 0.27f, 0.31f), new Color(0.36f, 0.38f, 0.42f), (i % 4) * 0.25f);
                var m = Prim.Make(PrimitiveType.Sphere, bd, new Vector3(Mathf.Cos(a) * dist, h * 0.25f - 3f, Mathf.Sin(a) * dist),
                    new Vector3(w, h, w * 0.8f), col, new Vector3(0f, a * Mathf.Rad2Deg, 0f), shadows: false);
                m.GetComponent<Renderer>().receiveShadows = false;
            }

            // Spawn camp ground circles and torches
            for (int t = 0; t < 2; t++)
            {
                Vector2 s = Steppe.Spawn[t];
                float sy = Steppe.Height(s.x, s.y);
                var ring = Prim.Line(bd, HeroDb.TeamColor[t] * 0.8f, 0.1f, true, true);
                Prim.Circle(ring, new Vector3(s.x, sy + 0.06f, s.y), Steppe.SpawnR, 0f, 40);
            }
        }

        void BuildWallsAndWrecks(MapLayout layout)
        {
            var wRoot = new GameObject("Walls").transform;
            wRoot.SetParent(Root, false);

            for (int i = 0; i < layout.Walls.Count; i++)
            {
                var w = layout.Walls[i];
                float y = Steppe.BaseHeight(w.X, w.Z);
                var holder = new GameObject("Wall_" + i);
                holder.transform.SetParent(wRoot, false);
                holder.transform.position = new Vector3(w.X, y, w.Z);
                holder.transform.rotation = Quaternion.Euler(0f, -w.AngleDeg, 0f);

                var col = holder.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, w.Height * 0.5f, 0f);
                col.size = new Vector3(w.Length, w.Height, Mathf.Max(0.35f, w.Thickness));

                switch (w.Kind)
                {
                    case "hut":
                    {
                        var glb = GlbLoader.Instantiate("Models/hut", holder.transform, 1);
                        if (glb == null)
                            Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(0f, w.Height * 0.5f, 0f), new Vector3(w.Length, w.Height, w.Thickness), new Color(0.62f, 0.53f, 0.41f));
                        break;
                    }
                    case "cart":
                    case "wagon":
                    {
                        bool wagon = w.Kind == "wagon";
                        Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(0f, w.Height * 0.42f, 0f), new Vector3(w.Length * 0.85f, w.Height * 0.55f, w.Thickness * 0.78f), new Color(0.44f, 0.30f, 0.18f), new Vector3(8f, 0f, wagon ? 18f : -8f));
                        if (wagon)
                            Prim.Make(PrimitiveType.Cylinder, holder.transform, new Vector3(0f, w.Height * 0.74f, 0f), new Vector3(w.Thickness * 0.75f, w.Length * 0.4f, w.Height * 0.45f), new Color(0.84f, 0.78f, 0.66f), new Vector3(0f, 0f, 82f));
                        for (int s = -1; s <= 1; s += 2)
                            Prim.Make(PrimitiveType.Cylinder, holder.transform, new Vector3(s * w.Length * 0.25f, 0.48f, w.Thickness * 0.42f), new Vector3(0.95f, 0.06f, 0.95f), new Color(0.30f, 0.20f, 0.12f), new Vector3(90f, 0f, 0f));
                        break;
                    }
                    case "crates":
                    {
                        Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(-0.32f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 0.85f), new Color(0.48f, 0.33f, 0.19f));
                        Prim.Make(PrimitiveType.Sphere, holder.transform, new Vector3(0.45f, 0.38f, 0.15f), new Vector3(0.8f, 0.7f, 0.75f), new Color(0.76f, 0.68f, 0.52f));
                        break;
                    }
                    case "fence":
                    {
                        Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(0f, 0.5f, 0f), new Vector3(w.Length, 0.85f, 0.16f), new Color(0.40f, 0.29f, 0.18f));
                        int posts = Mathf.Max(2, Mathf.RoundToInt(w.Length / 1.5f));
                        for (int p = 0; p <= posts; p++)
                        {
                            float px = Mathf.Lerp(-w.Length * 0.48f, w.Length * 0.48f, p / (float)posts);
                            Prim.Make(PrimitiveType.Cylinder, holder.transform, new Vector3(px, 0.55f, 0f), new Vector3(0.11f, 0.55f, 0.11f), new Color(0.32f, 0.22f, 0.14f));
                        }
                        break;
                    }
                    default:
                    {
                        var block = Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(0f, w.Height * 0.5f - 0.1f, 0f), new Vector3(w.Length, w.Height + 0.2f, w.Thickness), new Color(0.56f, 0.54f, 0.50f));
                        block.GetComponent<Renderer>().sharedMaterial = rockMat;
                        Prim.Make(PrimitiveType.Cube, holder.transform, new Vector3(0f, w.Height + 0.04f, 0f), new Vector3(w.Length + 0.12f, 0.12f, w.Thickness + 0.12f), new Color(0.46f, 0.44f, 0.41f));
                        break;
                    }
                }
            }
        }

        void BuildObstacles(MapLayout layout)
        {
            var oRoot = new GameObject("Obstacles").transform;
            oRoot.SetParent(Root, false);

            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                var o = layout.Obstacles[i];
                var kind = (PropKind)Mathf.RoundToInt(o.w);
                if (kind == PropKind.Tree) continue; // Kut Tree built separately
                float y = Steppe.BaseHeight(o.x, o.y);
                var g = new GameObject($"Ob_{kind}_{i}");
                g.transform.SetParent(oRoot, false);
                g.transform.position = new Vector3(o.x, y, o.y);

                float colH = (kind == PropKind.Yurt || kind == PropKind.Tent) ? 3.0f : (kind == PropKind.Larch || kind == PropKind.Birch) ? 4.5f : 2.0f;
                var cap = g.AddComponent<CapsuleCollider>();
                cap.radius = o.z;
                cap.height = Mathf.Max(o.z * 2f, colH);
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

                switch (kind)
                {
                    case PropKind.Rock:
                    {
                        var r1 = Prim.Make(PrimitiveType.Sphere, g.transform, new Vector3(0f, o.z * 0.48f, 0f), new Vector3(o.z * 2.1f, o.z * 1.45f, o.z * 1.85f), Color.white, new Vector3(0f, (i * 47) % 360, 0f));
                        r1.GetComponent<Renderer>().sharedMaterial = rockMat;
                        var r2 = Prim.Make(PrimitiveType.Sphere, g.transform, new Vector3(o.z * 0.75f, o.z * 0.25f, o.z * 0.35f), new Vector3(o.z * 1.1f, o.z * 0.8f, o.z * 1.0f), Color.white);
                        r2.GetComponent<Renderer>().sharedMaterial = rockMat;
                        break;
                    }
                    case PropKind.Balbal:
                    {
                        float h = 1.55f + o.z * 0.6f;
                        float yaw = Mathf.Atan2(-o.x, -o.y) * Mathf.Rad2Deg;
                        var body = Prim.Make(PrimitiveType.Cube, g.transform, new Vector3(0f, h * 0.45f, 0f), new Vector3(o.z * 0.95f, h * 0.9f, o.z * 0.55f), new Color(0.62f, 0.59f, 0.53f), new Vector3(0f, yaw, 0f));
                        body.GetComponent<Renderer>().sharedMaterial = rockMat;
                        Prim.Make(PrimitiveType.Sphere, g.transform, new Vector3(0f, h * 0.96f, 0f), new Vector3(o.z * 0.75f, o.z * 0.7f, o.z * 0.5f), new Color(0.64f, 0.61f, 0.55f), new Vector3(0f, yaw, 0f));
                        break;
                    }
                    case PropKind.Larch:
                    case PropKind.Birch:
                    {
                        bool birch = kind == PropKind.Birch;
                        Color trunkCol = birch ? new Color(0.88f, 0.86f, 0.82f) : new Color(0.38f, 0.27f, 0.18f);
                        Color leafCol = birch ? new Color(0.76f, 0.64f, 0.24f) : new Color(0.30f, 0.46f, 0.24f);
                        Prim.Make(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 1.9f, 0f), new Vector3(0.34f, 1.9f, 0.34f), trunkCol);
                        for (int tier = 0; tier < 3; tier++)
                        {
                            float s = (2.4f - tier * 0.55f) * (birch ? 0.95f : 1.05f);
                            Prim.Make(PrimitiveType.Sphere, g.transform, new Vector3(0f, 2.9f + tier * 0.95f, 0f), new Vector3(s, birch ? s * 0.85f : 1.15f, s), Color.Lerp(leafCol, Color.white, tier * 0.07f));
                        }
                        break;
                    }
                    case PropKind.Tent:
                    case PropKind.Yurt:
                    {
                        bool ruined = kind == PropKind.Yurt;
                        float r = o.z;
                        var wall = Prim.Make(PrimitiveType.Cylinder, g.transform, new Vector3(0f, ruined ? 0.7f : 0.95f, 0f), new Vector3(r * 1.95f, ruined ? 0.7f : 0.95f, r * 1.95f), ruined ? new Color(0.68f, 0.62f, 0.52f) : new Color(0.88f, 0.83f, 0.72f));
                        if (!ruined)
                        {
                            Prim.Make(PrimitiveType.Sphere, g.transform, new Vector3(0f, 1.85f, 0f), new Vector3(r * 2.0f, 1.45f, r * 2.0f), new Color(0.84f, 0.78f, 0.66f));
                            Prim.Make(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 2.6f, 0f), new Vector3(0.75f, 0.1f, 0.75f), new Color(0.58f, 0.18f, 0.14f));
                            Prim.Make(PrimitiveType.Cylinder, g.transform, new Vector3(0f, 1.4f, 0f), new Vector3(r * 1.98f, 0.08f, r * 1.98f), new Color(0.25f, 0.72f, 0.68f));
                        }
                        else
                        {
                            wall.transform.localRotation = Quaternion.Euler(7f, (i * 53) % 360, -5f);
                            for (int p = 0; p < 6; p++)
                            {
                                float a = Util.Tau * p / 6f;
                                Prim.Make(PrimitiveType.Cube, g.transform, new Vector3(Mathf.Cos(a) * r * 0.6f, 1.35f, Mathf.Sin(a) * r * 0.6f), new Vector3(0.08f, 1.1f, 0.08f), new Color(0.38f, 0.26f, 0.16f), new Vector3(28f, a * Mathf.Rad2Deg, 14f));
                            }
                        }
                        break;
                    }
                }
            }
        }

        void BuildHerdAndBushes(MapLayout layout)
        {
            var hRoot = new GameObject("HerdAndBushes").transform;
            hRoot.SetParent(Root, false);

            for (int i = 0; i < layout.Herd.Count; i++)
            {
                var h = layout.Herd[i];
                bool cow = h.z > 0.5f;
                float y = Steppe.BaseHeight(h.x, h.y);
                var holder = new GameObject((cow ? "Cow_" : "Horse_") + i);
                holder.transform.SetParent(hRoot, false);
                holder.transform.position = new Vector3(h.x, y, h.y);
                holder.transform.rotation = Quaternion.Euler(0f, (i * 97) % 360, 0f);

                var model = GlbLoader.Instantiate(cow ? "Models/cow" : "Models/horse", holder.transform, 1);
                if (model == null)
                    Prim.Make(PrimitiveType.Capsule, holder.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.85f, 0.7f), cow ? new Color(0.45f, 0.34f, 0.25f) : new Color(0.36f, 0.22f, 0.14f), new Vector3(90f, 0f, 0f));

                animals.Add(new AnimalAnim { Root = holder.transform, Phase = i * 1.7f, BaseY = y });
            }

            for (int i = 0; i < layout.Bushes.Count; i++)
            {
                var b = layout.Bushes[i];
                float y = Steppe.BaseHeight(b.x, b.y);
                var col = Color.Lerp(new Color(0.32f, 0.44f, 0.23f), new Color(0.48f, 0.46f, 0.24f), (i % 4) * 0.25f);
                Prim.Make(PrimitiveType.Sphere, hRoot, new Vector3(b.x, y + 0.35f, b.y), new Vector3(1.35f, 0.85f, 1.25f), col, new Vector3(0f, (i * 41) % 360, 0f), shadows: false);
            }
        }

        void BuildKutTree()
        {
            var tree = new GameObject("KutTree").transform;
            tree.SetParent(Root, false);
            float y = Steppe.BaseHeight(0f, 0f);
            tree.position = new Vector3(0f, y, 0f);

            var cap = tree.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.55f; cap.height = 4.5f; cap.center = new Vector3(0f, 2.25f, 0f);

            pointRing = Prim.Line(tree, new Color(0.91f, 0.71f, 0.29f, 0.85f), 0.12f, true, false);
            Prim.Circle(pointRing, Vector3.zero, Steppe.PointR, 0.06f, 64);

            Prim.Make(PrimitiveType.Cylinder, tree, new Vector3(0f, 1.6f, 0f), new Vector3(0.75f, 1.6f, 0.75f), new Color(0.86f, 0.83f, 0.77f));
            Prim.Make(PrimitiveType.Sphere, tree, new Vector3(0f, 3.8f, 0f), new Vector3(4.2f, 2.4f, 4.2f), new Color(0.74f, 0.62f, 0.25f));
            Prim.Make(PrimitiveType.Sphere, tree, new Vector3(0.9f, 3.3f, 0.6f), new Vector3(2.8f, 1.9f, 2.8f), new Color(0.35f, 0.54f, 0.28f));
            Prim.Make(PrimitiveType.Sphere, tree, new Vector3(-0.9f, 3.4f, -0.5f), new Vector3(2.6f, 1.8f, 2.6f), new Color(0.82f, 0.68f, 0.28f));

            // Wishing rags (çaput) tied to branches
            Color[] rags = { new Color(0.93f, 0.92f, 0.86f), new Color(0.24f, 0.50f, 0.86f), new Color(0.78f, 0.20f, 0.16f), new Color(0.92f, 0.72f, 0.26f), new Color(0.25f, 0.85f, 0.80f) };
            for (int i = 0; i < 10; i++)
            {
                float a = Util.Tau * i / 10f;
                Prim.Make(PrimitiveType.Cube, tree, new Vector3(Mathf.Cos(a) * 1.45f, 2.55f + (i % 3) * 0.18f, Mathf.Sin(a) * 1.45f),
                    new Vector3(0.06f, 0.48f, 0.12f), rags[i % rags.Length], new Vector3(0f, a * Mathf.Rad2Deg, 8f), shadows: false);
            }

            pointBeacon = Prim.Make(PrimitiveType.Sphere, tree, new Vector3(0f, 1.5f, 0f), Vector3.one * 0.45f, new Color(0.91f, 0.71f, 0.29f), shadows: false).GetComponent<Renderer>();
        }

        public void SetPointOwner(int owner)
        {
            if (pointRing == null) return;
            Color c = owner < 0 ? new Color(0.91f, 0.71f, 0.29f, 0.85f) : HeroDb.TeamColor[Mathf.Clamp(owner, 0, 1)];
            pointRing.startColor = pointRing.endColor = c;
            if (pointBeacon != null) pointBeacon.sharedMaterial = Prim.Lit(c);
        }

        void BuildGrass(MapDef map)
        {
            if (System.Environment.GetEnvironmentVariable("OTUKEN_NO_GRASS") == "1") return;

            grassMesh = BuildTuftMesh();
            grassMat = new Material(Prim.Lit(new Color(0.56f, 0.60f, 0.36f))) { enableInstancing = true };

            var rng = new System.Random(1071);
            var list = new List<Matrix4x4>(4096);
            var posList = new List<Vector3>(4096);
            float spacing = 1.15f;

            for (float x = -Steppe.HX; x < Steppe.HX; x += spacing)
                for (float z = -Steppe.HZ; z < Steppe.HZ; z += spacing)
                {
                    float px = x + ((float)rng.NextDouble() - 0.5f) * spacing;
                    float pz = z + ((float)rng.NextDouble() - 0.5f) * spacing;
                    var p2 = new Vector2(px, pz);
                    if (Vector2.Distance(p2, Steppe.Spawn[0]) < Steppe.SpawnR || Vector2.Distance(p2, Steppe.Spawn[1]) < Steppe.SpawnR) continue;
                    if (map.Mode == "control" && p2.magnitude < Steppe.PointR * 0.7f) continue;
                    if (map.Path != null && Maps.PathDistance(map.Path, p2) < 1.7f) continue;
                    if (Steppe.WallDistance(p2) < 0.45f) continue;

                    float s = 0.8f + (float)rng.NextDouble() * 0.55f;
                    var pos = new Vector3(px, Steppe.Height(px, pz) - 0.02f, pz);
                    var rot = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    list.Add(Matrix4x4.TRS(pos, rot, new Vector3(s, s, s)));
                    posList.Add(pos);
                }

            // Shuffle so grass density thins uniformly across the field
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tm = list[i]; list[i] = list[j]; list[j] = tm;
                var tp = posList[i]; posList[i] = posList[j]; posList[j] = tp;
            }

            grassTotal = list.Count;
            grassOrig = list.ToArray();
            grassPos = posList.ToArray();
            int batchCount = (grassTotal + 1022) / 1023;
            grassBatches = new Matrix4x4[batchCount][];
            for (int b = 0; b < batchCount; b++)
            {
                int len = Mathf.Min(1023, grassTotal - b * 1023);
                grassBatches[b] = new Matrix4x4[len];
                System.Array.Copy(grassOrig, b * 1023, grassBatches[b], 0, len);
            }
            grassMap = map;
            SetGrassDensity(Settings.GrassFraction);
        }

        void BuildDenseGrass(MapDef map)
        {
            if (dense != null || map == null || !Look.Urp || !DenseGrass.Supported) return;
            var rng = new System.Random(2083);
            float spacing = Application.isMobilePlatform ? 0.45f : 0.3f;
            var pts = new List<Vector3>(100000);
            for (float x = -Steppe.HX; x < Steppe.HX; x += spacing)
                for (float z = -Steppe.HZ; z < Steppe.HZ; z += spacing)
                {
                    float px = x + ((float)rng.NextDouble() - 0.5f) * spacing;
                    float pz = z + ((float)rng.NextDouble() - 0.5f) * spacing;
                    var p2 = new Vector2(px, pz);
                    if (Vector2.Distance(p2, Steppe.Spawn[0]) < Steppe.SpawnR || Vector2.Distance(p2, Steppe.Spawn[1]) < Steppe.SpawnR) continue;
                    if (map.Mode == "control" && p2.magnitude < Steppe.PointR * 0.7f) continue;
                    if (map.Path != null && Maps.PathDistance(map.Path, p2) < 1.7f) continue;
                    if (Steppe.WallDistance(p2) < 0.45f) continue;
                    pts.Add(new Vector3(px, Steppe.Height(px, pz) - 0.03f, pz));
                }
            foreach (var c in Steppe.Craters) pts.RemoveAll(p => (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z) < c.w * c.w * 1.2f);
            dense = new DenseGrass(pts, new Color(0.62f, 0.66f, 0.38f), new Color(0.30f, 0.34f, 0.18f));
        }

        static Mesh BuildTuftMesh()
        {
            var verts = new List<Vector3>(12);
            var norms = new List<Vector3>(12);
            var tris = new List<int>(36);
            for (int k = 0; k < 3; k++)
            {
                float a = Mathf.PI * k / 3f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.26f;
                int v0 = verts.Count;
                verts.Add(-d); verts.Add(d); verts.Add(d + new Vector3(0f, 0.34f, 0f)); verts.Add(-d + new Vector3(0f, 0.34f, 0f));
                for (int i = 0; i < 4; i++) norms.Add(Vector3.up);
                tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 1);
                tris.Add(v0); tris.Add(v0 + 3); tris.Add(v0 + 2);
                tris.Add(v0); tris.Add(v0 + 1); tris.Add(v0 + 2);
                tris.Add(v0); tris.Add(v0 + 2); tris.Add(v0 + 3);
            }
            var m = new Mesh { name = "GrassTuft" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        public void SetGrassDensity(float frac)
        {
            grassVisible = Mathf.Clamp(Mathf.RoundToInt(grassTotal * Mathf.Clamp01(frac)), 0, grassTotal);
            denseOn = frac >= 0.99f && System.Environment.GetEnvironmentVariable("OTUKEN_NO_GRASS") != "1";
            if (denseOn) BuildDenseGrass(grassMap);
        }

        public void TickVisuals(float time)
        {
            for (int i = 0; i < animals.Count; i++)
            {
                var a = animals[i];
                if (a.Root == null) continue;
                float graze = Mathf.Sin(time * 0.9f + a.Phase) * 2.5f;
                var e = a.Root.localEulerAngles;
                a.Root.localRotation = Quaternion.Euler(graze, e.y, 0f);
            }

            if (grassMesh != null && grassBatches != null && grassVisible > 0)
            {
                int left = grassVisible;
                for (int b = 0; b < grassBatches.Length && left > 0; b++)
                {
                    int n = Mathf.Min(grassBatches[b].Length, left);
                    Graphics.DrawMeshInstanced(grassMesh, 0, grassMat, grassBatches[b], n, null, ShadowCastingMode.Off, false);
                    left -= n;
                }
            }
            if (denseOn && dense != null) dense.Draw(Camera.main);
        }

        /// <summary>Carves a crater into the ground, updates touched chunks, clears grass, and updates bot navigation.</summary>
        public void Dig(float x, float z, float radius)
        {
            var sphere = Steppe.CraterSphere(x, z, radius);
            Steppe.AddCrater(sphere);
            for (int i = 0; i < chunks.Count; i++)
            {
                var ch = chunks[i];
                if (x + radius + 0.6f < ch.X0 || x - radius - 0.6f > ch.X1 || z + radius + 0.6f < ch.Z0 || z - radius - 0.6f > ch.Z1)
                    continue;
                RebuildChunk(ch);
            }
            if (grassPos != null)
            {
                float r2 = radius * radius * 1.2f;
                for (int i = 0; i < grassTotal; i++)
                {
                    var p = grassPos[i];
                    if ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) < r2)
                        grassBatches[i / 1023][i % 1023] = Matrix4x4.zero;
                }
            }
            dense?.Clear(x, z, radius);
            Debris.Burst(new Vector3(x, Steppe.Height(x, z), z), radius, rockMat);
            Nav.TouchArea(x, z, radius + 1.5f);
        }

        public float HeightAt(float x, float z) => Steppe.Height(x, z);

        public bool LineOfSight(Vector3 a, Vector3 b)
        {
            Vector3 dir = b - a;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            return !Physics.Raycast(a, dir / dist, dist, LayerWorld, QueryTriggerInteraction.Ignore);
        }

        public bool RayWorld(Vector3 from, Vector3 to, out RaycastHit hit)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.01f) { hit = default; return false; }
            return Physics.Raycast(from, dir / dist, out hit, dist, LayerWorld, QueryTriggerInteraction.Ignore);
        }

        public void Destroy()
        {
            dense?.Dispose();
            dense = null;
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
