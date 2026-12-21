// Shared helpers for the core-rules automation tests. Mirrors the Unity rebuild's EditMode test kit.
#pragma once

#include "CoreMinimal.h"
#include "Misc/AutomationTest.h"
#include "OtukenCore.h"

#if WITH_DEV_AUTOMATION_TESTS

namespace Otuken::Tests
{
	inline constexpr EAutomationTestFlags Flags = EAutomationTestFlags_ApplicationContextMask | EAutomationTestFlags::ProductFilter;
	inline constexpr float Now = 100.f;

	/** Owns the combatants a test makes, so pointers stay valid. Indices count up from 0 per test. */
	struct FUnits
	{
		TArray<TUniquePtr<FCombatant>> Owned;

		/** A unit of this hero at (x, y, z). Team 0 faces +X, team 1 faces -X. */
		FCombatant& Make(const TCHAR* Hero, int32 Team, float X = 0.f, float Z = 0.f, float Y = 0.f)
		{
			const FHeroSpec* Spec = HeroCatalog::Get(Hero);
			check(Spec);
			TUniquePtr<FCombatant>& C = Owned.Add_GetRef(MakeUnique<FCombatant>());
			C->Index = (Owned.Num() - 1) % FCombatant::MaxUnits;
			C->Team = Team;
			C->X = X; C->Y = Y; C->Z = Z;
			C->Yaw = MatchRules::SpawnYaw(Team);
			C->ApplyHero(Spec->Stats, &Spec->Passive());
			return *C;
		}
	};

	/** Attacker at the origin, target along +X facing +X (its back to the attacker): no frontal effects. */
	inline FDamageEvent FromBehind(float Amount, EDamageFlags InFlags = EDamageFlags::None)
	{
		return FDamageEvent(Amount, 0.f, 0.f, InFlags);
	}

	inline int32 I(EDamageOutcome O) { return static_cast<int32>(O); }
}

#define OTK_NEAR(What, Actual, Expected, Tol) TestEqual(What, static_cast<float>(Actual), static_cast<float>(Expected), Tol)

#endif
