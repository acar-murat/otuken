using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// Tunable game-feel values (docs/SPEC.md 4.6), exposed live in the developer panel. One asset at
    /// Resources/Otuken/FeelConstants; without it <see cref="Current"/> uses <see cref="FeelDefaults"/>.
    /// Local and cosmetic only, except CoyoteTime and InputBuffer, which the host applies identically.
    /// Never change the global time scale for any of these.
    /// </summary>
    [CreateAssetMenu(menuName = "Otuken/Feel Constants", fileName = "FeelConstants")]
    public sealed class FeelConstants : ScriptableObject
    {
        public const string ResourcePath = "Otuken/FeelConstants";

        [Header("Hit feedback (confirmed hits)")]
        public float MarkerLife = FeelDefaults.MarkerLife;
        public float MarkerLifeKill = FeelDefaults.MarkerLifeKill;
        public float MarkerPopScale = FeelDefaults.MarkerPopScale;
        public float DamageNumberLife = FeelDefaults.DamageNumberLife;
        public float HitTickMinInterval = FeelDefaults.HitTickMinInterval;
        public float HitFlash = FeelDefaults.HitFlash;
        public float HurtFlash = FeelDefaults.HurtFlash;

        [Header("Local hitstop (melee and ult only)")]
        public float HitstopLight = FeelDefaults.HitstopLight;
        public float HitstopHeavy = FeelDefaults.HitstopHeavy;
        public float HitstopCap = FeelDefaults.HitstopCap;
        public float HitstopEarthshaker = FeelDefaults.HitstopEarthshaker;
        public float ImpactFrame = FeelDefaults.ImpactFrame;

        [Header("Camera")]
        public float TraumaDamageTaken = FeelDefaults.TraumaDamageTaken;
        public float TraumaExplosionNear = FeelDefaults.TraumaExplosionNear;
        public float TraumaEnemyUltNear = FeelDefaults.TraumaEnemyUltNear;
        public float TraumaSlamNear = FeelDefaults.TraumaSlamNear;
        public float TraumaDecayPerSecond = FeelDefaults.TraumaDecayPerSecond;
        public float ShakeMaxRollDeg = FeelDefaults.ShakeMaxRollDeg;
        public float FovKickDash = FeelDefaults.FovKickDash;
        public float FovKickUlt = FeelDefaults.FovKickUlt;
        public float FovKickReturn = FeelDefaults.FovKickReturn;
        public float ViewKickZ = FeelDefaults.ViewKickZ;
        public float ViewKickPitch = FeelDefaults.ViewKickPitch;
        public float ViewKickDecay = FeelDefaults.ViewKickDecay;

        [Header("Haptics")]
        public float HapticKill = FeelDefaults.HapticKill;
        public float HapticHead = FeelDefaults.HapticHead;
        public float HapticThrottle = FeelDefaults.HapticThrottle;

        [Header("Simulation (host applies the same values)")]
        public float CoyoteTime = FeelDefaults.CoyoteTime;
        public float InputBuffer = FeelDefaults.InputBuffer;

        static FeelConstants _current;

        public static FeelConstants Current
        {
            get
            {
                if (_current != null) return _current;
                _current = Resources.Load<FeelConstants>(ResourcePath);
                if (_current == null) _current = CreateInstance<FeelConstants>();
                return _current;
            }
        }
    }
}
