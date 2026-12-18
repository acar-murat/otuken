using System;
using Otuken.Core;

// Engine-free: the numbers and scoring of the bot brain (SPEC 5). The brain feeds them plain floats so every
// decision here is covered by EditMode tests.
namespace Otuken.AI
{
    /// <summary>Bot constants from SPEC 5, in metres and seconds.</summary>
    public static class BotTuning
    {
        public const float SightRange = 7.6f * WorldConst.M;        // 14.06 m
        public const float NightmareSight = 6f;
        public const float SpawnIgnoreRadius = 2f * WorldConst.M;   // 3.7 m
        public const float LowTargetBonus = 2.22f;
        public const float LowTargetFraction = 0.4f;
        public const float RetargetMin = 0.18f, RetargetMax = 0.3f;

        public const float ApproachSlack = 0.925f, BackOffSlack = 1.295f, StraightApproach = 4f;
        public const float StrafeFlipMin = 0.7f, StrafeFlipMax = 1.8f;

        public const float KitRetreatFraction = 0.5f, KitRange = 9f, HomeRetreatFraction = 0.28f;
        public const float HomeArrive = 2f * WorldConst.M;          // 3.7 m

        public const float WardRange = 11f * WorldConst.M;          // 20.35 m
        public const float WardHumanBias = 0.08f, WardLeash = 3.33f, WardIdleDistance = 2.96f, WardIdleBelow = 0.95f;
        public const float WardCombatMix = 0.4f;

        public const float GoalOffset = 0.9f * WorldConst.M;        // per axis
        public const float GoalRerollMin = 3f, GoalRerollMax = 6f;

        public const float StuckCheck = 0.5f, StuckDistance = 0.259f, StuckWander = 0.7f;

        public const float LeadFactor = 0.85f, JitterRate = 4f, JitterPitch = 0.4f, FireRangeShare = 0.92f, MeleeTargetRadius = 0.6f;

        public const float RepathMove = 1.5f, RepathEvery = 0.6f, WaypointReach = 0.6f;
        public const float HurtAllyRange = 15f, HurtAllyFraction = 0.5f;
    }

    /// <summary>Where the brain wants to go this think.</summary>
    public enum RetreatChoice { None = 0, Kit, Home }

    /// <summary>Pure decisions of the brain. All fractions are total HP (health + armour + shield) over max.</summary>
    public static class BotMath
    {
        /// <summary>SPEC 5.2.3: 14.06 m, blind 0, nightmare 6 m.</summary>
        public static float SightRange(bool blind, bool nightmare)
            => blind ? 0f : (nightmare ? BotTuning.NightmareSight : BotTuning.SightRange);

        /// <summary>SPEC 5.2.5: distance, minus 2.22 m below 40% total HP. Lowest wins.</summary>
        public static float TargetScore(float distance, float totalFraction)
            => totalFraction < BotTuning.LowTargetFraction ? distance - BotTuning.LowTargetBonus : distance;

        /// <summary>SPEC 5.2.4: untouchable, disguised and (outside FFA) foes near their own spawn are ignored.</summary>
        public static bool Ignored(bool untouchable, bool disguised, bool ffa, float distanceToOwnSpawn)
            => untouchable || disguised || (!ffa && distanceToOwnSpawn < BotTuning.SpawnIgnoreRadius);

        /// <summary>SPEC 5.2.6: fire (and "ready" abilities) only after seen &gt; reaction.</summary>
        public static bool Ready(bool hasTarget, float seen, float reaction) => hasTarget && seen > reaction;

        /// <summary>SPEC 5.3.1.</summary>
        public static float PreferredDistance(Kit kit)
        {
            switch (kit)
            {
                case Kit.Tank: return 0.481f;
                case Kit.Wolf: return 0.37f;
                case Kit.Archer: return 6.66f;
                default: return 5.365f;
            }
        }

        /// <summary>SPEC 5.3.3.</summary>
        public static float StrafeWeight(Kit kit) => kit == Kit.Tank || kit == Kit.Wolf ? 0.35f : 0.8f;

        /// <summary>SPEC 5.3.2: +1 approach, -1 back off, 0 hold.</summary>
        public static int RangeIntent(float distance, float preferred)
        {
            if (distance > preferred + BotTuning.ApproachSlack) return 1;
            if (distance < preferred - BotTuning.BackOffSlack) return -1;
            return 0;
        }

        /// <summary>
        /// SPEC 5.3.4. Below 50%: the nearest ready kit within 9 m. Below 28%: that kit if it is nearer than home,
        /// otherwise home unless a tank, in FFA, or already within 3.7 m of home. Kits only when the bot wants one.
        /// kitDistance &lt; 0 means no ready kit.
        /// </summary>
        public static RetreatChoice Retreat(float totalFraction, bool wantsKit, float kitDistance, float homeDistance, bool tank, bool ffa)
        {
            bool kit = wantsKit && kitDistance >= 0f;
            if (kit && totalFraction < BotTuning.KitRetreatFraction && kitDistance <= BotTuning.KitRange) return RetreatChoice.Kit;
            if (totalFraction >= BotTuning.HomeRetreatFraction) return RetreatChoice.None;
            if (kit && (ffa || kitDistance < homeDistance)) return RetreatChoice.Kit;
            if (tank || ffa || homeDistance <= BotTuning.HomeArrive) return RetreatChoice.None;
            return RetreatChoice.Home;
        }

        /// <summary>SPEC 5.3.5: lower is a better ward. The human player counts 0.08 lower.</summary>
        public static float WardScore(float healthFraction, bool human) => human ? healthFraction - BotTuning.WardHumanBias : healthFraction;

        /// <summary>SPEC 5.4.3: melee reach + own radius + 0.6 x target radius, or 92% of the projectile range.</summary>
        public static float FireRange(AbilityShape shape, float range, float ownRadius, float targetRadius)
            => shape == AbilityShape.Melee ? range + ownRadius + BotTuning.MeleeTargetRadius * targetRadius : range * BotTuning.FireRangeShare;

        /// <summary>SPEC 5.4.1: horizontal lead time = distance / speed x 0.85 (0 for non-projectiles).</summary>
        public static float LeadTime(float distance, float projectileSpeed)
            => projectileSpeed > 0f ? distance / projectileSpeed * BotTuning.LeadFactor : 0f;

        /// <summary>SPEC 5.4.2: one low-pass step toward the current random goal at rate dt x 4.</summary>
        public static float JitterStep(float current, float goal, float dt)
        {
            float k = dt * BotTuning.JitterRate;
            if (k > 1f) k = 1f;
            return current + (goal - current) * k;
        }

        /// <summary>Thinks run on ticks where (tick + index) % 3 == 0 (SPEC 5.2.1, 20 Hz staggered).</summary>
        public static bool IsThinkTick(int tick, int unitIndex) => (tick + unitIndex) % WorldConst.BotThinkEveryNTicks == 0;

        /// <summary>World direction to view-relative move axes (yaw 0 = +Z, clockwise), length clamped to 1.</summary>
        public static void ToMoveAxes(float dirX, float dirZ, float yaw, out float moveX, out float moveY)
        {
            float s = MathF.Sin(yaw), c = MathF.Cos(yaw);
            moveY = dirX * s + dirZ * c;   // forward (sin, cos)
            moveX = dirX * c - dirZ * s;   // right (cos, -sin)
            float len = MathF.Sqrt(moveX * moveX + moveY * moveY);
            if (len > 1f) { moveX /= len; moveY /= len; }
        }
    }

    /// <summary>Small seeded xorshift generator, one per bot: no UnityEngine.Random, deterministic per match seed.</summary>
    public struct BotRng
    {
        uint _s;

        public BotRng(int seed, int stream)
        {
            _s = (uint)(seed * 73856093) ^ (uint)((stream + 1) * 19349663) ^ 0x9E3779B9u;
            if (_s == 0) _s = 1;
        }

        public uint Next()
        {
            _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
            return _s;
        }

        /// <summary>[0, 1).</summary>
        public float Value() => (Next() >> 8) * (1f / 16777216f);
        public float Range(float min, float max) => min + (max - min) * Value();
        public float Sign() => (Next() & 1) == 0 ? -1f : 1f;
    }
}
