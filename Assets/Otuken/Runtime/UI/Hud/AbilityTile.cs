using UnityEngine;
using UnityEngine.UI;

namespace Otuken.UI
{
    /// <summary>
    /// One ability control: background, clockwise cooldown wipe from 12 o'clock with digits, ready outline, held
    /// wash, ready pop, and a keycap. PC tiles are square; phone buttons are round (SPEC 8.3.5, 8.3.7).
    /// </summary>
    public sealed class AbilityTile
    {
        public readonly RectTransform Rect;
        readonly Image _bg, _wipe, _ring, _flash;
        readonly Text _label, _digits, _cap;
        readonly Image _capBg;
        readonly bool _round;
        float _pop = 1f, _lastLeft;

        public AbilityTile(Transform parent, bool round, string label)
        {
            _round = round;
            _bg = round ? UiKit.Circle(parent, "Ability", UiPalette.Hex(0x081112, 0.62f)) : UiKit.Panel(parent, "Ability", UiPalette.Hex(0x0D1A1C, 0.78f), false);
            Rect = _bg.rectTransform;
            _label = UiKit.Label(Rect, label, 14, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            UiKit.Stretch(_label.rectTransform);
            _wipe = UiKit.Radial(Rect, "Wipe", new Color(0f, 0f, 0f, 0.6f), false);
            if (!round) _wipe.sprite = UiKit.White;
            UiKit.Stretch(_wipe.rectTransform);
            _ring = round ? UiKit.Circle(Rect, "Ring", UiPalette.Gold, true) : UiKit.Panel(Rect, "Ring", Color.clear, false);
            UiKit.Stretch(_ring.rectTransform);
            if (!round) { var ol = _ring.gameObject.AddComponent<Outline>(); ol.effectDistance = new Vector2(2f, -2f); }
            _flash = round ? UiKit.Circle(Rect, "Flash", new Color(1f, 1f, 1f, 0f)) : UiKit.Panel(Rect, "Flash", new Color(1f, 1f, 1f, 0f), false);
            UiKit.Stretch(_flash.rectTransform);
            _digits = UiKit.ShadowLabel(Rect, "", 22, UiPalette.Bone, TextAnchor.MiddleCenter);
            UiKit.Stretch(_digits.rectTransform);
            _capBg = UiKit.Panel(Rect, "Keycap", UiPalette.WithAlpha(UiPalette.Bone, 0.92f), false);
            _cap = UiKit.Label(_capBg.transform, "", 12, UiPalette.Ink, TextAnchor.MiddleCenter, true);
            UiKit.Stretch(_cap.rectTransform);
        }

        public void Layout(Vector2 topLeft, float size, float k)
        {
            UiKit.Place(Rect, topLeft.x, topLeft.y, size, size);
            _digits.fontSize = Mathf.Max(10, (int)(size * (_round ? 0.36f : 0.37f)));
            _label.fontSize = Mathf.Max(9, (int)(size * 0.22f));
            float capH = 20f * k;
            UiKit.Place(_capBg.rectTransform, size * 0.5f - capH, size - capH * 0.5f, capH * 2f, capH);
            _cap.fontSize = Mathf.Max(9, (int)(capH * 0.6f));
        }

        /// <summary>Update from the unit: seconds left, full cooldown, held, blocked, keycap text (empty hides it).</summary>
        public void Set(float left, float full, bool held, bool blocked, string keycap, float opacity, float dt)
        {
            bool ready = left <= 0.05f && !blocked;
            _wipe.fillAmount = HudFormat.CooldownFill(left, full);
            _digits.text = blocked ? "×" : HudFormat.Cooldown(left);
            _digits.color = blocked ? UiPalette.Red : UiPalette.Bone;
            _label.color = UiPalette.WithAlpha(UiPalette.Bone, ready ? 0.95f : 0.35f);
            var ringCol = ready ? UiPalette.WithAlpha(UiPalette.Gold, 0.95f) : UiPalette.WithAlpha(UiPalette.Bone, 0.3f);
            if (_round) _ring.color = ringCol;
            else _ring.GetComponent<Outline>().effectColor = ringCol;
            var bgc = _bg.color;
            bgc.a = (_round ? 0.62f : 0.78f) * opacity;
            _bg.color = held && ready ? UiPalette.WithAlpha(UiPalette.Gold, 0.4f * opacity) : new Color(0.03f, 0.07f, 0.07f, bgc.a);
            // Ready pop: +8% and a white flash over 0.22 s, only after cooldowns of 3 s or more.
            if (_lastLeft > 0.05f && left <= 0.05f && full >= 3f) _pop = 0f;
            _lastLeft = left;
            if (_pop < 1f)
            {
                _pop = Mathf.Min(1f, _pop + dt / 0.22f);
                float s = 1f + 0.08f * (1f - _pop);
                Rect.localScale = new Vector3(s, s, 1f);
                _flash.color = new Color(1f, 1f, 1f, 0.5f * (1f - _pop));
            }
            else Rect.localScale = Vector3.one;
            UiKit.SetActive(_capBg, !string.IsNullOrEmpty(keycap));
            _cap.text = keycap;
            _capBg.color = ready ? UiPalette.WithAlpha(UiPalette.Bone, 0.92f) : UiPalette.WithAlpha(UiPalette.Bone, 0.35f);
        }
    }
}
