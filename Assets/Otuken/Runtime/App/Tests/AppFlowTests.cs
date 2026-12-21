using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.App.Tests
{
    public class AppFlowTests
    {
        [Test]
        public void Offline_LoadsThenPlays_AndPauseHoldsTheRunner_8_2_19()
        {
            var f = new AppFlow();
            Assert.IsFalse(f.InMatch);
            f.BeginLoading(NetRole.Offline);
            Assert.IsTrue(f.ShouldHold(false), "held while the world builds");
            f.WorldReady();
            Assert.AreEqual(AppPhase.Playing, f.Phase);
            Assert.IsFalse(f.ShouldHold(false));
            Assert.IsTrue(f.ShouldHold(true), "offline pause freezes the match");
        }

        [Test]
        public void Online_PauseNeverHolds_8_2_19()
        {
            var f = new AppFlow();
            f.BeginLoading(NetRole.Client);
            f.WorldReady();
            Assert.AreEqual(AppPhase.Playing, f.Phase, "clients never wait for peers");
            Assert.IsFalse(f.ShouldHold(true));
        }

        [Test]
        public void Host_WaitsForPeers_11_4_2()
        {
            var f = new AppFlow();
            f.BeginLoading(NetRole.Host);
            f.WorldReady();
            Assert.AreEqual(AppPhase.WaitingForPeers, f.Phase);
            Assert.IsTrue(f.ShouldHold(false));
            f.PeersReady();
            Assert.AreEqual(AppPhase.Playing, f.Phase);
            Assert.IsFalse(f.ShouldHold(true), "a host's pause menu does not stop the room");
            f.MatchEnded();
            Assert.IsTrue(f.ReturnToLobbyAfterMatch);
        }

        [Test]
        public void EndScreen_StaysUntilThePlayerLeavesIt()
        {
            var f = new AppFlow();
            f.BeginLoading(NetRole.Offline);
            f.WorldReady();
            Assert.IsFalse(f.ShouldTearDown(ScreenId.Home), "a running match is never torn down by a page change");
            f.MatchEnded();
            Assert.AreEqual(AppPhase.Ended, f.Phase);
            Assert.IsFalse(f.ShouldTearDown(ScreenId.End));
            Assert.IsFalse(f.ShouldTearDown(ScreenId.Match));
            Assert.IsTrue(f.ShouldTearDown(ScreenId.Home));
            Assert.IsTrue(f.ShouldTearDown(ScreenId.Play), "CHANGE HERO goes to the play page");
            Assert.IsFalse(f.ReturnToLobbyAfterMatch);
            f.BackToMenu();
            Assert.IsFalse(f.InMatch);
        }

        [Test]
        public void Client_LosingTheHost_LeavesTheMatch()
        {
            var f = new AppFlow();
            f.BeginLoading(NetRole.Client);
            Assert.IsFalse(f.LostHost(NetRole.Offline), "still loading: the role settles once the match starts");
            f.WorldReady();
            Assert.IsFalse(f.LostHost(NetRole.Client));
            Assert.IsTrue(f.LostHost(NetRole.Offline));
            var off = new AppFlow();
            off.BeginLoading(NetRole.Offline);
            off.WorldReady();
            Assert.IsFalse(off.LostHost(NetRole.Offline));
        }

        [Test]
        public void Stats_SkipPracticeTutorialAndDemo_7_7_1()
        {
            Assert.IsTrue(MatchStats.Counts(new MatchRequest()));
            Assert.IsFalse(MatchStats.Counts(new MatchRequest { Practice = true }));
            Assert.IsFalse(MatchStats.Counts(new MatchRequest { Tutorial = true }));
            Assert.IsFalse(MatchStats.Counts(new MatchRequest { MenuDemo = true }));
            Assert.IsFalse(MatchStats.Counts(null));
        }

        [Test]
        public void Stats_SummaryIsTheLocalUnitsLine()
        {
            var world = new HeadlessWorld("orhun", 1);
            var m = new FakeMatch(new MatchRequest { MapKey = "orhun", Mode = GameMode.Ctf }, world) { Time = 312f };
            var u = m.Add(0, 1, "mergen", world.SpawnPoint(1, 0));
            u.C.Kills = 7; u.C.Deaths = 2; u.C.Assists = 3; u.C.BestStreak = 4; u.C.Dealt = 1500f; u.C.Healed = 20f;
            var s = MatchStats.For(m, u, 1);
            Assert.AreEqual("orhun", s.MapKey);
            Assert.AreEqual(GameMode.Ctf, s.Mode);
            Assert.AreEqual("mergen", s.HeroKey);
            Assert.AreEqual(1, s.Team);
            Assert.AreEqual(1, s.Winner);
            Assert.AreEqual(7, s.Kills);
            Assert.AreEqual(4, s.BestStreak);
            Assert.AreEqual(312f, s.Seconds);
        }
    }

    public class LaunchOptionsTests
    {
        static LaunchOptions Parse(Dictionary<string, string> env, params string[] args) =>
            LaunchOptions.Parse(k => env != null && env.TryGetValue(k, out var v) ? v : null, args);

        [Test]
        public void NothingSet_StartsAtTheMenu()
        {
            var o = Parse(null);
            Assert.IsFalse(o.Autoplay);
            Assert.IsFalse(o.NoBoot);
            Assert.IsNull(o.Difficulty);
        }

        [Test]
        public void EnvironmentNames_AndArguments_13_5_3()
        {
            var env = new Dictionary<string, string> { ["OTUKEN_AUTOPLAY"] = "1", ["OTUKEN_MAP"] = "ergenekon", ["OTUKEN_HERO"] = "umay" };
            var o = Parse(env, "game.exe", "-otuken_hero=kam", "-otuken_quit_after_match", "-otuken_difficulty=hard");
            Assert.IsTrue(o.Autoplay);
            Assert.AreEqual("ergenekon", o.AutoplayMap, "AUTOPLAY=1 plays OTUKEN_MAP");
            Assert.AreEqual("kam", o.Hero, "the argument wins over the variable");
            Assert.IsTrue(o.QuitAfterMatch);
            Assert.AreEqual(Difficulty.Hard, o.Difficulty);
            Assert.AreEqual(Difficulty.Easy, Parse(null, "-otuken_difficulty=0").Difficulty);
            Assert.IsNull(Parse(null, "-otuken_difficulty=9").Difficulty);
            Assert.IsFalse(Parse(new Dictionary<string, string> { ["OTUKEN_AUTOPLAY"] = "0" }).Autoplay);
        }

        [Test]
        public void AutoplayRequest_UsesTheSavedChoices_AndTheMapsMode()
        {
            var saved = new GameSettings { Map = "otuken", Hero = "bozkurt", Difficulty = Difficulty.Easy };
            var o = Parse(null, "-otuken_autoplay=herkes");
            var r = o.AutoplayRequest(saved, m => m == "herkes" ? GameMode.Ffa : GameMode.Control);
            Assert.AreEqual("herkes", r.MapKey);
            Assert.AreEqual(GameMode.Ffa, r.Mode);
            Assert.AreEqual("bozkurt", r.HeroKey);
            Assert.AreEqual(Difficulty.Easy, r.Difficulty);
            Assert.AreEqual(0, r.AllyBots);
            Assert.AreEqual(MatchRules.Ffa.Size - 1, r.FoeBots);

            var team = Parse(null, "-otuken_autoplay").AutoplayRequest(saved, m => GameMode.Control);
            Assert.AreEqual("otuken", team.MapKey, "bare switch: the saved map");
            Assert.AreEqual(MatchRules.TeamSize - 1, team.AllyBots);
            Assert.AreEqual(MatchRules.TeamSize, team.FoeBots);
        }
    }
}
