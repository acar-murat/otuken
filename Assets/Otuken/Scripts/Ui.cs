using UnityEngine;

namespace Otuken
{
    public enum UiFont { Body, Button, Display, Rune }

    /// <summary>
    /// Immediate-mode UI drawing engine on a 720p virtual canvas with device safe-area support,
    /// custom Otuken Orkhon / Rajdhani / Inter / Old Turkic fonts, turquoise-and-gold steppe theme,
    /// painted night-steppe backdrop, and segmented 25-HP Overwatch-style health bars.
    /// </summary>
    public static class Ui
    {
        public static float S = 1f, VW = 1280f, VH = 720f;
        public static Rect Safe;

        // Flat night colour (matches home screen dusk/night background, commit bbcb899)
        public static readonly Color Night = new Color(0.043f, 0.086f, 0.098f, 1f);
        public static readonly Color Felt = new Color(0.055f, 0.110f, 0.125f, 0.94f);
        public static readonly Color Felt2 = new Color(0.085f, 0.165f, 0.185f, 0.96f);
        public static readonly Color Turquoise = new Color(0.25f, 0.85f, 0.80f, 1f);
        public static readonly Color TealDark = new Color(0.075f, 0.255f, 0.265f, 0.95f);
        public static readonly Color Bone = new Color(0.94f, 0.90f, 0.82f, 1f);
        public static readonly Color Ash = new Color(0.58f, 0.64f, 0.66f, 1f);
        public static readonly Color Gold = new Color(0.92f, 0.73f, 0.31f, 1f);
        public static readonly Color Crimson = new Color(0.86f, 0.26f, 0.22f, 1f);
        public static readonly Color Ink = new Color(0.08f, 0.06f, 0.02f, 1f);
        public static readonly Color Hairline = new Color(0.25f, 0.85f, 0.80f, 0.22f);

        static Texture2D white, disc, ring, nightGrad, logoTex;
        static Font fontBody, fontBtn, fontDisplay, fontRune;
        static bool fontsChecked;
        static GUIStyle label, fieldStyle;

        static readonly string[] DriftRunes = { "𐱅", "𐰭", "𐰼", "𐰃", "𐰇", "𐱅", "𐰜", "𐰤", "𐰴", "𐰍", "𐰣", "𐰉" };

        static void EnsureFonts()
        {
            if (fontsChecked) return;
            fontsChecked = true;
            fontDisplay = Resources.Load<Font>("Fonts/OtukenOrkhon-Display") ?? Resources.Load<Font>("Fonts/Cinzel-Variable");
            fontBtn = Resources.Load<Font>("Fonts/Rajdhani-Bold") ?? Resources.Load<Font>("Fonts/BarlowCondensed-Bold");
            fontBody = Resources.Load<Font>("Fonts/Inter-Variable") ?? Resources.Load<Font>("Fonts/Barlow-Medium");
            fontRune = Resources.Load<Font>("Fonts/NotoSansOldTurkic-Regular");
            logoTex = Resources.Load<Texture2D>("AppIcon/logo_256") ?? Resources.Load<Texture2D>("AppIcon/icon_256");
        }

        public static Texture2D Logo { get { EnsureFonts(); return logoTex; } }

        public static void Layout()
        {
            float hudMul = Mathf.Clamp(Settings.HudScale, 0.75f, 1.35f);
            S = Mathf.Max(0.3f, (Mathf.Min(Screen.width, Screen.height) / 720f) * hudMul);
            VW = Screen.width / S;
            VH = Screen.height / S;
            var sa = Screen.safeArea;
            Safe = new Rect(sa.x / S, (Screen.height - sa.yMax) / S, sa.width / S, sa.height / S);
        }

        public static void Begin()
        {
            EnsureFonts();
            Layout();
            GUI.matrix = Matrix4x4.Scale(new Vector3(S, S, 1f));
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label)
                {
                    richText = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
            }
            if (fieldStyle == null)
            {
                fieldStyle = new GUIStyle(GUI.skin.textField)
                {
                    fontSize = 16,
                    alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(10, 10, 4, 4)
                };
                if (fontBody != null) fieldStyle.font = fontBody;
            }
        }

        public static Vector2 FromScreen(Vector2 p) => new Vector2(p.x / S, (Screen.height - p.y) / S);

        public static Texture2D White
        {
            get
            {
                if (white == null) { white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply(); }
                return white;
            }
        }

        static Texture2D MakeRound(bool hollow)
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            float c = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(c - d);
                    if (hollow) a *= Mathf.Clamp01(d - (c - 6f));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D NightBackdropTex
        {
            get
            {
                if (nightGrad != null) return nightGrad;
                const int W = 64, H = 128;
                nightGrad = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < H; y++)
                {
                    float fy = y / (float)(H - 1); // 0 bottom, 1 top
                    for (int x = 0; x < W; x++)
                    {
                        float fx = x / (float)(W - 1);
                        Color sky = Color.Lerp(new Color(0.03f, 0.08f, 0.09f), new Color(0.05f, 0.13f, 0.15f), Mathf.Pow(1f - Mathf.Abs(fy - 0.35f), 2f));
                        // Painted steppe ridge silhouette near bottom quarter
                        float ridge = 0.22f + 0.04f * Mathf.Sin(fx * 7.5f) + 0.02f * Mathf.Cos(fx * 17f);
                        if (fy < ridge) sky = Color.Lerp(new Color(0.02f, 0.04f, 0.05f), new Color(0.04f, 0.07f, 0.08f), fy / ridge);
                        nightGrad.SetPixel(x, y, sky);
                    }
                }
                nightGrad.Apply();
                return nightGrad;
            }
        }

        /// <summary>
        /// Painted night-steppe backdrop (commit 03e7abd) with drifting Orkhon runes, rising embers,
        /// and responsive right-hand emblem sizing on 3:2 screens (commit 79659ab).
        /// </summary>
        public static void DrawNightSteppeBackdrop(float cardRightX)
        {
            GUI.DrawTexture(new Rect(0f, 0f, VW, VH), NightBackdropTex, ScaleMode.StretchToFill);
            float t = Time.unscaledTime;

            // Drifting Orkhon runes along edges
            for (int i = 0; i < 10; i++)
            {
                float rx = (i % 2 == 0) ? 26f + (i * 7) % 30 : VW - 58f - (i * 11) % 30;
                float ry = Mathf.Repeat(i * 85f - t * (10f + (i % 3) * 4f), VH + 60f) - 30f;
                RuneText(new Rect(rx, ry, 42f, 42f), DriftRunes[i % DriftRunes.Length], 24, new Color(0.25f, 0.85f, 0.80f, 0.14f));
            }

            // Rising warm embers
            for (int i = 0; i < 16; i++)
            {
                float ex = Mathf.Repeat(i * 97f + Mathf.Sin(t * 0.8f + i) * 28f, VW);
                float ey = Mathf.Repeat(VH - ((t * (22f + (i % 5) * 7f) + i * 53f) % (VH + 40f)), VH + 20f);
                float sz = 2.5f + (i % 3) * 1.3f;
                Disc(new Vector2(ex, ey), sz, new Color(1.0f, 0.62f, 0.22f, 0.32f));
            }

            // Responsive emblem centred in the free space right of the login card (commit 79659ab)
            float freeW = VW - cardRightX - 48f;
            if (freeW >= 140f && Logo != null)
            {
                float sz = Mathf.Min(520f, freeW * 0.72f, VH * 0.56f);
                float cx = cardRightX + 24f + freeW * 0.5f;
                float cy = VH * 0.48f;
                var prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.90f);
                GUI.DrawTexture(new Rect(cx - sz * 0.5f, cy - sz * 0.5f, sz, sz), Logo, ScaleMode.ScaleToFit);
                GUI.color = prev;
            }
        }

        public static void Fill(Rect r, Color c)
        {
            var o = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = o;
        }

        public static void Frame(Rect r, Color c, float w = 1f)
        {
            Fill(new Rect(r.x, r.y, r.width, w), c);
            Fill(new Rect(r.x, r.yMax - w, r.width, w), c);
            Fill(new Rect(r.x, r.y, w, r.height), c);
            Fill(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        public static void Panel(Rect r, Color? bg = null, Color? border = null)
        {
            Fill(r, bg ?? Felt);
            Frame(r, border ?? Hairline, 1.5f);
        }

        public static void Disc(Vector2 center, float radius, Color c)
            => DiscRect(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), c);

        public static void DiscRect(Rect r, Color c)
        {
            if (disc == null) disc = MakeRound(false);
            var o = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, disc);
            GUI.color = o;
        }

        public static void RingAt(Vector2 center, float radius, Color c)
        {
            if (ring == null) ring = MakeRound(true);
            var o = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), ring);
            GUI.color = o;
        }

        static Font PickFont(UiFont kind)
        {
            EnsureFonts();
            switch (kind)
            {
                case UiFont.Display: return fontDisplay ?? fontBtn ?? fontBody ?? GUI.skin.font;
                case UiFont.Button: return fontBtn ?? fontBody ?? GUI.skin.font;
                case UiFont.Rune: return fontRune ?? fontBody ?? GUI.skin.font;
                default: return fontBody ?? GUI.skin.font;
            }
        }

        public static void Text(Rect r, string s, int size, Color c, TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false, bool wrap = false, UiFont font = UiFont.Body, bool shadow = false)
        {
            if (string.IsNullOrEmpty(s)) return;
            label.font = PickFont(font);
            label.fontSize = size;
            label.fontStyle = (bold && font == UiFont.Body) ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = anchor;
            label.wordWrap = wrap;
            if (shadow)
            {
                label.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.7f);
                GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, label);
            }
            label.normal.textColor = c;
            GUI.Label(r, s, label);
        }

        public static void Title(Rect r, string s, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft)
            => Text(r, s, size, c, anchor, true, false, UiFont.Display, true);

        public static void RuneText(Rect r, string s, int size, Color c)
            => Text(r, s, size, c, TextAnchor.MiddleCenter, false, false, UiFont.Rune, true);

        public static float TextHeight(string s, float width, int size, bool bold = false)
        {
            label.font = PickFont(UiFont.Body);
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.wordWrap = true;
            return label.CalcHeight(new GUIContent(s ?? ""), width);
        }

        public static bool Button(Rect r, string text, bool primary = false, int size = 19, bool selected = false, UiFont font = UiFont.Button)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Color bg = primary ? Gold : selected ? TealDark : Felt2;
            if (hover) bg = Color.Lerp(bg, Color.white, primary ? 0.12f : 0.08f);
            Fill(r, bg);
            Frame(r, primary ? Gold : selected ? Turquoise : Hairline, (primary || selected) ? 2f : 1f);
            Text(r, text, size, primary ? Ink : (selected ? Turquoise : Bone), TextAnchor.MiddleCenter, true, false, font);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public static string Field(Rect r, string val, bool password = false, int maxLen = 64)
        {
            Fill(r, new Color(0.03f, 0.07f, 0.08f, 0.95f));
            Frame(r, Hairline, 1f);
            fieldStyle.normal.textColor = fieldStyle.focused.textColor = fieldStyle.hover.textColor = Bone;
            fieldStyle.normal.background = fieldStyle.focused.background = fieldStyle.hover.background = null;
            if (password) return GUI.PasswordField(r, val ?? "", '*', maxLen, fieldStyle);
            return GUI.TextField(r, val ?? "", maxLen, fieldStyle);
        }

        public static float Slider(Rect r, float val, float min, float max)
        {
            float trackY = r.center.y - 3f;
            Fill(new Rect(r.x, trackY, r.width, 6f), new Color(1f, 1f, 1f, 0.14f));
            float frac = Mathf.InverseLerp(min, max, val);
            Fill(new Rect(r.x, trackY, r.width * frac, 6f), Turquoise);
            Disc(new Vector2(r.x + r.width * frac, r.center.y), 8f, Gold);

            var e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && r.Contains(e.mousePosition))
            {
                float nf = Mathf.Clamp01((e.mousePosition.x - r.x) / Mathf.Max(1f, r.width));
                e.Use();
                return Mathf.Lerp(min, max, nf);
            }
            return val;
        }

        public static void Bar(Rect r, float frac, Color fill, bool alignRight = false)
        {
            Fill(r, new Color(1f, 1f, 1f, 0.12f));
            float w = r.width * Mathf.Clamp01(frac);
            Fill(alignRight ? new Rect(r.xMax - w, r.y, w, r.height) : new Rect(r.x, r.y, w, r.height), fill);
        }

        /// <summary>
        /// Overwatch-style floating segmented 25-HP blocks: white health, yellow armour, turquoise shields, green overhealth (#19).
        /// </summary>
        public static void SegmentedHealth(Rect r, Unit u)
        {
            float totalCap = Mathf.Max(25f, u.TotalMax + u.Over);
            int blocks = Mathf.Clamp(Mathf.CeilToInt(totalCap / 25f), 1, 32);
            float gap = blocks > 18 ? 1.5f : 2.5f;
            float bw = Mathf.Max(2f, (r.width - gap * (blocks - 1)) / blocks);

            for (int i = 0; i < blocks; i++)
            {
                float b0 = i * 25f, b1 = b0 + 25f;
                Rect br = new Rect(r.x + i * (bw + gap), r.y, bw, r.height);
                Fill(br, new Color(0f, 0f, 0f, 0.42f));

                float cur = u.Total;
                if (cur <= b0) continue;
                float fillAmt = Mathf.Clamp01((cur - b0) / 25f);
                Color col = Color.white;
                if (b0 >= u.MaxHp + u.ArmorMax + u.ShieldMax) col = new Color(0.45f, 0.95f, 0.48f); // overhealth
                else if (b0 >= u.MaxHp + u.ArmorMax) col = Turquoise; // shield
                else if (b0 >= u.MaxHp) col = Gold; // armor
                Fill(new Rect(br.x, br.y, br.width * fillAmt, br.height), col);
            }
        }
    }
}
