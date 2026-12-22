// Owns the authoritative FOtukenSim on the host and steps it at a fixed 60 Hz, whatever the frame rate.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/WorldSubsystem.h"
#include "OtukenSim.h"
#include "OtukenMatchSubsystem.generated.h"

class AOtukenCharacter;

UCLASS()
class OTUKENGAMEPLAY_API UOtukenMatchSubsystem : public UTickableWorldSubsystem
{
	GENERATED_BODY()

public:
	virtual bool ShouldCreateSubsystem(UObject* Outer) const override;
	virtual void Initialize(FSubsystemCollectionBase& Collection) override;
	virtual void Deinitialize() override;
	virtual void Tick(float DeltaTime) override;
	virtual TStatId GetStatId() const override;

	void StartMatch(Otuken::EGameModeKind Kind);
	/** Registers a character as a sim unit; returns its index. */
	int32 AddCharacter(AOtukenCharacter* Character, const FString& Hero, int32 Team, bool bHuman, bool bBot = false);
	void RemoveCharacter(int32 Index);
	bool ChangeHero(int32 Index, const FString& Hero);
	bool IsAuthority() const;
	Otuken::FOtukenSim* GetSim() const { return Sim.Get(); }

private:
	TUniquePtr<Otuken::FOtukenSim> Sim;
	TUniquePtr<Otuken::ISimWorld> WorldAdapter;
	TArray<TWeakObjectPtr<AOtukenCharacter>> Characters;
	float Accumulator = 0.f;
	void Publish();
};
