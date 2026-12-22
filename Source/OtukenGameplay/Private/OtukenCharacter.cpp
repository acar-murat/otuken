#include "OtukenCharacter.h"
#include "OtukenMovementComponent.h"
#include "OtukenMatchSubsystem.h"
#include "Camera/CameraComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/GameViewportClient.h"
#include "Engine/Engine.h"
#include "Net/UnrealNetwork.h"
#include "NavigationInvokerComponent.h"
#include "UObject/ConstructorHelpers.h"

using namespace Otuken;

namespace
{
	/** Godot's camera-space hand pose (m, deg) -> Unreal camera space (cm): X = -z, Y = x, Z = y (SPEC 4.5.7). */
	struct FHandPose { FVector P; FRotator R; bool bLeft; };
	FTransform GodotPose(float X, float Y, float Z, float RX, float RY, float RZ)
	{
		return FTransform(FRotator(RX, -RY, -RZ), FVector(-Z, X, Y) * 100.f, FVector(0.06f, 0.06f, 0.25f));
	}
	void PosesFor(const FString& Model, FTransform& R, FTransform& L, bool& bLeft)
	{
		bLeft = true;
		if (Model == TEXT("alp")) { R = GodotPose(0.24f, -0.23f, -0.42f, 28, 8, -70); L = GodotPose(-0.3f, -0.27f, -0.5f, 15, -10, 40); }
		else if (Model == TEXT("asena") || Model == TEXT("albasti")) { R = GodotPose(0.24f, -0.2f, -0.44f, 38, 4, -60); L = GodotPose(-0.24f, -0.2f, -0.44f, 38, -4, 60); }
		else if (Model == TEXT("mergen")) { R = GodotPose(0.2f, -0.22f, -0.32f, 30, 10, -85); L = GodotPose(-0.06f, -0.2f, -0.5f, 4, 0, 15); }
		else if (Model == TEXT("tepegoz")) { R = GodotPose(0.34f, -0.4f, -0.75f, 40, 10, -76); bLeft = false; }
		else if (Model == TEXT("sulmus")) { R = GodotPose(0.2f, -0.2f, -0.42f, 35, 0, 180); bLeft = false; }
		else { R = GodotPose(0.24f, -0.3f, -0.65f, 30, 0, -50); bLeft = false; } // umay, erlik staff
	}
	FVector ToCm(const FVector& M) { return M * Units::CmPerMetre; }
}

AOtukenCharacter::AOtukenCharacter(const FObjectInitializer& OI)
	: Super(OI.SetDefaultSubobjectClass<UOtukenMovementComponent>(ACharacter::CharacterMovementComponentName))
{
	PrimaryActorTick.bCanEverTick = true;
	SetNetUpdateFrequency(30.f);
	bUseControllerRotationYaw = true;
	bUseControllerRotationPitch = false;
	GetCapsuleComponent()->InitCapsuleSize(HeroCatalog::ArcherRadius * 100.f, MoveModel::CapsuleHalfHeightCm);
	JumpMaxCount = 1;
	JumpMaxHoldTime = 0.f;

	Arm = CreateDefaultSubobject<USpringArmComponent>(TEXT("Arm"));
	Arm->SetupAttachment(GetCapsuleComponent());
	Arm->SetRelativeLocation(FVector(0, 0, MoveModel::EyeAboveCentreCm));
	Arm->bUsePawnControlRotation = true;
	Arm->TargetArmLength = 0.f;
	Arm->bDoCollisionTest = false;
	Arm->ProbeSize = 12.f;
	Arm->bEnableCameraLag = false;
	Arm->bEnableCameraRotationLag = false;

	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
	Camera->SetupAttachment(Arm, USpringArmComponent::SocketName);
	Camera->bUsePawnControlRotation = false;
	Camera->SetFieldOfView(FViewFeel::HorizontalFov(FeelDefaults::FovBase, 16.f / 9.f));

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cyl(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));

	Viewmodel = CreateDefaultSubobject<USceneComponent>(TEXT("Viewmodel"));
	Viewmodel->SetupAttachment(Camera);
	for (TObjectPtr<UStaticMeshComponent>* H : { &HandR, &HandL })
	{
		*H = CreateDefaultSubobject<UStaticMeshComponent>(H == &HandR ? TEXT("HandR") : TEXT("HandL"));
		(*H)->SetupAttachment(Viewmodel);
		(*H)->SetStaticMesh(Cube.Object);
		(*H)->SetOnlyOwnerSee(true);
		(*H)->SetCastShadow(false);
		(*H)->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	}

	// Placeholder body until the hero meshes land (private content repo).
	NavInvoker = CreateDefaultSubobject<UNavigationInvokerComponent>(TEXT("NavInvoker"));
	NavInvoker->SetGenerationRadii(6000.f, 8000.f);
	Body = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Body"));
	Body->SetupAttachment(GetCapsuleComponent());
	Body->SetStaticMesh(Cyl.Object);
	Body->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Body->SetOwnerNoSee(true);
}

UOtukenMovementComponent* AOtukenCharacter::OtukenMovement() const { return Cast<UOtukenMovementComponent>(GetCharacterMovement()); }

void AOtukenCharacter::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AOtukenCharacter, HeroKey);
	DOREPLIFETIME(AOtukenCharacter, Unit);
	DOREPLIFETIME(AOtukenCharacter, DashRep);
}

void AOtukenCharacter::BeginPlay()
{
	Super::BeginPlay();
	ApplyHeroLook();
	HitHandle = FOtukenEvents::OnHit().AddUObject(this, &AOtukenCharacter::OnHit);
}

void AOtukenCharacter::EndPlay(const EEndPlayReason::Type Reason)
{
	FOtukenEvents::OnHit().Remove(HitHandle);
	if (HasAuthority() && SimIndex >= 0)
		if (UOtukenMatchSubsystem* M = GetWorld()->GetSubsystem<UOtukenMatchSubsystem>()) M->RemoveCharacter(SimIndex);
	Super::EndPlay(Reason);
}

// ---- replication -------------------------------------------------------------------------------------------------

void AOtukenCharacter::PushState(const FSimUnit& U)
{
	const FCombatant& C = U.C;
	FOtukenUnitRep R = Unit; // keeps the movement fields written by SetMoveState
	R.Index = C.Index; R.Team = C.Team; R.bAlive = C.bAlive;
	R.Health = C.Health; R.MaxHealth = C.MaxHealth; R.Armour = C.Armour; R.MaxArmour = C.MaxArmour;
	R.Shield = C.Shield; R.MaxShield = C.MaxShield; R.Overhealth = C.Overhealth; R.Ult = C.Ult;
	for (int32 I = 0; I < 4; ++I) R.Cooldowns[I] = FMath::Max(0.f, U.Cd[I]);
	R.Ammo = U.Ammo; R.MaxAmmo = U.MaxAmmo(); R.ReloadLeft = U.ReloadT;
	R.StatusBits = 0;
	for (int32 S = 1; S < static_cast<int32>(EStatus::Count); ++S) if (C.Status.Has(static_cast<EStatus>(S))) R.StatusBits |= 1 << S;
	R.Kills = C.Kills; R.Deaths = C.Deaths; R.Assists = C.Assists; R.RespawnLeft = FMath::Max(0.f, C.RespawnTimer);
	Unit = R;
	const FName Key(*C.HeroKey);
	if (Key != HeroKey) { HeroKey = Key; ApplyHeroLook(); }
	OnRep_Unit(); // host: visibility, and feel for a listen-server player
}

void AOtukenCharacter::OnRep_Hero() { ApplyHeroLook(); }

void AOtukenCharacter::OnRep_Unit()
{
	if (!HasAuthority()) ApplyMovementRules();
	ApplyVisibility();
	if (IsLocallyControlled() && PrevUlt >= CombatRules::UltMax && Unit.Ult < 1.f) Feel.OnFovKick(FeelDefaults::FovKickUlt);
	PrevUlt = Unit.Ult;
}

void AOtukenCharacter::OnRep_Dash()
{
	if (UOtukenMovementComponent* M = OtukenMovement())
	{
		M->bDash = DashRep.bOn; M->bDashSteer = DashRep.bSteer; M->DashDir = DashRep.Dir; M->DashSpeed = DashRep.Speed;
	}
	if (IsLocallyControlled() && DashRep.bOn && !bPrevDash) Feel.OnFovKick(FeelDefaults::FovKickDash);
	bPrevDash = DashRep.bOn;
}

void AOtukenCharacter::ApplyMovementRules()
{
	UOtukenMovementComponent* M = OtukenMovement();
	if (!M) return;
	M->RuleSpeed = Unit.MoveSpeed;
	M->bRuleCanMove = Unit.bCanMove;
	M->bRuleReverse = Unit.bAstray;
	M->RuleExtra = Unit.Extra;
	if (Unit.bCarried != bCarriedNow)
	{
		bCarriedNow = Unit.bCarried;
		if (bCarriedNow) M->DisableMovement(); else M->SetMovementMode(MOVE_Falling);
	}
}

void AOtukenCharacter::ApplyVisibility()
{
	const bool bGhost = !Unit.bAlive || Unit.Has(EStatus::Hidden) || Unit.Has(EStatus::Under) || Unit.Has(EStatus::Swallowed) || Unit.Has(EStatus::Riding);
	const bool bInvisible = bGhost; // riding and swallowed are invisible; hidden and under are sunk out of sight
	if (bGhost != bGhostNow)
	{
		bGhostNow = bGhost;
		GetCapsuleComponent()->SetCollisionResponseToChannel(ECC_Pawn, bGhost ? ECR_Ignore : ECR_Block);
	}
	if (bInvisible != bInvisibleNow) { bInvisibleNow = bInvisible; Body->SetHiddenInGame(bInvisible); }
}

void AOtukenCharacter::ApplyHeroLook()
{
	const FHeroSpec* H = Spec();
	if (!H) return;
	const float R = H->Stats.CapsuleRadius * 100.f;
	GetCapsuleComponent()->SetCapsuleRadius(R);
	Body->SetRelativeScale3D(FVector(R / 50.f, R / 50.f, MoveModel::CapsuleHalfHeightCm / 50.f));
	FTransform TR, TL; bool bLeft;
	PosesFor(H->Stats.ModelKey, TR, TL, bLeft);
	HandR->SetRelativeTransform(TR);
	HandL->SetRelativeTransform(TL);
	HandL->SetVisibility(bLeft);
	if (UOtukenMovementComponent* M = OtukenMovement()) if (HasAuthority() && SimIndex < 0) M->RuleSpeed = H->Stats.MoveSpeed;
}

// ---- ISimBody ----------------------------------------------------------------------------------------------------

FVector AOtukenCharacter::GetPos() const
{
	return (GetActorLocation() - FVector(0, 0, GetCapsuleComponent()->GetScaledCapsuleHalfHeight())) / Units::CmPerMetre;
}
FVector AOtukenCharacter::GetVel() const { return GetCharacterMovement()->Velocity / Units::CmPerMetre; }
bool AOtukenCharacter::IsGrounded() const { return GetCharacterMovement()->IsMovingOnGround(); }

void AOtukenCharacter::Teleport(const FVector& P)
{
	SetActorLocation(ToCm(P) + FVector(0, 0, GetCapsuleComponent()->GetScaledCapsuleHalfHeight()), false, nullptr, ETeleportType::TeleportPhysics);
}

void AOtukenCharacter::SetVelocity(const FVector& V)
{
	UCharacterMovementComponent* M = GetCharacterMovement();
	M->Velocity = ToCm(V);
	if (V.Z > 0.f && M->MovementMode != MOVE_None) M->SetMovementMode(MOVE_Falling);
}

void AOtukenCharacter::AddVelocity(const FVector& V)
{
	LaunchCharacter(ToCm(V), false, V.Z > 0.f);
}

void AOtukenCharacter::SetMoveState(float Speed, bool bCanMove, bool bReverse, const FVector& Extra)
{
	Unit.MoveSpeed = Speed; Unit.bCanMove = bCanMove; Unit.bAstray = bReverse; Unit.Extra = ToCm(Extra);
	ApplyMovementRules();
}

void AOtukenCharacter::SetDash(bool bOn, const FVector& Dir, float Speed, bool bSteer)
{
	DashRep.bOn = bOn; DashRep.bSteer = bSteer; DashRep.Dir = Dir; DashRep.Speed = Speed * Units::CmPerMetre;
	OnRep_Dash();
}

void AOtukenCharacter::SetGhost(bool bGhost, bool bInvisible) { ApplyVisibility(); }

void AOtukenCharacter::SetCarried(bool bCarried)
{
	Unit.bCarried = bCarried;
	ApplyMovementRules();
}

// ---- input and command ---------------------------------------------------------------------------------------------

void AOtukenCharacter::SetButton(ECommandButtons B, bool bDown)
{
	if (bDown) Buttons |= static_cast<uint8>(B); else Buttons &= ~static_cast<uint8>(B);
}

void AOtukenCharacter::JumpPressed()
{
	bJumpHeld = true;
	JumpBufferT = FeelDefaults::InputBuffer; // a press up to 0.12 s early still jumps (deliberate change from Godot)
	Jump();
}

void AOtukenCharacter::JumpReleased() { bJumpHeld = false; }

void AOtukenCharacter::OnJumped_Implementation()
{
	Super::OnJumped_Implementation();
	JumpBufferT = 0.f;
}

bool AOtukenCharacter::CanJumpInternal_Implementation() const
{
	if (Super::CanJumpInternal_Implementation()) return true;
	const UOtukenMovementComponent* M = OtukenMovement();
	return M && M->CanCoyoteJump(); // 0.1 s after leaving the floor (deliberate change from Godot)
}

void AOtukenCharacter::ToggleCamera() { Rig.Toggle(); }
void AOtukenCharacter::SwapShoulder() { Rig.SwapShoulder(); }

void AOtukenCharacter::ServerCommand_Implementation(const FOtukenCommand& In)
{
	Cmd = In;
	Cmd.MoveX = FMath::Clamp(Cmd.MoveX, -1.f, 1.f);
	Cmd.MoveY = FMath::Clamp(Cmd.MoveY, -1.f, 1.f);
	Cmd.Pitch = SimSpace::ClampPitch(Cmd.Pitch);
}

void AOtukenCharacter::ServerChangeHero_Implementation(FName Key)
{
	if (UOtukenMatchSubsystem* M = GetWorld()->GetSubsystem<UOtukenMatchSubsystem>()) M->ChangeHero(SimIndex, Key.ToString());
}

void AOtukenCharacter::BuildCommand(float Dt)
{
	const FRotator View = GetControlRotation();
	float Yaw = FMath::DegreesToRadians(View.Yaw);
	float Pitch = FMath::DegreesToRadians(FRotator::NormalizeAxis(View.Pitch));
	if (Rig.bThirdPerson && Unit.bAlive)
	{
		// Crosshair ray from the camera, skipping ourselves; the hero aims at its hit point (Godot _tps_aim).
		const FVector From = Camera->GetComponentLocation() + Camera->GetForwardVector() * (Arm->TargetArmLength + 50.f);
		const FVector To = From + Camera->GetForwardVector() * FCameraRig::AimRange * 100.f;
		FHitResult Hit;
		FCollisionQueryParams Q(SCENE_QUERY_STAT(OtukenAim), false, this);
		const FVector Target = GetWorld()->LineTraceSingleByChannel(Hit, From, To, ECC_Visibility, Q) ? Hit.ImpactPoint : To;
		FCameraRig::AimAt(ToCm(GetPos() + FVector(0, 0, WorldConst::EyeHeight)), Target, Yaw, Pitch);
	}
	FOtukenCommand C;
	C.MoveX = MoveInput.X; C.MoveY = MoveInput.Y; C.Yaw = Yaw; C.Pitch = Pitch; C.Buttons = Buttons;
	if (HasAuthority()) Cmd = C; else ServerCommand(C);

	// Movement through the CMC (predicted): stick relative to view yaw (x strafe right, y forward).
	const FRotator YawRot(0.f, View.Yaw, 0.f);
	AddMovementInput(YawRot.RotateVector(FVector::ForwardVector), MoveInput.Y);
	AddMovementInput(YawRot.RotateVector(FVector::RightVector), MoveInput.X);
}

void AOtukenCharacter::Tick(float Dt)
{
	Super::Tick(Dt);
	if (bBotDriven && HasAuthority())
	{
		// Bot: face the command yaw and push the stick relative to it (SPEC 4.1.3).
		const FRotator YawRot(0.f, FMath::RadiansToDegrees(Cmd.Yaw), 0.f);
		SetActorRotation(YawRot);
		AddMovementInput(YawRot.RotateVector(FVector::ForwardVector), Cmd.MoveY);
		AddMovementInput(YawRot.RotateVector(FVector::RightVector), Cmd.MoveX);
		return;
	}
	if (IsLocallyControlled()) TickLocal(Dt);
}

void AOtukenCharacter::TickLocal(float Dt)
{
	// jump buffer
	if (JumpBufferT > 0.f) { JumpBufferT -= Dt; if (!bPressedJump) Jump(); }
	BuildCommand(Dt);

	// Predicted own-shot feedback on the press frame (Godot: fire_t just reset).
	const FHeroSpec* H = Spec();
	LocalFireT -= Dt;
	const bool bCanFire = Unit.bAlive && !Unit.Has(EStatus::Stun) && !Unit.Has(EStatus::Astray) && !Unit.Has(EStatus::Hidden) && !Unit.Has(EStatus::Swallowed)
		&& !Unit.Has(EStatus::Pinned) && !Unit.Has(EStatus::Riding) && !Unit.Has(EStatus::Under) && Unit.ReloadLeft <= 0.f && (Unit.MaxAmmo == 0 || Unit.Ammo > 0);
	if (H && (Buttons & static_cast<uint8>(ECommandButtons::Fire)) && LocalFireT <= 0.f && bCanFire)
	{
		LocalFireT = H->Fire().Cooldown;
		Feel.OnShot(H->Fire().Shape == EAbilityShape::Melee);
		FOtukenEvents::OnLocalFire().Broadcast(HeroKey, H->Fire().Shape == EAbilityShape::Melee);
	}
	Feel.Tick(Dt, GetVelocity().Size2D() / 100.f);

	// camera rig: FPS at the eye, TPS on a spring arm over the shoulder; dead: rise over the body
	const bool bTps = Rig.bThirdPerson;
	Arm->bDoCollisionTest = bTps;
	Arm->TargetArmLength = bTps && Unit.bAlive ? Rig.ArmLengthCm() : 0.f;
	Arm->SocketOffset = bTps && Unit.bAlive ? Rig.SocketOffsetCm() : FVector::ZeroVector;
	const FVector EyeLoc(0, 0, MoveModel::EyeAboveCentreCm);
	const FVector Want = Unit.bAlive ? EyeLoc : EyeLoc + FVector(0, 0, 500.f - WorldConst::EyeHeight * 100.f);
	Arm->SetRelativeLocation(FMath::Lerp(Arm->GetRelativeLocation(), Want, Unit.bAlive ? 1.f : 1.f - FMath::Exp(-Dt * 2.f)));
	if (!Unit.bAlive && Controller) Controller->SetControlRotation(FRotator(FMath::RadiansToDegrees(-0.9f), GetControlRotation().Yaw, 0.f));
	Body->SetOwnerNoSee(!Rig.ShowsOwnBody());
	Viewmodel->SetVisibility(Rig.ShowsViewmodel(Unit.bAlive), true);
	if (H) HandL->SetVisibility(Rig.ShowsViewmodel(Unit.bAlive) && H->Stats.Kit != EKit::Healer && H->Stats.Key != TEXT("tepegoz") && H->Stats.Key != TEXT("sulmus"));

	// FOV (spec is vertical; Unreal wants horizontal) and trauma shake, in both views
	float Aspect = 16.f / 9.f;
	if (GEngine && GEngine->GameViewport) { FVector2D Size; GEngine->GameViewport->GetViewportSize(Size); if (Size.Y > 0) Aspect = Size.X / Size.Y; }
	Camera->SetFieldOfView(FViewFeel::HorizontalFov(Feel.VerticalFov(), Aspect));
	Camera->SetRelativeRotation(Feel.ShakeRotation());

	// viewmodel kick, bob and melee swing (Godot viewmodel.gd animate)
	const bool bMelee = H && H->Fire().Shape == EAbilityShape::Melee;
	Viewmodel->SetRelativeLocation(Feel.ViewmodelOffset(bMelee));
	Viewmodel->SetRelativeRotation(FRotator(Feel.ViewmodelPitchDeg(bMelee), 0.f, 0.f));
	if (H)
	{
		FTransform TR, TL; bool bLeft;
		PosesFor(H->Stats.ModelKey, TR, TL, bLeft);
		const float Ang = Feel.SwingAngle();
		if (Ang != 0.f)
		{
			const float S = FMath::Sin(PI * (1.f - Feel.Swing));
			TR.SetRotation(FQuat(FVector(-1.f, 0.4f, 0.f).GetSafeNormal(), Ang) * TR.GetRotation());
			TR.AddToTranslation(FVector(0.05f, -0.12f, 0.05f) * 100.f * S);
		}
		HandR->SetRelativeTransform(TR);
	}
}

void AOtukenCharacter::OnHit(const FHitEvent& E)
{
	if (!IsLocallyControlled() || Unit.Index < 0) return;
	if (E.TargetIndex == Unit.Index && E.Kind != EHitKind::OverTime) Feel.AddTrauma(FeelDefaults::TraumaDamageTaken + (E.bUlt ? FeelDefaults::TraumaExplosionNear : 0.f));
	else if (E.bUlt && E.SourceIndex != Unit.Index && FVector::Dist(FVector(E.X, E.Y, E.Z), GetPos()) < FeelDefaults::TraumaSlamRange)
		Feel.AddTrauma(FeelDefaults::TraumaExplosionNear);
}
