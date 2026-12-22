#include "OtukenVfxSubsystem.h"
#include "OtukenVfx.h"
#include "OtukenCharacter.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Camera/PlayerCameraManager.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/PlayerController.h"
#include "Materials/MaterialInstanceDynamic.h"

using namespace Otuken;
namespace P = Otuken::FxPalette;

static TAutoConsoleVariable<int32> CVarFxDemo(TEXT("otuken.fx.demo"), 0,
	TEXT("1: show every effect group in turn in front of the camera, every 3 s; 2: all groups at once every 2.5 s (developer check)."), ECVF_Cheat);

namespace
{
	constexpr int32 MaxParts = 1600;
	constexpr float M = 100.f; // cm per metre
	constexpr float AdditiveGain = 6.f;
	constexpr float SolidGain = 2.f;

	FLinearColor HeroColour(const AOtukenCharacter* C)
	{
		const FHeroSpec* H = C ? C->Spec() : nullptr;
		return H ? FLinearColor(FColor::FromHex(H->Stats.ColorHex)) : FLinearColor::White;
	}

	/** Look of a projectile kind (SPEC 15.3.4): colour, size, physical throw or magic orb. */
	void ShotLook(EProjectileKind K, const FLinearColor& Hero, FLinearColor& OutCol, float& OutSize, bool& bPhysical)
	{
		bPhysical = false; OutCol = Hero; OutSize = 0.5f;
		switch (K)
		{
		case EProjectileKind::Arrow: bPhysical = true; OutCol = FLinearColor(0.45f, 0.3f, 0.16f); OutSize = 0.8f; break;
		case EProjectileKind::Tengri: bPhysical = true; OutCol = P::Tengri; OutSize = 1.76f; break;
		case EProjectileKind::Axe: bPhysical = true; OutCol = FLinearColor(0.55f, 0.56f, 0.6f); OutSize = 0.5f; break;
		case EProjectileKind::Stone: bPhysical = true; OutCol = FLinearColor(0.45f, 0.45f, 0.43f); OutSize = 0.2f; break;
		case EProjectileKind::Snare: bPhysical = true; OutCol = FLinearColor(0.4f, 0.28f, 0.15f); OutSize = 0.4f; break;
		case EProjectileKind::Light: OutCol = P::Life; OutSize = 0.45f; break;
		case EProjectileKind::Curse: OutCol = P::Curse; OutSize = 0.55f; break;
		case EProjectileKind::Tamu: OutCol = P::Tamu; OutSize = 0.6f; break;
		case EProjectileKind::Astray: OutCol = P::Curse; OutSize = 0.6f; break;
		case EProjectileKind::Ember: OutCol = P::Ember; OutSize = 0.75f; break;
		case EProjectileKind::SkyBolt: OutCol = P::Sky; OutSize = 0.5f; break;
		case EProjectileKind::VenomDart: OutCol = P::Venom; OutSize = 0.3f; break;
		case EProjectileKind::VenomSpit: OutCol = P::Venom; OutSize = 0.45f; break;
		case EProjectileKind::SpiritBolt: OutCol = P::Spirit; OutSize = 0.5f; break;
		default: break;
		}
	}

	/** Aura colour for a status the HUD does not already show (SPEC 15.4 auras). Alpha 0 = no aura. */
	FLinearColor StatusAura(EStatus S)
	{
		switch (S)
		{
		case EStatus::Lament: case EStatus::Lament2: return P::Lament;
		case EStatus::Ring: return P::Gold;
		case EStatus::Nightmare: return P::Night;
		case EStatus::Astray: return P::Curse;
		case EStatus::Mark: return P::Tengri;
		case EStatus::Burn: return P::Tamu;
		case EStatus::Tether: return P::Life;
		default: return FLinearColor::Transparent;
		}
	}

	/** Ultimate shockwave radius per hero (SPEC 15.4). */
	float UltRadius(const FString& Hero)
	{
		if (Hero == TEXT("alp")) return 12.f;
		if (Hero == TEXT("albasti")) return 16.f;
		if (Hero == TEXT("bozkurt")) return 14.f;
		if (Hero == TEXT("ulgen")) return 9.f;
		if (Hero == TEXT("kam")) return 10.f;
		if (Hero == TEXT("tepegoz")) return 4.81f;
		return 6.f;
	}
}

// ---- lifecycle ------------------------------------------------------------------------------------------------------

bool UOtukenVfxSubsystem::ShouldCreateSubsystem(UObject* Outer) const
{
	const UWorld* W = Cast<UWorld>(Outer);
	return W && (W->WorldType == EWorldType::Game || W->WorldType == EWorldType::PIE) && !IsRunningDedicatedServer();
}

void UOtukenVfxSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);
	Parts.Reserve(MaxParts);
	HitHandle = FOtukenEvents::OnHit().AddUObject(this, &UOtukenVfxSubsystem::OnHit);
	ShotHandle = FOtukenEvents::OnShot().AddUObject(this, &UOtukenVfxSubsystem::OnShot);
	FxHandle = FOtukenEvents::OnFx().AddUObject(this, &UOtukenVfxSubsystem::OnFx);
}

void UOtukenVfxSubsystem::Deinitialize()
{
	FOtukenEvents::OnHit().Remove(HitHandle);
	FOtukenEvents::OnShot().Remove(ShotHandle);
	FOtukenEvents::OnFx().Remove(FxHandle);
	Super::Deinitialize();
}

void UOtukenVfxSubsystem::OnWorldBeginPlay(UWorld& InWorld)
{
	Super::OnWorldBeginPlay(InWorld);
	MakeHost(InWorld);
}

TStatId UOtukenVfxSubsystem::GetStatId() const { RETURN_QUICK_DECLARE_CYCLE_STAT(UOtukenVfxSubsystem, STATGROUP_Tickables); }

void UOtukenVfxSubsystem::MakeHost(UWorld& W)
{
	FActorSpawnParameters SP;
	SP.ObjectFlags = RF_Transient;
	Host = W.SpawnActor<AActor>(AActor::StaticClass(), FTransform::Identity, SP);
	if (!Host) return;
	USceneComponent* Root = NewObject<USceneComponent>(Host, TEXT("FxRoot"));
	Host->SetRootComponent(Root);
	Root->RegisterComponent();

	auto Load = [](const TCHAR* Path) { return LoadObject<UObject>(nullptr, Path, nullptr, LOAD_NoWarn | LOAD_Quiet); };
	UStaticMesh* Plane = Cast<UStaticMesh>(Load(TEXT("/Engine/BasicShapes/Plane.Plane")));
	UStaticMesh* Sphere = Cast<UStaticMesh>(Load(TEXT("/Engine/BasicShapes/Sphere.Sphere")));
	UStaticMesh* Cube = Cast<UStaticMesh>(Load(TEXT("/Engine/BasicShapes/Cube.Cube")));
	UStaticMesh* Cyl = Cast<UStaticMesh>(Load(TEXT("/Engine/BasicShapes/Cylinder.Cylinder")));
	UMaterialInterface* Soft = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/MI_FxSoft.MI_FxSoft")));
	UMaterialInterface* RingMat = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/MI_FxRing.MI_FxRing")));
	UMaterialInterface* SmokeMat = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/M_FxSmoke.M_FxSmoke")));
	UMaterialInterface* Solid = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/M_FxSolid.M_FxSolid")));
	UMaterialInterface* DomeMat = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/M_FxDome.M_FxDome")));
	FlashMaterial = Cast<UMaterialInterface>(Load(TEXT("/Game/Otuken/Fx/M_FxFlash.M_FxFlash")));
	if (!Soft || !RingMat || !SmokeMat || !Solid || !DomeMat)
		UE_LOG(LogOtukenVfx, Warning, TEXT("Effect materials missing under /Game/Otuken/Fx (run tools/import_audio_fx.py)"));

	struct FDef { UStaticMesh* Mesh; UMaterialInterface* Mat; const TCHAR* Name; };
	const FDef Defs[] = {
		{ Plane, Soft, TEXT("FxSprite") }, { Plane, RingMat, TEXT("FxRing") }, { Plane, SmokeMat, TEXT("FxSmoke") },
		{ Sphere, Solid, TEXT("FxSphere") }, { Cube, Solid, TEXT("FxCube") }, { Cyl, Soft, TEXT("FxBeam") }, { Sphere, DomeMat, TEXT("FxDome") },
	};
	for (const FDef& D : Defs)
	{
		UInstancedStaticMeshComponent* C = NewObject<UInstancedStaticMeshComponent>(Host, D.Name);
		C->SetStaticMesh(D.Mesh);
		if (D.Mat) C->SetMaterial(0, D.Mat);
		C->NumCustomDataFloats = 4;
		C->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		C->SetCastShadow(false);             // SPEC 15.5.3
		C->SetGenerateOverlapEvents(false);
		C->bReceivesDecals = false;
		C->SetMobility(EComponentMobility::Movable);
		C->SetupAttachment(Root);
		C->RegisterComponent();
		Pools.Add(C);
	}
}

// ---- primitives -----------------------------------------------------------------------------------------------------

UOtukenVfxSubsystem::FPart& UOtukenVfxSubsystem::Add(EPool Pool, const FVector& Pos, const FLinearColor& C, float Size, float Life)
{
	if (Parts.Num() >= MaxParts) Parts.RemoveAtSwap(0, EAllowShrinking::No); // oldest goes first when the cap is hit
	FPart& Pt = Parts.AddDefaulted_GetRef();
	Pt.Pool = Pool; Pt.Pos = Pos; Pt.Col = C; Pt.Size0 = Pt.Size1 = Size; Pt.Life = FMath::Max(0.02f, Life);
	return Pt;
}

void UOtukenVfxSubsystem::Glow(const FVector& Pos, const FLinearColor& C, float Size, float Life)
{
	FPart& Pt = Add(EPool::Sprite, Pos, C, P::GlowSize(Size) * 1.3f, Life);
	Pt.Alpha = 0.3f / 0.75f; // the glow cap: alpha x 0.3 after the ramp's x 0.75 (SPEC 15.5.1)
	Pt.Hot = 0.4f;           // keep the hue; a full white-hot start washes out under the additive gain
	Pt.Size1 = Pt.Size0 * 1.2f;
}

void UOtukenVfxSubsystem::Sparks(const FVector& Pos, const FLinearColor& C, int32 N, float Speed, const FVector& Dir, float SpreadDeg, float Life, float Size)
{
	const FVector D = Dir.GetSafeNormal(UE_SMALL_NUMBER, FVector::UpVector);
	for (int32 I = 0; I < N; ++I)
	{
		FPart& Pt = Add(EPool::Sprite, Pos, C, Size * 2.f, Life * Rng.FRandRange(0.6f, 1.f));
		Pt.Vel = Rng.VRandCone(D, FMath::DegreesToRadians(SpreadDeg)) * Speed * Rng.FRandRange(0.5f, 1.f) * M;
		Pt.Gravity = -9.8f * M;
		Pt.Size1 = Size * 0.6f;
		Pt.Alpha = 0.75f;
	}
}

void UOtukenVfxSubsystem::Smoke(const FVector& Pos, const FLinearColor& C, float Radius, int32 N, float Life)
{
	for (int32 I = 0; I < N; ++I)
	{
		FPart& Pt = Add(EPool::Smoke, Pos + Rng.VRand() * Radius * 0.5f * M, C, Radius * 0.9f, Life * Rng.FRandRange(0.7f, 1.f));
		Pt.Vel = (Rng.VRand() * 0.6f + FVector(0, 0, 0.5f)) * Radius * M;
		Pt.Gravity = 0.3f * M;
		Pt.Damping = 2.f;
		Pt.Size1 = Radius * 1.8f;
		Pt.Alpha = 0.42f;
		Pt.bRamp = false;
	}
}

void UOtukenVfxSubsystem::Ring(const FVector& Pos, const FLinearColor& C, float R0, float R1, float Life)
{
	FPart& Pt = Add(EPool::Ring, Pos + FVector(0, 0, 12.f), C, R0 * 2.f, Life); // ground + 0.12 m
	Pt.Size1 = R1 * 2.f;
	Pt.bEaseExpo = true;
	Pt.bSquareFade = true;
}

void UOtukenVfxSubsystem::Beam(const FVector& A, const FVector& B, const FLinearColor& C, float Width, float Life)
{
	FPart& Pt = Add(EPool::Beam, A, C, Width, Life);
	Pt.End = B;
	Pt.bSquareFade = true;
	Pt.Alpha = 0.8f;
}

void UOtukenVfxSubsystem::Pillar(const FVector& Feet, const FLinearColor& C, float Height, float Radius)
{
	Beam(Feet, Feet + FVector(0, 0, Height * M), C, Radius * 2.f, 0.9f);
	for (int32 I = 0; I < 24; ++I)
	{
		const float A = Rng.FRandRange(0.f, UE_TWO_PI);
		FPart& Pt = Add(EPool::Sprite, Feet + FVector(FMath::Cos(A), FMath::Sin(A), 0.f) * Radius * M, C, 0.14f, Rng.FRandRange(0.6f, 1.2f));
		Pt.Vel = FVector(0, 0, Height / 1.2f * M * Rng.FRandRange(0.5f, 1.f));
		Pt.Alpha = 0.8f;
	}
}

void UOtukenVfxSubsystem::Dome(const FVector& Pos, const FLinearColor& C, float Radius, float Life)
{
	FPart& Pt = Add(EPool::Dome, Pos, C, Radius * 2.f, Life);
	Pt.Size0 = Radius * 1.6f; // ease-out pop-in to full size
	Pt.Size1 = Radius * 2.f;
	Pt.bEaseExpo = true;
	Pt.Alpha = 0.55f;
	Pt.bRamp = false;
	Shockwave(Pos, C, Radius);
}

void UOtukenVfxSubsystem::FireZone(const FVector& Pos, const FLinearColor& C, float Radius, float Life)
{
	FEmitter& E = Emitters.AddDefaulted_GetRef();
	E.Pos = Pos; E.Col = C; E.Radius = Radius; E.Life = Life; E.bFire = true;
	E.Rate = FMath::Clamp(16.f + Radius * Radius * 6.f, 16.f, 70.f) / 0.7f; // 16-70 flames alive (by radius^2)
	Shockwave(Pos, C, Radius);
}

void UOtukenVfxSubsystem::Motes(const FVector& Pos, const FLinearColor& C, float Radius, float Life, float Rate)
{
	FEmitter& E = Emitters.AddDefaulted_GetRef();
	E.Pos = Pos; E.Col = C; E.Radius = Radius; E.Life = Life; E.Rate = Rate;
}

void UOtukenVfxSubsystem::Burst(const FVector& Pos, const FLinearColor& C, int32 N)
{
	for (int32 I = 0; I < N; ++I)
	{
		FPart& Pt = Add(EPool::Cube, Pos, C, 0.12f, 0.55f * Rng.FRandRange(0.7f, 1.f));
		Pt.Vel = Rng.VRandCone(FVector::UpVector, FMath::DegreesToRadians(60.f)) * Rng.FRandRange(2.f, 6.f) * M;
		Pt.Gravity = -12.f * M;
		Pt.Size1 = 0.06f;
		Pt.Yaw = Rng.FRandRange(0.f, 360.f);
		Pt.bRamp = false;
	}
}

void UOtukenVfxSubsystem::Dirt(const FVector& Pos, float Radius)
{
	Burst(Pos, P::Dirt, FMath::Clamp(FMath::RoundToInt(14.f * Radius), 6, 60));
	Ring(Pos, P::DirtRing, 0.2f, Radius, 0.6f);
	Smoke(Pos, P::DirtRing * 0.8f, Radius * 0.6f, 8, 1.2f);
}

void UOtukenVfxSubsystem::Swing(const FVector& Chest, float YawDeg, const FLinearColor& C, float Life)
{
	// A melee arc 0.9 m out: sprites along the arc, the leading edge brightest.
	const float Yaw = FMath::DegreesToRadians(YawDeg);
	for (int32 I = 0; I < 9; ++I)
	{
		const float T = I / 8.f;
		const float A = Yaw + FMath::Lerp(-0.9f, 0.9f, T);
		FPart& Pt = Add(EPool::Sprite, Chest + FVector(FMath::Cos(A), FMath::Sin(A), 0.f) * 0.9f * M + FVector(0, 0, FMath::Lerp(20.f, -20.f, T)), C, 0.25f, Life * (0.4f + 0.6f * T));
		Pt.Alpha = 0.3f + 0.6f * T;
	}
}

void UOtukenVfxSubsystem::HitFlash(AOtukenCharacter* Who, bool bHead)
{
	if (!Who || !Who->Body || !FlashMaterial) return;
	FFlash* F = Flashes.FindByPredicate([&](const FFlash& X) { return X.Who.Get() == Who; });
	if (!F)
	{
		F = &Flashes.AddDefaulted_GetRef();
		F->Who = Who;
		F->Mid = UMaterialInstanceDynamic::Create(FlashMaterial, this); // one overlay per character
	}
	F->Left = 0.08f;
	F->Mid->SetVectorParameterValue(TEXT("Color"), bHead ? P::Gold : FLinearColor::White);
	F->Mid->SetScalarParameterValue(TEXT("Amount"), 1.f);
	Who->Body->SetOverlayMaterial(F->Mid);
}

// ---- frame ----------------------------------------------------------------------------------------------------------

void UOtukenVfxSubsystem::Tick(float Dt)
{
	Super::Tick(Dt);
	if (!Host) return;

	// emitters: fire zones and motes
	for (int32 I = Emitters.Num() - 1; I >= 0; --I)
	{
		FEmitter& E = Emitters[I];
		E.Age += Dt;
		if (E.Age >= E.Life) { Emitters.RemoveAtSwap(I, EAllowShrinking::No); continue; }
		E.Acc += E.Rate * Dt;
		while (E.Acc >= 1.f)
		{
			E.Acc -= 1.f;
			const float A = Rng.FRandRange(0.f, UE_TWO_PI), R = FMath::Sqrt(Rng.FRand()) * E.Radius;
			const FVector At = E.Pos + FVector(FMath::Cos(A) * R, FMath::Sin(A) * R, 5.f) * FVector(M, M, 1.f);
			FPart& Pt = Add(EPool::Sprite, At, E.bFire ? FMath::Lerp(FLinearColor(1.f, 0.9f, 0.7f), E.Col, Rng.FRand()) : E.Col, E.bFire ? 0.45f : 0.12f, E.bFire ? 0.7f : 1.4f);
			Pt.Vel = FVector(0, 0, (E.bFire ? 1.6f : 0.6f) * M);
			Pt.Size1 = E.bFire ? 0.15f : 0.08f;
			Pt.Alpha = E.bFire ? 0.7f : 0.6f;
		}
	}

	// projectiles in flight
	for (int32 I = Flights.Num() - 1; I >= 0; --I)
	{
		FFlight& F = Flights[I];
		F.Age += Dt;
		F.Vel.Z += F.Gravity * Dt;
		const FVector Step = F.Vel * Dt;
		F.Pos += Step;
		F.Travelled += Step.Size();
		if (F.Travelled >= F.Range || F.Age > 6.f) { Flights.RemoveAtSwap(I, EAllowShrinking::No); continue; }
		F.TrailAcc += Dt * (F.bPhysical ? 30.f : 45.f);
		while (F.TrailAcc >= 1.f)
		{
			F.TrailAcc -= 1.f;
			FPart& Pt = Add(EPool::Sprite, F.Pos, F.bPhysical ? FLinearColor(0.8f, 0.8f, 0.75f) : F.Halo, F.bPhysical ? 0.08f : F.Size * 0.55f, 0.25f);
			Pt.Size1 = 0.02f;
			Pt.Alpha = F.bPhysical ? 0.35f : 0.6f;
		}
	}

	// particles
	for (int32 I = Parts.Num() - 1; I >= 0; --I)
	{
		FPart& Pt = Parts[I];
		Pt.Age += Dt;
		if (Pt.Age >= Pt.Life) { Parts.RemoveAtSwap(I, EAllowShrinking::No); continue; }
		Pt.Vel.Z += Pt.Gravity * Dt;
		if (Pt.Damping > 0.f) Pt.Vel *= FMath::Max(0.f, 1.f - Pt.Damping * Dt);
		Pt.Pos += Pt.Vel * Dt;
	}

	// hit flashes fade over 80 ms
	for (int32 I = Flashes.Num() - 1; I >= 0; --I)
	{
		FFlash& F = Flashes[I];
		AOtukenCharacter* C = F.Who.Get();
		if (!C) { Flashes.RemoveAtSwap(I); continue; }
		if (F.Left <= 0.f) continue;
		F.Left -= Dt;
		F.Mid->SetScalarParameterValue(TEXT("Amount"), FMath::Max(0.f, F.Left / 0.08f));
		if (F.Left <= 0.f && C->Body) C->Body->SetOverlayMaterial(nullptr);
	}

	TickHeroes(Dt);

	FVector Cam = FVector::ZeroVector;
	FRotator View = FRotator::ZeroRotator;
	if (const APlayerController* PC = GetWorld()->GetFirstPlayerController())
		if (PC->PlayerCameraManager) { Cam = PC->PlayerCameraManager->GetCameraLocation(); View = PC->PlayerCameraManager->GetCameraRotation(); }
	if (CVarFxDemo.GetValueOnGameThread() > 0) TickDemo(Dt, Cam, View);
	Push(Cam);
}

void UOtukenVfxSubsystem::TickHeroes(float Dt)
{
	HeroScan -= Dt;
	if (HeroScan <= 0.f)
	{
		HeroScan = 1.f;
		Heroes.Reset();
		for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It) Heroes.Add(*It);
	}
	// status auras: rising motes round the hero, about 14 per second per status
	AuraAcc += Dt * 14.f;
	const int32 N = FMath::FloorToInt(AuraAcc);
	AuraAcc -= N;
	if (N <= 0) return;
	for (const TWeakObjectPtr<AOtukenCharacter>& W : Heroes)
	{
		const AOtukenCharacter* C = W.Get();
		if (!C || !C->Unit.bAlive || C->IsHidden()) continue;
		for (int32 S = 1; S < static_cast<int32>(EStatus::Count); ++S)
		{
			if (!C->Unit.Has(static_cast<EStatus>(S))) continue;
			const FLinearColor Col = StatusAura(static_cast<EStatus>(S));
			if (Col.A <= 0.f) continue;
			const FVector Feet = C->GetActorLocation() - FVector(0, 0, C->GetSimpleCollisionHalfHeight());
			for (int32 K = 0; K < N; ++K)
			{
				const float A = Rng.FRandRange(0.f, UE_TWO_PI);
				FPart& Pt = Add(EPool::Sprite, Feet + FVector(FMath::Cos(A) * 60.f, FMath::Sin(A) * 60.f, Rng.FRandRange(10.f, 60.f)), Col, 0.12f, 0.9f);
				Pt.Vel = FVector(0, 0, 0.9f * M);
				Pt.Size1 = 0.05f;
				Pt.Alpha = 0.7f;
			}
		}
	}
}

void UOtukenVfxSubsystem::Push(const FVector& Cam)
{
	for (int32 K = 0; K < static_cast<int32>(EPool::Count); ++K) { Xf[K].Reset(); Data[K].Reset(); }
	auto Put = [this](EPool Pool, const FTransform& T, const FLinearColor& In, float A)
	{
		const int32 K = static_cast<int32>(Pool);
		// Under the maps' auto exposure an emissive of 1 is dim in the noon sun: additive light is lifted to
		// AdditiveGain and solid shapes to SolidGain, below the bloom clip (SPEC 15.5.4).
		const float Gain = (Pool == EPool::Sprite || Pool == EPool::Ring || Pool == EPool::Beam) ? AdditiveGain
			: (Pool == EPool::Sphere || Pool == EPool::Cube) ? SolidGain : 1.f;
		Xf[K].Add(T);
		Data[K].Append({ In.R * Gain, In.G * Gain, In.B * Gain, FMath::Clamp(A, 0.f, 1.f) });
	};

	for (const FPart& Pt : Parts)
	{
		const float K = Pt.Age / Pt.Life;
		const float SizeT = Pt.bEaseExpo ? P::EaseOutExpo(K) : K;
		const float Size = FMath::Lerp(Pt.Size0, Pt.Size1, SizeT);
		const FLinearColor C = Pt.bRamp ? P::Ramp(Pt.Col, K, Pt.Hot) : Pt.Col;
		const float A = Pt.Alpha * 0.75f * (Pt.bSquareFade ? 1.f - K * K : 1.f - K);
		switch (Pt.Pool)
		{
		case EPool::Sprite: case EPool::Smoke:
		{
			const FVector ToCam = (Cam - Pt.Pos).GetSafeNormal(UE_SMALL_NUMBER, FVector::UpVector);
			Put(Pt.Pool, FTransform(FRotationMatrix::MakeFromZ(ToCam).ToQuat(), Pt.Pos, FVector(Size)), C, A);
			break;
		}
		case EPool::Ring:
			Put(Pt.Pool, FTransform(FQuat::Identity, Pt.Pos, FVector(Size, Size, 1.f)), C, A);
			break;
		case EPool::Sphere: case EPool::Cube:
			Put(Pt.Pool, FTransform(FRotator(Pt.Age * 400.f, Pt.Yaw, 0.f), Pt.Pos, FVector(Size)), C, 1.f);
			break;
		case EPool::Beam:
		{
			const FVector D = Pt.End - Pt.Pos;
			const float Len = D.Size() / M;
			const float W = Pt.Size0 * FMath::Min(1.f, K / 0.16f); // thickness eases in over 0.16 s
			Put(Pt.Pool, FTransform(FRotationMatrix::MakeFromZ(D.GetSafeNormal()).ToQuat(), Pt.Pos + D * 0.5f, FVector(W, W, Len)), C, A);
			break;
		}
		case EPool::Dome:
			Put(Pt.Pool, FTransform(FQuat::Identity, Pt.Pos, FVector(Size)), C, Pt.Alpha * (1.f - FMath::Pow(K, 4.f)));
			break;
		default: break;
		}
	}
	for (const FFlight& F : Flights)
	{
		const FVector Dir = F.Vel.GetSafeNormal();
		if (F.bPhysical)
		{
			// a shaft along the flight (arrows), a small block or stone for throws
			const bool bLong = F.Size > 0.6f;
			const FVector Scale = bLong ? FVector(0.035f, 0.035f, F.Size) : FVector(F.Size * 0.5f);
			Put(bLong ? EPool::Cube : EPool::Sphere, FTransform(FRotationMatrix::MakeFromZ(Dir).ToQuat(), F.Pos, Scale), F.Col, 1.f);
			if (bLong) Put(EPool::Cube, FTransform(FRotationMatrix::MakeFromZ(Dir).ToQuat(), F.Pos + Dir * F.Size * 50.f, FVector(0.07f)), FLinearColor(0.7f, 0.72f, 0.75f), 1.f);
		}
		else
		{
			// magic orbs: an unlit solid sphere in the projectile colour and a team-colour halo (SPEC 15.5.2)
			Put(EPool::Sphere, FTransform(FQuat::Identity, F.Pos, FVector(F.Size * 0.45f)), F.Col, 1.f);
			const FVector ToCam = (Cam - F.Pos).GetSafeNormal(UE_SMALL_NUMBER, FVector::UpVector);
			Put(EPool::Sprite, FTransform(FRotationMatrix::MakeFromZ(ToCam).ToQuat(), F.Pos, FVector(F.Size * 1.3f)), F.Halo, 0.35f);
		}
	}

	for (int32 K = 0; K < static_cast<int32>(EPool::Count); ++K)
	{
		UInstancedStaticMeshComponent* C = Pools.IsValidIndex(K) ? Pools[K].Get() : nullptr;
		if (!C) continue;
		const int32 Want = Xf[K].Num();
		if (Want == 0 && C->GetInstanceCount() == 0) continue;
		C->ClearInstances();
		if (Want == 0) continue;
		C->AddInstances(Xf[K], false, true);
		C->SetNumCustomDataFloats(4);
		for (int32 I = 0; I < Want; ++I) C->SetCustomData(I, MakeArrayView(Data[K].GetData() + I * 4, 4), false);
		C->MarkRenderStateDirty();
	}
}

void UOtukenVfxSubsystem::TickDemo(float Dt, const FVector& Cam, const FRotator& View)
{
	DemoT -= Dt;
	if (DemoT > 0.f) return;
	DemoT = 3.f;
	if (DemoStep == 0)
	{
		// face the most open direction, so walls do not hide the effects
		APlayerController* PC = GetWorld()->GetFirstPlayerController();
		float BestYaw = View.Yaw, BestDist = -1.f;
		for (int32 I = 0; I < 16; ++I)
		{
			const float Yaw = I * 22.5f;
			FHitResult H;
			const FVector To = Cam + FRotator(0.f, Yaw, 0.f).Vector() * 2500.f;
			const float D = GetWorld()->LineTraceSingleByChannel(H, Cam, To, ECC_Visibility) ? H.Distance : 2500.f;
			if (D > BestDist) { BestDist = D; BestYaw = Yaw; }
		}
		if (PC) PC->SetControlRotation(FRotator(-8.f, BestYaw, 0.f));
		UE_LOG(LogOtukenVfx, Log, TEXT("Effects demo on: facing yaw %.0f, %.0f m clear"), BestYaw, BestDist / 100.f);
		DemoStep = 1;
		DemoT = 0.5f;
		return;
	}
	const FVector Fwd = FRotator(0.f, View.Yaw, 0.f).Vector();
	const FVector Right = FRotator(0.f, View.Yaw + 90.f, 0.f).Vector();
	FVector Ground = Cam + Fwd * 700.f;
	FHitResult H;
	if (GetWorld()->LineTraceSingleByChannel(H, Ground + FVector(0, 0, 500.f), Ground - FVector(0, 0, 2000.f), ECC_Visibility)) Ground = H.ImpactPoint;
	const FVector Mid = Ground + FVector(0, 0, 120.f);
	if (CVarFxDemo.GetValueOnGameThread() >= 2)
	{
		// every group at once, laid out left to right: sparks and glow, dirt, pillar, fire, kill; projectiles fly past
		DemoT = 2.5f;
		const FVector L2 = Ground - Right * 500.f, L1 = Ground - Right * 250.f, R1 = Ground + Right * 250.f, R2 = Ground + Right * 500.f;
		Glow(L2 + FVector(0, 0, 150.f), P::Gold, 2.4f, 1.f);
		Sparks(L2 + FVector(0, 0, 120.f), P::Star, 30, 5.f, FVector::UpVector, 70.f, 1.f, 0.12f);
		Burst(L2, P::Curse, 20);
		Dirt(L1, 1.5f);
		Pillar(Ground, P::Life, 4.f);
		Shockwave(Ground, P::Gold, 3.f, 1.f);
		FireZone(R1, P::Ember, 1.2f, 2.f);
		Glow(R2 + FVector(0, 0, 115.f), P::Enemy, 2.4f, 0.6f);
		Sparks(R2 + FVector(0, 0, 115.f), P::Enemy, 20, 5.f, FVector::UpVector, 90.f);
		Smoke(R2 + FVector(0, 0, 60.f), FLinearColor(0.35f, 0.35f, 0.36f), 0.8f, 10, 1.4f);
		const FVector From = Cam + Fwd * 350.f - Right * 150.f;
		const EProjectileKind Kinds[] = { EProjectileKind::Orb, EProjectileKind::Curse, EProjectileKind::Arrow, EProjectileKind::Ember };
		for (int32 I = 0; I < 4; ++I)
		{
			FFlight F;
			F.Kind = static_cast<uint8>(Kinds[I]);
			F.Pos = From + Right * (100.f * I);
			F.Vel = Fwd * 900.f + FVector(0, 0, 60.f);
			F.Gravity = -150.f;
			F.Range = 2500.f;
			ShotLook(Kinds[I], P::Life, F.Col, F.Size, F.bPhysical);
			F.Halo = P::Ally;
			Flights.Add(F);
		}
		return;
	}
	switch ((DemoStep++ - 1) % 6)
	{
	case 0: // glow, sparks, smoke, burst
		Glow(Mid - Right * 250.f, P::Gold, 2.4f, 1.f);
		Sparks(Mid - Right * 80.f, P::Star, 30, 5.f, FVector::UpVector, 70.f, 1.f);
		Smoke(Ground + Right * 100.f, FLinearColor(0.35f, 0.35f, 0.36f), 1.f, 14, 2.f);
		Burst(Ground + Right * 260.f, P::Curse, 20);
		break;
	case 1: // rings, shockwave, crater dirt
		Shockwave(Ground - Right * 200.f, P::Gold, 3.f, 1.f);
		Ring(Ground + Right * 200.f, P::Life, 0.3f, 2.f, 1.f);
		Dirt(Ground, 1.5f);
		break;
	case 2: // beam and pillars
		Beam(Mid - Right * 300.f, Mid + Right * 300.f + Fwd * 300.f, P::Star, 0.3f, 1.2f);
		Pillar(Ground - Right * 200.f, P::Life, 4.f);
		Pillar(Ground + Right * 200.f, P::Tamu, 2.5f);
		break;
	case 3: // dome and fire zone
		Dome(Ground + Fwd * 300.f, P::Copper, 3.f, 2.8f);
		FireZone(Ground - Right * 250.f, P::Ember, 1.5f, 2.8f);
		Motes(Ground + Right * 250.f, P::Star, 1.4f, 2.8f, 20.f);
		break;
	case 4: // projectiles: an orb, a curse bolt, an arrow
	{
		const FVector From = Cam + Fwd * 150.f - Right * 100.f - FVector(0, 0, 30.f);
		const EProjectileKind Kinds[] = { EProjectileKind::Orb, EProjectileKind::Curse, EProjectileKind::Arrow };
		for (int32 I = 0; I < 3; ++I)
		{
			FFlight F;
			F.Kind = static_cast<uint8>(Kinds[I]);
			F.Pos = From + Right * (100.f * I);
			F.Vel = (Fwd * 2000.f + FVector(0, 0, 100.f * I));
			F.Range = 2500.f;
			ShotLook(Kinds[I], P::Life, F.Col, F.Size, F.bPhysical);
			F.Halo = P::Ally;
			Flights.Add(F);
		}
		break;
	}
	default: // a kill and a swing
		Glow(Mid, P::Enemy, 2.4f, 0.6f);
		Sparks(Mid, P::Enemy, 20, 5.f, FVector::UpVector, 90.f);
		Smoke(Ground + FVector(0, 0, 60.f), FLinearColor(0.35f, 0.35f, 0.36f), 0.8f, 10, 1.4f);
		Shockwave(Ground, P::Enemy, 2.f);
		Swing(Mid - Right * 250.f, View.Yaw, P::Gold, 0.4f);
		break;
	}
}

// ---- events ---------------------------------------------------------------------------------------------------------

AOtukenCharacter* UOtukenVfxSubsystem::HeroAt(int32 Index) const
{
	if (Index < 0) return nullptr;
	for (const TWeakObjectPtr<AOtukenCharacter>& W : Heroes) if (W.IsValid() && W->Unit.Index == Index) return W.Get();
	for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It) if (It->Unit.Index == Index) return *It;
	return nullptr;
}

int32 UOtukenVfxSubsystem::LocalTeam() const
{
	const APlayerController* PC = GetWorld()->GetFirstPlayerController();
	const AOtukenCharacter* C = PC ? Cast<AOtukenCharacter>(PC->GetPawn()) : nullptr;
	return C ? C->Unit.Team : 0;
}

FLinearColor UOtukenVfxSubsystem::TeamColour(int32 Team) const { return Team == LocalTeam() ? P::Ally : P::Enemy; }

void UOtukenVfxSubsystem::OnHit(const FHitEvent& E)
{
	if (E.Kind == EHitKind::OverTime || E.Amount < 0.5f) return;
	const FVector At(E.X * M, E.Y * M, E.Z * M);
	AOtukenCharacter* Src = HeroAt(E.SourceIndex);
	if (E.Kind == EHitKind::Absorbed)
	{
		Sparks(At, P::Gold, 6, 4.5f, FVector::UpVector, 80.f, 0.5f, 0.07f);
		return;
	}
	// 7 sparks and a small glow in the attacker's hero colour (SPEC 15.3.1)
	const FLinearColor C = Src ? HeroColour(Src) : FLinearColor::White;
	Sparks(At, C, 7, 4.5f, FVector::UpVector, 80.f, 0.6f, 0.07f);
	Glow(At, C, 0.5f, 0.15f);
	// the flash shows on the victim for the attacker only (SPEC 4.6)
	const APlayerController* PC = GetWorld()->GetFirstPlayerController();
	const AOtukenCharacter* Me = PC ? Cast<AOtukenCharacter>(PC->GetPawn()) : nullptr;
	if (Me && Src == Me) HitFlash(HeroAt(E.TargetIndex), E.Kind == EHitKind::Headshot);
}

void UOtukenVfxSubsystem::OnShot(const FOtukenShotRep& S)
{
	AOtukenCharacter* Owner = HeroAt(S.Owner);
	FFlight F;
	F.Id = S.Id; F.Kind = S.Kind; F.Pos = S.Origin; F.Vel = S.Velocity; F.Gravity = -FMath::Abs(S.Gravity); F.Range = FMath::Max(100.f, S.Range);
	ShotLook(static_cast<EProjectileKind>(S.Kind), HeroColour(Owner), F.Col, F.Size, F.bPhysical);
	F.Halo = Owner ? TeamColour(Owner->Unit.Team) : F.Col;
	Flights.Add(F);
	if (!F.bPhysical) Glow(S.Origin, F.Col, 0.45f, 0.14f); // muzzle
}

void UOtukenVfxSubsystem::OnFx(const FOtukenFxRep& F)
{
	AOtukenCharacter* Who = HeroAt(F.Unit);
	const FVector Chest = F.Pos + FVector(0, 0, WorldConst::ChestHeight * M);
	switch (F.Type)
	{
	case OtukenFx::Ability:
		AbilityLook(F, Who);
		break;
	case OtukenFx::Zone:
		switch (static_cast<EZoneKind>(F.Sub))
		{
		case EZoneKind::Ember: FireZone(F.Pos, P::Ember, F.Radius, F.Life); break;
		case EZoneKind::Dome:
		{
			const FString Hero = Who ? Who->HeroKey.ToString() : FString();
			Dome(F.Pos, Hero == TEXT("sahmaran") ? P::Venom : P::Copper, F.Radius, F.Life);
			break;
		}
		case EZoneKind::Trail: Motes(F.Pos, Who ? HeroColour(Who) : P::Star, F.Radius, F.Life); break;
		case EZoneKind::Snare: Ring(F.Pos, FLinearColor(0.6f, 0.9f, 0.5f), 0.3f, F.Radius, 0.4f); break;
		default: break;
		}
		break;
	case OtukenFx::Kill:
	{
		// team-colour glow 2.4, 20 sparks, grey smoke, a 2 m team-colour shockwave (SPEC 15.3.2)
		const FLinearColor C = TeamColour(Who ? Who->Unit.Team : 1);
		Glow(Chest, C, 2.4f, 0.4f);
		Sparks(Chest, C, 20, 5.f, FVector::UpVector, 90.f);
		Smoke(F.Pos + FVector(0, 0, 60.f), FLinearColor(0.35f, 0.35f, 0.36f), 0.8f, 10, 1.4f);
		Shockwave(F.Pos, C, 2.f);
		break;
	}
	case OtukenFx::Impact:
	{
		for (int32 I = Flights.Num() - 1; I >= 0; --I) if (Flights[I].Id == F.Id) { Flights.RemoveAtSwap(I); break; }
		if (F.Other < 0) // ground or wall: a few sparks back along the flight (SPEC 15.3.3)
		{
			FLinearColor C; float Size; bool bPhysical;
			ShotLook(static_cast<EProjectileKind>(F.Sub), HeroColour(Who), C, Size, bPhysical);
			if (static_cast<EProjectileKind>(F.Sub) == EProjectileKind::Light) Glow(F.Pos, P::Life, 0.8f, 0.3f);
			else Sparks(F.Pos, bPhysical ? FLinearColor(0.6f, 0.5f, 0.38f) : C, 5, 3.f, -FVector(F.Dir) + FVector(0, 0, 0.6f), 60.f, 0.5f, 0.06f);
		}
		break;
	}
	case OtukenFx::Dig:
		Dirt(F.Pos, F.Radius);
		break;
	case OtukenFx::Revive:
		Pillar(F.Pos, P::Life, 4.f);
		break;
	case OtukenFx::Respawn:
		Glow(Chest, Who ? TeamColour(Who->Unit.Team) : P::Life, 1.2f, 0.5f);
		break;
	case OtukenFx::KitTaken:
		Glow(F.Pos + FVector(0, 0, 50.f), P::Life, 1.4f, 0.4f);
		Sparks(F.Pos + FVector(0, 0, 50.f), P::Life, 10, 3.f, FVector::UpVector, 50.f);
		break;
	case OtukenFx::Summon:
		if (static_cast<ESummonKind>(F.Sub) == ESummonKind::SpiritWolf) { Pillar(F.Pos, P::Star, 2.f, 0.4f); }
		else { Pillar(F.Pos, P::Tamu, 2.5f, 0.5f); Smoke(F.Pos, FLinearColor(0.08f, 0.06f, 0.07f), 1.f, 10, 1.4f); }
		break;
	default: break;
	}
}

void UOtukenVfxSubsystem::AbilityLook(const FOtukenFxRep& F, AOtukenCharacter* Who)
{
	if (!Who) return;
	const FString Hero = Who->HeroKey.ToString();
	const EAbilitySlot Slot = static_cast<EAbilitySlot>(F.Sub);
	const FLinearColor HC = HeroColour(Who);
	const FVector Feet = F.Pos;
	const FVector Chest = Feet + FVector(0, 0, WorldConst::ChestHeight * M);
	const FVector Eye = Feet + FVector(0, 0, WorldConst::EyeHeight * M);
	const FVector Aim = FVector(F.Dir).GetSafeNormal(UE_SMALL_NUMBER, Who->GetActorForwardVector());
	const FVector Flat = FVector(Aim.X, Aim.Y, 0.f).GetSafeNormal(UE_SMALL_NUMBER, FVector::ForwardVector);
	const FHeroSpec* H = Who->Spec();
	auto Is = [&](const TCHAR* K, EAbilitySlot S) { return Hero == K && Slot == S; };

	if (Slot == EAbilitySlot::Fire)
	{
		if (H && H->Fire().Shape == EAbilityShape::Melee) Swing(Chest, Flat.Rotation().Yaw, HC);
		return;
	}
	if (Slot == EAbilitySlot::Ult)
	{
		// Every ultimate: a shockwave and a big glow in the hero's colour, plus its own touch (SPEC 15.4).
		const FLinearColor C = Hero == TEXT("alp") ? P::Gold : Hero == TEXT("asena") ? P::Star : Hero == TEXT("umay") ? P::Life
			: Hero == TEXT("albasti") ? P::Night : Hero == TEXT("sulmus") ? P::Curse : Hero == TEXT("erlik") ? P::Copper
			: Hero == TEXT("tepegoz") ? P::Earth : Hero == TEXT("mergen") ? P::Tengri : Hero == TEXT("bozkurt") ? P::Grey
			: Hero == TEXT("ulgen") ? P::Sky : Hero == TEXT("sahmaran") ? P::Venom : Hero == TEXT("kam") ? P::Spirit : HC;
		Shockwave(Feet, C, UltRadius(Hero), 0.6f);
		Glow(Chest, C, 3.f, 0.5f);
		if (Hero == TEXT("albasti")) Smoke(Feet, FLinearColor(0.06f, 0.03f, 0.06f), 3.f, 24, 2.f);
		if (Hero == TEXT("tepegoz")) { Dirt(Feet + Flat * 200.f, 3.f); Smoke(Feet, P::DirtRing, 2.5f, 18, 1.8f); }
		if (Hero == TEXT("ulgen") || Hero == TEXT("kam")) Pillar(Feet, C, 6.f, 0.8f);
		return;
	}
	// alt and skills: the hero's own recipe where it has one, else a cast glow in hero colour
	if (Is(TEXT("alp"), EAbilitySlot::Skill1)) Glow(Chest + Flat * 60.f, P::Gold, 1.6f, 0.4f);
	else if (Is(TEXT("alp"), EAbilitySlot::Skill2)) Sparks(Feet, P::Earth, 14, 4.f, FVector::UpVector, 60.f);
	else if (Is(TEXT("asena"), EAbilitySlot::Skill1)) { Glow(Eye, P::Star, 3.2f, 0.4f); Sparks(Eye, P::Star, 30, 9.f, Aim, 25.f); Beam(Eye, Eye + Aim * 1200.f, P::Star, 0.25f, 0.4f); }
	else if (Is(TEXT("asena"), EAbilitySlot::Skill2)) Glow(Chest, P::Star, 1.4f, 0.4f);
	else if (Is(TEXT("mergen"), EAbilitySlot::Skill2)) { Glow(Chest, FLinearColor::White, 1.4f, 0.4f); Smoke(Feet, P::DirtRing, 0.8f, 8, 1.f); }
	else if (Is(TEXT("umay"), EAbilitySlot::Alt)) { Shockwave(Feet, P::Life, 4.4f); Glow(Chest, P::Life, 1.6f, 0.4f); }
	else if (Is(TEXT("umay"), EAbilitySlot::Skill1)) Glow(Chest, P::Life, 1.4f, 0.4f);
	else if (Is(TEXT("tepegoz"), EAbilitySlot::Alt)) { Shockwave(Feet, FMath::Lerp(P::Earth, FLinearColor::White, 0.4f), 3.5f); Burst(Feet + Flat * 150.f, P::Dirt, 18); }
	else if (Is(TEXT("tepegoz"), EAbilitySlot::Skill1)) Glow(Eye + FVector(0, 0, 30.f), P::Gold, 1.4f, 0.5f);
	else if (Is(TEXT("tepegoz"), EAbilitySlot::Skill2)) { Glow(Chest + Flat * 80.f, FLinearColor(0.6f, 0.08f, 0.06f), 1.4f, 0.4f); Sparks(Chest + Flat * 80.f, FLinearColor(0.5f, 0.05f, 0.05f), 14, 4.f, Flat); Smoke(Chest + Flat * 80.f, FLinearColor(0.4f, 0.05f, 0.05f), 0.6f, 8, 1.f); }
	else if (Is(TEXT("albasti"), EAbilitySlot::Alt)) Glow(Chest + Flat * 80.f, HC, 1.2f, 0.25f);
	else if (Is(TEXT("albasti"), EAbilitySlot::Skill1)) { Glow(Chest, P::Night, 1.6f, 0.4f); Smoke(Chest, FLinearColor(0.05f, 0.03f, 0.05f), 0.8f, 10, 1.2f); }
	else if (Is(TEXT("albasti"), EAbilitySlot::Skill2)) Smoke(Chest, FLinearColor(0.08f, 0.05f, 0.08f), 1.f, 12, 1.2f);
	else if (Is(TEXT("sulmus"), EAbilitySlot::Skill2)) { Smoke(Feet, FLinearColor(0.07f, 0.05f, 0.08f), 1.f, 12, 1.4f); Dirt(Feet, 1.2f); }
	else if (Is(TEXT("erlik"), EAbilitySlot::Alt)) { Sparks(Chest + Flat * 120.f, P::Copper, 22, 6.f, Flat + FVector(0, 0, 0.4f), 50.f); Glow(Chest + Flat * 120.f, P::Copper, 1.6f, 0.3f); Swing(Chest, Flat.Rotation().Yaw, P::Copper, 0.2f); }
	else if (Is(TEXT("erlik"), EAbilitySlot::Skill2)) { Dirt(Feet, 1.4f); Pillar(Feet, FMath::Lerp(P::Earth, P::Copper, 0.5f), 2.5f, 0.6f); }
	else if (Is(TEXT("bozkurt"), EAbilitySlot::Alt)) { for (int32 I = 0; I < 30; ++I) { FPart& Pt = Add(EPool::Sprite, Eye, P::Grey, 0.15f, 1.f); Pt.Vel = Rng.VRandCone(Aim, 0.35f) * 25.f * M; Pt.Alpha = 0.6f; } }
	else if (Is(TEXT("bozkurt"), EAbilitySlot::Skill2)) Ring(Feet, P::Grey, 0.5f, 20.f, 0.9f);
	else if (Is(TEXT("ulgen"), EAbilitySlot::Alt)) { Shockwave(Feet, P::Sky, 4.f); Sparks(Chest, P::Sky, 16, 6.f, FVector::UpVector, 80.f); }
	else if (Is(TEXT("ulgen"), EAbilitySlot::Skill1)) Glow(Chest, P::Sky, 1.6f, 0.5f);
	else if (Is(TEXT("ulgen"), EAbilitySlot::Skill2)) { const FVector T = Feet + Flat * 800.f; Beam(T + FVector(0, 0, 1200.f), T, P::Sky, 0.3f, 0.35f); Sparks(T, P::Sky, 18, 6.f, FVector::UpVector); }
	else if (Is(TEXT("sahmaran"), EAbilitySlot::Skill1)) { Beam(Eye, Eye + Aim * 1000.f, P::Venom, 0.15f, 0.4f); Glow(Eye, P::Venom, 1.2f, 0.4f); }
	else if (Is(TEXT("sahmaran"), EAbilitySlot::Skill2)) { Smoke(Chest, FLinearColor(0.85f, 0.85f, 0.75f), 0.8f, 10, 1.2f); Ring(Feet, P::Venom, 0.3f, 2.f, 0.5f); }
	else if (Is(TEXT("kam"), EAbilitySlot::Alt)) Shockwave(Feet, P::Drum, 6.f);
	else if (Is(TEXT("kam"), EAbilitySlot::Skill1)) Pillar(Feet + Flat * 300.f, P::Spirit, 2.5f, 0.5f);
	else if (Is(TEXT("kam"), EAbilitySlot::Skill2)) { for (int32 I = 0; I < 30; ++I) { FPart& Pt = Add(EPool::Sprite, Chest, P::Spirit, 0.15f, 0.8f); Pt.Vel = Rng.VRandCone(Flat, 0.5f) * 12.f * M; Pt.Alpha = 0.6f; } }
	else Glow(Chest, HC, 1.2f, 0.3f);
}
