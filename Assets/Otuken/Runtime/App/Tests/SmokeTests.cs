using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Otuken.AI;
using Otuken.Core;
using Otuken.Gameplay;
using Otuken.Net;
using Otuken.Online;
using Otuken.Settings;

namespace Otuken.App.Tests
{
    /// <summary>
    /// PlayMode-free smoke tests of the composition root: the registry composed the way AppRoot does it, with fakes
    /// only where a module is a scene object (UI, Net transport, models), then bots playing a real map.
    /// </summary>
    public class SmokeTests
    {
        const float Dt = WorldConst.SimulationDt;
        const int Ticks = 600;
        string _dir;

        [SetUp]
        public void SetUp()
        {
            Services.Clear();
            _dir = Path.Combine(Path.GetTempPath(), "otuken-app-smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            Services.Clear();
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        /// <summary>Everything App registers at boot, engine-free implementations wherever a module has one.</summary>
        MatchEventHub ComposeBoot(INetBridge net = null)
        {
            var hub = AppServices.RegisterEvents();
            AppServices.RegisterBots(new BotController());
            Services.Register<ISettingsService>(new SettingsService(_dir, false, null, seed: 7));
            Services.Register<IModelLibrary>(new NoModels());
            Services.Register<IUiBridge>(new FakeUi());
            Services.Register<IInputSource>(new FakeInput());
            AppServices.RegisterNet(net ?? new OfflineNetBridge(), new FakeLobby(), null);
            var account = new AccountService(null, null, new MemorySecretStore(), () => 0);
            AppServices.RegisterOnline(account, new LocalStatsStore(new MemoryTextStore(), account));
            return hub;
        }

        [Test]
        public void Boot_RegistersOneImplementationPerContract()
        {
            Assert.IsNotEmpty(AppServices.MissingAtBoot(), "nothing is registered before boot");
            ComposeBoot();
            CollectionAssert.IsEmpty(AppServices.MissingAtBoot());
            Assert.AreEqual(NetRole.Offline, Services.Get<INetBridge>().Role);
            Assert.IsFalse(Services.Get<IAccountService>().Configured, "no backend config: offline, no requests");

            var world = new HeadlessWorld("otuken", 3);
            AppServices.RegisterWorld(world, world);
            Assert.AreSame(world, Services.Get<IWorldQuery>());
            Assert.AreSame(world, Services.Get<IWorldFx>());
            var inMatch = AppServices.MissingInMatch();
            CollectionAssert.AreEquivalent(new[] { "IMatchView", "IUnitQuery", "IReplicaSource", "IReplicaTarget" }, inMatch,
                "only Gameplay's per-match contracts are left (MatchRunner registers them)");
            AppServices.UnregisterWorld(world, world);
            Assert.IsFalse(Services.TryGet<IWorldQuery>(out _));
        }

        /// <summary>Audio, Vfx and Loc install themselves through the App hooks and bind to the hub and settings.</summary>
        [Test, Category("Engine")]
        public void OptionalModules_InstallAudioVfxAndLoc()
        {
            ComposeBoot();
            var root = new GameObject("Modules");
            try
            {
                var report = OptionalModules.Install(root.transform);
                Assert.IsTrue(report.Loc && report.Audio && report.Vfx, report.ToString());
                Assert.IsTrue(Services.TryGet<ILocalizer>(out var loc));
                Assert.AreEqual(Services.Get<ISettingsService>().Current.Language, loc.Language);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void OptionalModules_Report_NamesWhatIsMissing()
        {
            var r = new OptionalModules.Report { Loc = true };
            Assert.AreEqual("audio missing, vfx missing, loc on", r.ToString());
        }

        /// <summary>
        /// 10 bots (5 v 5) think and move on the real Ötüken map for 600 ticks (10 s) through the registered
        /// IBotController, headless. The full MatchSim needs the engine (units are CharacterController bodies), so this
        /// drives fake bodies with the brains' commands; <see cref="MatchSim_TenBots_600Ticks_InTheEditor"/> runs the
        /// real simulation inside Unity.
        /// </summary>
        [Test]
        public void TenBots_600Ticks_Headless_OnARealMap()
        {
            var hub = ComposeBoot();
            var world = new HeadlessWorld("otuken", 11);
            AppServices.RegisterWorld(world, world);
            var match = new FakeMatch(new MatchRequest { MapKey = "otuken", Mode = GameMode.Control, Seed = 11 }, world);
            string[] heroes = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik", "bozkurt", "ulgen" };
            for (int i = 0; i < 10; i++)
            {
                int team = i < 5 ? 0 : 1;
                match.Add(i, team, heroes[i], world.SpawnPoint(team, i % 5));
            }
            var bots = Services.Get<IBotController>();
            foreach (var u in match.Bodies) bots.Attach(u, BotProfile.For(Difficulty.Normal, Difficulty.Normal));
            var start = new List<Vector3>();
            foreach (var u in match.Bodies) start.Add(u.Pos);
            int started = 0;
            hub.MatchStarted += _ => started++;
            hub.RaiseMatchStarted(match);

            for (int tick = 1; tick <= Ticks; tick++)
            {
                match.Time += Dt;
                bots.Tick(tick, Dt, match);
                foreach (var u in match.Bodies)
                {
                    Assert.IsTrue(bots.TryGetCommand(u, out var cmd), "bot " + u.Index + " has a command at tick " + tick);
                    Assert.IsFalse(float.IsNaN(cmd.MoveX) || float.IsNaN(cmd.MoveY) || float.IsNaN(cmd.Yaw), "finite command");
                    Move(u, cmd, world);
                }
            }

            Assert.AreEqual(1, started);
            int moved = 0;
            for (int i = 0; i < match.Bodies.Count; i++)
            {
                var p = match.Bodies[i].Pos;
                Assert.LessOrEqual(Mathf.Abs(p.x), WorldConst.FieldHalfX, "inside the field");
                Assert.LessOrEqual(Mathf.Abs(p.z), WorldConst.FieldHalfZ, "inside the field");
                if ((p - start[i]).magnitude > 3f) moved++;
            }
            Assert.GreaterOrEqual(moved, 8, "the bots leave their camps");

            var local = match.Bodies[0];
            local.C.Kills = 2;
            Services.Get<IStatsStore>().Record(MatchStats.For(match, local, 0));
            Assert.AreEqual(1, Services.Get<IStatsStore>().Matches);
            Assert.AreEqual(1, Services.Get<IStatsStore>().Wins);
        }

        /// <summary>Kinematic stand-in for the CharacterController: ground speed 5.5 m/s along the view-relative stick.</summary>
        static void Move(FakeUnit u, PlayerCommand cmd, IWorldQuery world)
        {
            u.YawRad = cmd.Yaw;
            u.PitchRad = cmd.Pitch;
            float sin = Mathf.Sin(cmd.Yaw), cos = Mathf.Cos(cmd.Yaw);
            var stick = new Vector2(cmd.MoveX, cmd.MoveY);
            if (stick.sqrMagnitude > 1f) stick.Normalize();
            var dir = new Vector3(cos * stick.x + sin * stick.y, 0f, -sin * stick.x + cos * stick.y);
            u.Vel = dir * 5.5f;
            var p = world.ClampToField(u.Pos + u.Vel * Dt, u.Radius);
            p.y = world.GroundHeight(p.x, p.z);
            u.Pos = p;
            u.C.X = p.x; u.C.Y = p.y; u.C.Z = p.z; u.C.Yaw = u.YawRad;
        }

        /// <summary>
        /// The real MatchSim: 10 bot seats on Ötüken for 600 ticks with every service App registers, a newcomer taking a
        /// bot seat half way (join in progress) and the snapshot captures Net reads. Needs the engine (GameObjects,
        /// CharacterController), so it runs in the Unity Test Runner, not in plain .NET.
        /// </summary>
        [Test, Category("Engine")]
        public void MatchSim_TenBots_600Ticks_InTheEditor()
        {
            var net = new ScriptedNet { Role = NetRole.Host };
            ComposeBoot(net);
            var world = new HeadlessWorld("otuken", 42);
            AppServices.RegisterWorld(world, world);
            var roster = new List<SeatInfo>();
            string[] heroes = { "alp", "asena", "mergen", "umay", "tepegoz" };
            for (int i = 0; i < 10; i++)
                roster.Add(new SeatInfo { Seat = i, Team = i < 5 ? 0 : 1, HeroKey = heroes[i % 5], Name = "Bot " + i, BotDifficulty = Difficulty.Normal });
            net.Seats.AddRange(roster);
            net.Seats[3] = new SeatInfo { Seat = 3, Team = 0, HeroKey = heroes[3], Name = "Kaya", IsHuman = true, ClientId = 2 };

            var root = new GameObject("App smoke");
            MatchSim sim = null;
            try
            {
                sim = new MatchSim(new MatchRequest { MapKey = "otuken", Mode = GameMode.Control, Seed = 42 }, roster, NetRole.Host, root.transform);
                Services.Register<IMatchView>(sim);
                Services.Register<IUnitQuery>(sim);
                Services.Register<IReplicaSource>(sim);
                Services.Register<IReplicaTarget>(sim);
                CollectionAssert.IsEmpty(AppServices.MissingInMatch());
                var shots = new List<ProjectileSnapshot>();
                var summons = new List<SummonSnapshot>();
                for (int tick = 1; tick <= Ticks; tick++)
                {
                    sim.Step(Dt);
                    if (tick == Ticks / 2) net.Join(3);
                    if (tick % NetConst.TicksPerSnapshot == 0)
                    {
                        sim.CaptureProjectiles(shots);
                        sim.CaptureSummons(summons);
                        sim.CaptureObjective();
                        for (int s = 0; s < sim.SeatCount; s++) sim.CaptureUnit(s);
                    }
                }
                Assert.AreEqual(Ticks * Dt, sim.Time, 1e-3f);
                Assert.AreEqual(10, sim.AllUnits.Count);
                foreach (var u in sim.AllUnits)
                {
                    var p = u.Position;
                    Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), "finite position");
                    Assert.LessOrEqual(Mathf.Abs(p.x), WorldConst.FieldHalfX + 0.01f);
                    Assert.LessOrEqual(Mathf.Abs(p.z), WorldConst.FieldHalfZ + 0.01f);
                }
                var joined = sim.AllUnits[3];
                Assert.IsTrue(joined.IsHuman, "the newcomer took the bot seat");
                Assert.IsFalse(joined.IsBot);
                Assert.AreEqual("Kaya", joined.DisplayName);
                Assert.AreEqual(1f, joined.State.DamageMul);
            }
            finally
            {
                sim?.Dispose();
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

    }
}
