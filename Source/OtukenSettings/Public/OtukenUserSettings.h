// Player settings saved as JSON in Saved/Otuken/Settings.json (docs/SPEC.md 8.2, 9). Pure data: no engine calls.
#pragma once

#include "CoreMinimal.h"

namespace Otuken
{
	struct FUserSettings
	{
		static constexpr float MinSensitivity = 0.4f, MaxSensitivity = 2.f;
		static constexpr float MinFov = 60.f, MaxFov = 90.f; // vertical degrees
		static constexpr int32 MaxQuality = 3;              // 0 low .. 3 epic

		float MouseSensitivity = 1.f;
		bool bInvertY = false;
		float Fov = 72.f;
		bool bThirdPerson = false;  // PC default first person
		int32 Quality = 2;
		float Volume = 0.8f;        // 0..1
		FString Language = TEXT("tr"); // "tr" or "en"
		FString Hero = TEXT("bozkurt");
		int32 Mode = 0;             // index in MapCatalog::All()
		int32 Difficulty = 1;       // 0 easy, 1 normal, 2 hard

		/** Brings every value into its legal range. */
		OTUKENSETTINGS_API void Clamp();
		OTUKENSETTINGS_API FString ToJson() const;
		/** Missing or bad fields keep their defaults; returns false only if the text is not a JSON object. */
		static OTUKENSETTINGS_API bool FromJson(const FString& Json, FUserSettings& Out);

		static OTUKENSETTINGS_API FString DefaultPath();
		OTUKENSETTINGS_API bool Save(const FString& Path = DefaultPath()) const;
		static OTUKENSETTINGS_API FUserSettings Load(const FString& Path = DefaultPath());

		/** The live settings of this run (loaded once). */
		static OTUKENSETTINGS_API FUserSettings& Get();
	};
}
