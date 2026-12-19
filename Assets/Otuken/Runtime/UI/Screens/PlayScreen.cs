using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// "How do you want to play?" (SPEC 8.2.14): game mode list, YOUR HERO grid (12 heroes, two rows of 6 on narrow
    /// screens), rival strength, VS BOTS and PLAYER MATCH (hidden for FFA). The end screen's CHANGE HERO opens this
    /// page with the hero row focused [FIX 19.4.8].
    /// </summary>
    public sealed class PlayScreen : UiScreen
    {
        TopBar _bar;
        Text _title, _modeHeader, _heroHeader, _rivalHeader;
        readonly Button[] _modes = new Button[5];
        readonly Button[] _diff = new Button[3];
        Button _vsBots, _players;
        HeroGrid _heroes;
        Image _heroFocus;
        float _t;

        public PlayScreen(UiRoot ui) : base(ui, "Play") { }

        public override void Build()
        {
            UiKit.Stretch(UiKit.Panel(Root, "Dim", UiPalette.WithAlpha(UiPalette.Night, 0.82f)).rectTransform);
            _bar = new TopBar(Ui, Root);
            _title = UiKit.Label(Root, "", 22, UiPalette.Bone, TextAnchor.MiddleCenter, true);
            _modeHeader = UiKit.Label(Root, "", 12, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            _heroHeader = UiKit.Label(Root, "", 12, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            _rivalHeader = UiKit.Label(Root, "", 12, UiPalette.Ash, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < _modes.Length; i++)
            {
                int m = i;
                _modes[i] = UiKit.Button(Root, "", () => Ui.ChangeSettings(s => s.Map = ModeMaps.Maps[m]), size: 17);
                UiKit.ButtonText(_modes[i]).alignment = TextAnchor.MiddleLeft;
                UiKit.ButtonText(_modes[i]).rectTransform.offsetMin = new Vector2(16f, 0f);
            }
            _heroFocus = UiKit.Panel(Root, "HeroFocus", UiPalette.WithAlpha(UiPalette.Gold, 0.12f), false);
            _heroes = new HeroGrid(Root, PickHero);
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                _diff[i] = UiKit.Button(Root, "", () => Ui.ChangeSettings(s => s.Difficulty = (Difficulty)d), size: 16);
            }
            _vsBots = UiKit.Button(Root, "", PlayBots, primary: true, size: 30);
            _players = UiKit.Button(Root, "", () => Ui.Show(ScreenId.Lobby), size: 20);
        }

        void PickHero(string key)
        {
            Ui.ChangeSettings(s => s.Hero = key);
        }

        void PlayBots()
        {
            var s = Ui.Settings;
            var mode = ModeMaps.ModeOf(s.Map);
            Ui.RequestPlay(new MatchRequest
            {
                MapKey = s.Map, Mode = mode, HeroKey = s.Hero, Difficulty = s.Difficulty,
                AllyBots = mode == GameMode.Ffa ? 0 : MatchRules.TeamSize - 1,
                FoeBots = mode == GameMode.Ffa ? 7 : MatchRules.TeamSize,
            });
        }

        public override void Refresh()
        {
            _bar.Layout(ScreenId.Play);
            var s = Ui.Settings;
            var safe = Safe;
            float ts = Ts;
            float top = 70f;
            UiKit.Place(_title.rectTransform, 0f, top, Vw, 30f * ts);
            _title.text = Up("choose");

            float colW = Mathf.Min((safe.width - 24f - 32f) / 2f, 520f);
            float lx = safe.center.x - colW - 12f, rx = safe.center.x + 12f;
            float y = top + 40f * ts;
            UiKit.Place(_modeHeader.rectTransform, lx, y, colW, 16f);
            _modeHeader.text = Up("game_mode");
            y += 20f;
            float rowH = Mathf.Min(56f * ts, (Vh - y - 260f) / 5f);
            rowH = Mathf.Max(rowH, 34f);
            int sel = ModeMaps.IndexOfMap(s.Map);
            for (int i = 0; i < _modes.Length; i++)
            {
                UiKit.Place((RectTransform)_modes[i].transform, lx, y + i * (rowH + 4f), colW, rowH);
                UiKit.ButtonText(_modes[i]).text = UiText.Upper(T(LocKeys.Mode(ModeMaps.Modes[i]))) + "   <color=#E8B54A>" + T(LocKeys.Map(ModeMaps.Maps[i])) + "</color>";
                UiKit.Select(_modes[i], i == sel);
            }
            y += 5f * (rowH + 4f) + 10f;
            UiKit.Place(_heroHeader.rectTransform, lx, y, colW, 16f);
            _heroHeader.text = Up("your_hero");
            y += 20f;
            float gridH = Mathf.Max(80f, safe.yMax - 16f - y);
            UiKit.Place(_heroFocus.rectTransform, lx - 6f, y - 6f, colW + 12f, gridH + 12f);
            _heroes.Layout(lx, y, colW, gridH, 64f * ts);
            _heroes.SetSelected(s.Hero);
            if (Ui.Flow.FocusHeroRow) _heroes.Focused = true;
            UiKit.SetActive(_heroFocus, _heroes.Focused);

            float ry = top + 40f * ts;
            UiKit.Place(_rivalHeader.rectTransform, rx, ry, colW, 16f);
            _rivalHeader.text = Up("rival");
            ry += 20f;
            string[] diffKeys = { "diff_easy", "diff_normal", "diff_hard" };
            float dw = (colW - 16f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                UiKit.Place((RectTransform)_diff[i].transform, rx + i * (dw + 8f), ry, dw, 44f * ts);
                UiKit.ButtonText(_diff[i]).text = Up(diffKeys[i]);
                UiKit.Select(_diff[i], (int)s.Difficulty == i);
            }
            ry += 44f * ts + 24f;
            UiKit.Place((RectTransform)_vsBots.transform, rx, ry, colW, 84f * ts);
            UiKit.ButtonText(_vsBots).text = Up("vs_bots");
            ry += 84f * ts + 12f;
            bool ffa = ModeMaps.ModeOf(s.Map) == GameMode.Ffa;
            UiKit.SetActive(_players, !ffa);
            UiKit.Place((RectTransform)_players.transform, rx, ry, colW, 60f * ts);
            UiKit.ButtonText(_players).text = Up("vs_players");
        }

        public override void Tick(float dt)
        {
            _t += dt;
            _heroes.Tick(dt);
            UiKit.SetActive(_heroFocus, _heroes.Focused);
            if (_heroes.Focused) _heroFocus.color = UiPalette.WithAlpha(UiPalette.Gold, 0.08f + 0.06f * Mathf.Sin(_t * 4f));
            float k = 1f + 0.015f * Mathf.Sin(2.4f * _t);
            _vsBots.transform.localScale = new Vector3(k, k, 1f);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.enterKey.wasPressedThisFrame && Ui.Flow.Visible == ScreenId.Play) PlayBots();
        }
    }
}
