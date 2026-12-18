using System;
using System.Collections.Generic;
using System.IO;
using Otuken.Core;

namespace Otuken.Gameplay
{
    public enum CtfEvent { Picked, Returned, AutoReturned, Dropped, Scored, RoundDrawn, RoundStart, MatchOver }

    /// <summary>
    /// Seize the Tuğ (SPEC 7.3), engine-free. Flag t belongs to team t. Rounds of 180 s, first to 2 round wins,
    /// at most 5 rounds (drawn rounds count), 4 s break. Per-unit order each tick: return own dropped flag, seize
    /// the enemy flag, score. Score only within 2.1 m of your own home while your own flag is at home.
    /// </summary>
    public sealed class CtfRules
    {
        public readonly float[] HomeX = new float[2], HomeZ = new float[2];
        public readonly float[] FlagX = new float[2], FlagZ = new float[2];
        public readonly int[] Carrier = { -1, -1 };          // unit index carrying flag t
        public readonly bool[] Dropped = new bool[2];
        public readonly float[] DropTime = new float[2];      // seconds lying on the ground
        public readonly int[] RoundWins = new int[2];
        public int Round = 1;
        public float RoundLeft = MatchRules.Ctf.RoundTime;
        public float BreakLeft;
        public int Winner = -2;

        /// <summary>Events of the last step: (event, team, unit) triples.</summary>
        public readonly List<int> Events = new List<int>();

        public CtfRules(float[] homeX, float homeZ = MatchRules.Ctf.HomeZ)
        {
            for (int t = 0; t < 2; t++)
            {
                HomeX[t] = homeX != null && homeX.Length > t ? homeX[t] : MatchRules.Ctf.HomeX[t];
                HomeZ[t] = homeZ;
            }
            ResetFlags();
        }

        public bool AtHome(int t) => Carrier[t] < 0 && !Dropped[t];
        public bool InBreak => BreakLeft > 0f;

        public int CarriedBy(int unitIndex)
        {
            for (int t = 0; t < 2; t++) if (Carrier[t] == unitIndex) return t;
            return -1;
        }

        void ResetFlags()
        {
            for (int t = 0; t < 2; t++)
            {
                Carrier[t] = -1; Dropped[t] = false; DropTime[t] = 0f;
                FlagX[t] = HomeX[t]; FlagZ[t] = HomeZ[t];
            }
        }

        void Emit(CtfEvent e, int team, int unit) { Events.Add((int)e); Events.Add(team); Events.Add(unit); }

        public void Step(float dt, IReadOnlyList<Combatant> units)
        {
            Events.Clear();
            if (Winner != -2) return;
            if (BreakLeft > 0f)
            {
                BreakLeft -= dt;
                if (BreakLeft <= 0f)
                {
                    BreakLeft = 0f;
                    Round++;
                    RoundLeft = MatchRules.Ctf.RoundTime;
                    ResetFlags();
                    Emit(CtfEvent.RoundStart, -1, -1);
                }
                return;
            }

            RoundLeft -= dt;
            if (RoundLeft <= 0f)
            {
                RoundLeft = 0f;
                Emit(CtfEvent.RoundDrawn, -1, -1);
                EndRound(-1);
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                int ci = Carrier[t];
                if (ci >= 0)
                {
                    var c = Find(units, ci);
                    if (c == null || !c.Alive || !c.Status.CountsOnObjective)
                    {
                        Carrier[t] = -1; Dropped[t] = true; DropTime[t] = 0f;
                        if (c != null) { FlagX[t] = c.Alive ? c.X : c.DeathX; FlagZ[t] = c.Alive ? c.Z : c.DeathZ; }
                        Emit(CtfEvent.Dropped, t, ci);
                    }
                    else { FlagX[t] = c.X; FlagZ[t] = c.Z; }
                }
                else if (Dropped[t])
                {
                    DropTime[t] += dt;
                    if (DropTime[t] >= MatchRules.Ctf.AutoReturn) { ReturnHome(t); Emit(CtfEvent.AutoReturned, t, -1); }
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                var c = units[i];
                if (c == null || !c.Alive || !c.Status.CanTouchFlag || c.Team < 0 || c.Team > 1) continue;
                int own = c.Team, enemy = 1 - c.Team;
                if (Dropped[own] && Near(c, FlagX[own], FlagZ[own], MatchRules.Ctf.TouchRadius))
                {
                    ReturnHome(own);
                    Emit(CtfEvent.Returned, own, c.Index);
                }
                if (Carrier[enemy] < 0 && CarriedBy(c.Index) < 0 && Near(c, FlagX[enemy], FlagZ[enemy], MatchRules.Ctf.TouchRadius))
                {
                    Carrier[enemy] = c.Index; Dropped[enemy] = false; DropTime[enemy] = 0f;
                    Emit(CtfEvent.Picked, enemy, c.Index);
                }
                if (Carrier[enemy] == c.Index && AtHome(own) && Near(c, HomeX[own], HomeZ[own], MatchRules.Ctf.ScoreRadius))
                {
                    RoundWins[own]++;
                    Emit(CtfEvent.Scored, own, c.Index);
                    EndRound(own);
                    return;
                }
            }
        }

        void ReturnHome(int t)
        {
            Carrier[t] = -1; Dropped[t] = false; DropTime[t] = 0f;
            FlagX[t] = HomeX[t]; FlagZ[t] = HomeZ[t];
        }

        void EndRound(int winner)
        {
            ResetFlags();
            if (winner >= 0 && RoundWins[winner] >= MatchRules.Ctf.RoundsToWin) Winner = winner;
            else if (Round >= MatchRules.Ctf.MaxRounds)
                Winner = RoundWins[0] > RoundWins[1] ? 0 : (RoundWins[1] > RoundWins[0] ? 1 : -1);
            if (Winner != -2) { Emit(CtfEvent.MatchOver, Winner, -1); return; }
            BreakLeft = MatchRules.Ctf.RoundBreak;
        }

        static bool Near(Combatant c, float x, float z, float r) => CombatMath.Distance2D(c.X, c.Z, x, z) <= r;

        static Combatant Find(IReadOnlyList<Combatant> units, int index)
        {
            for (int i = 0; i < units.Count; i++) if (units[i] != null && units[i].Index == index) return units[i];
            return null;
        }

        public void Write(BinaryWriter w)
        {
            for (int t = 0; t < 2; t++)
            {
                w.Write(FlagX[t]); w.Write(FlagZ[t]); w.Write((sbyte)Carrier[t]); w.Write(Dropped[t]); w.Write((byte)RoundWins[t]);
            }
            w.Write((byte)Round); w.Write(RoundLeft); w.Write(BreakLeft); w.Write((sbyte)Winner);
        }

        public void Read(BinaryReader r)
        {
            for (int t = 0; t < 2; t++)
            {
                FlagX[t] = r.ReadSingle(); FlagZ[t] = r.ReadSingle(); Carrier[t] = r.ReadSByte(); Dropped[t] = r.ReadBoolean();
                RoundWins[t] = r.ReadByte();
            }
            Round = r.ReadByte(); RoundLeft = r.ReadSingle(); BreakLeft = r.ReadSingle(); Winner = r.ReadSByte();
        }
    }
}
