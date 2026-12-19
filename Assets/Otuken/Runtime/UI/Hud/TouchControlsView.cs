using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Phone controls (SPEC 9.4): six round buttons sized in millimetres from Screen.dpi, the floating move stick,
    /// and the layout editor (drag snaps to 0.5 mm, size 0.7–1.6, saved as {key: [x_mm, y_mm, scale]}). Geometry is
    /// computed in screen pixels and fed to the <see cref="TouchRouter"/>; drawing converts to canvas units.
    /// </summary>
    public sealed class TouchControlsView
    {
        readonly UiRoot _ui;
        readonly RectTransform _root;
        readonly AbilityTile[] _buttons = new AbilityTile[TouchLayout.Buttons.Length];
        readonly Image _stickRing, _stickKnob, _hint;
        readonly Vector2[] _centres = new Vector2[TouchLayout.Buttons.Length];
        readonly float[] _radii = new float[TouchLayout.Buttons.Length];
        Dictionary<string, TouchButtonOverride> _overrides = new Dictionary<string, TouchButtonOverride>();
        string _parsedJson;
        float _pxPerMm = 1f, _hintLeft;

        // layout editor
        RectTransform _editor;
        Text _sizeText;
        int _selected = -1, _dragFinger = -1;
        public bool Editing => _editor != null && _editor.gameObject.activeSelf;

        static readonly string[] Labels = { "", "▲", "", "", "", "" };

        public TouchControlsView(UiRoot ui, Transform parent)
        {
            _ui = ui;
            _root = UiKit.Stretch(UiKit.Node("Touch", parent));
            _hint = UiKit.Circle(_root, "StickHint", new Color(1f, 1f, 1f, 0.12f), true);
            _stickRing = UiKit.Circle(_root, "Stick", new Color(1f, 1f, 1f, 0.45f), true);
            _stickKnob = UiKit.Circle(_root, "Knob", new Color(1f, 1f, 1f, 0.45f));
            for (int i = 0; i < _buttons.Length; i++)
            {
                string key = TouchLayout.Buttons[i].Key;
                string label = key == TouchLayout.Fire ? UiText.Upper(UiText.T("fire")) : key == TouchLayout.Jump ? "▲"
                             : UiText.Upper(UiText.T("slot_" + key)).Substring(0, 1);
                _buttons[i] = new AbilityTile(_root, true, label);
            }
            BuildEditor();
        }

        public void SetVisible(bool on) => _root.gameObject.SetActive(on);

        public void StartHint() => _hintLeft = TouchLayout.HintSeconds;

        float K => UiRoot.RefH / Mathf.Max(1f, Screen.height);   // screen px → canvas units

        Vector2 ToCanvas(Vector2 screen) => new Vector2(screen.x * K, (Screen.height - screen.y) * K);

        /// <summary>Recompute geometry, feed the router and draw. <paramref name="unit"/> may be null.</summary>
        public void Tick(IUnit unit, GameActions actions, float dt)
        {
            var s = _ui.Settings;
            if (_parsedJson != s.TouchLayoutJson) { _parsedJson = s.TouchLayoutJson; _overrides = TouchLayout.ParseOverrides(_parsedJson); }
            bool realPhone = Application.isMobilePlatform;
            _pxPerMm = TouchLayout.PxPerMm(Screen.width, Screen.height, Screen.dpi, realPhone);
            var safe = Screen.safeArea;
            float hud = s.HudScale;
            for (int i = 0; i < _centres.Length; i++)
            {
                var spec = TouchLayout.Buttons[i];
                float x = spec.XMm, y = spec.YMm, sc = 1f;
                if (_overrides.TryGetValue(spec.Key, out var o)) { x = o.XMm; y = o.YMm; sc = o.Scale; }
                _radii[i] = TouchLayout.Radius(spec.DiameterMm, _pxPerMm, hud, sc);
                _centres[i] = TouchLayout.Centre(safe, x, y, _pxPerMm, hud, _radii[i]);
            }
            var router = _ui.Input.Touch;
            router.SetLayout(_centres, _radii, TouchLayout.StickRadius(_pxPerMm, hud), _pxPerMm, Screen.width);

            float opacity = s.ButtonOpacity;
            for (int i = 0; i < _buttons.Length; i++)
            {
                float r = _radii[i] * K;
                var c = ToCanvas(_centres[i]);
                _buttons[i].Layout(new Vector2(c.x - r, c.y - r), r * 2f, 0f);
                var slot = SlotOf(i);
                float left = unit != null && slot.HasValue ? unit.Cooldown(slot.Value) : 0f;
                float full = unit != null && slot.HasValue && unit.Hero != null && unit.Hero.Get(slot.Value) != null ? unit.Hero.Get(slot.Value).Cooldown : 0f;
                bool blocked = unit != null && !unit.State.Status.CanAct;
                if (slot == AbilitySlot.Ult && unit != null) { left = 0f; blocked |= unit.State.Ult < CombatRules.UltMax; }
                _buttons[i].Set(left, full, router.ButtonHeld(i) || (Editing && i == _selected), blocked && slot != null && slot != AbilitySlot.Fire, "", opacity, dt);
            }

            // Stick.
            bool stick = router.StickActive;
            UiKit.SetActive(_stickRing, stick);
            UiKit.SetActive(_stickKnob, stick);
            if (stick)
            {
                float sr = router.StickRadius * K, kr = TouchLayout.KnobMm * _pxPerMm * hud * K;
                var o = ToCanvas(router.StickOrigin);
                var v = router.MoveVector();
                UiKit.Place(_stickRing.rectTransform, o.x - sr, o.y - sr, sr * 2f, sr * 2f);
                UiKit.Place(_stickKnob.rectTransform, o.x + v.x * sr - kr, o.y - v.y * sr - kr, kr * 2f, kr * 2f);
            }
            _hintLeft -= dt;
            UiKit.SetActive(_hint, _hintLeft > 0f && !stick);
            if (_hintLeft > 0f)
            {
                float sr = router.StickRadius * K;
                var hc = ToCanvas(new Vector2(safe.xMin + TouchLayout.HintX * _pxPerMm * hud, safe.yMin - TouchLayout.HintY * _pxPerMm * hud));
                UiKit.Place(_hint.rectTransform, hc.x - sr, hc.y - sr, sr * 2f, sr * 2f);
            }
            if (Editing) TickEditor();
        }

        static AbilitySlot? SlotOf(int i)
        {
            switch (TouchLayout.Buttons[i].Key)
            {
                case TouchLayout.Fire: return AbilitySlot.Fire;
                case TouchLayout.Alt: return AbilitySlot.Alt;
                case TouchLayout.Skill: return AbilitySlot.Skill1;
                case TouchLayout.Skill2: return AbilitySlot.Skill2;
                case TouchLayout.Ult: return AbilitySlot.Ult;
                default: return null;
            }
        }

        // ---- layout editor (9.4.7) ----

        void BuildEditor()
        {
            _editor = UiKit.Stretch(UiKit.Node("LayoutEditor", _root));
            var dim = UiKit.Panel(_editor, "Dim", UiPalette.WithAlpha(UiPalette.Hex(0x05080D), 0.7f), false);
            UiKit.Stretch(dim.rectTransform);
            var zone = UiKit.Panel(_editor, "MoveZone", UiPalette.WithAlpha(UiPalette.Team0, 0.06f), false);
            zone.rectTransform.anchorMin = Vector2.zero; zone.rectTransform.anchorMax = new Vector2(TouchLayout.MoveZone, 1f);
            zone.rectTransform.offsetMin = zone.rectTransform.offsetMax = Vector2.zero;
            var move = UiKit.Label(zone.transform, UiText.Upper(UiText.T("lay_move")), 22, UiPalette.WithAlpha(UiPalette.Bone, 0.5f), TextAnchor.MiddleCenter, true);
            UiKit.Stretch(move.rectTransform);
            var bar = UiKit.Panel(_editor, "Toolbar", UiPalette.Felt, true);
            UiKit.PlaceAt(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(720f, 64f));
            string[] ids = { "−", "size", "+", "◐ −", "◐ +", "lay_big", "lay_reset", "lay_done" };
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                if (id == "size")
                {
                    _sizeText = UiKit.Label(bar.transform, "", 14, UiPalette.Gold, TextAnchor.MiddleCenter, true);
                    UiKit.Place(_sizeText.rectTransform, 8f + i * 88f, 6f, 84f, 52f);
                    continue;
                }
                var b = UiKit.Button(bar.transform, id.StartsWith("lay_") ? UiText.Upper(UiText.T(id)) : id, () => EditorButton(id), primary: id == "lay_done", size: 14);
                UiKit.Place((RectTransform)b.transform, 8f + i * 88f, 6f, 84f, 52f);
            }
            _editor.gameObject.SetActive(false);
        }

        public void OpenEditor()
        {
            _selected = 0;
            _editor.gameObject.SetActive(true);
            _editor.SetAsLastSibling();
            _ui.Input.Touch.Clear();
        }

        void EditorButton(string id)
        {
            var s = _ui.Settings;
            switch (id)
            {
                case "−": Scale(-TouchLayout.ScaleStep); break;
                case "+": Scale(TouchLayout.ScaleStep); break;
                case "◐ −": _ui.ChangeSettings(g => g.ButtonOpacity = Mathf.Max(0.3f, g.ButtonOpacity - 0.1f)); break;
                case "◐ +": _ui.ChangeSettings(g => g.ButtonOpacity = Mathf.Min(1f, g.ButtonOpacity + 0.1f)); break;
                case "lay_big": _ui.ChangeSettings(g => g.HudScale = g.HudScale > 1.15f ? 1f : 1.3f); break;
                case "lay_reset": _ui.ChangeSettings(g => { g.TouchLayoutJson = ""; g.HudScale = 1f; g.ButtonOpacity = 0.8f; }); break;
                case "lay_done": _editor.gameObject.SetActive(false); _selected = -1; break;
            }
        }

        TouchButtonOverride Current(int i)
        {
            var spec = TouchLayout.Buttons[i];
            return _overrides.TryGetValue(spec.Key, out var o) ? o : new TouchButtonOverride(spec.XMm, spec.YMm, 1f);
        }

        void Scale(float d)
        {
            if (_selected < 0) return;
            var o = Current(_selected);
            o.Scale = Mathf.Clamp(Mathf.Round((o.Scale + d) * 10f) / 10f, TouchLayout.ScaleMin, TouchLayout.ScaleMax);
            Save(_selected, o);
        }

        void Save(int i, TouchButtonOverride o)
        {
            var map = new Dictionary<string, TouchButtonOverride>(_overrides) { [TouchLayout.Buttons[i].Key] = o };
            string json = TouchLayout.WriteOverrides(map);
            _ui.ChangeSettings(g => g.TouchLayoutJson = json);
        }

        void TickEditor()
        {
            _sizeText.text = _selected >= 0 ? UiText.T("lay_size") + " " + Mathf.RoundToInt(Current(_selected).Scale * 100f) + "%" : "";
            var touches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
            for (int t = 0; t < touches.Count; t++)
            {
                var touch = touches[t];
                var p = touch.screenPosition;
                switch (touch.phase)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began:
                        if (_dragFinger < 0 && !_ui.OverUi(p))
                        {
                            int hit = _ui.Input.Touch.HitButton(p);
                            if (hit >= 0) { _selected = hit; _dragFinger = touch.touchId; }
                        }
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Moved:
                        if (touch.touchId == _dragFinger && _selected >= 0)
                        {
                            var mm = TouchLayout.ToMm(Screen.safeArea, p, _pxPerMm, _ui.Settings.HudScale);
                            var o = Current(_selected);
                            _overrides[TouchLayout.Buttons[_selected].Key] = new TouchButtonOverride(mm.x, mm.y, o.Scale);
                        }
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Ended:
                    case UnityEngine.InputSystem.TouchPhase.Canceled:
                        if (touch.touchId == _dragFinger)
                        {
                            _dragFinger = -1;
                            if (_selected >= 0) Save(_selected, Current(_selected));   // saved when the finger lifts
                        }
                        break;
                }
            }
        }
    }
}
