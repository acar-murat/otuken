using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// The listen server (SPEC 11.1, 11.3-11.5): admission, lobby, match start, command intake, 15 Hz delta
    /// snapshots, reliable event batches and voice relay. Pure C# over <see cref="INetTransport"/>; NetService
    /// drives it from Unity's loop.
    /// </summary>
    public sealed class HostSession
    {
        sealed class Peer
        {
            public int Connection;
            public byte[] Nonce;
            public LobbyPlayer Player;          // null until admitted
            public float KickAt = -1f;          // refused: disconnect after the reason had time to arrive
            public readonly CommandInbox Inbox = new CommandInbox();
            public readonly ByteWriter Hits = new ByteWriter(64);
        }

        readonly INetTransport _transport;
        readonly Platform _platform;
        readonly List<NetEvent> _events = new List<NetEvent>(64);
        readonly Dictionary<int, Peer> _peers = new Dictionary<int, Peer>();
        readonly ByteWriter _w = new ByteWriter(1500);
        readonly ByteWriter _batch = new ByteWriter(1500);
        readonly SnapshotHistory _history = new SnapshotHistory();
        readonly List<SeatInfo> _roster = new List<SeatInfo>(10);
        readonly List<CraterInfo> _craters = new List<CraterInfo>(64);
        readonly Dictionary<int, CommandInbox> _inboxBySeat = new Dictionary<int, CommandInbox>();
        byte[] _salt, _passwordKey;
        ulong _nextId = LobbyState.HostId + 1;
        uint _snapSeq;
        float _now;
        float _loadDeadline;

        public LobbyState Lobby { get; } = new LobbyState();
        public IReadOnlyList<SeatInfo> Roster => _roster;
        public MatchRequest Request { get; private set; }
        public bool Running => _transport.IsRunning;
        public bool AllowJoinInProgress = true;
        public int LocalSeat => Lobby.Find(LobbyState.HostId)?.Seat ?? -1;

        /// <summary>Gameplay's capture side; set while a match runs.</summary>
        public IReplicaSource Source;

        public event Action Changed;
        public event Action<int> SeatLeft;
        public event Action<int> SeatJoined;
        public event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting;
        /// <summary>A voice frame from a remote talker (player id, frame) for the relay.</summary>
        public event Action<Messages.VoiceFrame> VoiceReceived;
        /// <summary>Host-side announcement worth showing locally (loc key, team colour).</summary>
        public event Action<string, int> Announce;

        public HostSession(INetTransport transport, Platform platform)
        {
            _transport = transport;
            _platform = platform;
        }

        // ---- room ---------------------------------------------------------------------------------------------

        public bool Open(string name, string uid, string group, string heroKey, string password, string mapKey, ushort port = NetConst.GamePort)
        {
            if (!_transport.StartHost(port)) return false;
            _salt = PasswordProof.RandomBytes(16);
            _passwordKey = string.IsNullOrEmpty(password) ? null : PasswordProof.Key(_salt, password);
            Lobby.Players.Clear();
            Lobby.Map = NetMaps.LanMap(mapKey);
            Lobby.Locked = _passwordKey != null;
            Lobby.InMatch = false;
            var me = new LobbyPlayer
            {
                Id = LobbyState.HostId, Name = Names.Clean(name, NetConst.NameMax), Hero = heroKey ?? "", Team = 0, Ready = true,
                Uid = Names.Clean(uid, NetConst.UidMax), Group = Names.Clean(group, NetConst.GroupMax),
            };
            Lobby.RoomName = me.Name;          // UI shows "Room of <name>" from its loc table (SPEC 11.3.1)
            Lobby.Players.Add(me);
            Changed?.Invoke();
            return true;
        }

        public void Close()
        {
            foreach (var p in _peers.Values) _transport.Disconnect(p.Connection);
            _peers.Clear();
            _inboxBySeat.Clear();
            _transport.Stop();
            Lobby.Players.Clear();
            Lobby.InMatch = false;
            _roster.Clear();
            Source = null;
        }

        public BeaconData Beacon(Platform pf)
        {
            var ids = new string[Lobby.Players.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = Lobby.Players[i].Uid;
            return BeaconData.ForHost(Lobby.RoomName, Lobby.Map, Lobby.Players.Count, pf, Lobby.Locked, ids);
        }

        public void SetMe(string hero, int team, bool ready) => ApplySetMe(Lobby.Find(LobbyState.HostId), hero, team, ready, null);

        public void SetHostMic(byte mic)
        {
            var me = Lobby.Find(LobbyState.HostId);
            if (me == null || me.Mic == mic) return;
            me.Mic = mic;
            PushLobby();
        }

        public void SetDifficulty(Difficulty d)
        {
            Lobby.Difficulty = d;
            PushLobby();
        }

        /// <summary>SPEC 11.4.1-11.4.2: only the host starts; the roster and request are final.</summary>
        public IReadOnlyList<SeatInfo> StartMatch(Difficulty difficulty, int seed)
        {
            Lobby.Difficulty = difficulty;
            _roster.Clear();
            _roster.AddRange(RosterBuilder.Build(Lobby.Players, difficulty, seed));
            Request = new MatchRequest
            {
                MapKey = Lobby.Map, Mode = NetMaps.ModeFor(Lobby.Map), Difficulty = difficulty, Seed = seed, Online = true,
                HeroKey = Lobby.Find(LobbyState.HostId)?.Hero ?? "alp",
            };
            int ally = 0, foe = 0;
            foreach (var s in _roster) if (!s.IsHuman) { if (s.Team == 0) ally++; else foe++; }
            Request.AllyBots = ally; Request.FoeBots = foe;
            Lobby.InMatch = true;
            _snapSeq = 0;
            _history.Clear();
            _craters.Clear();
            _inboxBySeat.Clear();
            foreach (var p in Lobby.Players) p.Loaded = p.Id == LobbyState.HostId ? p.Loaded : false;
            foreach (var peer in _peers.Values)
            {
                if (peer.Player == null) continue;
                peer.Inbox.Reset();
                _inboxBySeat[peer.Player.Seat] = peer.Inbox;
            }
            _loadDeadline = _now + NetConst.LoadWaitSeconds;
            _w.Reset();
            Messages.WriteStart(_w, Request, _roster, 0f);
            Broadcast(NetChannel.Reliable, _w);
            PushLobby();
            MatchStarting?.Invoke(Request, _roster);
            return _roster;
        }

        /// <summary>Back to the lobby after a match (beacon resumes).</summary>
        public void EndMatch()
        {
            Lobby.InMatch = false;
            foreach (var p in Lobby.Players) { p.Seat = -1; p.Loaded = false; }
            _roster.Clear();
            Source = null;
            PushLobby();
        }

        public void ReportHostLoaded()
        {
            var me = Lobby.Find(LobbyState.HostId);
            if (me != null) me.Loaded = true;
            PushLobby();
        }

        /// <summary>SPEC 11.4.2: everyone loaded, or the 25 s wait is over.</summary>
        public bool ReadyToSimulate
        {
            get
            {
                if (!Lobby.InMatch) return false;
                if (_now >= _loadDeadline) return true;
                foreach (var p in Lobby.Players) if (!p.Loaded) return false;
                return true;
            }
        }

        public bool TryGetRemoteCommand(int seat, out PlayerCommand cmd)
        {
            if (_inboxBySeat.TryGetValue(seat, out var inbox)) return inbox.TryTake(out cmd);
            cmd = default;
            return false;
        }

        // ---- loop ---------------------------------------------------------------------------------------------

        public void Update(float now)
        {
            _now = now;
            _events.Clear();
            _transport.Poll(_events);
            foreach (var e in _events)
            {
                switch (e.Type)
                {
                    case NetEventType.Connected: OnConnected(e.Connection); break;
                    case NetEventType.Disconnected: OnDisconnected(e.Connection); break;
                    case NetEventType.Data:
                        if (_peers.TryGetValue(e.Connection, out var peer))
                        {
                            try { OnData(peer, e.Data, e.Length); }
                            catch (NetFormatException) { }   // malformed packet from the LAN: drop it
                        }
                        break;
                }
            }
            List<int> kick = null;
            foreach (var p in _peers.Values)
                if (p.KickAt >= 0f && now >= p.KickAt) (kick ??= new List<int>()).Add(p.Connection);
            if (kick != null) foreach (var c in kick) { _transport.Disconnect(c); _peers.Remove(c); }
        }

        void OnConnected(int conn)
        {
            if (_peers.ContainsKey(conn)) return;       // some transports report a connection twice
            var peer = new Peer { Connection = conn, Nonce = PasswordProof.RandomBytes(16) };
            _peers[conn] = peer;
            _w.Reset();
            new ChallengeData { Protocol = NetConst.Protocol, Locked = _passwordKey != null, Salt = _salt, Nonce = peer.Nonce }.Write(_w);
            Send(conn, NetChannel.Reliable, _w);
        }

        void OnDisconnected(int conn)
        {
            if (!_peers.TryGetValue(conn, out var peer)) return;
            _peers.Remove(conn);
            var p = peer.Player;
            if (p == null) return;
            Lobby.Players.Remove(p);
            if (Lobby.InMatch && p.Seat >= 0)
            {
                // SPEC 11.4.3: the seat becomes a bot with the room's difficulty [FIX 19.5.1].
                for (int i = 0; i < _roster.Count; i++)
                {
                    if (_roster[i].Seat != p.Seat) continue;
                    var s = _roster[i];
                    s.IsHuman = false; s.ClientId = 0; s.BotDifficulty = Difficulty.Replacement;
                    _roster[i] = s;
                }
                _inboxBySeat.Remove(p.Seat);
                SeatLeft?.Invoke(p.Seat);
                QueueAnnouncement(NetLoc.PlayerLeft, -1);
                Announce?.Invoke(NetLoc.PlayerLeft, -1);
            }
            PushLobby();
        }

        void OnData(Peer peer, byte[] data, int length)
        {
            var r = new ByteReader(data, 0, length);
            var type = (MsgType)r.U8();
            if (peer.Player == null)
            {
                if (type == MsgType.Hello && peer.KickAt < 0f) OnHello(peer, HelloData.Read(ref r));
                return;
            }
            switch (type)
            {
                case MsgType.Command:
                    peer.Inbox.Read(ref r);
                    break;
                case MsgType.SetMe:
                {
                    string hero = r.Str(32);
                    int team = r.U8();
                    bool ready = r.Bool();
                    ApplySetMe(peer.Player, hero, team, ready, peer);
                    break;
                }
                case MsgType.Loaded:
                    peer.Player.Loaded = true;
                    PushLobby();
                    break;
                case MsgType.MicState:
                    peer.Player.Mic = (byte)Math.Min(2, (int)r.U8());
                    PushLobby();
                    break;
                case MsgType.Voice:
                {
                    var f = Messages.ReadVoice(ref r);
                    f.Talker = peer.Player.Id;      // never trust the sender's claim
                    VoiceReceived?.Invoke(f);
                    break;
                }
            }
        }

        void OnHello(Peer peer, HelloData h)
        {
            int botSeat = Lobby.InMatch && AllowJoinInProgress ? RosterBuilder.BotSeatFor(_roster, 0) : -1;
            var gate = new RoomGate
            {
                Platform = _platform, PasswordKey = _passwordKey, Nonce = peer.Nonce, InMatch = Lobby.InMatch,
                JoinInProgress = botSeat >= 0, Players = Lobby.Players.Count,
            };
            string refusal = Admission.Check(h, gate);
            if (refusal != null)
            {
                _w.Reset();
                Messages.WriteRefuse(_w, refusal, true);
                Send(peer.Connection, NetChannel.Reliable, _w);
                peer.KickAt = _now + 0.5f;
                return;
            }

            var teams = new List<int>(); var groups = new List<string>();
            foreach (var p in Lobby.Players) { teams.Add(p.Team); groups.Add(p.Group); }
            var player = new LobbyPlayer
            {
                Id = _nextId++, Name = h.Name.Length > 0 ? h.Name : "?", Hero = h.Hero ?? "", Uid = h.Uid, Group = h.Group,
                Team = TeamAssign.For(h.Group, teams, groups, MatchRules.TeamSize),
            };
            peer.Player = player;
            Lobby.Players.Add(player);
            _w.Reset();
            Messages.WriteWelcome(_w, player.Id);
            Send(peer.Connection, NetChannel.Reliable, _w);

            if (Lobby.InMatch) JoinRunningMatch(peer);
            PushLobby();
        }

        /// <summary>
        /// Join in progress: the newcomer takes over a bot seat (own team first), gets the start message with the
        /// current match time, the dig list, and full snapshots until it acknowledges one.
        /// </summary>
        void JoinRunningMatch(Peer peer)
        {
            var p = peer.Player;
            int seat = RosterBuilder.BotSeatFor(_roster, p.Team);
            for (int i = 0; i < _roster.Count; i++)
            {
                if (_roster[i].Seat != seat) continue;
                var s = _roster[i];
                s.IsHuman = true; s.ClientId = p.Id; s.Name = p.Name;
                _roster[i] = s;
                p.Team = s.Team;
                p.Hero = s.HeroKey;
            }
            p.Seat = seat;
            p.Loaded = true;            // the host is already simulating; nobody waits for a late joiner
            peer.Inbox.Reset();
            _inboxBySeat[seat] = peer.Inbox;

            _w.Reset();
            Messages.WriteStart(_w, Request, _roster, Source != null ? MatchTimeGuess() : 0f);
            Send(peer.Connection, NetChannel.Reliable, _w);
            for (int i = 0; i < _craters.Count; i += 64)
            {
                _w.Reset();
                Messages.WriteCraters(_w, _craters, i, Math.Min(64, _craters.Count - i));
                Send(peer.Connection, NetChannel.Reliable, _w);
            }
            SeatJoined?.Invoke(seat);
        }

        float MatchTimeGuess()
        {
            var f = _history.Find(_snapSeq);
            return f != null ? f.Time : 0f;
        }

        void ApplySetMe(LobbyPlayer p, string hero, int team, bool ready, Peer from)
        {
            if (p == null) return;
            if (Lobby.InMatch) return;     // hero changes in a match go through the match rules
            if (team != p.Team && (team == 0 || team == 1))
            {
                // A group switches sides together; a full side is refused (SPEC 11.3.6).
                var movers = new List<LobbyPlayer>();
                foreach (var o in Lobby.Players)
                    if (o == p || (p.Group.Length > 0 && o.Group == p.Group && o.Team == p.Team)) movers.Add(o);
                if (Lobby.TeamCount(team) + movers.Count > MatchRules.TeamSize)
                {
                    if (from != null)
                    {
                        _w.Reset();
                        Messages.WriteRefuse(_w, NetLoc.RefusedTeamFull, false);
                        Send(from.Connection, NetChannel.Reliable, _w);
                    }
                }
                else foreach (var o in movers) o.Team = team;
            }
            if (!string.IsNullOrEmpty(hero) && HeroCatalog.Get(hero) != null) p.Hero = hero;
            p.Ready = ready;
            PushLobby();
        }

        // ---- match traffic -------------------------------------------------------------------------------------

        public void QueueFx(in FxCue c) { if (Lobby.InMatch) { Messages.WriteFx(_batch, c); FlushIfLarge(); } }
        public void QueueSound(in SoundCue c) { if (Lobby.InMatch) { Messages.WriteSound(_batch, c); FlushIfLarge(); } }
        public void QueueKill(in KillReport k) { if (Lobby.InMatch) { Messages.WriteKill(_batch, k); FlushIfLarge(); } }
        public void QueueMatchEnd(int winner) { if (Lobby.InMatch) Messages.WriteMatchEnd(_batch, winner); FlushEvents(); }
        public void QueueAnnouncement(string key, int team) { if (Lobby.InMatch) Messages.WriteAnnouncement(_batch, key, team); }
        public void QueueAbility(in AbilityReport a) { if (Lobby.InMatch) { Messages.WriteAbility(_batch, a); FlushIfLarge(); } }

        public void QueueCrater(in CraterInfo c)
        {
            if (!Lobby.InMatch) return;
            _craters.Add(c);
            Messages.WriteCrater(_batch, c);
            FlushIfLarge();
        }

        /// <summary>Hit confirm goes only to the devices of the shooter and the victim (SPEC 11.5).</summary>
        public void QueueHit(in HitEvent h)
        {
            if (!Lobby.InMatch) return;
            foreach (var peer in _peers.Values)
            {
                var p = peer.Player;
                if (p == null || p.Seat < 0 || (p.Seat != h.SourceIndex && p.Seat != h.TargetIndex)) continue;
                Messages.WriteHit(peer.Hits, h);
            }
        }

        void FlushIfLarge()
        {
            if (_batch.Length > 1000) FlushEvents();
        }

        /// <summary>Sends the pending event batch (shared items, then each peer's own hits).</summary>
        public void FlushEvents()
        {
            foreach (var peer in _peers.Values)
            {
                if (peer.Player == null) continue;
                if (_batch.Length == 0 && peer.Hits.Length == 0) continue;
                _w.Reset();
                _w.U8((byte)MsgType.Events);
                if (_batch.Length > 0) _w.Bytes(_batch.Buffer, 0, _batch.Length);
                if (peer.Hits.Length > 0) _w.Bytes(peer.Hits.Buffer, 0, peer.Hits.Length);
                peer.Hits.Reset();
                Send(peer.Connection, NetChannel.Reliable, _w);
            }
            _batch.Reset();
        }

        /// <summary>
        /// One snapshot tick (call at 15 Hz while simulating): capture every unit, then send each client a delta
        /// against the newest frame it acknowledged; stats every 8th snapshot; the event batch rides along.
        /// </summary>
        public void SendSnapshot(float matchTime)
        {
            var src = Source;
            if (src == null || !Lobby.InMatch) return;
            var f = _history.Slot(++_snapSeq);
            int count = Math.Min(src.SeatCount, 255);
            f.EnsureUnits(count);
            for (int i = 0; i < count; i++) SnapshotCodec.Quantize(src.CaptureUnit(i), f.Units, i * SnapshotCodec.Fields);
            f.Objective = src.CaptureObjective();
            f.Time = matchTime;
            if (src is IEntityReplicaSource ents)
            {
                f.HasEntities = true;
                ents.CaptureProjectiles(f.Projectiles);
                ents.CaptureSummons(f.Summons);
            }
            else { f.HasEntities = false; f.Projectiles.Clear(); f.Summons.Clear(); }

            foreach (var peer in _peers.Values)
            {
                if (peer.Player == null) continue;
                var baseline = _history.Find(peer.Inbox.SnapshotAck);
                if (baseline != null && _snapSeq - baseline.Seq >= NetConst.SnapshotHistory - 1) baseline = null;
                _w.Reset();
                SnapshotCodec.Write(_w, f, baseline, peer.Inbox.AckSequence);
                Send(peer.Connection, NetChannel.Unreliable, _w);
            }
            if (_snapSeq % NetConst.StatsEverySnapshots == 0) SendStats();
            FlushEvents();
        }

        public void SendStats()
        {
            if (Source == null) return;
            _w.Reset();
            Messages.WriteStats(_w, Source);
            Broadcast(NetChannel.Reliable, _w);
        }

        // ---- voice --------------------------------------------------------------------------------------------

        /// <summary>Relays one voice frame to one listener (the router decided who hears it).</summary>
        public void SendVoice(ulong listener, in Messages.VoiceFrame f, bool flat)
        {
            foreach (var peer in _peers.Values)
            {
                if (peer.Player == null || peer.Player.Id != listener) continue;
                _w.Reset();
                Messages.WriteVoice(_w, f.Talker, flat, f.Seq, f.Codec, f.Data, 0, f.Data.Length);
                Send(peer.Connection, NetChannel.Voice, _w);
                return;
            }
        }

        // ---- helpers ------------------------------------------------------------------------------------------

        void PushLobby()
        {
            _w.Reset();
            Lobby.Write(_w);
            Broadcast(NetChannel.Reliable, _w);
            Changed?.Invoke();
        }

        void Broadcast(NetChannel ch, ByteWriter w)
        {
            foreach (var peer in _peers.Values) if (peer.Player != null) _transport.Send(peer.Connection, ch, w.Buffer, w.Length);
        }

        void Send(int conn, NetChannel ch, ByteWriter w) => _transport.Send(conn, ch, w.Buffer, w.Length);
    }
}
