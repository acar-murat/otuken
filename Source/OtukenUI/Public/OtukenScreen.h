// Base for every screen: UMG widgets built in C++ (no .uasset), string-id button dispatch (docs/SPEC.md 8.1.2), palette.
#pragma once

#include "CoreMinimal.h"
#include "Blueprint/UserWidget.h"
#include "Fonts/SlateFontInfo.h"
#include "OtukenScreen.generated.h"

class UButton;
class UTextBlock;
class UPanelWidget;
class UBorder;
class UOtukenScreen;

namespace Otuken::UI::Palette
{
	inline const FLinearColor Night = FColor(0x0B, 0x18, 0x1A);
	inline const FLinearColor Felt = FLinearColor(FColor(0x14, 0x28, 0x2B)).CopyWithNewOpacity(0.94f);
	inline const FLinearColor Felt2 = FLinearColor(FColor(0x1F, 0x3D, 0x42)).CopyWithNewOpacity(0.96f);
	inline const FLinearColor Bone = FColor(0xF0, 0xE6, 0xD1);
	inline const FLinearColor Ash = FColor(0x8C, 0x9E, 0xA1);
	inline const FLinearColor Gold = FColor(0xE8, 0xB5, 0x4A);
	inline const FLinearColor Ink = FColor(0x1A, 0x12, 0x05);
	inline const FLinearColor Line = FLinearColor(FColor(0xF0, 0xE6, 0xD1)).CopyWithNewOpacity(0.16f);
	inline const FLinearColor Red = FColor(0xFF, 0x5C, 0x47);
	inline const FLinearColor Ult = FColor(0xFF, 0x99, 0x33);
	inline const FLinearColor Armour = FColor(0xFF, 0xAD, 0x38);
	inline const FLinearColor Shield = FColor(0x80, 0xED, 0xF2);
	inline const FLinearColor Team0 = FColor(0x40, 0xD9, 0xCC);
	inline const FLinearColor Card = FLinearColor(FColor(0x0A, 0x17, 0x1A)).CopyWithNewOpacity(0.8f);
	inline const FLinearColor Backdrop = FLinearColor(FColor(0x05, 0x08, 0x0D)).CopyWithNewOpacity(0.78f);
	inline FLinearColor TeamColor(int32 Team, int32 LocalTeam) { return Team == LocalTeam ? Team0 : Red; }
	OTUKENUI_API FLinearColor FromHex(const FString& Hex);
}

UCLASS()
class OTUKENUI_API UOtukenClick : public UObject
{
	GENERATED_BODY()
public:
	FString Id;
	TWeakObjectPtr<UOtukenScreen> Owner;
	/** Button feel: hover slides right and lights the felt-stitch edge, press shrinks and flashes. */
	TWeakObjectPtr<class UButton> Btn;
	bool bHover = false, bPress = false, bAccent = false;
	float Slide = 0.f, Scale = 1.f, Flash = 0.f;
	UFUNCTION() void Fire();
	UFUNCTION() void Value(float V);
	UFUNCTION() void Hovered() { bHover = true; }
	UFUNCTION() void Unhovered() { bHover = false; bPress = false; }
	UFUNCTION() void Pressed() { bPress = true; Flash = 1.f; }
	UFUNCTION() void Released() { bPress = false; }
};

UCLASS(Abstract)
class OTUKENUI_API UOtukenScreen : public UUserWidget
{
	GENERATED_BODY()

public:
	/** Every button lands here with its id, e.g. "tab:play", "hero:bozkurt". */
	virtual void OnButton(const FString& Id) {}
	virtual void OnSlider(const FString& Id, float Value) {}

protected:
	virtual void NativeOnInitialized() override;
	virtual void NativeTick(const FGeometry& G, float Dt) override;
	/** Draws the Turkic notched corner and felt-stitch edge over every button. */
	virtual int32 NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
		int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const override;
	/** Build the widget tree into Root (a canvas filling the screen). */
	virtual void Build() {}

	UPROPERTY(Transient) TObjectPtr<class UCanvasPanel> Root;
	UPROPERTY(Transient) TArray<TObjectPtr<UOtukenClick>> Clicks;

	static FSlateFontInfo Font(int32 Size, bool bBold = true);
	UTextBlock* Text(const FString& S, int32 Size, const FLinearColor& Color, bool bBold = true, bool bShadow = false);
	/** Flat button; primary = gold fill with ink text, selected = lighter felt with a gold frame. */
	UButton* Button(const FString& Label, const FString& Id, bool bPrimary = false, bool bSelected = false, int32 FontSize = 18);
	UBorder* Panel(const FLinearColor& Fill, float Pad = 16.f, const FLinearColor& Outline = FLinearColor::Transparent);
	class USlider* Slider(const FString& Id, float Min, float Max, float Value, float Step);
	/** Adds to Root at an anchor point with an alignment (both 0..1) and an offset in px. */
	class UCanvasPanelSlot* Place(UWidget* W, FVector2D Anchor, FVector2D Align, FVector2D Offset = FVector2D::ZeroVector);
	/** Adds to Root stretched over the whole screen. */
	void Fill(UWidget* W);
	UWidget* Sized(UWidget* W, float Width, float Height = 0.f);
	static void AddV(UPanelWidget* Box, UWidget* W, float PadBottom = 6.f, bool bFill = true);
	static void AddH(UPanelWidget* Box, UWidget* W, float PadRight = 6.f, bool bFill = false);
};
