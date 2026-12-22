// Character movement tuned to Godot (docs/SPEC.md 4.1, 18.2.4): gravity scale 2.449, jump 750 cm/s, the
// min(1, dt x 12) velocity ease on the ground and in the air, dash velocity override, coyote time.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "OtukenMoveGuard.h"
#include "OtukenMovementComponent.generated.h"

UCLASS()
class OTUKENGAMEPLAY_API UOtukenMovementComponent : public UCharacterMovementComponent
{
	GENERATED_BODY()

public:
	UOtukenMovementComponent();

	// Rules from the sim (host) or replication (owning client).
	float RuleSpeed = 3.f;           // m/s
	bool bRuleCanMove = true;
	bool bRuleReverse = false;
	FVector RuleExtra = FVector::ZeroVector; // cm/s (tether pull)

	bool bDash = false, bDashSteer = false;
	FVector DashDir = FVector::ForwardVector;
	float DashSpeed = 0.f; // cm/s

	/** Time since last on the floor and whether a jump happened since, for coyote time (deliberate change from Godot). */
	float TimeSinceGround = 0.f;
	bool bJumpedSinceGround = false;
	bool CanCoyoteJump() const;

	virtual float GetMaxSpeed() const override;
	virtual void CalcVelocity(float DeltaTime, float Friction, bool bFluid, float BrakingDeceleration) override;
	virtual FVector ConsumeInputVector() override;
	virtual bool CanAttemptJump() const override;
	virtual bool DoJump(bool bReplayingMoves, float DeltaTime) override;

	/** Escape hop timer (SPEC 4.2.5) and whether we touched a wall this update. */
	Otuken::MoveGuard::FHop Hop;
	bool bTouchedWall = false;

protected:
	virtual void HandleImpact(const FHitResult& Hit, float TimeSlice, const FVector& MoveDelta) override;
	/** Field clamp, anti-sink and escape hop after each move (players and bots alike). */
	void ApplyGuards(float DeltaSeconds, const FVector& OldLocation);
	virtual void OnMovementUpdated(float DeltaSeconds, const FVector& OldLocation, const FVector& OldVelocity) override;
};
