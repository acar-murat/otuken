using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Otuken.Core;

namespace Otuken.UI.Tests
{
    public class TouchTests
    {
        const float Eps = 1e-3f;

        [Test]
        public void PxPerMm_FromDpi_Clamped_PcPretends68mm_942()
        {
            // 2400×1080 phone at 400 dpi: short side 1080 px = 68.58 mm.
            Assert.AreEqual(1080f / (1080f / 400f * 25.4f), TouchLayout.PxPerMm(2400, 1080, 400, true), Eps);
            Assert.AreEqual(1080f / 68f, TouchLayout.PxPerMm(1920, 1080, 96, false), Eps, "PC testing the phone layout");
            Assert.AreEqual(1080f / 68f, TouchLayout.PxPerMm(2400, 1080, 0, true), Eps, "unknown DPI");
            Assert.AreEqual(1080f / 50f, TouchLayout.PxPerMm(2400, 1080, 2000, true), Eps, "clamped to 50 mm");
            Assert.AreEqual(1080f / 220f, TouchLayout.PxPerMm(2400, 1080, 50, true), Eps, "clamped to 220 mm");
        }

        [Test]
        public void ButtonsMeasureTheirMillimetres_OnTwoDpis_2065()
        {
            foreach (float dpi in new[] { 320f, 560f })
            {
                float pxmm = TouchLayout.PxPerMm(2340, 1080, dpi, true);
                var fire = TouchLayout.Buttons[TouchLayout.IndexOf(TouchLayout.Fire)];
                float diameterMm = TouchLayout.Radius(fire.DiameterMm, pxmm, 1f) * 2f / (dpi / 25.4f);
                Assert.AreEqual(13f, diameterMm, 0.5f);
            }
            Assert.AreEqual(9f, TouchLayout.Buttons[TouchLayout.IndexOf(TouchLayout.Jump)].DiameterMm);
            Assert.AreEqual(10.5f, TouchLayout.Buttons[TouchLayout.IndexOf(TouchLayout.Ult)].DiameterMm);
        }

        [Test]
        public void Centre_FromBottomRightSafeCorner_ClampedInside()
        {
            var safe = new Rect(100, 0, 2000, 1080);   // notch on the left
            float pxmm = 16f;
            var c = TouchLayout.Centre(safe, -21f, -19f, pxmm, 1f, 104f);
            Assert.AreEqual(2100f - 21f * 16f, c.x, Eps);
            Assert.AreEqual(19f * 16f, c.y, Eps, "SPEC y is down from the bottom edge, screen y is up");
            var clamped = TouchLayout.Centre(safe, -1f, -1f, pxmm, 1f, 100f);
            Assert.AreEqual(2000f, clamped.x, Eps); Assert.AreEqual(100f, clamped.y, Eps);
            var mm = TouchLayout.ToMm(safe, c, pxmm, 1f);
            Assert.AreEqual(-21f, mm.x, Eps); Assert.AreEqual(-19f, mm.y, Eps);
        }

        [Test]
        public void Overrides_RoundTrip_AndClampScale_947()
        {
            var map = TouchLayout.ParseOverrides("{\"fire\": [-20.5, -18, 1.2], \"ult\":[-10,-30,9], \"junk\":[1], \"jump\":[\"x\",1]}");
            Assert.AreEqual(2, map.Count);
            Assert.AreEqual(-20.5f, map["fire"].XMm, Eps); Assert.AreEqual(1.2f, map["fire"].Scale, Eps);
            Assert.AreEqual(1.6f, map["ult"].Scale, Eps);
            var back = TouchLayout.ParseOverrides(TouchLayout.WriteOverrides(map));
            Assert.AreEqual(-30f, back["ult"].YMm, Eps);
            Assert.AreEqual(0, TouchLayout.ParseOverrides("not json").Count);
            Assert.AreEqual("", TouchLayout.WriteOverrides(new Dictionary<string, TouchButtonOverride>()));
        }

        static TouchRouter Router()
        {
            var r = new TouchRouter();
            var centres = new Vector2[6];
            var radii = new float[6];
            for (int i = 0; i < 6; i++) { centres[i] = new Vector2(1500 + i * 100, 200); radii[i] = 30f; }
            r.SetLayout(centres, radii, 100f, 10f, 2000f);
            return r;
        }

        [Test]
        public void Router_ButtonsThenStickThenLook_943()
        {
            var r = Router();
            Assert.AreEqual(TouchClaim.Button, r.Begin(1, new Vector2(1500 + 45, 200), false), "within radius + 2 mm");
            Assert.AreEqual(CommandButtons.Fire, r.Held());
            Assert.AreEqual(TouchClaim.MoveStick, r.Begin(2, new Vector2(300, 300), false));
            Assert.AreEqual(TouchClaim.Look, r.Begin(3, new Vector2(300, 600), false), "second finger on the left becomes look");
            Assert.AreEqual(TouchClaim.None, r.Begin(4, new Vector2(1000, 600), false), "one look finger");
            Assert.AreEqual(TouchClaim.Ui, r.Begin(5, new Vector2(1500, 200), true));
            r.End(1);
            Assert.AreEqual(CommandButtons.None, r.Held());
            Assert.AreEqual(CommandButtons.Fire, r.ConsumeTaps(), "a tap is kept until read");
            Assert.AreEqual(CommandButtons.None, r.ConsumeTaps());
        }

        [Test]
        public void Stick_DeadZone12_FollowsPast14Radius_944()
        {
            var r = Router();
            r.Begin(7, new Vector2(300, 300), false);
            r.Move(7, new Vector2(311, 300));
            Assert.AreEqual(Vector2.zero, r.MoveVector(), "inside 12 of 100 px");
            r.Move(7, new Vector2(300, 350));
            Assert.AreEqual(0.5f, r.MoveVector().y, Eps, "up is forward");
            r.Move(7, new Vector2(600, 300));
            Assert.AreEqual(600f - 140f, r.StickOrigin.x, Eps, "origin trails at 1.4 x radius");
            Assert.AreEqual(1f, r.MoveVector().x, Eps);
            r.End(7);
            Assert.IsFalse(r.StickActive);
        }

        [Test]
        public void FireFinger_DragAlsoTurnsTheView_945()
        {
            var r = Router();
            r.Begin(1, new Vector2(1500, 200), false);
            r.Move(1, new Vector2(1520, 210));
            Assert.AreEqual(new Vector2(20, 10), r.ConsumeLook());
            r.Begin(2, new Vector2(1000, 500), false);
            r.Move(2, new Vector2(990, 500));
            Assert.AreEqual(new Vector2(-10, 0), r.ConsumeLook());
        }
    }

    public class CommandTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void EdgesBetweenTicks_AreNeverLost()
        {
            var b = new CommandBuilder();
            b.Frame(CommandButtons.Skill1);
            b.Frame(CommandButtons.None);           // released before the tick
            var c = b.Build(0, 0, CommandButtons.None);
            Assert.IsTrue(c.WasPressed(CommandButtons.Skill1));
            Assert.IsTrue(c.IsHeld(CommandButtons.Skill1), "counts as held for its tick");
            var d = b.Build(0, 0, CommandButtons.None);
            Assert.IsFalse(d.WasPressed(CommandButtons.Skill1));
            Assert.AreEqual(c.Sequence + 1, d.Sequence);
            b.Frame(CommandButtons.Fire);
            b.Frame(CommandButtons.Fire);
            var e = b.Build(0, 0, CommandButtons.Fire);
            Assert.AreEqual(CommandButtons.Fire, e.Pressed, "held fire is one edge");
            Assert.AreEqual(CommandButtons.None, b.Build(0, 0, CommandButtons.Fire).Pressed);
        }

        [Test]
        public void Move_IsCappedAtLengthOne()
        {
            var c = new CommandBuilder().Build(1f, 1f, CommandButtons.None);
            Assert.AreEqual(1f, Mathf.Sqrt(c.MoveX * c.MoveX + c.MoveY * c.MoveY), Eps);
            Assert.AreEqual(0.5f, new CommandBuilder().Build(0.5f, 0f, CommandButtons.None).MoveX, Eps);
        }

        [Test]
        public void Look_UsesSensitivity_Invert_PitchLimit_AndWraps()
        {
            var b = new CommandBuilder { Sensitivity = 2f };
            b.Sync(0f, 0f);
            b.Look(100f, 0f, CommandBuilder.MouseLook);
            Assert.AreEqual(100f * 0.0024f * 2f, b.Yaw, Eps, "mouse right turns clockwise");
            b.Look(0f, 10f, CommandBuilder.MouseLook);
            Assert.Greater(b.Pitch, 0f, "mouse up looks up");
            b.InvertY = true;
            b.Look(0f, 10f, CommandBuilder.MouseLook);
            Assert.AreEqual(0f, b.Pitch, Eps);
            b.Look(0f, -100000f, 1f);
            Assert.AreEqual(WorldConst.PitchLimit, b.Pitch, Eps, "inverted: down looks up, clamped");
            b.Sync(3.1f, 0f);
            b.Look(0.2f, 0f, 1f);
            Assert.Less(b.Yaw, 0f, "wraps to -pi..pi");
            Assert.AreEqual(0.0055f, CommandBuilder.TouchLook, 1e-6f);
        }

        [Test]
        public void ClearEdges_DropsPendingPresses()
        {
            var b = new CommandBuilder();
            b.Press(CommandButtons.Ult);
            b.ClearEdges();
            Assert.AreEqual(CommandButtons.None, b.Build(0, 0, CommandButtons.None).Pressed);
        }
    }

    public class HudTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Keycaps_FollowTheBinding_Fix19411()
        {
            Assert.AreEqual("E", KeyLabels.FromPath("<Keyboard>/e"));
            Assert.AreEqual("F", KeyLabels.FromPath("<Keyboard>/f"));
            Assert.AreEqual("Shift", KeyLabels.FromPath("<Keyboard>/leftShift"));
            Assert.AreEqual("Space", KeyLabels.FromPath("<Keyboard>/space"));
            Assert.AreEqual("RMB", KeyLabels.FromPath("<Mouse>/rightButton"));
            Assert.AreEqual("4", KeyLabels.FromPath("<Keyboard>/digit4"));
            Assert.AreEqual("F5", KeyLabels.FromPath("<Keyboard>/f5"));
            Assert.AreEqual("RB", KeyLabels.FromPath("<Gamepad>/rightShoulder"));
            Assert.AreEqual("", KeyLabels.FromPath(null));
        }

        [Test]
        public void Cooldown_WholeSeconds_TenthsUnder2_835()
        {
            Assert.AreEqual("", HudFormat.Cooldown(0f));
            Assert.AreEqual("1.4", HudFormat.Cooldown(1.35f));
            Assert.AreEqual("6", HudFormat.Cooldown(5.2f));
            Assert.AreEqual("2", HudFormat.Cooldown(2f));
            Assert.AreEqual("1:05", HudFormat.Timer(64.2f));
            Assert.AreEqual("0:00", HudFormat.Timer(-3f));
            Assert.IsTrue(HudFormat.LowHealth(89f, 300f));
            Assert.IsFalse(HudFormat.LowHealth(90f, 300f));
            Assert.AreEqual(0.5f, HudFormat.CooldownFill(3f, 6f), Eps);
        }

        [Test]
        public void HealthBlocks_25Points_HealthArmourShieldThenOver_832()
        {
            var list = new List<HealthBlock>();
            int n = HealthBlocks.Build(health: 140f, maxHealth: 150f, armour: 50f, maxArmour: 50f, shield: 0f, maxShield: 25f, over: 30f, blockSize: 25f, into: list);
            Assert.AreEqual(9 + 2, n, "225 max in 9 blocks plus two overhealth blocks");
            Assert.AreEqual(BlockKind.Health, list[0].Kind);
            Assert.AreEqual(0.6f, list[5].Fill, Eps, "140 of 150: the sixth block is 60% full");
            Assert.AreEqual(BlockKind.Armour, list[6].Kind);
            Assert.AreEqual(BlockKind.Empty, list[8].Kind, "shield is empty");
            Assert.AreEqual(BlockKind.Over, list[9].Kind);
            Assert.AreEqual(0.2f, list[10].Fill, Eps);
        }

        [Test]
        public void HitMarker_Life03_Kill045_RestartsNotStacks_839()
        {
            var m = new HitMarkerState();
            Assert.IsTrue(m.Trigger(HitKind.Body));
            Assert.AreEqual(1.35f, m.Scale, Eps);
            m.Tick(0.29f);
            Assert.IsTrue(m.Visible);
            m.Tick(0.02f);
            Assert.IsFalse(m.Visible, "0.3 s life");
            m.Trigger(HitKind.Kill);
            m.Tick(0.44f);
            Assert.IsTrue(m.Visible, "0.45 s on a kill");
            m.Trigger(HitKind.Headshot);
            Assert.AreEqual(0f, m.Age, "restart");
            Assert.AreEqual(22f, m.OuterRadius); Assert.AreEqual(4f, m.Thickness);
            Assert.IsFalse(m.Trigger(HitKind.OverTime), "damage over time gets no marker");
        }

        [Test]
        public void DamageArcs_Merge2m_Max6_Fade12_8311()
        {
            var a = new DamageArcs();
            a.Add(10f, 0f, 30f, 300f);
            a.Add(11f, 1f, 30f, 300f);
            Assert.AreEqual(1, a.Arcs.Count, "within 2 m merges");
            Assert.AreEqual(0.2f, a.Arcs[0].Fraction, Eps);
            for (int i = 0; i < 8; i++) a.Add(-50f + i * 10f, 40f, 10f, 300f);
            Assert.AreEqual(6, a.Arcs.Count);
            a.Tick(1.21f);
            Assert.AreEqual(0, a.Arcs.Count);
            Assert.AreEqual(0f, DamageArcs.ScreenAngle(0, 0, 0, 0, 5), Eps, "ahead is up");
            Assert.AreEqual(Mathf.PI / 2f, DamageArcs.ScreenAngle(0, 0, 0, 5, 0), Eps, "+X is right when facing +Z");
            Assert.AreEqual(3f, DamageArcs.Width(0f)); Assert.AreEqual(8f, DamageArcs.Width(1f));
            Assert.AreEqual(10f, DamageArcs.HalfSpanDeg(0f)); Assert.AreEqual(18f, DamageArcs.HalfSpanDeg(2f));
        }

        [Test]
        public void KillFeed_Max5_Rows6s_8317()
        {
            var f = new KillFeed();
            for (int i = 0; i < 7; i++) f.Add(new KillFeed.Row { Victim = "v" + i });
            Assert.AreEqual(5, f.Rows.Count);
            Assert.AreEqual("v6", f.Rows[0].Victim, "newest first");
            f.Tick(6f);
            Assert.AreEqual(0, f.Rows.Count);
        }

        [Test]
        public void Takedowns_Within4s_BuildMultiKills_8318()
        {
            var t = new TakedownStreak();
            Assert.IsNull(t.Add(10f));
            Assert.AreEqual("tk_multi_1", t.Add(13f));
            Assert.AreEqual("tk_multi_2", t.Add(16.9f));
            Assert.IsNull(t.Add(30f), "chain broken");
            Assert.AreEqual(4, t.MatchTotal);
            Assert.AreEqual("tk_multi_5", TakedownStreak.MultiKey(9));
        }

        [Test]
        public void Haptics_Kill45_Head18_BodyNone_Throttle80()
        {
            var g = new HapticsGate();
            Assert.AreEqual(0f, g.Request(HitKind.Body, 0f, out _));
            Assert.AreEqual(0.045f, g.Request(HitKind.Kill, 1f, out float s), Eps);
            Assert.AreEqual(0.8f, s, Eps);
            Assert.AreEqual(0f, g.Request(HitKind.Headshot, 1.05f, out _), "inside 80 ms");
            Assert.AreEqual(0.018f, g.Request(HitKind.Headshot, 1.09f, out s), Eps);
            Assert.AreEqual(0.4f, s, Eps);
        }

        [Test]
        public void DamageNumbers_MergeUntil1sGap_Max12_8310()
        {
            var d = new DamageNumbers();
            d.Add(3, 20f, HitKind.Body);
            d.Tick(0.9f);
            d.Add(3, 20f, HitKind.Headshot);
            Assert.AreEqual(1, d.Items.Count);
            Assert.AreEqual(40f, d.Items[0].Amount);
            Assert.AreEqual(HitKind.Headshot, d.Items[0].Kind);
            d.Tick(1.0f);
            d.Add(3, 5f, HitKind.Body);
            Assert.AreEqual(2, d.Items.Count, "after a 1 s gap a new number starts");
            for (int i = 0; i < 20; i++) d.Add(10 + i, 1f, HitKind.Body);
            Assert.AreEqual(12, d.Items.Count);
            Assert.AreEqual(1.45f, DamageNumbers.Scale(0f), Eps);
            Assert.AreEqual(1f, DamageNumbers.Alpha(0.5f), Eps);
        }

        [Test]
        public void PhoneHealthPanel_IsTopLeft_PcBottomLeft_Fix1949()
        {
            var safe = new Rect(40, 0, 1480, 720);
            var phone = HudLayout.HealthPanel(safe, true, 1f);
            Assert.AreEqual(52f, phone.x); Assert.AreEqual(164f, phone.y, "under the top buttons");
            Assert.Less(phone.y, 360f);
            var pc = HudLayout.HealthPanel(safe, false, 1f);
            Assert.Greater(pc.y, 600f);
            Assert.Greater(HudLayout.StatusChips(safe, true, 1f).y, phone.y, "chips under the phone health panel");
        }

        [Test]
        public void PcTiles_RightAligned_AltSkill2Skill()
        {
            var safe = new Rect(0, 0, 1280, 720);
            var skill = HudLayout.PcTile(safe, 2, 1f);
            Assert.AreEqual(1280f - 24f - 60f, skill.x, Eps);
            Assert.AreEqual(skill.x - 72f, HudLayout.PcTile(safe, 1, 1f).x, Eps);
            Assert.AreEqual(720f - 26f - 44f, HudLayout.PcUltCentre(safe, 1f).y, Eps);
        }

        [Test]
        public void SafeArea_ToCanvas_FlipsY()
        {
            var r = HudLayout.SafeToCanvas(new Rect(100, 50, 2200, 1030), 2400, 1080);
            Assert.AreEqual(100f * 720f / 1080f, r.x, Eps);
            Assert.AreEqual(0f, r.y, Eps, "safe top touches the screen top");
            Assert.AreEqual(1030f * 720f / 1080f, r.height, Eps);
        }

        [Test]
        public void TwelveHeroes_FitPhoneAndPc()
        {
            var phone = HeroGridLayout.Fit(12, 520f, 150f, 8f, 64f * 1.3f);
            Assert.AreEqual(6, phone.Columns); Assert.AreEqual(2, phone.Rows, "two rows of 6 on a phone strip");
            Assert.LessOrEqual(phone.Rows * phone.Cell + (phone.Rows - 1) * 8f, 150f + 0.01f);
            Assert.GreaterOrEqual(phone.Cell, 48f);
            var pc = HeroGridLayout.Fit(12, 520f, 300f, 8f, 64f);
            Assert.AreEqual(64f, pc.Cell, Eps);
            Assert.LessOrEqual(pc.Columns * pc.Cell + (pc.Columns - 1) * 8f, 520f + 0.01f);
            var strip = HeroGridLayout.Fit(12, 300f, 600f, 8f, 110f);
            Assert.LessOrEqual(strip.Rows * strip.Cell + (strip.Rows - 1) * 8f, 600f + 0.01f);
        }

        [Test]
        public void CanChangeHero_DeadOrWithin10mOfSpawn_8220()
        {
            Assert.IsTrue(HudFormat.CanChangeHero(false, 0f, 0f, 0, GameMode.Control));
            Assert.IsTrue(HudFormat.CanChangeHero(true, -45f, 3f, 0, GameMode.Control));
            Assert.IsFalse(HudFormat.CanChangeHero(true, -30f, 0f, 0, GameMode.Control));
            Assert.IsTrue(HudFormat.CanChangeHero(true, 48f, 0f, 1, GameMode.Ctf));
            Assert.IsFalse(HudFormat.CanChangeHero(true, -50f, 0f, 0, GameMode.Ffa));
            int chips = 0;
            for (int i = 1; i < (int)StatusId.Count; i++) if (HudFormat.StatusChipKey((StatusId)i) != null && (StatusId)i != StatusId.Lament2) chips++;
            Assert.AreEqual(18, chips, "18 chip kinds");
        }

        [Test]
        public void Scoreboard_SortsTeamThenKills_Caps()
        {
            var rows = new List<ScoreRow>
            {
                new ScoreRow { Name = "a", Team = 1, Kills = 9 }, new ScoreRow { Name = "b", Team = 0, Kills = 2 },
                new ScoreRow { Name = "c", Team = 0, Kills = 5 },
            };
            ScoreboardLogic.Sort(rows, GameMode.Control);
            Assert.AreEqual("c", rows[0].Name); Assert.AreEqual("b", rows[1].Name); Assert.AreEqual("a", rows[2].Name);
            var ffa = new List<ScoreRow>();
            for (int i = 0; i < 10; i++) ffa.Add(new ScoreRow { Team = i, Kills = i });
            ScoreboardLogic.Sort(ffa, GameMode.Ffa);
            Assert.AreEqual(8, ffa.Count); Assert.AreEqual(9, ffa[0].Kills);
            Assert.AreEqual("victory", ScoreboardLogic.ResultKey(1, 1));
            Assert.AreEqual("defeat", ScoreboardLogic.ResultKey(0, 1));
            Assert.AreEqual("draw", ScoreboardLogic.ResultKey(-1, 1));
        }
    }

    public class FlowTests
    {
        [Test]
        public void ChangeHeroFromEnd_OpensPlayWithHeroRowFocused_Fix1948()
        {
            var f = new UiFlow();
            f.Show(ScreenId.End);
            f.ChangeHeroFromEnd();
            Assert.AreEqual(ScreenId.Play, f.Page);
            Assert.AreNotEqual(ScreenId.Home, f.Page);
            Assert.IsTrue(f.FocusHeroRow);
            f.Show(ScreenId.Play);
            Assert.IsFalse(f.FocusHeroRow, "a normal visit does not focus");
        }

        [Test]
        public void Back_ClosesPanel_ThenSubPageToHome_ThenPauseInMatch_8228()
        {
            var f = new UiFlow();
            f.Show(ScreenId.Heroes);
            f.Show(ScreenId.Settings);
            Assert.AreEqual(ScreenId.Settings, f.Visible);
            Assert.IsTrue(f.Back()); Assert.AreEqual(ScreenId.Heroes, f.Visible);
            Assert.IsTrue(f.Back()); Assert.AreEqual(ScreenId.Home, f.Page);
            Assert.IsFalse(f.Back(), "home with nothing open");
            f.Show(ScreenId.Match);
            Assert.IsTrue(f.Back()); Assert.IsTrue(f.Paused);
            f.Show(ScreenId.Settings);
            Assert.AreEqual(2, f.PanelCount, "settings over pause");
            f.Back();
            Assert.IsTrue(f.Paused);
            f.Back();
            Assert.IsFalse(f.Paused);
        }

        [Test]
        public void Pause_FreezesOnlyOfflineSimulation_8219()
        {
            Assert.IsTrue(UiFlow.PauseFreezesSimulation(online: false));
            Assert.IsFalse(UiFlow.PauseFreezesSimulation(online: true));
        }
    }

    public class TextAndSettingsRowTests
    {
        [Test]
        public void Text_FallsBackToKey_PercentAndTurkishUpper()
        {
            Assert.AreEqual("paused", UiText.T("paused"));
            Assert.AreEqual("respawn 5", UiText.Fallback("respawn", new object[] { 5 }));
            Assert.AreEqual("%42", UiText.PercentFor(0.42f, "tr"));
            Assert.AreEqual("42%", UiText.PercentFor(0.42f, "en"));
            Assert.AreEqual("İLTERİŞ", UiText.UpperFor("ilteriş", "tr"));
            Assert.AreEqual("ILTERIŞ", UiText.UpperFor("ilteriş", "en"));
        }

        [Test]
        public void SettingsRows_CoverEveryTab_AndChoicesRoundTrip()
        {
            var rows = new List<SettingsRow>();
            for (int t = 0; t < 6; t++)
            {
                SettingsRows.For((SettingsTab)t, false, rows);
                Assert.Greater(rows.Count, 0, ((SettingsTab)t).ToString());
            }
            foreach (var r in SettingsRows.All)
            {
                if (r.Kind != RowKind.Choice) continue;
                for (int i = 0; i < r.Options.Length; i++)
                {
                    var s = new GameSettings();
                    bool picked = r.Pick(s, i);
                    if (i == r.ReadOnlyOption) { Assert.IsFalse(picked, r.LabelKey); continue; }
                    Assert.IsTrue(picked);
                    Assert.AreEqual(i, r.Get(s), r.LabelKey);
                }
            }
        }

        [Test]
        public void SettingsSteppers_StayInRange()
        {
            var s = new GameSettings();
            foreach (var r in SettingsRows.All)
            {
                if (r.Kind != RowKind.Stepper) continue;
                for (int i = 0; i < 40; i++) r.Step(s, 1);
                for (int i = 0; i < 80; i++) r.Step(s, -1);
                Assert.IsNotEmpty(r.Value(s), r.LabelKey);
            }
            Assert.AreEqual(0.5f, s.RenderScale, 1e-4f); Assert.AreEqual(0.4f, s.Sensitivity, 1e-4f);
            Assert.AreEqual(0.7f, s.HudScale, 1e-4f); Assert.AreEqual(0f, s.Volume, 1e-4f);
            Assert.AreEqual(0.5f, s.MicSensitivity, 1e-4f); Assert.AreEqual(0.25f, s.GyroSensitivity, 1e-4f);
            Assert.AreEqual(0, s.WindowMode, "picking a window size makes the game windowed");
            Assert.AreEqual(0.85f, SettingsRows.StepValue(0.8f, 1, 0.05f, 0.5f, 1f), 1e-4f);
        }

        [Test]
        public void PhoneAndPcRows_Differ()
        {
            var pc = new List<SettingsRow>();
            var phone = new List<SettingsRow>();
            SettingsRows.For(SettingsTab.Graphics, false, pc);
            SettingsRows.For(SettingsTab.Graphics, true, phone);
            Assert.IsTrue(pc.Exists(r => r.LabelKey == "set_window"));
            Assert.IsFalse(phone.Exists(r => r.LabelKey == "set_window"));
            Assert.IsTrue(phone.Exists(r => r.Kind == RowKind.Note));
            SettingsRows.For(SettingsTab.Controls, true, phone);
            Assert.IsTrue(phone.Exists(r => r.LabelKey == "lay_edit"));
        }
    }
}
