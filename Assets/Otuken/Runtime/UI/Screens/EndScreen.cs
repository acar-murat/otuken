using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// End screen (SPEC 8.2.22): VICTORY / DEFEAT / DRAW, the final score, the scoreboard, REMATCH (same request)
    /// and CHANGE HERO, which opens the Play page with the hero row focused, not the home screen [FIX 19.4.8].
    /// </summary>
    public sealed class EndScreen : UiScreen
    {
        Image _panel;
        Text _result, _sub;
        ScoreboardView _board;
        Button _rematch, _change, _home;

        public EndScreen(UiRoot ui) : base(ui, "End") { }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Dim", UiPalette.WithAlpha(UiPalette.Dim, 0.82f)).rectTransform);
            _panel = UiKit.Panel(Root, "Panel", UiPalette.Felt);
            _panel.gameObject.AddComponent<Outline>().effectColor = UiPalette.Line;
            var p = _panel.transform;
            _result = UiKit.Label(p, "", 60, UiPalette.Gold, TextAnchor.MiddleCenter, true);
            _sub = UiKit.Label(p, "", 15, UiPalette.Ash, TextAnchor.MiddleCenter);
            _board = new ScoreboardView(p);
            _rematch = UiKit.Button(p, "", Rematch, primary: true, size: 18);
            _change = UiKit.Button(p, "", Ui.ChangeHeroFromEnd, size: 18);
            _home = UiKit.Button(p, "", () => Ui.Show(ScreenId.Home), size: 14);
        }

        void Rematch()
        {
            var m = Ui.LastMatch;
            var req = m != null && m.Request != null ? m.Request : new MatchRequest();
            var s = Ui.Settings;
            Ui.RequestPlay(new MatchRequest
            {
                MapKey = req.MapKey, Mode = req.Mode, HeroKey = s.Hero, Difficulty = req.Difficulty, Online = req.Online,
                AllyBots = req.AllyBots, FoeBots = req.FoeBots, Seed = req.Seed + 1,
            });
        }

        public override void Refresh()
        {
            float w = Mathf.Min(660f, Vw - 40f), h = Mathf.Min(Vh - 40f, 600f);
            UiKit.PlaceAt(_panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
            var m = Ui.LastMatch;
            var local = m != null && m.Units != null ? m.Units.LocalUnit : null;
            int team = local != null ? local.State.Team : 0;
            string key = ScoreboardLogic.ResultKey(Ui.LastWinner, team);
            _result.text = Up(key);
            _result.color = key == "victory" ? UiPalette.Gold : key == "defeat" ? UiPalette.Red : UiPalette.Bone;
            UiKit.Place(_result.rectTransform, 0f, 16f, w, 70f);
            if (m != null)
            {
                var hud = m.Hud(team);
                _sub.text = T("final_score") + "  " + Score(hud.ScoreA, m.Mode) + " – " + Score(hud.ScoreB, m.Mode);
                _board.Show(m.Units, m.Mode, team, w - 40f);
            }
            else _sub.text = "";
            UiKit.Place(_sub.rectTransform, 0f, 86f, w, 22f);
            UiKit.Place(_board.Rect, 20f, 120f, w - 40f, h - 190f);
            float bw = (w - 40f - 16f) / 3f;
            UiKit.Place((RectTransform)_rematch.transform, 20f, h - 58f, bw, 44f);
            UiKit.Place((RectTransform)_change.transform, 28f + bw, h - 58f, bw, 44f);
            UiKit.Place((RectTransform)_home.transform, 36f + 2 * bw, h - 58f, bw, 44f);
            UiKit.ButtonText(_rematch).text = Up("rematch");
            UiKit.ButtonText(_change).text = Up("change_hero");
            UiKit.ButtonText(_home).text = Up("tab_home");
        }

        static string Score(float v, GameMode mode) =>
            mode == GameMode.Control || mode == GameMode.Escort ? UiText.Percent(v / 100f) : Mathf.RoundToInt(v).ToString();
    }
}
