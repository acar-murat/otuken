#pragma once

#include "CoreMinimal.h"
#include "StatusSet.h"
#include "HeroData.h"

namespace Otuken
{
	/**
	 * The engine-light rules state of one unit: team, pools, statuses, ult charge, match stats and the
	 * position the rules need (metres, rule space). Gameplay owns one per unit and copies the transform in
	 * every tick before running rules.
	 */
	struct OTUKENCORE_API FCombatant
	{
		static constexpr int32 MaxTeams = 8; // FFA has 8 sides
		static constexpr int32 MaxUnits = 16;

		// identity
		int32 Index = 0;
		int32 Team = 0;
		FString HeroKey;
		bool bIsHuman = false;
		bool bGodMode = false;   // admin only

		// hero numbers (copied from the hero definition at spawn / hero change)
		EPassive Passive = EPassive::None;
		float PassiveValue = 0.f;
		float PassiveRange = 0.f;
		float PassiveTime = 0.f;
		float HeadshotMul = CombatRules::HeadshotMul;
		float DamageMul = 1.f;   // bot difficulty; 1 for humans

		// transform (metres, Y-up, rule yaw)
		float X = 0.f, Y = 0.f, Z = 0.f, Yaw = 0.f;

		// pools
		bool bAlive = true;
		float Health = 0.f, MaxHealth = 0.f;
		float Armour = 0.f, MaxArmour = 0.f;
		float Shield = 0.f, MaxShield = 0.f;
		float Overhealth = 0.f;
		float SinceAbsorb = 999.f;

		float Ult = 0.f;
		FStatusSet Status;

		// death and respawn
		float RespawnTimer = 0.f;
		float DeathX = 0.f, DeathZ = 0.f;
		bool bSaveUsed = false;  // Asena's Sole Survivor, once per Asena life

		/** Match time until which this unit is guilty toward each team (Albasti's Guilt). */
		float GuiltyUntil[MaxTeams];
		/** Match time at which each unit index last hit this unit (assists). */
		float LastHitBy[MaxUnits];

		// stats
		int32 Kills = 0, Deaths = 0, Assists = 0, Streak = 0, BestStreak = 0;
		float Dealt = 0.f, Healed = 0.f;
		float LastKillTime = -999.f;

		FCombatant();

		float TotalMax() const { return MaxHealth + MaxArmour + MaxShield; }
		float Total() const { return Health + Armour + Shield + Overhealth; }
		float HealthFraction() const { return MaxHealth > 0.f ? Health / MaxHealth : 0.f; }
		float TotalFraction() const { return TotalMax() > 0.f ? (Health + Armour + Shield) / TotalMax() : 0.f; }

		/** Set up pools and passive numbers from a hero. Armour and shield are carved out of the total. */
		void ApplyHero(const FHeroStats& Hero, const FAbilityData* PassiveData);
		/** Full health, armour and shield; overhealth gone. */
		void Refill();
		void AddUlt(float Amount);
		void ResetHitTable();
		float DistanceTo(const FCombatant& O) const;
	};
}
