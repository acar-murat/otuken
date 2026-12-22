// Draws every effect (docs/SPEC.md 15) from a few instanced meshes owned by one actor: additive sprites, rings,
// smoke, solid shapes, beams and domes. Effects are short-lived particles updated on the CPU and pushed to the
// instances each frame, so no Niagara assets are needed and the same code runs on PC and phones.
// Listens to the gameplay event hub; never writes rules state.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/WorldSubsystem.h"
#include "OtukenTypes.h"
#include "OtukenVfxSubsystem.generated.h"

class UInstancedStaticMeshComponent;
class UMaterialInstanceDynamic;
class AOtukenCharacter;

UCLASS()
class OTUKENVFX_API UOtukenVfxSubsystem : public UTickableWorldSubsystem
{
	GENERATED_BODY()

public:
	enum class EPool : uint8 { Sprite, Ring, Smoke, Sphere, Cube, Beam, Dome, Count };

	virtual bool ShouldCreateSubsystem(UObject* Outer) const override;
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;
	virtual void OnWorldBeginPlay(UWorld& InWorld) override;
	virtual void Tick(float DeltaTime) override;
	virtual TStatId GetStatId() const override;

	// Primitives (SPEC 15.1). Positions in centimetres, sizes and radii in metres, times in seconds.
	void Glow(const FVector& P, const FLinearColor& C, float Size, float Life = 0.35f);
	void Sparks(const FVector& P, const FLinearColor& C, int32 N, float Speed, const FVector& Dir, float SpreadDeg = 70.f, float Life = 0.6f, float Size = 0.09f);
	void Smoke(const FVector& P, const FLinearColor& C, float Radius, int32 N = 14, float Life = 1.4f);
	void Ring(const FVector& P, const FLinearColor& C, float R0, float R1, float Life);
	void Shockwave(const FVector& P, const FLinearColor& C, float Radius, float Life = 0.5f) { Ring(P, C, 0.2f, Radius, Life); }
	void Beam(const FVector& A, const FVector& B, const FLinearColor& C, float Width, float Life);
	void Pillar(const FVector& Feet, const FLinearColor& C, float Height, float Radius = 0.5f);
	void Dome(const FVector& P, const FLinearColor& C, float Radius, float Life);
	void FireZone(const FVector& P, const FLinearColor& C, float Radius, float Life);
	void Motes(const FVector& P, const FLinearColor& C, float Radius, float Life, float Rate = 10.f);
	void Burst(const FVector& P, const FLinearColor& C, int32 N);
	void Dirt(const FVector& P, float Radius);
	void Swing(const FVector& Chest, float YawDeg, const FLinearColor& C, float Life = 0.15f);
	/** Additive flash on a hero's body for 80 ms: white, gold on a headshot (SPEC 4.6). */
	void HitFlash(AOtukenCharacter* Who, bool bHead);

	/** Live particles, for tests and the self-test log. */
	int32 LiveCount() const { return Parts.Num(); }
	int32 FlightCount() const { return Flights.Num(); }

private:
	struct FPart
	{
		EPool Pool = EPool::Sprite;
		FVector Pos = FVector::ZeroVector; // cm
		FVector Vel = FVector::ZeroVector; // cm/s
		FVector End = FVector::ZeroVector; // beams: the other end
		float Gravity = 0.f;               // cm/s^2, negative pulls down
		float Damping = 0.f;
		float Size0 = 1.f, Size1 = 1.f;    // m
		float Alpha = 1.f, Hot = 1.f;
		float Life = 1.f, Age = 0.f;
		float Yaw = 0.f;
		FLinearColor Col = FLinearColor::White;
		bool bRamp = true, bEaseExpo = false, bSquareFade = false;
	};
	struct FEmitter
	{
		FVector Pos = FVector::ZeroVector;
		FLinearColor Col = FLinearColor::White;
		float Radius = 1.f, Life = 1.f, Age = 0.f, Rate = 10.f, Acc = 0.f;
		bool bFire = false;
	};
	struct FFlight
	{
		int32 Id = 0;
		uint8 Kind = 0;
		FVector Pos = FVector::ZeroVector, Vel = FVector::ZeroVector;
		float Gravity = 0.f, Range = 0.f, Travelled = 0.f, Size = 0.5f, TrailAcc = 0.f, Age = 0.f;
		FLinearColor Col = FLinearColor::White, Halo = FLinearColor::White;
		bool bPhysical = false;
	};
	struct FFlash
	{
		TWeakObjectPtr<AOtukenCharacter> Who;
		TObjectPtr<UMaterialInstanceDynamic> Mid;
		float Left = 0.f;
	};

	UPROPERTY() TObjectPtr<AActor> Host;
	UPROPERTY() TArray<TObjectPtr<UInstancedStaticMeshComponent>> Pools;
	UPROPERTY() TObjectPtr<UMaterialInterface> FlashMaterial;
	TArray<FPart> Parts;
	TArray<FEmitter> Emitters;
	TArray<FFlight> Flights;
	TArray<FFlash> Flashes;
	TArray<TWeakObjectPtr<AOtukenCharacter>> Heroes;
	TArray<FTransform> Xf[static_cast<int32>(EPool::Count)];
	TArray<float> Data[static_cast<int32>(EPool::Count)];
	FDelegateHandle HitHandle, ShotHandle, FxHandle;
	float HeroScan = 0.f, AuraAcc = 0.f, DemoT = 0.f;
	int32 DemoStep = 0;
	/** otuken.fx.demo 1: every 3 s, one group of effects in front of the camera (developer check). */
	void TickDemo(float Dt, const FVector& Cam, const FRotator& View);
	FRandomStream Rng = FRandomStream(1507);

	void MakeHost(UWorld& W);
	FPart& Add(EPool Pool, const FVector& P, const FLinearColor& C, float Size, float Life);
	void Push(const FVector& Cam);
	AOtukenCharacter* HeroAt(int32 Index) const;
	int32 LocalTeam() const;
	FLinearColor TeamColour(int32 Team) const;
	void TickHeroes(float Dt);
	void OnHit(const Otuken::FHitEvent& E);
	void OnShot(const FOtukenShotRep& S);
	void OnFx(const FOtukenFxRep& F);
	void AbilityLook(const FOtukenFxRep& F, AOtukenCharacter* Who);
};
