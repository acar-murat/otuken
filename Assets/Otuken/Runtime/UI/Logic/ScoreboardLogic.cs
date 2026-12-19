using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>One scoreboard line.</summary>
    public struct ScoreRow
    {
        public string Name, HeroKey;
        public int Team, Kills, Deaths, Assists;
        public float Dealt, Healed;
        public bool Mine;
    }

    /// <summary>Scoreboard ordering (SPEC 8.2.22): team, then kills, then fewer deaths; 10 rows, 8 in FFA.</summary>
    public static class ScoreboardLogic
    {
        public static int MaxRows(GameMode mode) => mode == GameMode.Ffa ? 8 : 10;

        public static void Sort(List<ScoreRow> rows, GameMode mode)
        {
            rows.Sort((a, b) =>
            {
                if (mode != GameMode.Ffa && a.Team != b.Team) return a.Team.CompareTo(b.Team);
                if (a.Kills != b.Kills) return b.Kills.CompareTo(a.Kills);
                if (a.Deaths != b.Deaths) return a.Deaths.CompareTo(b.Deaths);
                return b.Dealt.CompareTo(a.Dealt);
            });
            int max = MaxRows(mode);
            if (rows.Count > max) rows.RemoveRange(max, rows.Count - max);
        }

        /// <summary>Rows from the live match units.</summary>
        public static void Collect(IUnitQuery units, List<ScoreRow> into)
        {
            into.Clear();
            if (units == null) return;
            foreach (var u in units.Units)
            {
                if (u == null) continue;
                var c = u.State;
                into.Add(new ScoreRow
                {
                    Name = u.DisplayName, HeroKey = c.HeroKey, Team = c.Team, Kills = c.Kills, Deaths = c.Deaths,
                    Assists = c.Assists, Dealt = c.Dealt, Healed = c.Healed, Mine = u.IsLocal,
                });
            }
        }

        /// <summary>End-screen headline key: victory, defeat or draw for the local team.</summary>
        public static string ResultKey(int winner, int localTeam) => winner < 0 ? "draw" : (winner == localTeam ? "victory" : "defeat");
    }
}
