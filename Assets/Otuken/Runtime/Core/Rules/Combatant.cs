namespace Otuken.Core
{
    /// <summary>
    /// The engine-free rules state of one unit: team, pools, statuses, ult charge, match stats and the
    /// position the rules need. Gameplay owns one per unit and copies the transform into X/Y/Z/Yaw every tick
    /// before running rules. Never store a Combatant in a ScriptableObject.
    /// </summary>
    public sealed class Combatant
    {
        public const int MaxTeams = 8;  // FFA has 8 sides
        public const int MaxUnits = 16;

        // identity
        public int Index;
        public int Team;
        public string HeroKey = "";
        public bool IsHuman;
        public bool GodMode;           // admin only

        // hero numbers (copied from the hero definition at spawn / hero change)
        public PassiveKind Passive;
        public float PassiveValue;     // multiplier or amount (see HeroCatalog passive data)
        public float PassiveRange;     // radius, height or angle threshold
        public float PassiveTime;      // status time (Venom's NoHeal)
        public float HeadshotMul = CombatRules.HeadshotMul;
        public float DamageMul = 1f;   // bot difficulty; 1 for humans

        // transform (metres, Y-up, Unity yaw)
        public float X, Y, Z, Yaw;

        // pools
        public bool Alive = true;
        public float Health, MaxHealth;
        public float Armour, MaxArmour;
        public float Shield, MaxShield;
        public float Overhealth;
        public float SinceAbsorb = 999f;

        public float Ult;
        public readonly StatusSet Status = new StatusSet();

        // death and respawn
        public float RespawnTimer;
        public float DeathX, DeathZ;
        public bool SaveUsed;          // Asena's Sole Survivor, once per Asena life

        /// <summary>Match time until which this unit is guilty toward each team (Albastı's Guilt).</summary>
        public readonly float[] GuiltyUntil = new float[MaxTeams];

        /// <summary>Match time at which each unit index last hit this unit (assists). Starts very negative.</summary>
        public readonly float[] LastHitBy = NewHitTable();

        // stats
        public int Kills, Deaths, Assists, Streak, BestStreak;
        public float Dealt, Healed;
        public float LastKillTime = -999f;

        public float TotalMax => MaxHealth + MaxArmour + MaxShield;
        public float Total => Health + Armour + Shield + Overhealth;
        public float HealthFraction => MaxHealth > 0f ? Health / MaxHealth : 0f;
        /// <summary>Health + armour + shield over their maxima (bots' "below 40% total HP").</summary>
        public float TotalFraction => TotalMax > 0f ? (Health + Armour + Shield) / TotalMax : 0f;

        static float[] NewHitTable()
        {
            var t = new float[MaxUnits];
            for (int i = 0; i < t.Length; i++) t[i] = -999f;
            return t;
        }

        /// <summary>Set up pools and passive numbers from a hero. Armour and shield are carved out of the total.</summary>
        public void ApplyHero(HeroStats hero, AbilityData passive)
        {
            HeroKey = hero.Key;
            MaxArmour = hero.Armour;
            MaxShield = hero.Shield;
            MaxHealth = hero.TotalHealth - hero.Armour - hero.Shield;
            HeadshotMul = hero.HeadshotMul > 0f ? hero.HeadshotMul : CombatRules.HeadshotMul;
            Passive = hero.Passive;
            PassiveValue = passive != null ? passive.Value : 0f;
            PassiveRange = passive != null ? passive.Range : 0f;
            PassiveTime = passive != null ? passive.StatusTime : 0f;
            Refill();
        }

        /// <summary>Full health, armour and shield; overhealth gone.</summary>
        public void Refill()
        {
            Health = MaxHealth;
            Armour = MaxArmour;
            Shield = MaxShield;
            Overhealth = 0f;
            SinceAbsorb = 999f;
        }

        public void AddUlt(float amount)
        {
            Ult += amount;
            if (Ult > CombatRules.UltMax) Ult = CombatRules.UltMax;
            if (Ult < 0f) Ult = 0f;
        }

        public float DistanceTo(Combatant o) => CombatMath.Distance2D(X, Z, o.X, o.Z);
    }
}
