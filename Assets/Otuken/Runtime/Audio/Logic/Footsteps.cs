using System;

namespace Otuken.Audio
{
    public enum StepClass { None = -1, Light = 0, Medium, Armored, Heavy }

    /// <summary>What the foot lands on. Craters are bare dirt; the rest of the steppe is grass.</summary>
    public enum Surface { Grass = 0, Dirt, Stone }

    /// <summary>One row of the footstep table (SPEC 14.3).</summary>
    public readonly struct StepSpec
    {
        public readonly float ThumpHz, Thump, Grit, Bright, Length, Jingle, LowWeight, Db, Audible;

        public StepSpec(float hz, float thump, float grit, float bright, float length, float jingle, float low, float db, float audible)
        {
            ThumpHz = hz; Thump = thump; Grit = grit; Bright = bright; Length = length; Jingle = jingle; LowWeight = low; Db = db; Audible = audible;
        }
    }

    /// <summary>
    /// Footstep rules, engine-free: class per gait, the 14.3 table, surface tint, listener offsets and the
    /// never-twice-in-a-row variant pick.
    /// </summary>
    public static class FootstepRules
    {
        public const int Variants = 5, Seed = 2207;
        public const float PitchJitter = 0.06f, ReferenceDistance = 4f;
        public const float SelfDb = -10f, AllyDb = -7f, EnemyDb = 0f;
        public const float MinSpeed = 0.6f;     // m/s below which nobody steps
        public const float CraterDepth = 0.08f; // m under base ground that counts as crater dirt

        static readonly StepSpec[] Table =
        {
            new StepSpec(130, 0.12f, 0.34f, 0.45f, 0.08f, 0f, 0f, -9f, 18f),     // light
            new StepSpec(95, 0.3f, 0.3f, 0.3f, 0.11f, 0f, 0.05f, -8f, 22f),      // medium
            new StepSpec(90, 0.3f, 0.28f, 0.3f, 0.12f, 0.09f, 0.05f, -7f, 24f),  // armored
            new StepSpec(52, 0.75f, 0.24f, 0.14f, 0.24f, 0f, 0.3f, -4f, 30f),    // heavy
        };

        public static StepSpec Spec(StepClass c) => Table[c < 0 ? 1 : (int)c];

        /// <summary>Gait steps string ("light", "medium", "armored", "heavy", "" = silent) and hover flag → class.</summary>
        public static StepClass ClassOf(string steps, bool hover)
        {
            if (hover) return StepClass.None;
            switch (steps)
            {
                case "light": return StepClass.Light;
                case "medium": return StepClass.Medium;
                case "armored": return StepClass.Armored;
                case "heavy": return StepClass.Heavy;
                default: return StepClass.None;
            }
        }

        public static Surface SurfaceAt(float groundHeight, float baseHeight) =>
            groundHeight < baseHeight - CraterDepth ? Surface.Dirt : Surface.Grass;

        /// <summary>The surface reshapes the step: dirt is grittier and duller, stone brighter with less thump.</summary>
        public static StepSpec Tint(StepSpec s, Surface surface)
        {
            switch (surface)
            {
                case Surface.Dirt: return new StepSpec(s.ThumpHz * 0.92f, s.Thump * 1.1f, MathF.Min(1f, s.Grit * 1.35f), s.Bright * 0.7f, s.Length * 1.1f, s.Jingle, s.LowWeight, s.Db, s.Audible);
                case Surface.Stone: return new StepSpec(s.ThumpHz * 1.15f, s.Thump * 0.8f, s.Grit * 0.8f, MathF.Min(1f, s.Bright * 1.5f), s.Length * 0.9f, s.Jingle, s.LowWeight, s.Db, s.Audible);
                default: return s;
            }
        }

        public static float OffsetDb(bool self, bool ally) => self ? SelfDb : ally ? AllyDb : EnemyDb;

        /// <summary>Metres walked per step: half the gait's stride (Gait.Pace read as stride metres).</summary>
        public static float StepLength(float pace) => MathF.Max(0.5f, pace * 0.5f);

        /// <summary>A random variant other than <paramref name="last"/> (5 variants, 14.3.1).</summary>
        public static int NextVariant(int last, Random rng)
        {
            int v = rng.Next(Variants - 1);
            return last >= 0 && v >= last ? v + 1 : v;
        }
    }

    /// <summary>Distance accumulator per unit: says when the next footstep falls. Engine-free.</summary>
    public sealed class StepTracker
    {
        readonly float[] _walked = new float[32];
        readonly float[] _lastX = new float[32], _lastZ = new float[32];
        readonly bool[] _seen = new bool[32];
        public readonly int[] LastVariant = new int[32];

        public StepTracker() { for (int i = 0; i < LastVariant.Length; i++) LastVariant[i] = -1; }

        /// <summary>Feed the unit's feet position each frame; true when a step lands now.</summary>
        public bool Step(int unit, float x, float z, bool grounded, float stepLength, float dt)
        {
            if (unit < 0 || unit >= _walked.Length) return false;
            if (!_seen[unit]) { _seen[unit] = true; _lastX[unit] = x; _lastZ[unit] = z; return false; }
            float dx = x - _lastX[unit], dz = z - _lastZ[unit];
            _lastX[unit] = x; _lastZ[unit] = z;
            float d = MathF.Sqrt(dx * dx + dz * dz);
            // teleports (respawn, swallow) and standing still reset the stride
            if (!grounded || dt <= 0f || d / dt < FootstepRules.MinSpeed || d > 4f) { _walked[unit] = MathF.Min(_walked[unit], stepLength * 0.5f); return false; }
            _walked[unit] += d;
            if (_walked[unit] < stepLength) return false;
            _walked[unit] -= stepLength;
            if (_walked[unit] > stepLength) _walked[unit] = 0f;
            return true;
        }

        public void Forget(int unit)
        {
            if (unit < 0 || unit >= _walked.Length) return;
            _seen[unit] = false; _walked[unit] = 0f; LastVariant[unit] = -1;
        }

        public void Clear() { for (int i = 0; i < _walked.Length; i++) Forget(i); }
    }
}
