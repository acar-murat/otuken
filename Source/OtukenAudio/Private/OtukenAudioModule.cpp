#include "OtukenAudio.h"
#include "Modules/ModuleManager.h"

DEFINE_LOG_CATEGORY(LogOtukenAudio);

IMPLEMENT_MODULE(FDefaultModuleImpl, OtukenAudio)

namespace Otuken::AudioMix
{
	namespace
	{
		// SPEC 14.2 (Godot scripts/sfx.gd MIX). tick and headshot are baked synth clips; headshot has the tick laid in.
		const FClip GClips[] = {
			{ TEXT("swing"), -4.f, 0.08f, TEXT("swing") },
			{ TEXT("hit"), -5.f, 0.07f, TEXT("hit") },
			{ TEXT("arrowhit"), -5.f, 0.07f, TEXT("arrowhit") },
			{ TEXT("bow"), -3.f, 0.06f, TEXT("bow") },
			{ TEXT("orb"), -6.f, 0.05f, TEXT("orb") },
			{ TEXT("strike"), -6.f, 0.05f, TEXT("strike") },
			{ TEXT("skill"), -5.f, 0.04f, TEXT("skill") },
			{ TEXT("ult"), -2.f, 0.f, TEXT("ult") },
			{ TEXT("kill"), -7.f, 0.f, TEXT("kill") },
			{ TEXT("hurt"), -4.f, 0.08f, TEXT("hurt") },
			{ TEXT("boom"), -1.f, 0.06f, TEXT("boom") },
			{ TEXT("howl"), -6.f, 0.05f, TEXT("howl") },
			{ TEXT("fire"), -6.f, 0.05f, TEXT("fire") },
			{ TEXT("sparkle"), -6.f, 0.f, TEXT("sparkle") },
			{ TEXT("tick"), -9.f, 0.f, TEXT("tick") },
			{ TEXT("headshot"), -3.f, 0.f, TEXT("headshot") },
			{ TEXT("tap"), -8.f, 0.03f, TEXT("ui_click") },
			{ TEXT("win"), -4.f, 0.f, TEXT("win") },
			{ TEXT("lose"), -5.f, 0.f, TEXT("lose") },
			{ TEXT("cap"), -6.f, 0.f, TEXT("gong") },
			{ TEXT("horn"), -5.f, 0.f, TEXT("horn") },
			{ TEXT("death"), -4.f, 0.05f, TEXT("death") },
			{ TEXT("respawn"), -7.f, 0.f, TEXT("respawn") },
			{ TEXT("shield"), -5.f, 0.05f, TEXT("shield") },
			{ TEXT("dash"), -5.f, 0.06f, TEXT("dash") },
			{ TEXT("heal"), -9.f, 0.03f, TEXT("heal") },
			{ TEXT("jump"), -9.f, 0.08f, TEXT("jump") },
			{ TEXT("swallow"), 0.f, 0.f, TEXT("swallow") },
			{ TEXT("spit"), 0.f, 0.f, TEXT("spit") },
		};

		// SPEC 14.3
		const FStepClass GSteps[] = {
			{ TEXT("light"), -9.f, 18.f },
			{ TEXT("medium"), -8.f, 22.f },
			{ TEXT("armored"), -7.f, 24.f },
			{ TEXT("heavy"), -4.f, 30.f },
		};
	}

	const FClip* Find(FName Name)
	{
		for (const FClip& C : GClips) if (Name == FName(C.Name)) return &C;
		return nullptr;
	}

	TConstArrayView<FClip> All() { return GClips; }

	const FStepClass* FindStep(const FString& Gait)
	{
		for (const FStepClass& S : GSteps) if (Gait == S.Name) return &S;
		return nullptr;
	}
}
