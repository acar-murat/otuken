#include "OtukenHUD.h"
#include "OtukenHUDWidget.h"
#include "OtukenMenuWidget.h"
#include "OtukenPlayerController.h"
#include "InputCoreTypes.h"

AOtukenHUD::AOtukenHUD()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.bTickEvenWhenPaused = true;
}

void AOtukenHUD::BeginPlay()
{
	Super::BeginPlay();
	APlayerController* PC = GetOwningPlayerController();
	if (!PC || !PC->IsLocalController()) return;
	UOtukenMenuWidget::ApplyEngineSettings();
	Widget = AOtukenPlayerController::IsTouchPlatform()
		? Cast<UOtukenScreen>(CreateWidget<UOtukenTouchHUDWidget>(PC, UOtukenTouchHUDWidget::StaticClass()))
		: Cast<UOtukenScreen>(CreateWidget<UOtukenHUDWidget>(PC, UOtukenHUDWidget::StaticClass()));
	if (Widget) Widget->AddToViewport(0);
	PC->SetShowMouseCursor(false);
	PC->SetInputMode(FInputModeGameOnly());
}

void AOtukenHUD::Tick(float Dt)
{
	Super::Tick(Dt);
	APlayerController* PC = GetOwningPlayerController();
	UOtukenHUDWidget* W = Cast<UOtukenHUDWidget>(Widget);
	if (!PC || !W) return;
	if (PC->WasInputKeyJustPressed(EKeys::Escape) || PC->WasInputKeyJustPressed(EKeys::P)) W->TogglePause();
	W->SetScoreboard(PC->IsInputKeyDown(EKeys::Tab));
}

void AOtukenMenuPlayerController::BeginPlay()
{
	Super::BeginPlay();
	if (!IsLocalController()) return;
	UOtukenMenuWidget::ApplyEngineSettings();
	UOtukenMenuWidget* M = CreateWidget<UOtukenMenuWidget>(this, UOtukenMenuWidget::StaticClass());
	M->AddToViewport(0);
	SetShowMouseCursor(true);
	SetInputMode(FInputModeUIOnly());
}
