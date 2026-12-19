using System;
using System.Collections.Generic;

namespace Otuken.Core
{
    /// <summary>Keys for <see cref="AbilityData.Extra"/>. Add new keys here, never inline strings elsewhere.</summary>
    public static class AbilityKeys
    {
        public const string AimLift = "aimLift";             // added to aim.y before normalising (lobbed shots)
        public const string Count = "count";                 // projectiles per use
        public const string Spread = "spread";               // yaw step between projectiles (rad)
        public const string ZoneRadius = "zoneRadius";
        public const string ZoneLife = "zoneLife";
        public const string MaxActive = "maxActive";
        public const string DamagePerPulse = "damagePerPulse";
        public const string HealPerPulse = "healPerPulse";
        public const string ImpactHeal = "impactHeal";
        public const string ImpactHealRadius = "impactHealRadius";
        public const string FrontMul = "frontMul";
        public const string SpeedMul = "speedMul";           // own speed multiplier, or dash speed = kit speed x this
        public const string JumpUp = "jumpUp";
        public const string EndAfter = "endAfter";           // dash may end on landing after this many seconds
        public const string LandRadius = "landRadius";
        public const string ContactPad = "contactPad";       // dash touch = r + e.r + pad
        public const string Invuln = "invuln";
        public const string TrailInterval = "trailInterval";
        public const string TrailRadius = "trailRadius";
        public const string TrailLife = "trailLife";
        public const string TrailHaste = "trailHaste";
        public const string TrailHasteTime = "trailHasteTime";
        public const string DamageMul = "damageMul";
        public const string DamageMulFallen = "damageMulFallen";
        public const string Overhealth = "overhealth";
        public const string AllyRadius = "allyRadius";
        public const string FoeRadius = "foeRadius";
        public const string SummonCount = "summonCount";
        public const string SummonLife = "summonLife";
        public const string SummonAhead = "summonAhead";
        public const string SummonSpread = "summonSpread";
        public const string SummonSpeed = "summonSpeed";
        public const string SummonTurnRate = "summonTurnRate";
        public const string SummonHuntRange = "summonHuntRange";
        public const string SummonBite = "summonBite";
        public const string SummonBiteInterval = "summonBiteInterval";
        public const string SummonBitePad = "summonBitePad";
        public const string SearchRange = "searchRange";
        public const string FallbackRange = "fallbackRange";
        public const string FallbackAhead = "fallbackAhead";
        public const string FallbackHpFraction = "fallbackHpFraction";
        public const string ChargeMax = "chargeMax";
        public const string ChargeDelay = "chargeDelay";
        public const string ChargeTime = "chargeTime";
        public const string DownAimPitch = "downAimPitch";
        public const string DownAimSpeedMul = "downAimSpeedMul";
        public const string HomingRange = "homingRange";
        public const string HomingCone = "homingCone";
        public const string HomingRate = "homingRate";
        public const string TrenchHeight = "trenchHeight";
        public const string TrenchRadius = "trenchRadius";
        public const string TrenchStep = "trenchStep";
        public const string PullBeyond = "pullBeyond";
        public const string PullSpeed = "pullSpeed";
        public const string BreakRange = "breakRange";
        public const string ReviveRange = "reviveRange";
        public const string ReviveHealthFraction = "reviveHealthFraction";
        public const string ReviveOverhealth = "reviveOverhealth";
        public const string ReviveInvuln = "reviveInvuln";
        public const string HealRadius = "healRadius";
        public const string SelfFactor = "selfFactor";
        public const string CarryUp = "carryUp";
        public const string SpitAhead = "spitAhead";
        public const string SpitSpeed = "spitSpeed";
        public const string SpitUp = "spitUp";
        public const string SpitStun = "spitStun";
        public const string Crater = "crater";
        public const string LaunchUp = "launchUp";
        public const string Push = "push";
        public const string PushUp = "pushUp";
        public const string ThrowBack = "throwBack";
        public const string ThrowUp = "throwUp";
        public const string BotSight = "botSight";
        public const string PlayerMarkerRange = "playerMarkerRange";
        public const string AimRay = "aimRay";
        public const string FallTime = "fallTime";
        public const string Falloff = "falloff";
        public const string SlowRefresh = "slowRefresh";
        public const string NoHealRefresh = "noHealRefresh";
        public const string MinVelocity = "minVelocity";
        public const string Steerable = "steerable";         // 1 = move stick steers the dash
        public const string HealFraction = "healFraction";   // of max health
        public const string NeedOverhealthBelow = "needOverhealthBelow";
        public const string HurtFraction = "hurtFraction";
    }

    /// <summary>
    /// The spec baseline for all 12 heroes, in code. This is the single source the Editor uses to (re)generate
    /// HeroDefinition assets and what EditMode tests read. Designers tune the generated assets afterwards;
    /// regenerate only on purpose. All numbers are in metres, seconds and radians, already multiplied by M.
    /// </summary>
    public static class HeroCatalog
    {
        // ---- base kits ---------------------------------------------------------------------------------
        public const float TankHp = 525f, WolfHp = 262f, ArcherHp = 225f, HealerHp = 250f;
        public const float TankSpeed = 2.775f, WolfSpeed = 3.885f, ArcherSpeed = 3.2375f, HealerSpeed = 3.367f;
        public const float TankRadius = 0.592f, WolfRadius = 0.4625f, ArcherRadius = 0.444f, HealerRadius = 0.444f;
        public const float HealerAura = 13f;          // HP/s to allies; self gets half
        public const float AuraRadius = 3.145f;       // 1.7 M

        static List<HeroSpec> _all;
        static Dictionary<string, HeroSpec> _byKey;

        /// <summary>All heroes in menu order: the 8 original, then Bozkurt, Ülgen, Şahmaran, Kara Kam.</summary>
        public static IReadOnlyList<HeroSpec> All
        {
            get
            {
                if (_all == null) Build();
                return _all;
            }
        }

        public static HeroSpec Get(string key)
        {
            if (_all == null) Build();
            return key != null && _byKey.TryGetValue(key, out var h) ? h : null;
        }

        public static int IndexOf(string key)
        {
            var all = All;
            for (int i = 0; i < all.Count; i++) if (all[i].Stats.Key == key) return i;
            return -1;
        }

        public static Role RoleOf(Kit k) => k == Kit.Tank ? Role.Tank : (k == Kit.Healer ? Role.Support : Role.Damage);

        static void Build()
        {
            _all = new List<HeroSpec>
            {
                Alp(), Asena(), Mergen(), Umay(), Tepegoz(), Albasti(), Sulmus(), Erlik(),
                Bozkurt(), Ulgen(), Sahmaran(), Kam(),
            };
            _byKey = new Dictionary<string, HeroSpec>();
            foreach (var h in _all) _byKey[h.Stats.Key] = h;
        }

        // ---- helpers ---------------------------------------------------------------------------------------
        static NamedValue[] X(params (string key, float value)[] kv)
        {
            var a = new NamedValue[kv.Length];
            for (int i = 0; i < kv.Length; i++) a[i] = new NamedValue(kv[i].key, kv[i].value);
            return a;
        }

        static HeroStats Stats(string key, string name, Side side, Kit kit, PassiveKind passive, string color, int difficulty,
            string[] strong, string[] weak)
        {
            var s = new HeroStats
            {
                Key = key, DisplayName = name, Side = side, Kit = kit, Role = RoleOf(kit), Passive = passive,
                ColorHex = color, Difficulty = difficulty, ModelKey = key, StrongAgainst = strong, WeakAgainst = weak,
            };
            switch (kit)
            {
                case Kit.Tank: s.TotalHealth = TankHp; s.MoveSpeed = TankSpeed; s.CapsuleRadius = TankRadius; break;
                case Kit.Wolf: s.TotalHealth = WolfHp; s.MoveSpeed = WolfSpeed; s.CapsuleRadius = WolfRadius; break;
                case Kit.Archer: s.TotalHealth = ArcherHp; s.MoveSpeed = ArcherSpeed; s.CapsuleRadius = ArcherRadius; break;
                default: s.TotalHealth = HealerHp; s.MoveSpeed = HealerSpeed; s.CapsuleRadius = HealerRadius; break;
            }
            return s;
        }

        static AbilityData Melee(float cd, float dmg, float range, float arc) => new AbilityData
        {
            Slot = AbilitySlot.Fire, Shape = AbilityShape.Melee, Cooldown = cd, Damage = dmg, Range = range, Arc = arc,
        };

        static AbilityData Shot(float cd, float dmg, float speed, float range, float radius, ProjectileKind kind) => new AbilityData
        {
            Slot = AbilitySlot.Fire, Shape = AbilityShape.Projectile, Cooldown = cd, Damage = dmg, Speed = speed, Range = range,
            Radius = radius, Projectile = kind, Gravity = CombatRules.GravityFor(kind),
        };

        // Kit default weapons.
        static AbilityData TankFire() => Melee(0.55f, 42f, 1.295f, 1.7f);
        static AbilityData WolfFire() => Melee(0.28f, 22f, 0.925f, 1.4f);
        static AbilityData ArcherFire(ProjectileKind k) => Shot(0.42f, 30f, 17.575f, 11.84f, 0.148f, k);
        static AbilityData HealerFire(ProjectileKind k) => Shot(0.30f, 15f, 13.32f, 7.955f, 0.185f, k);

        static HeroSpec Spec(HeroStats s, AbilityData fire, AbilityData alt, AbilityData skill1, AbilityData skill2, AbilityData ult, AbilityData passive)
        {
            var h = new HeroSpec { Stats = s };
            fire.Slot = AbilitySlot.Fire;
            alt.Slot = AbilitySlot.Alt;
            skill1.Slot = AbilitySlot.Skill1;
            skill2.Slot = AbilitySlot.Skill2;
            ult.Slot = AbilitySlot.Ult;
            passive.Slot = AbilitySlot.Passive;
            if (passive.Shape == AbilityShape.None) passive.Shape = AbilityShape.Passive;
            h.Abilities[0] = fire; h.Abilities[1] = alt; h.Abilities[2] = skill1;
            h.Abilities[3] = skill2; h.Abilities[4] = ult; h.Abilities[5] = passive;
            return h;
        }

        // ---- Tengri's Host ------------------------------------------------------------------------------

        static HeroSpec Alp()
        {
            var s = Stats("alp", "Alp Er Tunga", Side.TengriHost, Kit.Tank, PassiveKind.BraveMan, "E8B54A", 1,
                new[] { "mergen", "sulmus" }, new[] { "albasti", "tepegoz" });
            s.Armour = 150f;
            return Spec(s,
                TankFire(),                                                                    // Khagan's Blade
                new AbilityData                                                                // Short Axe
                {
                    Shape = AbilityShape.Projectile, Cooldown = 4f, Damage = 50f, Speed = 21f, Range = 32f, Radius = 0.22f,
                    Projectile = ProjectileKind.Axe, Gravity = 9f, Extra = X((AbilityKeys.AimLift, 0.1f)),
                },
                new AbilityData                                                                // Felt Shield
                {
                    Shape = AbilityShape.Self, Cooldown = 9f, Duration = 3f, Status = StatusId.FeltShield, StatusTime = 3f,
                    Extra = X((AbilityKeys.FrontMul, CombatRules.FeltShieldMul), (AbilityKeys.SpeedMul, CombatRules.FeltShieldSpeedMul)),
                },
                new AbilityData                                                                // Tiger's Leap
                {
                    Shape = AbilityShape.Dash, Cooldown = 8f, Speed = 14f, Duration = 0.9f, Damage = 40f, Radius = 2.8f,
                    Status = StatusId.Stun, StatusTime = 0.8f,
                    Extra = X((AbilityKeys.JumpUp, 7.5f), (AbilityKeys.EndAfter, 0.2f), (AbilityKeys.LandRadius, 2.8f)),
                },
                new AbilityData                                                                // Lament of the Brave
                {
                    Shape = AbilityShape.Radius, Radius = 12f, Duration = 8f,
                    Status = StatusId.Lament, StatusTime = 8f, Status2 = StatusId.LamentSource, Status2Time = 8f,
                    Extra = X((AbilityKeys.DamageMul, CombatRules.LamentMul), (AbilityKeys.DamageMulFallen, CombatRules.Lament2Mul),
                              (AbilityKeys.Overhealth, 75f)),
                },
                new AbilityData { Value = 0.75f, Arc = CombatRules.FrontHalfAngle });          // Brave Man
        }

        static HeroSpec Asena()
        {
            var s = Stats("asena", "Asena", Side.TengriHost, Kit.Wolf, PassiveKind.SoleSurvivor, "C3CCD6", 2,
                new[] { "mergen", "erlik" }, new[] { "tepegoz", "alp" });
            return Spec(s,
                WolfFire(),                                                                    // Fangs of Ergenekon
                new AbilityData                                                                // Sling
                {
                    Shape = AbilityShape.Projectile, Cooldown = 1.2f, Damage = 20f, Speed = 34f, Range = 26f, Radius = 0.1f,
                    Projectile = ProjectileKind.Stone, Gravity = 3f,
                },
                new AbilityData                                                                // Sirius
                {
                    Shape = AbilityShape.Cone, Cooldown = 10f, Range = 12f, Arc = 0.55f, LineOfSight = true,
                    Status = StatusId.Blind, StatusTime = 2f, Status2 = StatusId.Reveal, Status2Time = 4f,
                },
                new AbilityData                                                                // The Way Out
                {
                    Shape = AbilityShape.Dash, Cooldown = 7f, Speed = 20f, Duration = 0.26f, Damage = 45f,
                    Extra = X((AbilityKeys.ContactPad, 0.3f), (AbilityKeys.Invuln, 0.2f), (AbilityKeys.TrailInterval, 0.07f),
                              (AbilityKeys.TrailRadius, 1.4f), (AbilityKeys.TrailLife, 5f), (AbilityKeys.TrailHaste, 0.35f),
                              (AbilityKeys.TrailHasteTime, 1.2f)),
                },
                new AbilityData                                                                // Leader of the Pack
                {
                    Shape = AbilityShape.Summon, Radius = 15f, Duration = 8f,
                    Status = StatusId.Haste, StatusTime = 8f, StatusValue = 0.3f, Status2 = StatusId.Sight, Status2Time = 8f,
                    Extra = X((AbilityKeys.SummonCount, 3f), (AbilityKeys.SummonLife, 7f), (AbilityKeys.SummonAhead, 0.6f),
                              (AbilityKeys.SummonSpread, 0.7f), (AbilityKeys.SummonHuntRange, 16.65f), (AbilityKeys.SummonTurnRate, 10f),
                              (AbilityKeys.SummonSpeed, 5.365f), (AbilityKeys.SummonBite, 14f), (AbilityKeys.SummonBiteInterval, 0.45f),
                              (AbilityKeys.SummonBitePad, 0.2f)),
                },
                new AbilityData { Range = 12f, Status = StatusId.Invuln, StatusTime = 0.5f });  // Sole Survivor
        }

        static HeroSpec Mergen()
        {
            var s = Stats("mergen", "Mergen", Side.TengriHost, Kit.Archer, PassiveKind.SeventhFloor, "9BE37A", 2,
                new[] { "tepegoz", "erlik" }, new[] { "asena", "albasti" });
            var fire = ArcherFire(ProjectileKind.Arrow);                                       // Bow of the Seventh Sky
            fire.Extra = X((AbilityKeys.ChargeMax, 60f), (AbilityKeys.ChargeDelay, 0.4f), (AbilityKeys.ChargeTime, 1f),
                           (AbilityKeys.DownAimPitch, -0.05f), (AbilityKeys.DownAimSpeedMul, 1.25f));
            return Spec(s,
                fire,
                new AbilityData                                                                // Hunter's Snare
                {
                    Shape = AbilityShape.Projectile, Cooldown = 10f, Speed = 15f, Range = 24f, Radius = 0.12f,
                    Projectile = ProjectileKind.Snare, Gravity = 14f, Status = StatusId.Root, StatusTime = 1.5f,
                    Extra = X((AbilityKeys.AimLift, 0.2f), (AbilityKeys.ZoneRadius, 1.3f), (AbilityKeys.ZoneLife, 20f),
                              (AbilityKeys.MaxActive, 2f)),
                },
                new AbilityData                                                                // Judgment
                {
                    Shape = AbilityShape.Targeted, Cooldown = 9f, Range = 35f, Arc = 0.2f, ArcBot = 0.4f, LineOfSight = true,
                    Status = StatusId.Mark, StatusTime = 6f, StatusValue = CombatRules.MarkMul,
                },
                new AbilityData                                                                // White Horse
                {
                    Shape = AbilityShape.Dash, Cooldown = 8f, Speed = 9.38875f, Duration = 0.8f,
                    Extra = X((AbilityKeys.SpeedMul, 2.9f), (AbilityKeys.Steerable, 1f), (AbilityKeys.MinVelocity, 0.5f)),
                },
                new AbilityData                                                                // Arrow of Tengri
                {
                    Shape = AbilityShape.Projectile, Damage = 170f, Speed = 28f, Range = 54f, Radius = 0.26f,
                    Projectile = ProjectileKind.Tengri, Pierce = true, Ghost = true,
                    Extra = X((AbilityKeys.HomingRange, 30f), (AbilityKeys.HomingCone, 0.6f), (AbilityKeys.HomingRate, 3f),
                              (AbilityKeys.TrenchHeight, 3f), (AbilityKeys.TrenchRadius, 1.1f), (AbilityKeys.TrenchStep, 2.2f)),
                },
                new AbilityData { Value = 1.2f, Range = 1f });                                 // Seventh Floor
        }

        static HeroSpec Umay()
        {
            var s = Stats("umay", "Umay", Side.TengriHost, Kit.Healer, PassiveKind.SheIsNear, "F6E6B8", 2,
                new[] { "sulmus", "albasti" }, new[] { "asena", "mergen" });
            s.Shield = 75f;
            var fire = HealerFire(ProjectileKind.Light);                                       // Tresses of Light
            fire.Heal = 20f;
            return Spec(s,
                fire,
                new AbilityData { Shape = AbilityShape.Radius, Cooldown = 8f, Heal = 90f, Radius = 4.4f },   // Mother's Blessing
                new AbilityData                                                                // Cradle String
                {
                    Shape = AbilityShape.Targeted, Cooldown = 10f, Range = 18f, Arc = 0.5f, Duration = 5f,
                    Status = StatusId.Tether, StatusTime = 5f,
                    Extra = X((AbilityKeys.FallbackRange, 15f), (AbilityKeys.FallbackHpFraction, 0.98f), (AbilityKeys.HealPerPulse, 12.5f),
                              (AbilityKeys.PullBeyond, 5f), (AbilityKeys.PullSpeed, 6f), (AbilityKeys.BreakRange, 18f)),
                },
                new AbilityData                                                                // Od Ana's Spark
                {
                    Shape = AbilityShape.Projectile, Cooldown = 9f, Speed = 16f, Range = 24f, Radius = 0.15f,
                    Projectile = ProjectileKind.Ember, Gravity = 14f, Status = StatusId.NoHeal, StatusTime = 0.6f,
                    Extra = X((AbilityKeys.AimLift, 0.18f), (AbilityKeys.ZoneRadius, 3f), (AbilityKeys.ZoneLife, 4f),
                              (AbilityKeys.DamagePerPulse, 6f), (AbilityKeys.NoHealRefresh, 0.6f)),
                },
                new AbilityData                                                                // Return of the Soul
                {
                    Shape = AbilityShape.Radius, Radius = 6f, Status = StatusId.Invuln, StatusTime = 2f,
                    Extra = X((AbilityKeys.ReviveRange, 15f), (AbilityKeys.ReviveHealthFraction, 0.5f), (AbilityKeys.ReviveOverhealth, 50f),
                              (AbilityKeys.ReviveInvuln, 2f), (AbilityKeys.HealRadius, 6f)),
                },
                new AbilityData { Heal = HealerAura, Radius = AuraRadius, Extra = X((AbilityKeys.SelfFactor, 0.5f)) }); // She Is Near
        }

        // ---- Erlik's Horde --------------------------------------------------------------------------------

        static HeroSpec Tepegoz()
        {
            var s = Stats("tepegoz", "Tepegöz", Side.ErlikHorde, Kit.Tank, PassiveKind.Giant, "B5834F", 1,
                new[] { "asena", "umay" }, new[] { "mergen", "sulmus" });
            s.TotalHealth = 700f;
            s.Armour = 200f;
            s.HeadshotMul = CombatRules.GiantHeadshotMul;
            return Spec(s,
                Melee(0.65f, 48f, 1.48f, 1.9f),                                                // Shepherd's Club
                new AbilityData                                                                // Stamp
                {
                    Shape = AbilityShape.Cone, Cooldown = 5f, Range = 6f, Arc = 0.7f, LineOfSight = true, Damage = 35f,
                    Status = StatusId.Slow, StatusTime = 2f, StatusValue = 0.4f,
                },
                new AbilityData { Shape = AbilityShape.Self, Cooldown = 12f, Duration = 5f, Status = StatusId.Ring, StatusTime = 5f }, // The Peri's Ring
                new AbilityData                                                                // Toll of Sheep
                {
                    Shape = AbilityShape.Targeted, Cooldown = 11f, Range = 3.8f, Arc = 0.9f,
                    Status = StatusId.Swallowed, StatusTime = 2f,
                    Extra = X((AbilityKeys.DamagePerPulse, 15f), (AbilityKeys.CarryUp, 0.6f), (AbilityKeys.SpitAhead, 2.2f),
                              (AbilityKeys.SpitSpeed, 6f), (AbilityKeys.SpitUp, 4f), (AbilityKeys.SpitStun, 0.4f)),
                },
                new AbilityData                                                                // Earthshaker
                {
                    Shape = AbilityShape.Radius, Radius = 4.625f, Damage = 70f, Status = StatusId.Stun, StatusTime = 1.6f,
                    Extra = X((AbilityKeys.Crater, 3f), (AbilityKeys.LaunchUp, 6f), (AbilityKeys.Push, 1.48f)),
                },
                new AbilityData { Value = CombatRules.GiantHeadshotMul });                     // Giant
        }

        static HeroSpec Albasti()
        {
            var s = Stats("albasti", "Albastı", Side.ErlikHorde, Kit.Wolf, PassiveKind.Guilt, "FF9A6A", 3,
                new[] { "mergen", "umay" }, new[] { "alp", "tepegoz" });
            s.Shield = 50f;
            s.Gait = new Gait(2.4f, 0.45f, "", true);
            return Spec(s,
                Melee(0.26f, 24f, 0.925f, 1.4f),                                               // Night Claws
                new AbilityData                                                                // Lung Thief
                {
                    Shape = AbilityShape.Dash, Cooldown = 5f, Speed = 17f, Duration = 0.2f, Damage = 35f, Heal = 35f,
                    Extra = X((AbilityKeys.ContactPad, 0.3f)),
                },
                new AbilityData                                                                // Ride the Chest
                {
                    Shape = AbilityShape.Targeted, Cooldown = 10f, Range = 9f, Arc = 0.5f, ArcBot = 0.8f, Duration = 2.5f,
                    Status = StatusId.Pinned, StatusTime = 2.5f, Status2 = StatusId.Riding, Status2Time = 2.5f,
                    Extra = X((AbilityKeys.DamagePerPulse, 12.5f), (AbilityKeys.SpeedMul, 0.5f), (AbilityKeys.ThrowBack, 4f),
                              (AbilityKeys.ThrowUp, 5f)),
                },
                new AbilityData                                                                // Shapeshift
                {
                    Shape = AbilityShape.Self, Cooldown = 12f, Duration = 6f,
                    Status = StatusId.Disguise, StatusTime = 6f, Status2 = StatusId.Haste, Status2Time = 6f, Status2Value = 0.2f,
                },
                new AbilityData                                                                // Nightmare
                {
                    Shape = AbilityShape.Radius, Radius = 16f, Status = StatusId.Nightmare, StatusTime = 6f,
                    Extra = X((AbilityKeys.DamageMul, CombatRules.NightmareMul), (AbilityKeys.BotSight, 6f), (AbilityKeys.PlayerMarkerRange, 8f)),
                },
                new AbilityData { Value = 1.3f, Duration = CombatRules.GuiltTime });           // Guilt
        }

        static HeroSpec Sulmus()
        {
            var s = Stats("sulmus", "Şulmus", Side.ErlikHorde, Kit.Archer, PassiveKind.Tempter, "B98AFF", 3,
                new[] { "tepegoz", "alp" }, new[] { "asena", "mergen" });
            s.Shield = 75f;
            return Spec(s,
                ArcherFire(ProjectileKind.Curse),                                              // Curse Bolts
                new AbilityData                                                                // Hex Fan
                {
                    Shape = AbilityShape.Projectile, Cooldown = 7f, Damage = 28f, Speed = 18.5f, Range = 11f, Radius = 0.15f,
                    Projectile = ProjectileKind.Curse, Extra = X((AbilityKeys.Count, 5f), (AbilityKeys.Spread, 0.12f)),
                },
                new AbilityData                                                                // Lead Astray
                {
                    Shape = AbilityShape.Projectile, Cooldown = 9f, Damage = 20f, Speed = 24f, Range = 22f, Radius = 0.14f,
                    Projectile = ProjectileKind.Astray, Status = StatusId.Astray, StatusTime = 2.5f,
                },
                new AbilityData                                                                // Up From Below
                {
                    Shape = AbilityShape.Dash, Cooldown = 9f, Speed = 6.475f, Duration = 1.5f, Status = StatusId.Under, StatusTime = 1.5f,
                    Extra = X((AbilityKeys.SpeedMul, 2f), (AbilityKeys.Steerable, 1f)),
                },
                new AbilityData                                                                // Black Comet
                {
                    Shape = AbilityShape.Radius, Radius = 4.5f, Damage = 130f, Duration = 1.2f,
                    Extra = X((AbilityKeys.AimRay, 45f), (AbilityKeys.FallbackAhead, 20f), (AbilityKeys.FallTime, 1.2f),
                              (AbilityKeys.Crater, 3f), (AbilityKeys.LaunchUp, 5f), (AbilityKeys.Falloff, 0.6f)),
                },
                new AbilityData { Value = 3f });                                               // Tempter
        }

        static HeroSpec Erlik()
        {
            var s = Stats("erlik", "Erlik", Side.ErlikHorde, Kit.Healer, PassiveKind.Tribute, "E0566E", 2,
                new[] { "alp", "tepegoz" }, new[] { "asena", "albasti" });
            s.Armour = 75f;
            var fire = HealerFire(ProjectileKind.Tamu);                                        // Tamu Fire
            fire.Speed = 14.8f;
            fire.Status = StatusId.Burn;
            fire.StatusTime = 3f;
            fire.Extra = X((AbilityKeys.DamagePerPulse, 2.5f), (AbilityKeys.ImpactHeal, 12f), (AbilityKeys.ImpactHealRadius, 2.5f));
            return Spec(s,
                fire,
                new AbilityData                                                                // Anvil Strike
                {
                    Shape = AbilityShape.Cone, Cooldown = 4f, Range = 3f, Arc = 0.9f, Damage = 40f,
                    Extra = X((AbilityKeys.LaunchUp, 5f), (AbilityKeys.Push, 1.6f), (AbilityKeys.PushUp, 0.2f)),
                },
                new AbilityData                                                                // Judge of the Dead
                {
                    Shape = AbilityShape.Summon, Cooldown = 14f,
                    Extra = X((AbilityKeys.SearchRange, 15f), (AbilityKeys.FallbackAhead, 1.2f), (AbilityKeys.SummonLife, 8f),
                              (AbilityKeys.SummonSpeed, 4.44f), (AbilityKeys.SummonBite, 18f), (AbilityKeys.SummonBiteInterval, 0.5f)),
                },
                new AbilityData                                                                // Hidden Soil
                {
                    Shape = AbilityShape.Targeted, Cooldown = 12f, Range = 15f, Arc = 0.4f, Status = StatusId.Hidden, StatusTime = 3f,
                    Extra = X((AbilityKeys.HealPerPulse, 10f)),
                },
                new AbilityData                                                                // Copper Palace
                {
                    Shape = AbilityShape.Zone, Radius = 6.5f, Duration = 8f, Status = StatusId.Slow, StatusTime = 0.3f, StatusValue = 0.45f,
                    Extra = X((AbilityKeys.HealPerPulse, 15f), (AbilityKeys.DamagePerPulse, 5f), (AbilityKeys.SlowRefresh, 0.3f)),
                },
                new AbilityData { Value = 8f, Range = KillRules.TributeRadius });              // Tribute
        }

        // ---- heroes added on the 2026 Unity branch ------------------------------------------------------

        static HeroSpec Bozkurt()
        {
            var s = Stats("bozkurt", "Bozkurt", Side.TengriHost, Kit.Wolf, PassiveKind.PackSense, "8FA9BC", 2,
                new[] { "albasti", "mergen", "sahmaran" }, new[] { "tepegoz", "alp", "erlik" });
            s.MoveSpeed = WolfSpeed * 1.05f;
            s.ModelKey = "asena";
            s.Gait = new Gait(2.1f, 0.8f, "light");
            return Spec(s,
                Melee(0.28f, 21f, 0.925f, 1.4f),                                               // Grey Claws
                new AbilityData                                                                // Howl
                {
                    Shape = AbilityShape.Targeted, Cooldown = 8f, Range = 25f, Arc = 0.35f, ArcBot = 0.6f, LineOfSight = true,
                    Status = StatusId.Reveal, StatusTime = 5f, Status2 = StatusId.Mark, Status2Time = 4f, Status2Value = CombatRules.MarkMul,
                },
                new AbilityData                                                                // Ergenekon Path
                {
                    Shape = AbilityShape.Dash, Cooldown = 9f, Speed = 20f, Duration = 0.26f, Damage = 40f,
                    Extra = X((AbilityKeys.ContactPad, 0.3f), (AbilityKeys.TrailRadius, 2.2f), (AbilityKeys.TrailLife, 4f),
                              (AbilityKeys.TrailHaste, 0.35f), (AbilityKeys.TrailHasteTime, 1.2f)),
                },
                new AbilityData                                                                // Keen Nose
                {
                    Shape = AbilityShape.Radius, Cooldown = 12f, Radius = 20f, Status = StatusId.Reveal, StatusTime = 4f,
                    Status2 = StatusId.Haste, Status2Time = 3f, Status2Value = 0.3f,
                },
                new AbilityData                                                                // Grey Wolf's Road
                {
                    Shape = AbilityShape.Radius, Radius = 14f, Duration = 6f, Status = StatusId.Haste, StatusTime = 6f, StatusValue = 0.35f,
                    Status2 = StatusId.Reveal, Status2Time = 6f,
                    Extra = X((AbilityKeys.Overhealth, 50f), (AbilityKeys.AllyRadius, 14f), (AbilityKeys.FoeRadius, 30f)),
                },
                new AbilityData { Value = 1.15f });                                            // Pack Sense
        }

        static HeroSpec Ulgen()
        {
            var s = Stats("ulgen", "Ülgen", Side.TengriHost, Kit.Archer, PassiveKind.SeatOfTheSky, "8FD6FF", 2,
                new[] { "erlik", "albasti", "asena" }, new[] { "mergen", "sulmus" });
            s.ModelKey = "mergen";
            s.Gait = new Gait(2.6f, 0.3f, "light");
            var fire = ArcherFire(ProjectileKind.SkyBolt);                                     // Sky Bolts
            fire.Damage = 26f;
            fire.Speed = 17.575f * 1.15f;
            return Spec(s,
                fire,
                new AbilityData                                                                // Thunderclap
                {
                    Shape = AbilityShape.Radius, Cooldown = 6f, Radius = 4f, Damage = 30f,
                    Status = StatusId.Slow, StatusTime = 1.5f, StatusValue = 0.4f,
                },
                new AbilityData                                                                // Sky Ward
                {
                    Shape = AbilityShape.Targeted, Cooldown = 12f, Range = 18f, Arc = 0.5f,
                    Extra = X((AbilityKeys.Overhealth, 80f), (AbilityKeys.HurtFraction, 0.6f)),
                },
                new AbilityData                                                                // Lightning
                {
                    Shape = AbilityShape.Targeted, Cooldown = 9f, Range = 30f, Arc = 0.18f, ArcBot = 0.4f, LineOfSight = true,
                    Damage = 60f, Status = StatusId.Blind, StatusTime = 1f,
                },
                new AbilityData                                                                // Wrath of the Sky
                {
                    Shape = AbilityShape.Radius, Radius = 9f, Damage = 110f, Status = StatusId.Root, StatusTime = 1.2f,
                },
                new AbilityData { Value = 0.85f, Range = 1f });                                // Seat of the Sky
        }

        static HeroSpec Sahmaran()
        {
            var s = Stats("sahmaran", "Şahmaran", Side.ErlikHorde, Kit.Archer, PassiveKind.Venom, "5FD38A", 2,
                new[] { "umay", "ulgen", "albasti" }, new[] { "mergen", "asena" });
            s.TotalHealth = 240f;
            s.ModelKey = "albasti";
            s.Gait = new Gait(2.6f, 0.3f, "", true);
            var fire = ArcherFire(ProjectileKind.VenomDart);                                   // Venom Darts
            fire.Damage = 24f;
            return Spec(s,
                fire,
                new AbilityData                                                                // Venom Spit
                {
                    Shape = AbilityShape.Projectile, Cooldown = 8f, Speed = 16f, Range = 24f, Radius = 0.15f,
                    Projectile = ProjectileKind.VenomSpit, Gravity = 6f, Status = StatusId.NoHeal, StatusTime = 0.6f,
                    Extra = X((AbilityKeys.AimLift, 0.12f), (AbilityKeys.ZoneRadius, 3f), (AbilityKeys.ZoneLife, 4f),
                              (AbilityKeys.DamagePerPulse, 6f), (AbilityKeys.NoHealRefresh, 0.6f)),
                },
                new AbilityData                                                                // Serpent's Gaze
                {
                    Shape = AbilityShape.Targeted, Cooldown = 12f, Range = 14f, Arc = 0.3f, ArcBot = 0.5f,
                    Status = StatusId.Root, StatusTime = 1.5f, Status2 = StatusId.Reveal, Status2Time = 3f,
                },
                new AbilityData                                                                // Shed Skin
                {
                    Shape = AbilityShape.Self, Cooldown = 14f, Heal = 60f, Status = StatusId.Haste, StatusTime = 2f, StatusValue = 0.5f,
                    Status2 = StatusId.Invuln, Status2Time = 0.4f,
                },
                new AbilityData                                                                // Queen of Serpents
                {
                    Shape = AbilityShape.Zone, Radius = 6f, Duration = 6f, Status = StatusId.Slow, StatusTime = 0.3f, StatusValue = 0.45f,
                    Extra = X((AbilityKeys.HealPerPulse, 15f), (AbilityKeys.DamagePerPulse, 5f), (AbilityKeys.SlowRefresh, 0.3f)),
                },
                new AbilityData { Status = StatusId.NoHeal, StatusTime = 1f });                // Venom
        }

        static HeroSpec Kam()
        {
            var s = Stats("kam", "Kara Kam", Side.ErlikHorde, Kit.Healer, PassiveKind.SpiritDrum, "D9A441", 2,
                new[] { "albasti", "asena" }, new[] { "mergen", "sulmus" });
            s.TotalHealth = 260f;
            s.ModelKey = "umay";
            s.Gait = new Gait(2.6f, 0.55f, "light");
            return Spec(s,
                HealerFire(ProjectileKind.SpiritBolt),                                         // Spirit Bolts
                new AbilityData                                                                // Drumbeat
                {
                    Shape = AbilityShape.Radius, Cooldown = 9f, Radius = 6f, Heal = 30f, Status = StatusId.Haste, StatusTime = 3f, StatusValue = 0.25f,
                },
                new AbilityData                                                                // Spirit Call
                {
                    Shape = AbilityShape.Targeted, Cooldown = 10f, Range = 18f, Arc = 0.5f, Heal = 80f, LineOfSight = true,
                    Extra = X((AbilityKeys.Overhealth, 30f), (AbilityKeys.FallbackRange, 15f), (AbilityKeys.FallbackHpFraction, 0.98f),
                              (AbilityKeys.NeedOverhealthBelow, 30f)),
                },
                new AbilityData                                                                // Trance
                {
                    Shape = AbilityShape.Cone, Cooldown = 12f, Range = 10f, Arc = 1.0471976f, LineOfSight = true,
                    Status = StatusId.Blind, StatusTime = 1.5f, Status2 = StatusId.Slow, Status2Time = 1.5f, Status2Value = 0.3f,
                },
                new AbilityData                                                                // Spirit Shield
                {
                    Shape = AbilityShape.Radius, Radius = 10f, Status = StatusId.Invuln, StatusTime = 2.5f,
                    Extra = X((AbilityKeys.HealFraction, 0.5f)),
                },
                new AbilityData { Heal = 10f, Radius = AuraRadius, Extra = X((AbilityKeys.SelfFactor, 0.5f)) }); // Spirit Drum
        }
    }
}
