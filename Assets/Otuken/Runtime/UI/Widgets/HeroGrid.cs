using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Square hero cards (token in the hero colour, name, role) laid out by <see cref="HeroGridLayout"/> so all 12
    /// heroes fit any area: two rows of 6 on a phone strip, more columns on wide screens.
    /// </summary>
    public sealed class HeroGrid
    {
        readonly RectTransform _root;
        readonly List<Button> _cards = new List<Button>();
        readonly List<Text> _names = new List<Text>();
        readonly List<Text> _roles = new List<Text>();
        readonly List<string> _keys = new List<string>();
        readonly Action<string> _onPick;
        string _selected;
        float _pulse;

        public bool Focused;   // gold pulse on the selected card (end screen CHANGE HERO)
        public RectTransform Rect => _root;

        public HeroGrid(Transform parent, Action<string> onPick)
        {
            _onPick = onPick;
            _root = UiKit.Node("HeroGrid", parent);
            var roster = HeroRoster.Load();
            foreach (var h in roster.Heroes)
            {
                if (h == null) continue;
                string key = h.Key;
                var b = UiKit.Button(_root, "", () => Pick(key));
                var token = UiKit.Circle(b.transform, "Token", h.Color);
                UiKit.PlaceAt(token.rectTransform, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(24f, 24f));
                var name = UiKit.ButtonText(b);
                name.fontSize = 13;
                name.alignment = TextAnchor.LowerCenter;
                var role = UiKit.Label(b.transform, "", 10, UiPalette.Gold, TextAnchor.UpperCenter, true);
                _cards.Add(b); _names.Add(name); _roles.Add(role); _keys.Add(key);
            }
        }

        public int Count => _cards.Count;

        public void Pick(string key)
        {
            _selected = key;
            Focused = false;
            Highlight();
            _onPick?.Invoke(key);
        }

        public void SetSelected(string key)
        {
            _selected = key;
            Highlight();
        }

        /// <summary>Place the grid at (x, y, w, h) in its parent (y down) and lay the cards out.</summary>
        public void Layout(float x, float y, float w, float h, float maxCell)
        {
            UiKit.Place(_root, x, y, w, h);
            const float gap = 8f;
            var fit = HeroGridLayout.Fit(_cards.Count, w, h, gap, maxCell);
            for (int i = 0; i < _cards.Count; i++)
            {
                int c = i % fit.Columns, r = i / fit.Columns;
                var rt = (RectTransform)_cards[i].transform;
                UiKit.Place(rt, c * (fit.Cell + gap), r * (fit.Cell + gap), fit.Cell, fit.Cell);
                var token = rt.Find("Token") as RectTransform;
                if (token != null) token.sizeDelta = Vector2.one * (fit.Cell * 0.4f);
                _names[i].fontSize = Mathf.Clamp((int)(fit.Cell * 0.2f), 10, 16);
                UiKit.Place(_roles[i].rectTransform, 0f, fit.Cell * 0.06f, fit.Cell, 14f);
            }
            Refresh();
        }

        public void Refresh()
        {
            var roster = HeroRoster.Load();
            for (int i = 0; i < _cards.Count; i++)
            {
                var h = roster.Find(_keys[i]);
                _names[i].text = h != null ? h.Stats.DisplayName : _keys[i];
                _roles[i].text = h != null ? UiText.Upper(UiText.T(LocKeys.Role(h.Stats.Role))) : "";
            }
            Highlight();
        }

        void Highlight()
        {
            for (int i = 0; i < _cards.Count; i++) UiKit.Select(_cards[i], _keys[i] == _selected);
        }

        public void Tick(float dt)
        {
            if (!Focused) return;
            _pulse += dt;
            int i = _keys.IndexOf(_selected);
            if (i < 0) return;
            var ol = _cards[i].GetComponent<Outline>();
            if (ol != null) ol.effectDistance = Vector2.one * (2f + 1.5f * (0.5f + 0.5f * Mathf.Sin(_pulse * 5f))) * new Vector2(1f, -1f);
        }
    }
}
