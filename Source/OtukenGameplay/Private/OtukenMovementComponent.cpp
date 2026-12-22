#include "OtukenMovementComponent.h"
#include "OtukenFeel.h"
#include "GameFramework/Character.h"
#include "Components/CapsuleComponent.h"
#include "HeightField.h"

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
	ApplyGuards(DeltaSeconds, OldLocation);
	if (IsMovingOnGround()) { TimeSinceGround = 0.f; bJumpedSinceGround = false; }
	else TimeSinceGround += DeltaSeconds;
}

void UOtukenMovementComponent::HandleImpact(const FHitResult& Hit, float TimeSlice, const FVector& MoveDelta)
{
	Super::HandleImpact(Hit, TimeSlice, MoveDelta);
	if (FMath::Abs(Hit.ImpactNormal.Z) < 0.3f) bTouchedWall = true;
}

void UOtukenMovementComponent::ApplyGuards(float DeltaSeconds, const FVector& OldLocation)
{
	const bool bWall = bTouchedWall;
	bTouchedWall = false;
	if (!UpdatedComponent || !CharacterOwner || DeltaSeconds <= 0.f || MovementMode == MOVE_None) return;
	const float Half = CharacterOwner->GetCapsuleComponent()->GetScaledCapsuleHalfHeight();
	const float R = CharacterOwner->GetCapsuleComponent()->GetScaledCapsuleRadius() / Units::CmPerMetre;
	FVector Loc = UpdatedComponent->GetComponentLocation();
	bool bMoved = false;

	// Field clamp (SPEC 4.2.3).
	const FVector2D In(Loc.X / Units::CmPerMetre, Loc.Y / Units::CmPerMetre);
	const FVector2D Clamped = MoveGuard::ClampToField(In, R);
	if (!Clamped.Equals(In, 1e-4f))
	{
		Loc.X = Clamped.X * Units::CmPerMetre; Loc.Y = Clamped.Y * Units::CmPerMetre;
		bMoved = true;
	}

	if (const FHeightField* F = FHeightField::Active)
	{
		// Sim X = rule z, sim Y = rule x.
		const float RuleX = Loc.Y / Units::CmPerMetre, RuleZ = Loc.X / Units::CmPerMetre;
		const float Feet = (Loc.Z - Half) / Units::CmPerMetre;
		float NewFeet;
		if (MoveGuard::AntiSink(Feet, F->Height(RuleX, RuleZ), NewFeet)) // SPEC 4.2.4
		{
			Loc.Z = NewFeet * Units::CmPerMetre + Half;
			Velocity.Z = FMath::Max(Velocity.Z, 0.f);
			bMoved = true;
		}
		// Escape hop (SPEC 4.2.5): pushing, barely moving, low in a crater, for 0.6 s.
		const FVector2D Want = FVector2D(Acceleration.X, Acceleration.Y) / FMath::Max(GetMaxAcceleration(), 1.f) * GetMaxSpeed() / Units::CmPerMetre;
		const float Got = FVector2D(Loc.X - OldLocation.X, Loc.Y - OldLocation.Y).Size() / Units::CmPerMetre / DeltaSeconds;
		if (!bDash && Hop.Step(Want.Size(), Got, Feet, F->BaseHeight(RuleX, RuleZ), IsMovingOnGround() || bWall, DeltaSeconds))
		{
			Velocity = FVector(Want.X * Units::CmPerMetre, Want.Y * Units::CmPerMetre, MoveGuard::HopUp * Units::CmPerMetre);
			SetMovementMode(MOVE_Falling);
		}
	}
	if (bMoved) UpdatedComponent->SetWorldLocation(Loc, false, nullptr, ETeleportType::TeleportPhysics);
}
