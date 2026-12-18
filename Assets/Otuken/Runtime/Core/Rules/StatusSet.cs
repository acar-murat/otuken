using System.Collections.Generic;

namespace Otuken.Core
{
    /// <summary>
    /// A unit's statuses: seconds left plus an optional value per <see cref="StatusId"/>.
    ///
    /// Exact refresh rule (from the original game, keep it):
    /// <list type="bullet">
    /// <item><see cref="Give"/> keeps the LONGER of the remaining and the new time.</item>
    /// <item>If a value is passed it OVERWRITES the stored value, even when the time did not grow
    /// (a 1.2 s trail haste of 0.35 on top of an 8 s pack haste of 0.3 leaves 0.35 for the rest of the 8 s).</item>
    /// <item>No stacks. <see cref="Value"/> returns the value only while the status is active.</item>
    /// <item>When a timer runs out the value is erased and the id is reported as ended.</item>
    /// </list>
    /// </summary>
    public sealed class StatusSet
    {
        const int N = (int)StatusId.Count;

        readonly float[] _time = new float[N];
        readonly float[] _value = new float[N];

        /// <summary>Seconds left (0 when not active).</summary>
        public float Time(StatusId id) => _time[(int)id];

        public bool Has(StatusId id) => _time[(int)id] > 0f;

        /// <summary>The value while active, otherwise 0.</summary>
        public float Value(StatusId id) => _time[(int)id] > 0f ? _value[(int)id] : 0f;

        /// <summary>time = max(time, t); value overwritten when given.</summary>
        public void Give(StatusId id, float t)
        {
            if (id == StatusId.None) return;
            int i = (int)id;
            if (t > _time[i]) _time[i] = t;
        }

        /// <summary>time = max(time, t); value = v (always overwritten).</summary>
        public void Give(StatusId id, float t, float v)
        {
            if (id == StatusId.None) return;
            int i = (int)id;
            if (t > _time[i]) _time[i] = t;
            if (_time[i] > 0f) _value[i] = v;
        }

        /// <summary>Overwrite the time regardless of what is left (Earthshaker's stun, respawn protection).</summary>
        public void Set(StatusId id, float t)
        {
            if (id == StatusId.None) return;
            int i = (int)id;
            _time[i] = t > 0f ? t : 0f;
            if (_time[i] <= 0f) _value[i] = 0f;
        }

        /// <summary>End a status now without reporting it (Şahmaran's Shed Skin, clean-ups).</summary>
        public void Remove(StatusId id)
        {
            int i = (int)id;
            _time[i] = 0f;
            _value[i] = 0f;
        }

        /// <summary>End every status (death, respawn, hero change).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < N; i++)
            {
                _time[i] = 0f;
                _value[i] = 0f;
            }
        }

        /// <summary>Count every timer down. Ids that ran out this step are appended to <paramref name="ended"/> (may be null).</summary>
        public int Tick(float dt, List<StatusId> ended = null)
        {
            int n = 0;
            for (int i = 1; i < N; i++)
            {
                if (_time[i] <= 0f) continue;
                _time[i] -= dt;
                if (_time[i] <= 0f)
                {
                    _time[i] = 0f;
                    _value[i] = 0f;
                    ended?.Add((StatusId)i);
                    n++;
                }
            }
            return n;
        }

        // ---- derived rules -------------------------------------------------------------------------

        /// <summary>Invuln, Hidden, Under or Swallowed. Only pure damage gets through.</summary>
        public bool Untouchable => Has(StatusId.Invuln) || Has(StatusId.Hidden) || Has(StatusId.Under) || Has(StatusId.Swallowed);

        /// <summary>May use any ability: not stunned, hidden, swallowed, pinned, riding or under.</summary>
        public bool CanAct => !Has(StatusId.Stun) && !Has(StatusId.Hidden) && !Has(StatusId.Swallowed)
                              && !Has(StatusId.Pinned) && !Has(StatusId.Riding) && !Has(StatusId.Under);

        /// <summary>Fire and alt are also blocked by Astray (skills and ult are not).</summary>
        public bool CanFire => CanAct && !Has(StatusId.Astray);

        /// <summary>Movement is zeroed by stun, root or hidden.</summary>
        public bool CanMove => !Has(StatusId.Stun) && !Has(StatusId.Root) && !Has(StatusId.Hidden);

        /// <summary>Ghost: no unit collision layer. Sunk ghosts (Hidden, Under) are also drawn below ground.</summary>
        public bool IsGhost => Has(StatusId.Hidden) || Has(StatusId.Under) || Has(StatusId.Swallowed) || Has(StatusId.Riding);

        public bool IsSunk => Has(StatusId.Hidden) || Has(StatusId.Under);

        /// <summary>Counts on control points and the escort cart (hidden and swallowed do not).</summary>
        public bool CountsOnObjective => !Has(StatusId.Hidden) && !Has(StatusId.Swallowed);

        /// <summary>May pick up, return or score a CTF flag.</summary>
        public bool CanTouchFlag => !Has(StatusId.Hidden) && !Has(StatusId.Swallowed) && !Has(StatusId.Disguise);

        /// <summary>Damage multiplier the holder deals: lament2 1.5 else lament 1.25, times nightmare 0.7.</summary>
        public float OutgoingMultiplier
        {
            get
            {
                float m = 1f;
                if (Has(StatusId.Lament2)) m *= CombatRules.Lament2Mul;
                else if (Has(StatusId.Lament)) m *= CombatRules.LamentMul;
                if (Has(StatusId.Nightmare)) m *= CombatRules.NightmareMul;
                return m;
            }
        }

        public void CopyFrom(StatusSet other)
        {
            System.Array.Copy(other._time, _time, N);
            System.Array.Copy(other._value, _value, N);
        }
    }
}
