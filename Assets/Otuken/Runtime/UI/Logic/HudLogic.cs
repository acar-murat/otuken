using System;
using System.Collections.Generic;
using Otuken.Core;

// Plain C# state behind the HUD widgets (SPEC 8.3): formatting, health blocks, hit marker, damage arcs, kill feed,
// takedown streaks and the haptics throttle. Widgets only draw what these say.
namespace Otuken.UI
{
    public static class HudFormat
    {
        /// <summary>Cooldown digits: whole seconds (rounded up), tenths under 2 s, empty when ready (8.3.5).</summary>
        public static string Cooldown(float seconds)
        {
            if (seconds <= 0.05f) return "";
            if (seconds < 2f) return (MathF.Ceiling(seconds * 10f) / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return ((int)MathF.Ceiling(seconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Match timer "m:ss" (8.3.12). Never negative.</summary>
        public static string Timer(float seconds)
        {
            int s = (int)MathF.Ceiling(MathF.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>Total HP turns red below 30% (8.3.3).</summary>
        public static bool LowHealth(float total, float totalMax) => totalMax > 0f && total < totalMax * FeelDefaults.LowHpFraction - 1e-3f;

        /// <summary>Wipe fill for a cooldown: 1 = just used, 0 = ready.</summary>
        public static float CooldownFill(float left, float full) => full <= 0f ? 0f : Math.Clamp(left / full, 0f, 1f);

        /// <summary>
        /// The in-match hero change is offered while dead or alive within 10 m of your own spawn (8.2.20). FFA has no
        /// home spawn: dead only.
        /// </summary>
        public static bool CanChangeHero(bool alive, float x, float z, int team, GameMode mode)
        {
            if (!alive) return true;
            if (mode == GameMode.Ffa || team < 0 || team > 1) return false;
            float dx = x - MatchRules.SpawnX[team], dz = z - MatchRules.SpawnZ;
            return dx * dx + dz * dz <= MatchRules.HeroChangeRadius * MatchRules.HeroChangeRadius;
        }

        /// <summary>Loc key of a status chip ("st_stun" ...), or null for statuses without a chip (18 kinds, 8.3.20).</summary>
        public static string StatusChipKey(StatusId id)
        {
            switch (id)
            {
                case StatusId.Stun: return "st_stun";
                case StatusId.Blind: return "st_blind";
                case StatusId.Astray: return "st_astray";
                case StatusId.Nightmare: return "st_nightmare";
                case StatusId.Pinned: return "st_pinned";
                case StatusId.Root: return "st_root";
                case StatusId.Swallowed: return "st_swallowed";
                case StatusId.Hidden: return "st_hidden";
                case StatusId.Mark: return "st_mark";
                case StatusId.Slow: return "st_slow";
                case StatusId.NoHeal: return "st_noheal";
                case StatusId.Burn: return "st_burn";
                case StatusId.Lament: case StatusId.Lament2: return "st_lament";
                case StatusId.Haste: return "st_haste";
                case StatusId.Ring: return "st_ring";
                case StatusId.Disguise: return "st_disguise";
                case StatusId.Under: return "st_under";
                case StatusId.Sight: return "st_sight";
                default: return null;
            }
        }

        /// <summary>Alive counter "ours v theirs".</summary>
        public static string Alive(int ours, int theirs) => ours + " v " + theirs;
    }

    /// <summary>Kind of a 25-point health block.</summary>
    public enum BlockKind { Health = 0, Armour, Shield, Over, Empty }

    public struct HealthBlock
    {
        public BlockKind Kind;
        public float Fill;   // 0..1 share of the block that is filled
    }

    /// <summary>Slanted blocks of 25 points: health → armour → shield, overhealth past the end (8.3.2).</summary>
    public static class HealthBlocks
    {
        public const float Big = 25f, OverHead = 50f;

        /// <summary>Fills <paramref name="into"/> (cleared first). Returns the block count.</summary>
        public static int Build(Combatant c, float blockSize, List<HealthBlock> into) =>
            Build(c.Health, c.MaxHealth, c.Armour, c.MaxArmour, c.Shield, c.MaxShield, c.Overhealth, blockSize, into);

        public static int Build(float health, float maxHealth, float armour, float maxArmour, float shield, float maxShield,
                                float over, float blockSize, List<HealthBlock> into)
        {
            into.Clear();
            if (blockSize <= 0f) return 0;
            float total = maxHealth + maxArmour + maxShield;
            int count = (int)MathF.Ceiling(total / blockSize - 0.001f);
            for (int i = 0; i < count; i++)
            {
                float a = i * blockSize, b = MathF.Min(total, a + blockSize);
                // Which pool the block starts in decides its colour; fill is the filled share of its span.
                BlockKind kind;
                float poolStart, poolFilled;
                if (a < maxHealth) { kind = BlockKind.Health; poolStart = 0f; poolFilled = health; }
                else if (a < maxHealth + maxArmour) { kind = BlockKind.Armour; poolStart = maxHealth; poolFilled = armour; }
                else { kind = BlockKind.Shield; poolStart = maxHealth + maxArmour; poolFilled = shield; }
                float filledTo = poolStart + MathF.Max(0f, poolFilled);
                float fill = Math.Clamp((filledTo - a) / (b - a), 0f, 1f);
                into.Add(new HealthBlock { Kind = fill > 0f ? kind : BlockKind.Empty, Fill = fill });
            }
            if (over > 0f)
            {
                int extra = (int)MathF.Ceiling(over / blockSize - 0.001f);
                for (int i = 0; i < extra; i++)
                    into.Add(new HealthBlock { Kind = BlockKind.Over, Fill = Math.Clamp((over - i * blockSize) / blockSize, 0f, 1f) });
            }
            return into.Count;
        }
    }

    /// <summary>Hit marker timing: restart, never stack; pop 1.35× over 0.08 s; life 0.3 s, 0.45 s on a kill (8.3.9).</summary>
    public sealed class HitMarkerState
    {
        public float Life = FeelDefaults.MarkerLife, LifeKill = FeelDefaults.MarkerLifeKill, PopScale = FeelDefaults.MarkerPopScale;
        public HitKind Kind { get; private set; }
        public float Age { get; private set; } = 999f;
        public float CurrentLife => Kind == HitKind.Kill ? LifeKill : Life;
        public bool Visible => Age < CurrentLife;

        /// <summary>A confirmed hit. Damage over time and absorbed-only hits get no marker.</summary>
        public bool Trigger(HitKind kind)
        {
            if (kind == HitKind.OverTime) return false;
            Kind = kind;
            Age = 0f;
            return true;
        }

        public void Tick(float dt) => Age += dt;

        public float Scale => Age < FeelDefaults.MarkerPopTime ? PopScale + (1f - PopScale) * (Age / FeelDefaults.MarkerPopTime) : 1f;
        public float Alpha => Visible ? 1f - Age / CurrentLife : 0f;
        public float InnerRadius => Kind == HitKind.Body || Kind == HitKind.Absorbed ? FeelDefaults.MarkerInnerRadius : FeelDefaults.MarkerInnerRadius + 1f;
        public float OuterRadius => Kind == HitKind.Kill ? FeelDefaults.MarkerOuterKill : Kind == HitKind.Headshot ? FeelDefaults.MarkerOuterHead : FeelDefaults.MarkerOuterRadius;
        public float Thickness => Kind == HitKind.Kill || Kind == HitKind.Headshot ? 4f : 3f;
    }

    /// <summary>Directional damage arcs: merge sources within 2 m, at most 6, fade over 1.2 s (8.3.11).</summary>
    public sealed class DamageArcs
    {
        public struct Arc
        {
            public float X, Z;        // where the damage came from
            public float Fraction;    // damage over max total HP, summed while merged
            public float Age;
        }

        readonly List<Arc> _arcs = new List<Arc>(FeelDefaults.HitArcMax);
        public IReadOnlyList<Arc> Arcs => _arcs;

        public void Add(float x, float z, float damage, float totalMax)
        {
            float frac = totalMax > 0f ? damage / totalMax : 0f;
            for (int i = 0; i < _arcs.Count; i++)
            {
                var a = _arcs[i];
                float dx = a.X - x, dz = a.Z - z;
                if (dx * dx + dz * dz <= FeelDefaults.HitArcMerge * FeelDefaults.HitArcMerge)
                {
                    a.Fraction += frac; a.Age = 0f; a.X = x; a.Z = z;
                    _arcs[i] = a;
                    return;
                }
            }
            if (_arcs.Count >= FeelDefaults.HitArcMax)
            {
                int oldest = 0;
                for (int i = 1; i < _arcs.Count; i++) if (_arcs[i].Age > _arcs[oldest].Age) oldest = i;
                _arcs.RemoveAt(oldest);
            }
            _arcs.Add(new Arc { X = x, Z = z, Fraction = frac });
        }

        public void Tick(float dt)
        {
            for (int i = _arcs.Count - 1; i >= 0; i--)
            {
                var a = _arcs[i];
                a.Age += dt;
                if (a.Age >= FeelDefaults.HitArcFade) _arcs.RemoveAt(i);
                else _arcs[i] = a;
            }
        }

        public void Clear() => _arcs.Clear();

        /// <summary>
        /// Screen angle of a source in radians, clockwise from straight up, for a viewer at (vx, vz) facing
        /// <paramref name="viewerYaw"/> (Unity yaw: 0 = +Z, clockwise).
        /// </summary>
        public static float ScreenAngle(float vx, float vz, float viewerYaw, float sx, float sz) =>
            CommandBuilder.WrapPi(MathF.Atan2(sx - vx, sz - vz) - viewerYaw);

        public static float Width(float fraction) => 3f + 5f * Math.Clamp(fraction, 0f, 1f);
        public static float HalfSpanDeg(float fraction) => 10f + 8f * Math.Clamp(fraction, 0f, 1f);
        public static float AlphaOf(float age) => 0.55f * Math.Clamp(1f - age / FeelDefaults.HitArcFade, 0f, 1f);
    }

    /// <summary>Kill feed: newest first, at most 5 rows, 6 s each (8.3.17).</summary>
    public sealed class KillFeed
    {
        public const int MaxRows = 5;
        public const float RowLife = 6f;

        public struct Row
        {
            public string Killer, KillerHero, Victim, VictimHero;
            public int KillerTeam, VictimTeam;
            public bool Mine;      // gold frame when you are involved
            public float Age;
        }

        readonly List<Row> _rows = new List<Row>(MaxRows);
        public IReadOnlyList<Row> Rows => _rows;

        public void Add(Row r)
        {
            r.Age = 0f;
            _rows.Insert(0, r);
            if (_rows.Count > MaxRows) _rows.RemoveAt(_rows.Count - 1);
        }

        public void Tick(float dt)
        {
            for (int i = _rows.Count - 1; i >= 0; i--)
            {
                var r = _rows[i];
                r.Age += dt;
                if (r.Age >= RowLife) _rows.RemoveAt(i);
                else _rows[i] = r;
            }
        }

        public void Clear() => _rows.Clear();
    }

    /// <summary>Your takedowns within 4 s build DOUBLE … LEGENDARY (8.3.18; keys tk_multi_1..5 per 10.5).</summary>
    public sealed class TakedownStreak
    {
        public const float Window = 4f;
        float _last = -999f;
        public int Chain { get; private set; }
        public int MatchTotal { get; private set; }

        /// <summary>Record a takedown at match time <paramref name="now"/>; returns the multi-kill key or null.</summary>
        public string Add(float now)
        {
            Chain = now - _last <= Window ? Chain + 1 : 1;
            _last = now;
            MatchTotal++;
            return MultiKey(Chain);
        }

        /// <summary>2 → tk_multi_1 (DOUBLE) … 6 and more → tk_multi_5 (LEGENDARY).</summary>
        public static string MultiKey(int chain) => chain < 2 ? null : "tk_multi_" + Math.Min(chain - 1, 5);

        public void Reset() { _last = -999f; Chain = 0; MatchTotal = 0; }
    }

    /// <summary>Phone haptics: kill 45 ms, headshot 18 ms, body hits none, at most one per 80 ms (14.5, 4.6).</summary>
    public sealed class HapticsGate
    {
        public float Throttle = FeelDefaults.HapticThrottle, Kill = FeelDefaults.HapticKill, Head = FeelDefaults.HapticHead;
        float _last = -999f;

        /// <summary>Seconds to vibrate for this hit at real time <paramref name="now"/>, 0 for none.</summary>
        public float Request(HitKind kind, float now, out float strength)
        {
            strength = 0f;
            float d;
            if (kind == HitKind.Kill) { d = Kill; strength = FeelDefaults.HapticKillStrength; }
            else if (kind == HitKind.Headshot) { d = Head; strength = FeelDefaults.HapticHeadStrength; }
            else return 0f;
            if (now - _last < Throttle) { strength = 0f; return 0f; }
            _last = now;
            return d;
        }
    }

    /// <summary>Damage numbers: hits on one target sum until a 1 s gap, at most 12 on screen (8.3.10).</summary>
    public sealed class DamageNumbers
    {
        public const int Max = 12;

        public struct Number
        {
            public int Target;
            public float Amount;
            public HitKind Kind;     // headshot or kill colour wins over body
            public float Age;        // since the last hit merged into it
            public float SinceSpawn;
        }

        readonly List<Number> _items = new List<Number>(Max);
        public IReadOnlyList<Number> Items => _items;

        public void Add(int target, float amount, HitKind kind)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                var n = _items[i];
                if (n.Target == target && n.Age < FeelDefaults.DamageNumberMergeGap)
                {
                    n.Amount += amount; n.Age = 0f;
                    if (kind == HitKind.Kill || (kind == HitKind.Headshot && n.Kind != HitKind.Kill)) n.Kind = kind;
                    _items[i] = n;
                    return;
                }
            }
            if (_items.Count >= Max) _items.RemoveAt(0);
            _items.Add(new Number { Target = target, Amount = amount, Kind = kind });
        }

        public void Tick(float dt)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var n = _items[i];
                n.Age += dt; n.SinceSpawn += dt;
                if (n.Age >= FeelDefaults.DamageNumberLife) _items.RemoveAt(i);
                else _items[i] = n;
            }
        }

        /// <summary>Swell 1.45× per hit back to 1 over 0.12 s.</summary>
        public static float Scale(float age) =>
            age < FeelDefaults.DamageNumberSwellTime ? FeelDefaults.DamageNumberSwell + (1f - FeelDefaults.DamageNumberSwell) * age / FeelDefaults.DamageNumberSwellTime : 1f;

        /// <summary>The last 0.4 s fade out.</summary>
        public static float Alpha(float age) => Math.Clamp((FeelDefaults.DamageNumberLife - age) / 0.4f, 0f, 1f);

        public void Clear() => _items.Clear();
    }
}
