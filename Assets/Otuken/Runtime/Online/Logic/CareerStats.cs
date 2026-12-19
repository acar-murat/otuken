using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Otuken.Core;

namespace Otuken.Online
{
    /// <summary>
    /// Career, per-hero and per-mode statistics saved on the device (SPEC 7.7.1). Hand-written JSON (JObject)
    /// so nothing depends on reflection that IL2CPP might strip.
    /// </summary>
    public sealed class CareerStats
    {
        public sealed class HeroLine { public int Matches, Wins, Kills, Deaths; public double Seconds; }
        public sealed class ModeLine { public int Matches, Wins; }

        public int Matches, Wins, Losses, Draws, Kills, Deaths, Assists, BestStreak;
        public double Dealt, Healed, Seconds;
        public readonly SortedDictionary<string, HeroLine> Heroes = new SortedDictionary<string, HeroLine>(StringComparer.Ordinal);
        public readonly SortedDictionary<string, ModeLine> Modes = new SortedDictionary<string, ModeLine>(StringComparer.Ordinal);

        public static string ModeKey(GameMode m) => m.ToString().ToLowerInvariant();

        /// <summary>"win", "loss" or "draw" (Winner -1 is a draw).</summary>
        public static string ResultKey(MatchSummary s) => s.Winner < 0 ? "draw" : s.Winner == s.Team ? "win" : "loss";

        public void Record(MatchSummary s)
        {
            var result = ResultKey(s);
            bool win = result == "win";
            Matches++;
            if (win) Wins++;
            else if (result == "draw") Draws++;
            else Losses++;
            Kills += s.Kills;
            Deaths += s.Deaths;
            Assists += s.Assists;
            BestStreak = Math.Max(BestStreak, s.BestStreak);
            Dealt += s.Dealt;
            Healed += s.Healed;
            Seconds += s.Seconds;

            var heroKey = string.IsNullOrEmpty(s.HeroKey) ? "unknown" : s.HeroKey;
            if (!Heroes.TryGetValue(heroKey, out var h)) Heroes[heroKey] = h = new HeroLine();
            h.Matches++;
            if (win) h.Wins++;
            h.Kills += s.Kills;
            h.Deaths += s.Deaths;
            h.Seconds += s.Seconds;

            var modeKey = ModeKey(s.Mode);
            if (!Modes.TryGetValue(modeKey, out var m)) Modes[modeKey] = m = new ModeLine();
            m.Matches++;
            if (win) m.Wins++;
        }

        public string ToJson(bool indented = false)
        {
            var heroes = new JObject();
            foreach (var kv in Heroes)
                heroes[kv.Key] = new JObject
                {
                    ["matches"] = kv.Value.Matches, ["wins"] = kv.Value.Wins, ["kills"] = kv.Value.Kills,
                    ["deaths"] = kv.Value.Deaths, ["time"] = Math.Round(kv.Value.Seconds, 1),
                };
            var modes = new JObject();
            foreach (var kv in Modes)
                modes[kv.Key] = new JObject { ["matches"] = kv.Value.Matches, ["wins"] = kv.Value.Wins };
            var o = new JObject
            {
                ["version"] = 1,
                ["career"] = new JObject
                {
                    ["matches"] = Matches, ["wins"] = Wins, ["losses"] = Losses, ["draws"] = Draws,
                    ["kills"] = Kills, ["deaths"] = Deaths, ["assists"] = Assists,
                    ["dealt"] = Math.Round(Dealt, 1), ["healed"] = Math.Round(Healed, 1),
                    ["best_streak"] = BestStreak, ["time"] = Math.Round(Seconds, 1),
                },
                ["heroes"] = heroes,
                ["modes"] = modes,
            };
            return o.ToString(indented ? Formatting.Indented : Formatting.None);
        }

        /// <summary>Reads saved stats; a broken file gives empty stats rather than an exception.</summary>
        public static CareerStats FromJson(string json)
        {
            var s = new CareerStats();
            if (string.IsNullOrWhiteSpace(json)) return s;
            try
            {
                var o = JObject.Parse(json);
                if (o["career"] is JObject c)
                {
                    s.Matches = I(c, "matches"); s.Wins = I(c, "wins"); s.Losses = I(c, "losses"); s.Draws = I(c, "draws");
                    s.Kills = I(c, "kills"); s.Deaths = I(c, "deaths"); s.Assists = I(c, "assists");
                    s.BestStreak = I(c, "best_streak");
                    s.Dealt = D(c, "dealt"); s.Healed = D(c, "healed"); s.Seconds = D(c, "time");
                }
                if (o["heroes"] is JObject hs)
                    foreach (var p in hs.Properties())
                        if (p.Value is JObject h)
                            s.Heroes[p.Name] = new HeroLine
                            {
                                Matches = I(h, "matches"), Wins = I(h, "wins"), Kills = I(h, "kills"),
                                Deaths = I(h, "deaths"), Seconds = D(h, "time"),
                            };
                if (o["modes"] is JObject ms)
                    foreach (var p in ms.Properties())
                        if (p.Value is JObject m)
                            s.Modes[p.Name] = new ModeLine { Matches = I(m, "matches"), Wins = I(m, "wins") };
            }
            catch (Exception) { return new CareerStats(); }
            return s;
        }

        static int I(JObject o, string k)
        {
            var t = o[k];
            return t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (int)(double)t : 0;
        }

        static double D(JObject o, string k)
        {
            var t = o[k];
            return t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (double)t : 0;
        }
    }
}
