// PC match HUD (docs/SPEC.md 8.3), our own look: health bottom-left, ammo + abilities + ult meter bottom-right,
// crosshair and hit marker, kill feed top-right, objective bar top-centre, Tab scoreboard, reload/respawn text,
// pause and end overlays. Phones get UOtukenTouchHUDWidget instead.
#pragma once

#include "CoreMinimal.h"
#include "OtukenScreen.h"
#include "OtukenUIModel.h"
#include "OtukenHUDWidget.generated.h"

class AOtukenCharacter;
class UProgressBar;
class UVerticalBox;
class UOtukenMenuWidget;
namespace Otuken { struct FHitEvent; }

UCLASS()
class OTUKENUI_API UOtukenHUDWidget : public UOtukenScreen
{
	GENERATED_BODY()

public:
	void SetScoreboard(bool bShow);
	void TogglePause();
	bool IsPaused() const { return bPaused; }
	virtual void OnButton(const FString& Id) override;

protected:
	virtual void Build() override;
	virtual void NativeConstruct() override;
	virtual void NativeDestruct() override;
	virtual void NativeTick(const FGeometry& G, float Dt) override;
	virtual int32 NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
		int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const override;

private:
	UPROPERTY(Transient) TObjectPtr<UTextBlock> HeroName;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> HpText;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> HpMax;
	UPROPERTY(Transient) TObjectPtr<UProgressBar> HpBar;
	UPROPERTY(Transient) TObjectPtr<UProgressBar> GuardBar;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> AmmoText;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> UltText;
	UPROPERTY(Transient) TArray<TObjectPtr<UTextBlock>> CdText;
	UPROPERTY(Transient) TArray<TObjectPtr<UBorder>> Tiles;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Score0;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Score1;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Label0;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Label1;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Timer;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> ModeStatus;
	UPROPERTY(Transient) TObjectPtr<UVerticalBox> Feed;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Message;
	UPROPERTY(Transient) TObjectPtr<UTextBlock> Respawn;
	UPROPERTY(Transient) TObjectPtr<UBorder> Board;
	UPROPERTY(Transient) TObjectPtr<UBorder> PauseLayer;
	UPROPERTY(Transient) TObjectPtr<UBorder> EndLayer;
	UPROPERTY(Transient) TObjectPtr<UOtukenMenuWidget> SettingsPage;

	Otuken::UI::FKillFeed KillFeed;
	bool bFeedDirty = true, bBoard = false, bPaused = false, bEnded = false, bSettingsApplied = false;
	float BoardRefresh = 0.f;
	float Marker = 0.f, MarkerLife = 0.3f; // seconds left / total
	bool bMarkerHead = false, bMarkerKill = false;
	// read by NativePaint
	bool bAlive = false;
	float UltFrac = 0.f;
	FDelegateHandle HitHandle;

	AOtukenCharacter* Local() const;
	AOtukenCharacter* ByIndex(int32 Index) const;
	FString NameOf(int32 Index) const;
	void OnHit(const Otuken::FHitEvent& E);
	void RefreshFeed();
	void RefreshBoard();
	void ShowEnd(int32 Winner, int32 LocalTeam);
};

/** Phone layout, stub: icon-only round touch buttons (Otuken::UI::TouchLayout) with our own procedural icons.
 *  Buttons dispatch "touch:<action>" ids; wiring them to the player controller lands with touch input (SPEC 9.4). */
UCLASS()
class OTUKENUI_API UOtukenTouchHUDWidget : public UOtukenScreen
{
	GENERATED_BODY()
public:
	virtual void OnButton(const FString& Id) override;
protected:
	virtual void Build() override;
	virtual int32 NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
		int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const override;
};
