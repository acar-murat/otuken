using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Geometry used by the simulation. Deterministic float maths only.</summary>
    public static class SimMath
    {
        public static Vector3 Forward(float yaw) => new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));

        /// <summary>Unit aim vector from Unity yaw and pitch (+up).</summary>
        public static Vector3 Aim(float yaw, float pitch)
        {
            float cp = Mathf.Cos(pitch);
            return new Vector3(Mathf.Sin(yaw) * cp, Mathf.Sin(pitch), Mathf.Cos(yaw) * cp);
        }

        public static float Dist2D(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Ground direction from a to b (zero when they coincide).</summary>
        public static Vector3 FlatDir(Vector3 from, Vector3 to)
        {
            var d = Flat(to - from);
            float m = d.magnitude;
            return m > 1e-5f ? d / m : Vector3.zero;
        }

        public static float ClampPitch(float p) => Mathf.Clamp(p, -WorldConst.PitchLimit, WorldConst.PitchLimit);

        /// <summary>
        /// Sphere of radius <paramref name="r"/> swept from p0 to p1 against a vertical capsule (feet, radius, height).
        /// Returns true and the sweep fraction t (0..1) of the first touch.
        /// </summary>
        public static bool SweepCapsule(Vector3 p0, Vector3 p1, float r, Vector3 feet, float capR, float height, out float t)
        {
            // Capsule axis from feet + capR to feet + height - capR.
            var a = feet + Vector3.up * capR;
            var b = feet + Vector3.up * Mathf.Max(capR, height - capR);
            float reach = r + capR;
            // Step the segment finely enough that a sphere cannot tunnel: samples every reach / 2.
            float len = (p1 - p0).magnitude;
            int n = Mathf.Clamp(Mathf.CeilToInt(len / Mathf.Max(0.05f, reach * 0.5f)), 1, 64);
            for (int i = 0; i <= n; i++)
            {
                float s = (float)i / n;
                var p = Vector3.Lerp(p0, p1, s);
                if (PointSegmentDistSq(p, a, b) <= reach * reach)
                {
                    // refine between previous sample and this one
                    float lo = i == 0 ? 0f : (float)(i - 1) / n, hi = s;
                    for (int k = 0; k < 8; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (PointSegmentDistSq(Vector3.Lerp(p0, p1, mid), a, b) <= reach * reach) hi = mid; else lo = mid;
                    }
                    t = hi;
                    return true;
                }
            }
            t = 1f;
            return false;
        }

        public static float PointSegmentDistSq(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float den = Vector3.Dot(ab, ab);
            float u = den > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / den) : 0f;
            return (a + ab * u - p).sqrMagnitude;
        }

        /// <summary>Point at a distance along a polyline (clamped to its ends).</summary>
        public static Vector3 AlongPath(float[] xs, float[] zs, float distance, out float yaw)
        {
            yaw = 0f;
            if (xs == null || xs.Length == 0) return Vector3.zero;
            if (xs.Length == 1) return new Vector3(xs[0], 0f, zs[0]);
            float left = Mathf.Max(0f, distance);
            for (int i = 1; i < xs.Length; i++)
            {
                float dx = xs[i] - xs[i - 1], dz = zs[i] - zs[i - 1];
                float seg = Mathf.Sqrt(dx * dx + dz * dz);
                yaw = Mathf.Atan2(dx, dz);
                if (left <= seg || i == xs.Length - 1)
                {
                    float u = seg > 1e-5f ? Mathf.Clamp01(left / seg) : 0f;
                    return new Vector3(xs[i - 1] + dx * u, 0f, zs[i - 1] + dz * u);
                }
                left -= seg;
            }
            return new Vector3(xs[xs.Length - 1], 0f, zs[zs.Length - 1]);
        }

        public static float PathLength(float[] xs, float[] zs)
        {
            float l = 0f;
            for (int i = 1; xs != null && i < xs.Length; i++)
                l += Mathf.Sqrt((xs[i] - xs[i - 1]) * (xs[i] - xs[i - 1]) + (zs[i] - zs[i - 1]) * (zs[i] - zs[i - 1]));
            return l;
        }
    }
}
