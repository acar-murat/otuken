using System;
using System.IO;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// The Exodus cart (SPEC 7.4), engine-free. Attackers are team 0. Two checkpoints at 30% and 62% [FIX 19.4.4]
    /// each push the deadline to max(deadline, now) + 90. Rollback after 10 s without attackers at 0.4 m/s, never
    /// past the last checkpoint. Overtime at the deadline while an attacker is near; ends 3 s after the last leaves.
    /// </summary>
    public sealed class EscortCart
    {
        public readonly float Length;
        public float Distance;
        public float Deadline = MatchRules.Escort.StartTime;
        public int Reached;                 // checkpoints reached
        public float SinceAttacker;
        public bool Overtime;
        public float Grace;
        public int Winner = -2;
        public int Attackers, Defenders;    // last counts (HUD, colours)
        public float Speed;                 // signed m/s of the last step (negative: rolling back)

        public EscortCart(float length) { Length = length; }

        public float Floor => Reached > 0 ? MatchRules.Escort.Checkpoints[Reached - 1] * Length : 0f;
        public float TimeLeft(float now) => Math.Max(0f, Deadline - now);
        public float AttackScore => Length > 0f ? 100f * Distance / Length : 0f;
        public float DefenceScore(float now) => 100f * TimeLeft(now) / MatchRules.Escort.StartTime;

        public void Step(float dt, float now, int attackers, int defenders)
        {
            if (Winner != -2) return;
            Attackers = attackers;
            Defenders = defenders;
            SinceAttacker = attackers > 0 ? 0f : SinceAttacker + dt;

            float v = MatchRules.Escort.CartSpeed(attackers, defenders);
            if (v <= 0f && attackers == 0 && SinceAttacker >= MatchRules.Escort.RollbackAfter && Distance > Floor)
                v = -MatchRules.Escort.RollbackSpeed;
            Speed = v;
            Distance += v * dt;
            if (v < 0f && Distance < Floor) Distance = Floor;

            var cps = MatchRules.Escort.Checkpoints;
            while (Reached < cps.Length && Distance >= cps[Reached] * Length)
            {
                Deadline = Math.Max(Deadline, now) + MatchRules.Escort.CheckpointBonus;
                Reached++;
            }

            if (Distance >= Length)
            {
                Distance = Length;
                Winner = MatchRules.Escort.AttackTeam;
                return;
            }

            if (now >= Deadline)
            {
                if (attackers > 0) { Overtime = true; Grace = MatchRules.Escort.OvertimeGrace; }
                else if (Overtime)
                {
                    Grace -= dt;
                    if (Grace <= 0f) Winner = 1 - MatchRules.Escort.AttackTeam;
                }
                else Winner = 1 - MatchRules.Escort.AttackTeam;
            }
        }

        public void Write(BinaryWriter w)
        {
            w.Write(Distance); w.Write(Deadline); w.Write((byte)Reached); w.Write(Overtime); w.Write((sbyte)Winner);
            w.Write((byte)Attackers); w.Write((byte)Defenders); w.Write(Speed);
        }

        public void Read(BinaryReader r)
        {
            Distance = r.ReadSingle(); Deadline = r.ReadSingle(); Reached = r.ReadByte(); Overtime = r.ReadBoolean();
            Winner = r.ReadSByte(); Attackers = r.ReadByte(); Defenders = r.ReadByte(); Speed = r.ReadSingle();
        }
    }

    /// <summary>Team deathmatch and free-for-all kill races (SPEC 7.5, 7.6), engine-free.</summary>
    public static class KillRace
    {
        /// <summary>
        /// Winner from per-side kill totals: -2 running, -1 draw, else side. A side reaching the target wins only as
        /// the single leader (an FFA tie at 20 does not end the match); at timeout the single leader wins, a tie draws.
        /// </summary>
        public static int Resolve(int[] kills, int sides, int target, bool timeUp)
        {
            int best = -1, bestKills = int.MinValue;
            bool tie = false;
            for (int s = 0; s < sides; s++)
            {
                if (kills[s] > bestKills) { bestKills = kills[s]; best = s; tie = false; }
                else if (kills[s] == bestKills) tie = true;
            }
            if (best < 0) return timeUp ? -1 : -2;
            if (!tie && bestKills >= target) return best;
            if (timeUp) return tie ? -1 : best;
            return -2;
        }
    }
}
