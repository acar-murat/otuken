using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// The match HUD (SPEC 8.3): health panel with 25-point blocks (PC bottom left; phone top left [FIX 19.4.9]),
    /// ability tiles with live keycaps [FIX 19.4.11], ultimate ring, crosshair, hit marker (0.3 s / 0.45 s kill),
    /// damage-direction arcs, hurt flash and low-health vignette, score panel, kill feed, takedown notices, alive
    /// counter, status chips, damage numbers, Tab scoreboard, death overlay, in-match hero picker and phone controls.
    /// Everything here is cosmetic and reads the match through <see cref="IMatchView"/>.
    /// </summary>
    public sealed class MatchHud : UiScreen
    {
        IMatchView _match;
        FeelConstants _feel;

        // widgets
        RectTransform _crosshair;
        Image _hurt, _lowHp;
        RectTransform _health;
        Image _token;
        Text _heroName, _hpText, _hpMax;
        readonly List<Image> _blocks = new List<Image>();
        readonly List<HealthBlock> _blockData = new List<HealthBlock>();
        AbilityTile[] _tiles;
        Image _ultTrack, _ultFill, _ultDisc;
        Text _ultText, _ultCap;
        RectTransform _score;
        Text _scoreA, _scoreB, _labelA, _labelB, _timer, _status;
        Image _barA, _barB;
        Text _alive;
        readonly List<Text> _feedRows = new List<Text>();
        readonly List<Image> _feedBgs = new List<Image>();
        Text _takedown, _tdCount;
        Text _chips;
        RectTransform _marker;
        readonly Image[] _markerArms = new Image[4];
        Image _killRing;
        readonly List<Image> _arcs = new List<Image>();
        readonly List<Text> _numbers = new List<Text>();
        Button _pause, _hero;
        Image _death;
        Text _fallen, _respawn;
        ScoreboardView _board;
        Image _boardBg;
        Image _pickerBand;
        HeroGrid _picker;
        TouchControlsView _touch;
        bool _editorOverlay;

        // state
        readonly HitMarkerState _hit = new HitMarkerState();
        readonly DamageArcs _arcState = new DamageArcs();
        readonly KillFeed _feed = new KillFeed();
        readonly TakedownStreak _streak = new TakedownStreak();
        readonly DamageNumbers _dmgNumbers = new DamageNumbers();
        float _hurtLeft, _tdLeft, _t, _boardRefresh;
        bool _pickerOpen;

        public MatchHud(UiRoot ui) : base(ui, "MatchHud") { }

        public override void Build()
        {
            _hurt = UiKit.Panel(Root, "Hurt", new Color(1f, 0.36f, 0.28f, 0f), false);
            UiKit.Stretch(_hurt.rectTransform);
            _lowHp = UiKit.Panel(Root, "LowHp", new Color(0.4f, 0f, 0f, 0f), false);
            UiKit.Stretch(_lowHp.rectTransform);

            // Crosshair: four 9 px arms, 5 px gap, white @90% over black @50%, centre dot (8.3.8).
            _crosshair = UiKit.Node("Crosshair", Root);
            UiKit.PlaceAt(_crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
            foreach (var d in dirs)
            {
                var back = UiKit.Panel(_crosshair, "ArmBack", new Color(0f, 0f, 0f, 0.5f), false);
                var arm = UiKit.Panel(_crosshair, "Arm", new Color(1f, 1f, 1f, 0.9f), false);
                bool vert = d.y != 0f;
                var pos = d * 9.5f;
                UiKit.PlaceAt(back.rectTransform, new Vector2(0.5f, 0.5f), pos, vert ? new Vector2(4f, 11f) : new Vector2(11f, 4f));
                UiKit.PlaceAt(arm.rectTransform, new Vector2(0.5f, 0.5f), pos, vert ? new Vector2(2f, 9f) : new Vector2(9f, 2f));
            }
            var dot = UiKit.Circle(_crosshair, "Dot", Color.white);
            UiKit.PlaceAt(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2.4f, 2.4f));

            // Hit marker X and kill ring.
            _marker = UiKit.Node("HitMarker", Root);
            UiKit.PlaceAt(_marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));
            for (int i = 0; i < 4; i++)
            {
                _markerArms[i] = UiKit.Panel(_marker, "X", Color.white, false);
                _markerArms[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f + 90f * i);
            }
            _killRing = UiKit.Circle(_marker, "KillRing", UiPalette.Red, true);
            UiKit.PlaceAt(_killRing.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * FeelDefaults.KillRingRadius * 2f);

            for (int i = 0; i < FeelDefaults.HitArcMax; i++)
            {
                var arc = UiKit.Radial(Root, "HurtArc", UiPalette.WithAlpha(UiPalette.Red, 0.55f), true);
                arc.fillOrigin = (int)Image.Origin360.Top;
                _arcs.Add(arc);
            }

            // Health panel.
            _health = UiKit.Node("Health", Root);
            _token = UiKit.Circle(_health, "Token", Color.white);
            _heroName = UiKit.ShadowLabel(_health, "", 14, UiPalette.Bone);
            _hpText = UiKit.ShadowLabel(_health, "", 40, UiPalette.Bone);
            _hpText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hpMax = UiKit.ShadowLabel(_health, "", 15, UiPalette.Ash, bold: false);
            _hpMax.horizontalOverflow = HorizontalWrapMode.Overflow;

            // PC ability tiles: alt, skill2, skill.
            _tiles = new[] { new AbilityTile(Root, false, ""), new AbilityTile(Root, false, ""), new AbilityTile(Root, false, "") };
            _ultTrack = UiKit.Circle(Root, "UltTrack", new Color(1f, 1f, 1f, 0.12f), true);
            _ultFill = UiKit.Radial(_ultTrack.transform, "UltFill", UiPalette.Ult, true);
            UiKit.Stretch(_ultFill.rectTransform);
            _ultDisc = UiKit.Circle(_ultTrack.transform, "UltDisc", UiPalette.Gold);
            UiKit.Stretch(_ultDisc.rectTransform, 4f);
            _ultText = UiKit.ShadowLabel(_ultTrack.transform, "", 20, UiPalette.Bone, TextAnchor.MiddleCenter);
            UiKit.Stretch(_ultText.rectTransform);
            var capBg = UiKit.Panel(_ultTrack.transform, "Keycap", UiPalette.WithAlpha(UiPalette.Bone, 0.92f), false);
            UiKit.PlaceAt(capBg.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(40f, 20f));
            _ultCap = UiKit.Label(capBg.transform, "", 12, UiPalette.Ink, TextAnchor.MiddleCenter, true);
            UiKit.Stretch(_ultCap.rectTransform);

            // Score panel (top centre, no plate).
            _score = UiKit.Node("Score", Root);
            _labelA = UiKit.ShadowLabel(_score, "", 11, UiPalette.Team0, TextAnchor.MiddleLeft);
            _labelB = UiKit.ShadowLabel(_score, "", 11, UiPalette.Team1, TextAnchor.MiddleRight);
            _scoreA = UiKit.ShadowLabel(_score, "", 26, UiPalette.Team0, TextAnchor.MiddleLeft);
            _scoreB = UiKit.ShadowLabel(_score, "", 26, UiPalette.Team1, TextAnchor.MiddleRight);
            _timer = UiKit.ShadowLabel(_score, "", 24, UiPalette.Bone, TextAnchor.MiddleCenter);
            _status = UiKit.ShadowLabel(_score, "", 11, UiPalette.Gold, TextAnchor.MiddleCenter);
            _barA = UiKit.Panel(_score, "BarA", UiPalette.Team0, false);
            _barA.type = Image.Type.Filled; _barA.fillMethod = Image.FillMethod.Horizontal;
            _barB = UiKit.Panel(_score, "BarB", UiPalette.Team1, false);
            _barB.type = Image.Type.Filled; _barB.fillMethod = Image.FillMethod.Horizontal; _barB.fillOrigin = 1;

            _alive = UiKit.ShadowLabel(Root, "", 18, UiPalette.Bone, TextAnchor.MiddleRight);
            for (int i = 0; i < KillFeed.MaxRows; i++)
            {
                var bg = UiKit.Panel(Root, "Feed", UiPalette.Hex(0x0A171A, 0.75f), false);
                var t = UiKit.Label(bg.transform, "", 13, UiPalette.Bone, TextAnchor.MiddleRight);
                UiKit.Stretch(t.rectTransform, 6f);
                t.supportRichText = true;
                _feedBgs.Add(bg); _feedRows.Add(t);
            }
            _takedown = UiKit.ShadowLabel(Root, "", 20, UiPalette.Hex(0xFF6B57), TextAnchor.MiddleCenter);
            _tdCount = UiKit.ShadowLabel(Root, "", 12, UiPalette.Ash, TextAnchor.MiddleCenter, false);
            _chips = UiKit.ShadowLabel(Root, "", 11, UiPalette.Gold, TextAnchor.UpperLeft);
            for (int i = 0; i < DamageNumbers.Max; i++)
            {
                var n = UiKit.ShadowLabel(Root, "", 34, UiPalette.Bone, TextAnchor.MiddleCenter);
                n.horizontalOverflow = HorizontalWrapMode.Overflow;
                _numbers.Add(n);
            }

            _touch = new TouchControlsView(Ui, Root);

            // Top-left buttons 52×52.
            _pause = UiKit.Button(Root, "II", Ui.TogglePause, size: 20);
            _hero = UiKit.Button(Root, "", ToggleHeroPicker, size: 11);

            // Death overlay.
            _death = UiKit.Panel(Root, "Death", UiPalette.HudCard, false);
            _fallen = UiKit.Label(_death.transform, "", 32, UiPalette.Red, TextAnchor.UpperCenter, true);
            UiKit.Place(_fallen.rectTransform, 0f, 6f, 320f, 40f);
            _respawn = UiKit.Label(_death.transform, "", 14, UiPalette.Bone, TextAnchor.UpperCenter);
            UiKit.Place(_respawn.rectTransform, 0f, 48f, 320f, 20f);

            // Tab scoreboard.
            _boardBg = UiKit.Panel(Root, "Board", UiPalette.WithAlpha(UiPalette.Dim, 0.85f), false);
            _board = new ScoreboardView(_boardBg.transform);

            // In-match hero picker band (8.2.20): the game keeps running.
            _pickerBand = UiKit.Panel(Root, "HeroPicker", UiPalette.Hex(0x081112, 0.6f), true);
            _picker = new HeroGrid(_pickerBand.transform, key =>
            {
                Ui.ChangeSettings(s => s.Hero = key);
                Ui.RequestHeroChange(key);
                _pickerOpen = false;
            });
        }

        public void OnMatchStarted(IMatchView m)
        {
            _match = m;
            _feel = FeelConstants.Current;
            _hit.Life = _feel.MarkerLife; _hit.LifeKill = _feel.MarkerLifeKill; _hit.PopScale = _feel.MarkerPopScale;
            _feed.Clear(); _arcState.Clear(); _streak.Reset(); _dmgNumbers.Clear();
            _pickerOpen = false;
            _touch.StartHint();
        }

        IMatchView Match => _match != null && !_match.IsOver ? _match : (Services.TryGet<IMatchView>(out var m) ? (_match = m) : _match);
        IUnit Local => Match?.Units?.LocalUnit;

        public void ToggleHeroPicker()
        {
            var u = Local;
            if (u == null) return;
            _pickerOpen = !_pickerOpen && HudFormat.CanChangeHero(u.State.Alive, u.Position.x, u.Position.z, u.State.Team, Match.Mode);
        }

        public void OpenLayoutEditor()
        {
            if (!Visible) { Root.gameObject.SetActive(true); _editorOverlay = true; }
            Root.SetAsLastSibling();
            _touch.SetVisible(true);
            _touch.OpenEditor();
        }

        // ---- events ----

        public void OnHit(HitEvent e, int localIndex)
        {
            if (e.SourceIndex == localIndex && localIndex >= 0)
            {
                _hit.Trigger(e.Kind);
                if (Ui.Settings.DamageNumbers && e.Kind != HitKind.OverTime && e.Amount > 0f) _dmgNumbers.Add(e.TargetIndex, e.Amount, e.Kind);
            }
        }

        public void OnDamaged(DamageReport r)
        {
            var u = Local;
            if (u == null || r.TargetIndex != u.Index || (r.Flags & DamageFlags.Quiet) != 0) return;
            _hurtLeft = _feel != null ? _feel.HurtFlash : FeelDefaults.HurtFlash;
            float amount = r.Result.Amount;
            Vector3 from = r.Point;
            var units = Match?.Units?.Units;
            if (units != null && r.SourceIndex >= 0)
                foreach (var s in units) if (s != null && s.Index == r.SourceIndex) { from = s.Position; break; }
            if (r.SourceIndex >= 0) _arcState.Add(from.x, from.z, amount, u.State.TotalMax);
        }

        public void OnKilled(KillReport r)
        {
            var u = Local;
            int lt = u != null ? u.State.Team : 0;
            bool mine = u != null && (r.Result.KillerIndex == u.Index || r.Result.VictimIndex == u.Index);
            _feed.Add(new KillFeed.Row
            {
                Killer = NameOf(r.Result.KillerIndex), KillerHero = r.KillerHero, KillerTeam = r.KillerTeam,
                Victim = NameOf(r.Result.VictimIndex), VictimHero = r.VictimHero, VictimTeam = r.VictimTeam, Mine = mine,
            });
            if (u != null && r.Result.KillerIndex == u.Index && Match != null)
            {
                string multi = _streak.Add(Match.Time);
                _takedown.text = (multi != null ? UiText.Upper(T(multi)) + "  " : "") + UiText.Upper(T("tk_you")) + " " + NameOf(r.Result.VictimIndex);
                _takedown.color = UiPalette.Hex(0xFF6B57);
                _tdLeft = 2.4f;
            }
        }

        string NameOf(int index)
        {
            var units = Match?.Units?.Units;
            if (units != null) foreach (var u in units) if (u != null && u.Index == index) return u.DisplayName;
            return "?";
        }

        // ---- layout ----

        public override void Refresh()
        {
            var safe = Safe;
            float k = Ui.Settings.HudScale;
            bool phone = Touch;
            var hp = HudLayout.HealthPanel(safe, phone, k);
            UiKit.Place(_health, 0f, 0f, 1f, 1f);
            float tokenR = phone ? 20f : 28f * k;
            if (phone)
            {
                UiKit.Place(_token.rectTransform, hp.x, hp.y, tokenR * 2f, tokenR * 2f);
                UiKit.Place(_heroName.rectTransform, hp.x + tokenR * 2f + 8f, hp.y - 2f, 200f, 14f);
                _heroName.fontSize = 11;
                UiKit.Place(_hpText.rectTransform, hp.x + tokenR * 2f + 8f, hp.y + 10f, 80f, 28f);
                _hpText.fontSize = 24;
                UiKit.Place(_hpMax.rectTransform, hp.x + tokenR * 2f + 70f, hp.y + 18f, 120f, 16f);
                _hpMax.fontSize = 12;
            }
            else
            {
                UiKit.Place(_token.rectTransform, hp.x + 28f * k - tokenR, hp.y - 44f * k - tokenR, tokenR * 2f, tokenR * 2f);
                float x = hp.x + 66f * k;
                UiKit.Place(_heroName.rectTransform, x, hp.y - 84f * k, 300f, 18f * k);
                _heroName.fontSize = (int)(14 * k);
                UiKit.Place(_hpText.rectTransform, x, hp.y - 70f * k, 140f, 44f * k);
                _hpText.fontSize = (int)(40 * k);
                UiKit.Place(_hpMax.rectTransform, x + 100f * k, hp.y - 50f * k, 200f, 20f * k);
                _hpMax.fontSize = (int)(15 * k);
            }

            for (int i = 0; i < 3; i++) _tiles[i].Layout(HudLayout.PcTile(safe, i, k), 60f * k, k);
            float ur = 44f * k;
            var uc = HudLayout.PcUltCentre(safe, k);
            UiKit.Place(_ultTrack.rectTransform, uc.x - ur, uc.y - ur, ur * 2f, ur * 2f);
            _ultText.fontSize = (int)(20 * k);

            float sw = HudLayout.ScoreWidth(Vw);
            UiKit.Place(_score, (Vw - sw) * 0.5f, safe.yMin + 10f, sw, 64f);
            UiKit.Place(_labelA.rectTransform, 0f, 0f, sw * 0.4f, 14f);
            UiKit.Place(_labelB.rectTransform, sw * 0.6f, 0f, sw * 0.4f, 14f);
            UiKit.Place(_scoreA.rectTransform, 0f, 14f, sw * 0.35f, 32f);
            UiKit.Place(_scoreB.rectTransform, sw * 0.65f, 14f, sw * 0.35f, 32f);
            UiKit.Place(_timer.rectTransform, sw * 0.35f, 8f, sw * 0.3f, 30f);
            UiKit.Place(_status.rectTransform, sw * 0.25f, 38f, sw * 0.5f, 14f);
            UiKit.Place(_barA.rectTransform, 0f, 50f, sw * 0.42f, 7f);
            UiKit.Place(_barB.rectTransform, sw * 0.58f, 50f, sw * 0.42f, 7f);

            UiKit.Place(_alive.rectTransform, safe.xMax - 12f - 200f, safe.yMin + 74f, 200f, 22f);
            for (int i = 0; i < _feedBgs.Count; i++)
            {
                var p = HudLayout.KillFeedRow(safe, i);
                UiKit.Place(_feedBgs[i].rectTransform, p.x, p.y, 330f, 24f);
            }
            UiKit.Place(_takedown.rectTransform, 0f, Vh * 0.6f, Vw, 26f);
            UiKit.Place(_tdCount.rectTransform, 0f, Vh * 0.6f + 26f, Vw, 16f);
            var chips = HudLayout.StatusChips(safe, phone, k);
            UiKit.Place(_chips.rectTransform, chips.x, chips.y, 400f, 60f);

            var p0 = HudLayout.TopButton(safe, 0);
            UiKit.Place((RectTransform)_pause.transform, p0.x, p0.y, 52f, 52f);
            var p1 = HudLayout.TopButton(safe, Ui.Online ? 2 : 1);
            UiKit.Place((RectTransform)_hero.transform, p1.x, p1.y, 52f, 52f);
            UiKit.ButtonText(_hero).text = UiText.Upper(T("change_hero")) + (phone ? "" : "\n[" + GameActions.Keycap(Ui.Input.Actions.Hero) + "]");

            UiKit.Place(_death.rectTransform, (Vw - 320f) * 0.5f, Vh * 0.4f, 320f, 76f);
            float bw = Mathf.Min(660f, Vw - 40f);
            UiKit.Place(_boardBg.rectTransform, (Vw - bw) * 0.5f, 90f, bw, Vh - 180f);
            UiKit.Place(_board.Rect, 20f, 16f, bw - 40f, Vh - 212f);
            UiKit.Place(_pickerBand.rectTransform, 0f, Vh * 0.1f, Vw, Vh * 0.62f);
            _picker.Layout(Mathf.Max(20f, (Vw - 6f * 190f) * 0.5f), 20f, Mathf.Min(Vw - 40f, 6f * 190f), Vh * 0.62f - 40f, 180f);
            _picker.Refresh();
            _touch.SetVisible(phone);
        }

        // ---- frame ----

        public override void Tick(float dt)
        {
            _t += dt;
            if (_editorOverlay && !_touch.Editing)
            {
                _editorOverlay = false;
                if (Ui.Flow.Page != ScreenId.Match) { Root.gameObject.SetActive(false); return; }
            }
            var m = Match;
            var u = Local;
            bool phone = Touch;
            float k = Ui.Settings.HudScale;
            bool alive = u != null && u.State.Alive;
            UiKit.SetActive(_crosshair, alive && !phone || alive && phone);

            if (phone) _touch.Tick(u, Ui.Input.Actions, dt);
            if (u == null || m == null) { HideDynamic(); return; }
            var c = u.State;

            // Health panel.
            _token.color = u.Hero != null ? u.Hero.Color : Color.white;
            _heroName.text = UiText.Upper(u.Hero != null ? u.Hero.Stats.DisplayName : c.HeroKey);
            float total = c.Health + c.Armour + c.Shield;
            _hpText.text = Mathf.CeilToInt(total).ToString();
            bool low = HudFormat.LowHealth(total, c.TotalMax);
            _hpText.color = low ? Color.Lerp(UiPalette.Red, UiPalette.Bone, 0.5f + 0.5f * Mathf.Sin(_t * 8f)) : UiPalette.Bone;
            _hpMax.text = "/ " + Mathf.RoundToInt(c.TotalMax) + (c.Overhealth > 0f ? "  +" + Mathf.RoundToInt(c.Overhealth) : "");
            DrawBlocks(c, phone, k);

            // Ability tiles (PC): alt, skill2, skill with live keycaps.
            var a = Ui.Input.Actions;
            AbilitySlot[] slots = { AbilitySlot.Alt, AbilitySlot.Skill2, AbilitySlot.Skill1 };
            var inputs = new[] { a.Alt, a.Skill2, a.Skill };
            bool blocked = !c.Status.CanAct;
            bool pad = UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Mouse.current == null;
            for (int i = 0; i < 3; i++)
            {
                UiKit.SetActive(_tiles[i].Rect, !phone);
                if (phone) continue;
                var def = u.Hero != null ? u.Hero.Get(slots[i]) : null;
                string cap = pad ? GameActions.PadCap(inputs[i]) : GameActions.Keycap(inputs[i]);
                _tiles[i].Set(u.Cooldown(slots[i]), def != null ? def.Cooldown : 0f, inputs[i].IsPressed(), blocked, cap, 1f, dt);
            }
            UiKit.SetActive(_ultTrack, !phone);
            if (!phone)
            {
                bool full = c.Ult >= CombatRules.UltMax;
                _ultFill.fillAmount = c.Ult / CombatRules.UltMax;
                UiKit.SetActive(_ultDisc, full);
                _ultText.text = full ? "" : UiText.Percent(c.Ult / CombatRules.UltMax);
                _ultCap.text = pad ? GameActions.PadCap(a.Ult) : GameActions.Keycap(a.Ult);
                float breathe = full ? 1f + 0.04f * Mathf.Sin(3f * _t) : 1f;
                _ultTrack.rectTransform.localScale = new Vector3(breathe, breathe, 1f);
            }

            DrawScore(m, c.Team);
            DrawFeed(c.Team, dt);
            DrawMarker(dt);
            DrawArcs(u, dt);
            DrawNumbers(m, dt);

            // Hurt flash and low-health vignette.
            if (_hurtLeft > 0f) _hurtLeft -= dt;
            float hurtLife = _feel != null ? _feel.HurtFlash : FeelDefaults.HurtFlash;
            _hurt.color = new Color(1f, 0.36f, 0.28f, 0.12f * Mathf.Clamp01(_hurtLeft / hurtLife));
            _lowHp.color = new Color(0.45f, 0f, 0f, low && alive ? 0.08f + 0.06f * Mathf.Sin(_t * FeelDefaults.LowHpPulse) : 0f);

            // Alive counter, takedowns, status chips.
            int ours = 0, theirs = 0;
            foreach (var x in m.Units.Units) if (x != null && x.State.Alive) { if (x.State.Team == c.Team) ours++; else theirs++; }
            _alive.text = m.Mode == GameMode.Ffa ? "" : HudFormat.Alive(ours, theirs);
            if (_tdLeft > 0f) _tdLeft -= dt;
            _takedown.color = UiPalette.WithAlpha(_takedown.color, Mathf.Clamp01(_tdLeft / 0.6f));
            _tdCount.text = _streak.MatchTotal > 0 ? T("tk_count", _streak.MatchTotal) : "";
            var sb = new System.Text.StringBuilder();
            for (int i = 1; i < (int)StatusId.Count; i++)
            {
                string key = HudFormat.StatusChipKey((StatusId)i);
                if (key != null && c.Status.Has((StatusId)i)) sb.Append("[").Append(UiText.Upper(T(key))).Append("]  ");
            }
            _chips.text = sb.ToString();

            // Death overlay and hero change.
            UiKit.SetActive(_death, !alive);
            if (!alive)
            {
                _fallen.text = Up("fallen");
                _respawn.text = T("respawn", Mathf.CeilToInt(Mathf.Max(0f, c.RespawnTimer)));
            }
            bool canChange = HudFormat.CanChangeHero(alive, u.Position.x, u.Position.z, c.Team, m.Mode);
            UiKit.SetActive(_hero, canChange);
            if (!canChange) _pickerOpen = false;
            UiKit.SetActive(_pickerBand, _pickerOpen);
            if (_pickerOpen) { _picker.SetSelected(c.HeroKey); _picker.Tick(dt); }

            // Tab scoreboard, refreshed twice a second while held.
            bool board = Ui.Input.ScoreboardHeld;
            UiKit.SetActive(_boardBg, board);
            if (board && (_boardRefresh -= dt) <= 0f)
            {
                _boardRefresh = 0.5f;
                _board.Show(m.Units, m.Mode, c.Team, _board.Rect.sizeDelta.x > 0f ? _board.Rect.sizeDelta.x : 600f);
            }
            if (!board) _boardRefresh = 0f;
        }

        void HideDynamic()
        {
            UiKit.SetActive(_death, false);
            UiKit.SetActive(_boardBg, false);
            UiKit.SetActive(_pickerBand, false);
            UiKit.SetActive(_marker, false);
        }

        void DrawBlocks(Combatant c, bool phone, float k)
        {
            int n = HealthBlocks.Build(c, HealthBlocks.Big, _blockData);
            while (_blocks.Count < n)
            {
                var b = UiKit.Panel(_health, "Block", Color.white, false);
                var sh = b.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.3f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
                _blocks.Add(b);
            }
            var bar = phone ? HudLayout.PhoneBar : HudLayout.PcBar(k);
            var origin = HudLayout.HealthPanel(Safe, phone, k);
            Vector2 at = phone ? new Vector2(origin.x + 48f, origin.y + 42f) : new Vector2(origin.x + 66f * k, origin.y - 20f * k);
            int baseCount = Mathf.Max(1, n - (c.Overhealth > 0f ? Mathf.CeilToInt(c.Overhealth / HealthBlocks.Big) : 0));
            float gap = 3f;
            float bw = Mathf.Max(2f, (bar.x - (baseCount - 1) * gap) / baseCount);
            for (int i = 0; i < _blocks.Count; i++)
            {
                bool on = i < n;
                UiKit.SetActive(_blocks[i], on);
                if (!on) continue;
                var d = _blockData[i];
                UiKit.Place(_blocks[i].rectTransform, at.x + i * (bw + gap), at.y, bw, bar.y);
                Color col;
                switch (d.Kind)
                {
                    case BlockKind.Armour: col = UiPalette.Armour; break;
                    case BlockKind.Shield: col = UiPalette.Shield; break;
                    case BlockKind.Over: col = UiPalette.Over; break;
                    case BlockKind.Empty: col = new Color(1f, 1f, 1f, 0.2f); break;
                    default: col = Color.white; break;
                }
                if (d.Kind != BlockKind.Empty && d.Fill < 1f) col = Color.Lerp(new Color(1f, 1f, 1f, 0.2f), col, d.Fill);
                _blocks[i].color = col;
            }
        }

        void DrawScore(IMatchView m, int team)
        {
            var h = m.Hud(team);
            bool ffa = m.Mode == GameMode.Ffa;
            _labelA.text = UiText.Upper(T(ffa ? "ffa_you" : team == 0 ? "team_tengri" : "team_erlik")) + (ffa ? "" : " (" + UiText.Upper(T("you")) + ")");
            _labelB.text = UiText.Upper(T(ffa ? "ffa_leader" : team == 0 ? "team_erlik" : "team_tengri"));
            bool pct = m.Mode == GameMode.Control || m.Mode == GameMode.Escort;
            _scoreA.text = pct ? UiText.Percent(h.ScoreA / 100f) : Mathf.RoundToInt(h.ScoreA).ToString();
            _scoreB.text = pct ? UiText.Percent(h.ScoreB / 100f) : Mathf.RoundToInt(h.ScoreB).ToString();
            float max = h.BarMax > 0f ? h.BarMax : 100f;
            _barA.fillAmount = Mathf.Clamp01(h.ScoreA / max);
            _barB.fillAmount = Mathf.Clamp01(h.ScoreB / max);
            _timer.text = h.Overtime ? UiText.Upper(T("overtime")) : HudFormat.Timer(h.TimeLeft > 0f ? h.TimeLeft : m.TimeLeft);
            _status.text = string.IsNullOrEmpty(h.StatusKey) ? "" : UiText.Upper(T(h.StatusKey, Mathf.RoundToInt(h.StatusValue)));
            _status.color = h.StatusTeam < 0 ? UiPalette.Gold : UiPalette.Team(h.StatusTeam, team);
        }

        void DrawFeed(int localTeam, float dt)
        {
            _feed.Tick(dt);
            for (int i = 0; i < _feedRows.Count; i++)
            {
                bool on = i < _feed.Rows.Count;
                UiKit.SetActive(_feedBgs[i], on);
                if (!on) continue;
                var r = _feed.Rows[i];
                string vc = ColorUtility.ToHtmlStringRGB(UiPalette.Team(r.VictimTeam, localTeam));
                string kc = ColorUtility.ToHtmlStringRGB(UiPalette.Team(r.KillerTeam, localTeam));
                _feedRows[i].text = "<color=#" + vc + ">" + r.Victim + "</color>  ▸  <color=#" + kc + ">" + r.Killer + "</color>";
                var ol = _feedBgs[i].GetComponent<Outline>();
                if (r.Mine && ol == null) { ol = _feedBgs[i].gameObject.AddComponent<Outline>(); ol.effectColor = UiPalette.Gold; }
                if (ol != null) ol.enabled = r.Mine;
            }
        }

        void DrawMarker(float dt)
        {
            _hit.Tick(dt);
            bool on = _hit.Visible;
            UiKit.SetActive(_marker, on);
            if (!on) return;
            Color col = _hit.Kind == HitKind.Kill ? UiPalette.Red : _hit.Kind == HitKind.Headshot ? UiPalette.Gold : Color.white;
            col.a = _hit.Alpha;
            float r0 = _hit.InnerRadius, r1 = _hit.OuterRadius, len = r1 - r0, mid = (r0 + r1) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + 90f * i) * Mathf.Deg2Rad;
                var rt = _markerArms[i].rectTransform;
                UiKit.PlaceAt(rt, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * mid, new Vector2(len, _hit.Thickness));
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f + 90f * i);
                _markerArms[i].color = col;
            }
            UiKit.SetActive(_killRing, _hit.Kind == HitKind.Kill);
            _killRing.color = UiPalette.WithAlpha(UiPalette.Red, _hit.Alpha);
            float s = _hit.Scale;
            _marker.localScale = new Vector3(s, s, 1f);
        }

        void DrawArcs(IUnit u, float dt)
        {
            _arcState.Tick(dt);
            float radius = 0.16f * Mathf.Min(Vw, Vh);
            var arcs = _arcState.Arcs;
            for (int i = 0; i < _arcs.Count; i++)
            {
                bool on = i < arcs.Count;
                UiKit.SetActive(_arcs[i], on);
                if (!on) continue;
                var a = arcs[i];
                float ang = DamageArcs.ScreenAngle(u.Position.x, u.Position.z, u.Yaw, a.X, a.Z) * Mathf.Rad2Deg;
                float half = DamageArcs.HalfSpanDeg(a.Fraction);
                var img = _arcs[i];
                float size = radius * 2f + DamageArcs.Width(a.Fraction) * 4f;
                UiKit.PlaceAt(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
                img.fillAmount = half * 2f / 360f;
                // Radial fill starts at 12 o'clock clockwise: rotate so the span is centred on the source angle.
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(ang - half));
                img.color = UiPalette.WithAlpha(UiPalette.Red, DamageArcs.AlphaOf(a.Age));
            }
        }

        void DrawNumbers(IMatchView m, float dt)
        {
            _dmgNumbers.Tick(dt);
            var cam = Camera.main;
            var items = _dmgNumbers.Items;
            float kk = UiRoot.RefH / Mathf.Max(1f, Screen.height);
            for (int i = 0; i < _numbers.Count; i++)
            {
                bool on = i < items.Count && cam != null;
                IUnit target = null;
                if (on) { foreach (var x in m.Units.Units) if (x != null && x.Index == items[i].Target) { target = x; break; } }
                Vector3 sp = Vector3.zero;
                if (on && target != null)
                {
                    float rise = 0.5f * items[i].SinceSpawn;
                    sp = cam.WorldToScreenPoint(target.Position + Vector3.up * (2.75f + rise));
                }
                on &= target != null && sp.z > 0f;
                UiKit.SetActive(_numbers[i], on);
                if (!on) continue;
                var n = items[i];
                var t = _numbers[i];
                t.text = Mathf.RoundToInt(n.Amount).ToString();
                bool big = n.Kind == HitKind.Headshot || n.Kind == HitKind.Kill;
                t.fontSize = (int)((big ? FeelDefaults.DamageNumberSizeHead : FeelDefaults.DamageNumberSize) * DamageNumbers.Scale(n.Age));
                var col = n.Kind == HitKind.Kill ? UiPalette.Red : n.Kind == HitKind.Headshot ? UiPalette.Gold : UiPalette.Bone;
                t.color = UiPalette.WithAlpha(col, DamageNumbers.Alpha(n.Age));
                UiKit.Place(t.rectTransform, sp.x * kk - 60f, (Screen.height - sp.y) * kk - 25f, 120f, 50f);
            }
        }
    }
}
