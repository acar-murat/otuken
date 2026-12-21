using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>One person in a room (SPEC 11.3.5). Id 1 is the host; bots never appear here.</summary>
    public sealed class LobbyPlayer
    {
        public ulong Id;
        public string Name = "";
        public string Hero = "";
        public int Team;
        public bool Ready;
        public bool Loaded;
        public string Uid = "";
        public string Group = "";
        public byte Mic;            // 0 off, 1 push to talk, 2 open mic
        public int Seat = -1;       // in a match: the roster seat, else -1
    }

    /// <summary>The whole lobby as the host pushes it, reliably, after every change (SPEC 11.3.5).</summary>
    public sealed class LobbyState
    {
        public const ulong HostId = 1;

        public string RoomName = "";
        public string Map = "otuken";
        public Difficulty Difficulty = Difficulty.Normal;
        public bool Locked;
        public bool InMatch;
        public readonly List<LobbyPlayer> Players = new List<LobbyPlayer>(NetConst.MaxPlayers);

        public LobbyPlayer Find(ulong id)
        {
            foreach (var p in Players) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Index of a player in <see cref="Players"/> (= in <c>ILobbyService.Seats</c>), -1 when absent.</summary>
        public int IndexOf(ulong id)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].Id == id) return i;
            return -1;
        }

        public LobbyPlayer BySeat(int seat)
        {
            foreach (var p in Players) if (p.Seat == seat && seat >= 0) return p;
            return null;
        }

        public int TeamCount(int team)
        {
            int n = 0;
            foreach (var p in Players) if (p.Team == team) n++;
            return n;
        }

        public void Write(ByteWriter w)
        {
            w.U8((byte)MsgType.Lobby);
            w.Str(RoomName, 96);
            w.Str(Map, 32);
            w.U8((byte)Difficulty);
            w.Bool(Locked);
            w.Bool(InMatch);
            w.U8((byte)Players.Count);
            foreach (var p in Players)
            {
                w.VarU((uint)p.Id);
                w.Str(p.Name, 64);
                w.Str(p.Hero, 32);
                w.U8((byte)p.Team);
                w.U8((byte)((p.Ready ? 1 : 0) | (p.Loaded ? 2 : 0)));
                w.Str(p.Uid, 64);
                w.Str(p.Group, 64);
                w.U8(p.Mic);
                w.VarI(p.Seat);
            }
        }

        public void Read(ref ByteReader r)
        {
            RoomName = r.Str(96);
            Map = r.Str(32);
            Difficulty = (Difficulty)r.U8();
            Locked = r.Bool();
            InMatch = r.Bool();
            int n = r.U8();
            if (n > NetConst.MaxPlayers) throw new NetFormatException("too many players");
            Players.Clear();
            for (int i = 0; i < n; i++)
            {
                var p = new LobbyPlayer { Id = r.VarU(), Name = r.Str(64), Hero = r.Str(32), Team = r.U8() };
                byte f = r.U8();
                p.Ready = (f & 1) != 0; p.Loaded = (f & 2) != 0;
                p.Uid = r.Str(64); p.Group = r.Str(64); p.Mic = r.U8(); p.Seat = r.VarI();
                Players.Add(p);
            }
        }

        /// <summary>The lobby as seats for <c>ILobbyService.Seats</c> (index order, no bots).</summary>
        public void FillSeats(List<SeatInfo> into)
        {
            into.Clear();
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                into.Add(new SeatInfo { Seat = i, Team = p.Team, HeroKey = p.Hero, Name = p.Name, IsHuman = true, ClientId = p.Id });
            }
        }
    }

    /// <summary>Map key to mode (SPEC 7). FFA ("herkes") is offline only, so LAN rooms fall back to Control.</summary>
    public static class NetMaps
    {
        public static GameMode ModeFor(string map)
        {
            switch (map)
            {
                case "orhun": return GameMode.Ctf;
                case "ergenekon": return GameMode.Escort;
                case "olum": return GameMode.Deathmatch;
                default: return GameMode.Control;
            }
        }

        public static string LanMap(string map) =>
            map == "orhun" || map == "ergenekon" || map == "olum" || map == "otuken" ? map : "otuken";
    }

    /// <summary>
    /// SPEC 11.4.1: ten seats built team by team (team 0 = seats 0-4, team 1 = seats 5-9); a hero already taken
    /// in the same team is swapped for a free one; empty seats become bots with shuffled free heroes. Seeded, so
    /// tests and replays are stable.
    /// </summary>
    public static class RosterBuilder
    {
        public static List<SeatInfo> Build(IReadOnlyList<LobbyPlayer> players, Difficulty difficulty, int seed)
        {
            var rng = new Random(seed);
            var all = new List<string>();
            foreach (var h in HeroCatalog.All) all.Add(h.Stats.Key);
            var seats = new List<SeatInfo>(MatchRules.TeamSize * 2);
            for (int team = 0; team < 2; team++)
            {
                var used = new HashSet<string>();
                var humans = new List<LobbyPlayer>();
                foreach (var p in players) if (p.Team == team && humans.Count < MatchRules.TeamSize) humans.Add(p);
                int first = team * MatchRules.TeamSize;
                for (int i = 0; i < MatchRules.TeamSize; i++)
                {
                    int seat = first + i;
                    if (i < humans.Count)
                    {
                        var p = humans[i];
                        string hero = all.Contains(p.Hero) && !used.Contains(p.Hero) ? p.Hero : Free(all, used, rng);
                        used.Add(hero);
                        p.Seat = seat;
                        seats.Add(new SeatInfo { Seat = seat, Team = team, HeroKey = hero, Name = p.Name, IsHuman = true, ClientId = p.Id, BotDifficulty = difficulty });
                    }
                    else
                    {
                        string hero = Free(all, used, rng);
                        used.Add(hero);
                        seats.Add(new SeatInfo { Seat = seat, Team = team, HeroKey = hero, Name = "", IsHuman = false, ClientId = 0, BotDifficulty = difficulty });
                    }
                }
            }
            return seats;
        }

        static string Free(List<string> all, HashSet<string> used, Random rng)
        {
            int free = 0;
            foreach (var k in all) if (!used.Contains(k)) free++;
            if (free == 0) return all[rng.Next(all.Count)];
            int pick = rng.Next(free);
            foreach (var k in all)
            {
                if (used.Contains(k)) continue;
                if (pick-- == 0) return k;
            }
            return all[0];
        }

        /// <summary>Join in progress: the first bot seat on the given team (or any team), or -1.</summary>
        public static int BotSeatFor(IReadOnlyList<SeatInfo> roster, int preferredTeam)
        {
            int any = -1;
            foreach (var s in roster)
            {
                if (s.IsHuman) continue;
                if (s.Team == preferredTeam) return s.Seat;
                if (any < 0) any = s.Seat;
            }
            return any;
        }
    }
}
