using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Otuken.UI
{
    /// <summary>A phone button: diameter and default centre in millimetres from the bottom-right safe corner.</summary>
    public struct TouchButtonSpec
    {
        public string Key;
        public float DiameterMm;
        public float XMm, YMm;      // SPEC numbers: x left of the corner is negative, y above the corner is negative

        public TouchButtonSpec(string key, float d, float x, float y) { Key = key; DiameterMm = d; XMm = x; YMm = y; }
    }

    /// <summary>One saved override from the layout editor: position and size scale.</summary>
    public struct TouchButtonOverride
    {
        public float XMm, YMm, Scale;
        public TouchButtonOverride(float x, float y, float scale) { XMm = x; YMm = y; Scale = scale; }
    }

    /// <summary>
    /// Millimetre layout of the touch controls (SPEC 9.4). Screen coordinates are Unity's: pixels, origin bottom
    /// left, y up. The SPEC's y (down) is flipped here so its numbers stay as written.
    /// </summary>
    public static class TouchLayout
    {
        public const string Fire = "fire", Jump = "jump", Alt = "alt", Skill = "skill", Skill2 = "skill2", Ult = "ult";

        public static readonly TouchButtonSpec[] Buttons =
        {
            new TouchButtonSpec(Fire, 13f, -21f, -19f),
            new TouchButtonSpec(Jump, 9f, -9.5f, -9.5f),
            new TouchButtonSpec(Alt, 9f, -9f, -26f),
            new TouchButtonSpec(Skill, 9f, -35.4f, -20.3f),
            new TouchButtonSpec(Skill2, 9f, -29.9f, -30.4f),
            new TouchButtonSpec(Ult, 10.5f, -18.4f, -33.8f),
        };

        public const float ShortSideMinMm = 50f, ShortSideMaxMm = 220f;
        public const float PcPretendShortSideMm = 68f;   // a PC testing the phone layout
        public const float StickDiameterMm = 20f;
        public const float StickDeadZone = 0.12f;        // of the stick radius
        public const float StickFollow = 1.4f;           // origin follows a thumb past 1.4x radius
        public const float KnobMm = 4.5f;
        public const float SlopMm = 2f;                  // a button's touch area reaches this far past its circle
        public const float MoveZone = 0.42f;             // left share of the screen that starts the floating stick
        public const float HintX = 22f, HintY = -22f;    // faint stick hint from the bottom-left, first 15 s
        public const float HintSeconds = 15f;
        public const float ScaleMin = 0.7f, ScaleMax = 1.6f, ScaleStep = 0.1f, SnapMm = 0.5f;

        public static int IndexOf(string key)
        {
            for (int i = 0; i < Buttons.Length; i++) if (Buttons[i].Key == key) return i;
            return -1;
        }

        /// <summary>
        /// Pixels per millimetre: the short side of the screen in pixels over its size in millimetres from the
        /// DPI (clamped 50–220 mm). Unknown DPI or a PC pretends to be 68 mm tall (9.4.2).
        /// </summary>
        public static float PxPerMm(float widthPx, float heightPx, float dpi, bool realPhone)
        {
            float shortPx = MathF.Min(widthPx, heightPx);
            float mm = PcPretendShortSideMm;
            if (realPhone && dpi > 0f) mm = Clamp(shortPx / dpi * 25.4f, ShortSideMinMm, ShortSideMaxMm);
            return shortPx / mm;
        }

        /// <summary>Radius in pixels = diameter / 2 × px/mm × HUD scale × button scale.</summary>
        public static float Radius(float diameterMm, float pxPerMm, float hudScale, float buttonScale = 1f) =>
            diameterMm * 0.5f * pxPerMm * hudScale * buttonScale;

        public static float StickRadius(float pxPerMm, float hudScale) => Radius(StickDiameterMm, pxPerMm, hudScale);

        /// <summary>Centre in screen pixels: safe bottom-right + position × px/mm × HUD scale, kept inside the safe area.</summary>
        public static Vector2 Centre(Rect safe, float xMm, float yMm, float pxPerMm, float hudScale, float radius)
        {
            float x = safe.xMax + xMm * pxPerMm * hudScale;
            float y = safe.yMin - yMm * pxPerMm * hudScale;     // SPEC y is down; screen y is up
            x = Clamp(x, safe.xMin + radius, safe.xMax - radius);
            y = Clamp(y, safe.yMin + radius, safe.yMax - radius);
            return new Vector2(x, y);
        }

        /// <summary>Screen point back to millimetres from the bottom-right corner, snapped to 0.5 mm (layout editor).</summary>
        public static Vector2 ToMm(Rect safe, Vector2 screen, float pxPerMm, float hudScale)
        {
            float k = pxPerMm * hudScale;
            if (k <= 0f) return Vector2.zero;
            float x = (screen.x - safe.xMax) / k, y = -(screen.y - safe.yMin) / k;
            return new Vector2(Snap(x, SnapMm), Snap(y, SnapMm));
        }

        public static float Snap(float v, float step) => MathF.Round(v / step) * step;

        public static float Clamp(float v, float lo, float hi) => lo > hi ? (lo + hi) * 0.5f : (v < lo ? lo : (v > hi ? hi : v));

        /// <summary>Parse the saved layout {"fire":[x_mm, y_mm, scale], ...}. Junk entries are skipped.</summary>
        public static Dictionary<string, TouchButtonOverride> ParseOverrides(string json)
        {
            var map = new Dictionary<string, TouchButtonOverride>();
            if (string.IsNullOrEmpty(json)) return map;
            int i = 0;
            Ws(json, ref i);
            if (i >= json.Length || json[i] != '{') return map;
            i++;
            while (i < json.Length)
            {
                Ws(json, ref i);
                if (i < json.Length && json[i] == '}') break;
                if (i >= json.Length || json[i] != '"') return map;
                int k0 = ++i;
                while (i < json.Length && json[i] != '"') i++;
                if (i >= json.Length) return map;
                string key = json.Substring(k0, i - k0);
                i++;
                Ws(json, ref i);
                if (i >= json.Length || json[i] != ':') return map;
                i++;
                Ws(json, ref i);
                if (i >= json.Length || json[i] != '[') return map;
                int a0 = ++i;
                while (i < json.Length && json[i] != ']') i++;
                if (i >= json.Length) return map;
                var parts = json.Substring(a0, i - a0).Split(',');
                i++;
                if (parts.Length >= 2 && F(parts[0], out float x) && F(parts[1], out float y))
                {
                    float s = parts.Length > 2 && F(parts[2], out float sc) ? sc : 1f;
                    map[key] = new TouchButtonOverride(x, y, Clamp(s, ScaleMin, ScaleMax));
                }
                Ws(json, ref i);
                if (i < json.Length && json[i] == ',') i++;
            }
            return map;
        }

        public static string WriteOverrides(Dictionary<string, TouchButtonOverride> map)
        {
            if (map == null || map.Count == 0) return "";
            var sb = new StringBuilder("{");
            bool first = true;
            foreach (var b in Buttons)
            {
                if (!map.TryGetValue(b.Key, out var o)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(b.Key).Append("\":[").Append(N(o.XMm)).Append(',').Append(N(o.YMm)).Append(',').Append(N(o.Scale)).Append(']');
            }
            return sb.Append('}').ToString();
        }

        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        static bool F(string s, out float v) => float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }
    }
}
