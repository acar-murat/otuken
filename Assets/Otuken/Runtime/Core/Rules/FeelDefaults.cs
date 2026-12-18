namespace Otuken.Core
{
    /// <summary>
    /// Game-feel numbers from docs/SPEC.md 4.6, as engine-free defaults. The tunable copy is the FeelConstants
    /// ScriptableObject, which starts from these values. G = Godot parity, P = proposed, tune on a device.
    ///
    /// Golden rule: everything here except the "simulation" group is LOCAL and COSMETIC. It never writes host
    /// state and never changes global time (never the global time scale; slow motion only in killcam/replay).
    /// Marker, tick, headshot sound, hit flash, damage numbers and haptics fire only on host-confirmed hits;
    /// muzzle flash, shot sound, viewmodel kick and impact sparks play on the press frame.
    /// </summary>
    public static class FeelDefaults
    {
        // hit marker (G)
        public const float MarkerInnerRadius = 8f, MarkerOuterRadius = 17f, MarkerOuterHead = 22f, MarkerOuterKill = 24f; // px
        public const float MarkerPopScale = 1.35f, MarkerPopTime = 0.08f;
        public const float MarkerLife = 0.3f, MarkerLifeKill = 0.45f, KillRingRadius = 30f;
        // damage numbers (G)
        public const float DamageNumberMergeGap = 1f, DamageNumberSize = 34f, DamageNumberSizeHead = 42f;
        public const float DamageNumberSwell = 1.45f, DamageNumberSwellTime = 0.12f, DamageNumberLife = 1.4f;
        // hit sounds (G + P throttle)
        public const float HitTickDb = -9f, HitTickLength = 0.035f, HitTickMinInterval = 0.05f;
        public const float HeadshotDb = -3f, HeadshotLength = 0.16f;
        // flashes (P hit flash, G hurt)
        public const float HitFlash = 0.08f;
        public const float HurtFlash = 0.45f;
        public const float HitArcFade = 1.2f, HitArcMerge = 2f; public const int HitArcMax = 6;
        // trauma shake (P): shake = trauma^2
        public const float TraumaDamageTaken = 0.15f;
        public const float TraumaExplosionNear = 0.3f;
        public const float TraumaEnemyUltNear = 0.6f;
        public const float TraumaSlamNear = 0.2f, TraumaSlamRange = 8f;
        public const float TraumaOwnFire = 0f;
        public const float TraumaDecayPerSecond = 1.2f;
        public const float ShakeMaxRollDeg = 1.5f;
        public const float GodotShakeScale = 0.02f, GodotShakeDecay = 2.5f; // G reference: trauma 1 ~ strongest Godot shake
        // viewmodel and melee swing (G)
        public const float ViewKickZ = 0.06f, ViewKickPitch = 0.1f, ViewKickDecay = 8f;
        public const float MeleeSwingAmplitude = 0.9f, MeleeSwingDecay = 4f;
        // FOV kick (P)
        public const float FovKickDash = 4f, FovKickUlt = 6f, FovKickReturn = 0.2f, FovBase = 72f, FovKickMax = 8f;
        // local hitstop (P): melee and ult hits only, never projectiles
        public const float HitstopLight = 0.05f;   // wolf claws
        public const float HitstopHeavy = 0.09f;   // tank melee, Tiger's Leap landing
        public const float HitstopCap = 0.12f;
        public const float HitstopEarthshaker = 0.15f; // test value, above the cap on purpose
        // impact frame (P)
        public const float ImpactFrame = 0.033f;
        // low HP (G)
        public const float LowHpFraction = 0.3f, LowHpPulse = 5f;
        // haptics (G + P throttle)
        public const float HapticKill = 0.045f, HapticKillStrength = 0.8f, HapticHead = 0.018f, HapticHeadStrength = 0.4f, HapticThrottle = 0.08f;
        // response targets
        public const float ResponseTarget = 0.1f, ResponseTargetPhone = 0.03f;

        // ---- simulation (NOT cosmetic: identical on host and clients) [DECIDE] ----
        public const float CoyoteTime = 0.1f;
        public const float InputBuffer = 0.12f;    // jump, alt, skill, skill2, ult; newest press wins
    }

    /// <summary>Feedback tier of a confirmed hit.</summary>
    public enum HitKind
    {
        Body = 0,
        Headshot,
        Absorbed,   // only pools took it
        OverTime,   // DoT and zone pulses: quiet, no marker or tick
        Kill,
    }

    /// <summary>
    /// The single hit-feedback event (IMatchEvents.Hit). Gameplay raises it from the authoritative damage result
    /// (clients: from the replicated hit confirm). UI (marker, numbers), Audio (tick, headshot, kill) and Vfx
    /// (hit flash, hitstop, impact frame) subscribe. Consumers are cosmetic only.
    /// </summary>
    public struct HitEvent
    {
        public int SourceIndex;     // -1 environment
        public int TargetIndex;
        public HitKind Kind;
        public float Amount;        // post-multiplier
        public bool Melee;
        public bool Ult;
        public bool Killed;
        public float X, Y, Z;       // hit point
        public float Hitstop;       // seconds of local animation pause on attacker and victim (0 = none)

        public static HitKind KindOf(DamageResult r, bool headshot, bool overTime)
        {
            if (r.Killed) return HitKind.Kill;
            if (overTime) return HitKind.OverTime;
            if (headshot) return HitKind.Headshot;
            return r.HealthLost <= 0f ? HitKind.Absorbed : HitKind.Body;
        }

        /// <summary>Melee and ult hits only (never projectiles): light 50 ms, heavy 90 ms, capped at 120 ms.</summary>
        public static float HitstopFor(bool melee, bool ult, bool heavy, bool projectile)
        {
            if (projectile || (!melee && !ult)) return 0f;
            float t = heavy || ult ? FeelDefaults.HitstopHeavy : FeelDefaults.HitstopLight;
            return t > FeelDefaults.HitstopCap ? FeelDefaults.HitstopCap : t;
        }
    }
}
