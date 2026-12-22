// Plays the game's sounds (docs/SPEC.md 14): effect clips from the gameplay events, footsteps of every hero,
// the home-screen music and the steppe wind. One per game world, on every machine; cosmetic only.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/WorldSubsystem.h"
#include "OtukenTypes.h"
#include "OtukenAudioSubsystem.generated.h"

class USoundWave;
class USoundAttenuation;
class UAudioComponent;
class AOtukenCharacter;

UCLASS()
class OTUKENAUDIO_API UOtukenAudioSubsystem : public UTickableWorldSubsystem
{
	GENERATED_BODY()

public:
	virtual bool ShouldCreateSubsystem(UObject* Outer) const override;
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;
	virtual void OnWorldBeginPlay(UWorld& InWorld) override;
	virtual void Tick(float DeltaTime) override;
	virtual TStatId GetStatId() const override;

	/** A clip from SPEC 14.2, 2D (heard as your own). Extra dB on top of the clip's level. */
	void Play(FName Clip, float ExtraDb = 0.f);
	/** A clip in the world (cm), inverse distance from 4 m, silent past AudibleM. */
	void PlayAt(FName Clip, const FVector& Where, float AudibleM, float ExtraDb = 0.f);

	/** Clips played so far, for tests and the self-test log. */
	int32 PlayedCount() const { return Played; }

private:
	UPROPERTY() TMap<FName, TObjectPtr<USoundWave>> Clips;
	UPROPERTY() TArray<TObjectPtr<USoundWave>> Steps; // class-major: 4 classes x 5 variants
	UPROPERTY() TMap<int32, TObjectPtr<USoundAttenuation>> Attenuations; // by audible metres
	UPROPERTY() TObjectPtr<UAudioComponent> Music;
	UPROPERTY() TObjectPtr<UAudioComponent> Wind;

	struct FWalker
	{
		TWeakObjectPtr<AOtukenCharacter> Char;
		FVector Last = FVector::ZeroVector;
		float Travel = 0.f;
	};
	TArray<FWalker> Walkers;
	int32 LastVariant[4] = { -1, -1, -1, -1 };

	FDelegateHandle HitHandle, ShotHandle, FxHandle, FireHandle;
	float Now = 0.f, LastTick = -1.f, LastHeal = -10.f, WalkerScan = 0.f;
	float PrevHealth = -1.f;
	bool bPrevAlive = true, bPrevFalling = false, bPrevDash = false, bMatchSeen = false, bMenu = true;
	int32 PrevWinner = -2, PrevPointOwner = -1;
	float PrevScore0 = 0.f, PrevScore1 = 0.f;
	int32 Played = 0;

	USoundWave* Load(const TCHAR* File) const;
	USoundAttenuation* AttenuationFor(float AudibleM);
	AOtukenCharacter* LocalHero() const;
	int32 LocalIndex() const;
	void StartAmbience();
	void TickLocal(float Dt);
	void TickMode();
	void TickFootsteps(float Dt);
	void OnHit(const Otuken::FHitEvent& E);
	void OnShot(const FOtukenShotRep& S);
	void OnFx(const FOtukenFxRep& F);
	void OnLocalFire(FName Hero, bool bMelee);
};
