#pragma once

#include "CoreMinimal.h"
#include "OtukenEnums.h"
#include "CombatRules.h"

namespace Otuken
{
	/** A named extra number of an ability (keys in AbilityKeys). Keys point at static string literals. */
	struct FNamedValue
	{
		const TCHAR* Key = TEXT("");
		float Value = 0.f;
	};

	/** Walk style: purely cosmetic. */
	struct FGait
	{
		float Pace = 2.4f;               // seconds per stride cycle
		float Lean = 0.45f;
		const TCHAR* Steps = TEXT("medium"); // "light", "medium", "armored", "heavy" or "" (silent)
		bool bHover = false;
	};

	/**
	 * A hero's own numbers. TotalHealth is the kit total; armour and shield are carved out of it
	 * (health = total - armour - shield).
	 */
	struct FHeroStats
	{
		FString Key;            // stable id: "alp", "asena" ...
		FString DisplayName;    // proper noun, same in every language
		ESide Side = ESide::TengriHost;
		EKit Kit = EKit::Tank;
		ERole Role = ERole::Tank;
		EPassive Passive = EPassive::None;

		float TotalHealth = 0.f;
		float Armour = 0.f;
		float Shield = 0.f;
		float MoveSpeed = 0.f;      // m/s
		float CapsuleRadius = 0.f;  // m; height is always WorldConst::CapsuleHeight
		float HeadshotMul = CombatRules::HeadshotMul;
		/** Primary-fire magazine and reload (s). 0 = no ammo (melee, charged bow). Deliberate change from Godot [DECIDE]. */
		int32 Magazine = 0;
		float ReloadTime = 0.f;

		int32 Difficulty = 1;       // 1..3 stars
		FString ColorHex = TEXT("FFFFFF");
		FString ModelKey;
		FGait Gait;
		TArray<FString> StrongAgainst;
		TArray<FString> WeakAgainst;

		float Health() const { return TotalHealth - Armour - Shield; }
	};

	/**
	 * All numbers of one ability slot. For Melee, Arc is the FULL arc; for Cone and Targeted it is the
	 * HALF-angle. Zero means "not used".
	 */
	struct OTUKENCORE_API FAbilityData
	{
		EAbilitySlot Slot = EAbilitySlot::Fire;
		EAbilityShape Shape = EAbilityShape::None;
		float Cooldown = 0.f;     // fire: time between shots; ult: 0 (needs 100 charge)
		float Damage = 0.f;
		float Heal = 0.f;
		float Range = 0.f;
		float Radius = 0.f;
		float Arc = 0.f;
		float ArcBot = 0.f;
		float Speed = 0.f;
		float Duration = 0.f;
		float Gravity = 0.f;
		float Value = 0.f;
		EProjectileKind Projectile = EProjectileKind::Orb;
		bool bPierce = false;
		bool bGhost = false;
		bool bLineOfSight = false;
		EStatus Status = EStatus::None;
		float StatusTime = 0.f;
		float StatusValue = 0.f;
		EStatus Status2 = EStatus::None;
		float Status2Time = 0.f;
		float Status2Value = 0.f;
		TArray<FNamedValue> Extra;

		float Get(const TCHAR* Key, float Fallback = 0.f) const;
		bool TryGet(const TCHAR* Key, float& OutValue) const;
		float ArcFor(bool bBot) const { return bBot && ArcBot > 0.f ? ArcBot : Arc; }
	};

	/** A hero's stats plus its six slots, in EAbilitySlot order. */
	struct FHeroSpec
	{
		FHeroStats Stats;
		FAbilityData Abilities[static_cast<int32>(EAbilitySlot::Count)];

		const FAbilityData& operator[](EAbilitySlot Slot) const { return Abilities[static_cast<int32>(Slot)]; }
		const FAbilityData& Fire() const { return Abilities[static_cast<int32>(EAbilitySlot::Fire)]; }
		const FAbilityData& Passive() const { return Abilities[static_cast<int32>(EAbilitySlot::Passive)]; }
	};
}
