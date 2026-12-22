// Match HUD actor: makes the PC or touch HUD widget, handles Esc (pause) and Tab (scoreboard).
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "GameFramework/PlayerController.h"
#include "OtukenHUD.generated.h"

class UOtukenScreen;

UCLASS()
class OTUKENUI_API AOtukenHUD : public AHUD
{
	GENERATED_BODY()
public:
	AOtukenHUD();
	virtual void BeginPlay() override;
	virtual void Tick(float Dt) override;
private:
	UPROPERTY(Transient) TObjectPtr<UOtukenScreen> Widget;
};

/** Front end: no pawn; shows the menu with the mouse free. */
UCLASS()
class OTUKENUI_API AOtukenMenuPlayerController : public APlayerController
{
	GENERATED_BODY()
protected:
	virtual void BeginPlay() override;
};
