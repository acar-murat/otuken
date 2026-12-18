using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.World
{
    /// <summary>
    /// The ground of one map (SPEC 6.3): base_height in the exact step order, a 0.5 m height grid that craters
    /// edit (SPEC 3.12), and bilinear sampling. Collision, nav mesh, props and the cart all read this. Engine-free.
    /// </summary>
    public sealed class HeightField
    {
        public const float Spacing = 0.5f, X0 = -64f, Z0 = -44f;
        public const int W = 257, H = 177;
        public const float HX = WorldConst.FieldHalfX, HZ = WorldConst.FieldHalfZ;
        public const float SpawnR = 3.3f, PointR = 3.4f, SpawnX = 50f;

        readonly FastNoise _noise;
        readonly Kurgan[] _kurgans;
        readonly P2[] _flat;
        readonly P2[] _path;
        readonly float[] _grid = new float[W * H];
        readonly List<CraterInfo> _craters = new List<CraterInfo>();

        public IReadOnlyList<CraterInfo> Craters => _craters;
        public int Revision { get; private set; }   // bumped on every dig

        public HeightField(MapDef map)
        {
            _noise = new FastNoise(map.NoiseSeed, 0.05f, 3);
            _kurgans = map.Kurgans;
            var flat = new List<P2>();
            if (map.KutTree) flat.Add(new P2(0, 0));
            flat.AddRange(map.Flags);
            _flat = flat.ToArray();
            _path = map.Path;
            ResetCraters();
        }

        public static float Smoothstep(float e0, float e1, float x)
        {
            float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Untouched ground (SPEC 6.3.1, steps 1-6 in order).</summary>
        public float BaseHeight(float x, float z)
        {
            float h = _noise.Get(x, z) * 0.35f;
            foreach (var k in _kurgans)
            {
                float d = MathF.Sqrt((x - k.X) * (x - k.X) + (z - k.Z) * (z - k.Z));
                if (d < k.R) h += k.H * (0.5f + 0.5f * MathF.Cos(MathF.PI * d / k.R));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                float ds = MathF.Sqrt((x - s * SpawnX) * (x - s * SpawnX) + z * z);
                if (ds < SpawnR + 1.5f) h = Lerp(0f, h, Smoothstep(SpawnR, SpawnR + 1.5f, ds));
            }
            foreach (var f in _flat)
            {
                float dp = MathF.Sqrt((x - f.X) * (x - f.X) + (z - f.Z) * (z - f.Z));
                if (dp < PointR + 1f) h = Lerp(0f, h, Smoothstep(PointR, PointR + 1f, dp));
            }
            if (_path.Length > 1)
            {
                float dr = PathDistance(_path, x, z);
                if (dr < 3.2f) h = Lerp(h * 0.12f, h, Smoothstep(1.6f, 3.2f, dr));
            }
            float e = MathF.Max(MathF.Abs(x) - HX, MathF.Abs(z) - HZ);
            if (e > -1f) h += Smoothstep(-1f, 3.5f, e) * 7f;
            return h;
        }

        /// <summary>Ground with craters: bilinear over the grid, base_height outside it.</summary>
        public float Height(float x, float z)
        {
            float fx = (x - X0) / Spacing, fz = (z - Z0) / Spacing;
            if (fx < 0f || fz < 0f || fx >= W - 1 || fz >= H - 1) return BaseHeight(x, z);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int i = iz * W + ix;
            return Lerp(Lerp(_grid[i], _grid[i + 1], tx), Lerp(_grid[i + W], _grid[i + W + 1], tx), tz);
        }

        public float Sample(int ix, int iz) => _grid[iz * W + ix];

        public void ResetCraters()
        {
            _craters.Clear();
            for (int iz = 0; iz < H; iz++)
                for (int ix = 0; ix < W; ix++)
                    _grid[iz * W + ix] = BaseHeight(X0 + ix * Spacing, Z0 + iz * Spacing);
            Revision++;
        }

        /// <summary>
        /// SPEC 3.12.1: a sphere of r = radius_flat / 0.6 whose centre sits 0.8 r above the ground but never lets the
        /// cut go deeper than 1.2 m under the untouched ground. Returns the grid cells touched (ix0, iz0, ix1, iz1).
        /// </summary>
        public void Dig(float x, float z, float radiusFlat, out int ix0, out int iz0, out int ix1, out int iz1)
        {
            float r = radiusFlat / 0.6f;
            float cy = MathF.Max(Height(x, z) + 0.8f * r, BaseHeight(x, z) - WorldConst.MaxCraterDepth + r);
            ix0 = Math.Max(0, (int)MathF.Floor((x - r - X0) / Spacing));
            ix1 = Math.Min(W - 1, (int)MathF.Ceiling((x + r - X0) / Spacing));
            iz0 = Math.Max(0, (int)MathF.Floor((z - r - Z0) / Spacing));
            iz1 = Math.Min(H - 1, (int)MathF.Ceiling((z + r - Z0) / Spacing));
            for (int iz = iz0; iz <= iz1; iz++)
                for (int ix = ix0; ix <= ix1; ix++)
                {
                    float gx = X0 + ix * Spacing - x, gz = Z0 + iz * Spacing - z;
                    float d2 = gx * gx + gz * gz;
                    if (d2 >= r * r) continue;
                    int i = iz * W + ix;
                    _grid[i] = MathF.Min(_grid[i], cy - MathF.Sqrt(r * r - d2));
                }
            _craters.Add(new CraterInfo(x, z, radiusFlat));
            Revision++;
        }

        /// <summary>Distance from (x, z) to the nearest point of a polyline.</summary>
        public static float PathDistance(P2[] path, float x, float z)
        {
            float best = float.PositiveInfinity;
            for (int i = 1; i < path.Length; i++)
            {
                P2 a = path[i - 1], b = path[i];
                float abx = b.X - a.X, abz = b.Z - a.Z;
                float t = Math.Clamp(((x - a.X) * abx + (z - a.Z) * abz) / MathF.Max(abx * abx + abz * abz, 0.0001f), 0f, 1f);
                float dx = x - (a.X + abx * t), dz = z - (a.Z + abz * t);
                best = MathF.Min(best, MathF.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        public static float PathLength(P2[] path)
        {
            float l = 0f;
            for (int i = 1; i < path.Length; i++) l += P2.Dist(path[i - 1], path[i]);
            return l;
        }

        /// <summary>Point at distance d along a polyline and the unit direction there.</summary>
        public static P2 PathPoint(P2[] path, float d, out P2 dir)
        {
            for (int i = 1; i < path.Length; i++)
            {
                P2 a = path[i - 1], b = path[i];
                float l = P2.Dist(a, b);
                if (d <= l || i == path.Length - 1)
                {
                    float inv = 1f / MathF.Max(l, 0.001f);
                    dir = new P2((b.X - a.X) * inv, (b.Z - a.Z) * inv);
                    float t = Math.Clamp(d, 0f, l);
                    return new P2(a.X + dir.X * t, a.Z + dir.Z * t);
                }
                d -= l;
            }
            dir = new P2(1, 0);
            return path.Length > 0 ? path[0] : default;
        }

        /// <summary>Spawn slot position (SPEC 6.2.3). Team 0 at x = -50, team 1 at +50.</summary>
        public static P2 SpawnSlot(int team, int slot)
        {
            float a = slot / 5f * MathF.PI - MathF.PI / 2f + MathF.PI / 10f;
            float side = team == 0 ? 1f : -1f;
            return new P2((team == 0 ? -SpawnX : SpawnX) + MathF.Cos(a) * 1.48f * side, MathF.Sin(a) * 1.48f);
        }

        /// <summary>The 16 free-for-all candidates (SPEC 7.6.2): 12 on an outer ellipse, 4 inner, before nav snapping.</summary>
        public static P2 FfaCandidate(int i)
        {
            i = ((i % 16) + 16) % 16;
            if (i < 12)
            {
                float a = i * MathF.PI / 6f;
                return new P2(MathF.Cos(a) * 39.2f, MathF.Sin(a) * 24.5f);
            }
            float b = MathF.PI / 4f + (i - 12) * MathF.PI / 2f;
            return new P2(MathF.Cos(b) * 16.8f, MathF.Sin(b) * 12.6f);
        }
    }
}
