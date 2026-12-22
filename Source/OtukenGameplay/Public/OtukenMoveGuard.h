// Movement guards (docs/SPEC.md 4.2.3-4.2.5): field clamp, anti-sink and the escape hop. Plain math in metres,
// sim space (X = rule z, Y = rule x, Z up), so the movement component and the tests share one implementation.
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"
#include "MapCatalog.h"

namespace Otuken::MoveGuard
{
	inline constexpr float SinkDepth = 0.35f;      // more than this under the ground: put back on top
	inline constexpr float SinkLift = 0.1f;
	inline constexpr float HopDepth = 0.4f;        // at least this under the unbroken ground
	inline constexpr float HopSlowFraction = 0.3f; // moving at under 30% of the wanted speed
	inline constexpr float HopMinWant = 1.f;       // m/s
	inline constexpr float HopDelay = 0.6f;
	inline constexpr float HopRest = 0.6f;
	inline constexpr float HopUp = 9.f;            // 1.2 x jump 7.5 m/s

	/** Keep a unit of radius R inside the field: rule x in [-56 + r, 56 - r] (sim Y), rule z in [-36 + r, 36 - r] (sim X). */
	inline FVector2D ClampToField(const FVector2D& SimXY, float R)
	{
		return FVector2D(FMath::Clamp(SimXY.X, -MapCatalog::FieldHalfZ + R, MapCatalog::FieldHalfZ - R),
			FMath::Clamp(SimXY.Y, -MapCatalog::FieldHalfX + R, MapCatalog::FieldHalfX - R));
	}

	/** Anti-sink: true (and the new feet height) when the feet are more than 0.35 m under the ground. */
	inline bool AntiSink(float FeetZ, float GroundZ, float& OutZ)
	{
		if (FeetZ >= GroundZ - SinkDepth) return false;
		OutZ = GroundZ + SinkLift;
		return true;
	}

	/** Escape hop timer, one per unit (Godot unit.gd _unstick). */
	struct FHop
	{
		float StuckT = 0.f;

		/** Want / Got: horizontal speeds (m/s). True when the unit should hop now (upward speed HopUp along the push). */
		bool Step(float Want, float Got, float FeetZ, float BaseZ, bool bFloorOrWall, float Dt)
		{
			const bool bLow = FeetZ < BaseZ - HopDepth;
			if (Want > HopMinWant && Got < Want * HopSlowFraction && bLow && bFloorOrWall)
			{
				StuckT += Dt;
				if (StuckT > HopDelay) { StuckT = -HopRest; return true; }
			}
			else if (StuckT > 0.f) StuckT = 0.f;
			else StuckT = FMath::Min(StuckT + Dt, 0.f);
			return false;
		}
	};
}
