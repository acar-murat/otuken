// A hero: the body of one sim unit (host-authoritative), first/third person camera, viewmodel and local feel.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "OtukenSim.h"
#include "OtukenFeel.h"
#include "OtukenTypes.h"
#include "OtukenCharacter.generated.h"

class UCameraComponent;
class USpringArmComponent;
class UStaticMeshComponent;
class UOtukenMovementComponent;
class UNavigationInvokerComponent;

UCLASS()
class OTUKENGAMEPLAY_API AOtukenCharacter : public ACharacter, public Otuken::ISimBody
{
	GENERATED_BODY()

public:
	AOtukenCharacter(const FObjectInitializer& ObjectInitializer);

	UPROPERTY(VisibleAnywhere) TObjectPtr<USpringArmComponent> Arm;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UCameraComponent> Camera;
	UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> Viewmodel;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> HandR;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> HandL;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UStaticMeshComponent> Body;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UNavigationInvokerComponent> NavInvoker; // nav tiles built around heroes

	UPROPERTY(ReplicatedUsing = OnRep_Hero, BlueprintReadOnly) FName HeroKey = TEXT("alp");
	UPROPERTY(ReplicatedUsing = OnRep_Unit, BlueprintReadOnly) FOtukenUnitRep Unit;
	UPROPERTY(ReplicatedUsing = OnRep_Dash) FOtukenDashRep DashRep;

	/** Host: the sim unit index. */
	int32 SimIndex = -1;
	/** Host: the latest command from the owner. */
	FOtukenCommand Cmd;
	/** Host: a bot body, moved from Cmd (written by the bot brain) instead of local input. */
	bool bBotDriven = false;

	// local, cosmetic
	Otuken::FViewFeel Feel;
	Otuken::FCameraRig Rig;

	UOtukenMovementComponent* OtukenMovement() const;
	const Otuken::FHeroSpec* Spec() const { return Otuken::HeroCatalog::Get(HeroKey.ToString()); }

	// input from the player controller
	void SetMoveInput(const FVector2D& V) { MoveInput = V; }
	void SetButton(Otuken::ECommandButtons B, bool bDown);
	void JumpPressed();
	void JumpReleased();
	UFUNCTION(BlueprintCallable, Category = "Otuken") void ToggleCamera();
	UFUNCTION(BlueprintCallable, Category = "Otuken") void SwapShoulder();

	UFUNCTION(Server, Unreliable) void ServerCommand(const FOtukenCommand& In);
	UFUNCTION(Server, Reliable) void ServerChangeHero(FName Key);

	/** Host: copy the sim unit into the replicated state. */
	void PushState(const Otuken::FSimUnit& U);

	// ISimBody (metres, sim space)
	virtual FVector GetPos() const override;
	virtual FVector GetVel() const override;
	virtual bool IsGrounded() const override;
	virtual void Teleport(const FVector& P) override;
	virtual void SetVelocity(const FVector& V) override;
	virtual void AddVelocity(const FVector& V) override;
	virtual void SetMoveState(float Speed, bool bCanMove, bool bReverse, const FVector& Extra) override;
	virtual void SetDash(bool bOn, const FVector& Dir, float Speed, bool bSteer) override;
	virtual void SetGhost(bool bGhost, bool bInvisible) override;
	virtual void SetCarried(bool bCarried) override;

	virtual void Tick(float DeltaSeconds) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& Out) const override;
	virtual bool CanJumpInternal_Implementation() const override;
	virtual void OnJumped_Implementation() override;

protected:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;
	UFUNCTION() void OnRep_Hero();
	UFUNCTION() void OnRep_Unit();
	UFUNCTION() void OnRep_Dash();

private:
	FVector2D MoveInput = FVector2D::ZeroVector;
	uint8 Buttons = 0;
	bool bJumpHeld = false;
	float JumpBufferT = 0.f, LocalFireT = 0.f, PrevUlt = 0.f;
	bool bPrevDash = false, bCarriedNow = false, bGhostNow = false, bInvisibleNow = false;
	FDelegateHandle HitHandle;

	void ApplyMovementRules();
	void ApplyVisibility();
	void ApplyHeroLook();
	void TickLocal(float Dt);
	void BuildCommand(float Dt);
	void OnHit(const Otuken::FHitEvent& E);
};
