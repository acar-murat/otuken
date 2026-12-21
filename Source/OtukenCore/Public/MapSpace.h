// Rule space <-> Unreal space for everything on the field (docs/SPEC.md 1.3.4, with one deliberate deviation).
// Rule space is the spec's: metres, Y up, ground plane (x, z), field 112 m along x and 72 m along z.
// Unreal space: centimetres, Z up. The mapping follows the match simulation (OtukenSim.h):
//   UE X = rule z, UE Y = rule x, UE Z = rule y (height), all x 100.
// The spec suggests X = x, Y = z; both are allowed by 1.3.4 ("keep one horizontal mirror consistent"), and the
// sim chose this one, so the whole port uses it. Every module converts through these helpers only.
#pragma once

#include "CoreMinimal.h"

namespace Otuken
{
	namespace MapSpace
	{
		inline constexpr float CmPerMetre = 100.f;

		/** Rule point (x, z) at height y (metres) to an Unreal location (cm). */
		OTUKENCORE_API FVector ToUE(float RuleX, float RuleZ, float RuleY = 0.f);
		/** Unreal location (cm) to rule (x, z) and height y (metres). */
		OTUKENCORE_API void FromUE(const FVector& P, float& OutRuleX, float& OutRuleZ, float& OutRuleY);
		/** Unreal location (cm) to rule (x, z) only. */
		OTUKENCORE_API void FromUE(const FVector& P, float& OutRuleX, float& OutRuleZ);
		/**
		 * Unreal yaw (degrees) of a direction given in rule degrees, where 0 = along +x and 90 = along +z
		 * (the layout grid's wall directions, spec 6.4.3). Rule +x is UE +Y (yaw 90), rule +z is UE +X (yaw 0).
		 */
		OTUKENCORE_API float YawFromRuleDir(float RuleDirDeg);
	}
}
