using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Otuken.Core;
using Otuken.Gameplay;

namespace Otuken.Tests
{
    /// <summary>Engine-free Gameplay logic: input buffer, camera feel, sweeps, kits and the mode state machines.</summary>
    public class GameplayLogicTests
    {
        const float Dt = WorldConst.SimulationDt;

        static PlayerCommand Press(CommandButtons b) => new PlayerCommand { Pressed = b, Held = b };

        // ---- input buffer and coyote time (SPEC 4.6) -------------------------------------------------------------

        [Test]
        public void Coyote_AllowsAJumpUpTo0_1sAfterLeavingTheFloor()
        {
            var b = new InputBuffer();
            b.SetGrounded(true, 1f);
            Assert.IsTrue(b.MayJump(false, 1.1f - 1e-4f));
            Assert.IsFalse(b.MayJump(false, 1.11f));
        }

        [Test]
        public void Coyote_IsUsedUpByTheJump()
        {
            var b = new InputBuffer();
            b.SetGrounded(true, 1f);
            b.Record(Press(CommandButtons.Jump), 1.02f);
            Assert.IsTrue(b.JumpWanted(1.02f) && b.MayJump(false, 1.02f));
            b.ConsumeJump();
            b.Record(Press(CommandButtons.Jump), 1.05f);
            Assert.IsFalse(b.MayJump(false, 1.05f), "no second jump from the same window");
        }

        [Test]
        public void Buffer_KeepsAPressFor0_12s()
        {
            var b = new InputBuffer();
            b.Record(Press(CommandButtons.Skill1), 2f);
            Assert.IsTrue(b.Pending(2.12f - 1e-4f, out var s));
            Assert.AreEqual(AbilitySlot.Skill1, s);
            Assert.IsFalse(b.Pending(2.13f, out _));
        }

        [Test]
        public void Buffer_NewestPressWins()
        {
            var b = new InputBuffer();
            b.Record(Press(CommandButtons.Skill1), 2f);
            b.Record(Press(CommandButtons.Alt), 2.05f);
            Assert.IsTrue(b.Pending(2.06f, out var s));
            Assert.AreEqual(AbilitySlot.Alt, s);
            b.ConsumeSlot();
            Assert.IsFalse(b.Pending(2.06f, out _));
        }

        // ---- camera feel (local, cosmetic) -----------------------------------------------------------------------

        [Test]
        public void Feel_ShakeIsTraumaSquared_AndDecaysAt1_2PerSecond()
        {
            var f = new CameraFeel();
            f.AddTrauma(0.5f);
            Assert.AreEqual(0.25f, f.ShakeAmount, 1e-5f);
            f.Step(0.25f);
            Assert.AreEqual(0.2f, f.Trauma, 1e-5f);
            f.AddTrauma(5f);
            Assert.AreEqual(1f, f.Trauma, 1e-5f);
        }

        [Test]
        public void Feel_FovKickNeverPassesBasePlus8_AndReturnsIn0_2s()
        {
            var f = new CameraFeel();
            f.KickFov(FeelDefaults.FovKickUlt);
            f.KickFov(20f);
            Assert.LessOrEqual(f.Fov(FeelDefaults.FovBase), FeelDefaults.FovBase + FeelDefaults.FovKickMax + 1e-4f);
            f.Step(0.2f);
            Assert.AreEqual(FeelDefaults.FovBase, f.Fov(FeelDefaults.FovBase), 1e-4f);
        }

        [Test]
        public void Feel_ViewKickDecaysAt8PerSecond()
        {
            var f = new CameraFeel();
            f.Shot();
            Assert.AreEqual(0.06f, f.KickBack, 1e-5f);
            Assert.AreEqual(0.1f, f.KickPitch, 1e-5f);
            f.Step(0.0625f);
            Assert.AreEqual(0.5f, f.Kick, 1e-5f);
        }

        // ---- projectile sweep (SPEC 3.1.4 fix) ---------------------------------------------------------------------

        [Test]
        public void Sweep_UsesTheProjectileRadius()
        {
            var feet = new Vector3(0f, 0f, 5f);
            var p0 = new Vector3(0.6f, 1f, 0f);
            var p1 = new Vector3(0.6f, 1f, 10f);
            Assert.IsFalse(SimMath.SweepCapsule(p0, p1, 0.1f, feet, 0.444f, 2f, out _), "ray alone misses");
            Assert.IsTrue(SimMath.SweepCapsule(p0, p1, 0.2f, feet, 0.444f, 2f, out float t), "sphere of 0.2 touches");
            Assert.That(t, Is.InRange(0.4f, 0.55f));
        }

        // ---- health kits (SPEC 3.11) -------------------------------------------------------------------------------

        static Combatant Unit(int index, int team, float x, float health)
        {
            var c = new Combatant { Index = index, Team = team, X = x, MaxHealth = 200f, Health = health };
            return c;
        }

        [Test]
        public void Kits_FirstHurtUnitInOrderTakesIt_NoHealUnitsDoNot()
        {
            var kits = new KitField(new[] { 0f }, new[] { 0f }, new[] { false });
            var a = Unit(0, 0, 0.5f, 100f);
            var b = Unit(1, 1, 0.2f, 100f);
            a.Status.Give(StatusId.NoHeal, 1f);
            var picks = new List<int>();
            kits.Step(Dt, new List<Combatant> { a, b }, picks);
            CollectionAssert.AreEqual(new[] { 0, 1 }, picks);
            Assert.AreEqual(100f, a.Health, 1e-4f);
            Assert.AreEqual(175f, b.Health, 1e-4f);
            Assert.IsFalse(kits.Ready(0));
            kits.Step(MatchRules.HealthKits.SmallRespawn, new List<Combatant>());
            Assert.IsTrue(kits.Ready(0));
        }

        [Test]
        public void Kits_UnitAtFullTotalIgnoresThem()
        {
            var kits = new KitField(new[] { 0f }, new[] { 0f }, new[] { true });
            var a = Unit(0, 0, 0f, 199.5f);
            kits.Step(Dt, new List<Combatant> { a });
            Assert.IsTrue(kits.Ready(0));
        }

        // ---- CTF (SPEC 7.3, 20.4.2) ------------------------------------------------------------------------------

        static void Run(CtfRules r, List<Combatant> units, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt) r.Step(Dt, units);
        }

        [Test]
        public void Ctf_PickUpAndScore_FirstTo2RoundsWins()
        {
            var r = new CtfRules(null);
            var a = Unit(0, 0, r.HomeX[1], 100f);
            var units = new List<Combatant> { a };
            r.Step(Dt, units);
            Assert.AreEqual(0, r.Carrier[1]);
            a.X = r.HomeX[0];
            r.Step(Dt, units);
            Assert.AreEqual(1, r.RoundWins[0]);
            Assert.IsTrue(r.InBreak);
            Run(r, units, MatchRules.Ctf.RoundBreak + 0.1f);
            Assert.AreEqual(2, r.Round);
            a.X = r.HomeX[1]; r.Step(Dt, units);
            a.X = r.HomeX[0]; r.Step(Dt, units);
            Assert.AreEqual(0, r.Winner);
        }

        [Test]
        public void Ctf_DroppedFlagReturnsAfter12s()
        {
            var r = new CtfRules(null);
            var a = Unit(0, 0, r.HomeX[1], 100f);
            var units = new List<Combatant> { a };
            r.Step(Dt, units);
            a.X = 0f;
            a.Alive = false; a.DeathX = 0f;
            r.Step(Dt, units);
            Assert.IsTrue(r.Dropped[1]);
            Run(r, units, MatchRules.Ctf.AutoReturn - 0.1f);
            Assert.IsTrue(r.Dropped[1]);
            Run(r, units, 0.2f);
            Assert.IsTrue(r.AtHome(1));
        }

        [Test]
        public void Ctf_NoScoreWhileOwnFlagIsAway_AndDisguisedCannotTouch()
        {
            var r = new CtfRules(null);
            var a = Unit(0, 0, r.HomeX[1], 100f);
            var b = Unit(1, 1, r.HomeX[0], 100f);
            var units = new List<Combatant> { a, b };
            r.Step(Dt, units);
            Assert.AreEqual(0, r.Carrier[1]);
            Assert.AreEqual(1, r.Carrier[0]);
            a.X = r.HomeX[0];
            r.Step(Dt, units);
            Assert.AreEqual(0, r.RoundWins[0], "own flag is carried");

            var r2 = new CtfRules(null);
            var c = Unit(0, 0, r2.HomeX[1], 100f);
            c.Status.Give(StatusId.Disguise, 5f);
            r2.Step(Dt, new List<Combatant> { c });
            Assert.AreEqual(-1, r2.Carrier[1]);
        }

        [Test]
        public void Ctf_FiveDrawnRoundsEndAsADraw()
        {
            var r = new CtfRules(null);
            var units = new List<Combatant>();
            for (int i = 0; i < 5; i++)
            {
                r.Step(MatchRules.Ctf.RoundTime + 0.01f, units);
                if (r.Winner != -2) break;
                r.Step(MatchRules.Ctf.RoundBreak + 0.01f, units);
            }
            Assert.AreEqual(5, r.Round);
            Assert.AreEqual(-1, r.Winner);
        }

        // ---- escort (SPEC 7.4, 20.4.3) ----------------------------------------------------------------------------

        const float Road = 129.5f;

        static float PushTime(int attackers)
        {
            var c = new EscortCart(Road);
            float t = 0f;
            while (c.Winner == -2 && t < 1000f) { t += Dt; c.Step(Dt, t, attackers, 0); }
            Assert.AreEqual(0, c.Winner);
            return t;
        }

        [Test]
        public void Escort_FullRoadTimes()
        {
            Assert.AreEqual(103.6f, PushTime(3), 0.5f);
            Assert.AreEqual(136.3f, PushTime(1), 0.5f);
        }

        [Test]
        public void Escort_CheckpointsAt38_85And80_29Add90s()
        {
            var c = new EscortCart(Road);
            float t = 0f;
            while (c.Reached < 1) { t += Dt; c.Step(Dt, t, 3, 0); }
            Assert.AreEqual(38.85f, c.Distance, 0.05f);
            Assert.AreEqual(MatchRules.Escort.StartTime + 90f, c.Deadline, 1e-3f);
            while (c.Reached < 2) { t += Dt; c.Step(Dt, t, 3, 0); }
            Assert.AreEqual(80.29f, c.Distance, 0.05f);
            Assert.AreEqual(MatchRules.Escort.StartTime + 180f, c.Deadline, 1e-3f);
        }

        [Test]
        public void Escort_RollbackAfter10sStopsAtLastCheckpoint_DefenderStopsTheCart()
        {
            var c = new EscortCart(Road);
            float t = 0f;
            while (c.Distance < 45f) { t += Dt; c.Step(Dt, t, 2, 0); }
            float d = c.Distance;
            t += Dt; c.Step(Dt, t, 2, 1);
            Assert.AreEqual(d, c.Distance, 1e-4f, "a defender stops it");
            for (float k = 0f; k < 9.9f; k += Dt) { t += Dt; c.Step(Dt, t, 0, 0); }
            Assert.AreEqual(d, c.Distance, 1e-4f, "no rollback before 10 s");
            for (float k = 0f; k < 60f; k += Dt) { t += Dt; c.Step(Dt, t, 0, 0); }
            Assert.AreEqual(c.Floor, c.Distance, 1e-3f);
            Assert.AreEqual(38.85f, c.Floor, 0.01f);
        }

        [Test]
        public void Escort_OvertimeEnds3sAfterTheLastAttackerLeaves()
        {
            var c = new EscortCart(Road);
            float t = MatchRules.Escort.StartTime;
            c.Step(Dt, t, 1, 1);
            Assert.IsTrue(c.Overtime);
            Assert.AreEqual(-2, c.Winner);
            for (float k = 0f; k < 2.9f; k += Dt) { t += Dt; c.Step(Dt, t, 0, 1); }
            Assert.AreEqual(-2, c.Winner);
            for (float k = 0f; k < 0.2f; k += Dt) { t += Dt; c.Step(Dt, t, 0, 1); }
            Assert.AreEqual(1, c.Winner);
        }

        // ---- kill races (SPEC 7.5, 7.6, 20.4.4) -------------------------------------------------------------------

        [Test]
        public void KillRace_TdmEndsAt30_OrMoreKillsAtTimeout()
        {
            Assert.AreEqual(-2, KillRace.Resolve(new[] { 29, 10 }, 2, 30, false));
            Assert.AreEqual(0, KillRace.Resolve(new[] { 30, 10 }, 2, 30, false));
            Assert.AreEqual(1, KillRace.Resolve(new[] { 3, 10 }, 2, 30, true));
            Assert.AreEqual(-1, KillRace.Resolve(new[] { 10, 10 }, 2, 30, true));
        }

        [Test]
        public void KillRace_FfaTieAt20DoesNotEnd_TieAtTimeoutIsADraw()
        {
            var k = new[] { 20, 20, 3, 0, 0, 0, 0, 0 };
            Assert.AreEqual(-2, KillRace.Resolve(k, 8, 20, false));
            Assert.AreEqual(-1, KillRace.Resolve(k, 8, 20, true));
            k[1] = 21;
            Assert.AreEqual(1, KillRace.Resolve(k, 8, 20, false));
        }

        // ---- hero registry ----------------------------------------------------------------------------------------

        [Test]
        public void EveryCatalogHeroHasItsOwnAbilityClass()
        {
            Assert.Greater(HeroCatalog.All.Count, 0);
            foreach (var h in HeroCatalog.All)
                Assert.AreEqual(h.Stats.Key, HeroRegistry.Create(h.Stats.Key).HeroKey, h.Stats.Key);
        }
    }
}
