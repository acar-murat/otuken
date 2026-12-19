using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// The LAN room beacon (SPEC 11.2.1): one UDP JSON datagram per second to 255.255.255.255:27616 while the host
    /// is not in a match. The password never travels in it, only <c>lock</c>.
    /// </summary>
    public struct BeaconData
    {
        public string Game;        // "otuken"
        public int Version;        // protocol
        public string Engine;      // "unity", "godot" (missing in Godot beacons), "unreal"
        public string Name;
        public string Map;
        public int Players;
        public Platform Platform;
        public bool Locked;
        public string[] Ids;       // player uids, for the friends tab

        public static BeaconData ForHost(string name, string map, int players, Platform pf, bool locked, string[] ids) => new BeaconData
        {
            Game = NetConst.Game, Version = NetConst.Protocol, Engine = NetConst.Engine,
            Name = name, Map = map, Players = players, Platform = pf, Locked = locked, Ids = ids ?? Array.Empty<string>(),
        };
    }

    public static class BeaconCodec
    {
        public static string Write(in BeaconData b)
        {
            var sb = new StringBuilder(160);
            sb.Append("{\"game\":"); MiniJson.Quote(sb, b.Game ?? NetConst.Game);
            sb.Append(",\"v\":").Append(b.Version.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"eng\":"); MiniJson.Quote(sb, b.Engine ?? NetConst.Engine);
            sb.Append(",\"name\":"); MiniJson.Quote(sb, b.Name);
            sb.Append(",\"map\":"); MiniJson.Quote(sb, b.Map);
            sb.Append(",\"n\":").Append(b.Players.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"pf\":").Append(b.Platform == Platform.Mobile ? "\"mobile\"" : "\"pc\"");
            sb.Append(",\"lock\":").Append(b.Locked ? "true" : "false");
            sb.Append(",\"ids\":[");
            if (b.Ids != null)
                for (int i = 0; i < b.Ids.Length; i++) { if (i > 0) sb.Append(','); MiniJson.Quote(sb, b.Ids[i]); }
            sb.Append("]}");
            return sb.ToString();
        }

        public static byte[] WriteBytes(in BeaconData b) => Encoding.UTF8.GetBytes(Write(b));

        /// <summary>Parses any Ötüken beacon (any engine). False for garbage or other games.</summary>
        public static bool TryParse(string json, out BeaconData b)
        {
            b = default;
            var d = new Dictionary<string, object>();
            if (!MiniJson.TryParseObject(json, d)) return false;
            if (!(Get(d, "game") is string game) || game != NetConst.Game) return false;
            b.Game = game;
            b.Version = Get(d, "v") is double v ? (int)v : -1;
            // Godot beacons predate the engine tag (SPEC 11.2.1): no tag means Godot.
            b.Engine = Get(d, "eng") is string e && e.Length > 0 ? e.ToLowerInvariant() : "godot";
            b.Name = Cut(Get(d, "name") as string ?? "", 48);
            b.Map = Cut(Get(d, "map") as string ?? "", 32);
            b.Players = Get(d, "n") is double n ? Math.Max(0, Math.Min(99, (int)n)) : 0;
            b.Platform = Get(d, "pf") as string == "mobile" ? Platform.Mobile : Platform.Pc;
            b.Locked = Get(d, "lock") is bool l && l;
            if (Get(d, "ids") is List<object> ids)
            {
                var list = new List<string>(ids.Count);
                foreach (var o in ids) if (o is string s) list.Add(Cut(s, NetConst.UidMax));
                b.Ids = list.ToArray();
            }
            else b.Ids = Array.Empty<string>();
            return true;
        }

        public static bool TryParse(byte[] data, int length, out BeaconData b)
        {
            b = default;
            if (data == null || length <= 0 || length > 8192) return false;
            string s;
            try { s = Encoding.UTF8.GetString(data, 0, length); }
            catch (ArgumentException) { return false; }
            return TryParse(s, out b);
        }

        /// <summary>
        /// Whether this build can join the room: same engine, protocol and platform. Rooms of other engines or
        /// protocols are still listed (greyed out); other platforms are hidden (SPEC 11.2.2, 11.3.2).
        /// </summary>
        public static bool IsCompatible(in BeaconData b, Platform mine) =>
            b.Engine == NetConst.Engine && b.Version == NetConst.Protocol && b.Platform == mine;

        static object Get(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var o) ? o : null;
        static string Cut(string s, int n) => s.Length > n ? s.Substring(0, n) : s;
    }

    /// <summary>
    /// Rooms heard on the LAN, keyed by sender address, dropped after 3.5 s of silence (SPEC 11.2.2). Pure: the
    /// caller feeds datagrams and the clock.
    /// </summary>
    public sealed class RoomBrowser
    {
        sealed class Entry { public BeaconData Beacon; public float LastSeen; }

        readonly Dictionary<string, Entry> _rooms = new Dictionary<string, Entry>();
        readonly List<RoomInfo> _list = new List<RoomInfo>();
        readonly List<string> _drop = new List<string>();
        readonly Platform _platform;
        bool _dirty;

        public RoomBrowser(Platform platform) { _platform = platform; }

        public IReadOnlyList<RoomInfo> Rooms
        {
            get { if (_dirty) Rebuild(); return _list; }
        }

        /// <summary>True when the visible list changed since the last call.</summary>
        public bool ConsumeChanged()
        {
            bool c = _dirty;
            if (_dirty) Rebuild();
            return c;
        }

        /// <summary>Feeds one datagram. Returns true when it was an Ötüken beacon that is listed.</summary>
        public bool Observe(string senderAddress, in BeaconData b, float now)
        {
            if (string.IsNullOrEmpty(senderAddress) || b.Game != NetConst.Game) return false;
            if (b.Platform != _platform) return false;                 // phones only meet phones
            if (!_rooms.TryGetValue(senderAddress, out var e)) { e = new Entry(); _rooms[senderAddress] = e; _dirty = true; }
            else if (!Same(e.Beacon, b)) _dirty = true;
            e.Beacon = b;
            e.LastSeen = now;
            return true;
        }

        public bool Observe(string senderAddress, string json, float now) =>
            BeaconCodec.TryParse(json, out var b) && Observe(senderAddress, b, now);

        public void Prune(float now)
        {
            _drop.Clear();
            foreach (var kv in _rooms) if (now - kv.Value.LastSeen > NetConst.RoomTimeout) _drop.Add(kv.Key);
            foreach (var k in _drop) _rooms.Remove(k);
            if (_drop.Count > 0) _dirty = true;
        }

        public void Clear() { _rooms.Clear(); _dirty = true; }

        /// <summary>The room a friend with this uid is in, or null.</summary>
        public string RoomOf(string uid)
        {
            foreach (var kv in _rooms)
                if (kv.Value.Beacon.Ids != null && Array.IndexOf(kv.Value.Beacon.Ids, uid) >= 0) return kv.Key;
            return null;
        }

        void Rebuild()
        {
            _dirty = false;
            _list.Clear();
            foreach (var kv in _rooms)
            {
                var b = kv.Value.Beacon;
                _list.Add(new RoomInfo
                {
                    Address = kv.Key, Name = b.Name, MapKey = b.Map, Players = b.Players, Locked = b.Locked,
                    Mobile = b.Platform == Platform.Mobile, Engine = b.Engine, Compatible = BeaconCodec.IsCompatible(b, _platform),
                });
            }
            // joinable rooms first, then by name, so the list does not jump around
            _list.Sort((a, c) => a.Compatible != c.Compatible ? (a.Compatible ? -1 : 1) : string.CompareOrdinal(a.Name, c.Name));
        }

        static bool Same(in BeaconData a, in BeaconData b) =>
            a.Name == b.Name && a.Map == b.Map && a.Players == b.Players && a.Locked == b.Locked &&
            a.Engine == b.Engine && a.Version == b.Version;
    }
}
