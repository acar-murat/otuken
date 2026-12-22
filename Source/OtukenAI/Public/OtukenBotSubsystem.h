// Fills empty seats with bots on the host and drives them (docs/SPEC.md 5, 7.1). URL options:
// ?difficulty=easy|normal|hard (default normal), ?bots=0 to play without bots.
#pragma once

#include "CoreMinimal.h"
#include "Subsystems/WorldSubsystem.h"
#include "OtukenBotBrain.h"
#include "OtukenBotSubsystem.generated.h"

class AOtukenCharacter;

UCLASS()
class OTUKENAI_API UOtukenBotSubsystem : public UTickableWorldSubsystem
{
	GENERATED_BODY()

public:
	virtual bool ShouldCreateSubsystem(UObject* Outer) const override;
	virtual void Deinitialize() override;
	virtual void Tick(float DeltaTime) override;
	virtual TStatId GetStatId() const override;

	int32 NumBots() const { return Bots.Num(); }

private:
	Otuken::Bots::FDirector Director;
	TUniquePtr<Otuken::Bots::INavQuery> Nav;
	TMap<int32, TWeakObjectPtr<AOtukenCharacter>> Bots;
	FRandomStream Rng = FRandomStream(4242);
	int32 NameSeed = 0, Seats = 0;
	float Elapsed = 0.f, CheckT = 0.f;
	bool bHooked = false;

	void Balance();
	void SpawnBot(const Otuken::Bots::FSeat& Seat);
	void RemoveBot(int32 Index);
};
