#include "OtukenMovementComponent.h"
#include "OtukenFeel.h"
#include "GameFramework/Character.h"

using namespace Otuken;

UOtukenMovementComponent::UOtukenMovementComponent()
{
	GravityScale = Units::GravityScale;          // 24 m/s^2
	JumpZVelocity = MoveModel::JumpZVelocityCm;  // 750 cm/s
	AirControl = 1.f;                            // air control equals ground control (SPEC 4.1.2)
	AirControlBoostMultiplier = 1.f;
	MaxAcceleration = 10000.f;                   // input scale only; the ease below sets the response
	BrakingDecelerationWalking = 0.f;
	GroundFriction = 0.f;
	MaxWalkSpeed = HeroCatalog::ArcherSpeed * Units::CmPerMetre;
	SetWalkableFloorAngle(WorldConst::FloorMaxAngleDeg);
	MaxStepHeight = 35.f;
	bOrientRotationToMovement = false;
	NavAgentProps.bCanCrouch = false;
	bCanWalkOffLedges = true;
}

float UOtukenMovementComponent::GetMaxSpeed() const
{
	return RuleSpeed * Units::CmPerMetre;
}

FVector UOtukenMovementComponent::ConsumeInputVector()
{
	FVector V = Super::ConsumeInputVector();
	if (!bRuleCanMove) return FVector::ZeroVector;
	return bRuleReverse ? -V : V; // Astray: the stick is turned around
}

void UOtukenMovementComponent::CalcVelocity(float DeltaTime, float Friction, bool bFluid, float BrakingDeceleration)
{
	if (!HasValidData() || HasAnimRootMotion() || DeltaTime < MIN_TICK_TIME) return;
	if (bDash)
	{
		// The dash velocity replaces normal movement; steerable dashes follow the stick (SPEC 4.3).
		if (bDashSteer && Acceleration.Size2D() > 0.1f * GetMaxAcceleration()) DashDir = Acceleration.GetSafeNormal2D();
		Velocity.X = DashDir.X * DashSpeed;
		Velocity.Y = DashDir.Y * DashSpeed;
		return;
	}
	const float Scale = 1.f / FMath::Max(GetMaxAcceleration(), 1.f);
	const FVector2D Wish = FVector2D(Acceleration.X, Acceleration.Y) * Scale; // |Wish| <= 1
	const FVector2D Target = Wish * GetMaxSpeed() + FVector2D(RuleExtra.X, RuleExtra.Y);
	const FVector2D V = MoveModel::EaseVelocity(FVector2D(Velocity.X, Velocity.Y), Target, DeltaTime);
	Velocity.X = V.X;
	Velocity.Y = V.Y;
}

bool UOtukenMovementComponent::CanAttemptJump() const
{
	return bRuleCanMove && !bDash && Super::CanAttemptJump();
}

bool UOtukenMovementComponent::CanCoyoteJump() const
{
	return IsFalling() && !bJumpedSinceGround && TimeSinceGround <= FeelDefaults::CoyoteTime && Velocity.Z <= 0.f && bRuleCanMove && !bDash;
}

bool UOtukenMovementComponent::DoJump(bool bReplayingMoves, float DeltaTime)
{
	const bool bDid = Super::DoJump(bReplayingMoves, DeltaTime);
	if (bDid) bJumpedSinceGround = true;
	return bDid;
}

void UOtukenMovementComponent::OnMovementUpdated(float DeltaSeconds, const FVector& OldLocation, const FVector& OldVelocity)
{
	Super::OnMovementUpdated(DeltaSeconds, OldLocation, OldVelocity);
	if (IsMovingOnGround()) { TimeSinceGround = 0.f; bJumpedSinceGround = false; }
	else TimeSinceGround += DeltaSeconds;
}
