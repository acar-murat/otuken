using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Ölüm Maçı / Team Deathmatch (SPEC 7.5): first team to 30 kills in 480 s.</summary>
    public class DeathmatchMode : ModeBase
    {
        protected readonly int[] Kills = new int[Combatant.MaxUnits];
        protected virtual int Sides => 2;
        protected virtual int Target => MatchRules.Deathmatch.KillsToWin;

        public override GameMode Mode => GameMode.Deathmatch;

        public override void Step(float dt)
        {
            if (IsOver) return;
            Clock -= dt;
            Tally();
            WinnerTeam = KillRace.Resolve(Kills, Sides, Target, Clock <= 0f);
        }

        protected void Tally()
        {
            for (int i = 0; i < Kills.Length; i++) Kills[i] = 0;
            foreach (var c in Combatants) if (c.Team >= 0 && c.Team < Kills.Length) Kills[c.Team] += c.Kills;
        }

        public override ObjectiveHud Hud(int team)
        {
            if (Sim != null && Sim.Role == NetRole.Client) Tally();
            return new ObjectiveHud
            {
                ScoreA = Kills[0], ScoreB = Kills[1], BarMax = Target, StatusKey = "", StatusTeam = -1, TimeLeft = TimeLeft,
            };
        }

        public override Vector3 GoalFor(IUnit unit, Vector2 offset)
            => OnGround(EnemySpawn(unit.State.Team) * 0.35f + new Vector3(offset.x, 0f, offset.y) * 1.6f);
    }

    /// <summary>
    /// Herkes Herkese / Free-for-all (SPEC 7.6): 8 heroes, each its own side, first to 20 kills in 420 s. A shared
    /// top score does not end the match; the HUD shows "sudden_death" then [DECIDE 19.5.5].
    /// </summary>
    public sealed class FfaMode : DeathmatchMode
    {
        readonly List<Vector3> _spots = new List<Vector3>(16);
        protected override int Sides => MatchRules.Ffa.Size;
        protected override int Target => MatchRules.Ffa.KillsToWin;
        public override GameMode Mode => GameMode.Ffa;

        public override void Setup(IMatchView match)
        {
            base.Setup(match);
            // 12 spots on the outer ellipse (39.2, 24.5) and 4 inner (16.8, 12.6), at 45-degree-offset angles (SPEC 7.6.2).
            _spots.Clear();
            for (int i = 0; i < 12; i++) AddSpot(39.2f, 24.5f, (i + 0.5f) / 12f * Mathf.PI * 2f);
            for (int i = 0; i < 4; i++) AddSpot(16.8f, 12.6f, (i + 0.5f) / 4f * Mathf.PI * 2f);
        }

        void AddSpot(float rx, float rz, float a)
        {
            var p = new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
            if (Match.World != null && Match.World.SnapToNav(p, 8f, out var s)) p = s;
            _spots.Add(OnGround(p));
        }

        /// <summary>The spot with the largest nearest-living-hero distance + random(0, 6), facing the centre.</summary>
        internal override bool SpawnFor(IUnit unit, out Vector3 position, out float yaw)
        {
            position = _spots.Count > 0 ? _spots[0] : Vector3.zero;
            float best = float.MinValue;
            foreach (var s in _spots)
            {
                float near = 999f;
                foreach (var u in Match.Units.Units)
                    if (!ReferenceEquals(u, unit) && u.State.Alive) near = Mathf.Min(near, SimMath.Dist2D(u.Position, s));
                float score = near + (Sim != null ? Sim.Random01() * 6f : 0f);
                if (score > best) { best = score; position = s; }
            }
            yaw = CombatMath.YawTo(position.x, position.z, 0f, 0f);
            return true;
        }

        public override ObjectiveHud Hud(int team)
        {
            if (Sim != null && Sim.Role == NetRole.Client) Tally();
            int top = 0, second = 0, mine = team >= 0 && team < Kills.Length ? Kills[team] : 0;
            for (int i = 0; i < Sides; i++)
            {
                if (Kills[i] > top) { second = top; top = Kills[i]; }
                else if (Kills[i] > second) second = Kills[i];
            }
            return new ObjectiveHud
            {
                ScoreA = mine, ScoreB = top, BarMax = Target, StatusTeam = -1, TimeLeft = TimeLeft,
                StatusKey = top >= Target && top == second ? "sudden_death" : "",
            };
        }

        /// <summary>Bots hunt the nearest living hero and never retreat home (SPEC 7.6.3).</summary>
        public override Vector3 GoalFor(IUnit unit, Vector2 offset)
        {
            IUnit best = null;
            float bd = float.MaxValue;
            foreach (var u in Match.Units.Units)
            {
                if (ReferenceEquals(u, unit) || !u.State.Alive) continue;
                float d = SimMath.Dist2D(u.Position, unit.Position);
                if (d < bd) { bd = d; best = u; }
            }
            return best != null ? best.Position : OnGround(new Vector3(offset.x, 0f, offset.y));
        }
    }
}
