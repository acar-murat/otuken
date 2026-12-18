// Engine-free: this folder must not use UnityEngine (see docs/ARCHITECTURE.md, "Core rules").
namespace Otuken.Core
{
    /// <summary>Lore faction. Menu grouping and colours only: any hero may fight on either team.</summary>
    public enum Side
    {
        TengriHost = 0, // Tengri'nin Ordusu, heroes of the blue sky
        ErlikHorde = 1, // Erlik'in Ordası, spirits of the underworld
    }

    /// <summary>Shared base kit. A hero's numbers are its kit's numbers plus per-hero overrides.</summary>
    public enum Kit
    {
        Tank = 0,
        Wolf = 1,   // melee damage
        Archer = 2, // ranged damage
        Healer = 3, // support
    }

    /// <summary>Role shown to the player. Derived from the kit.</summary>
    public enum Role
    {
        Tank = 0,
        Damage = 1,
        Support = 2,
    }

    /// <summary>The six ability slots every hero has.</summary>
    public enum AbilitySlot
    {
        Fire = 0,    // primary fire (LMB / fire button)
        Alt = 1,     // alt fire (RMB)
        Skill1 = 2,  // E
        Skill2 = 3,  // Shift
        Ult = 4,     // Q, needs 100 charge, no cooldown
        Passive = 5, // always on
    }

    /// <summary>
    /// Every status a unit can carry. Rule: re-applying keeps the longer remaining time and overwrites the
    /// value (see <see cref="StatusSet"/>). Stun, Invuln and FeltShield were separate float timers in the
    /// original; here they are ordinary statuses with the same max/set behaviour.
    /// </summary>
    public enum StatusId
    {
        None = 0,
        Stun,        // no move, jump or actions
        Invuln,      // untouchable (respawn 1.5, revive 2, Return of the Soul 2, Way Out 0.2, Sole Survivor 0.5)
        FeltShield,  // Alp's skill: frontal damage x0.15, own speed x0.6
        Blind,       // bots: sight 0; player: white overlay alpha = (left / 2) * 0.7
        Reveal,      // HUD: health bar and diamond through terrain at any range
        Mark,        // +25% damage taken from every source
        Sight,       // holder sees every foe through terrain (HUD)
        Haste,       // speed + value
        Slow,        // speed - value
        Root,        // no move or jump, can still shoot and use abilities; cancels dashes
        Astray,      // player move reversed, bot wanders; fire and alt blocked
        Nightmare,   // x0.7 damage dealt; bot sight 6 m; player sees foe markers only within 8 m
        Pinned,      // cannot act, speed x0.5 (Albastı rides the chest)
        Riding,      // Albastı on a chest: cannot act, carried, ghost (not sunk)
        Ring,        // Tepegöz: only headshots (or pure damage) hurt him
        Lament,      // x1.25 damage dealt
        Lament2,     // x1.5 damage dealt (Alp fell while LamentSource was up)
        LamentSource,// on Alp while his ult runs
        NoHeal,      // all healing blocked
        Burn,        // 2.5 damage every 0.5 s pulse (quiet)
        Swallowed,   // untouchable, invisible, carried; 15 pure damage every pulse
        Tether,      // Umay's Cradle String: 12.5 heal every pulse
        Pulled,      // +6 m/s toward Umay while beyond 5 m
        Hidden,      // Erlik's Hidden Soil: untouchable, sunk, no move or act, 10 heal every pulse
        Under,       // Şulmus' Up From Below: untouchable, sunk, no actions, steerable dash
        Disguise,    // Albastı's Shapeshift: ignored by bots and wolves, cannot touch flags
        Count,       // number of ids, keep last
    }

    /// <summary>Game modes. Each map fixes its mode.</summary>
    public enum GameMode
    {
        Control = 0,    // Kut Ağacı / Kut Tree (map otuken)
        Ctf = 1,        // Tuğ Kapma / Seize the Tuğ (map orhun)
        Escort = 2,     // Göç / The Exodus (map ergenekon)
        Deathmatch = 3, // Ölüm Maçı / Team Deathmatch (map olum)
        Ffa = 4,        // Herkes Herkese / Free-for-all (map herkes), offline only
    }

    /// <summary>Bot skill. Ally bots always use <see cref="Ally"/>.</summary>
    public enum Difficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
        Ally = 3,
        /// <summary>A bot that replaced a human who left: damage x1, no jitter, no reaction delay (as the original).</summary>
        Replacement = 4,
    }

    /// <summary>Hero passives the damage, heal and kill rules need to know about.</summary>
    public enum PassiveKind
    {
        None = 0,
        BraveMan,     // Alp: x0.75 from the front
        SoleSurvivor, // Asena: an ally within 12 m that would die lives on at 1 health, once per life
        SeventhFloor, // Mergen: x1.2 when > 1 m above the target
        SheIsNear,    // Umay: heal aura
        Giant,        // Tepegöz: headshots on him x3
        Guilt,        // Albastı: x1.3 against units guilty toward her team
        Tempter,      // Şulmus: each hit drains 3 ult from the target
        Tribute,      // Erlik: +8 ult whenever any unit dies within 15 m
        PackSense,    // Bozkurt: x1.15 against revealed targets
        SeatOfTheSky, // Ülgen: x0.85 from enemies more than 1 m below him
        Venom,        // Şahmaran: each hit blocks the target's healing for 1 s
        SpiritDrum,   // Kara Kam: heal aura
    }

    /// <summary>How an ability finds what it affects. Gameplay picks the implementation per hero anyway.</summary>
    public enum AbilityShape
    {
        None = 0,
        Melee,       // arc sweep in front (Arc = full arc)
        Projectile,  // simulated projectile(s)
        Cone,        // everyone in range within Arc (half-angle) of facing
        Radius,      // everyone within Radius
        Targeted,    // one unit nearest the aim line within Range and Arc (half-angle)
        Dash,        // moves the caster
        Self,        // affects the caster only
        Zone,        // places a lasting area
        Summon,      // spawns minions (spirit wolves, shades)
        Passive,     // always on
    }

    /// <summary>Projectile kinds. Gravity per kind lives in <see cref="CombatRules.GravityFor"/>.</summary>
    public enum ProjectileKind
    {
        Orb = 0,
        Arrow,
        Axe,
        Stone,
        Snare,
        Ember,
        Curse,
        Tamu,
        Light,
        Tengri,
        Astray,
        SkyBolt,    // Ülgen
        VenomDart,  // Şahmaran
        VenomSpit,  // Şahmaran's alt, lobbed
        SpiritBolt, // Kara Kam
    }

    /// <summary>Lasting areas. Kinds are reused across heroes with different radius and life.</summary>
    public enum ZoneKind
    {
        Trail = 0, // allies inside get Haste
        Snare,     // first grounded foe inside is rooted, snare used up
        Ember,     // foes inside: NoHeal refreshed and damage every pulse (Umay's spark, Şahmaran's spit)
        Dome,      // allies heal, foes slowed and damaged every pulse (Erlik's palace, Şahmaran's lair)
    }

    /// <summary>Minions.</summary>
    public enum SummonKind
    {
        SpiritWolf = 0, // Asena's ult
        Shade = 1,      // Erlik's Judge of the Dead
    }

    /// <summary>Damage flags.</summary>
    [System.Flags]
    public enum DamageFlags
    {
        None = 0,
        Headshot = 1 << 0,
        /// <summary>Bypasses untouchable and the Peri's Ring (only Toll of Sheep's swallow damage).</summary>
        Pure = 1 << 1,
        /// <summary>No hit feedback (damage over time, zones).</summary>
        Quiet = 1 << 2,
        Melee = 1 << 3,
        Projectile = 1 << 4,
        Ability = 1 << 5,
        OverTime = 1 << 6,
    }

    /// <summary>Why a damage call did or did not land.</summary>
    public enum DamageOutcome
    {
        Applied = 0,
        TargetDead,
        SameTeam,
        GodMode,
        Untouchable,
        RingBlocked,
    }

    /// <summary>Who runs the simulation.</summary>
    public enum NetRole
    {
        Offline = 0, // local match, this device is the authority
        Host = 1,    // listen server, this device is the authority
        Client = 2,  // replica: shows the host's match, simulates nothing
    }

    /// <summary>Button bits in a <see cref="PlayerCommand"/>.</summary>
    [System.Flags]
    public enum CommandButtons
    {
        None = 0,
        Fire = 1 << 0,
        Alt = 1 << 1,
        Skill1 = 1 << 2,
        Skill2 = 1 << 3,
        Ult = 1 << 4,
        Jump = 1 << 5,
        Talk = 1 << 6,
    }
}
