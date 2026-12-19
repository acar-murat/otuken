using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// The Sun Dais home (SPEC 8.2.10–8.2.12): shading over the 3D dais, top bar, the hero block bottom left
    /// (role · health, name, title, six kit tiles) and the PLAY button bottom right with "Mode · Map" above it.
    /// PLAY opens the play page; Enter does the same on PC. The new-player card offers the tutorial.
    /// </summary>
    public sealed class HomeScreen : UiScreen
    {
        TopBar _bar;
        Text _roleLine, _heroName, _heroTitle, _modeMap, _footer;
        Button _play, _quit, _tutorial;
        readonly Image[] _kit = new Image[6];
        float _slide = 1f, _t;
        string _shownHero;

        public HomeScreen(UiRoot ui) : base(ui, "Home") { }

        public override void Build()
        {
            var left = UiKit.Panel(Root, "ShadeL", UiPalette.WithAlpha(UiPalette.Night, 0.45f), false);
            left.rectTransform.anchorMin = Vector2.zero; left.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            left.rectTransform.offsetMin = left.rectTransform.offsetMax = Vector2.zero;
            var bottom = UiKit.Panel(Root, "ShadeB", UiPalette.WithAlpha(UiPalette.Night, 0.35f), false);
            bottom.rectTransform.anchorMin = Vector2.zero; bottom.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            bottom.rectTransform.offsetMin = bottom.rectTransform.offsetMax = Vector2.zero;

            _bar = new TopBar(Ui, Root);
            _roleLine = UiKit.ShadowLabel(Root, "", 13, UiPalette.Gold);
            _heroName = UiKit.ShadowLabel(Root, "", 64, UiPalette.Bone);
            _heroName.horizontalOverflow = HorizontalWrapMode.Overflow;
            _heroTitle = UiKit.ShadowLabel(Root, "", 16, UiPalette.Ash, bold: false);
            for (int i = 0; i < 6; i++)
            {
                _kit[i] = UiKit.Panel(Root, "Kit" + i, UiPalette.HudCard, false);
                var lbl = UiKit.Label(_kit[i].transform, "", 10, UiPalette.Bone, TextAnchor.MiddleCenter, true);
                UiKit.Stretch(lbl.rectTransform);
            }
            _modeMap = UiKit.ShadowLabel(Root, "", 13, UiPalette.Bone, TextAnchor.MiddleRight);
            _play = UiKit.Button(Root, "", () => Ui.Show(ScreenId.Play), primary: true, size: 40);
            _quit = UiKit.Button(Root, "", Ui.RequestQuit, size: 13);
            _tutorial = UiKit.Button(Root, "", StartTutorial, size: 15);
            _footer = UiKit.Label(Root, "", 10, UiPalette.WithAlpha(UiPalette.Ash, 0.7f));
        }

        void StartTutorial()
        {
            var s = Ui.Settings;
            Ui.RequestPlay(new MatchRequest { MapKey = "otuken", Mode = GameMode.Control, HeroKey = s.Hero, Tutorial = true, AllyBots = 0, FoeBots = 0 });
        }

        public override void Refresh()
        {
            _bar.Layout(ScreenId.Home);
            var s = Ui.Settings;
            var safe = Safe;
            var hero = HeroRoster.Load().Find(s.Hero) ?? HeroRoster.Load().Heroes[0];
            if (_shownHero != hero.Key) { _shownHero = hero.Key; _slide = 0f; }

            float x = safe.xMin + 40f, bottomY = safe.yMax - 40f;
            UiKit.Place(_roleLine.rectTransform, x, bottomY - 190f, 500f, 18f);
            _roleLine.text = UiText.Upper(T(LocKeys.Role(hero.Stats.Role))) + " · " + (int)hero.Stats.TotalHealth + " " + Up("health");
            int nameSize = Vw >= 1100f ? 64 : 52;
            _heroName.fontSize = nameSize;
            _heroName.text = UiText.Upper(hero.Stats.DisplayName);
            while (_heroName.fontSize > 36 && _heroName.preferredWidth > Vw * 0.42f) _heroName.fontSize -= 4;
            UiKit.Place(_heroName.rectTransform, x, bottomY - 172f, Vw * 0.5f, 72f);
            UiKit.Place(_heroTitle.rectTransform, x, bottomY - 98f, 600f, 22f);
            _heroTitle.text = T(LocKeys.HeroTitle(hero.Key));
            for (int i = 0; i < 6; i++)
            {
                UiKit.Place(_kit[i].rectTransform, x + i * 46f, bottomY - 66f, 40f, 40f);
                _kit[i].GetComponentInChildren<Text>().text = UiText.Upper(T("slot_" + LocKeys.SlotName((AbilitySlot)i))).Substring(0, 1);
                _kit[i].color = UiPalette.WithAlpha(hero.Color, 0.35f);
            }

            float ts = Touch ? 1.08f : 1f;
            float pw = Mathf.Clamp(Vw * 0.21f, 230f, 290f) * ts, ph = 78f * (Touch ? 1.12f : 1f);
            float px = safe.xMax - 32f - pw, py = safe.yMax - 26f - ph;
            UiKit.Place((RectTransform)_play.transform, px, py, pw, ph);
            UiKit.ButtonText(_play).text = Up("play_big");
            UiKit.Place(_modeMap.rectTransform, px - 100f, py - 24f, pw + 100f, 20f);
            _modeMap.text = T(LocKeys.Mode(ModeMaps.ModeOf(s.Map))) + " · " + T(LocKeys.Map(s.Map)) + (Touch ? "" : "   [ENTER]");

            bool pc = !Application.isMobilePlatform;
            UiKit.SetActive(_quit, pc);
            UiKit.Place((RectTransform)_quit.transform, safe.xMax - 140f, 70f, 124f, 30f);
            UiKit.ButtonText(_quit).text = Up("login_quit");

            UiKit.SetActive(_tutorial, !s.TutorialDone);
            UiKit.Place((RectTransform)_tutorial.transform, safe.xMin + 16f, 80f, Mathf.Min(340f, Vw * 0.3f), 44f);
            UiKit.ButtonText(_tutorial).text = T("tut_start");

            UiKit.Place(_footer.rectTransform, safe.xMin + 16f, safe.yMax - 16f, 600f, 14f);
            _footer.text = "v" + Application.version + " · Unity";
        }

        public override void Tick(float dt)
        {
            _t += dt;
            if (_slide < 1f)
            {
                // Hero name slides in from −40 px, ease-out cubic, 0.35 s (8.2.11).
                _slide = Mathf.Min(1f, _slide + dt / 0.35f);
                float e = 1f - Mathf.Pow(1f - _slide, 3f);
                var p = _heroName.rectTransform.anchoredPosition;
                _heroName.rectTransform.anchoredPosition = new Vector2(Safe.xMin + 40f - 40f * (1f - e), p.y);
                _heroName.color = UiPalette.WithAlpha(UiPalette.Bone, e);
            }
            // Gentle pulse on PLAY.
            float k = 1f + 0.02f * Mathf.Sin(2.4f * _t);
            _play.transform.localScale = new Vector3(k, k, 1f);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.enterKey.wasPressedThisFrame) Ui.Show(ScreenId.Play);
        }
    }
}
