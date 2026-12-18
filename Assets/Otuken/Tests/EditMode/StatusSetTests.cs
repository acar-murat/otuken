using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Tests
{
    public class StatusSetTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Give_KeepsTheLongerTime()
        {
            var s = new StatusSet();
            s.Give(StatusId.Slow, 2f, 0.4f);
            s.Give(StatusId.Slow, 0.3f, 0.45f);
            Assert.AreEqual(2f, s.Time(StatusId.Slow), Eps);
            s.Give(StatusId.Slow, 5f);
            Assert.AreEqual(5f, s.Time(StatusId.Slow), Eps);
        }

        [Test]
        public void Give_OverwritesTheValueEvenWhenTheTimeDoesNotGrow()
        {
            // Spec example: Pack haste 0.3 for 8 s, then Asena's trail haste 0.35 for 1.2 s.
            var s = new StatusSet();
            s.Give(StatusId.Haste, 8f, 0.3f);
            s.Give(StatusId.Haste, 1.2f, 0.35f);
            Assert.AreEqual(8f, s.Time(StatusId.Haste), Eps);
            Assert.AreEqual(0.35f, s.Value(StatusId.Haste), Eps);
            s.Tick(5f);
            Assert.AreEqual(0.35f, s.Value(StatusId.Haste), Eps, "the stronger value lasts the whole 8 s");
        }

        [Test]
        public void Give_WithoutValue_KeepsTheStoredValue()
        {
            var s = new StatusSet();
            s.Give(StatusId.Slow, 2f, 0.4f);
            s.Give(StatusId.Slow, 3f);
            Assert.AreEqual(0.4f, s.Value(StatusId.Slow), Eps);
            Assert.AreEqual(3f, s.Time(StatusId.Slow), Eps);
        }

        [Test]
        public void Value_IsZeroWhenNotActive()
        {
            var s = new StatusSet();
            Assert.AreEqual(0f, s.Value(StatusId.Haste));
            s.Give(StatusId.Haste, 1f, 0.3f);
            s.Tick(1.01f);
            Assert.IsFalse(s.Has(StatusId.Haste));
            Assert.AreEqual(0f, s.Value(StatusId.Haste));
            s.Give(StatusId.Haste, 1f);
            Assert.AreEqual(0f, s.Value(StatusId.Haste), "an expired value is erased, not revived");
        }

        [Test]
        public void Tick_ReportsEndedStatusesOnce()
        {
            var s = new StatusSet();
            s.Give(StatusId.Blind, 2f);
            s.Give(StatusId.Reveal, 4f);
            var ended = new List<StatusId>();
            s.Tick(1.9f, ended);
            Assert.IsEmpty(ended);
            s.Tick(0.2f, ended);
            CollectionAssert.AreEqual(new[] { StatusId.Blind }, ended);
            ended.Clear();
            s.Tick(0.2f, ended);
            Assert.IsEmpty(ended);
            s.Tick(2f, ended);
            CollectionAssert.AreEqual(new[] { StatusId.Reveal }, ended);
        }

        [Test]
        public void Set_OverwritesTime_LikeEarthshakersStun()
        {
            var s = new StatusSet();
            s.Give(StatusId.Stun, 0.8f);          // Tiger's Leap: max-ed
            s.Set(StatusId.Stun, 1.6f);           // Earthshaker: set
            Assert.AreEqual(1.6f, s.Time(StatusId.Stun), Eps);
            s.Give(StatusId.Stun, 0.4f);          // spat out: max-ed, keeps 1.6
            Assert.AreEqual(1.6f, s.Time(StatusId.Stun), Eps);
            s.Set(StatusId.Stun, 0.5f);
            Assert.AreEqual(0.5f, s.Time(StatusId.Stun), Eps);
        }

        [Test]
        public void RemoveAndClearAll()
        {
            var s = new StatusSet();
            s.Give(StatusId.Root, 1.5f);
            s.Give(StatusId.Burn, 3f);
            s.Remove(StatusId.Root);
            Assert.IsFalse(s.Has(StatusId.Root));
            Assert.IsTrue(s.Has(StatusId.Burn));
            s.ClearAll();
            Assert.IsFalse(s.Has(StatusId.Burn));
        }

        [Test]
        public void Untouchable_IsInvulnHiddenUnderOrSwallowed()
        {
            foreach (var id in new[] { StatusId.Invuln, StatusId.Hidden, StatusId.Under, StatusId.Swallowed })
            {
                var s = new StatusSet();
                s.Give(id, 1f);
                Assert.IsTrue(s.Untouchable, id.ToString());
            }
            var r = new StatusSet();
            r.Give(StatusId.Riding, 2.5f);
            Assert.IsFalse(r.Untouchable, "riding Albastı is a ghost but not untouchable");
        }

        [Test]
        public void CanAct_CanFire_CanMove()
        {
            var s = new StatusSet();
            Assert.IsTrue(s.CanAct && s.CanFire && s.CanMove);

            s.Give(StatusId.Astray, 2.5f);
            Assert.IsTrue(s.CanAct, "astray still allows skills and ult");
            Assert.IsFalse(s.CanFire, "astray blocks fire and alt");
            s.ClearAll();

            s.Give(StatusId.Root, 1.5f);
            Assert.IsFalse(s.CanMove);
            Assert.IsTrue(s.CanAct, "rooted units can still shoot and use abilities");
            s.ClearAll();

            foreach (var id in new[] { StatusId.Stun, StatusId.Hidden, StatusId.Swallowed, StatusId.Pinned, StatusId.Riding, StatusId.Under })
            {
                var t = new StatusSet();
                t.Give(id, 1f);
                Assert.IsFalse(t.CanAct, id.ToString());
            }
        }

        [Test]
        public void OutgoingMultiplier_Lament2ReplacesLament_NightmareStacks()
        {
            var s = new StatusSet();
            s.Give(StatusId.Lament, 8f);
            Assert.AreEqual(1.25f, s.OutgoingMultiplier, Eps);
            s.Give(StatusId.Lament2, 8f);
            Assert.AreEqual(1.5f, s.OutgoingMultiplier, Eps);
            s.Give(StatusId.Nightmare, 6f);
            Assert.AreEqual(1.5f * 0.7f, s.OutgoingMultiplier, Eps);
        }

        [Test]
        public void Speed_Formula()
        {
            var s = new StatusSet();
            Assert.AreEqual(2.775f, MovementRules.Speed(HeroCatalog.TankSpeed, 1f, s), Eps);
            s.Give(StatusId.FeltShield, 3f);
            Assert.AreEqual(2.775f * 0.6f, MovementRules.Speed(HeroCatalog.TankSpeed, 1f, s), Eps);
            s.ClearAll();
            s.Give(StatusId.Haste, 8f, 0.3f);
            s.Give(StatusId.Slow, 2f, 0.4f);
            Assert.AreEqual(3.885f * 0.85f * 0.9f, MovementRules.Speed(HeroCatalog.WolfSpeed, 0.85f, s), Eps);
            s.ClearAll();
            s.Give(StatusId.Slow, 2f, 0.9f);
            s.Give(StatusId.Pinned, 2.5f);
            Assert.AreEqual(0.3f, MovementRules.Speed(HeroCatalog.TankSpeed, 1f, s), Eps, "never below 0.3 m/s");
        }

        [Test]
        public void PulseClock_UnitClockWaits_ZoneClockFiresAtOnce()
        {
            var unit = new PulseClock(0.5f, false);
            Assert.AreEqual(0, unit.Step(0.25f));
            Assert.AreEqual(1, unit.Step(0.25f));
            var zone = new PulseClock(0.5f, true);
            Assert.AreEqual(1, zone.Step(1f / 60f));
            Assert.AreEqual(2, zone.Step(1f));
        }
    }
}
