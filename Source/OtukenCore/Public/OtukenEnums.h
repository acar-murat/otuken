// Engine-light: OtukenCore depends on the Core module only (docs/SPEC.md 18.2.1). No UObjects here.
#pragma once

#include "CoreMinimal.h"

namespace Otuken
{
	/** Lore faction. Menu grouping and colours only: any hero may fight on either team. */
	enum class ESide : uint8
	{
		TengriHost = 0, // Tengri'nin Ordusu, heroes of the blue sky
		ErlikHorde = 1, // Erlik'in Ordasi, spirits of the underworld
	};

	/** Shared base kit. A hero's numbers are its kit's numbers plus per-hero overrides. */
	enum class EKit : uint8
	{
		Tank = 0,
		Wolf = 1,   // melee damage
		Archer = 2, // ranged damage
		Healer = 3, // support
	};

	/** Role shown to the player. Derived from the kit. */
	enum class ERole : uint8
	{
		Tank = 0,
		Damage = 1,
		Support = 2,
	};

	/** The six ability slots every hero has. */
	enum class EAbilitySlot : uint8
	{
		Fire = 0,    // primary fire
		Alt = 1,     // alt fire
		Skill1 = 2,  // E
		Skill2 = 3,  // Shift
		Ult = 4,     // Q, needs 100 charge, no cooldown
		Passive = 5, // always on
		Count
	};

	/**
	 * Every status a unit can carry. Re-applying keeps the longer remaining time and overwrites the value
	 * (see FStatusSet). Stun, Invuln and FeltShield were separate timers in Godot; here they are ordinary
	 * statuses with the same max/set behaviour.
	 */
	enum class EStatus : uint8
	{
		None = 0,
		Stun,         // no move, jump or actions
		Invuln,       // untouchable
		FeltShield,   // Alp's skill: frontal damage x0.15, own speed x0.6
		Blind,        // bots: sight 0; player: white overlay
		Reveal,       // HUD: health bar and diamond through terrain
		Mark,         // +25% damage taken
		Sight,        // holder sees every foe through terrain (HUD)
		Haste,        // speed + value
		Slow,         // speed - value
		Root,         // no move or jump, can still shoot and cast; cancels dashes
		Astray,       // player move reversed, bot wanders; fire and alt blocked
		Nightmare,    // x0.7 damage dealt
		Pinned,       // cannot act, speed x0.5
		Riding,       // Albasti on a chest: cannot act, carried, ghost
		Ring,         // Tepegoz: only headshots (or pure damage) hurt him
		Lament,       // x1.25 damage dealt
		Lament2,      // x1.5 damage dealt (Alp fell while LamentSource was up)
		LamentSource, // on Alp while his ult runs
		NoHeal,       // all healing blocked
		Burn,         // 2.5 damage every 0.5 s pulse (quiet)
		Swallowed,    // untouchable, invisible, carried; 15 pure damage every pulse
		Tether,       // Umay's Cradle String: 12.5 heal every pulse
		Pulled,       // +6 m/s toward Umay while beyond 5 m
		Hidden,       // Erlik's Hidden Soil: untouchable, sunk, no move or act
		Under,        // Sulmus' Up From Below: untouchable, sunk, no actions
		Disguise,     // Albasti's Shapeshift
		Count         // keep last
	};

	/** Game modes. Each map fixes its mode. */
	enum class EGameModeKind : uint8
	{
		Control = 0,    // Kut Agaci (map otuken)
		Ctf = 1,        // Tug Kapma (map orhun)
		Escort = 2,     // Goc (map ergenekon)
		Deathmatch = 3, // Olum Maci (map olum)
		Ffa = 4,        // Herkes Herkese (map herkes), offline only
	};

	/** Bot skill. Ally bots always use Ally. */
	enum class EDifficulty : uint8
	{
		Easy = 0,
		Normal = 1,
		Hard = 2,
		Ally = 3,
		/** A bot that replaced a human who left: uses the room difficulty profile [FIX 19.5.1]. */
		Replacement = 4,
	};

	/** Hero passives the damage, heal and kill rules need to know about. */
	enum class EPassive : uint8
	{
		None = 0,
		BraveMan,     // Alp: x0.75 from the front
		SoleSurvivor, // Asena: an ally within 12 m that would die lives on at 1 health, once per life
		SeventhFloor, // Mergen: x1.2 when > 1 m above the target
		SheIsNear,    // Umay: heal aura
		Giant,        // Tepegoz: headshots on him x3
		Guilt,        // Albasti: x1.3 against units guilty toward her team
		Tempter,      // Sulmus: each hit drains 3 ult from the target
		Tribute,      // Erlik: +8 ult whenever any unit dies within 15 m
		PackSense,    // Bozkurt: x1.15 against revealed targets
		SeatOfTheSky, // Ulgen: x0.85 from enemies more than 1 m below him
		Venom,        // Sahmaran: each hit blocks the target's healing for 1 s
		SpiritDrum,   // Kara Kam: heal aura
	};

	/** How an ability finds what it affects. */
	enum class EAbilityShape : uint8
	{
		None = 0,
		Melee,      // arc sweep in front (Arc = full arc)
		Projectile, // simulated projectile(s)
		Cone,       // everyone in range within Arc (half-angle) of facing
		Radius,     // everyone within Radius
		Targeted,   // one unit nearest the aim line within Range and Arc (half-angle)
		Dash,       // moves the caster
		Self,       // affects the caster only
		Zone,       // places a lasting area
		Summon,     // spawns minions
		Passive,    // always on
	};

	/** Projectile kinds. Gravity per kind lives in CombatRules::GravityFor. */
	enum class EProjectileKind : uint8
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
		SkyBolt,    // Ulgen
		VenomDart,  // Sahmaran
		VenomSpit,  // Sahmaran's alt, lobbed
		SpiritBolt, // Kara Kam
	};

	/** Lasting areas. */
	enum class EZoneKind : uint8
	{
		Trail = 0, // allies inside get Haste
		Snare,     // first grounded foe inside is rooted, snare used up
		Ember,     // foes inside: NoHeal refreshed and damage every pulse
		Dome,      // allies heal, foes slowed and damaged every pulse
	};

	/** Minions. */
	enum class ESummonKind : uint8
	{
		SpiritWolf = 0, // Asena's ult
		Shade = 1,      // Erlik's Judge of the Dead
	};

	/** Damage flags. */
	enum class EDamageFlags : uint8
	{
		None = 0,
		Headshot = 1 << 0,
		/** Bypasses untouchable and the Peri's Ring (only Toll of Sheep's swallow damage). */
		Pure = 1 << 1,
		/** No hit feedback (damage over time, zones). */
		Quiet = 1 << 2,
		Melee = 1 << 3,
		Projectile = 1 << 4,
		Ability = 1 << 5,
		OverTime = 1 << 6,
	};
	ENUM_CLASS_FLAGS(EDamageFlags);

	/** Why a damage call did or did not land. */
	enum class EDamageOutcome : uint8
	{
		Applied = 0,
		TargetDead,
		SameTeam,
		GodMode,
		Untouchable,
		RingBlocked,
	};

	/** Who runs the simulation. */
	enum class ESimRole : uint8
	{
		Offline = 0, // local match, this device is the authority
		Host = 1,    // listen server, this device is the authority
		Client = 2,  // replica: shows the host's match
	};

	/** Button bits in a player command. */
	enum class ECommandButtons : uint8
	{
		None = 0,
		Fire = 1 << 0,
		Alt = 1 << 1,
		Skill1 = 1 << 2,
		Skill2 = 1 << 3,
		Ult = 1 << 4,
		Jump = 1 << 5,
		Talk = 1 << 6,
		Reload = 1 << 7, // R (deliberate change from Godot: magazines)
	};
	ENUM_CLASS_FLAGS(ECommandButtons);
}
