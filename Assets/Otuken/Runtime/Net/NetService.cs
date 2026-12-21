using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// LAN play for Unity (SPEC 11): implements <see cref="INetBridge"/> and <see cref="ILobbyService"/> on top of
    /// <see cref="HostSession"/> / <see cref="ClientSession"/> over Unity Transport, the UDP room beacon and the
    /// voice relay. App adds it once (DontDestroyOnLoad) and registers it; offline it reports Role = Offline.
    /// Time comes from <see cref="Time.realtimeSinceStartup"/>; global time scale is never touched.
    /// </summary>
    public sealed class NetService : MonoBehaviour, INetBridge, ILobbyService
    {
        /// <summary>Transport factory; tests and single-device checks can swap in a loopback transport.</summary>
        public Func<INetTransport> TransportFactory = () => new UtpTransport();
        public ushort GamePort = NetConst.GamePort;
        public string GroupTag = "";
        /// <summary>Listen for room beacons whenever this device is not in a room.</summary>
        public bool AutoBrowse = true;
        float _nextBrowseTry;

        HostSession _host;
        ClientSession _client;
        INetTransport _transport;
        readonly LanBeacon _beacon = new LanBeacon();
        RoomBrowser _browser;
        readonly List<SeatInfo> _seats = new List<SeatInfo>(10);
        readonly EventSink _sink = new EventSink();
        IMatchEvents _events;
        Platform _platform;
        int _fixedTicks;
        bool _browsing;

        public VoiceChat Voice { get; private set; }

        // ---- INetBridge -----------------------------------------------------------------------------------------

        public NetRole Role => _host != null ? NetRole.Host : _client != null && _client.Phase == ClientSession.State.InRoom ? NetRole.Client : NetRole.Offline;
        public bool IsAuthority => Role != NetRole.Client;
        public int LocalSeat => _host != null ? _host.LocalSeat : _client != null ? _client.LocalSeat : 0;
        public IReadOnlyList<SeatInfo> Roster => _host != null ? _host.Roster : _client != null ? _client.Roster : (IReadOnlyList<SeatInfo>)Array.Empty<SeatInfo>();

        public event Action<int> SeatLeft;
        public event Action<int> SeatJoined;
        public event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting;

        public void SubmitLocalCommand(PlayerCommand cmd) => _client?.SubmitCommand(cmd);

        public bool TryGetRemoteCommand(int seat, out PlayerCommand cmd)
        {
            if (_host != null) return _host.TryGetRemoteCommand(seat, out cmd);
            cmd = default;
            return false;
        }

        public void ReportLoaded()
        {
            _host?.ReportHostLoaded();
            _client?.ReportLoaded();
        }

        /// <summary>Host: every peer loaded or the 25 s wait passed (SPEC 11.4.2). App starts the sim on this.</summary>
        public bool ReadyToSimulate => _host == null || _host.ReadyToSimulate;

        // ---- ILobbyService --------------------------------------------------------------------------------------

        public bool InRoom => _host != null || (_client != null && _client.Phase == ClientSession.State.InRoom);
        public bool IsHost => _host != null;
        public string RoomName => Lobby?.RoomName ?? "";
        public IReadOnlyList<SeatInfo> Seats => _seats;
        /// <summary>This device's entry in <see cref="Seats"/> (lobby index); INetBridge.LocalSeat is the match seat.</summary>
        int ILobbyService.LocalSeat => InRoom && Lobby != null ? Lobby.IndexOf(MyPlayerId) : -1;
        public IReadOnlyList<RoomInfo> DiscoveredRooms => _browser != null ? _browser.Rooms : (IReadOnlyList<RoomInfo>)Array.Empty<RoomInfo>();
        public event Action Changed;
        public event Action<string> Refused;

        internal LobbyState Lobby => _host != null ? _host.Lobby : _client?.Lobby;
        internal bool InMatch => Lobby != null && Lobby.InMatch;
        internal ulong MyPlayerId => _host != null ? LobbyState.HostId : _client?.MyId ?? 0;

        public void Host(string heroKey, string password, string mapKey)
        {
            Leave();
            _transport = TransportFactory();
            _host = new HostSession(_transport, _platform);
            _host.Changed += OnLobbyChanged;
            _host.SeatLeft += s => SeatLeft?.Invoke(s);
            _host.SeatJoined += s => SeatJoined?.Invoke(s);
            _host.MatchStarting += (r, roster) => MatchStarting?.Invoke(r, roster);
            _host.VoiceReceived += RouteVoice;
            _host.Announce += (k, t) => (_events as MatchEventHub)?.RaiseAnnouncement(k, t);
            ReadIdentity(out var name, out var uid);
            if (!_host.Open(name, uid, GroupTag, heroKey, password, mapKey, GamePort))
            {
                _host = null;
                _transport.Dispose();
                _transport = null;
                Refused?.Invoke(NetLoc.BindFailed);
                return;
            }
            StopBrowsing();
            _beacon.StartBroadcast();
            Voice?.OnRoomChanged();
        }

        public void Join(string address, string password)
        {
            Leave();
            _transport = TransportFactory();
            _client = new ClientSession(_transport, _platform) { Sink = _sink };
            _sink.Client = _client;
            _client.Changed += OnLobbyChanged;
            _client.Refused += k => Refused?.Invoke(k);
            _client.MatchStarting += (r, roster) => MatchStarting?.Invoke(r, roster);
            _client.HostLeft += OnHostLeft;
            _client.VoiceReceived += f => Voice?.Receive(f);
            ReadIdentity(out var name, out var uid);
            string hero = Services.TryGet<ISettingsService>(out var st) ? st.Current.Hero : "alp";
            if (!_client.Join(address, password, name, uid, GroupTag, hero, Now, GamePort)) { DropClient(); return; }
        }

        public void Leave()
        {
            if (_host != null) { _host.Close(); _host = null; }
            if (_client != null) DropClient();
            _transport?.Dispose();
            _transport = null;
            _beacon.StopBroadcast();
            _seats.Clear();
            Voice?.OnRoomChanged();
            Changed?.Invoke();
        }

        void DropClient()
        {
            _client.Leave();
            _client = null;
            _sink.Client = null;
        }

        public void SetMe(string heroKey, int team, bool ready)
        {
            _host?.SetMe(heroKey, team, ready);
            _client?.SetMe(heroKey, team, ready);
        }

        public void StartMatch(Difficulty botDifficulty)
        {
            if (_host == null || _host.Lobby.InMatch) return;
            _beacon.StopBroadcast();                       // no beacon during a match (SPEC 11.2.1)
            _fixedTicks = 0;
            _host.StartMatch(botDifficulty, Environment.TickCount);
        }

        /// <summary>Host: the match is over and everyone is back in the room.</summary>
        public void ReturnToLobby()
        {
            if (_host == null) return;
            _host.EndMatch();
            _beacon.StartBroadcast();
        }

        /// <summary>Listen for room beacons (the PLAY/LAN page calls this while it is open).</summary>
        public void StartBrowsing()
        {
            _browsing = _beacon.StartListen();
        }

        public void StopBrowsing()
        {
            _beacon.StopListen();
            _browsing = false;
            _browser?.Clear();
        }

        /// <summary>Which discovered room a friend's uid is in (SPEC 11.2.3), or null.</summary>
        public string RoomOfFriend(string uid) => _browser?.RoomOf(uid);

        internal void SetMicState(byte mic)
        {
            _host?.SetHostMic(mic);
            _client?.SetMic(mic);
        }

        // ---- Unity loop -----------------------------------------------------------------------------------------

        static float Now => Time.realtimeSinceStartup;

        void Awake()
        {
            _platform = Services.TryGet<ISettingsService>(out var st) ? (st.IsMobile ? Platform.Mobile : Platform.Pc)
                : (Application.isMobilePlatform ? Platform.Mobile : Platform.Pc);
            _browser = new RoomBrowser(_platform);
            Voice = GetComponent<VoiceChat>();
            if (Voice == null) Voice = gameObject.AddComponent<VoiceChat>();
            Voice.Bind(this);
        }

        void Start() => ApplyCommandLine();

        void OnDestroy()
        {
            Leave();
            _beacon.Dispose();
            Unhook();
        }

        void Update()
        {
            float now = Now;
            HookEvents();
            if (_host != null)
            {
                _host.Update(now);
                if (!_host.Lobby.InMatch)
                    _beacon.Tick(now, () => BeaconCodec.WriteBytes(_host.Beacon(_platform)));
            }
            if (_client != null)
            {
                _client.Update(now);
                if (_client != null)
                {
                    var target = Services.TryGet<IReplicaTarget>(out var t) ? t : null;
                    _client.Target = target;
                    _sink.Target = target;
                    if (target != null && _client.PendingCraters.Count > 0)
                    {
                        foreach (var c in _client.PendingCraters) target.ApplyCrater(c);
                        _client.PendingCraters.Clear();
                    }
                }
            }
            // Out of a room the device always listens for beacons, so DiscoveredRooms is live for the UI;
            // in a room it stops (and never lists its own beacon).
            if (AutoBrowse)
            {
                if (!InRoom && !_browsing && now >= _nextBrowseTry) { StartBrowsing(); _nextBrowseTry = now + 5f; }
                else if (InRoom && _browsing) StopBrowsing();
            }
            if (_browsing && _browser != null)
            {
                _beacon.Poll(_browser, now);
                if (_browser.ConsumeChanged()) Changed?.Invoke();
            }
        }

        void FixedUpdate()
        {
            if (_host == null || !_host.Lobby.InMatch) return;
            if (++_fixedTicks % NetConst.TicksPerSnapshot != 0) return;
            _host.Source = Services.TryGet<IReplicaSource>(out var src) ? src : null;
            float time = Services.TryGet<IMatchView>(out var view) ? view.Time : 0f;
            _host.SendSnapshot(time);
        }

        // ---- events -----------------------------------------------------------------------------------------

        void HookEvents()
        {
            if (_events != null) return;
            if (!Services.TryGet(out _events)) return;
            _events.FxRequested += OnFx;
            _events.SoundRequested += OnSound;
            _events.CraterDug += OnCrater;
            _events.Killed += OnKilled;
            _events.Hit += OnHit;
            _events.AbilityUsed += OnAbility;
            _events.MatchEnded += OnMatchEnded;
            _sink.Hub = _events as MatchEventHub;
        }

        void Unhook()
        {
            if (_events == null) return;
            _events.FxRequested -= OnFx;
            _events.SoundRequested -= OnSound;
            _events.CraterDug -= OnCrater;
            _events.Killed -= OnKilled;
            _events.Hit -= OnHit;
            _events.AbilityUsed -= OnAbility;
            _events.MatchEnded -= OnMatchEnded;
            _events = null;
        }

        // Only the host forwards: on clients these events are the replicated ones being replayed.
        void OnFx(FxCue c) { if (_host != null) _host.QueueFx(c); }
        void OnSound(SoundCue c) { if (_host != null) _host.QueueSound(c); }
        void OnCrater(CraterInfo c) { if (_host != null) _host.QueueCrater(c); }
        void OnKilled(KillReport k) { if (_host != null) _host.QueueKill(k); }
        void OnHit(HitEvent h) { if (_host != null) _host.QueueHit(h); }
        void OnAbility(AbilityReport a) { if (_host != null) _host.QueueAbility(a); }

        void OnMatchEnded(IMatchView m, int winner)
        {
            if (_host == null) return;
            _host.Source = m as IReplicaSource ?? _host.Source;
            _host.SendStats();              // final stats (SPEC 11.5: at match end)
            _host.QueueMatchEnd(winner);
        }

        void OnLobbyChanged()
        {
            Lobby?.FillSeats(_seats);
            Voice?.OnRoomChanged();
            Changed?.Invoke();
        }

        void OnHostLeft()
        {
            _client = null;
            _sink.Client = null;
            _transport?.Dispose();
            _transport = null;
            _seats.Clear();
            Changed?.Invoke();
        }

        // ---- voice relay (host) ------------------------------------------------------------------------------

        /// <summary>Host: the local microphone produced a frame; route it like a remote one.</summary>
        internal void SendLocalVoice(ushort seq, byte codec, byte[] data, int count)
        {
            if (_client != null) { _client.SendVoice(seq, codec, data, count); return; }
            if (_host == null) return;
            var copy = new byte[count];
            Buffer.BlockCopy(data, 0, copy, 0, count);
            RouteVoice(new Messages.VoiceFrame { Talker = LobbyState.HostId, Seq = seq, Codec = codec, Data = copy });
        }

        /// <summary>SPEC 12.1-12.2: the host relays each frame to the listeners in range (or in the group).</summary>
        void RouteVoice(Messages.VoiceFrame f)
        {
            var lobby = _host?.Lobby;
            var talker = lobby?.Find(f.Talker);
            if (talker == null || talker.Mic == 0) return;
            IReplicaSource src = null;
            bool inMatch = lobby.InMatch && Services.TryGet(out src);
            UnitSnapshot ts = default;
            if (inMatch && talker.Seat >= 0 && talker.Seat < src.SeatCount) ts = src.CaptureUnit(talker.Seat);
            foreach (var p in lobby.Players)
            {
                if (p == talker) continue;
                bool sameGroup = p.Group.Length > 0 && p.Group == talker.Group;
                VoiceRoute route;
                if (!inMatch || talker.Seat < 0 || p.Seat < 0 || p.Seat >= src.SeatCount) route = inMatch && !sameGroup ? VoiceRoute.None : VoiceRoute.Flat;
                else
                {
                    var ls = src.CaptureUnit(p.Seat);
                    route = VoiceRouting.Route(true, sameGroup, ts.X, ts.Z, ls.X, ls.Z);
                }
                if (route == VoiceRoute.None) continue;
                bool flat = route == VoiceRoute.Flat;
                if (p.Id == LobbyState.HostId) Voice?.Receive(new Messages.VoiceFrame { Talker = f.Talker, Flat = flat, Seq = f.Seq, Codec = f.Codec, Data = f.Data });
                else _host.SendVoice(p.Id, f, flat);
            }
        }

        /// <summary>Seat in the match (or index in the lobby) to player id; 0 for bots.</summary>
        internal ulong PlayerIdForSeat(int seat)
        {
            var lobby = Lobby;
            if (lobby == null) return 0;
            if (lobby.InMatch)
            {
                foreach (var s in Roster) if (s.Seat == seat) return s.IsHuman ? s.ClientId : 0;
                return 0;
            }
            return seat >= 0 && seat < lobby.Players.Count ? lobby.Players[seat].Id : 0;
        }

        internal int SeatForPlayer(ulong id)
        {
            foreach (var s in Roster) if (s.IsHuman && s.ClientId == id) return s.Seat;
            return -1;
        }

        // ---- misc -------------------------------------------------------------------------------------------

        void ReadIdentity(out string name, out string uid)
        {
            name = "Player"; uid = "";
            if (Services.TryGet<ISettingsService>(out var st) && st.Current != null)
            {
                if (!string.IsNullOrEmpty(st.Current.PlayerName)) name = st.Current.PlayerName;
                uid = st.Current.PlayerId ?? "";
            }
        }

        /// <summary>SPEC 11.5.7 self-test switches: -net=host | -net=join:&lt;addr&gt; | -net=browse, -platform=pc|mobile.</summary>
        void ApplyCommandLine()
        {
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a == "-platform=mobile") { _platform = Platform.Mobile; _browser = new RoomBrowser(_platform); }
                else if (a == "-platform=pc") { _platform = Platform.Pc; _browser = new RoomBrowser(_platform); }
                else if (a == "-group") GroupTag = "selftest";
            }
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (!a.StartsWith("-net=", StringComparison.Ordinal)) continue;
                string v = a.Substring(5);
                string hero = Services.TryGet<ISettingsService>(out var st) ? st.Current.Hero : "alp";
                string map = st != null ? st.Current.Map : "otuken";
                if (v == "host") Host(hero, "", map);
                else if (v == "browse") StartBrowsing();
                else if (v.StartsWith("join:", StringComparison.Ordinal)) Join(v.Substring(5), "");
            }
        }

        /// <summary>Turns replicated reliable events into IReplicaTarget calls (client).</summary>
        sealed class EventSink : Messages.IEventSink
        {
            public ClientSession Client;
            public IReplicaTarget Target;
            public MatchEventHub Hub;

            public void Fx(FxCue c) => Target?.ApplyEvent(c);
            public void Sound(SoundCue c) => Target?.ApplyEvent(c);
            public void Crater(CraterInfo c)
            {
                if (Target != null) Target.ApplyCrater(c);
                else Client?.PendingCraters.Add(c);       // the map is still loading: dig when it exists
            }
            public void Kill(KillReport k) => Target?.ApplyKill(k);
            public void Hit(HitEvent h) => Hub?.RaiseHit(h);           // host-confirmed feedback (ARCH 8)
            public void MatchEnd(int winner) => Target?.ApplyMatchEnd(winner);
            public void Announcement(string key, int team) => Hub?.RaiseAnnouncement(key, team);
            public void Ability(AbilityReport a)
            {
                if (Target is IEventReplicaTarget t) t.ApplyAbility(a);
                else Hub?.RaiseAbilityUsed(a);
            }
        }
    }
}
