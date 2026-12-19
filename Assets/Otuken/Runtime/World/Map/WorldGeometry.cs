using System;
using System.Collections.Generic;

namespace Otuken.World
{
    /// <summary>
    /// Analytic copy of the static world for sight lines and ray casts: ground height field, wall boxes and round
    /// obstacles at the same sizes as their colliders. Independent of physics layers, so host, clients and bots
    /// agree, and testable without the engine. Units are not in here; Gameplay tests them itself.
    /// </summary>
    public sealed class WorldGeometry
    {
        public const float BushRadius = 1.2f;       // a caragana clump fills most of its 2 m cell
        public const float BushRevealRange = 4f;    // SPEC 19.4.13: hidden from viewers further than this

        struct Box { public float X, Z, Y0, Y1, Cos, Sin, HalfLen, HalfThick; }
        struct Cyl { public float X, Z, Y0, Y1, R; }

        readonly HeightField _ground;
        readonly List<Box> _boxes = new List<Box>();
        readonly List<Cyl> _cyls = new List<Cyl>();
        readonly List<P2> _bushes = new List<P2>();

        public WorldGeometry(HeightField ground) { _ground = ground; }

        public HeightField Ground => _ground;

        /// <summary>Lowest base height of a wall's two ends and middle (SPEC 6.4.4).</summary>
        public float WallFoot(WallDef w)
        {
            float dx = MathF.Cos(w.DirDeg * MathF.PI / 180f) * w.Length * 0.5f, dz = MathF.Sin(w.DirDeg * MathF.PI / 180f) * w.Length * 0.5f;
            return MathF.Min(_ground.BaseHeight(w.X, w.Z), MathF.Min(_ground.BaseHeight(w.X - dx, w.Z - dz), _ground.BaseHeight(w.X + dx, w.Z + dz)));
        }

        public void AddWall(WallDef w, float footY)
        {
            float a = w.DirDeg * MathF.PI / 180f;
            // Stone walls are sunk 1 m; wrecks and huts stand on the ground.
            float y0 = w.IsStone ? footY - 1f : footY;
            _boxes.Add(new Box { X = w.X, Z = w.Z, Y0 = y0, Y1 = footY + w.Height, Cos = MathF.Cos(a), Sin = MathF.Sin(a),
                HalfLen = w.Length * 0.5f, HalfThick = w.Thick * 0.5f });
        }

        public void AddObstacle(ObstacleDef o, float groundY)
        {
            o.Collider(out float h, out float cy);
            _cyls.Add(new Cyl { X = o.X, Z = o.Z, Y0 = groundY + cy - h * 0.5f, Y1 = groundY + cy + h * 0.5f, R = o.Radius });
        }

        /// <summary>A box collider not from the grid (steles and the like): centre on the ground, yaw in degrees.</summary>
        public void AddBox(float x, float z, float footY, float len, float height, float thick, float dirDeg) =>
            AddWall(new WallDef(x, z, len, dirDeg, height, thick, WallKind.Hut), footY);

        public void AddBush(P2 p) => _bushes.Add(p);
        public IReadOnlyList<P2> Bushes => _bushes;

        public bool InBush(float x, float z)
        {
            foreach (var b in _bushes)
                if ((b.X - x) * (b.X - x) + (b.Z - z) * (b.Z - z) < BushRadius * BushRadius) return true;
            return false;
        }

        /// <summary>A target standing in a bush cannot be seen from further than 4 m (SPEC 19.4.13, decided: implement).</summary>
        public bool Concealed(float vx, float vz, float tx, float tz) =>
            (vx - tx) * (vx - tx) + (vz - tz) * (vz - tz) > BushRevealRange * BushRevealRange && InBush(tx, tz);

        /// <summary>Team-aware <see cref="Concealed"/>: bushes hide enemies only, never allies from each other.</summary>
        public bool ConcealedFrom(float vx, float vz, int viewerTeam, float tx, float tz, int targetTeam) =>
            viewerTeam != targetTeam && Concealed(vx, vz, tx, tz);

        /// <summary>Nearest hit along origin + dir * t, t in [0, maxDist]. dir must be unit length.</summary>
        public bool Raycast(float ox, float oy, float oz, float dx, float dy, float dz, float maxDist,
            out float dist, out float nx, out float ny, out float nz)
        {
            dist = maxDist; nx = 0; ny = 1; nz = 0;
            bool hit = false;
            foreach (var b in _boxes)
                if (RayBox(b, ox, oy, oz, dx, dy, dz, dist, out float t, out float bx, out float by, out float bz))
                { hit = true; dist = t; nx = bx; ny = by; nz = bz; }
            foreach (var c in _cyls)
                if (RayCyl(c, ox, oy, oz, dx, dy, dz, dist, out float t, out float cx, out float cy, out float cz))
                { hit = true; dist = t; nx = cx; ny = cy; nz = cz; }
            if (RayGround(ox, oy, oz, dx, dy, dz, dist, out float tg))
            {
                hit = true; dist = tg;
                GroundNormal(ox + dx * tg, oz + dz * tg, out nx, out ny, out nz);
            }
            return hit;
        }

        public bool Blocked(float ax, float ay, float az, float bx, float by, float bz)
        {
            float dx = bx - ax, dy = by - ay, dz = bz - az;
            float len = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-4f) return false;
            float inv = 1f / len;
            return Raycast(ax, ay, az, dx * inv, dy * inv, dz * inv, len, out _, out _, out _, out _);
        }

        public void GroundNormal(float x, float z, out float nx, out float ny, out float nz)
        {
            const float e = 0.25f;
            float hx = _ground.Height(x + e, z) - _ground.Height(x - e, z);
            float hz = _ground.Height(x, z + e) - _ground.Height(x, z - e);
            nx = -hx; ny = 2f * e; nz = -hz;
            float l = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            nx /= l; ny /= l; nz /= l;
        }

        // March in quarter-metre steps (half the grid spacing), then bisect the crossing.
        bool RayGround(float ox, float oy, float oz, float dx, float dy, float dz, float maxDist, out float t)
        {
            const float step = 0.25f;
            float prevT = 0f, prev = oy - _ground.Height(ox, oz);
            t = 0f;
            if (prev < 0f) return true;
            for (float s = step; ; s += step)
            {
                float cur = s > maxDist ? maxDist : s;
                float above = oy + dy * cur - _ground.Height(ox + dx * cur, oz + dz * cur);
                if (above < 0f)
                {
                    float lo = prevT, hi = cur;
                    for (int i = 0; i < 6; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (oy + dy * mid - _ground.Height(ox + dx * mid, oz + dz * mid) < 0f) hi = mid; else lo = mid;
                    }
                    t = hi;
                    return true;
                }
                if (cur >= maxDist) return false;
                prevT = cur; prev = above;
            }
        }

        static bool RayBox(in Box b, float ox, float oy, float oz, float dx, float dy, float dz, float maxDist,
            out float t, out float nx, out float ny, out float nz)
        {
            // Into box space: u along the length, v up, w across.
            float px = ox - b.X, pz = oz - b.Z;
            float pu = px * b.Cos + pz * b.Sin, pw = -px * b.Sin + pz * b.Cos;
            float du = dx * b.Cos + dz * b.Sin, dw = -dx * b.Sin + dz * b.Cos;
            float yMid = (b.Y0 + b.Y1) * 0.5f, hy = (b.Y1 - b.Y0) * 0.5f;
            float tmin = 0f, tmax = maxDist;
            int axis = -1; float sign = 0f;
            if (!Slab(pu, du, b.HalfLen, 0, ref tmin, ref tmax, ref axis, ref sign) ||
                !Slab(oy - yMid, dy, hy, 1, ref tmin, ref tmax, ref axis, ref sign) ||
                !Slab(pw, dw, b.HalfThick, 2, ref tmin, ref tmax, ref axis, ref sign) || axis < 0)
            { t = 0; nx = ny = nz = 0; return false; }
            t = tmin;
            float lu = axis == 0 ? sign : 0f, lw = axis == 2 ? sign : 0f;
            nx = lu * b.Cos - lw * b.Sin; ny = axis == 1 ? sign : 0f; nz = lu * b.Sin + lw * b.Cos;
            return true;
        }

        static bool Slab(float p, float d, float half, int a, ref float tmin, ref float tmax, ref int axis, ref float sign)
        {
            if (MathF.Abs(d) < 1e-8f) return p >= -half && p <= half;
            float t1 = (-half - p) / d, t2 = (half - p) / d;
            float s = -1f;
            if (t1 > t2) { (t1, t2) = (t2, t1); s = 1f; }
            if (t1 > tmin) { tmin = t1; axis = a; sign = s; }
            if (t2 < tmax) tmax = t2;
            return tmin <= tmax;
        }

        static bool RayCyl(in Cyl c, float ox, float oy, float oz, float dx, float dy, float dz, float maxDist,
            out float t, out float nx, out float ny, out float nz)
        {
            t = 0; nx = ny = nz = 0;
            float px = ox - c.X, pz = oz - c.Z;
            float a = dx * dx + dz * dz, bq = px * dx + pz * dz, cq = px * px + pz * pz - c.R * c.R;
            float best = float.MaxValue;
            if (a > 1e-8f)
            {
                float disc = bq * bq - a * cq;
                if (disc >= 0f)
                {
                    float ts = (-bq - MathF.Sqrt(disc)) / a;
                    float y = oy + dy * ts;
                    if (ts >= 0f && ts <= maxDist && y >= c.Y0 && y <= c.Y1)
                    { best = ts; nx = (px + dx * ts) / c.R; nz = (pz + dz * ts) / c.R; ny = 0f; }
                }
            }
            // Caps.
            if (MathF.Abs(dy) > 1e-8f)
                for (int k = 0; k < 2; k++)
                {
                    float yc = k == 0 ? c.Y1 : c.Y0;
                    float tc = (yc - oy) / dy;
                    if (tc < 0f || tc > maxDist || tc >= best) continue;
                    float qx = px + dx * tc, qz = pz + dz * tc;
                    if (qx * qx + qz * qz > c.R * c.R) continue;
                    best = tc; nx = 0f; nz = 0f; ny = k == 0 ? 1f : -1f;
                }
            if (best == float.MaxValue) return false;
            t = best;
            return true;
        }
    }
}
