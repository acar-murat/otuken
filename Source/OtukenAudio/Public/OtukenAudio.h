// OtukenAudio: effect clips, footsteps, music and ambience (docs/SPEC.md 14). Cosmetic only: listens to the
// gameplay event hub (FOtukenEvents) and the replicated state, never writes rules state.
#pragma once

#include "CoreMinimal.h"

OTUKENAUDIO_API DECLARE_LOG_CATEGORY_EXTERN(LogOtukenAudio, Log, All);

namespace Otuken::AudioMix
{
	/** One effect clip (SPEC 14.2): level, pitch spread and the asset name under /Game/Otuken/Audio. */
	struct FClip
	{
		const TCHAR* Name;
		float Db;
		float Pitch;
		const TCHAR* File;
	};

	/** Null when the name is not a clip. */
	OTUKENAUDIO_API const FClip* Find(FName Name);
	OTUKENAUDIO_API TConstArrayView<FClip> All();

	/** Footstep class (SPEC 14.3): level and audible distance. */
	struct FStepClass
	{
		const TCHAR* Name;
		float Db;
		float AudibleM;
	};
	OTUKENAUDIO_API const FStepClass* FindStep(const FString& Gait);
	/** Offsets by who stepped: self -10 dB, ally -7 dB, enemy 0 dB. */
	inline float StepRelDb(bool bSelf, bool bAlly) { return bSelf ? -10.f : bAlly ? -7.f : 0.f; }
	inline constexpr int32 StepVariants = 5;
	/** Distance between two footfalls (m) for a gait pace: Godot's run clip (about 0.7 s, two steps) plays at
	 *  speed / pace, so a step covers pace x 0.35 m. */
	inline float StepDistance(float Pace) { return FMath::Max(0.4f, Pace * 0.35f); }
	/** A variant that differs from the last one played (never the same twice in a row). */
	inline int32 NextVariant(int32 Random, int32 Last) { int32 V = FMath::Abs(Random) % StepVariants; if (V == Last) V = (V + 1) % StepVariants; return V; }

	/** dB to a linear volume multiplier. */
	inline float DbToLinear(float Db) { return FMath::Pow(10.f, Db / 20.f); }

	/** Rapid hits share one confirmation sound: at most one tick per 50 ms (SPEC 4.6). */
	inline constexpr float TickGap = 0.05f;
	/** Heal sound when one heal gives at least 15 HP, at most every 1.5 s (SPEC 14.2). */
	inline constexpr float HealMin = 15.f, HealGap = 1.5f;
	/** Music and ambience (SPEC 14.1.2). */
	inline constexpr float MusicDb = -8.f, WindMenuDb = -14.f, WindMatchDb = -20.f;
	/** Big impacts (boom) are heard as 3D sounds by everyone within this distance (m). */
	inline constexpr float BoomAudibleM = 60.f;
	/** Footstep attenuation reference distance (m), inverse distance (SPEC 14.3.1). */
	inline constexpr float StepReferenceM = 4.f;
}
