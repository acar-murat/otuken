using System;

namespace Otuken.Net
{
    /// <summary>
    /// Fixed-point quantisation for snapshots (SPEC 11.5.6: 16-bit positions, 8-16-bit angles). Every value is
    /// clamped into its range, so a decoded value is always within half a step of the encoded one.
    /// </summary>
    public static class Quant
    {
        const float TwoPi = 6.28318530718f;

        // Ranges: the field is 112 x 72 m; banks and craters stay well inside these.
        public const float PosMinXZ = -80f, PosMaxXZ = 80f;     // 2.4 mm steps
        public const float PosMinY = -32f, PosMaxY = 96f;       // 2.0 mm steps
        public const float PitchMax = 1.6f;                     // > WorldConst.PitchLimit

        public const float PoolStep = 0.1f;     // health, armour, shield, overhealth (max 6553.5)
        public const float TimerStep = 0.01f;   // seconds (max 655.35)
        public const float VelStep = 0.01f;     // m/s (+-327)

        public static ushort Range16(float v, float min, float max)
        {
            if (float.IsNaN(v)) v = min;
            float t = (v - min) / (max - min);
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return (ushort)MathF.Round(t * 65535f);
        }

        public static float FromRange16(int q, float min, float max) => min + (max - min) * (q / 65535f);

        public static byte Range8(float v, float min, float max)
        {
            if (float.IsNaN(v)) v = min;
            float t = (v - min) / (max - min);
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return (byte)MathF.Round(t * 255f);
        }

        public static float FromRange8(int q, float min, float max) => min + (max - min) * (q / 255f);

        /// <summary>Any angle, wrapped to [0, 2 pi), 16 bits (0.0055 degree steps).</summary>
        public static ushort Angle16(float radians)
        {
            if (float.IsNaN(radians) || float.IsInfinity(radians)) return 0;
            float t = radians / TwoPi;
            t -= MathF.Floor(t);
            return (ushort)((int)MathF.Round(t * 65536f) & 0xFFFF);
        }

        /// <summary>Decoded into (-pi, pi].</summary>
        public static float FromAngle16(int q)
        {
            float a = (q & 0xFFFF) / 65536f * TwoPi;
            return a > MathF.PI ? a - TwoPi : a;
        }

        public static ushort Unsigned16(float v, float step)
        {
            if (float.IsNaN(v) || v <= 0f) return 0;
            float q = MathF.Round(v / step);
            return q >= 65535f ? (ushort)65535 : (ushort)q;
        }

        public static float FromUnsigned16(int q, float step) => q * step;

        public static short Signed16(float v, float step)
        {
            if (float.IsNaN(v)) return 0;
            float q = MathF.Round(v / step);
            if (q > 32767f) return 32767;
            if (q < -32768f) return -32768;
            return (short)q;
        }

        public static float FromSigned16(int q, float step) => (short)q * step;

        /// <summary>Stick axis -1..1 to a signed byte.</summary>
        public static sbyte Axis8(float v)
        {
            if (float.IsNaN(v)) return 0;
            if (v > 1f) v = 1f; else if (v < -1f) v = -1f;
            return (sbyte)MathF.Round(v * 127f);
        }

        public static float FromAxis8(sbyte q) => q / 127f;
    }
}
