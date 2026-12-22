// Front end: home (opens on Bozkurt), hero select (12), play (mode/map, hero, rival strength -> offline bot match),
// settings. Also the settings page inside a match (bInMatch). docs/SPEC.md 8.2.
#pragma once

#include "CoreMinimal.h"
#include "OtukenScreen.h"
#include "OtukenMenuWidget.generated.h"

class APlayerController;

UENUM()
enum class EOtukenPage : uint8 { Home, Heroes, Play, Settings };

UCLASS()
class OTUKENUI_API UOtukenMenuWidget : public UOtukenScreen
{
	GENERATED_BODY()

public:
	EOtukenPage Page = EOtukenPage::Home;
	/** Settings opened from the pause menu: BACK closes the widget instead of going home. */
	bool bInMatch = false;
	FSimpleDelegate OnClosed;

	void ShowPage(EOtukenPage P);
	virtual void OnButton(const FString& Id) override;
	virtual void OnSlider(const FString& Id, float Value) override;

	/** Map, game mode and URL options for an offline bot match. */
	static FString MatchUrlOptions(int32 ModeIndex, const FString& Hero, int32 Difficulty);
	static void StartBotMatch(UObject* WorldContext);
	/** Quality, volume, language: engine-wide. */
	static void ApplyEngineSettings();
	/** Sensitivity, invert, FOV and default view on the local player and pawn. Returns true once a pawn took it. */
	static bool ApplyPlayerSettings(APlayerController* PC);

protected:
	virtual void Build() override;

private:
	FString Status;
	void BuildTopBar(bool bBack);
	void BuildHome();
	void BuildHeroes();
	void BuildPlay();
	void BuildSettings();
	UWidget* HeroBlock(const FString& Key, bool bFull);
	/** The 12 heroes in one row along the bottom edge. */
	void BuildRoster(const FString& IdPrefix);
	UWidget* OptionRow(const FString& Label, const TArray<TPair<FString, FString>>& Choices, const FString& Current);
};
