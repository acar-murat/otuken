// OtukenVfx: the effect primitives of docs/SPEC.md 15 (glow, sparks, smoke, rings, shockwaves, beams, pillars, domes,
// fire zones, auras, trails, bursts, dirt), projectile looks and the hit flash. Cosmetic only.
#pragma once

#include "CoreMinimal.h"

OTUKENVFX_API DECLARE_LOG_CATEGORY_EXTERN(LogOtukenVfx, Log, All);

namespace Otuken::FxPalette
{
	// SPEC 15.2, linear RGB
	inline const FLinearColor Gold(1.f, 0.78f, 0.35f);
	inline const FLinearColor Star(0.75f, 0.88f, 1.f);
	inline const FLinearColor Night(0.45f, 0.12f, 0.35f);
	inline const FLinearColor Curse(0.62f, 0.38f, 1.f);
	inline const FLinearColor Tamu(1.f, 0.32f, 0.18f);
	inline const FLinearColor Copper(0.95f, 0.52f, 0.22f);
	inline const FLinearColor Earth(0.42f, 0.31f, 0.2f);
	inline const FLinearColor Life(1.f, 0.93f, 0.7f);
	inline const FLinearColor Grey(0.62f, 0.72f, 0.8f);
	inline const FLinearColor Sky(0.7f, 0.85f, 1.f);
	inline const FLinearColor Venom(0.35f, 0.85f, 0.3f);
	inline const FLinearColor Drum(0.85f, 0.64f, 0.25f);
	inline const FLinearColor Spirit(0.55f, 0.85f, 0.95f);
	inline const FLinearColor Lament(1.f, 0.45f, 0.2f);
	inline const FLinearColor Ember(1.f, 0.45f, 0.12f);
	inline const FLinearColor Tengri(0.85f, 1.f, 0.7f);
	inline const FLinearColor Dirt(0.38f, 0.27f, 0.17f);
	inline const FLinearColor DirtRing(0.6f, 0.5f, 0.35f);
	inline const FLinearColor DamageText(1.f, 0.48f, 0.4f);
	/** Turquoise for the local player's side, coral-red for the enemy (SPEC 16.1.1). */
	inline const FLinearColor Ally = FLinearColor(FColor(0x40, 0xD9, 0xCC));
	inline const FLinearColor Enemy = FLinearColor(FColor(0xFF, 0x5C, 0x47));

	/** Colour ramp (SPEC 15.1): white-hot at birth, true colour at 18 %, darker at 55 %. K is life 0..1. */
	inline FLinearColor Ramp(const FLinearColor& C, float K, float Hot = 1.f)
	{
		if (K < 0.18f) return FMath::Lerp(FMath::Lerp(C, FLinearColor::White, Hot * 0.25f), C, K / 0.18f);
		if (K < 0.55f) return FMath::Lerp(C, C * 0.6f, (K - 0.18f) / 0.37f);
		return C * 0.6f;
	}
	/** Ease-out-expo, used by rings and shockwaves. */
	inline float EaseOutExpo(float T) { return T >= 1.f ? 1.f : 1.f - FMath::Pow(2.f, -10.f * T); }
	/** Glow size rule (SPEC 15.5.1): min(size x 0.6, 1.6). */
	inline float GlowSize(float Size) { return FMath::Min(Size * 0.6f, 1.6f); }
}
