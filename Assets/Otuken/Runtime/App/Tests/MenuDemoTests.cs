using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Otuken.Core;
using Otuken.World;

namespace Otuken.App.Tests
{
    public class MenuDemoTests
    {
        static GameMode ModeOf(string key) => MapCatalog.Get(key).Mode;

        [Test]
        public void Request_IsA2v2BotDemo_RotatingTeamMaps_7_1_3()
        {
            var r = MenuDemoConfig.Request(0, 10, ModeOf);
            Assert.IsTrue(r.MenuDemo);
            Assert.AreEqual("otuken", r.MapKey);
            Assert.AreEqual(GameMode.Control, r.Mode);
            Assert.AreEqual(Difficulty.Normal, r.Difficulty);
            Assert.AreEqual(1, r.Seed & 1, "seed is never 0");
            Assert.IsFalse(MatchStats.Counts(r), "the demo never counts for stats");
            var seen = new HashSet<string>();
            for (int i = 0; i < MenuDemoConfig.Maps.Length; i++)
            {
                var q = MenuDemoConfig.Request(i, 3, ModeOf);
                seen.Add(q.MapKey);
                Assert.AreNotEqual(GameMode.Ffa, q.Mode);
                Assert.AreEqual(ModeOf(q.MapKey), q.Mode);
            }
            Assert.AreEqual(MenuDemoConfig.Maps.Length, seen.Count);
            Assert.AreEqual("otuken", MenuDemoConfig.Request(MenuDemoConfig.Maps.Length, 3, ModeOf).MapKey, "wraps round");
            Assert.AreEqual(2, MenuDemoConfig.TickDivider, "30 Hz sim, bots think at 10 Hz");
        }

        [Test]
        public void RunsOnMenuPagesOnly_AndNeverInAMatch()
        {
            Assert.IsTrue(MenuDemoConfig.ShouldRun(ScreenId.Home, false));
            Assert.IsTrue(MenuDemoConfig.ShouldRun(ScreenId.Play, false));
            Assert.IsTrue(MenuDemoConfig.ShouldRun(ScreenId.Stats, false));
            Assert.IsFalse(MenuDemoConfig.ShouldRun(ScreenId.Heroes, false), "the hero preview owns the stage");
            Assert.IsFalse(MenuDemoConfig.ShouldRun(ScreenId.Home, true), "a real match is loading or running");
            Assert.IsFalse(MenuDemoConfig.ShouldRun(ScreenId.Match, false));
            Assert.IsFalse(MenuDemoConfig.ShouldRun(ScreenId.End, false));
            Assert.IsFalse(MenuDemoConfig.ShouldRun(ScreenId.Boot, false));
        }

        static List<DemoSubject> Bots(params bool[] alive)
        {
            var l = new List<DemoSubject>();
            for (int i = 0; i < alive.Length; i++)
                l.Add(new DemoSubject { Position = new Vector3(-20f + 10f * i, 0f, 5f), Yaw = 0f, Alive = alive[i] });
            return l;
        }

        [Test]
        public void Camera_StartsOnTheOrbit_AboveTheGround()
        {
            var cam = new DemoCamera(5);
            cam.Step(0.016f, Bots(true, true), (x, z) => 0f);
            Assert.AreEqual(DemoShot.Orbit, cam.Shot);
            var flat = new Vector2(cam.Position.x, cam.Position.z);
            Assert.AreEqual(DemoCamera.OrbitRadius, flat.magnitude, 1e-3f, "first frame is placed, not eased");
            Assert.AreEqual(DemoCamera.OrbitHeight, cam.Position.y, 1e-4f);
            var high = new DemoCamera(5);
            high.Step(0.016f, Bots(true), (x, z) => 30f);
            Assert.GreaterOrEqual(high.Position.y, 30f + DemoCamera.GroundClearance - 1e-4f, "never under a hill");
        }

        [Test]
        public void Camera_OrbitIsSlow()
        {
            var cam = new DemoCamera(1);
            var bots = Bots(true);
            cam.Step(0.02f, bots);
            var a = cam.Position;
            for (int i = 0; i < 50; i++) cam.Step(0.02f, bots);       // one second
            Assert.Less((cam.Position - a).magnitude, DemoCamera.OrbitRadius * DemoCamera.OrbitSpeed * 1.2f);
        }

        [Test]
        public void Camera_FollowsALivingBot_AfterAShot_ThenGoesWide()
        {
            var cam = new DemoCamera(9);
            var bots = Bots(false, true, false);
            float t = 0f;
            while (t < DemoCamera.ShotSeconds + 0.05f) { cam.Step(0.05f, bots); t += 0.05f; }
            Assert.AreEqual(DemoShot.Follow, cam.Shot);
            Assert.AreEqual(1, cam.Target, "only bot 1 is alive");
            for (int i = 0; i < 200; i++) cam.Step(0.05f, bots);          // let the ease settle (10 s)
            var target = bots[1].Position;
            Assert.Less(cam.Position.z, target.z, "behind the bot (it faces +Z)");
            Assert.AreEqual(DemoCamera.FollowBack, target.z - cam.Position.z, 0.2f);
            Assert.AreEqual(DemoCamera.FollowUp, cam.Position.y, 0.2f);

            bots[1] = new DemoSubject { Position = target, Alive = false };
            cam.Step(0.05f, bots);
            Assert.AreEqual(DemoShot.Orbit, cam.Shot, "the followed bot died and nobody is left: wide shot");
        }

        [Test]
        public void Camera_CopesWithNoBodies()
        {
            var cam = new DemoCamera(2);
            for (int i = 0; i < 400; i++) cam.Step(0.05f, i % 2 == 0 ? null : new List<DemoSubject>());
            Assert.AreEqual(DemoShot.Orbit, cam.Shot);
            Assert.IsFalse(float.IsNaN(cam.Position.x) || float.IsNaN(cam.LookAt.y));
        }
    }
}
