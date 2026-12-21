using System;
using Otuken.Core;

namespace Otuken.Vfx
{
    /// <summary>What a host-confirmed hit shows on this device.</summary>
    public struct HitVisual
    {
        public bool Flash;          // additive overlay on the hit unit's renderers
        public Rgb FlashColor;      // white body, gold headshot
        public float FlashTime;     // 80 ms
        public int Sparks;
        public bool SparksInAttackerColor;   // else GOLD (armour absorbed)
        public Rgb SparkColor;
        public bool ShieldRing;     // pools took it all: a small bone-white ring in front of the target
        public float Hitstop;       // seconds of Animator pause on attacker and victim, capped
    }

    /// <summary>
    /// Confirmed-hit rules (SPEC 4.6, 15.3.1), engine-free. Only call from IMatchEvents.Hit: the hit flash,
    /// hit sparks and hitstop never come from a local guess. Over-time pulses show nothing.
    /// </summary>
    public static class HitFeedback
    {
        public static HitVisual For(in HitEvent e)
        {
            var v = new HitVisual();
            if (e.Kind == HitKind.OverTime || e.TargetIndex < 0) return v;
            v.Flash = true;
            v.FlashColor = e.Kind == HitKind.Headshot ? FxPalette.Gold : FxPalette.White;
            v.FlashTime = FeelDefaults.HitFlash;
            if (e.Kind == HitKind.Absorbed)
            {
                v.Sparks = 6;
                v.SparkColor = FxPalette.Gold;
                v.ShieldRing = true;
            }
            else
            {
                v.Sparks = 7;
                v.SparksInAttackerColor = true;
                v.SparkColor = FxPalette.White;
            }
            v.Hitstop = MathF.Max(0f, MathF.Min(e.Hitstop, FeelDefaults.HitstopCap));
            return v;
        }

        /// <summary>The attacker's hero colour (sparks), white for the environment or an unknown hero.</summary>
        public static Rgb HeroColor(string heroKey)
        {
            var h = HeroCatalog.Get(heroKey);
            return h == null ? FxPalette.White : Rgb.FromHex(h.Stats.ColorHex, FxPalette.White);
        }
    }
}
