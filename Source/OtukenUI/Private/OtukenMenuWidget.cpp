#include "OtukenMenuWidget.h"
#include "OtukenUI.h"
#include "OtukenUIModel.h"
#include "OtukenUserSettings.h"
#include "OtukenCharacter.h"
#include "OtukenPlayerController.h"
#include "MapCatalog.h"
#include "AudioDevice.h"
#include "Blueprint/WidgetTree.h"
#include "Components/Border.h"
#include "Components/Button.h"
#include "Components/CanvasPanel.h"
#include "Components/CanvasPanelSlot.h"
#include "Components/HorizontalBox.h"
#include "Components/ScrollBox.h"
#include "Components/Slider.h"
#include "Components/TextBlock.h"
#include "Components/UniformGridPanel.h"
#include "Components/UniformGridSlot.h"
#include "Components/VerticalBox.h"
#include "Engine/Engine.h"
#include "GameFramework/GameUserSettings.h"
#include "Kismet/GameplayStatics.h"
#include "Kismet/KismetSystemLibrary.h"

using namespace Otuken;
using namespace Otuken::UI;

namespace
{
	const TCHAR* ModeOption(EGameModeKind K)
	{
		switch (K)
		{
		case EGameModeKind::Control: return TEXT("control");
		case EGameModeKind::Ctf: return TEXT("ctf");
		case EGameModeKind::Escort: return TEXT("escort");
		case EGameModeKind::Ffa: return TEXT("ffa");
		default: return TEXT("deathmatch");
		}
	}
	FString MapName(const FMapDef& M) { return IsTurkish() ? M.NameTr : M.NameEn; }
	FString ModeName(const FMapDef& M) { return IsTurkish() ? M.ModeNameTr : M.ModeNameEn; }
	FUserSettings& S() { return FUserSettings::Get(); }
}

FString UOtukenMenuWidget::MatchUrlOptions(int32 ModeIndex, const FString& Hero, int32 Difficulty)
{
	const TArray<FMapDef>& Maps = MapCatalog::All();
	const FMapDef& M = Maps[FMath::Clamp(ModeIndex, 0, Maps.Num() - 1)];
	const TCHAR* Diff = Difficulty <= 0 ? TEXT("easy") : Difficulty == 1 ? TEXT("normal") : TEXT("hard");
	return FString::Printf(TEXT("game=/Script/OtukenApp.OtukenBotMatchGameMode?mode=%s?map=%s?hero=%s?difficulty=%s"),
		ModeOption(M.Mode), *M.Key, *(HeroCatalog::Get(Hero) ? Hero : FString(TEXT("bozkurt"))), Diff);
}

void UOtukenMenuWidget::StartBotMatch(UObject* WorldContext)
{
	S().Save();
	const FString Options = MatchUrlOptions(S().Mode, S().Hero, S().Difficulty);
	UE_LOG(LogOtukenUI, Log, TEXT("Starting bot match: %s"), *Options);
	UGameplayStatics::OpenLevel(WorldContext, FName(TEXT("/Engine/Maps/Entry")), true, Options);
}

void UOtukenMenuWidget::ApplyEngineSettings()
{
	SetLanguage(S().Language);
	if (!GEngine) return;
	if (UGameUserSettings* G = GEngine->GetGameUserSettings())
	{
		G->SetOverallScalabilityLevel(S().Quality);
		G->ApplySettings(false);
	}
	if (FAudioDeviceHandle D = GEngine->GetMainAudioDevice()) D->SetTransientPrimaryVolume(S().Volume);
}

bool UOtukenMenuWidget::ApplyPlayerSettings(APlayerController* PC)
{
	AOtukenPlayerController* P = Cast<AOtukenPlayerController>(PC);
	if (!P) return false;
	P->MouseSensitivity = S().MouseSensitivity;
	P->bInvertY = S().bInvertY;
	AOtukenCharacter* C = P->GetPawn<AOtukenCharacter>();
	if (!C) return false;
	C->Feel.FovBase = S().Fov;
	C->Rig.bThirdPerson = S().bThirdPerson;
	return true;
}

void UOtukenMenuWidget::ShowPage(EOtukenPage P)
{
	Page = P;
	Root->ClearChildren();
	Clicks.Reset();
	Build();
}

void UOtukenMenuWidget::Build()
{
	SetLanguage(S().Language);
	switch (Page)
	{
	case EOtukenPage::Home: BuildHome(); break;
	case EOtukenPage::Heroes: BuildHeroes(); break;
	case EOtukenPage::Play: BuildPlay(); break;
	case EOtukenPage::Settings: BuildSettings(); break;
	}
}

void UOtukenMenuWidget::BuildTopBar(bool bBack)
{
	UHorizontalBox* Bar = WidgetTree->ConstructWidget<UHorizontalBox>();
	if (bBack) AddH(Bar, Button(Tr(TEXT("back")), bInMatch ? TEXT("close") : TEXT("tab:home"), false, false, 15), 24.f);
	AddH(Bar, Text(TEXT("ÖTÜKEN"), 30, Palette::Gold), 32.f);
	Place(Bar, FVector2D(0, 0), FVector2D(0, 0), FVector2D(32, 18));
	if (!bInMatch) Place(Button(IsTurkish() ? TEXT("EN") : TEXT("TR"), TEXT("lang"), false, false, 13), FVector2D(1, 0), FVector2D(1, 0), FVector2D(-32, 18));
}

void UOtukenMenuWidget::BuildRoster(const FString& IdPrefix)
{
	UHorizontalBox* Row = WidgetTree->ConstructWidget<UHorizontalBox>();
	for (const FHeroSpec& H : HeroCatalog::All())
		AddH(Row, Sized(Button(FString::Printf(TEXT("%s\n%s"), *H.Stats.DisplayName, *RoleName(H.Stats.Role)), IdPrefix + H.Stats.Key, false, H.Stats.Key == S().Hero, 11), 70.f, 58.f), 6.f);
	Place(Row, FVector2D(0, 1), FVector2D(0, 1), FVector2D(32, -24));
}

UWidget* UOtukenMenuWidget::HeroBlock(const FString& Key, bool bFull)
{
	const FHeroSpec* H = HeroCatalog::Get(Key);
	if (!H) H = &HeroCatalog::All()[0];
	const FHeroStats& St = H->Stats;
	UVerticalBox* V = WidgetTree->ConstructWidget<UVerticalBox>();
	AddV(V, Text(FString::Printf(TEXT("%s  ·  %d %s"), *RoleName(St.Role), FMath::RoundToInt(St.TotalHealth), *Tr(TEXT("health"))), 13, Palette::Gold), 2.f);
	AddV(V, Text(St.DisplayName.ToUpper(), bFull ? 40 : 56, Palette::FromHex(St.ColorHex)), 4.f);
	FString Dots;
	for (int32 I = 1; I <= 3; ++I) Dots += I <= St.Difficulty ? TEXT("●") : TEXT("○");
	AddV(V, Text(FString::Printf(TEXT("%s: %s"), *Tr(TEXT("difficulty")), *Dots), 14, Palette::Ash, false), 8.f);
	if (bFull)
	{
		auto Names = [](const TArray<FString>& Keys)
		{
			TArray<FString> Out;
			for (const FString& K : Keys) if (const FHeroSpec* O = HeroCatalog::Get(K)) Out.Add(O->Stats.DisplayName);
			return FString::Join(Out, TEXT(", "));
		};
		AddV(V, Text(Tr(TEXT("strong")), 12, FLinearColor(FColor(0x8C, 0xFF, 0x99))), 2.f);
		AddV(V, Text(Names(St.StrongAgainst), 15, Palette::Bone, false), 8.f);
		AddV(V, Text(Tr(TEXT("weak")), 12, Palette::Red), 2.f);
		AddV(V, Text(Names(St.WeakAgainst), 15, Palette::Bone, false), 8.f);
		const float Hp = St.Health();
		AddV(V, Text(FString::Printf(TEXT("%.0f / %.0f / %.0f  ·  %.1f m/s"), Hp, St.Armour, St.Shield, St.MoveSpeed), 13, Palette::Ash, false), 4.f);
	}
	return V;
}

void UOtukenMenuWidget::BuildHome()
{
	Fill(Panel(FLinearColor(Palette::Night).CopyWithNewOpacity(0.55f), 0.f));
	BuildTopBar(false);
	// main menu list on the left
	UVerticalBox* List = WidgetTree->ConstructWidget<UVerticalBox>();
	AddV(List, Sized(Button(Tr(TEXT("play")), TEXT("tab:play"), true, false, 28), 300.f, 64.f), 10.f);
	AddV(List, Sized(Button(Tr(TEXT("heroes")), TEXT("tab:heroes"), false, false, 20), 300.f, 48.f), 8.f);
	AddV(List, Sized(Button(Tr(TEXT("settings")), TEXT("tab:settings"), false, false, 20), 300.f, 48.f), 8.f);
	AddV(List, Sized(Button(Tr(TEXT("quit")), TEXT("quit"), false, false, 20), 300.f, 48.f), 0.f);
	Place(List, FVector2D(0, 0.42f), FVector2D(0, 0.5f), FVector2D(32, 0));

	const TArray<FMapDef>& Maps = MapCatalog::All();
	const FMapDef& M = Maps[FMath::Clamp(S().Mode, 0, Maps.Num() - 1)];
	UVerticalBox* Hero = WidgetTree->ConstructWidget<UVerticalBox>();
	AddV(Hero, HeroBlock(S().Hero, false), 4.f, false);
	AddV(Hero, Text(FString::Printf(TEXT("%s · %s · %s"), *ModeName(M), *MapName(M), *DifficultyName(S().Difficulty)), 13, Palette::Ash, false), 0.f, false);
	Place(Hero, FVector2D(1, 1), FVector2D(1, 1), FVector2D(-40, -32));
}

void UOtukenMenuWidget::BuildHeroes()
{
	Fill(Panel(FLinearColor(Palette::Night).CopyWithNewOpacity(0.7f), 0.f));
	BuildTopBar(true);
	UBorder* Card = Panel(Palette::Felt, 20.f, Palette::Line);
	Card->SetContent(Sized(HeroBlock(S().Hero, true), 400.f));
	Place(Card, FVector2D(0, 0), FVector2D(0, 0), FVector2D(32, 84));
	BuildRoster(TEXT("hero:"));
	Place(Sized(Button(Tr(TEXT("play")), TEXT("tab:play"), true, false, 26), 220.f, 64.f), FVector2D(1, 1), FVector2D(1, 1), FVector2D(-32, -24));
}

UWidget* UOtukenMenuWidget::OptionRow(const FString& Label, const TArray<TPair<FString, FString>>& Choices, const FString& Current)
{
	UHorizontalBox* H = WidgetTree->ConstructWidget<UHorizontalBox>();
	AddH(H, Sized(Text(Label, 16, Palette::Bone, false), 230.f), 8.f);
	for (const TPair<FString, FString>& C : Choices) AddH(H, Button(C.Value, C.Key, false, C.Key == Current, 14), 6.f);
	return H;
}

void UOtukenMenuWidget::BuildPlay()
{
	Fill(Panel(FLinearColor(Palette::Night).CopyWithNewOpacity(0.8f), 0.f));
	BuildTopBar(true);
	UVerticalBox* Col = WidgetTree->ConstructWidget<UVerticalBox>();
	AddV(Col, Text(Tr(TEXT("how_play")), 22, Palette::Bone), 12.f);
	AddV(Col, Text(Tr(TEXT("game_mode")), 12, Palette::Ash), 4.f);
	const TArray<FMapDef>& Maps = MapCatalog::All();
	for (int32 I = 0; I < Maps.Num(); ++I)
		AddV(Col, Sized(Button(FString::Printf(TEXT("%s  ·  %s"), *ModeName(Maps[I]).ToUpper(), *MapName(Maps[I])), FString::Printf(TEXT("mode:%d"), I), false, I == S().Mode, 16), 460.f, 44.f), 4.f);
	AddV(Col, Text(Tr(TEXT("rival")), 12, Palette::Ash), 4.f);
	AddV(Col, OptionRow(FString(), { { TEXT("diff:0"), Tr(TEXT("easy")) }, { TEXT("diff:1"), Tr(TEXT("normal")) }, { TEXT("diff:2"), Tr(TEXT("hard")) } },
		FString::Printf(TEXT("diff:%d"), S().Difficulty)), 0.f);
	Place(Col, FVector2D(0, 0), FVector2D(0, 0), FVector2D(32, 84));
	Place(HeroBlock(S().Hero, false), FVector2D(1, 0), FVector2D(1, 0), FVector2D(-40, 84));
	AddV(Col, Text(Tr(TEXT("your_hero")), 12, Palette::Ash), 0.f);
	BuildRoster(TEXT("phero:"));
	Place(Sized(Button(Tr(TEXT("start")), TEXT("start"), true, false, 24), 260.f, 64.f), FVector2D(1, 1), FVector2D(1, 1), FVector2D(-32, -24));
}

void UOtukenMenuWidget::BuildSettings()
{
	Fill(Panel(bInMatch ? Palette::Backdrop : FLinearColor(Palette::Night).CopyWithNewOpacity(0.88f), 0.f));
	BuildTopBar(true);
	UVerticalBox* Col = WidgetTree->ConstructWidget<UVerticalBox>();
	auto SliderRow = [&](const FString& Label, const FString& Id, float Min, float Max, float V, float Step, const FString& Shown)
	{
		UHorizontalBox* H = WidgetTree->ConstructWidget<UHorizontalBox>();
		AddH(H, Sized(Text(Label, 16, Palette::Bone, false), 230.f), 8.f);
		AddH(H, Sized(Slider(Id, Min, Max, V, Step), 260.f), 12.f);
		AddH(H, Text(Shown, 15, Palette::Gold), 0.f);
		AddV(Col, H, 8.f);
	};
	SliderRow(Tr(TEXT("sensitivity")), TEXT("sens"), FUserSettings::MinSensitivity, FUserSettings::MaxSensitivity, S().MouseSensitivity, 0.05f, FString::Printf(TEXT("%.2f"), S().MouseSensitivity));
	SliderRow(Tr(TEXT("fov")), TEXT("fov"), FUserSettings::MinFov, FUserSettings::MaxFov, S().Fov, 1.f, FString::Printf(TEXT("%.0f°"), S().Fov));
	SliderRow(Tr(TEXT("volume")), TEXT("vol"), 0.f, 1.f, S().Volume, 0.05f, FormatPercent(S().Volume));
	AddV(Col, OptionRow(Tr(TEXT("invert")), { { TEXT("inv:0"), IsTurkish() ? TEXT("Kapalı") : TEXT("Off") }, { TEXT("inv:1"), IsTurkish() ? TEXT("Açık") : TEXT("On") } }, S().bInvertY ? TEXT("inv:1") : TEXT("inv:0")), 8.f);
	AddV(Col, OptionRow(Tr(TEXT("view")), { { TEXT("view:0"), Tr(TEXT("first")) }, { TEXT("view:1"), Tr(TEXT("third")) } }, S().bThirdPerson ? TEXT("view:1") : TEXT("view:0")), 8.f);
	AddV(Col, OptionRow(Tr(TEXT("quality")), { { TEXT("q:0"), Tr(TEXT("q0")) }, { TEXT("q:1"), Tr(TEXT("q1")) }, { TEXT("q:2"), Tr(TEXT("q2")) }, { TEXT("q:3"), Tr(TEXT("q3")) } }, FString::Printf(TEXT("q:%d"), S().Quality)), 8.f);
	AddV(Col, OptionRow(Tr(TEXT("language")), { { TEXT("lang:tr"), TEXT("Türkçe") }, { TEXT("lang:en"), TEXT("English") } }, TEXT("lang:") + S().Language), 14.f);
	UHorizontalBox* Save = WidgetTree->ConstructWidget<UHorizontalBox>();
	AddH(Save, Sized(Button(Tr(TEXT("save")), TEXT("save"), true, false, 18), 160.f, 44.f), 14.f);
	AddH(Save, Text(Status, 14, Palette::Ash, false));
	AddV(Col, Save, 0.f);
	UBorder* Card = Panel(Palette::Felt, 22.f, Palette::Line);
	Card->SetContent(Col);
	Place(Card, FVector2D(0, 0), FVector2D(0, 0), FVector2D(24, 80));

	// Controls list (read-only; rebinding lives on the player controller)
	UVerticalBox* Keys = WidgetTree->ConstructWidget<UVerticalBox>();
	AddV(Keys, Text(Tr(TEXT("keys")), 12, Palette::Ash), 8.f);
	const TPair<const TCHAR*, const TCHAR*> Binds[] = {
		{ TEXT("k_move"), TEXT("W A S D") }, { TEXT("k_Fire"), TEXT("LeftMouseButton") }, { TEXT("k_Alt"), TEXT("RightMouseButton") },
		{ TEXT("k_Skill1"), TEXT("E") }, { TEXT("k_Skill2"), TEXT("LeftShift") }, { TEXT("k_Ult"), TEXT("Q") }, { TEXT("k_Jump"), TEXT("SpaceBar") },
		{ TEXT("k_Reload"), TEXT("R") }, { TEXT("k_Camera"), TEXT("V") }, { TEXT("k_Shoulder"), TEXT("B") }, { TEXT("k_Score"), TEXT("Tab") }, { TEXT("k_Pause"), TEXT("Escape") } };
	for (const auto& B : Binds)
	{
		UHorizontalBox* H = WidgetTree->ConstructWidget<UHorizontalBox>();
		AddH(H, Sized(Text(Tr(B.Key), 15, Palette::Bone, false), 220.f), 8.f);
		AddH(H, Text(KeyLabel(B.Value), 15, Palette::Gold));
		AddV(Keys, H, 4.f);
	}
	UBorder* KeyCard = Panel(Palette::Felt, 22.f, Palette::Line);
	KeyCard->SetContent(Sized(Keys, 340.f));
	Place(KeyCard, FVector2D(1, 0), FVector2D(1, 0), FVector2D(-24, 80));
}

void UOtukenMenuWidget::OnButton(const FString& Id)
{
	FString Arg;
	if (Id == TEXT("tab:home")) { ShowPage(EOtukenPage::Home); return; }
	if (Id == TEXT("tab:heroes")) { ShowPage(EOtukenPage::Heroes); return; }
	if (Id == TEXT("tab:play")) { ShowPage(EOtukenPage::Play); return; }
	if (Id == TEXT("tab:settings")) { Status.Empty(); ShowPage(EOtukenPage::Settings); return; }
	if (Id == TEXT("close")) { S().Save(); RemoveFromParent(); OnClosed.ExecuteIfBound(); return; }
	if (Id == TEXT("quit")) { S().Save(); UKismetSystemLibrary::QuitGame(this, GetOwningPlayer(), EQuitPreference::Quit, false); return; }
	if (Id == TEXT("start")) { StartBotMatch(this); return; }
	if (Id == TEXT("save"))
	{
		S().Clamp();
		Status = S().Save() ? Tr(TEXT("saved")) : FString(TEXT("!"));
		ApplyEngineSettings();
		ApplyPlayerSettings(GetOwningPlayer());
		ShowPage(Page);
		return;
	}
	if (Id == TEXT("lang")) S().Language = IsTurkish() ? TEXT("en") : TEXT("tr");
	else if (Id.Split(TEXT(":"), nullptr, &Arg))
	{
		if (Id.StartsWith(TEXT("hero:")) || Id.StartsWith(TEXT("phero:"))) { if (HeroCatalog::Get(Arg)) S().Hero = Arg; }
		else if (Id.StartsWith(TEXT("mode:"))) S().Mode = FCString::Atoi(*Arg);
		else if (Id.StartsWith(TEXT("diff:"))) S().Difficulty = FCString::Atoi(*Arg);
		else if (Id.StartsWith(TEXT("inv:"))) S().bInvertY = Arg == TEXT("1");
		else if (Id.StartsWith(TEXT("view:"))) S().bThirdPerson = Arg == TEXT("1");
		else if (Id.StartsWith(TEXT("q:"))) S().Quality = FCString::Atoi(*Arg);
		else if (Id.StartsWith(TEXT("lang:"))) S().Language = Arg;
	}
	S().Clamp();
	if (Id.StartsWith(TEXT("lang"))) ApplyEngineSettings();
	ShowPage(Page);
}

void UOtukenMenuWidget::OnSlider(const FString& Id, float V)
{
	if (Id == TEXT("sens")) S().MouseSensitivity = V;
	else if (Id == TEXT("fov")) S().Fov = V;
	else if (Id == TEXT("vol")) S().Volume = V;
	S().Clamp();
	// Rebuilding mid-drag would drop the slider capture; values show after the drag on the next rebuild.
}
