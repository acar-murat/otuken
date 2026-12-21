using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Otuken.Core;
using Otuken.Gameplay;

namespace Otuken.Tests
{
    /// <summary>Client copies of projectiles and summons (SPEC 11.5.2) and join-in-progress seat takeover (11.4.3).</summary>
    public class EntityReplicaTests
    {
        static ProjectileSnapshot Shot(int id, float x, float vx) =>
            new ProjectileSnapshot { Id = id, Source = 2, Kind = ProjectileKind.Arrow, X = x, Y = 1.5f, VelX = vx };

        [Test]
        public void Projectiles_AreDeadReckoned_BetweenSnapshots()
        {
            var r = new ReplicaProjectiles();
            r.Apply(new[] { Shot(1, 0f, 30f) }, 10f, 10f);
            for (int i = 0; i < 6; i++) r.Step(WorldConst.SimulationDt);
            Assert.IsTrue(r.TryGet(1, out var e));
            Assert.AreEqual(3f, e.Position.x, 1e-3f, "0.1 s at 30 m/s");
            Assert.AreEqual(1.5f, e.Position.y, 1e-5f);
            Assert.AreEqual(2, e.Source);
        }

        [Test]
        public void Projectiles_SnapshotTakenEarlier_IsMovedOnByTheLag()
        {
            var r = new ReplicaProjectiles();
            r.Apply(new[] { Shot(1, 0f, 40f) }, 5f, 5.05f);
            Assert.IsTrue(r.TryGet(1, out var e));
            Assert.AreEqual(2f, e.Position.x, 1e-3f);
            r.Apply(new[] { Shot(1, 0f, 40f) }, 6f, 5f);
            Assert.IsTrue(r.TryGet(1, out e));
            Assert.AreEqual(0f, e.Position.x, 1e-5f, "a snapshot from the future is never extrapolated backwards");
        }

        [Test]
        public void Projectiles_MissingFromTheSet_AreGone()
        {
            var r = new ReplicaProjectiles();
            r.Apply(new[] { Shot(1, 0f, 1f), Shot(2, 5f, 1f) }, 0f, 0f);
            Assert.AreEqual(2, r.Count);
            r.Apply(new[] { Shot(2, 6f, 1f) }, 0.07f, 0.07f);
            Assert.AreEqual(1, r.Count);
            Assert.IsFalse(r.TryGet(1, out _));
            r.Apply(null, 0f, 0f);
            Assert.AreEqual(0, r.Count);
        }

        [Test]
        public void Summons_ReportAddedAndRemoved_AndEaseTowardTheHost()
        {
            var r = new ReplicaSummons();
            var wolf = new SummonSnapshot { Id = 7, Owner = 1, Kind = SummonKind.SpiritWolf, X = 0f, Z = 0f, Yaw = 0.5f };
            r.Apply(new List<SummonSnapshot> { wolf });
            Assert.AreEqual(1, r.Added.Count);
            Assert.AreEqual(0, r.Removed.Count);

            wolf.X = 10f;
            r.Apply(new List<SummonSnapshot> { wolf });
            Assert.AreEqual(0, r.Added.Count, "same id is an update");
            r.Step(1f / 14f);
            Assert.IsTrue(r.TryGet(7, out var e));
            Assert.AreEqual(10f, e.ShownX, 1e-4f, "min(1, dt*14) reaches the target in 1/14 s");
            Assert.AreEqual(0.5f, e.Yaw, 1e-6f);

            r.Apply(new List<SummonSnapshot>());
            Assert.AreEqual(1, r.Removed.Count);
            Assert.AreEqual(7, r.Removed[0].Id);
            Assert.AreEqual(0, r.Count);
        }

        [Test]
        public void Summons_Clear_HandsEveryBodyBackForDestruction()
        {
            var r = new ReplicaSummons();
            r.Apply(new List<SummonSnapshot> { new SummonSnapshot { Id = 1 }, new SummonSnapshot { Id = 2, Kind = SummonKind.Shade } });
            r.Clear();
            Assert.AreEqual(2, r.Removed.Count);
            Assert.AreEqual(0, r.Count);
        }

        [Test]
        public void SeatTakeover_DropsTheBotDamageMultiplier_AndUsesTheRosterName()
        {
            var c = new Combatant { DamageMul = 0.6f, IsHuman = false };
            SeatTakeover.MakeHuman(c);
            Assert.IsTrue(c.IsHuman);
            Assert.AreEqual(1f, c.DamageMul);
            var roster = new List<SeatInfo>
            {
                new SeatInfo { Seat = 3, Name = "Kaya", IsHuman = true },
                new SeatInfo { Seat = 4, Name = "" },
            };
            Assert.AreEqual("Kaya", SeatTakeover.NameFor(roster, 3, "Bot"));
            Assert.AreEqual("Bot", SeatTakeover.NameFor(roster, 4, "Bot"), "empty names keep the old one");
            Assert.AreEqual("Bot", SeatTakeover.NameFor(null, 3, "Bot"));
        }
    }
}
