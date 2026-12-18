using System;

// Engine-free: plain serializable classes. Unity serializes their public fields inside HeroDefinition and
// AbilityDefinition assets; tests and rules use them directly.
namespace Otuken.Core
{
    /// <summary>A named extra number of an ability (keys in <see cref="AbilityKeys"/>).</summary>
    [Serializable]
    public struct NamedValue
    {
        public string Key;
        public float Value;

        public NamedValue(string key, float value)
        {
            Key = key;
            Value = value;
        }
    }

    /// <summary>Walk style: purely cosmetic (animation pace, lean, footstep set).</summary>
    [Serializable]
    public struct Gait
    {
        public float Pace;     // seconds per stride cycle
        public float Lean;
        public string Steps;   // "light", "medium", "armored", "heavy" or "" (silent)
        public bool Hover;

        public Gait(float pace, float lean, string steps, bool hover = false)
        {
            Pace = pace;
            Lean = lean;
            Steps = steps;
            Hover = hover;
        }

        public static Gait Default => new Gait(2.4f, 0.45f, "medium");
    }

    /// <summary>
    /// A hero's own numbers. Health pools: <see cref="TotalHealth"/> is the kit total; armour and shield are
    /// carved out of it (health = total - armour - shield). Text lives in Loc under keys from <see cref="LocKeys"/>.
    /// </summary>
    [Serializable]
    public sealed class HeroStats
    {
        public string Key = "";          // stable id: "alp", "asena" ... (network sends the catalog index)
        public string DisplayName = "";  // proper noun, same in every language ("Alp Er Tunga")
        public Side Side;
        public Kit Kit;
        public Role Role;
        public PassiveKind Passive;

        public float TotalHealth;
        public float Armour;
        public float Shield;
        public float MoveSpeed;          // m/s
        public float CapsuleRadius;      // m; height is always WorldConst.CapsuleHeight
        public float HeadshotMul = CombatRules.HeadshotMul;

        public int Difficulty;           // 1..3 stars in the hero menu
        public string ColorHex = "FFFFFF";
        public string ModelKey = "";     // GLB/prefab key; heroes may borrow another hero's model
        public Gait Gait = Gait.Default;
        public string[] StrongAgainst = new string[0];
        public string[] WeakAgainst = new string[0];

        public float Health => TotalHealth - Armour - Shield;
    }

    /// <summary>
    /// All numbers of one ability slot. Common fields first; everything else goes into <see cref="Extra"/>.
    /// Field meaning depends on <see cref="Shape"/>: for Melee, Arc is the FULL arc; for Cone and Targeted it is
    /// the HALF-angle. Zero means "not used".
    /// </summary>
    [Serializable]
    public sealed class AbilityData
    {
        public AbilitySlot Slot;
        public AbilityShape Shape;
        public float Cooldown;          // fire: time between shots; ult: 0 (needs 100 charge)
        public float Damage;
        public float Heal;
        public float Range;             // reach, max projectile range, targeting range, or passive threshold
        public float Radius;            // projectile radius, area radius, zone radius
        public float Arc;               // radians, see class comment
        public float ArcBot;            // wider cone for bots (0 = same as Arc)
        public float Speed;             // projectile or dash speed (m/s)
        public float Duration;          // dash, zone or self effect time
        public float Gravity;           // projectile gravity (m/s^2)
        public float Value;             // generic amount (passive multiplier, ult charge, ...)
        public ProjectileKind Projectile;
        public bool Pierce;
        public bool Ghost;              // terrain does not stop it
        public bool LineOfSight;        // targets need line of sight
        public StatusId Status;         // main status applied
        public float StatusTime;
        public float StatusValue;
        public StatusId Status2;        // second status applied
        public float Status2Time;
        public float Status2Value;
        public NamedValue[] Extra = new NamedValue[0];

        public float Get(string key, float fallback = 0f)
        {
            if (Extra == null) return fallback;
            for (int i = 0; i < Extra.Length; i++)
                if (Extra[i].Key == key) return Extra[i].Value;
            return fallback;
        }

        public bool TryGet(string key, out float value)
        {
            if (Extra != null)
                for (int i = 0; i < Extra.Length; i++)
                    if (Extra[i].Key == key) { value = Extra[i].Value; return true; }
            value = 0f;
            return false;
        }

        public float ArcFor(bool bot) => bot && ArcBot > 0f ? ArcBot : Arc;

        public AbilityData Clone()
        {
            var c = (AbilityData)MemberwiseClone();
            c.Extra = Extra != null ? (NamedValue[])Extra.Clone() : new NamedValue[0];
            return c;
        }
    }

    /// <summary>A hero's stats plus its six slots, in <see cref="AbilitySlot"/> order.</summary>
    public sealed class HeroSpec
    {
        public HeroStats Stats;
        public readonly AbilityData[] Abilities = new AbilityData[6];

        public AbilityData this[AbilitySlot slot] => Abilities[(int)slot];
        public AbilityData Fire => Abilities[(int)AbilitySlot.Fire];
        public AbilityData Passive => Abilities[(int)AbilitySlot.Passive];
    }

    /// <summary>Localisation key conventions for hero and ability text (Loc owns the tables).</summary>
    public static class LocKeys
    {
        public static string HeroTitle(string hero) => "hero." + hero + ".title";
        public static string HeroLore(string hero) => "hero." + hero + ".lore";
        public static string HeroStory(string hero) => "hero." + hero + ".story";
        public static string HeroTip(string hero, int i) => "hero." + hero + ".tip" + i;
        public static string AbilityName(string hero, AbilitySlot s) => "ability." + hero + "." + SlotName(s) + ".name";
        public static string AbilityDesc(string hero, AbilitySlot s) => "ability." + hero + "." + SlotName(s) + ".desc";
        public static string Role(Role r) => "role." + r.ToString().ToLowerInvariant();
        public static string Side(Side s) => s == Core.Side.TengriHost ? "side.tengri" : "side.erlik";
        public static string Mode(GameMode m) => "mode." + m.ToString().ToLowerInvariant();
        public static string Map(string key) => "map." + key;

        public static string SlotName(AbilitySlot s)
        {
            switch (s)
            {
                case AbilitySlot.Fire: return "fire";
                case AbilitySlot.Alt: return "alt";
                case AbilitySlot.Skill1: return "skill";
                case AbilitySlot.Skill2: return "skill2";
                case AbilitySlot.Ult: return "ult";
                default: return "passive";
            }
        }
    }
}
