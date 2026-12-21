#include "OtukenPlayerController.h"
#include "OtukenCharacter.h"
#include "OtukenFeel.h"
#include "EnhancedInputComponent.h"
#include "EnhancedInputSubsystems.h"
#include "InputAction.h"
#include "InputMappingContext.h"
#include "InputModifiers.h"

using namespace Otuken;

AOtukenPlayerController::AOtukenPlayerController()
{
	bShowMouseCursor = false;
	bEnableTouchEvents = IsTouchPlatform();
	bEnableClickEvents = false;
}

UInputAction* AOtukenPlayerController::MakeAction(FName Name, bool bAxis2D)
{
	UInputAction* A = NewObject<UInputAction>(this, Name);
	A->ValueType = bAxis2D ? EInputActionValueType::Axis2D : EInputActionValueType::Boolean;
	Actions.Add(Name, A);
	return A;
}

void AOtukenPlayerController::SetupInputComponent()
{
	Super::SetupInputComponent();
	UInputAction* Move = MakeAction(TEXT("Move"), true);
	UInputAction* Look = MakeAction(TEXT("Look"), true);
	KeyboardMouse = NewObject<UInputMappingContext>(this, TEXT("IMC_KeyboardMouse"));

	// WASD to a 2D stick: W +Y (swizzle), S -Y (swizzle + negate), A -X (negate), D +X.
	auto Swizzle = [this]() { return NewObject<UInputModifierSwizzleAxis>(this); };
	auto Negate = [this]() { return NewObject<UInputModifierNegate>(this); };
	KeyboardMouse->MapKey(Move, EKeys::W).Modifiers.Add(Swizzle());
	{ FEnhancedActionKeyMapping& M = KeyboardMouse->MapKey(Move, EKeys::S); M.Modifiers.Add(Swizzle()); M.Modifiers.Add(Negate()); }
	KeyboardMouse->MapKey(Move, EKeys::A).Modifiers.Add(Negate());
	KeyboardMouse->MapKey(Move, EKeys::D);
	KeyboardMouse->MapKey(Look, EKeys::Mouse2D);

	// PC hero-shooter layout: LMB fire, RMB alt, Shift / E abilities, Q ult, Space jump, R reload, V camera, B shoulder.
	const TPair<FName, FKey> Buttons[] = {
		{ TEXT("Fire"), EKeys::LeftMouseButton }, { TEXT("Alt"), EKeys::RightMouseButton }, { TEXT("Skill1"), EKeys::E },
		{ TEXT("Skill2"), EKeys::LeftShift }, { TEXT("Ult"), EKeys::Q }, { TEXT("Jump"), EKeys::SpaceBar }, { TEXT("Reload"), EKeys::R },
		{ TEXT("Camera"), EKeys::V }, { TEXT("Shoulder"), EKeys::B } };
	for (const TPair<FName, FKey>& B : Buttons) KeyboardMouse->MapKey(MakeAction(B.Key, false), B.Value);

	UEnhancedInputComponent* EIC = Cast<UEnhancedInputComponent>(InputComponent);
	if (!EIC) return;
	EIC->BindAction(Move, ETriggerEvent::Triggered, this, &AOtukenPlayerController::OnMove);
	EIC->BindAction(Move, ETriggerEvent::Completed, this, &AOtukenPlayerController::OnMove);
	EIC->BindAction(Look, ETriggerEvent::Triggered, this, &AOtukenPlayerController::OnLook);
	const TPair<FName, ECommandButtons> Bits[] = {
		{ TEXT("Fire"), ECommandButtons::Fire }, { TEXT("Alt"), ECommandButtons::Alt }, { TEXT("Skill1"), ECommandButtons::Skill1 },
		{ TEXT("Skill2"), ECommandButtons::Skill2 }, { TEXT("Ult"), ECommandButtons::Ult }, { TEXT("Reload"), ECommandButtons::Reload } };
	for (const TPair<FName, ECommandButtons>& B : Bits)
	{
		const uint8 Bit = static_cast<uint8>(B.Value);
		EIC->BindActionValueLambda(Actions[B.Key], ETriggerEvent::Started, [this, Bit](const FInputActionValue&) { Button(Bit, true); });
		EIC->BindActionValueLambda(Actions[B.Key], ETriggerEvent::Completed, [this, Bit](const FInputActionValue&) { Button(Bit, false); });
	}
	EIC->BindActionValueLambda(Actions[TEXT("Jump")], ETriggerEvent::Started, [this](const FInputActionValue&) { if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->JumpPressed(); });
	EIC->BindActionValueLambda(Actions[TEXT("Jump")], ETriggerEvent::Completed, [this](const FInputActionValue&) { if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->JumpReleased(); });
	EIC->BindActionValueLambda(Actions[TEXT("Camera")], ETriggerEvent::Started, [this](const FInputActionValue&) { ToggleCamera(); });
	EIC->BindActionValueLambda(Actions[TEXT("Shoulder")], ETriggerEvent::Started, [this](const FInputActionValue&) { if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->SwapShoulder(); });
	if (GetLocalPlayer()) AddContext();
}

void AOtukenPlayerController::BeginPlay()
{
	Super::BeginPlay();
	if (!IsLocalController()) return;
	AddContext();
	if (!IsTouchPlatform())
	{
		// Keyboard and mouse: captured cursor, game-only input. No phone controls on PC.
		SetShowMouseCursor(false);
		SetInputMode(FInputModeGameOnly());
	}
	// Touch platforms: the on-screen layer (OtukenUI, SPEC 9.4) drives the same character entry points.
}

void AOtukenPlayerController::AddContext()
{
	if (UEnhancedInputLocalPlayerSubsystem* S = ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(GetLocalPlayer()))
		if (KeyboardMouse && !IsTouchPlatform()) S->AddMappingContext(KeyboardMouse, 0);
}

bool AOtukenPlayerController::RebindKey(FName Action, FKey NewKey)
{
	TObjectPtr<UInputAction>* A = Actions.Find(Action);
	if (!A || Action == TEXT("Move") || Action == TEXT("Look") || !NewKey.IsValid()) return false;
	KeyboardMouse->UnmapAllKeysFromAction(*A);
	KeyboardMouse->MapKey(*A, NewKey);
	if (UEnhancedInputLocalPlayerSubsystem* S = ULocalPlayer::GetSubsystem<UEnhancedInputLocalPlayerSubsystem>(GetLocalPlayer())) S->RequestRebuildControlMappings();
	return true;
}

void AOtukenPlayerController::ToggleCamera()
{
	if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->ToggleCamera(); // control rotation is kept: aim does not jump
}

void AOtukenPlayerController::ChangeHero(FName HeroKey)
{
	if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->ServerChangeHero(HeroKey);
}

void AOtukenPlayerController::OnMove(const FInputActionValue& V)
{
	if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->SetMoveInput(V.Get<FVector2D>().GetClampedToMaxSize(1.f));
}

void AOtukenPlayerController::OnLook(const FInputActionValue& V)
{
	// Raw counts x 0.0024 rad x sensitivity; same rate in first and third person.
	const FVector2D D = V.Get<FVector2D>();
	const float Rate = FMath::RadiansToDegrees(MoveModel::MouseRadPerCount * FMath::Clamp(MouseSensitivity, MoveModel::MinSensitivity, MoveModel::MaxSensitivity));
	const FRotator R = GetControlRotation();
	const float Limit = FMath::RadiansToDegrees(WorldConst::PitchLimit);
	const float Pitch = FMath::Clamp(FRotator::NormalizeAxis(R.Pitch) + D.Y * Rate * (bInvertY ? -1.f : 1.f), -Limit, Limit);
	SetControlRotation(FRotator(Pitch, R.Yaw + D.X * Rate, 0.f));
}

void AOtukenPlayerController::Button(uint8 Bit, bool bDown)
{
	if (AOtukenCharacter* C = GetPawn<AOtukenCharacter>()) C->SetButton(static_cast<ECommandButtons>(Bit), bDown);
}
