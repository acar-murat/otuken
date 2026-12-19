using UnityEngine;
using UnityEngine.UI;

namespace Otuken.UI
{
    /// <summary>
    /// Pause panel over the HUD (SPEC 8.2.19): PAUSED, RESUME, SETTINGS, LEAVE MATCH. Offline, App holds the match
    /// runner while this is open (<see cref="UiRoot.SimulationPaused"/>); online the match keeps running and only
    /// local input stops. Global time is never touched.
    /// </summary>
    public sealed class PauseScreen : UiScreen
    {
        Image _panel;
        Text _title, _note;
        Button _resume, _settings, _leave;

        public PauseScreen(UiRoot ui) : base(ui, "Pause") { }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Dim", UiPalette.Dim).rectTransform);
            _panel = UiKit.Panel(Root, "Panel", UiPalette.Felt);
            _panel.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            UiKit.PlaceAt(_panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 362f));
            var p = _panel.transform;
            _title = UiKit.Label(p, "", 40, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            UiKit.Place(_title.rectTransform, 0f, 24f, 420f, 50f);
            _resume = UiKit.Button(p, "", Ui.TogglePause, primary: true, size: 22);
            UiKit.Place((RectTransform)_resume.transform, 40f, 100f, 340f, 52f);
            _settings = UiKit.Button(p, "", () => Ui.Show(Otuken.Core.ScreenId.Settings), size: 18);
            UiKit.Place((RectTransform)_settings.transform, 40f, 168f, 340f, 46f);
            _leave = UiKit.Button(p, "", Ui.RequestLeave, size: 18);
            UiKit.Place((RectTransform)_leave.transform, 40f, 230f, 340f, 46f);
            _note = UiKit.Label(p, "", 12, UiPalette.Ash, TextAnchor.MiddleCenter);
            UiKit.Place(_note.rectTransform, 20f, 300f, 380f, 40f);
        }

        public override void Refresh()
        {
            _title.text = Up("paused");
            UiKit.ButtonText(_resume).text = Up("resume");
            UiKit.ButtonText(_settings).text = Up("settings");
            UiKit.ButtonText(_leave).text = Up("leave");
            _note.text = Ui.Online ? T("pause_online") : "";
        }
    }
}
