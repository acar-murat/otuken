#pragma once

#include "CoreMinimal.h"
#include "Combatant.h"

namespace Otuken
{
	/**
	 * One damage call. "From" is where the hit comes from (projectile position at the start of the tick, the
	 * attacker for melee, dashes and most abilities, the zone centre for zones). Rule space, metres.
	 */
	struct FDamageEvent
	{
		float Amount = 0.f;
		float FromX = 0.f, FromZ = 0.f;
		EDamageFlags Flags = EDamageFlags::None;

		FDamageEvent() = default;
		FDamageEvent(float InAmount, float InFromX, float InFromZ, EDamageFlags InFlags = EDamageFlags::None)
			: Amount(InAmount), FromX(InFromX), FromZ(InFromZ), Flags(InFlags) {}

		bool IsHeadshot() const { return EnumHasAnyFlags(Flags, EDamageFlags::Headshot); }
		bool IsPure() const { return EnumHasAnyFlags(Flags, EDamageFlags::Pure); }
	};

	/** What a damage call did. */
	struct FDamageResult
	{
		EDamageOutcome Outcome = EDamageOutcome::Applied;
		/** Post-multiplier amount including what pools absorbed (credited as dealt and as ult). */
		float Amount = 0.f;
		float FromOverhealth = 0.f, FromShield = 0.f, FromArmour = 0.f;
		float HealthLost = 0.f;
		bool bSaved = false;      // Sole Survivor kept the target at 1 health
		int32 SaverIndex = -1;
		bool bKilled = false;

		bool Landed() const { return Outcome == EDamageOutcome::Applied; }
	};

	/** Finds a Sole Survivor saver for a target about to die. Gameplay may supply its own. */
	class IDeathSaveLocator
	{
	public:
		virtual ~IDeathSaveLocator() = default;
		virtual FCombatant* FindSaver(const FCombatant& Target) const = 0;
	};

	/** Scans a list of combatants for a living Sole Survivor saver (the default locator). */
	class OTUKENCORE_API FRosterSaveLocator : public IDeathSaveLocator
	{
	public:
		explicit FRosterSaveLocator(TArrayView<FCombatant* const> InAll) : All(InAll) {}
		virtual FCombatant* FindSaver(const FCombatant& Target) const override;
	private:
		TArrayView<FCombatant* const> All;
	};

	/**
	 * The single damage function (docs/SPEC.md 3.3). Order is fixed and must not change:
	 *  1. target dead, same team as source (no friendly fire, no self damage) or god mode: nothing
	 *  2. stamp the source's hit time on the target (assists), even if blocked below
	 *  3. target untouchable and not pure: nothing
	 *  4. target has Ring and the hit is neither headshot nor pure: nothing
	 *  5. x source DamageMul (bot difficulty)
	 *  6. headshot: x target HeadshotMul (1.5, Tepegoz 3)
	 *  7. source Lament2 x1.5, else Lament x1.25
	 *  8. source Nightmare x0.7
	 *  9. target Mark x1.25
	 * 10. source passive hook: PackSense x1.15 on a revealed target; Venom gives the target NoHeal 1 s
	 * 11. target passive hook: SeatOfTheSky x0.85 when more than 1 m above the source
	 * 12. source SeventhFloor and more than 1 m above the target: x1.2
	 * 13. source Guilt and target guilty toward the source's team: x1.3
	 * 14. "from" within 1.25 rad of target facing: BraveMan x0.75; FeltShield x0.15
	 * 15. pools: overhealth, then shield, then armour (takes 70%, spill converted back to full value)
	 * 16. Sole Survivor: would die and a saver is near: health stays at 1, 0.5 s invuln
	 * 17. health -= rest; source Dealt += amount, Ult += amount / 6; Tempter drains 3 ult from the target
	 * 18. health <= 0: Killed (then call KillRules::Apply)
	 */
	namespace DamagePipeline
	{
		OTUKENCORE_API FDamageResult Apply(FCombatant* Src, FCombatant& Tgt, const FDamageEvent& E, float Now, const IDeathSaveLocator* Saver = nullptr);
		/** Overhealth, shield, armour. Resets the shield-regen delay even when all was absorbed. Returns what is left for health. */
		OTUKENCORE_API float Absorb(FCombatant& T, float D, FDamageResult& R);
		OTUKENCORE_API float Absorb(FCombatant& T, float D);
		OTUKENCORE_API bool IsGuiltyToward(const FCombatant& C, int32 Team, float Now);
		/** A living SoleSurvivor unit on the target's team, not the target, within PassiveRange, save unused. First wins. */
		OTUKENCORE_API FCombatant* FindSoleSurvivor(TArrayView<FCombatant* const> All, const FCombatant& Target);
	}

	/** Healing: health, then armour, then shield. Never creates overhealth. */
	namespace HealRules
	{
		/** Returns the amount actually healed. Src may be null (spawn area, cart, kits: no ult charge). */
		OTUKENCORE_API float Apply(FCombatant* Src, FCombatant& Tgt, float Amount);
		/** Raise overhealth to at least this much (Lament 75, revive 50, Sky Ward 80 ...). */
		OTUKENCORE_API void GrantOverhealth(FCombatant& Tgt, float AtLeast);
	}

	/** Per-tick pool upkeep and passive ult charge. */
	namespace PoolRules
	{
		OTUKENCORE_API void Tick(FCombatant& C, float Dt);
	}

	/** What a kill changed. */
	struct FKillResult
	{
		int32 KillerIndex = -1;
		int32 VictimIndex = -1;
		bool bLamentFallen = false;
		TArray<int32> Assists;
		int32 TributeCount = 0;
		int32 KillerStreak = 0;
	};

	/** Death rules. Gameplay still releases swallowed victims, drops flags, plays effects. */
	namespace KillRules
	{
		inline constexpr float TributeRadius = 15.f;

		/** Killer: the source of the fatal hit (wolves, shades and DoT credit their owner). May be null. */
		OTUKENCORE_API FKillResult Apply(FCombatant& Victim, FCombatant* Killer, float Now, TArrayView<FCombatant* const> All);
		/** Back to life at spawn: statuses cleared, pools full, 1.5 s protection, save flag reset. */
		OTUKENCORE_API void Respawn(FCombatant& C);
		/** Umay's Return of the Soul on a dead ally. */
		OTUKENCORE_API void Revive(FCombatant& C, float HealthFraction = 0.5f, float Overhealth = 50.f, float Invuln = 2.f);
		/** Changing hero resets ult charge to 0. */
		OTUKENCORE_API void ChangeHero(FCombatant& C, const FHeroStats& Hero, const FAbilityData* PassiveData);
	}
}
