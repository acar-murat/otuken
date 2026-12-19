using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Net.Tests
{
    public class SnapshotCodecTests
    {
        static UnitSnapshot Unit(int i) => new UnitSnapshot
        {
            X = -50f + i * 3.3f, Y = 0.5f + i * 0.1f, Z = 10f - i, Yaw = 0.3f * i, Pitch = -0.2f, Health = 225f - i, Alive = i != 3,
            VelX = 3.2f, VelZ = -1.1f, FeltShield = 0.5f, Stun = i == 2 ? 0.8f : 0f, Invuln = 0f, AttackCounter = (ushort)(i * 7),
            RespawnTimer = i == 3 ? 4.2f : 0f, GhostCode = (byte)(i == 4 ? 3 : 0), DisguiseHero = (byte)(i == 5 ? 9 : 0),
            Armour = 25f, Shield = 0f, Overhealth = 12.5f,
        };

        static SnapshotFrame Frame(SnapshotHistory h, uint seq, int units, float time)
        {
            var f = h.Slot(seq);
            f.Time = time;
            f.EnsureUnits(units);
            for (int i = 0; i < units; i++) SnapshotCodec.Quantize(Unit(i), f.Units, i * SnapshotCodec.Fields);
            f.Objective = new byte[] { 1, 2, 3, 4 };
            f.HasEntities = true;
            f.Projectiles.Clear();
            f.Projectiles.Add(new ProjectileSnapshot { Id = 41, Source = 2, Kind = ProjectileKind.Arrow, X = 1, Y = 1.6f, Z = -3, VelX = 30, VelY = 1, VelZ = 0 });
            f.Summons.Clear();
            f.Summons.Add(new SummonSnapshot { Id = 7, Owner = 6, Kind = SummonKind.Shade, X = 4, Z = 5, Yaw = 1.2f });
            return f;
        }

        [Test]
        public void FullFrame_RoundTripsEveryField()
        {
            var host = new SnapshotHistory();
            var f = Frame(host, 1, 10, 12.5f);
            var w = new ByteWriter();
            SnapshotCodec.Write(w, f, null, 33);
            var r = new ByteReader(w.ToArray());
            Assert.AreEqual(MsgType.Snapshot, (MsgType)r.U8());
            var client = new SnapshotHistory();
            Assert.AreEqual(SnapshotCodec.ReadResult.Ok, SnapshotCodec.Read(ref r, client, 0, out var got, out uint ack));
            Assert.AreEqual(33u, ack);
            Assert.AreEqual(12.5f, got.Time);
            Assert.AreEqual(10, got.UnitCount);
            for (int i = 0; i < 10; i++)
            {
                var a = Unit(i);
                var b = SnapshotCodec.Dequantize(got.Units, i * SnapshotCodec.Fields);
                Assert.AreEqual(a.X, b.X, 0.003f); Assert.AreEqual(a.Y, b.Y, 0.003f); Assert.AreEqual(a.Z, b.Z, 0.003f);
                Assert.AreEqual(a.Health, b.Health, 0.051f); Assert.AreEqual(a.Alive, b.Alive);
                Assert.AreEqual(a.GhostCode, b.GhostCode); Assert.AreEqual(a.DisguiseHero, b.DisguiseHero);
                Assert.AreEqual(a.AttackCounter, b.AttackCounter); Assert.AreEqual(a.RespawnTimer, b.RespawnTimer, 0.006f);
                Assert.AreEqual(a.Stun, b.Stun, 0.006f); Assert.AreEqual(a.Overhealth, b.Overhealth, 0.051f);
                Assert.AreEqual(a.VelX, b.VelX, 0.006f); Assert.AreEqual(a.Pitch, b.Pitch, 0.007f);
            }
            CollectionAssert.AreEqual(f.Objective, got.Objective);
            Assert.AreEqual(1, got.Projectiles.Count);
            Assert.AreEqual(41, got.Projectiles[0].Id); Assert.AreEqual(2, got.Projectiles[0].Source);
            Assert.AreEqual(ProjectileKind.Arrow, got.Projectiles[0].Kind); Assert.AreEqual(30f, got.Projectiles[0].VelX, 0.006f);
            Assert.AreEqual(SummonKind.Shade, got.Summons[0].Kind); Assert.AreEqual(6, got.Summons[0].Owner);
            Assert.AreEqual(1.2f, got.Summons[0].Yaw, 1e-3f);
        }

        [Test]
        public void Delta_OfStillUnits_CostsOneByteEach_AndRebuildsTheFrame()
        {
            var host = new SnapshotHistory();
            var client = new SnapshotHistory();
            var w = new ByteWriter();
            var f1 = Frame(host, 1, 10, 1f);
            SnapshotCodec.Write(w, f1, null, 0);
            int full = w.Length;
            var r = new ByteReader(w.ToArray()); r.U8();
            SnapshotCodec.Read(ref r, client, 0, out _, out _);

            var f2 = Frame(host, 2, 10, 1.0667f);
            // one unit moves, the rest stand still
            var moved = Unit(4); moved.X += 1f; moved.Health -= 30f;
            SnapshotCodec.Quantize(moved, f2.Units, 4 * SnapshotCodec.Fields);
            w.Reset();
            SnapshotCodec.Write(w, f2, f1, 0);
            Assert.Less(w.Length, full / 2, "a delta is far smaller than a full frame");
            r = new ByteReader(w.ToArray()); r.U8();
            Assert.AreEqual(SnapshotCodec.ReadResult.Ok, SnapshotCodec.Read(ref r, client, 1, out var got, out _));
            for (int i = 0; i < 10 * SnapshotCodec.Fields; i++) Assert.AreEqual(f2.Units[i], got.Units[i]);
            CollectionAssert.AreEqual(f1.Objective, got.Objective, "unchanged objective is taken from the baseline");
        }

        [Test]
        public void StaleFrames_AndMissingBaselines_AreDropped()
        {
            var host = new SnapshotHistory();
            var w = new ByteWriter();
            var f1 = Frame(host, 5, 2, 1f);
            var f2 = Frame(host, 6, 2, 2f);
            SnapshotCodec.Write(w, f2, f1, 0);
            var bytes = w.ToArray();
            var client = new SnapshotHistory();
            var r = new ByteReader(bytes); r.U8();
            Assert.AreEqual(SnapshotCodec.ReadResult.MissingBaseline, SnapshotCodec.Read(ref r, client, 0, out _, out _));
            r = new ByteReader(bytes); r.U8();
            Assert.AreEqual(SnapshotCodec.ReadResult.Stale, SnapshotCodec.Read(ref r, client, 6, out _, out _));
        }

        [Test]
        public void TenUnitFullSnapshot_StaysUnderOnePacket()
        {
            var host = new SnapshotHistory();
            var f = Frame(host, 1, 10, 1f);
            for (int i = 0; i < 40; i++) f.Projectiles.Add(new ProjectileSnapshot { Id = i, Source = 1, X = i, Y = 1, Z = i });
            var w = new ByteWriter();
            SnapshotCodec.Write(w, f, null, 0);
            Assert.Less(w.Length, 1200);
        }
    }

    public class CommandTests
    {
        [Test]
        public void Presses_SurvivePacketLoss_AndArriveExactlyOnce()
        {
            var outbox = new CommandOutbox();
            var inbox = new CommandInbox();
            var w = new ByteWriter();

            void Deliver()
            {
                var r = new ByteReader(w.Buffer, 0, w.Length);
                Assert.AreEqual(MsgType.Command, (MsgType)r.U8());
                inbox.Read(ref r);
            }

            outbox.Push(new PlayerCommand { MoveY = 1f, Pressed = CommandButtons.Skill1 });
            w.Reset(); outbox.Write(w, 0);                         // lost
            outbox.Push(new PlayerCommand { MoveY = 1f, Held = CommandButtons.Fire, Pressed = CommandButtons.Jump });
            w.Reset(); outbox.Write(w, 0);
            Deliver();
            Assert.IsTrue(inbox.TryTake(out var c));
            Assert.AreEqual(CommandButtons.Skill1 | CommandButtons.Jump, c.Pressed, "the lost press rode along");
            Assert.AreEqual(CommandButtons.Fire, c.Held);
            Assert.AreEqual(2u, c.Sequence);

            Deliver();                                             // duplicate packet
            Assert.IsTrue(inbox.TryTake(out c));
            Assert.AreEqual(CommandButtons.None, c.Pressed, "a repeat never presses twice");

            outbox.Acknowledge(inbox.AckSequence);
            Assert.AreEqual(0, outbox.PendingEdges);
        }

        [Test]
        public void Aim_IsQuantisedFinely()
        {
            var outbox = new CommandOutbox();
            var inbox = new CommandInbox();
            outbox.Push(new PlayerCommand { MoveX = -0.5f, MoveY = 0.25f, Yaw = 2.5f, Pitch = -0.9f });
            var w = new ByteWriter();
            outbox.Write(w, 9);
            var r = new ByteReader(w.ToArray()); r.U8();
            inbox.Read(ref r);
            inbox.TryTake(out var c);
            Assert.AreEqual(2.5f, c.Yaw, 1e-3f);
            Assert.AreEqual(-0.9f, c.Pitch, 1e-4f);
            Assert.AreEqual(-0.5f, c.MoveX, 0.01f);
            Assert.AreEqual(9u, inbox.SnapshotAck);
        }

        [Test]
        public void OlderPacket_DoesNotRollBackTheStick()
        {
            var outbox = new CommandOutbox();
            var inbox = new CommandInbox();
            var w1 = new ByteWriter(); var w2 = new ByteWriter();
            outbox.Push(new PlayerCommand { MoveX = 1f }); outbox.Write(w1, 0);
            outbox.Push(new PlayerCommand { MoveX = -1f }); outbox.Write(w2, 0);
            var r = new ByteReader(w2.ToArray()); r.U8(); inbox.Read(ref r);
            r = new ByteReader(w1.ToArray()); r.U8(); inbox.Read(ref r);
            inbox.TryTake(out var c);
            Assert.AreEqual(-1f, c.MoveX, 0.01f);
        }
    }

    public class AdmissionTests
    {
        static HelloData Hello(string password = "", byte[] salt = null, byte[] nonce = null) => new HelloData
        {
            Protocol = NetConst.Protocol, Platform = Platform.Pc, Name = "a", Hero = "alp", Uid = "u", Group = "",
            Proof = PasswordProof.Answer(salt, password, nonce),
        };

        [Test]
        public void Refusals_FollowTheSpecOrder()
        {
            var salt = PasswordProof.RandomBytes(16);
            var nonce = PasswordProof.RandomBytes(16);
            var room = new RoomGate { Platform = Platform.Pc, PasswordKey = PasswordProof.Key(salt, "kurt"), Nonce = nonce, InMatch = true, Players = 10 };

            var h = Hello("wrong", salt, nonce);
            h.Protocol = 5; h.Platform = Platform.Mobile;
            Assert.AreEqual(NetLoc.RefusedProtocol, Admission.Check(h, room));
            h.Protocol = NetConst.Protocol;
            Assert.AreEqual(NetLoc.RefusedPlatform, Admission.Check(h, room));
            h.Platform = Platform.Pc;
            Assert.AreEqual(NetLoc.RefusedPassword, Admission.Check(h, room));
            h = Hello("kurt", salt, nonce);
            Assert.AreEqual(NetLoc.RefusedInProgress, Admission.Check(h, room));
            room.InMatch = false;
            Assert.AreEqual(NetLoc.RefusedFull, Admission.Check(h, room));
            room.Players = 9;
            Assert.IsNull(Admission.Check(h, room));
            room.InMatch = true; room.JoinInProgress = true;
            Assert.IsNull(Admission.Check(h, room), "a bot seat can be taken mid-match");
        }

        [Test]
        public void PasswordProof_IsBoundToTheNonce()
        {
            var salt = PasswordProof.RandomBytes(16);
            var key = PasswordProof.Key(salt, "kurt");
            var n1 = PasswordProof.RandomBytes(16);
            var n2 = PasswordProof.RandomBytes(16);
            var proof = PasswordProof.Answer(salt, "kurt", n1);
            Assert.IsTrue(PasswordProof.Matches(PasswordProof.Answer(key, n1), proof));
            Assert.IsFalse(PasswordProof.Matches(PasswordProof.Answer(key, n2), proof), "a recorded proof cannot be replayed");
            Assert.AreEqual(0, PasswordProof.Answer(salt, "", n1).Length);
        }

        [Test]
        public void TeamAssign_GroupFirst_ThenSmallerTeam()
        {
            Assert.AreEqual(0, TeamAssign.For("", new[] { 0, 1 }, new[] { "", "" }));
            Assert.AreEqual(1, TeamAssign.For("", new[] { 0, 0, 1 }, new[] { "", "", "" }));
            Assert.AreEqual(0, TeamAssign.For("g", new[] { 0, 0, 1 }, new[] { "g", "", "" }), "back to the group's team");
            Assert.AreEqual(1, TeamAssign.For("g", new[] { 0, 0, 0, 0, 0 }, new[] { "g", "", "", "", "" }), "group team full");
        }

        [Test]
        public void Names_AreCutTo16_AndStripped()
        {
            Assert.AreEqual("abcdefghijklmnop", Names.Clean("abcdefghijklmnopqrst", 16));
            Assert.AreEqual("ab", Names.Clean("a\nb\u0001", 16));
        }

        [Test]
        public void Roster_TenSeats_UniqueHeroesPerTeam_BotsFillTheRest()
        {
            var players = new List<LobbyPlayer>
            {
                new LobbyPlayer { Id = 1, Name = "h", Hero = "alp", Team = 0 },
                new LobbyPlayer { Id = 2, Name = "c1", Hero = "alp", Team = 0 },     // duplicate in the team
                new LobbyPlayer { Id = 3, Name = "c2", Hero = "alp", Team = 1 },     // same hero on the other team is fine
            };
            var a = RosterBuilder.Build(players, Difficulty.Hard, 42);
            var b = RosterBuilder.Build(players, Difficulty.Hard, 42);
            Assert.AreEqual(10, a.Count);
            for (int i = 0; i < 10; i++) { Assert.AreEqual(i, a[i].Seat); Assert.AreEqual(i < 5 ? 0 : 1, a[i].Team); Assert.AreEqual(a[i].HeroKey, b[i].HeroKey); }
            Assert.AreEqual("alp", a[0].HeroKey); Assert.AreNotEqual("alp", a[1].HeroKey); Assert.AreEqual("alp", a[5].HeroKey);
            Assert.IsTrue(a[0].IsHuman && a[1].IsHuman && a[5].IsHuman);
            Assert.AreEqual(2ul, a[1].ClientId);
            Assert.AreEqual(7, a.FindAll(s => !s.IsHuman).Count);
            for (int t = 0; t < 2; t++)
            {
                var heroes = new HashSet<string>();
                foreach (var s in a) if (s.Team == t) Assert.IsTrue(heroes.Add(s.HeroKey), "unique within team " + t);
            }
            Assert.AreEqual(1, players[1].Seat);
            Assert.AreEqual(2, RosterBuilder.BotSeatFor(a, 0));
            Assert.AreEqual(6, RosterBuilder.BotSeatFor(a, 1));
        }

        [Test]
        public void Maps_MapToModes_FfaFallsBackOnLan()
        {
            Assert.AreEqual(GameMode.Ctf, NetMaps.ModeFor("orhun"));
            Assert.AreEqual(GameMode.Escort, NetMaps.ModeFor("ergenekon"));
            Assert.AreEqual(GameMode.Deathmatch, NetMaps.ModeFor("olum"));
            Assert.AreEqual("otuken", NetMaps.LanMap("herkes"));
        }
    }
}
