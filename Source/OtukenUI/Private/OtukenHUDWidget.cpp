#include "OtukenHUDWidget.h"
#include "OtukenMenuWidget.h"
#include "OtukenUserSettings.h"
#include "OtukenCharacter.h"
#include "OtukenGameState.h"
#include "OtukenMatchSubsystem.h"
#include "OtukenTypes.h"
#include "Blueprint/WidgetTree.h"
#include "Components/Border.h"
#include "Components/Button.h"
#include "Components/CanvasPanel.h"
#include "Components/CanvasPanelSlot.h"
#include "Components/HorizontalBox.h"
#include "Components/ProgressBar.h"
#include "Components/TextBlock.h"
#include "Components/VerticalBox.h"
#include "Components/VerticalBoxSlot.h"
#include "EngineUtils.h"
#include "Kismet/GameplayStatics.h"
#include "Rendering/DrawElements.h"

using namespace Otuken;
using namespace Otuken::UI;

namespace
{
	UProgressBar* MakeBar(UWidgetTree* T, const FLinearColor& Fill)
	{
		UProgressBar* B = T->ConstructWidget<UProgressBar>();
		FProgressBarStyle St;
		St.BackgroundImage = FSlateColorBrush(FLinearColor(1, 1, 1, 0.18f));
		St.FillImage = FSlateColorBrush(FLinearColor::White);
		St.MarqueeImage = St.FillImage;
		B->SetWidgetStyle(St);
		B->SetFillColorAndOpacity(Fill);
		B->SetPercent(1.f);
		return B;
	}

	void Arc(FSlateWindowElementList& Out, int32 Layer, const FGeometry& G, FVector2D C, float R, float From, float To, const FLinearColor& Col, float W)
	{
		TArray<FVector2D> P;
		const int32 N = FMath::Max(2, FMath::CeilToInt((To - From) / 0.12f));
		for (int32 I = 0; I <= N; ++I)
		{
			const float A = From + (To - From) * I / N - UE_HALF_PI; // 0 = 12 o'clock, clockwise
			P.Add(C + FVector2D(FMath::Cos(A), FMath::Sin(A)) * R);
		}
		FSlateDrawElement::MakeLines(Out, Layer, G.ToPaintGeometry(), P, ESlateDrawEffect::None, Col, true, W);
	}

	void Seg(FSlateWindowElementList& Out, int32 Layer, const FGeometry& G, FVector2D A, FVector2D B, const FLinearColor& Col, float W)
	{
		FSlateDrawElement::MakeLines(Out, Layer, G.ToPaintGeometry(), { A, B }, ESlateDrawEffect::None, Col, true, W);
	}

	constexpr float UltSize = 84.f, Edge = 24.f;
}

void UOtukenHUDWidget::Build()
{
	SetLanguage(FUserSettings::Get().Language);

	// bottom-left: health
	UVerticalBox* Hp = WidgetTree->ConstructWidget<UVerticalBox>();
	HeroName = Text(TEXT(""), 14, Palette::Bone, true, true);
	AddV(Hp, HeroName, 0.f);
	UHorizontalBox* Nums = WidgetTree->ConstructWidget<UHorizontalBox>();
	HpText = Text(TEXT("0"), 40, Palette::Bone, true, true);
	HpMax = Text(TEXT("/ 0"), 15, Palette::Ash, true, true);
	AddH(Nums, HpText, 8.f);
	AddH(Nums, HpMax);
	AddV(Hp, Nums, 2.f);
	HpBar = MakeBar(WidgetTree, FLinearColor::White);
	AddV(Hp, Sized(HpBar, 280.f, 14.f), 3.f);
	GuardBar = MakeBar(WidgetTree, Palette::Shield);
	AddV(Hp, Sized(GuardBar, 280.f, 5.f), 0.f);
	Place(Hp, FVector2D(0, 1), FVector2D(0, 1), FVector2D(Edge, -Edge));

	// bottom-right: ammo above the ability tiles, ult meter in the corner
	UVerticalBox* Right = WidgetTree->ConstructWidget<UVerticalBox>();
	AmmoText = Text(TEXT(""), 30, Palette::Bone, true, true);
	AmmoText->SetJustification(ETextJustify::Right);
	AddV(Right, AmmoText, 6.f);
	UHorizontalBox* Row = WidgetTree->ConstructWidget<UHorizontalBox>();
	const TCHAR* Keys[] = { TEXT("RMB"), TEXT("Shift"), TEXT("E") };
	for (int32 I = 0; I < 3; ++I)
	{
		UBorder* Tile = Panel(FLinearColor(FColor(0x0D, 0x1A, 0x1C)).CopyWithNewOpacity(0.78f), 4.f, Palette::Gold);
		UVerticalBox* In = WidgetTree->ConstructWidget<UVerticalBox>();
		UTextBlock* Cd = Text(TEXT(""), 22, Palette::Bone, true, true);
		Cd->SetJustification(ETextJustify::Center);
		UTextBlock* K = Text(Keys[I], 11, Palette::Ash);
		K->SetJustification(ETextJustify::Center);
		AddV(In, Sized(Cd, 0.f, 34.f), 0.f);
		AddV(In, K, 0.f);
		Tile->SetContent(In);
		AddH(Row, Sized(Tile, 60.f, 60.f), 12.f);
		Tiles.Add(Tile);
		CdText.Add(Cd);
	}
	AddV(Right, Row, 0.f, false);
	Place(Right, FVector2D(1, 1), FVector2D(1, 1), FVector2D(-(Edge + UltSize + 18.f), -Edge));

	UVerticalBox* Ult = WidgetTree->ConstructWidget<UVerticalBox>();
	UltText = Text(TEXT(""), 20, Palette::Bone, true, true);
	UltText->SetJustification(ETextJustify::Center);
	UTextBlock* Q = Text(TEXT("Q"), 11, Palette::Ash);
	Q->SetJustification(ETextJustify::Center);
	AddV(Ult, UltText, 0.f);
	AddV(Ult, Q, 0.f);
	UCanvasPanelSlot* US = Place(Sized(Ult, UltSize), FVector2D(1, 1), FVector2D(0.5f, 0.5f), FVector2D(-(Edge + UltSize * 0.5f), -(Edge + UltSize * 0.5f)));
	US->SetAlignment(FVector2D(0.5f, 0.5f));

	// top-centre: objective / score bar
	UHorizontalBox* Top = WidgetTree->ConstructWidget<UHorizontalBox>();
	UVerticalBox* L = WidgetTree->ConstructWidget<UVerticalBox>();
	Label0 = Text(Tr(TEXT("team0")), 11, Palette::Team0, true, true);
	Score0 = Text(TEXT("0"), 26, Palette::Team0, true, true);
	AddV(L, Label0, 0.f); AddV(L, Score0, 0.f);
	UVerticalBox* M = WidgetTree->ConstructWidget<UVerticalBox>();
	Timer = Text(TEXT("0:00"), 24, Palette::Bone, true, true);
	Timer->SetJustification(ETextJustify::Center);
	ModeStatus = Text(TEXT(""), 11, Palette::Gold, true, true);
	ModeStatus->SetJustification(ETextJustify::Center);
	AddV(M, Timer, 0.f); AddV(M, ModeStatus, 0.f);
	UVerticalBox* R = WidgetTree->ConstructWidget<UVerticalBox>();
	Label1 = Text(Tr(TEXT("team1")), 11, Palette::Red, true, true);
	Label1->SetJustification(ETextJustify::Right);
	Score1 = Text(TEXT("0"), 26, Palette::Red, true, true);
	Score1->SetJustification(ETextJustify::Right);
	AddV(R, Label1, 0.f); AddV(R, Score1, 0.f);
	AddH(Top, Sized(L, 200.f), 20.f);
	AddH(Top, Sized(M, 120.f), 20.f);
	AddH(Top, Sized(R, 200.f), 0.f);
	Place(Top, FVector2D(0.5f, 0), FVector2D(0.5f, 0), FVector2D(0, 10));

	// top-right: kill feed
	Feed = WidgetTree->ConstructWidget<UVerticalBox>();
	Place(Feed, FVector2D(1, 0), FVector2D(1, 0), FVector2D(-12, 96));

	// centre messages
	Message = Text(TEXT(""), 16, Palette::Gold, true, true);
	Place(Message, FVector2D(0.5f, 0.5f), FVector2D(0.5f, 0), FVector2D(0, 48));
	Respawn = Text(TEXT(""), 18, Palette::Bone, true, true);
	Respawn->SetJustification(ETextJustify::Center);
	Place(Respawn, FVector2D(0.5f, 0.4f), FVector2D(0.5f, 0.5f));

	// scoreboard (Tab)
	Board = Panel(Palette::Card, 18.f, Palette::Line);
	Board->SetVisibility(ESlateVisibility::Collapsed);
	Place(Board, FVector2D(0.5f, 0.45f), FVector2D(0.5f, 0.5f));
}

void UOtukenHUDWidget::NativeConstruct()
{
	Super::NativeConstruct();
	HitHandle = FOtukenEvents::OnHit().AddUObject(this, &UOtukenHUDWidget::OnHit);
}

void UOtukenHUDWidget::NativeDestruct()
{
	FOtukenEvents::OnHit().Remove(HitHandle);
	Super::NativeDestruct();
}

AOtukenCharacter* UOtukenHUDWidget::Local() const
{
	return Cast<AOtukenCharacter>(GetOwningPlayerPawn());
}

AOtukenCharacter* UOtukenHUDWidget::ByIndex(int32 Index) const
{
	if (Index < 0 || !GetWorld()) return nullptr;
	for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It) if (It->Unit.Index == Index) return *It;
	return nullptr;
}

FString UOtukenHUDWidget::NameOf(int32 Index) const
{
	if (UOtukenMatchSubsystem* M = GetWorld() ? GetWorld()->GetSubsystem<UOtukenMatchSubsystem>() : nullptr)
		if (M->GetSim()) if (FSimUnit* U = M->GetSim()->UnitAt(Index)) if (!U->Name.IsEmpty()) return U->Name;
	if (AOtukenCharacter* C = ByIndex(Index)) if (const FHeroSpec* H = C->Spec()) return H->Stats.DisplayName;
	return TEXT("?");
}

void UOtukenHUDWidget::OnHit(const FHitEvent& E)
{
	AOtukenCharacter* Me = Local();
	const int32 MyIndex = Me ? Me->Unit.Index : -1;
	if (E.bKilled)
	{
		FKillRow Row;
		Row.Killer = E.SourceIndex >= 0 ? NameOf(E.SourceIndex) : FString(TEXT("—"));
		Row.Victim = NameOf(E.TargetIndex);
		if (AOtukenCharacter* K = ByIndex(E.SourceIndex)) Row.KillerTeam = K->Unit.Team;
		if (AOtukenCharacter* V = ByIndex(E.TargetIndex)) Row.VictimTeam = V->Unit.Team;
		Row.bMine = MyIndex >= 0 && (E.SourceIndex == MyIndex || E.TargetIndex == MyIndex);
		KillFeed.Push(Row);
		bFeedDirty = true;
	}
	if (MyIndex >= 0 && E.SourceIndex == MyIndex && E.TargetIndex != MyIndex && E.Kind != EHitKind::OverTime)
	{
		bMarkerKill = E.bKilled;
		bMarkerHead = E.Kind == EHitKind::Headshot;
		MarkerLife = bMarkerKill ? 0.45f : 0.3f;
		Marker = MarkerLife; // a new hit restarts the marker
	}
}

void UOtukenHUDWidget::RefreshFeed()
{
	bFeedDirty = false;
	Feed->ClearChildren();
	const int32 MyTeam = Local() ? Local()->Unit.Team : 0;
	for (const FKillRow& Row : KillFeed.Rows)
	{
		UBorder* B = Panel(FLinearColor(FColor(0x0A, 0x17, 0x1A)).CopyWithNewOpacity(0.75f), 4.f, Row.bMine ? Palette::Gold : FLinearColor::Transparent);
		UHorizontalBox* H = WidgetTree->ConstructWidget<UHorizontalBox>();
		AddH(H, Text(Row.Killer, 14, Palette::TeamColor(Row.KillerTeam, MyTeam)), 8.f);
		AddH(H, Text(TEXT("▸"), 14, Palette::Ash), 8.f);
		AddH(H, Text(Row.Victim, 14, Palette::TeamColor(Row.VictimTeam, MyTeam)), 0.f);
		B->SetContent(H);
		AddV(Feed, B, 4.f, false);
		if (UVerticalBoxSlot* S = Cast<UVerticalBoxSlot>(B->Slot)) S->SetHorizontalAlignment(HAlign_Right);
	}
}

void UOtukenHUDWidget::RefreshBoard()
{
	AOtukenCharacter* Me = Local();
	const int32 MyTeam = Me ? Me->Unit.Team : 0;
	TArray<FScoreRow> Rows;
	for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It)
	{
		if (It->Unit.Index < 0) continue;
		FScoreRow R;
		R.Name = NameOf(It->Unit.Index);
		R.Hero = It->Spec() ? It->Spec()->Stats.DisplayName : FString();
		R.Team = It->Unit.Team; R.Kills = It->Unit.Kills; R.Deaths = It->Unit.Deaths; R.Assists = It->Unit.Assists;
		R.bYou = *It == Me;
		Rows.Add(R);
	}
	SortScoreboard(Rows);
	UVerticalBox* V = WidgetTree->ConstructWidget<UVerticalBox>();
	auto Line = [&](const FString& A, const FString& B, const FString& K, const FString& D, const FString& As, const FLinearColor& C, bool bBold)
	{
		UHorizontalBox* H = WidgetTree->ConstructWidget<UHorizontalBox>();
		AddH(H, Sized(Text(A, 15, C, bBold), 220.f), 4.f);
		AddH(H, Sized(Text(B, 13, Palette::Ash, false), 130.f), 4.f);
		AddH(H, Sized(Text(K, 15, Palette::Bone), 50.f), 4.f);
		AddH(H, Sized(Text(D, 15, Palette::Bone), 50.f), 4.f);
		AddH(H, Sized(Text(As, 15, Palette::Bone), 50.f), 0.f);
		AddV(V, H, 4.f);
	};
	Line(TEXT(""), Tr(TEXT("sb_hero")), TEXT("K"), TEXT("D"), TEXT("A"), Palette::Ash, true);
	for (const FScoreRow& R : Rows)
		Line(R.bYou ? R.Name + TEXT(" ") + Tr(TEXT("you")) : R.Name, R.Hero, FString::FromInt(R.Kills), FString::FromInt(R.Deaths), FString::FromInt(R.Assists),
			R.bYou ? Palette::Gold : Palette::TeamColor(R.Team, MyTeam), R.bYou);
	Board->SetContent(V);
}

void UOtukenHUDWidget::SetScoreboard(bool bShow)
{
	if (bShow == bBoard) return;
	bBoard = bShow;
	BoardRefresh = 0.f;
	Board->SetVisibility(bShow ? ESlateVisibility::HitTestInvisible : ESlateVisibility::Collapsed);
}

void UOtukenHUDWidget::TogglePause()
{
	if (bEnded) return;
	if (SettingsPage) { SettingsPage->RemoveFromParent(); SettingsPage = nullptr; return; }
	bPaused = !bPaused;
	APlayerController* PC = GetOwningPlayer();
	UGameplayStatics::SetGamePaused(this, bPaused); // offline: the simulation freezes
	if (PC)
	{
		PC->SetShowMouseCursor(bPaused);
		if (bPaused) PC->SetInputMode(FInputModeGameAndUI().SetHideCursorDuringCapture(false));
		else PC->SetInputMode(FInputModeGameOnly());
	}
	if (!bPaused)
	{
		if (PauseLayer) { PauseLayer->RemoveFromParent(); PauseLayer = nullptr; }
		return;
	}
	PauseLayer = Panel(FLinearColor(FColor(0x08, 0x11, 0x12)).CopyWithNewOpacity(0.8f), 0.f);
	UVerticalBox* V = WidgetTree->ConstructWidget<UVerticalBox>();
	UTextBlock* T = Text(Tr(TEXT("paused")), 40, Palette::Bone);
	T->SetJustification(ETextJustify::Center);
	AddV(V, T, 20.f);
	AddV(V, Sized(Button(Tr(TEXT("resume")), TEXT("resume"), true, false, 20), 320.f, 52.f), 10.f);
	AddV(V, Sized(Button(Tr(TEXT("settings")), TEXT("settings")), 320.f, 44.f), 10.f);
	AddV(V, Sized(Button(Tr(TEXT("leave")), TEXT("leave")), 320.f, 44.f), 0.f);
	PauseLayer->SetHorizontalAlignment(HAlign_Center);
	PauseLayer->SetVerticalAlignment(VAlign_Center);
	PauseLayer->SetContent(V);
	Fill(PauseLayer);
}

void UOtukenHUDWidget::ShowEnd(int32 Winner, int32 LocalTeam)
{
	bEnded = true;
	if (bPaused) TogglePause();
	if (APlayerController* PC = GetOwningPlayer())
	{
		PC->SetShowMouseCursor(true);
		PC->SetInputMode(FInputModeGameAndUI().SetHideCursorDuringCapture(false));
	}
	EndLayer = Panel(FLinearColor(FColor(0x08, 0x11, 0x12)).CopyWithNewOpacity(0.82f), 0.f);
	UVerticalBox* V = WidgetTree->ConstructWidget<UVerticalBox>();
	const bool bDraw = Winner == -1, bWin = Winner == LocalTeam;
	UTextBlock* T = Text(Tr(bDraw ? TEXT("draw") : bWin ? TEXT("victory") : TEXT("defeat")), 60, bDraw ? Palette::Bone : bWin ? Palette::Gold : Palette::Red);
	T->SetJustification(ETextJustify::Center);
	AddV(V, T, 24.f);
	AddV(V, Sized(Button(Tr(TEXT("home")), TEXT("leave"), true, false, 20), 320.f, 52.f), 0.f);
	EndLayer->SetHorizontalAlignment(HAlign_Center);
	EndLayer->SetVerticalAlignment(VAlign_Center);
	EndLayer->SetContent(V);
	Fill(EndLayer);
	SetScoreboard(true);
}

void UOtukenHUDWidget::OnButton(const FString& Id)
{
	if (Id == TEXT("resume")) TogglePause();
	else if (Id == TEXT("leave"))
	{
		UGameplayStatics::SetGamePaused(this, false);
		UGameplayStatics::OpenLevel(this, FName(TEXT("/Engine/Maps/Entry")), true);
	}
	else if (Id == TEXT("settings"))
	{
		SettingsPage = CreateWidget<UOtukenMenuWidget>(GetOwningPlayer(), UOtukenMenuWidget::StaticClass());
		SettingsPage->bInMatch = true;
		SettingsPage->ShowPage(EOtukenPage::Settings);
		SettingsPage->OnClosed.BindWeakLambda(this, [this]() { SettingsPage = nullptr; });
		SettingsPage->AddToViewport(10);
	}
}

void UOtukenHUDWidget::NativeTick(const FGeometry& G, float Dt)
{
	Super::NativeTick(G, Dt);
	Marker = FMath::Max(0.f, Marker - Dt);
	const int32 Before = KillFeed.Rows.Num();
	KillFeed.Tick(Dt);
	if (bFeedDirty || KillFeed.Rows.Num() != Before) RefreshFeed();

	AOtukenCharacter* C = Local();
	if (C && !bSettingsApplied) bSettingsApplied = UOtukenMenuWidget::ApplyPlayerSettings(GetOwningPlayer());
	const FOtukenUnitRep U = C ? C->Unit : FOtukenUnitRep();
	bAlive = C && U.bAlive;

	// health (one continuous bar; armour + shield on a thin bar beneath)
	if (C && C->Spec()) HeroName->SetText(FText::FromString(C->Spec()->Stats.DisplayName.ToUpper()));
	const float Total = U.MaxHealth + U.MaxArmour + U.MaxShield;
	const float Now = U.Health + U.Armour + U.Shield;
	HpText->SetText(FText::AsNumber(FMath::CeilToInt(Now + U.Overhealth)));
	HpText->SetColorAndOpacity(FSlateColor(IsLowHealth(Now, Total) ? Palette::Red : Palette::Bone));
	HpMax->SetText(FText::FromString(U.Overhealth > 0.f ? FString::Printf(TEXT("/ %d  +%d"), FMath::RoundToInt(Total), FMath::RoundToInt(U.Overhealth)) : FString::Printf(TEXT("/ %d"), FMath::RoundToInt(Total))));
	HpBar->SetPercent(U.MaxHealth > 0.f ? U.Health / U.MaxHealth : 0.f);
	const float GuardMax = U.MaxArmour + U.MaxShield;
	GuardBar->SetVisibility(GuardMax > 0.f ? ESlateVisibility::HitTestInvisible : ESlateVisibility::Hidden);
	GuardBar->SetPercent(GuardMax > 0.f ? (U.Armour + U.Shield) / GuardMax : 0.f);
	GuardBar->SetFillColorAndOpacity(U.MaxShield > U.MaxArmour ? Palette::Shield : Palette::Armour);

	// abilities: tile order alt, skill2, skill1
	const int32 CdSlot[] = { 1, 3, 2 };
	for (int32 I = 0; I < 3; ++I)
	{
		const float Cd = U.Cooldowns[CdSlot[I]];
		CdText[I]->SetText(FText::FromString(FormatCooldown(Cd)));
		Tiles[I]->SetBrushColor(Cd > 0.f ? FLinearColor(1, 1, 1, 0.45f) : FLinearColor::White);
	}
	UltFrac = FMath::Clamp(U.Ult / 100.f, 0.f, 1.f);
	UltText->SetText(FText::FromString(UltFrac >= 1.f ? Tr(TEXT("ult_ready")) : FormatPercent(UltFrac)));
	UltText->SetColorAndOpacity(FSlateColor(UltFrac >= 1.f ? Palette::Gold : Palette::Bone));
	AmmoText->SetText(FText::FromString(FormatAmmo(U.Ammo, U.MaxAmmo)));
	AmmoText->SetColorAndOpacity(FSlateColor(U.MaxAmmo > 0 && U.Ammo == 0 ? Palette::Red : Palette::Bone));

	FString Msg;
	if (bAlive && U.ReloadLeft > 0.f) Msg = Tr(TEXT("reloading"));
	else if (bAlive && U.MaxAmmo > 0 && U.Ammo == 0) Msg = Tr(TEXT("press_reload"));
	Message->SetText(FText::FromString(Msg));
	Respawn->SetText(FText::FromString(C && !U.bAlive ? Tr(TEXT("fallen")) + TEXT("\n") + Tr(TEXT("respawn")).Replace(TEXT("%s"), *FString::FromInt(FMath::CeilToInt(U.RespawnLeft))) : FString()));

	// objective bar
	if (const AOtukenGameState* GS = GetWorld() ? GetWorld()->GetGameState<AOtukenGameState>() : nullptr)
	{
		const FOtukenModeRep& M = GS->Mode;
		const int32 Mine = U.Team == 1 ? 1 : 0;
		const float Ours = Mine == 0 ? M.Score0 : M.Score1, Theirs = Mine == 0 ? M.Score1 : M.Score0;
		const EGameModeKind Kind = static_cast<EGameModeKind>(M.Kind);
		auto Val = [Kind](float V) { return Kind == EGameModeKind::Control ? FormatPercent(V / 100.f) : FString::FromInt(FMath::RoundToInt(V)); };
		Score0->SetText(FText::FromString(Val(Ours)));
		Score1->SetText(FText::FromString(Val(Theirs)));
		Label0->SetText(FText::FromString(Tr(Mine == 0 ? TEXT("team0") : TEXT("team1")) + TEXT(" ") + Tr(TEXT("you"))));
		Label1->SetText(FText::FromString(Tr(Mine == 0 ? TEXT("team1") : TEXT("team0"))));
		Timer->SetText(FText::FromString(FormatTimer(M.TimeLeft)));
		FString St;
		if (M.bOvertime) St = Tr(TEXT("overtime"));
		else if (Kind == EGameModeKind::Control && M.bContested) St = Tr(TEXT("contested"));
		else if (Kind == EGameModeKind::Ctf) St = Tr(TEXT("round")).Replace(TEXT("%s"), *FString::FromInt(M.Round));
		ModeStatus->SetText(FText::FromString(St));
		if (M.Winner != -2 && !bEnded) ShowEnd(M.Winner, Mine);
	}

	if (bBoard && (BoardRefresh -= Dt) <= 0.f) { BoardRefresh = 0.25f; RefreshBoard(); }
}

int32 UOtukenHUDWidget::NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
	int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const
{
	Layer = Super::NativePaint(Args, G, Cull, Out, Layer, Style, bParentEnabled) + 1;
	const FVector2D Size = G.GetLocalSize();
	const FVector2D C = Size * 0.5f;

	// ult meter ring (bottom-right corner)
	const FVector2D UC(Size.X - Edge - UltSize * 0.5f, Size.Y - Edge - UltSize * 0.5f);
	const float R = UltSize * 0.5f;
	Arc(Out, Layer, G, UC, R, 0.f, UE_TWO_PI, FLinearColor(1, 1, 1, 0.12f), 7.f);
	if (UltFrac > 0.f) Arc(Out, Layer, G, UC, R, 0.f, UE_TWO_PI * UltFrac, UltFrac >= 1.f ? Otuken::UI::Palette::Gold : Otuken::UI::Palette::Ult, 7.f);
	if (UltFrac >= 1.f)
	{
		const float Breathe = 0.5f + 0.5f * FMath::Sin(FPlatformTime::Seconds() * 3.0);
		Arc(Out, Layer, G, UC, R + 6.f + 3.f * Breathe, 0.f, UE_TWO_PI, Otuken::UI::Palette::Gold.CopyWithNewOpacity(0.2f + 0.2f * Breathe), 2.f);
	}

	if (!bAlive) return Layer;
	// crosshair: four arms with a gap and a centre dot, shadowed
	const float Gap = 5.f, Arm = 9.f;
	const FVector2D Dirs[] = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
	for (int32 Pass = 0; Pass < 2; ++Pass)
		for (const FVector2D& D : Dirs)
			Seg(Out, Layer, G, C + D * Gap, C + D * (Gap + Arm), Pass == 0 ? FLinearColor(0, 0, 0, 0.5f) : FLinearColor(1, 1, 1, 0.9f), Pass == 0 ? 4.f : 2.f);
	Seg(Out, Layer, G, C - FVector2D(0.8f, 0), C + FVector2D(0.8f, 0), FLinearColor::White, 1.6f);

	// hit marker: X that pops then fades
	if (Marker > 0.f)
	{
		const float T = 1.f - Marker / MarkerLife; // 0 -> 1
		const float Pop = T < 0.27f ? FMath::Lerp(1.35f, 1.f, T / 0.27f) : 1.f;
		const float R0 = (bMarkerHead || bMarkerKill) ? 9.f : 8.f;
		const float R1 = (bMarkerKill ? 24.f : bMarkerHead ? 22.f : 17.f) * Pop;
		const FLinearColor Col = (bMarkerKill ? Otuken::UI::Palette::Red : bMarkerHead ? Otuken::UI::Palette::Gold : FLinearColor::White).CopyWithNewOpacity(FMath::Clamp(Marker / MarkerLife * 1.5f, 0.f, 1.f));
		const float W = (bMarkerHead || bMarkerKill) ? 4.f : 3.f;
		for (const FVector2D& D : { FVector2D(1, 1), FVector2D(-1, 1), FVector2D(1, -1), FVector2D(-1, -1) })
			Seg(Out, Layer, G, C + D.GetSafeNormal() * R0, C + D.GetSafeNormal() * R1, Col, W);
		if (bMarkerKill) Arc(Out, Layer, G, C, 30.f, 0.f, UE_TWO_PI, Col, 2.f);
	}
	return Layer;
}

void UOtukenTouchHUDWidget::Build()
{
	// Invisible hit circles over the painted buttons; no labels anywhere.
	FButtonStyle Clear;
	Clear.SetNormal(FSlateNoResource()); Clear.SetHovered(FSlateNoResource()); Clear.SetPressed(FSlateNoResource());
	for (const FTouchButton& B : TouchLayout())
	{
		UButton* Btn = Button(FString(), TouchId(B.Action));
		Btn->SetStyle(Clear);
		Btn->ClearChildren();
		Place(Sized(Btn, B.Radius * 2.f, B.Radius * 2.f), B.Anchor, FVector2D(0.5f, 0.5f), B.Offset);
	}
}

void UOtukenTouchHUDWidget::OnButton(const FString& Id)
{
	UE_LOG(LogTemp, Verbose, TEXT("Touch %s"), *Id); // stub: touch input is not wired yet
}

int32 UOtukenTouchHUDWidget::NativePaint(const FPaintArgs& Args, const FGeometry& G, const FSlateRect& Cull, FSlateWindowElementList& Out,
	int32 Layer, const FWidgetStyle& Style, bool bParentEnabled) const
{
	Layer = Super::NativePaint(Args, G, Cull, Out, Layer, Style, bParentEnabled) + 1;
	const FVector2D Size = G.GetLocalSize();
	for (const FTouchButton& B : TouchLayout())
	{
		const FVector2D C = B.Anchor * Size + B.Offset;
		const bool bFire = B.Action == ETouchAction::Fire, bUlt = B.Action == ETouchAction::Ult;
		const FLinearColor Ring = bFire ? Palette::Red : bUlt ? Palette::Ult : Palette::Bone.CopyWithNewOpacity(0.6f);
		Arc(Out, Layer, G, C, B.Radius * 0.5f, 0.f, UE_TWO_PI, FLinearColor(FColor(0x08, 0x11, 0x12)).CopyWithNewOpacity(0.62f), B.Radius); // backing disc
		Arc(Out, Layer, G, C, B.Radius, 0.f, UE_TWO_PI, Ring, bFire ? 3.f : 2.f);
		for (const TArray<FVector2D>& Line : TouchIcon(B.Action))
		{
			TArray<FVector2D> Pts;
			for (const FVector2D& P : Line) Pts.Add(C + P * B.Radius * 0.5f);
			FSlateDrawElement::MakeLines(Out, Layer + 1, G.ToPaintGeometry(), Pts, ESlateDrawEffect::None, Palette::Bone, true, 2.5f);
		}
	}
	return Layer + 1;
}
