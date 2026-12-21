// PC-first controls (docs/SPEC.md 9.3): Enhanced Input actions and the keyboard/mouse context are built in code at
// runtime (no .uasset). Raw mouse look at Godot's 0.0024 rad/count x sensitivity. Touch only on Android/iOS.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerController.h"
#include "OtukenPlayerController.generated.h"

class UInputAction;
class UInputMappingContext;
struct FInputActionValue;

UCLASS(Config = Game)
class OTUKENGAMEPLAY_API AOtukenPlayerController : public APlayerController
{
	GENERATED_BODY()

public:
	AOtukenPlayerController();

	/** 0.4 .. 2.0 (SPEC 4.4.2). */
	UPROPERTY(Config, BlueprintReadWrite, Category = "Otuken") float MouseSensitivity = 1.f;
	UPROPERTY(Config, BlueprintReadWrite, Category = "Otuken") bool bInvertY = false;

	UPROPERTY(Transient) TObjectPtr<UInputMappingContext> KeyboardMouse;
	UPROPERTY(Transient) TMap<FName, TObjectPtr<UInputAction>> Actions;

	/** Rebind an action (Move uses WASD and is not rebindable here). Names: Fire, Alt, Skill1, Skill2, Ult, Jump, Reload, Camera, Shoulder. */
	UFUNCTION(BlueprintCallable, Category = "Otuken") bool RebindKey(FName Action, FKey NewKey);
	/** Mobile setting/button and PC key: first <-> third person. */
	UFUNCTION(BlueprintCallable, Category = "Otuken") void ToggleCamera();
	UFUNCTION(BlueprintCallable, Category = "Otuken") void ChangeHero(FName HeroKey);

	static bool IsTouchPlatform() { return PLATFORM_ANDROID || PLATFORM_IOS; }

protected:
	virtual void BeginPlay() override;
	virtual void SetupInputComponent() override;

private:
	UInputAction* MakeAction(FName Name, bool bAxis2D);
	void OnMove(const FInputActionValue& V);
	void OnLook(const FInputActionValue& V);
	void Button(uint8 Bit, bool bDown);
	void AddContext();
};
