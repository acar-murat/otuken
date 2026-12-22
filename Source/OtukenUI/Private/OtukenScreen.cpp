#include "OtukenScreen.h"
#include "Blueprint/WidgetTree.h"
#include "Brushes/SlateRoundedBoxBrush.h"
#include "Components/Border.h"
#include "Components/Button.h"
#include "Components/CanvasPanel.h"
#include "Components/CanvasPanelSlot.h"
#include "Components/HorizontalBox.h"
#include "Components/HorizontalBoxSlot.h"
#include "Components/SizeBox.h"
#include "Components/Slider.h"
#include "Components/TextBlock.h"
#include "Components/VerticalBox.h"
#include "Components/VerticalBoxSlot.h"
#include "Styling/CoreStyle.h"
#include "Rendering/DrawElements.h"

FLinearColor Otuken::UI::Palette::FromHex(const FString& Hex)
{
	return FLinearColor(FColor::FromHex(Hex));
}

void UOtukenClick::Fire() { if (Owner.IsValid()) Owner->OnButton(Id); }
void UOtukenClick::Value(float V) { if (Owner.IsValid()) Owner->OnSlider(Id, V); }

void UOtukenScreen::NativeOnInitialized()
{
	Super::NativeOnInitialized();
	if (!WidgetTree->RootWidget)
	{
		Root = WidgetTree->ConstructWidget<UCanvasPanel>(UCanvasPanel::StaticClass(), TEXT("Root"));
		WidgetTree->RootWidget = Root;
		Build();
	}
}

void UOtukenScreen::NativeTick(const FGeometry& G, float Dt)
{
	Super::NativeTick(G, Dt);
	const float K = 1.f - FMath::Exp(-Dt * 22.f); // ~0.1 s to settle
	for (UOtukenClick* C : Clicks)
	{
		UButton* B = C ? C->Btn.Get() : nullptr;
		if (!B || C->Id.StartsWith(TEXT("touch:"))) continue;
		C->Slide = FMath::Lerp(C->Slide, C->bHover ? 6.f : 0.f, K);
		C->Scale = FMath::Lerp(C->Scale, C->bPress ? 0.95f : 1.f, K);
		C->Flash = FMath::Max(0.f, C->Flash - Dt * 6.f);
		B->SetRenderTranslation(FVector2D(C->Slide, 0.f));
		B->SetRenderScale(FVector2D(C->Scale));
		B->SetBackgroundColor(FLinearColor(1.f + C->Flash * 0.8f, 1.f + C->Flash * 0.8f, 1.f + C->Flash * 0.8f, 1.f));
	}
}

int32 UOtukenScreen::NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
	int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const
{
	Layer = Super::NativePaint(Args, G, Cull, Out, Layer, Style, bParentEnabled) + 1;
	using namespace Otuken::UI;
	for (const UOtukenClick* C : Clicks)
	{
		const UButton* B = C ? C->Btn.Get() : nullptr;
		if (!B || C->Id.StartsWith(TEXT("touch:")) || !B->IsVisible()) continue;
		const FGeometry& BG = B->GetCachedGeometry();
		const FVector2D TL = G.AbsoluteToLocal(BG.GetAbsolutePosition());
		const FVector2D Sz = G.AbsoluteToLocal(BG.GetAbsolutePosition() + BG.GetAbsoluteSize()) - TL;
		if (Sz.X < 4.f || Sz.Y < 4.f) continue;
		const FLinearColor Gold = Palette::Gold.CopyWithNewOpacity(C->bHover || C->bAccent ? 0.95f : 0.45f);
		// notched corner (top-left chamfer with an inner tick) — the yurt-door notch of our motif
		const float N = FMath::Min(10.f, Sz.Y * 0.3f);
		FSlateDrawElement::MakeLines(Out, Layer, G.ToPaintGeometry(), { TL + FVector2D(0, N), TL + FVector2D(N, 0) }, ESlateDrawEffect::None, Gold, true, 2.f);
		FSlateDrawElement::MakeLines(Out, Layer, G.ToPaintGeometry(), { TL + FVector2D(Sz.X - N, Sz.Y), TL + FVector2D(Sz.X, Sz.Y - N) }, ESlateDrawEffect::None, Gold, true, 2.f);
		// felt-stitch edge: dashed bottom seam while hovered or selected
		if (C->bHover || C->bAccent)
			for (float X = N + 4.f; X + 6.f < Sz.X - N - 2.f; X += 10.f)
				FSlateDrawElement::MakeLines(Out, Layer, G.ToPaintGeometry(), { TL + FVector2D(X, Sz.Y - 3.f), TL + FVector2D(X + 5.f, Sz.Y - 3.f) }, ESlateDrawEffect::None, Gold.CopyWithNewOpacity(0.6f), true, 1.5f);
	}
	return Layer;
}

FSlateFontInfo UOtukenScreen::Font(int32 Size, bool bBold)
{
	return FCoreStyle::GetDefaultFontStyle(bBold ? "Bold" : "Regular", Size);
}

UTextBlock* UOtukenScreen::Text(const FString& S, int32 Size, const FLinearColor& Color, bool bBold, bool bShadow)
{
	UTextBlock* T = WidgetTree->ConstructWidget<UTextBlock>();
	T->SetText(FText::FromString(S));
	T->SetFont(Font(Size, bBold));
	T->SetColorAndOpacity(FSlateColor(Color));
	if (bShadow)
	{
		T->SetShadowOffset(FVector2D(1.5f, 1.5f));
		T->SetShadowColorAndOpacity(FLinearColor(0, 0, 0, 0.55f));
	}
	return T;
}

UButton* UOtukenScreen::Button(const FString& Label, const FString& Id, bool bPrimary, bool bSelected, int32 FontSize)
{
	using namespace Otuken::UI;
	const FLinearColor Base = bPrimary ? Palette::Gold : bSelected ? FLinearColor(FColor(0x29, 0x48, 0x4D)) : FLinearColor(FColor(0x1F, 0x3D, 0x42)).CopyWithNewOpacity(0.85f);
	const FLinearColor Edge = bPrimary || bSelected ? Palette::Gold : Palette::Line;
	const float EdgeW = bSelected ? 2.f : 1.f;
	FButtonStyle St;
	St.SetNormal(FSlateRoundedBoxBrush(Base, 0.f, Edge, EdgeW));
	St.SetHovered(FSlateRoundedBoxBrush(Base * 1.15f, 0.f, Palette::Gold, EdgeW));
	St.SetPressed(FSlateRoundedBoxBrush(Base * 0.85f, 0.f, Palette::Gold, EdgeW));
	St.SetNormalPadding(FMargin(14, 8));
	St.SetPressedPadding(FMargin(14, 9, 14, 7));

	UButton* B = WidgetTree->ConstructWidget<UButton>();
	B->SetStyle(St);
	UTextBlock* T = Text(Label, FontSize, bPrimary ? Palette::Ink : Palette::Bone);
	T->SetJustification(ETextJustify::Center);
	B->AddChild(T);

	UOtukenClick* C = NewObject<UOtukenClick>(this);
	C->Id = Id;
	C->Owner = this;
	C->Btn = B;
	C->bAccent = bPrimary || bSelected;
	B->OnClicked.AddDynamic(C, &UOtukenClick::Fire);
	B->OnHovered.AddDynamic(C, &UOtukenClick::Hovered);
	B->OnUnhovered.AddDynamic(C, &UOtukenClick::Unhovered);
	B->OnPressed.AddDynamic(C, &UOtukenClick::Pressed);
	B->OnReleased.AddDynamic(C, &UOtukenClick::Released);
	Clicks.Add(C);
	return B;
}

UBorder* UOtukenScreen::Panel(const FLinearColor& Fill, float Pad, const FLinearColor& Outline)
{
	UBorder* P = WidgetTree->ConstructWidget<UBorder>();
	P->SetBrush(FSlateRoundedBoxBrush(Fill, 4.f, Outline, Outline.A > 0.f ? 1.f : 0.f));
	P->SetPadding(FMargin(Pad));
	return P;
}

USlider* UOtukenScreen::Slider(const FString& Id, float Min, float Max, float Value, float Step)
{
	USlider* S = WidgetTree->ConstructWidget<USlider>();
	S->SetMinValue(Min);
	S->SetMaxValue(Max);
	S->SetStepSize(Step);
	S->SetValue(Value);
	S->SetSliderBarColor(Otuken::UI::Palette::Line);
	S->SetSliderHandleColor(Otuken::UI::Palette::Gold);
	UOtukenClick* C = NewObject<UOtukenClick>(this);
	C->Id = Id;
	C->Owner = this;
	S->OnValueChanged.AddDynamic(C, &UOtukenClick::Value);
	Clicks.Add(C);
	return S;
}

UCanvasPanelSlot* UOtukenScreen::Place(UWidget* W, FVector2D Anchor, FVector2D Align, FVector2D Offset)
{
	UCanvasPanelSlot* S = Root->AddChildToCanvas(W);
	S->SetAnchors(FAnchors(Anchor.X, Anchor.Y));
	S->SetAlignment(Align);
	S->SetPosition(Offset);
	S->SetAutoSize(true);
	return S;
}

void UOtukenScreen::Fill(UWidget* W)
{
	UCanvasPanelSlot* S = Root->AddChildToCanvas(W);
	S->SetAnchors(FAnchors(0, 0, 1, 1));
	S->SetOffsets(FMargin(0));
}

UWidget* UOtukenScreen::Sized(UWidget* W, float Width, float Height)
{
	USizeBox* B = WidgetTree->ConstructWidget<USizeBox>();
	if (Width > 0.f) B->SetWidthOverride(Width);
	if (Height > 0.f) B->SetHeightOverride(Height);
	B->AddChild(W);
	return B;
}

void UOtukenScreen::AddV(UPanelWidget* Box, UWidget* W, float PadBottom, bool bFill)
{
	if (UVerticalBoxSlot* S = Cast<UVerticalBox>(Box)->AddChildToVerticalBox(W))
	{
		S->SetPadding(FMargin(0, 0, 0, PadBottom));
		S->SetHorizontalAlignment(bFill ? HAlign_Fill : HAlign_Left);
	}
}

void UOtukenScreen::AddH(UPanelWidget* Box, UWidget* W, float PadRight, bool bFill)
{
	if (UHorizontalBoxSlot* S = Cast<UHorizontalBox>(Box)->AddChildToHorizontalBox(W))
	{
		S->SetPadding(FMargin(0, 0, PadRight, 0));
		S->SetVerticalAlignment(VAlign_Center);
		if (bFill) S->SetSize(FSlateChildSize(ESlateSizeRule::Fill));
	}
}
