// The five maps (docs/SPEC.md 6.1, 6.4): one field template with a per-map record. Ported from Godot
// scripts/maps.gd. All positions are rule space metres (x, z); see MapSpace.h for Unreal conversion.
#pragma once

#include "CoreMinimal.h"
#include "OtukenEnums.h"

namespace Otuken
{
	/** A burial mound bump in the ground (spec 6.3.1 step 2). */
	struct FKurgan
	{
		float X = 0.f, Z = 0.f, R = 1.f, H = 0.f;
	};

	/** One map record. Points are FVector2f(x, z) in rule metres. */
	struct FMapDef
	{
		FString Key;
		FString NameEn, NameTr;
		FString ModeNameEn, ModeNameTr;
		EGameModeKind Mode = EGameModeKind::Control;
		int32 Index = 0;      // position in the catalogue (Godot LIST order)
		int32 NoiseSeed = 7;  // 7 + index * 31; olum and herkes share Otuken's 7
		bool bKutTree = false;
		const TCHAR* const* Grid = nullptr; // 36 rows of 56 characters, north to south
		TArray<FKurgan> Kurgans;
		TArray<FVector2f> Flags;  // CTF flag homes, team 0 then team 1
		TArray<FVector2f> Path;   // escort cart road, forge to pass
		FLinearColor Sun = FLinearColor(1.f, 0.92f, 0.8f);

		int32 GridRows() const { return Grid ? 36 : 0; }
		bool HasGrid() const { return Grid != nullptr; }
	};

	namespace MapCatalog
	{
		inline constexpr int32 GridCols = 56;
		inline constexpr int32 GridRows = 36;
		inline constexpr float Cell = 2.f;   // metres per grid cell
		inline constexpr float Tall = 3.2f;  // tall walls block sight
		inline constexpr float Low = 1.1f;   // low walls can be shot over
		inline constexpr float FieldHalfX = 56.f;
		inline constexpr float FieldHalfZ = 36.f;
		inline constexpr float PointRadius = 3.4f;

		/** otuken, orhun, ergenekon, olum, herkes. */
		OTUKENCORE_API const TArray<FMapDef>& All();
		/** The map with this key, or otuken for an unknown key. */
		OTUKENCORE_API const FMapDef& Get(const FString& Key);
		OTUKENCORE_API const FMapDef& ForMode(EGameModeKind Mode);
	}
}
