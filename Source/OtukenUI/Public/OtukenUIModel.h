// Pure UI logic (no widgets): TR/EN text, number formats, kill feed and scoreboard models. Tested by Otuken.UI.*.
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"

namespace Otuken::UI
{
	/** "tr" (default) or "en". */
	OTUKENUI_API void SetLanguage(const FString& Lang);
	OTUKENUI_API bool IsTurkish();
	/** Interface text for a key in the current language; the key itself when unknown. */
	OTUKENUI_API FString Tr(const FString& Key);

	/** "m:ss", never negative. */
	OTUKENUI_API FString FormatTimer(float Seconds);
	/** Whole seconds, tenths under 1 s; empty when ready. */
	OTUKENUI_API FString FormatCooldown(float Seconds);
	/** "%42" in Turkish, "42%" in English; floors so 100 shows only when full. */
	OTUKENUI_API FString FormatPercent(float Fraction01);
	/** "12 / 20", or empty when the hero has no magazine. */
	OTUKENUI_API FString FormatAmmo(int32 Ammo, int32 MaxAmmo);
	OTUKENUI_API FString RoleName(ERole Role);
	OTUKENUI_API FString DifficultyName(int32 Difficulty);
	/** Short label of a key for the HUD and the key list (LMB, RMB, Shift, Space, E ...). */
	OTUKENUI_API FString KeyLabel(const FString& KeyName);

	struct FKillRow
	{
		FString Killer, Victim;
		int32 KillerTeam = 0, VictimTeam = 1;
		bool bMine = false;
		float Age = 0.f;
	};

	/** Newest first, at most 5 rows, each lives 6 s. */
	struct FKillFeed
	{
		static constexpr int32 MaxRows = 5;
		static constexpr float Life = 6.f;
		TArray<FKillRow> Rows;
		OTUKENUI_API void Push(const FKillRow& Row);
		OTUKENUI_API void Tick(float Dt);
	};

	struct FScoreRow
	{
		FString Name, Hero;
		int32 Team = 0, Kills = 0, Deaths = 0, Assists = 0;
		bool bYou = false;
	};

	/** Team, then kills (high first), then deaths (low first), then name. */
	OTUKENUI_API void SortScoreboard(TArray<FScoreRow>& Rows);

	/** Health number colour: red below 30 %. */
	OTUKENUI_API bool IsLowHealth(float Health, float MaxHealth);

	/** Every phone touch button. Icons only, never text. */
	enum class ETouchAction : uint8 { Fire, AltFire, Jump, Crouch, Reload, Skill1, Skill2, Ult, Scoreboard, Pause, Camera, Count };

	struct FTouchButton
	{
		ETouchAction Action = ETouchAction::Fire;
		FVector2D Anchor = FVector2D::ZeroVector; // 0..1 of the safe area
		FVector2D Offset = FVector2D::ZeroVector; // px from the anchor to the button centre
		float Radius = 34.f;
	};

	/** Phone layout: pause/score/camera top-left, abilities and fire on the right thumb. */
	OTUKENUI_API const TArray<FTouchButton>& TouchLayout();
	/** Button id for the string dispatch, e.g. "touch:fire". */
	OTUKENUI_API FString TouchId(ETouchAction A);
	/** Our own procedural icon: polylines in a unit box (-1..1, y down). Empty means no icon. */
	OTUKENUI_API TArray<TArray<FVector2D>> TouchIcon(ETouchAction A);
}
