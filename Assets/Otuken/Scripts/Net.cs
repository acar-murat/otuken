using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Otuken
{
    public struct NetPlayerInfo
    {
        public int PeerId;
        public string Name, HeroKey, Uid, Group, Mic;
        public int Team;
        public bool Ready, IsLocal, IsBot;
    }

    public sealed class DiscoveredRoom
    {
        public string Ip, Name, MapKey;
        public int PlayerCount;
        public bool Locked;
        public float LastSeen;
        public List<string> Uids = new List<string>();
    }

    /// <summary>
    /// Host-authoritative UDP LAN/IP multiplayer and local network room discovery (ports 27615/27616),
    /// plus 12 kHz mu-law proximity voice chat relay (30 m range, group always hears).
    /// Ported from scripts/net.gd and scripts/voice.gd.
    /// </summary>
    public sealed class NetManager
    {
        public const int GamePort = 27615;
        public const int DiscoveryPort = 27616;
        public const int Protocol = 5;
        public const float VoiceRange = 30f;

        public enum RoleKind { None, Host, Client }

        public RoleKind Role { get; private set; } = RoleKind.None;
        public string RoomName = "", MapKey = "otuken", Password = "", StatusMsg = "";
        public bool Locked, InMatch;
        public int MyId { get; private set; } = 1;

        public readonly Dictionary<int, NetPlayerInfo> Players = new Dictionary<int, NetPlayerInfo>();
        public readonly Dictionary<string, DiscoveredRoom> Rooms = new Dictionary<string, DiscoveredRoom>();

        public Action<List<NetPlayerInfo>, string> OnStartMatch;
        public Action<int, byte[]> OnVoicePacket;
        public Action<string> OnDisconnected;

        UdpClient gameUdp, beaconOut, beaconIn;
        IPEndPoint hostEndpoint;
        readonly Dictionary<int, IPEndPoint> peerEndpoints = new Dictionary<int, IPEndPoint>();
        int nextPeerId = 2;
        float beaconTimer, snapTimer;

        public bool Active => Role != RoleKind.None;
        public bool IsHost => Role == RoleKind.Host;

        public static string Platform
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("OTUKEN_PLATFORM");
                if (env == "mobile" || env == "pc") return env;
                return Application.isMobilePlatform ? "mobile" : "pc";
            }
        }

        public bool HostRoom(string heroKey, string password = "", string map = "")
        {
            Leave();
            try
            {
                gameUdp = new UdpClient(GamePort);
                gameUdp.Client.Blocking = false;
                beaconOut = new UdpClient { EnableBroadcast = true };
            }
            catch (Exception ex)
            {
                StatusMsg = Loc.Tf("net_cant_host", ex.Message);
                Leave();
                return false;
            }

            Role = RoleKind.Host;
            MyId = 1;
            string myName = !string.IsNullOrEmpty(Settings.PlayerName) ? Settings.PlayerName : "Rider";
            RoomName = Loc.Tf("net_room_of", myName);
            MapKey = string.IsNullOrEmpty(map) ? Maps.Current : map;
            Password = (password ?? "").Trim();
            Locked = Password.Length > 0;
            StatusMsg = "";
            Players[1] = new NetPlayerInfo
            {
                PeerId = 1, Name = myName, HeroKey = heroKey, Team = 0,
                Ready = true, IsLocal = true, Uid = Settings.MyId(), Group = Settings.GroupLeader, Mic = Settings.VoiceMode
            };
            return true;
        }

        public bool JoinRoom(string address, string password = "")
        {
            Leave();
            try
            {
                if (!IPAddress.TryParse(address.Trim(), out var ip))
                {
                    var addrs = Dns.GetHostAddresses(address.Trim());
                    ip = addrs.Length > 0 ? addrs[0] : IPAddress.Loopback;
                }
                hostEndpoint = new IPEndPoint(ip, GamePort);
                gameUdp = new UdpClient(0);
                gameUdp.Client.Blocking = false;
            }
            catch
            {
                StatusMsg = Loc.T("net_failed");
                Leave();
                return false;
            }

            Role = RoleKind.Client;
            MyId = 0;
            StatusMsg = Loc.T("net_connecting");
            string myName = !string.IsNullOrEmpty(Settings.PlayerName) ? Settings.PlayerName : "Rider";
            var hello = new Dictionary<string, object>
            {
                ["t"] = "hello", ["name"] = myName, ["hero"] = Settings.LastHero,
                ["v"] = Protocol, ["pf"] = Platform, ["uid"] = Settings.MyId(),
                ["pwd"] = (password ?? "").Trim(), ["grp"] = Settings.GroupLeader
            };
            SendJson(hostEndpoint, hello);
            return true;
        }

        public void Leave()
        {
            try { gameUdp?.Close(); } catch { }
            try { beaconOut?.Close(); } catch { }
            gameUdp = null; beaconOut = null; hostEndpoint = null;
            peerEndpoints.Clear();
            Players.Clear();
            Role = RoleKind.None;
            InMatch = false;
            Locked = false;
            Password = "";
        }

        public void Browse(bool on)
        {
            if (on && beaconIn == null)
            {
                try
                {
                    beaconIn = new UdpClient();
                    beaconIn.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    beaconIn.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                    beaconIn.Client.Blocking = false;
                }
                catch { beaconIn = null; }
            }
            else if (!on && beaconIn != null)
            {
                try { beaconIn.Close(); } catch { }
                beaconIn = null;
                Rooms.Clear();
            }
        }

        public void SetMe(string heroKey, int team, bool ready)
        {
            if (IsHost && Players.TryGetValue(1, out var me))
            {
                me.HeroKey = heroKey;
                me.Team = Mathf.Clamp(team, 0, 1);
                me.Ready = ready;
                Players[1] = me;
                BroadcastLobby();
            }
            else if (Role == RoleKind.Client && hostEndpoint != null)
            {
                SendJson(hostEndpoint, new Dictionary<string, object> { ["t"] = "me", ["hero"] = heroKey, ["team"] = team, ["rdy"] = ready });
            }
        }

        public void HostStartMatch()
        {
            if (!IsHost || InMatch) return;
            InMatch = true;
            var roster = BuildMatchRoster();
            var listObj = new List<object>();
            foreach (var r in roster)
            {
                listObj.Add(new Dictionary<string, object>
                {
                    ["id"] = r.PeerId, ["name"] = r.Name, ["hero"] = r.HeroKey, ["team"] = r.Team, ["bot"] = r.IsBot
                });
            }
            var msg = new Dictionary<string, object> { ["t"] = "start", ["map"] = MapKey, ["roster"] = listObj };
            foreach (var ep in peerEndpoints.Values) SendJson(ep, msg);
            OnStartMatch?.Invoke(roster, MapKey);
        }

        List<NetPlayerInfo> BuildMatchRoster()
        {
            var roster = new List<NetPlayerInfo>();
            int c0 = 0, c1 = 0;
            foreach (var p in Players.Values)
            {
                var cp = p;
                cp.IsLocal = cp.PeerId == MyId;
                roster.Add(cp);
                if (cp.Team == 0) c0++; else c1++;
            }
            int seed = UnityEngine.Random.Range(0, 1000);
            int bi = 0;
            while (c0 < Match.TeamSize)
            {
                var h = HeroDb.Heroes[(seed + bi) % HeroDb.Heroes.Length];
                roster.Add(new NetPlayerInfo { PeerId = 0, Name = HeroDb.BotName(bi++, seed), HeroKey = h.Key, Team = 0, IsBot = true });
                c0++;
            }
            while (c1 < Match.TeamSize)
            {
                var h = HeroDb.Heroes[(seed + bi) % HeroDb.Heroes.Length];
                roster.Add(new NetPlayerInfo { PeerId = 0, Name = HeroDb.BotName(bi++, seed), HeroKey = h.Key, Team = 1, IsBot = true });
                c1++;
            }
            return roster;
        }

        public void SendInput(PlayerInput inp)
        {
            if (Role != RoleKind.Client || hostEndpoint == null) return;
            SendJson(hostEndpoint, new Dictionary<string, object>
            {
                ["t"] = "inp", ["mx"] = inp.Move.x, ["my"] = inp.Move.y,
                ["yw"] = inp.Yaw, ["pt"] = inp.Pitch,
                ["b"] = (inp.Jump ? 1 : 0) | (inp.Fire ? 2 : 0) | (inp.Alt ? 4 : 0) | (inp.Skill ? 8 : 0) | (inp.Skill2 ? 16 : 0) | (inp.Ult ? 32 : 0)
            });
        }

        public void SendVoice(byte[] mulawData, Match activeMatch)
        {
            if (!Active || mulawData == null || mulawData.Length == 0) return;
            var pkt = new byte[mulawData.Length + 5];
            pkt[0] = 0x56; // 'V' binary voice frame
            BitConverter.GetBytes(MyId).CopyTo(pkt, 1);
            Buffer.BlockCopy(mulawData, 0, pkt, 5, mulawData.Length);

            if (IsHost)
                RelayVoice(MyId, pkt, activeMatch);
            else if (hostEndpoint != null)
                try { gameUdp?.Send(pkt, pkt.Length, hostEndpoint); } catch { }
        }

        void RelayVoice(int senderId, byte[] rawPkt, Match activeMatch)
        {
            Vector3 senderPos = Vector3.zero;
            bool hasSenderPos = false;
            string senderGrp = Players.TryGetValue(senderId, out var sp) ? sp.Group : "";
            if (InMatch && activeMatch != null)
            {
                foreach (var u in activeMatch.Units)
                    if ((senderId == 1 && u.IsPlayer) || u.Peer == senderId) { senderPos = u.transform.position; hasSenderPos = true; break; }
            }

            foreach (var kv in peerEndpoints)
            {
                int pid = kv.Key;
                if (pid == senderId) continue;
                bool sameGroup = !string.IsNullOrEmpty(senderGrp) && Players.TryGetValue(pid, out var rp) && rp.Group == senderGrp;
                if (InMatch && hasSenderPos && !sameGroup && activeMatch != null)
                {
                    float dist = 999f;
                    foreach (var u in activeMatch.Units)
                        if (u.Peer == pid) { dist = Vector3.Distance(senderPos, u.transform.position); break; }
                    if (dist > VoiceRange) continue;
                }
                try { gameUdp?.Send(rawPkt, rawPkt.Length, kv.Value); } catch { }
            }
        }

        public void Poll(float dt, Match activeMatch)
        {
            if (IsHost && beaconOut != null && !InMatch)
            {
                beaconTimer -= dt;
                if (beaconTimer <= 0f)
                {
                    beaconTimer = 1.0f;
                    var ids = new List<object>();
                    foreach (var p in Players.Values) if (!string.IsNullOrEmpty(p.Uid)) ids.Add(p.Uid);
                    string json = MiniJson.Stringify(new Dictionary<string, object>
                    {
                        ["game"] = "otuken", ["v"] = Protocol, ["name"] = RoomName, ["map"] = MapKey,
                        ["n"] = Players.Count, ["pf"] = Platform, ["lock"] = Locked, ["ids"] = ids
                    });
                    byte[] bytes = Encoding.UTF8.GetBytes(json);
                    try { beaconOut.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); } catch { }
                }
            }

            if (beaconIn != null)
            {
                while (beaconIn.Available > 0)
                {
                    try
                    {
                        IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = beaconIn.Receive(ref ep);
                        var d = MiniJson.Parse(Encoding.UTF8.GetString(data)) as Dictionary<string, object>;
                        if (d != null && d.TryGetValue("game", out var g) && g?.ToString() == "otuken"
                            && d.TryGetValue("v", out var v) && Convert.ToInt32(v) == Protocol
                            && d.TryGetValue("pf", out var pf) && pf?.ToString() == Platform)
                        {
                            string ip = ep.Address.ToString();
                            var rm = new DiscoveredRoom
                            {
                                Ip = ip,
                                Name = d.TryGetValue("name", out var nm) ? nm?.ToString() : ip,
                                MapKey = d.TryGetValue("map", out var mk) ? mk?.ToString() : "otuken",
                                PlayerCount = d.TryGetValue("n", out var nc) ? Convert.ToInt32(nc) : 1,
                                Locked = d.TryGetValue("lock", out var lk) && lk is bool lb && lb,
                                LastSeen = Time.unscaledTime
                            };
                            if (d.TryGetValue("ids", out var idv) && idv is List<object> idl)
                                foreach (var x in idl) if (x != null) rm.Uids.Add(x.ToString());
                            Rooms[ip] = rm;
                        }
                    }
                    catch { break; }
                }

                var expired = new List<string>();
                foreach (var kv in Rooms)
                    if (Time.unscaledTime - kv.Value.LastSeen > 3.8f) expired.Add(kv.Key);
                foreach (var k in expired) Rooms.Remove(k);
            }

            if (gameUdp != null)
            {
                while (gameUdp.Available > 0)
                {
                    try
                    {
                        IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] pkt = gameUdp.Receive(ref ep);
                        if (pkt.Length > 5 && pkt[0] == 0x56)
                        {
                            int fromId = BitConverter.ToInt32(pkt, 1);
                            var samples = new byte[pkt.Length - 5];
                            Buffer.BlockCopy(pkt, 5, samples, 0, samples.Length);
                            if (IsHost) RelayVoice(fromId, pkt, activeMatch);
                            if (fromId != MyId) OnVoicePacket?.Invoke(fromId, samples);
                            continue;
                        }
                        var msg = MiniJson.Parse(Encoding.UTF8.GetString(pkt)) as Dictionary<string, object>;
                        if (msg != null) HandleJson(ep, msg, activeMatch);
                    }
                    catch { break; }
                }

                if (IsHost && InMatch && activeMatch != null && peerEndpoints.Count > 0)
                {
                    snapTimer -= dt;
                    if (snapTimer <= 0f)
                    {
                        snapTimer = 1f / 15f;
                        BroadcastSnapshot(activeMatch);
                    }
                }
            }
        }

        void HandleJson(IPEndPoint ep, Dictionary<string, object> msg, Match activeMatch)
        {
            if (!msg.TryGetValue("t", out var tv) || tv == null) return;
            string t = tv.ToString();

            if (IsHost)
            {
                if (t == "hello")
                {
                    int v = msg.TryGetValue("v", out var vv) ? Convert.ToInt32(vv) : 0;
                    string pf = msg.TryGetValue("pf", out var pfv) ? pfv?.ToString() : "";
                    string pwd = msg.TryGetValue("pwd", out var pwv) ? pwv?.ToString() : "";
                    string why = "";
                    if (v != Protocol) why = "net_old_version";
                    else if (pf != Platform) why = "net_wrong_pf_" + Platform;
                    else if (Locked && string.IsNullOrEmpty(pwd)) why = "net_need_pass";
                    else if (Locked && pwd != Password) why = "net_bad_pass";
                    else if (InMatch) why = "net_in_match";
                    else if (Players.Count >= 10) why = "net_full";

                    if (!string.IsNullOrEmpty(why))
                    {
                        SendJson(ep, new Dictionary<string, object> { ["t"] = "refuse", ["why"] = why });
                        return;
                    }

                    int id = nextPeerId++;
                    peerEndpoints[id] = ep;
                    int c0 = 0, c1 = 0;
                    foreach (var p in Players.Values) if (p.Team == 0) c0++; else c1++;
                    Players[id] = new NetPlayerInfo
                    {
                        PeerId = id,
                        Name = msg.TryGetValue("name", out var nv) ? nv?.ToString() : "Rider",
                        HeroKey = msg.TryGetValue("hero", out var hv) ? hv?.ToString() : "alp",
                        Team = c0 <= c1 ? 0 : 1,
                        Uid = msg.TryGetValue("uid", out var uv) ? uv?.ToString() : "",
                        Group = msg.TryGetValue("grp", out var gv) ? gv?.ToString() : "",
                    };
                    SendJson(ep, new Dictionary<string, object> { ["t"] = "welcome", ["id"] = id, ["room"] = RoomName, ["map"] = MapKey, ["lock"] = Locked });
                    BroadcastLobby();
                }
                else
                {
                    int pid = FindPeer(ep);
                    if (pid <= 0) return;
                    if (t == "me" && Players.TryGetValue(pid, out var p))
                    {
                        p.HeroKey = msg.TryGetValue("hero", out var hv) ? hv?.ToString() : p.HeroKey;
                        p.Team = Mathf.Clamp(msg.TryGetValue("team", out var tmv) ? Convert.ToInt32(tmv) : p.Team, 0, 1);
                        p.Ready = msg.TryGetValue("rdy", out var rv) && rv is bool rb && rb;
                        Players[pid] = p;
                        BroadcastLobby();
                    }
                    else if (t == "inp" && activeMatch != null)
                    {
                        int b = msg.TryGetValue("b", out var bv) ? Convert.ToInt32(bv) : 0;
                        activeMatch.RemoteInputs[pid] = new PlayerInput
                        {
                            Move = new Vector2(ToF(msg, "mx"), ToF(msg, "my")),
                            Yaw = ToF(msg, "yw"), Pitch = ToF(msg, "pt"), HasAngles = true,
                            Jump = (b & 1) != 0, Fire = (b & 2) != 0, Alt = (b & 4) != 0,
                            Skill = (b & 8) != 0, Skill2 = (b & 16) != 0, Ult = (b & 32) != 0,
                        };
                    }
                }
            }
            else if (Role == RoleKind.Client)
            {
                if (t == "refuse")
                {
                    string why = msg.TryGetValue("why", out var wv) ? wv?.ToString() : "net_failed";
                    StatusMsg = Loc.T(why);
                    Leave();
                    OnDisconnected?.Invoke(StatusMsg);
                }
                else if (t == "welcome")
                {
                    MyId = msg.TryGetValue("id", out var iv) ? Convert.ToInt32(iv) : 2;
                    RoomName = msg.TryGetValue("room", out var rv) ? rv?.ToString() : "";
                    MapKey = msg.TryGetValue("map", out var mv) ? mv?.ToString() : "otuken";
                    Locked = msg.TryGetValue("lock", out var lv) && lv is bool lb && lb;
                    StatusMsg = "";
                }
                else if (t == "lobby" && msg.TryGetValue("pl", out var plv) && plv is List<object> pl)
                {
                    MapKey = msg.TryGetValue("map", out var mv) ? mv?.ToString() : MapKey;
                    Players.Clear();
                    foreach (var item in pl)
                    {
                        if (!(item is Dictionary<string, object> d)) continue;
                        int id = Convert.ToInt32(d["id"]);
                        Players[id] = new NetPlayerInfo
                        {
                            PeerId = id, Name = d["name"]?.ToString(), HeroKey = d["hero"]?.ToString(),
                            Team = Convert.ToInt32(d["team"]), Ready = d.TryGetValue("rdy", out var r) && r is bool rb && rb,
                            Uid = d.TryGetValue("uid", out var u) ? u?.ToString() : "",
                            IsLocal = id == MyId
                        };
                    }
                }
                else if (t == "start" && msg.TryGetValue("roster", out var rsv) && rsv is List<object> rsl)
                {
                    InMatch = true;
                    MapKey = msg.TryGetValue("map", out var mv) ? mv?.ToString() : MapKey;
                    var roster = new List<NetPlayerInfo>();
                    foreach (var item in rsl)
                    {
                        if (!(item is Dictionary<string, object> d)) continue;
                        int id = Convert.ToInt32(d["id"]);
                        roster.Add(new NetPlayerInfo
                        {
                            PeerId = id, Name = d["name"]?.ToString(), HeroKey = d["hero"]?.ToString(),
                            Team = Convert.ToInt32(d["team"]), IsBot = d.TryGetValue("bot", out var b) && b is bool bb && bb,
                            IsLocal = id > 0 && id == MyId
                        });
                    }
                    OnStartMatch?.Invoke(roster, MapKey);
                }
                else if (t == "snap" && activeMatch != null && activeMatch.Replica)
                {
                    activeMatch.Score[0] = ToF(msg, "s0");
                    activeMatch.Score[1] = ToF(msg, "s1");
                    activeMatch.Prog = ToF(msg, "pr");
                    activeMatch.OwnerTeam = msg.TryGetValue("ow", out var ow) ? Convert.ToInt32(ow) : -1;
                    if (msg.TryGetValue("u", out var uv) && uv is List<object> ul)
                    {
                        for (int i = 0; i < ul.Count && i < activeMatch.Units.Count; i++)
                        {
                            if (!(ul[i] is List<object> row) || row.Count < 7) continue;
                            var u = activeMatch.Units[i];
                            float x = Convert.ToSingle(row[0]), y = Convert.ToSingle(row[1]), z = Convert.ToSingle(row[2]);
                            float gy = Steppe.Height(x, z);
                            u.transform.position = new Vector3(x, Mathf.Max(y, gy), z);
                            u.Ang = Convert.ToSingle(row[3]);
                            u.Hp = Convert.ToSingle(row[4]);
                            u.SetAlive(Convert.ToInt32(row[5]) != 0);
                            u.Kills = Convert.ToInt32(row[6]);
                        }
                    }
                }
            }
        }

        void BroadcastLobby()
        {
            var list = new List<object>();
            foreach (var p in Players.Values)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = p.PeerId, ["name"] = p.Name, ["hero"] = p.HeroKey,
                    ["team"] = p.Team, ["rdy"] = p.Ready, ["uid"] = p.Uid
                });
            }
            var msg = new Dictionary<string, object> { ["t"] = "lobby", ["map"] = MapKey, ["pl"] = list };
            foreach (var ep in peerEndpoints.Values) SendJson(ep, msg);
        }

        void BroadcastSnapshot(Match m)
        {
            var ul = new List<object>(m.Units.Count);
            foreach (var u in m.Units)
            {
                var p = u.transform.position;
                ul.Add(new List<object> { p.x, p.y, p.z, u.Ang, u.Hp, u.Alive ? 1 : 0, u.Kills });
            }
            var msg = new Dictionary<string, object>
            {
                ["t"] = "snap", ["s0"] = m.Score[0], ["s1"] = m.Score[1],
                ["pr"] = m.Prog, ["ow"] = m.OwnerTeam, ["u"] = ul
            };
            foreach (var ep in peerEndpoints.Values) SendJson(ep, msg);
        }

        int FindPeer(IPEndPoint ep)
        {
            foreach (var kv in peerEndpoints)
                if (kv.Value.Equals(ep)) return kv.Key;
            return -1;
        }

        void SendJson(IPEndPoint ep, Dictionary<string, object> msg)
        {
            if (gameUdp == null || ep == null) return;
            byte[] data = Encoding.UTF8.GetBytes(MiniJson.Stringify(msg));
            try { gameUdp.Send(data, data.Length, ep); } catch { }
        }

        static float ToF(Dictionary<string, object> d, string k)
            => d.TryGetValue(k, out var v) && v != null ? Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture) : 0f;
    }

    /// <summary>12 kHz 8-bit mu-law proximity voice chat and mic test with learned noise floor gate.</summary>
    public sealed class VoiceChat
    {
        const int Rate = 12000;
        const int PacketSamples = 720; // 60 ms
        const float OpenGate = 0.025f;

        readonly NetManager net;
        readonly Transform hostRoot;
        public bool PttDown, Testing, Talking, MicFailed;
        public float MicLevel, FloorLevel = 0.01f;
        public readonly Dictionary<int, bool> Muted = new Dictionary<int, bool>();
        public readonly Dictionary<int, float> SpeakingLevel = new Dictionary<int, float>();

        AudioClip micClip;
        string micDevice;
        int lastMicPos;
        float hangTimer;
        readonly List<float> sendBuf = new List<float>(1440);
        readonly float[] readTmp = new float[2048];
        readonly Dictionary<int, AudioSource> remoteSources = new Dictionary<int, AudioSource>();

        public VoiceChat(GameObject host, NetManager netMgr)
        {
            hostRoot = host.transform;
            net = netMgr;
            net.OnVoicePacket += OnVoiceReceived;
        }

        public void Refresh()
        {
            bool want = (Testing || (Settings.VoiceMode != "off" && net.Active)) && !MicFailed;
            if (want && micClip == null)
            {
                try
                {
                    if (Microphone.devices.Length == 0) { MicFailed = true; return; }
                    micDevice = Microphone.devices[0];
                    micClip = Microphone.Start(micDevice, true, 1, Rate);
                    lastMicPos = 0;
                }
                catch { MicFailed = true; }
            }
            else if (!want && micClip != null)
            {
                try { Microphone.End(micDevice); } catch { }
                micClip = null;
                Talking = false;
            }
        }

        public float GateThreshold()
        {
            float baseG = OpenGate / Mathf.Max(0.1f, Settings.MicSens);
            if (Settings.NoiseSup == 0) return baseG;
            return Mathf.Max(baseG, FloorLevel * (Settings.NoiseSup == 1 ? 2.0f : 3.2f));
        }

        public void Tick(float dt, Match activeMatch)
        {
            var keys = new List<int>(SpeakingLevel.Keys);
            foreach (int id in keys)
            {
                float v = Mathf.MoveTowards(SpeakingLevel[id], 0f, dt * 2.5f);
                if (v <= 0f) SpeakingLevel.Remove(id);
                else SpeakingLevel[id] = v;
            }

            if (micClip == null) return;
            int pos = Microphone.GetPosition(micDevice);
            if (pos < 0 || pos == lastMicPos) return;

            int avail = pos > lastMicPos ? (pos - lastMicPos) : (micClip.samples - lastMicPos + pos);
            avail = Mathf.Min(avail, readTmp.Length);
            micClip.GetData(readTmp, lastMicPos);
            lastMicPos = (lastMicPos + avail) % micClip.samples;

            float loud = 0f;
            for (int i = 0; i < avail; i++) loud = Mathf.Max(loud, Mathf.Abs(readTmp[i]));
            MicLevel = Mathf.Max(loud, Mathf.MoveTowards(MicLevel, 0f, dt * 0.6f));
            FloorLevel = Mathf.Clamp(Mathf.Lerp(FloorLevel, loud, Mathf.Min(1f, dt * (loud < FloorLevel ? 4f : 0.05f))), 0.002f, 0.2f);
            hangTimer = loud > GateThreshold() ? 0.35f : hangTimer - dt;

            if (!net.Active || Settings.VoiceMode == "off") return;
            Talking = Settings.VoiceMode == "open" ? (hangTimer > 0f) : PttDown;
            if (!Talking) { sendBuf.Clear(); return; }

            float gain = (hangTimer > 0f || Settings.NoiseSup == 0) ? 1f : (Settings.NoiseSup == 1 ? 0.25f : 0f);
            for (int i = 0; i < avail; i++) sendBuf.Add(readTmp[i] * gain);

            while (sendBuf.Count >= PacketSamples)
            {
                var pkt = new byte[PacketSamples];
                for (int i = 0; i < PacketSamples; i++) pkt[i] = EncodeMuLaw(sendBuf[i]);
                sendBuf.RemoveRange(0, PacketSamples);
                net.SendVoice(pkt, activeMatch);
            }
        }

        void OnVoiceReceived(int fromId, byte[] data)
        {
            float peak = 0f;
            for (int i = 0; i < data.Length; i += 6) peak = Mathf.Max(peak, Mathf.Abs(DecodeMuLaw(data[i])));
            SpeakingLevel[fromId] = Mathf.Clamp01(peak * 3.0f);
            if (Muted.TryGetValue(fromId, out bool isMuted) && isMuted) return;

            if (!remoteSources.TryGetValue(fromId, out var src) || src == null)
            {
                var go = new GameObject("VoicePeer_" + fromId);
                go.transform.SetParent(hostRoot, false);
                src = go.AddComponent<AudioSource>();
                src.spatialBlend = 0.8f;
                src.maxDistance = NetManager.VoiceRange;
                src.rolloffMode = AudioRolloffMode.Linear;
                remoteSources[fromId] = src;
            }
            src.volume = Mathf.Clamp(Settings.VoiceVolume, 0f, 1.5f);
            var pcm = new float[data.Length];
            for (int i = 0; i < data.Length; i++) pcm[i] = DecodeMuLaw(data[i]);
            var clip = AudioClip.Create("vpkt", pcm.Length, 1, Rate, false);
            clip.SetData(pcm, 0);
            src.PlayOneShot(clip);
        }

        static byte EncodeMuLaw(float x)
        {
            const int Bias = 0x84, Clip = 32635;
            int sample = Mathf.Clamp(Mathf.RoundToInt(x * 32767f), -32768, 32767);
            int sign = (sample >> 8) & 0x80;
            if (sign != 0) sample = -sample;
            if (sample > Clip) sample = Clip;
            sample += Bias;
            int exp = 7;
            for (int expMask = 0x4000; (sample & expMask) == 0 && exp > 0; exp--, expMask >>= 1) { }
            int mant = (sample >> (exp + 3)) & 0x0F;
            return (byte)~(sign | (exp << 4) | mant);
        }

        static float DecodeMuLaw(byte ulaw)
        {
            ulaw = (byte)~ulaw;
            int sign = ulaw & 0x80;
            int exp = (ulaw >> 4) & 0x07;
            int mant = ulaw & 0x0F;
            int sample = ((mant << 3) + 0x84) << exp;
            sample -= 0x84;
            return (sign != 0 ? -sample : sample) / 32768f;
        }
    }
}
