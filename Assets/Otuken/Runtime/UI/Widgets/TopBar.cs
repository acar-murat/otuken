using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Menu top bar (SPEC 8.2.9): logo or "‹ BACK" on sub-pages, tabs HOME / HEROES, and on the right SETTINGS and
    /// a language toggle showing the other language. 56 px tall; the touch version is larger.
    /// </summary>
    public sealed class TopBar
    {
        readonly UiRoot _ui;
        readonly RectTransform _root;
        readonly Text _logo;
        readonly Image _mark;
        readonly Button _back, _home, _heroes, _settings, _lang;

        public TopBar(UiRoot ui, Transform parent)
        {
            _ui = ui;
            _root = UiKit.Node("TopBar", parent);
            var shade = UiKit.Panel(_root, "Shade", UiPalette.WithAlpha(UiPalette.Night, 0.55f), false);
            UiKit.Stretch(shade.rectTransform);
            _mark = UiKit.Logo(_root, AppIcons.Logo);
            _logo = UiKit.Label(_root, "ÖTÜKEN", 30, UiPalette.Bone, TextAnchor.MiddleLeft, true);
            _back = UiKit.Button(_root, "", () => ui.Show(ScreenId.Home), size: 15);
            _home = UiKit.Button(_root, "", () => ui.Show(ScreenId.Home), size: 17);
            _heroes = UiKit.Button(_root, "", () => ui.Show(ScreenId.Heroes), size: 17);
            _settings = UiKit.Button(_root, "", () => ui.Show(ScreenId.Settings), size: 13);
            _lang = UiKit.Button(_root, "", () => ui.ChangeSettings(s => s.Language = s.Language == "en" ? "tr" : "en"), size: 13);
        }

        public void Layout(ScreenId page)
        {
            var safe = _ui.SafeRect;
            bool touch = _ui.TouchMode;
            float h = touch ? 64f : 56f;
            UiKit.Place(_root, 0f, 0f, _ui.CanvasSize.x, h);
            bool sub = page != ScreenId.Home;
            UiKit.SetActive(_logo, !sub);
            UiKit.SetActive(_mark, !sub);
            UiKit.SetActive(_back, sub);
            float x = safe.xMin + 16f;
            // Logo mark beside the title, as in the earlier Unity version's top bar.
            float m = h - 14f;
            UiKit.Place(_mark.rectTransform, x, 7f, m, m);
            float tx = _mark.enabled ? x + m + 8f : x;
            UiKit.Place(_logo.rectTransform, tx, 8f, x + 212f - tx, 40f);
            UiKit.Place((RectTransform)_back.transform, x, 10f, 110f, h - 20f);
            float tabW = touch ? 150f : 120f;
            UiKit.Place((RectTransform)_home.transform, x + 220f, 8f, tabW, h - 16f);
            UiKit.Place((RectTransform)_heroes.transform, x + 228f + tabW, 8f, tabW, h - 16f);
            float bh = touch ? 44f : 30f;
            UiKit.Place((RectTransform)_lang.transform, safe.xMax - 16f - 70f, (h - bh) * 0.5f, 70f, bh);
            UiKit.Place((RectTransform)_settings.transform, safe.xMax - 24f - 70f - 140f, (h - bh) * 0.5f, 140f, bh);

            UiKit.ButtonText(_back).text = "‹ " + UiText.Upper(UiText.T("back"));
            UiKit.ButtonText(_home).text = UiText.Upper(UiText.T("tab_home"));
            UiKit.ButtonText(_heroes).text = UiText.Upper(UiText.T("tab_heroes"));
            UiKit.ButtonText(_settings).text = UiText.Upper(UiText.T("settings"));
            UiKit.ButtonText(_lang).text = _ui.Settings.Language == "en" ? "TÜRKÇE" : "ENGLISH";
            UiKit.Select(_home, page == ScreenId.Home);
            UiKit.Select(_heroes, page == ScreenId.Heroes);
        }
    }
}
