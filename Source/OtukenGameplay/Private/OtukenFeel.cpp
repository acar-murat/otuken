#include "OtukenFeel.h"

namespace Otuken
{
	void FViewFeel::Tick(float Dt, float Speed2D)
	{
		Clock += Dt;
		Kick = FMath::Max(0.f, Kick - Dt * FeelDefaults::ViewKickDecay);
		Swing = FMath::Max(0.f, Swing - Dt * FeelDefaults::MeleeSwingDecay);
		Trauma = FMath::Max(0.f, Trauma - Dt * FeelDefaults::TraumaDecayPerSecond);
		if (FovKick > 0.f) FovKick = FMath::Max(0.f, FovKick - Dt * FMath::Max(FovPeak, 0.01f) / FeelDefaults::FovKickReturn);
		bMoving = Speed2D > 0.5f;
	}

	FRotator FViewFeel::ShakeRotation() const
	{
		const float K = Shake();
		if (K <= 0.f) return FRotator::ZeroRotator;
		const float T = Clock * 25.f; // rotation-led, smooth noise
		return FRotator(FMath::PerlinNoise1D(T + 11.f) * ShakeMaxAngleDeg * K,
			FMath::PerlinNoise1D(T + 37.f) * ShakeMaxAngleDeg * K,
			FMath::PerlinNoise1D(T + 71.f) * FeelDefaults::ShakeMaxRollDeg * K);
	}

	FVector FViewFeel::ViewmodelOffset(bool bMelee) const
	{
		// Godot: bob x = sin(9t) 0.012, y = |cos(9t)| 0.014 while moving; kick pushes back 0.06 m.
		const float BobR = bMoving ? FMath::Sin(Clock * 9.f) * 0.012f : 0.f;
		const float BobU = bMoving ? FMath::Abs(FMath::Cos(Clock * 9.f)) * 0.014f : 0.f;
		const float Back = FeelDefaults::ViewKickZ * (bMelee ? 0.f : Kick);
		return FVector(-Back, BobR, BobU) * 100.f;
	}

	float FViewFeel::HorizontalFov(float VerticalDeg, float Aspect)
	{
		return FMath::RadiansToDegrees(2.f * FMath::Atan(FMath::Tan(FMath::DegreesToRadians(VerticalDeg) * 0.5f) * Aspect));
	}
}
