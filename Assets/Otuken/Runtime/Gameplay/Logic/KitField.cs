using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Health kits (SPEC 3.11), engine-free. The first living unit in unit order within the touch radius whose
    /// total is below total max - 1 takes a ready kit; a unit with NoHeal never takes one [FIX 19.4.7].
    /// Healing is uncredited (no ult) and excess is wasted.
    /// </summary>
    public sealed class KitField
    {
        public readonly float[] X, Z, Timer;
        public readonly bool[] Big;

        public KitField(float[] x, float[] z, bool[] big)
        {
            int n = x != null ? x.Length : 0;
            X = new float[n]; Z = new float[n]; Timer = new float[n]; Big = new bool[n];
            for (int i = 0; i < n; i++)
            {
                X[i] = x[i];
                Z[i] = z != null && i < z.Length ? z[i] : 0f;
                Big[i] = big != null && i < big.Length && big[i];
            }
        }

        public int Count => X.Length;
        public bool Ready(int i) => Timer[i] <= 0f;

        /// <summary>Counts respawn timers down and hands out kits. Appends (kit, unit index) pairs to picks.</summary>
        public void Step(float dt, IReadOnlyList<Combatant> units, List<int> picks = null)
        {
            for (int k = 0; k < X.Length; k++)
            {
                if (Timer[k] > 0f)
                {
                    Timer[k] -= dt;
                    if (Timer[k] > 0f) continue;
                    Timer[k] = 0f;
                }
                for (int i = 0; i < units.Count; i++)
                {
                    var c = units[i];
                    if (c == null || !MatchRules.HealthKits.Wants(c) || c.Status.Has(StatusId.NoHeal)) continue;
                    if (CombatMath.Distance2D(c.X, c.Z, X[k], Z[k]) > MatchRules.HealthKits.TouchRadius) continue;
                    HealRules.Apply(null, c, Big[k] ? MatchRules.HealthKits.BigHeal : MatchRules.HealthKits.SmallHeal);
                    Timer[k] = Big[k] ? MatchRules.HealthKits.BigRespawn : MatchRules.HealthKits.SmallRespawn;
                    if (picks != null) { picks.Add(k); picks.Add(c.Index); }
                    break;
                }
            }
        }

        public int ReadyMask()
        {
            int m = 0;
            for (int i = 0; i < X.Length && i < 31; i++) if (Ready(i)) m |= 1 << i;
            return m;
        }

        /// <summary>Client: show the host's ready state.</summary>
        public void ApplyMask(int mask)
        {
            for (int i = 0; i < X.Length && i < 31; i++) Timer[i] = (mask & (1 << i)) != 0 ? 0f : 1f;
        }
    }
}
