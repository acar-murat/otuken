using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Otuken.UI
{
    /// <summary>SPEC 8.1.4 palette.</summary>
    public static class UiPalette
    {
        public static readonly Color Night = Hex(0x0B181A);
        public static readonly Color Felt = Hex(0x14282B, 0.94f);
        public static readonly Color Felt2 = Hex(0x1F3D42, 0.96f);
        public static readonly Color Bone = Hex(0xF0E6D1);
        public static readonly Color Ash = Hex(0x8C9EA1);
        public static readonly Color Gold = Hex(0xE8B54A);
        public static readonly Color Ink = Hex(0x1A1205);
        public static readonly Color Line = Hex(0xF0E6D1, 0.16f);
        public static readonly Color Red = Hex(0xFF5C47);
        public static readonly Color Ult = Hex(0xFF9933);
        public static readonly Color Armour = Hex(0xFFAD38);
        public static readonly Color Shield = Hex(0x80EDF2);
        public static readonly Color Over = Hex(0x73FFB8);
        public static readonly Color Team0 = Hex(0x40D9CC);
        public static readonly Color Team1 = Hex(0xFF5C47);
        public static readonly Color HudCard = Hex(0x0A171A, 0.8f);
        public static readonly Color Modal = Hex(0x05080D, 0.78f);
        public static readonly Color Ok = Hex(0x73F280);
        public static readonly Color Button = Hex(0x1F3D42, 0.85f);
        public static readonly Color Dim = Hex(0x081112, 0.8f);

        public static Color Team(int team, int localTeam) => team == localTeam ? Team0 : Team1;

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }

    /// <summary>
    /// Code-built uGUI widgets. Every rect is placed in virtual canvas pixels from the top-left of its parent
    /// (SPEC coordinates, y down), so screen code reads like the SPEC.
    /// </summary>
    public static class UiKit
    {
        static Font _font;
        static Sprite _circle, _ring, _white;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Anchor top-left of the parent and place at (x, y) with size (w, h), y down.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>Anchor at a normalised point of the parent (0,0 bottom-left), pivot centred.</summary>
        public static RectTransform PlaceAt(RectTransform rt, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color, bool raycast = true)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> _logos = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>A logo image from Resources/AppIcon (<see cref="Otuken.Core.AppIcons"/> names), cached; null if missing.</summary>
        public static Sprite AppSprite(string name)
        {
            if (_logos.TryGetValue(name, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>(Otuken.Core.AppIcons.Folder + name);
            s = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _logos[name] = s;
            return s;
        }

        /// <summary>A non-clickable, aspect-kept image of a logo; hidden when the texture is not in the build.</summary>
        public static Image Logo(Transform parent, string name, string nodeName = "Logo")
        {
            var img = Panel(parent, nodeName, Color.white, false);
            var sprite = AppSprite(name);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.enabled = sprite != null;
            return img;
        }

        public static Image Circle(Transform parent, string name, Color color, bool ring = false)
        {
            var img = Panel(parent, name, color, false);
            img.sprite = ring ? Ring : CircleSprite;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = Node("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            return t;
        }

        /// <summary>HUD text over the game: a 1.5 px black shadow at 55% (stext, 8.1.6).</summary>
        public static Text ShadowLabel(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = true)
        {
            var t = Label(parent, text, size, color, align, bold);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>A `button` (8.1.6): gold when primary, FELT2 when selected, else #1F3D42 @85%; LINE frame.</summary>
        public static Button Button(Transform parent, string label, UnityAction onClick, bool primary = false, int size = 20)
        {
            var img = Panel(parent, "Button", primary ? UiPalette.Gold : UiPalette.Button);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            colors.pressedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            colors.colorMultiplier = 1.2f;
            b.colors = colors;
            b.targetGraphic = img;
            var ol = img.gameObject.AddComponent<Outline>();
            ol.effectColor = primary ? UiPalette.Gold : UiPalette.Line;
            ol.effectDistance = new Vector2(1f, -1f);
            var t = Label(img.transform, label, size, primary ? UiPalette.Ink : UiPalette.Bone, TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform, 2f);
            if (onClick != null) b.onClick.AddListener(onClick);
            return b;
        }

        public static Text ButtonText(Button b) => b.GetComponentInChildren<Text>();

        /// <summary>Mark a button selected (FELT2 fill, 2 px gold frame) or not.</summary>
        public static void Select(Button b, bool selected, bool primary = false)
        {
            var img = (Image)b.targetGraphic;
            img.color = primary ? UiPalette.Gold : (selected ? UiPalette.Felt2 : UiPalette.Button);
            var ol = b.GetComponent<Outline>();
            if (ol != null)
            {
                ol.effectColor = selected || primary ? UiPalette.Gold : UiPalette.Line;
                ol.effectDistance = selected ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
            }
        }

        public static InputField Field(Transform parent, string value, int maxChars, Action<string> onEnd, string placeholder = "")
        {
            var img = Panel(parent, "Field", UiPalette.Hex(0x050F12, 0.9f));
            var ol = img.gameObject.AddComponent<Outline>();
            ol.effectColor = UiPalette.WithAlpha(UiPalette.Gold, 0.7f);
            var text = Label(img.transform, "", 18, UiPalette.Bone);
            Stretch(text.rectTransform, 0f);
            text.rectTransform.offsetMin = new Vector2(14f, 0f);
            text.rectTransform.offsetMax = new Vector2(-14f, 0f);
            text.supportRichText = false;
            var ph = Label(img.transform, placeholder, 18, UiPalette.Ash);
            Stretch(ph.rectTransform, 0f);
            ph.rectTransform.offsetMin = new Vector2(14f, 0f);
            var f = img.gameObject.AddComponent<InputField>();
            f.textComponent = text;
            f.placeholder = ph;
            f.characterLimit = maxChars;
            f.text = value ?? "";
            f.targetGraphic = img;
            if (onEnd != null) f.onEndEdit.AddListener(v => onEnd(v));
            return f;
        }

        public static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "ui-white" };
                    var px = new Color32[16];
                    for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                    tex.SetPixels32(px);
                    tex.Apply(false, true);
                    _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                }
                return _white;
            }
        }

        /// <summary>Anti-aliased filled disc, generated once (no texture assets needed).</summary>
        public static Sprite CircleSprite => _circle != null ? _circle : (_circle = MakeDisc(128, 0f));

        /// <summary>Anti-aliased ring, 8% of the radius thick.</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeDisc(128, 0.84f));

        static Sprite MakeDisc(int size, float inner)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = inner > 0f ? "ui-ring" : "ui-disc", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size * 0.5f, ri = r * inner;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r - d);
                    if (inner > 0f) a *= Mathf.Clamp01(d - ri);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A radial-filled disc for cooldown wipes and the ultimate ring (clockwise from 12 o'clock).</summary>
        public static Image Radial(Transform parent, string name, Color color, bool ring)
        {
            var img = Circle(parent, name, color, ring);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 0f;
            return img;
        }

        public static void SetActive(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }
    }
}
