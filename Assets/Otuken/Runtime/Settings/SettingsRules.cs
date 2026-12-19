using System;
using System.Text;
using Otuken.Core;

// Engine-free: clamping, presets and defaults are plain C# so EditMode tests cover them (docs/SPEC.md 9.1, 9.2).
namespace Otuken.Settings
{
    /// <summary>Quality presets by index: 0 Low, 1 Medium, 2 High, 3 Custom (read-only, never picked directly).</summary>
    public static class QualityPreset
    {
        public const int Low = 0, Medium = 1, High = 2, Custom = 3;

        /// <summary>Shadow distance in metres per shadow setting (off, low 35 m, high 60 m).</summary>
        public static readonly float[] ShadowDistance = { 0f, 35f, 60f };
        public static readonly int[] ShadowCascades = { 1, 1, 2 };
        public static readonly int[] ShadowAtlas = { 1024, 1024, 2048 };
        /// <summary>Grass density per grass setting (off, sparse, full).</summary>
        public static readonly float[] GrassDensity = { 0f, 0.5f, 1f };

        public static int PlatformDefault(bool mobile) => mobile ? Medium : High;

        /// <summary>Write a preset's render scale, shadows and grass into the settings.</summary>
        public static void ApplyTo(GameSettings s, int preset)
        {
            if (preset < Low || preset > High) return;
            s.Quality = preset;
            s.RenderScale = GameSettings.PresetRenderScale[preset];
            s.Shadows = GameSettings.PresetShadows[preset];
            s.Grass = GameSettings.PresetGrass[preset];
        }

        /// <summary>The preset whose three values match exactly, else Custom (9.2.1).</summary>
        public static int Match(float renderScale, int shadows, int grass)
        {
            for (int p = Low; p <= High; p++)
                if (MathF.Abs(GameSettings.PresetRenderScale[p] - renderScale) < 0.001f
                    && GameSettings.PresetShadows[p] == shadows && GameSettings.PresetGrass[p] == grass)
                    return p;
            return Custom;
        }
    }

    /// <summary>Ranges, steps and clamping of every <see cref="GameSettings"/> field (SPEC 9.1 table).</summary>
    public static class SettingsRules
    {
        public const int NameMax = 16;
        public const int AvatarCount = 52;           // 12 hero tokens + 40 rune emblems (8.2.26)
        public const int MaxRenderRows = 1080;       // 9.2.2
        public const float RenderScaleMin = 0.5f, RenderScaleMax = 1f, RenderScaleStep = 0.05f;
        public const float SensitivityMin = 0.4f, SensitivityMax = 2f, SensitivityStep = 0.1f;
        public const float HudScaleMin = 0.7f, HudScaleMax = 1.4f, HudScaleStep = 0.05f;
        public const float OpacityMin = 0.3f, OpacityMax = 1f, OpacityStep = 0.1f;
        public const float GyroMin = 0.25f, GyroMax = 3f, GyroStep = 0.25f;
        public const float VoiceVolumeMax = 1.5f;
        public const float MicMin = 0.5f, MicMax = 2.5f, MicStep = 0.25f;
        public const float VolumeStep = 0.1f;
        public const int MobileFpsDefault = 30;

        public static readonly int[] FpsCaps = { 30, 60, 90, 120, 0 };   // 0 = none
        public static readonly string[] Resolutions =
        {
            "1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3200x1800", "3840x2160",
        };
        public static readonly string[] NameStems = { "Alp", "Bögü", "Kaya", "Tonga", "Bilge", "Ilteriş", "Toygar", "Ayaz" };

        /// <summary>
        /// Clamp every value, resolve platform defaults (quality -1, fps cap -1) and re-match the quality preset.
        /// Runs on load and after every change, so a hand-edited file can never break the game.
        /// </summary>
        public static void Normalize(GameSettings s, bool mobile)
        {
            if (s.Version < 1) s.Version = 1;
            s.PlayerName = CleanName(s.PlayerName);
            s.Avatar = Clamp(s.Avatar, 0, AvatarCount - 1);
            if (s.PlayerId == null || s.PlayerId.Length != 16 || !IsHex(s.PlayerId)) s.PlayerId = "";
            s.Perf = Clamp(s.Perf, 0, 2);
            s.Language = s.Language == "en" ? "en" : "tr";
            if (string.IsNullOrEmpty(s.Map)) s.Map = "otuken";
            if (s.Hero == null || HeroCatalog.Get(s.Hero) == null) s.Hero = "bozkurt";
            if (s.Difficulty < Difficulty.Easy || s.Difficulty > Difficulty.Hard) s.Difficulty = Difficulty.Normal;

            // graphics
            s.Shadows = Clamp(s.Shadows, 0, 2);
            s.Grass = Clamp(s.Grass, 0, 2);
            s.RenderScale = Snap(Clamp(s.RenderScale, RenderScaleMin, RenderScaleMax), RenderScaleStep);
            if (s.Quality < 0 || s.Quality > QualityPreset.Custom) QualityPreset.ApplyTo(s, QualityPreset.PlatformDefault(mobile));
            else s.Quality = QualityPreset.Match(s.RenderScale, s.Shadows, s.Grass);
            if (s.FpsCap < 0 || Array.IndexOf(FpsCaps, s.FpsCap) < 0) s.FpsCap = mobile ? MobileFpsDefault : 0;
            s.WindowMode = Clamp(s.WindowMode, 0, 2);
            if (s.Resolution == null || (s.Resolution.Length > 0 && Array.IndexOf(Resolutions, s.Resolution) < 0)) s.Resolution = "";

            // sound
            s.Volume = Clamp01(s.Volume);
            s.MusicVolume = Clamp01(s.MusicVolume);
            s.SfxVolume = Clamp01(s.SfxVolume);
            s.LinesVolume = Clamp01(s.LinesVolume);
            s.AmbienceVolume = Clamp01(s.AmbienceVolume);

            // voice
            s.VoiceMode = Clamp(s.VoiceMode, 0, 2);
            s.VoiceVolume = Clamp(s.VoiceVolume, 0f, VoiceVolumeMax);
            s.NoiseSuppression = Clamp(s.NoiseSuppression, 0, 2);
            s.MicSensitivity = Snap(Clamp(s.MicSensitivity, MicMin, MicMax), MicStep);

            // controls
            s.Sensitivity = Snap(Clamp(s.Sensitivity, SensitivityMin, SensitivityMax), SensitivityStep);
            s.HudScale = Snap(Clamp(s.HudScale, HudScaleMin, HudScaleMax), HudScaleStep);
            s.ButtonOpacity = Clamp(s.ButtonOpacity, OpacityMin, OpacityMax);
            s.GyroSensitivity = Snap(Clamp(s.GyroSensitivity, GyroMin, GyroMax), GyroStep);
            if (s.KeyBindingsJson == null) s.KeyBindingsJson = "";
            if (s.TouchLayoutJson == null) s.TouchLayoutJson = "";
        }

        /// <summary>
        /// Settle the quality preset after an edit: a newly picked preset (0..2) writes its three values; otherwise a
        /// hand change of render scale, shadows or grass re-matches a preset or becomes Custom (9.2.1).
        /// </summary>
        public static void SettleQuality(GameSettings before, GameSettings after)
        {
            if (after.Quality != before.Quality && after.Quality >= QualityPreset.Low && after.Quality <= QualityPreset.High)
                QualityPreset.ApplyTo(after, after.Quality);
            else
                after.Quality = QualityPreset.Match(after.RenderScale, after.Shadows, after.Grass);
        }

        /// <summary>Render scale actually used: never more than 1080 rendered rows (9.2.2). The HUD stays native.</summary>
        public static float EffectiveRenderScale(float scale, int screenHeight)
        {
            if (screenHeight <= 0) return scale;
            float cap = (float)MaxRenderRows / screenHeight;
            return scale < cap ? scale : cap;
        }

        /// <summary>Target frame rate for the engine: -1 = unlimited.</summary>
        public static int TargetFrameRate(GameSettings s) => s.FpsCap > 0 ? s.FpsCap : -1;

        /// <summary>Trim, drop control and markup characters, cap at 16 characters.</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
            {
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.') sb.Append(c);
                if (sb.Length >= NameMax) break;
            }
            return sb.ToString().Trim();
        }

        /// <summary>A first-launch name like "Alp42" (8.2.2).</summary>
        public static string RandomName(Random rng) => NameStems[rng.Next(NameStems.Length)] + rng.Next(10, 100);

        /// <summary>A local random id: 8 bytes as 16 lowercase hex characters.</summary>
        public static string RandomPlayerId(Random rng)
        {
            var b = new byte[8];
            rng.NextBytes(b);
            var sb = new StringBuilder(16);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>Fill the first-launch fields (name, id). Returns true when the name was generated (open Settings → Game).</summary>
        public static bool FillFirstLaunch(GameSettings s, Random rng)
        {
            bool newName = string.IsNullOrEmpty(s.PlayerName);
            if (newName) s.PlayerName = RandomName(rng);
            if (string.IsNullOrEmpty(s.PlayerId)) s.PlayerId = RandomPlayerId(rng);
            return newName;
        }

        /// <summary>Parse "1920x1080". False for "" or junk.</summary>
        public static bool TryParseResolution(string r, out int w, out int h)
        {
            w = h = 0;
            if (string.IsNullOrEmpty(r)) return false;
            int x = r.IndexOf('x');
            return x > 0 && int.TryParse(r.Substring(0, x), out w) && int.TryParse(r.Substring(x + 1), out h) && w > 0 && h > 0;
        }

        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : (v < lo ? lo : (v > hi ? hi : v));
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);

        /// <summary>Round to the nearest step (steps start at zero), killing float drift like 0.8500001.</summary>
        public static float Snap(float v, float step) => step <= 0f ? v : (float)Math.Round(MathF.Round(v / step) * step, 4);

        static bool IsHex(string s)
        {
            foreach (char c in s) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }
    }
}
