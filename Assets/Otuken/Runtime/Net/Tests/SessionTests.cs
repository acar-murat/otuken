using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Net.Tests
{
    sealed class FakeSource : IReplicaSource, IEntityReplicaSource
    {
        public readonly UnitSnapshot[] Units = new UnitSnapshot[10];
        public int Projectiles;
        public int SeatCount => Units.Length;
        public UnitSnapshot CaptureUnit(int seat) => Units[seat];
        public UnitStatsSnapshot CaptureStats(int seat) => new UnitStatsSnapshot { Kills = seat, Ult = 50f };
        public byte[] CaptureObjective() => new byte[] { 9, 9 };
        public void CaptureProjectiles(List<ProjectileSnapshot> into)
        {
            into.Clear();
            for (int i = 0; i < Projectiles; i++) into.Add(new ProjectileSnapshot { Id = i + 1, Source = 0, X = i });
        }
        public void CaptureSummons(List<SummonSnapshot> into) => into.Clear();
    }

    sealed class FakeTarget : IReplicaTarget, IEntityReplicaTarget, Messages.IEventSink
    {
        public readonly Dictionary<int, UnitSnapshot> Units = new Dictionary<int, UnitSnapshot>();
        public readonly List<string> Log = new List<string>();
        public int Projectiles = -1;
        public int StatsKills = -1;
        public void ApplyUnit(int seat, UnitSnapshot snap, float matchTime) => Units[seat] = snap;
        public void ApplyStats(int seat, UnitStatsSnapshot stats) { if (seat == 7) StatsKills = stats.Kills; }
        public void ApplyObjective(byte[] modeState) { }
        public void ApplyEvent(FxCue cue) => Log.Add("fx:" + cue.Id);
        public void ApplyEvent(SoundCue cue) => Log.Add("sound:" + cue.Id);
        public void ApplyCrater(CraterInfo crater) => Log.Add("crater:" + crater.X);
        public void ApplyKill(KillReport report) => Log.Add("kill:" + report.VictimHero);
        public void ApplyMatchEnd(int winner) => Log.Add("end:" + winner);
        public void ApplyProjectiles(IReadOnlyList<ProjectileSnapshot> live, float matchTime) => Projectiles = live.Count;
        public void ApplySummons(IReadOnlyList<SummonSnapshot> live, float matchTime) { }
        // event sink (what NetService's sink does, recorded)
        public void Fx(FxCue c) => ApplyEvent(c);
        public void Sound(SoundCue c) => ApplyEvent(c);
        public void Crater(CraterInfo c) => ApplyCrater(c);
        public void Kill(KillReport k) => ApplyKill(k);
        public void Hit(HitEvent h) => Log.Add("hit:" + h.TargetIndex);
        public void MatchEnd(int winner) => ApplyMatchEnd(winner);
        public void Announcement(string key, int team) => Log.Add("ann:" + key);
        public void Ability(AbilityReport a) => Log.Add("ability:" + a.UnitIndex + ":" + a.Slot);
    }

    public class SessionTests
    {
        LoopbackNetwork _net;
        HostSession _host;
        float _now;

        [SetUp]
        public void SetUp()
        {
            _net = new LoopbackNetwork();
            _host = new HostSession(new LoopbackTransport(_net), Platform.Pc);
            Assert.IsTrue(_host.Open("Host", "h-uid", "", "alp", "kurt", "otuken"));
            _now = 0f;
        }

        ClientSession Client(string password = "kurt", Platform pf = Platform.Pc, string name = "Guest")
        {
            var c = new ClientSession(new LoopbackTransport(_net), pf);
            c.Join("127.0.0.1", password, name, name + "-uid", "", "mergen", _now);
            return c;
        }

        void Pump(params ClientSession[] clients)
        {
            for (int i = 0; i < 6; i++)
            {
                _now += 0.02f;
                _host.Update(_now);
                foreach (var c in clients) c.Update(_now);
            }
        }

        [Test]
        public void LobbyLocalSeat_IsEachDevicesOwnIndex_EvenWithTheSameName()
        {
            var c = Client(name: "Host");                 // same display name as the host
            Pump(c);
            Assert.AreEqual(0, _host.Lobby.IndexOf(LobbyState.HostId));
            Assert.AreEqual(1, c.Lobby.IndexOf(c.MyId));
            Assert.AreEqual(-1, c.Lobby.IndexOf(999));
            var seats = new List<SeatInfo>();
            c.Lobby.FillSeats(seats);
            Assert.AreEqual(c.MyId, seats[c.Lobby.IndexOf(c.MyId)].ClientId);
        }

        [Test]
        public void SecondHostOnTheSamePort_FailsToOpen()
        {
            var other = new HostSession(new LoopbackTransport(_net), Platform.Pc);
            Assert.IsFalse(other.Open("x", "", "", "alp", "", "otuken"));
        }

        [Test]
        public void Join_WithPassword_SyncsTheLobby_OnTheSmallerTeam()
        {
            var c = Client();
            Pump(c);
            Assert.AreEqual(ClientSession.State.InRoom, c.Phase);
            Assert.AreEqual(2, _host.Lobby.Players.Count);
            Assert.AreEqual(2, c.Lobby.Players.Count);
            Assert.AreEqual(1, c.Lobby.Find(c.MyId).Team, "team 0 has the host");
            Assert.IsTrue(c.Lobby.Locked);
            var beacon = _host.Beacon(Platform.Pc);
            Assert.AreEqual(2, beacon.Players);
            Assert.AreEqual("unity", beacon.Engine);
        }

        [Test]
        public void WrongPassword_AndWrongPlatform_AreRefused()
        {
            string reason = null;
            var c = Client("nope");
            c.Refused += r => reason = r;
            Pump(c);
            Assert.AreEqual(NetLoc.RefusedPassword, reason);
            Assert.AreNotEqual(ClientSession.State.InRoom, c.Phase);
            Pump(c);
            Assert.AreEqual(1, _host.Lobby.Players.Count);

            reason = null;
            var m = Client("kurt", Platform.Mobile);
            m.Refused += r => reason = r;
            Pump(m);
            Assert.AreEqual(NetLoc.RefusedPlatform, reason);
        }

        [Test]
        public void SetMe_ChangesHeroAndTeam_FullSideRefused()
        {
            var c = Client();
            Pump(c);
            c.SetMe("umay", 0, true);
            Pump(c);
            var me = _host.Lobby.Find(c.MyId);
            Assert.AreEqual("umay", me.Hero); Assert.AreEqual(0, me.Team); Assert.IsTrue(me.Ready);
            c.SetMe("nonexistent-hero", 0, false);
            Pump(c);
            Assert.AreEqual("umay", me.Hero, "unknown heroes are ignored");
        }

        [Test]
        public void Match_StartsWithRoster_SnapshotsAndCommandsFlow()
        {
            var c = Client();
            Pump(c);
            MatchRequest got = null;
            c.MatchStarting += (r, roster) => got = r;
            var roster = _host.StartMatch(Difficulty.Hard, 7);
            Pump(c);
            Assert.IsNotNull(got);
            Assert.AreEqual(10, c.Roster.Count);
            Assert.AreEqual(GameMode.Control, got.Mode);
            Assert.AreEqual(0, _host.LocalSeat);
            Assert.AreEqual(5, c.LocalSeat, "first seat of team 1");
            Assert.AreEqual(roster[5].HeroKey, got.HeroKey);
            Assert.IsFalse(_host.ReadyToSimulate, "waits for loads");
            _host.ReportHostLoaded(); c.ReportLoaded();
            Pump(c);
            Assert.IsTrue(_host.ReadyToSimulate);

            var src = new FakeSource { Projectiles = 3 };
            for (int i = 0; i < 10; i++) src.Units[i] = new UnitSnapshot { X = i, Z = -i, Health = 100 + i, Alive = true };
            var target = new FakeTarget();
            _host.Source = src;
            c.Target = target;
            c.Sink = target;
            for (int k = 0; k < 8; k++)
            {
                src.Units[3].X = 3 + k;
                _host.SendSnapshot(k / 15f);
                c.SubmitCommand(new PlayerCommand { MoveY = 1f, Pressed = k == 2 ? CommandButtons.Ult : CommandButtons.None });
                Pump(c);
            }
            Assert.AreEqual(10, target.Units[3].X, 0.003f);
            Assert.AreEqual(109f, target.Units[9].Health, 0.051f);
            Assert.AreEqual(3, target.Projectiles);
            Assert.AreEqual(7, target.StatsKills, "stats every 8th snapshot");
            Assert.IsTrue(_host.TryGetRemoteCommand(5, out var cmd));
            Assert.AreEqual(1f, cmd.MoveY, 0.01f);
            Assert.AreEqual(CommandButtons.Ult, cmd.Pressed);
            Assert.IsFalse(_host.TryGetRemoteCommand(1, out _), "bot seats have no remote commands");
        }

        [Test]
        public void Presses_ReachTheHost_UnderHeavyLoss()
        {
            var c = Client();
            Pump(c);
            _host.StartMatch(Difficulty.Normal, 1);
            Pump(c);
            var src = new FakeSource();
            _host.Source = src;
            int n = 0;
            _net.DropUnreliable = () => (n++ % 3) != 0;     // two of every three unreliable packets lost
            var seen = CommandButtons.None;
            int ultCount = 0;
            for (int k = 0; k < 60; k++)
            {
                c.SubmitCommand(new PlayerCommand { Pressed = k == 1 ? CommandButtons.Ult : k == 4 ? CommandButtons.Skill2 : CommandButtons.None });
                if (k % 4 == 0) _host.SendSnapshot(k / 60f);
                Pump(c);
                if (_host.TryGetRemoteCommand(5, out var cmd))
                {
                    seen |= cmd.Pressed;
                    if ((cmd.Pressed & CommandButtons.Ult) != 0) ultCount++;
                }
            }
            Assert.AreEqual(CommandButtons.Ult | CommandButtons.Skill2, seen);
            Assert.AreEqual(1, ultCount, "each press exactly once");
            Assert.AreEqual(0, c.PendingEdges, "acks stopped the resends");
        }

        [Test]
        public void Disconnect_InMatch_RaisesSeatLeft_AndTheSeatBecomesAReplacementBot()
        {
            var c = Client();
            Pump(c);
            _host.StartMatch(Difficulty.Normal, 1);
            Pump(c);
            int left = -1;
            _host.SeatLeft += s => left = s;
            c.Leave();
            Pump();
            Assert.AreEqual(5, left);
            Assert.IsFalse(_host.Roster[5].IsHuman);
            Assert.AreEqual(Difficulty.Replacement, _host.Roster[5].BotDifficulty);
            Assert.AreEqual(1, _host.Lobby.Players.Count);
        }

        [Test]
        public void HostLeaving_TellsTheClient()
        {
            var c = Client();
            Pump(c);
            bool hostLeft = false; string reason = null;
            c.HostLeft += () => hostLeft = true;
            c.Refused += r => reason = r;
            _host.Close();
            Pump(c);
            Assert.IsTrue(hostLeft);
            Assert.AreEqual(NetLoc.HostLeft, reason);
        }

        [Test]
        public void JoinInProgress_TakesABotSeat_GetsDigListAndFullSnapshot()
        {
            var a = Client(name: "A");
            Pump(a);
            _host.StartMatch(Difficulty.Normal, 3);
            Pump(a);
            var src = new FakeSource();
            for (int i = 0; i < 10; i++) src.Units[i] = new UnitSnapshot { X = 5, Alive = true };
            _host.Source = src;
            _host.QueueCrater(new CraterInfo(12f, 3f, 2f));
            _host.SendSnapshot(1f);
            Pump(a);

            int joined = -1;
            _host.SeatJoined += s => joined = s;
            var late = Client(name: "Late");
            MatchRequest req = null;
            late.MatchStarting += (r, _) => req = r;
            Pump(a, late);
            Assert.AreEqual(ClientSession.State.InRoom, late.Phase);
            Assert.IsNotNull(req, "the late joiner gets the start message");
            Assert.AreEqual(1, joined, "first bot seat of team 0 (team 1 had the guest)");
            Assert.AreEqual(1, late.LocalSeat);
            Assert.IsTrue(_host.Roster[1].IsHuman);
            Assert.AreEqual(1, late.PendingCraters.Count);
            Assert.AreEqual(12f, late.PendingCraters[0].X);

            var target = new FakeTarget();
            late.Target = target;
            _host.SendSnapshot(1.1f);
            Pump(a, late);
            Assert.AreEqual(10, target.Units.Count, "first snapshot to a newcomer is a full frame");
        }

        [Test]
        public void Events_AreBatchedReliably_HitsOnlyToTheInvolved()
        {
            var a = Client(name: "A");
            var b = Client(name: "B");
            Pump(a, b);
            _host.StartMatch(Difficulty.Normal, 2);
            Pump(a, b);
            var ta = new FakeTarget(); var tb = new FakeTarget();
            a.Sink = ta; b.Sink = tb;
            int seatA = a.LocalSeat;
            _host.QueueFx(new FxCue(FxIds.Ring, Vector3.one, Color.red));
            _host.QueueSound(new SoundCue(SoundIds.Boom, Vector3.zero));
            _host.QueueKill(new KillReport { VictimHero = "alp", Result = new KillResult { VictimIndex = 3, Assists = new[] { 1, 2 }, AssistCount = 2 } });
            _host.QueueAbility(new AbilityReport { UnitIndex = 4, Slot = AbilitySlot.Ult });
            _host.QueueHit(new HitEvent { SourceIndex = 9, TargetIndex = seatA, Amount = 10 });
            _host.FlushEvents();
            _host.QueueMatchEnd(1);
            Pump(a, b);
            CollectionAssert.AreEqual(new[] { "fx:ring", "sound:boom", "kill:alp", "ability:4:Ult", "hit:" + seatA, "end:1" }, ta.Log);
            CollectionAssert.AreEqual(new[] { "fx:ring", "sound:boom", "kill:alp", "ability:4:Ult", "end:1" }, tb.Log,
                "ability uses reach every client so hero effects play there too");
        }
    }
}
