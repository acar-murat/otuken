using System;

namespace Otuken.Vfx
{
    /// <summary>An engine-free linear RGB(A) colour so the recipe tables and rules test without Unity.</summary>
    public readonly struct Rgb : IEquatable<Rgb>
    {
        public readonly float R, G, B, A;

        public Rgb(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }

        public Rgb Lerp(Rgb to, float t) => new Rgb(R + (to.R - R) * t, G + (to.G - G) * t, B + (to.B - B) * t, A + (to.A - A) * t);
        public Rgb WithAlpha(float a) => new Rgb(R, G, B, a);
        public Rgb Scale(float k) => new Rgb(R * k, G * k, B * k, A);
        public float Max => MathF.Max(R, MathF.Max(G, B));

        public bool Equals(Rgb o) => R == o.R && G == o.G && B == o.B && A == o.A;
        public override bool Equals(object obj) => obj is Rgb o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(R, G, B, A);
        public override string ToString() => $"({R:0.###}, {G:0.###}, {B:0.###}, {A:0.###})";

        /// <summary>"e8b54a" or "#E8B54A" → colour (sRGB bytes read as given, like Godot's Color()).</summary>
        public static Rgb FromHex(string hex, Rgb fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            if (hex[0] == '#') hex = hex.Substring(1);
            if (hex.Length != 6 && hex.Length != 8) return fallback;
            if (!uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out uint v)) return fallback;
            if (hex.Length == 6) v = (v << 8) | 0xFF;
            return new Rgb(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
        }
    }

    /// <summary>The effect palette of SPEC 15.2 plus the recipe colours of 15.3-15.4.</summary>
    public static class FxPalette
    {
        public static readonly Rgb White = new Rgb(1f, 1f, 1f);
        public static readonly Rgb Gold = new Rgb(1f, 0.78f, 0.35f);
        public static readonly Rgb Star = new Rgb(0.75f, 0.88f, 1f);
        public static readonly Rgb Night = new Rgb(0.45f, 0.12f, 0.35f);
        public static readonly Rgb Curse = new Rgb(0.62f, 0.38f, 1f);
        public static readonly Rgb Tamu = new Rgb(1f, 0.32f, 0.18f);
        public static readonly Rgb Copper = new Rgb(0.95f, 0.52f, 0.22f);
        public static readonly Rgb Earth = new Rgb(0.42f, 0.31f, 0.2f);
        public static readonly Rgb Life = new Rgb(1f, 0.93f, 0.7f);
        public static readonly Rgb Grey = new Rgb(0.62f, 0.72f, 0.80f);
        public static readonly Rgb Sky = new Rgb(0.70f, 0.85f, 1f);
        public static readonly Rgb Venom = new Rgb(0.35f, 0.85f, 0.30f);
        public static readonly Rgb Drum = new Rgb(0.85f, 0.64f, 0.25f);
        public static readonly Rgb Spirit = new Rgb(0.55f, 0.85f, 0.95f);
        // recipe colours named in 15.3-15.4
        public static readonly Rgb Lament = new Rgb(1f, 0.45f, 0.2f);
        public static readonly Rgb SnareGreen = new Rgb(0.6f, 0.9f, 0.5f);
        public static readonly Rgb HuntGreen = new Rgb(0.85f, 1f, 0.7f);
        public static readonly Rgb Ember = new Rgb(1f, 0.45f, 0.12f);
        public static readonly Rgb DarkRed = new Rgb(0.55f, 0.08f, 0.06f);
        public static readonly Rgb DarkSmoke = new Rgb(0.1f, 0.08f, 0.1f);
        public static readonly Rgb GreySmoke = new Rgb(0.45f, 0.45f, 0.45f);
        public static readonly Rgb Dust = new Rgb(0.6f, 0.5f, 0.35f);
        public static readonly Rgb Dirt = new Rgb(0.38f, 0.27f, 0.17f);
        public static readonly Rgb DirtRing = new Rgb(0.6f, 0.5f, 0.35f, 0.8f);
        public static readonly Rgb Bone = new Rgb(0.95f, 0.92f, 0.84f);
        public static readonly Rgb SteelGrey = new Rgb(0.7f, 0.7f, 0.72f);
        public static readonly Rgb SnareBrown = new Rgb(0.5f, 0.36f, 0.22f);

        /// <summary>Damage text colour (15.3.1), kept here so UI and Vfx agree.</summary>
        public static readonly Rgb DamageText = new Rgb(1f, 0.48f, 0.4f);
    }

    /// <summary>Easing and colour-ramp maths of the primitives (SPEC 15.1). Engine-free.</summary>
    public static class FxMath
    {
        public const float GlowAlpha = 0.3f, GlowMaxSize = 1.6f, RampAlpha = 0.75f, SmokeAlpha = 0.42f;
        public const float FadeNear = 0.8f, FadeFar = 3.2f;

        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        public static float EaseOutExpo(float t) => t >= 1f ? 1f : 1f - MathF.Pow(2f, -10f * Clamp01(t));

        public static float EaseOutBack(float t)
        {
            t = Clamp01(t);
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>Glow size: min(size × 0.6, 1.6) (15.1, readability 15.5.1).</summary>
        public static float GlowSize(float size) => MathF.Min(size * 0.6f, GlowMaxSize);

        /// <summary>Ring alpha over its life: × (1 − k²).</summary>
        public static float RingAlpha(float k) => 1f - Clamp01(k) * Clamp01(k);

        /// <summary>Beam fade: thickness eases in over 0.16 s (ease-out-back), alpha falls with k².</summary>
        public static float BeamAlpha(float k) => 1f - Clamp01(k) * Clamp01(k);

        /// <summary>
        /// The colour ramp: white-hot birth (lerp to white by hot × 0.25), true colour at 18%, darker at 55%,
        /// alpha × 0.75 overall, gone at the end.
        /// </summary>
        public static Rgb Ramp(Rgb c, float k, float hot = 1f)
        {
            k = Clamp01(k);
            Rgb birth = c.Lerp(FxPalette.White, hot * 0.25f);
            Rgb dark = c.Scale(0.55f);
            Rgb col;
            float a;
            if (k < 0.18f) { col = birth.Lerp(c, k / 0.18f); a = 1f; }
            else if (k < 0.55f) { float u = (k - 0.18f) / 0.37f; col = c.Lerp(dark, u); a = 1f - 0.3f * u; }
            else { float u = (k - 0.55f) / 0.45f; col = dark; a = 0.7f * (1f - u); }
            return col.WithAlpha(a * RampAlpha * c.A);
        }

        /// <summary>Near-camera fade factor (0 at 0.8 m, 1 from 3.2 m) so effects never blind the player.</summary>
        public static float CameraFade(float distance) => Clamp01((distance - FadeNear) / (FadeFar - FadeNear));

        /// <summary>Fire-zone flame count by area: 16-70 particles (15.1 fire_zone).</summary>
        public static int FlameCount(float radius) => Math.Clamp((int)MathF.Round(16f + radius * radius * 6f), 16, 70);

        /// <summary>Crater debris: 14 cubes per metre of radius (15.1 dirt).</summary>
        public static int DirtCount(float radius) => Math.Clamp((int)MathF.Round(14f * radius), 4, 90);
    }
}
