using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// A client of a LAN room: answers the host's challenge, mirrors the lobby, sends commands every tick and
    /// applies snapshots and events to Gameplay's <see cref="IReplicaTarget"/>. Pure C# over
    /// <see cref="INetTransport"/>.
    /// </summary>
    public sealed class ClientSession
    {
        public enum State { Idle, Connecting, Joining, InRoom }

        readonly INetTransport _transport;
        readonly Platform _platform;
        readonly List<NetEvent> _events = new List<NetEvent>(64);
        readonly ByteWriter _w = new ByteWriter(512);
        readonly CommandOutbox _outbox = new CommandOutbox();
        readonly SnapshotHistory _history = new SnapshotHistory();
        readonly List<SeatInfo> _roster = new List<SeatInfo>(10);
        int _conn;
        uint _newestSnapshot;
        float _now, _connectDeadline;
        string _password;
        HelloData _hello;
        bool _hostLeftRaised;

        public State Phase { get; private set; }
        public ulong MyId { get; private set; }
        public LobbyState Lobby { get; } = new LobbyState();
        public IReadOnlyList<SeatInfo> Roster => _roster;
        public MatchRequest Request { get; private set; }
        public float JoinMatchTime { get; private set; }
        public int LocalSeat
        {
            get
            {
                foreach (var s in _roster) if (s.IsHuman && s.ClientId == MyId) return s.Seat;
                return -1;
            }
        }
        public uint NewestSnapshot => _newestSnapshot;
        /// <summary>Craters dug before this client joined a running match (apply once the map exists).</summary>
        public readonly List<CraterInfo> PendingCraters = new List<CraterInfo>();

        /// <summary>Gameplay's apply side; set while a match runs. Snapshots before that are kept as baselines only.</summary>
        public IReplicaTarget Target;
        /// <summary>Receives reliable events (FX, sounds, craters, kills, hits, match end).</summary>
        public Messages.IEventSink Sink;

        public event Action Changed;
        public event Action<string> Refused;
        public event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting;
        public event Action HostLeft;
        public event Action<Messages.VoiceFrame> VoiceReceived;

        public ClientSession(INetTransport transport, Platform platform)
        {
            _transport = transport;
            _platform = platform;
        }

        public bool Join(string address, string password, string name, string uid, string group, string hero, float now, ushort port = NetConst.GamePort)
        {
            Leave();
            _now = now;
            _password = password ?? "";
            _hello = new HelloData
            {
                Protocol = NetConst.Protocol, Platform = _platform, Name = Names.Clean(name, NetConst.NameMax),
                Uid = Names.Clean(uid, NetConst.UidMax), Group = Names.Clean(group, NetConst.GroupMax), Hero = hero ?? "",
            };
            if (!_transport.Connect(ParseHost(address, ref port), port)) { Refused?.Invoke(NetLoc.ConnectFailed); return false; }
            Phase = State.Connecting;
            _connectDeadline = now + NetConst.ConnectTimeout;
            _hostLeftRaised = false;
            return true;
        }

        /// <summary>"192.168.1.5" or "192.168.1.5:27615".</summary>
        static string ParseHost(string address, ref ushort port)
        {
            address = (address ?? "").Trim();
            int colon = address.LastIndexOf(':');
            if (colon > 0 && address.IndexOf(':') == colon && ushort.TryParse(address.Substring(colon + 1), out var p))
            {
                port = p;
                return address.Substring(0, colon);
            }
            return address;
        }

        public void Leave()
        {
            if (_conn != 0) _transport.Disconnect(_conn);
            _transport.Stop();
            _conn = 0;
            Phase = State.Idle;
            MyId = 0;
            Lobby.Players.Clear();
            _roster.Clear();
            _history.Clear();
            _newestSnapshot = 0;
            _outbox.Reset();
            PendingCraters.Clear();
            Target = null;
        }

        public void SetMe(string hero, int team, bool ready)
        {
            if (Phase != State.InRoom) return;
            _w.Reset();
            Messages.WriteSetMe(_w, hero, team, ready);
            Send(NetChannel.Reliable);
        }

        public void SetMic(byte mic)
        {
            if (Phase != State.InRoom) return;
            _w.Reset();
            Messages.WriteMic(_w, mic);
            Send(NetChannel.Reliable);
        }

        public void ReportLoaded()
        {
            if (Phase != State.InRoom) return;
            _w.Reset();
            _w.U8((byte)MsgType.Loaded);
            Send(NetChannel.Reliable);
        }

        /// <summary>Queues and sends this tick's command (unreliable; unacknowledged presses ride along).</summary>
        public void SubmitCommand(PlayerCommand cmd)
        {
            if (Phase != State.InRoom) return;
            _outbox.Push(cmd);
            _w.Reset();
            _outbox.Write(_w, _newestSnapshot);
            Send(NetChannel.Unreliable);
        }

        public void SendVoice(ushort seq, byte codec, byte[] data, int count)
        {
            if (Phase != State.InRoom) return;
            _w.Reset();
            Messages.WriteVoice(_w, 0, false, seq, codec, data, 0, count);
            Send(NetChannel.Voice);
        }

        public void Update(float now)
        {
            _now = now;
            if (Phase == State.Idle) return;
            _events.Clear();
            _transport.Poll(_events);
            foreach (var e in _events)
            {
                switch (e.Type)
                {
                    case NetEventType.Connected:
                        _conn = e.Connection;
                        Phase = State.Joining;
                        break;
                    case NetEventType.Disconnected:
                        OnLost();
                        return;
                    case NetEventType.Data:
                        try { OnData(e.Data, e.Length); }
                        catch (NetFormatException) { }
                        break;
                }
            }
            if ((Phase == State.Connecting || Phase == State.Joining) && now > _connectDeadline)
            {
                Leave();
                Refused?.Invoke(NetLoc.ConnectFailed);
            }
        }

        void OnLost()
        {
            var was = Phase;
            Leave();
            if (was == State.InRoom)
            {
                if (_hostLeftRaised) return;
                _hostLeftRaised = true;
                HostLeft?.Invoke();               // SPEC 11.4.4: the match ends for everyone
                Refused?.Invoke(NetLoc.HostLeft);
            }
            else if (was != State.Idle) Refused?.Invoke(NetLoc.ConnectFailed);
        }

        void OnData(byte[] data, int length)
        {
            var r = new ByteReader(data, 0, length);
            var type = (MsgType)r.U8();
            switch (type)
            {
                case MsgType.Challenge:
                {
                    var c = ChallengeData.Read(ref r);
                    var h = _hello;
                    h.Proof = PasswordProof.Answer(c.Salt, _password, c.Nonce);
                    _w.Reset();
                    h.Write(_w);
                    Send(NetChannel.Reliable);
                    break;
                }
                case MsgType.Refuse:
                {
                    string key = r.Str(64);
                    bool fatal = r.Bool();
                    if (fatal) { Phase = State.Idle; _transport.Stop(); _conn = 0; }
                    Refused?.Invoke(key);
                    break;
                }
                case MsgType.Welcome:
                    MyId = r.VarU();
                    Phase = State.InRoom;
                    break;
                case MsgType.Lobby:
                    Lobby.Read(ref r);
                    Changed?.Invoke();
                    break;
                case MsgType.Start:
                {
                    var req = Messages.ReadStart(ref r, _roster, out float t);
                    var me = Lobby.Find(MyId);
                    if (me != null) req.HeroKey = me.Hero;
                    foreach (var s in _roster) if (s.ClientId == MyId && s.IsHuman) req.HeroKey = s.HeroKey;
                    Request = req;
                    JoinMatchTime = t;
                    _history.Clear();
                    _newestSnapshot = 0;
                    _outbox.Reset();
                    PendingCraters.Clear();
                    MatchStarting?.Invoke(req, _roster);
                    break;
                }
                case MsgType.Craters:
                    Messages.ReadCraters(ref r, PendingCraters);
                    break;
                case MsgType.Snapshot:
                    OnSnapshot(ref r);
                    break;
                case MsgType.Stats:
                    Messages.ReadStats(ref r, Target);
                    break;
                case MsgType.Events:
                    if (Sink != null) Messages.ReadEvents(ref r, Sink);
                    break;
                case MsgType.Voice:
                    VoiceReceived?.Invoke(Messages.ReadVoice(ref r));
                    break;
            }
        }

        void OnSnapshot(ref ByteReader r)
        {
            var res = SnapshotCodec.Read(ref r, _history, _newestSnapshot, out var f, out uint cmdAck);
            if (res != SnapshotCodec.ReadResult.Ok) return;
            _newestSnapshot = f.Seq;
            _outbox.Acknowledge(cmdAck);
            var t = Target;
            if (t == null) return;
            for (int i = 0; i < f.UnitCount; i++) t.ApplyUnit(i, SnapshotCodec.Dequantize(f.Units, i * SnapshotCodec.Fields), f.Time);
            if (f.Objective != null) t.ApplyObjective(f.Objective);
            if (f.HasEntities && t is IEntityReplicaTarget ents)
            {
                ents.ApplyProjectiles(f.Projectiles, f.Time);
                ents.ApplySummons(f.Summons, f.Time);
            }
        }

        public int PendingEdges => _outbox.PendingEdges;

        void Send(NetChannel ch)
        {
            if (_conn != 0) _transport.Send(_conn, ch, _w.Buffer, _w.Length);
        }
    }
}
