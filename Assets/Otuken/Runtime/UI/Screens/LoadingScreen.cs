using UnityEngine;
using UnityEngine.UI;

namespace Otuken.UI
{
    /// <summary>
    /// Full-screen NIGHT with the Ötüken logo, mode, map, a gold progress bar and "Raising the steppe… NN%" (SPEC 8.2.3).
    /// </summary>
    public sealed class LoadingScreen : UiScreen
    {
        Text _mode, _map, _status;
        RectTransform _barBack;
        Image _fill, _logo;
        float _progress;
        string _key = "loading";

        public LoadingScreen(UiRoot ui) : base(ui, "Loading") { }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Bg", UiPalette.Night).rectTransform);
            _logo = UiKit.Logo(Root, Otuken.Core.AppIcons.LogoLarge);
            _mode = UiKit.Label(Root, "", 30, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            _map = UiKit.Label(Root, "", 16, UiPalette.Gold, TextAnchor.MiddleCenter);
            var back = UiKit.Panel(Root, "Bar", UiPalette.Hex(0x1F393D));
            _barBack = back.rectTransform;
            back.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            _fill = UiKit.Panel(back.transform, "Fill", UiPalette.Gold);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            UiKit.Stretch(_fill.rectTransform);
            _status = UiKit.Label(Root, "", 13, UiPalette.Ash, TextAnchor.MiddleCenter);
        }

        public void Set(float progress01, string locKey)
        {
            _progress = Mathf.Clamp01(progress01);
            if (!string.IsNullOrEmpty(locKey)) _key = locKey;
            Refresh();
        }

        public override void Refresh()
        {
            var s = Ui.Settings;
            float y = Vh * 0.42f - 70f;
            float ls = Mathf.Clamp(Vh * 0.2f, 96f, 160f);
            UiKit.Place(_logo.rectTransform, (Vw - ls) * 0.5f, y - 36f - ls, ls, ls);
            UiKit.Place(_mode.rectTransform, 0f, y - 20f, Vw, 40f);
            UiKit.Place(_map.rectTransform, 0f, y + 22f, Vw, 24f);
            float w = Mathf.Min(520f, Vw * 0.6f);
            UiKit.Place(_barBack, (Vw - w) * 0.5f, y + 60f, w, 10f);
            UiKit.Place(_status.rectTransform, 0f, y + 78f, Vw, 20f);
            _mode.text = UiText.Upper(T(Otuken.Core.LocKeys.Mode(ModeMaps.ModeOf(s.Map))));
            _map.text = T(Otuken.Core.LocKeys.Map(s.Map));
            _fill.fillAmount = _progress;
            _status.text = T(_key) + " " + UiText.Percent(_progress);
        }
    }
}
