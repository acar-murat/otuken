using System;

namespace Otuken.Core
{
    /// <summary>
    /// World units and engine-wide constants. Metres, seconds, radians, Y-up.
    /// "M" is the old prototype scale (1.85); every value below is already multiplied out.
    /// </summary>
    public static class WorldConst
    {
        public const float M = 1.85f;

        public const int SimulationHz = 60;              // fixed tick (Time.fixedDeltaTime = 1/60)
        public const float SimulationDt = 1f / SimulationHz;
        public const int BotThinkEveryNTicks = 3;        // 20 Hz, staggered by unit index
        public const int SnapshotHz = 15;                // host -> clients unit snapshots
        public const float PulseInterval = 0.5f;         // shared damage/heal-over-time clock

        public const float Gravity = 24f;
        public const float JumpSpeed = 7.5f;             // apex about 1.17 m
        public const float Acceleration = 12f;           // vel += (target - vel) * min(1, dt * 12), ground and air
        public const float CapsuleHeight = 2f;           // every hero; radius is per kit
        public const float EyeHeight = 1.62f;
        public const float HeadLine = 1.5f;              // projectile hit above feet + 1.5 is a headshot
        public const float ChestHeight = 1.15f;          // bot aim point
        public const float FloorMaxAngleDeg = 48f;
        public const float FloorSnap = 0.6f;
        public const float WallMinSlideAngleDeg = 10f;
        public const float PitchLimit = 1.35f;
        public const float MinMoveSpeed = 0.3f;

        // Field: 112 x 72 m centred on the origin, lanes along X.
        public const float FieldHalfX = 56f;
        public const float FieldHalfZ = 36f;
        public const float ProjectileCullMargin = 6f;
        public const float ProjectileCullY = -20f;
        public const float AntiSinkDepth = 0.35f;

        // Escape hop out of craters.
        public const float HopSlowFraction = 0.3f;
        public const float HopBelowGround = 0.4f;
        public const float HopAfter = 0.6f;
        public const float HopSpeedFactor = 1.2f;        // x JumpSpeed = 9 m/s
        public const float HopRest = 0.6f;

        // Craters.
        public const float MaxCraterDepth = 1.2f;
        public const float NavRebakeDelay = 0.6f;
    }

    /// <summary>Damage, heal, pool and ultimate-charge numbers shared by every hero.</summary>
    public static class CombatRules
    {
        public const float HeadshotMul = 1.5f;
        public const float GiantHeadshotMul = 3f;     // Tepegöz
        public const float LamentMul = 1.25f;
        public const float Lament2Mul = 1.5f;
        public const float NightmareMul = 0.7f;
        public const float MarkMul = 1.25f;
        public const float FrontHalfAngle = 1.25f;    // "from the front" test, radians off facing
        public const float FeltShieldMul = 0.15f;
        public const float FeltShieldSpeedMul = 0.6f;
        public const float ArmourCut = 0.3f;          // armour takes 70% of a hit while it lasts

        public const float ShieldRegenPerSecond = 35f;
        public const float ShieldRegenDelay = 3f;     // since the last absorb call (even a fully blocked one)
        public const float OverhealthDecayPerSecond = 3f;

        public const float UltMax = 100f;
        public const float UltPerSecond = 0.9f;       // while alive
        public const float UltDamageDivisor = 6f;     // dealt / 6 (post-multiplier, pools included)
        public const float UltHealDivisor = 5f;       // actual heal / 5 (self-heals count)
        public const float UltPerKill = 10f;

        public const float GuiltTime = 12f;           // a kill makes the killer guilty toward the victim's team
        public const float AssistWindow = 8f;
        public const bool AssistHumansOnly = true;
        public const float StreakWindow = 4f;         // DOUBLE, TRIPLE ... (UI only)

        public const float AbilityRetryDelay = 0.4f;  // an ability that found no target can be retried after this
        public const float InitialAltCooldown = 0f;   // per life start; cooldowns are not reset on respawn
        public const float InitialSkill1Cooldown = 2f;
        public const float InitialSkill2Cooldown = 1f;

        public static float GravityFor(ProjectileKind kind)
        {
            switch (kind)
            {
                case ProjectileKind.Axe: return 9f;
                case ProjectileKind.Stone: return 3f;
                case ProjectileKind.VenomSpit: return 6f;   // own kind, gravity 6 (SPEC 19.9.3)
                case ProjectileKind.Snare: return 14f;
                case ProjectileKind.Ember: return 14f;
                default: return 0f;
            }
        }
    }

    /// <summary>Small, deterministic math helpers (System.MathF only).</summary>
    public static class CombatMath
    {
        public const float Pi = 3.14159265358979f;
        public const float TwoPi = Pi * 2f;

        /// <summary>Unity yaw convention: yaw 0 looks along +Z, positive turns clockwise seen from above.</summary>
        public static void Forward(float yaw, out float x, out float z)
        {
            x = MathF.Sin(yaw);
            z = MathF.Cos(yaw);
        }

        /// <summary>Yaw that looks from (fromX, fromZ) toward (toX, toZ).</summary>
        public static float YawTo(float fromX, float fromZ, float toX, float toZ) => MathF.Atan2(toX - fromX, toZ - fromZ);

        /// <summary>Absolute angle difference in [0, pi].</summary>
        public static float AngleDiff(float a, float b)
        {
            float d = (a - b) % TwoPi;
            if (d < 0f) d += TwoPi;
            if (d > Pi) d = TwoPi - d;
            return d;
        }

        /// <summary>True when "from" is within halfAngle of the facing of a unit at (x, z) with this yaw.</summary>
        public static bool IsFrontal(float x, float z, float yaw, float fromX, float fromZ, float halfAngle = CombatRules.FrontHalfAngle)
            => AngleDiff(YawTo(x, z, fromX, fromZ), yaw) < halfAngle;

        public static float Distance2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx, dz = az - bz;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Godot yaw g (direction cos g, sin g on X/Z) to Unity yaw (sin u, cos u).</summary>
        public static float YawFromGodot(float godotYaw) => Pi * 0.5f - godotYaw;
    }

    /// <summary>Movement speed formula.</summary>
    public static class MovementRules
    {
        /// <summary>
        /// kit speed x mode multiplier (CTF carrier 0.85) x 0.6 under Felt Shield x (1 + haste - slow) x 0.5 when
        /// pinned, never below 0.3 m/s.
        /// </summary>
        public static float Speed(float kitSpeed, float modeMul, StatusSet s)
        {
            float v = kitSpeed * modeMul;
            if (s.Has(StatusId.FeltShield)) v *= CombatRules.FeltShieldSpeedMul;
            v *= 1f + s.Value(StatusId.Haste) - s.Value(StatusId.Slow);
            if (s.Has(StatusId.Pinned)) v *= 0.5f;
            return v < WorldConst.MinMoveSpeed ? WorldConst.MinMoveSpeed : v;
        }

        /// <summary>
        /// Vertical motion under gravity for one tick, exact for constant acceleration (y += v dt - g dt^2 / 2), so a
        /// 7.5 m/s jump peaks at 1.17 m and lands after 0.625 s at any tick rate (SPEC 20.2.8). Use this, not Euler.
        /// </summary>
        public static void StepVertical(ref float y, ref float vy, float dt)
        {
            y += vy * dt - 0.5f * WorldConst.Gravity * dt * dt;
            vy -= WorldConst.Gravity * dt;
        }

        /// <summary>One step of the horizontal velocity ease toward the wanted velocity.</summary>
        public static float Ease(float current, float target, float dt)
        {
            float k = dt * WorldConst.Acceleration;
            if (k > 1f) k = 1f;
            return current + (target - current) * k;
        }
    }

    /// <summary>A repeating clock that reports how many pulses happened this step.</summary>
    public struct PulseClock
    {
        public float Interval;
        public float Elapsed;

        /// <param name="fireAtStart">Zones fire on their first frame (tick starts at 0); unit clocks do not.</param>
        public PulseClock(float interval, bool fireAtStart)
        {
            Interval = interval;
            Elapsed = fireAtStart ? interval : 0f;
        }

        public int Step(float dt)
        {
            Elapsed += dt;
            int n = 0;
            while (Elapsed >= Interval && Interval > 0f)
            {
                Elapsed -= Interval;
                n++;
            }
            return n;
        }
    }
}
