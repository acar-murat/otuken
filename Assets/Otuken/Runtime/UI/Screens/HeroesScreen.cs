using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// HEROES page (SPEC 8.2.15): left strip with the 12-card grid, right panel with role · HP, name, title, lore and
    /// the six ability rows, and a gold SELECT that keeps the hero and goes back home. Fits 1280×720 and phones.
    /// </summary>
    public sealed class HeroesScreen : UiScreen
    {
        TopBar _bar;
        Image _strip, _panel;
        Text _choose, _role, _name, _title, _lore;
        readonly Text[] _slotLabel = new Text[6], _abName = new Text[6], _abDesc = new Text[6];
        Button _select;
        HeroGrid _grid;
        string _viewing;

        public HeroesScreen(UiRoot ui) : base(ui, "Heroes") { }

        public override void Build()
        {
            _bar = new TopBar(Ui, Root);
            _strip = UiKit.Panel(Root, "Strip", UiPalette.WithAlpha(UiPalette.Night, 0.88f), false);
            _choose = UiKit.Label(Root, "", 12, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            _grid = new HeroGrid(Root, k => { _viewing = k; Refresh(); });
            _panel = UiKit.Panel(Root, "Panel", UiPalette.Felt, true);
            _panel.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            var p = _panel.transform;
            _role = UiKit.Label(p, "", 12, UiPalette.Gold, TextAnchor.MiddleLeft, true);
            _name = UiKit.Label(p, "", 36, UiPalette.Bone, TextAnchor.MiddleLeft, true);
            _title = UiKit.Label(p, "", 14, UiPalette.Ash);
            _lore = UiKit.Label(p, "", 12, UiPalette.Bone);
            for (int i = 0; i < 6; i++)
            {
                _slotLabel[i] = UiKit.Label(p, "", 10, UiPalette.Gold, TextAnchor.UpperLeft, true);
                _abName[i] = UiKit.Label(p, "", 14, UiPalette.Bone, TextAnchor.UpperLeft, true);
                _abDesc[i] = UiKit.Label(p, "", 11, UiPalette.Ash, TextAnchor.UpperLeft);
            }
            _select = UiKit.Button(p, "", () =>
            {
                string key = _viewing;
                Ui.ChangeSettings(s => s.Hero = key);
                Ui.Show(ScreenId.Home);
            }, primary: true, size: 20);
        }

        public override void Show()
        {
            _viewing = Ui.Settings.Hero;
            base.Show();
        }

        public override void Refresh()
        {
            _bar.Layout(ScreenId.Heroes);
            var safe = Safe;
            float top = 64f;
            float stripW = Mathf.Min(360f, Vw * 0.34f);
            UiKit.Place(_strip.rectTransform, 0f, top, safe.xMin + stripW + 24f, Vh - top);
            UiKit.Place(_choose.rectTransform, safe.xMin + 16f, top + 8f, stripW, 16f);
            _choose.text = Up("select_hero");
            _grid.Layout(safe.xMin + 16f, top + 30f, stripW, safe.yMax - top - 46f, 110f);
            _grid.SetSelected(_viewing);

            float pw = Mathf.Min(430f, Vw * 0.33f), ph = safe.yMax - top - 16f;
            UiKit.Place(_panel.rectTransform, safe.xMax - 16f - pw, top + 8f, pw, ph);
            var roster = HeroRoster.Load();
            var h = roster.Find(_viewing) ?? roster.Heroes[0];
            float x = 16f, w = pw - 32f, y = 12f;
            UiKit.Place(_role.rectTransform, x, y, w, 16f); y += 18f;
            _role.text = UiText.Upper(T(LocKeys.Role(h.Stats.Role))) + " · " + (int)h.Stats.TotalHealth + " HP";
            UiKit.Place(_name.rectTransform, x, y, w, 40f); y += 42f;
            _name.text = UiText.Upper(h.Stats.DisplayName);
            _name.fontSize = _name.preferredWidth > w ? 28 : 36;
            _name.color = h.Color;
            UiKit.Place(_title.rectTransform, x, y, w, 18f); y += 20f;
            _title.text = T(LocKeys.HeroTitle(h.Key));
            UiKit.Place(_lore.rectTransform, x, y, w, 44f); y += 48f;
            _lore.text = T(LocKeys.HeroLore(h.Key));
            float rowH = Mathf.Max(34f, (ph - y - 64f) / 6f);
            for (int i = 0; i < 6; i++)
            {
                var slot = (AbilitySlot)i;
                UiKit.Place(_slotLabel[i].rectTransform, x, y, w, 12f);
                UiKit.Place(_abName[i].rectTransform, x, y + 12f, w, 18f);
                UiKit.Place(_abDesc[i].rectTransform, x, y + 30f, w, rowH - 30f);
                _slotLabel[i].text = UiText.Upper(T("slot_" + LocKeys.SlotName(slot)));
                _abName[i].text = T(LocKeys.AbilityName(h.Key, slot));
                _abDesc[i].text = T(LocKeys.AbilityDesc(h.Key, slot));
                y += rowH;
            }
            UiKit.Place((RectTransform)_select.transform, x, ph - 56f, w, 44f);
            UiKit.ButtonText(_select).text = Up("select_hero");
        }
    }
}
