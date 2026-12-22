// Replicated mode state and the cosmetic event fan-out (hit, shot) to every machine.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameStateBase.h"
#include "OtukenTypes.h"
#include "OtukenGameState.generated.h"

UCLASS()
class OTUKENGAMEPLAY_API AOtukenGameState : public AGameStateBase
{
	GENERATED_BODY()

public:
	AOtukenGameState();

	UPROPERTY(Replicated, BlueprintReadOnly, Category = "Otuken") FOtukenModeRep Mode;

	/** Host-confirmed hit: raises FOtukenEvents::OnHit everywhere (marker, tick, flash, numbers). */
	UFUNCTION(NetMulticast, Unreliable) void MulticastHit(const FOtukenHitRep& Hit);
	UFUNCTION(NetMulticast, Unreliable) void MulticastShot(const FOtukenShotRep& Shot);
	/** Cosmetic event (ability cast, zone, kill, impact, crater...): raises FOtukenEvents::OnFx everywhere. */
	UFUNCTION(NetMulticast, Unreliable) void MulticastFx(const FOtukenFxRep& Fx);

	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& Out) const override;
};
