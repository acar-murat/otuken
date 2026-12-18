using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken.World
{
    /// <summary>
    /// The playable ground as chunked meshes straight off the height grid (one vertex per 0.5 m sample), each with
    /// a MeshCollider, so a crater re-cooks only the chunks it touches. Also the distant backdrop (SPEC 6.3.5).
    /// </summary>
    public sealed class TerrainBuilder
    {
        const int ChunkCells = 32;
        static readonly Color GrassTint = new Color(0.47f, 0.52f, 0.30f), SoilTint = new Color(0.40f, 0.30f, 0.22f),
            RoadTint = new Color(0.62f, 0.55f, 0.40f);

        readonly HeightField _ground;
        readonly P2[] _road;
        readonly int _cx, _cz;
        readonly Mesh[] _meshes;
        readonly MeshCollider[] _colliders;

        public TerrainBuilder(Transform root, HeightField ground, MapDef map, Material material)
        {
            _ground = ground;
            _road = map.Path;
            _cx = (HeightField.W - 1 + ChunkCells - 1) / ChunkCells;
            _cz = (HeightField.H - 1 + ChunkCells - 1) / ChunkCells;
            _meshes = new Mesh[_cx * _cz];
            _colliders = new MeshCollider[_cx * _cz];
            var parent = new GameObject("Ground").transform;
            parent.SetParent(root, false);
            for (int j = 0; j < _cz; j++)
                for (int i = 0; i < _cx; i++)
                {
                    var go = new GameObject("Chunk" + i + "_" + j);
                    go.transform.SetParent(parent, false);
                    var mesh = new Mesh { name = go.name };
                    mesh.MarkDynamic();
                    _meshes[j * _cx + i] = mesh;
                    Fill(i, j, mesh, true);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = material;
                    var col = go.AddComponent<MeshCollider>();
                    col.sharedMesh = mesh;
                    _colliders[j * _cx + i] = col;
                }
        }

        public Mesh[] Meshes => _meshes;

        /// <summary>Rebuild the chunks overlapping grid cells [ix0..ix1] x [iz0..iz1].</summary>
        public void Refresh(int ix0, int iz0, int ix1, int iz1)
        {
            for (int j = Mathf.Max(0, (iz0 - 1) / ChunkCells); j <= Mathf.Min(_cz - 1, (iz1 + 1) / ChunkCells); j++)
                for (int i = Mathf.Max(0, (ix0 - 1) / ChunkCells); i <= Mathf.Min(_cx - 1, (ix1 + 1) / ChunkCells); i++)
                {
                    var mesh = _meshes[j * _cx + i];
                    Fill(i, j, mesh, false);
                    _colliders[j * _cx + i].sharedMesh = null;   // forces a re-cook
                    _colliders[j * _cx + i].sharedMesh = mesh;
                }
        }

        void Fill(int ci, int cj, Mesh mesh, bool first)
        {
            int x0 = ci * ChunkCells, z0 = cj * ChunkCells;
            int nx = Mathf.Min(ChunkCells, HeightField.W - 1 - x0) + 1, nz = Mathf.Min(ChunkCells, HeightField.H - 1 - z0) + 1;
            var v = new Vector3[nx * nz]; var n = new Vector3[nx * nz]; var col = new Color[nx * nz]; var uv = new Vector2[nx * nz];
            for (int b = 0; b < nz; b++)
                for (int a = 0; a < nx; a++)
                {
                    int gx = x0 + a, gz = z0 + b, k = b * nx + a;
                    float x = HeightField.X0 + gx * HeightField.Spacing, z = HeightField.Z0 + gz * HeightField.Spacing;
                    float y = _ground.Sample(gx, gz);
                    v[k] = new Vector3(x, y, z);
                    uv[k] = new Vector2(x, z) * 0.25f;
                    float hl = _ground.Sample(Mathf.Max(gx - 1, 0), gz), hr = _ground.Sample(Mathf.Min(gx + 1, HeightField.W - 1), gz);
                    float hd = _ground.Sample(gx, Mathf.Max(gz - 1, 0)), hu = _ground.Sample(gx, Mathf.Min(gz + 1, HeightField.H - 1));
                    n[k] = new Vector3(hl - hr, 2f * HeightField.Spacing, hd - hu).normalized;
                    col[k] = Tint(x, z, y);
                }
            mesh.vertices = v; mesh.normals = n; mesh.colors = col;
            if (first)
            {
                var tri = new int[(nx - 1) * (nz - 1) * 6];
                int t = 0;
                for (int b = 0; b < nz - 1; b++)
                    for (int a = 0; a < nx - 1; a++)
                    {
                        int q = b * nx + a;
                        tri[t++] = q; tri[t++] = q + nx; tri[t++] = q + 1;
                        tri[t++] = q + 1; tri[t++] = q + nx; tri[t++] = q + nx + 1;
                    }
                mesh.uv = uv;
                mesh.triangles = tri;
            }
            mesh.RecalculateBounds();
        }

        // Vertex tint for a ground shader that reads it (SPEC 6.7.1 approximated): soil in craters and below
        // y -0.2, a worn road between camps (or along the cart road on Ergenekon, SPEC 6.7.3).
        Color Tint(float x, float z, float y)
        {
            float crater = Mathf.Clamp01((_ground.BaseHeight(x, z) - y) * 0.9f);
            float roadD = _road.Length > 1 ? HeightField.PathDistance(_road, x, z)
                : (Mathf.Abs(x) < 50f ? Mathf.Abs(z - 1.9f * Mathf.Sin(x / 50f * Mathf.PI)) : 99f);
            var c = Color.Lerp(GrassTint, RoadTint, 1f - Mathf.Clamp01((roadD - 0.6f) / 1.2f));
            if (y < -0.2f) crater = Mathf.Max(crater, 0.7f);
            return Color.Lerp(c, SoilTint, crater);
        }

        /// <summary>
        /// Backdrop hills (SPEC 6.3.5, simplified): 512 m square, 8 m spacing, rising from 6 m outside the field and
        /// sunk 12 m under it, with the Ötüken massif to the north. No collision, no shadows.
        /// </summary>
        public static Mesh BuildBackdrop(Transform root, Material material)
        {
            const int N = 65; const float Size = 512f, Step = Size / (N - 1);
            var hills = new FastNoise(11, 0.012f, 4);
            var ridge = new FastNoise(5, 0.02f, 4, FastNoise.Fractal.Ridged);
            var v = new Vector3[N * N]; var tri = new int[(N - 1) * (N - 1) * 6];
            for (int b = 0; b < N; b++)
                for (int a = 0; a < N; a++)
                {
                    float x = -Size / 2 + a * Step, z = -Size / 2 + b * Step;
                    float e = Mathf.Max(Mathf.Abs(x) - HeightField.HX, Mathf.Abs(z) - HeightField.HZ) - 6f;
                    float y;
                    if (e < 0f) y = -12f;
                    else
                    {
                        float rise = HeightField.Smoothstep(0f, 40f, e);
                        y = 4f + 6f * rise + hills.Get(x, z) * 9f * (0.4f + rise);
                        float dx = x + 20f, dz = z + 175f;
                        float mass = Mathf.Exp(-(dx * dx + dz * dz) / (2f * 62f * 62f));
                        float rg = ridge.Get(x, z);
                        y += 105f * mass + rg * 38f * mass;
                        y += HeightField.Smoothstep(-110f, -200f, z) * (30f + 25f * rg);
                    }
                    v[b * N + a] = new Vector3(x, y, z);
                }
            int t = 0;
            for (int b = 0; b < N - 1; b++)
                for (int a = 0; a < N - 1; a++)
                {
                    int q = b * N + a;
                    tri[t++] = q; tri[t++] = q + N; tri[t++] = q + 1; tri[t++] = q + 1; tri[t++] = q + N; tri[t++] = q + N + 1;
                }
            var mesh = new Mesh { name = "Backdrop", vertices = v, triangles = tri };
            mesh.RecalculateNormals();
            var go = new GameObject("Backdrop");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mesh;
        }

        public void Dispose()
        {
            foreach (var m in _meshes) if (m != null) Object.Destroy(m);
        }
    }
}
