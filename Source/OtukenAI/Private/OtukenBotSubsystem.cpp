#include "OtukenBotSubsystem.h"
#include "OtukenAI.h"
#include "OtukenCharacter.h"
#include "OtukenMatchSubsystem.h"
#include "OtukenMovementComponent.h"
#include "OtukenModes.h"
#include "NavigationSystem.h"
#include "NavigationPath.h"
#include "Engine/World.h"

using namespace Otuken;
using namespace Otuken::Bots;

namespace
{
	/** Recast paths over the runtime nav mesh. Metres in and out. */
	class FRecastNav final : public INavQuery
	{
	public:
		explicit FRecastNav(UWorld* In) : World(In) {}
		virtual bool FindPath(const FVector& From, const FVector& To, TArray<FVector>& Out) const override
		{
			UWorld* W = World.Get();
			UNavigationPath* P = W ? UNavigationSystemV1::FindPathToLocationSynchronously(W, From * 100.f, To * 100.f) : nullptr;
			if (!P || !P->IsValid()) return false;
			for (const FVector& V : P->PathPoints) Out.Add(V / 100.f);
			return Out.Num() > 0;
		}
	private:
		TWeakObjectPtr<UWorld> World;
	};
}

bool UOtukenBotSubsystem::ShouldCreateSubsystem(UObject* Outer) const
{
	const UWorld* W = Cast<UWorld>(Outer);
	return W && (W->WorldType == EWorldType::Game || W->WorldType == EWorldType::PIE);
}

void UOtukenBotSubsystem::Deinitialize()
{
	if (UWorld* W = GetWorld())
		if (UOtukenMatchSubsystem* M = W->GetSubsystem<UOtukenMatchSubsystem>())
			if (FOtukenSim* S = M->GetSim()) S->OnBeforeStep = nullptr;
	Bots.Reset();
	Nav.Reset();
	Super::Deinitialize();
}

TStatId UOtukenBotSubsystem::GetStatId() const { RETURN_QUICK_DECLARE_CYCLE_STAT(UOtukenBotSubsystem, STATGROUP_Tickables); }

void UOtukenBotSubsystem::Tick(float DeltaTime)
{
	Super::Tick(DeltaTime);
	UWorld* W = GetWorld();
	UOtukenMatchSubsystem* M = W ? W->GetSubsystem<UOtukenMatchSubsystem>() : nullptr;
	FOtukenSim* S = M ? M->GetSim() : nullptr;
	if (!S || !M->IsAuthority() || !S->Mode) return;
	if (!bHooked)
	{
		Nav = MakeUnique<FRecastNav>(W);
		Director.Nav = Nav.Get();
		S->OnBeforeStep = [this](FOtukenSim& Sim, float Dt) { Director.Step(Sim, Dt); };
		NameSeed = FMath::Rand();
		bHooked = true;
	}
	Elapsed += DeltaTime;
	if ((CheckT -= DeltaTime) > 0.f) return;
	CheckT = 1.f;
	if (W->URL.GetOption(TEXT("bots="), TEXT("1")) == FString(TEXT("0"))) return;
	// Wait for the first human so ally bots skip their hero; a dedicated host fills after 3 s.
	bool bHuman = false;
	for (const TUniquePtr<FSimUnit>& U : S->Units) bHuman |= U->bActive && U->C.bIsHuman;
	if (bHuman || Elapsed > 3.f) Balance();
}

void UOtukenBotSubsystem::Balance()
{
	UOtukenMatchSubsystem* M = GetWorld()->GetSubsystem<UOtukenMatchSubsystem>();
	FOtukenSim& S = *M->GetSim();
	const EGameModeKind Mode = S.Mode->Kind();

	// Too many (a human joined a full side): drop a bot from that side.
	for (auto It = Bots.CreateIterator(); It; ++It) if (!It->Value.IsValid()) { Director.Forget(It->Key); It.RemoveCurrent(); }
	auto Count = [&](int32 Team) { int32 N = 0; for (const TUniquePtr<FSimUnit>& U : S.Units) N += U->bActive && (Team < 0 || U->C.Team == Team); return N; };
	if (Mode == EGameModeKind::Ffa)
	{
		while (Count(-1) > MatchRules::Ffa::Size && Bots.Num()) { TArray<int32> K; Bots.GetKeys(K); RemoveBot(K.Last()); }
	}
	else
	{
		for (int32 Team = 0; Team < 2; ++Team)
			while (Count(Team) > MatchRules::TeamSize)
			{
				int32 Victim = -1;
				for (const auto& B : Bots) if (const FSimUnit* U = S.UnitAt(B.Key)) if (U->C.Team == Team) Victim = B.Key;
				if (Victim < 0) break;
				RemoveBot(Victim);
			}
	}

	const EDifficulty D = ParseDifficulty(GetWorld()->URL.GetOption(TEXT("difficulty="), TEXT("normal")));
	for (const FSeat& Seat : PlanFill(S, Mode, D, Rng)) SpawnBot(Seat);
}

void UOtukenBotSubsystem::SpawnBot(const FSeat& Seat)
{
	UWorld* W = GetWorld();
	UOtukenMatchSubsystem* M = W->GetSubsystem<UOtukenMatchSubsystem>();
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	AOtukenCharacter* C = W->SpawnActor<AOtukenCharacter>(AOtukenCharacter::StaticClass(), FVector(0, 0, 300.f), FRotator::ZeroRotator, P);
	if (!C) return;
	C->GetCharacterMovement()->bRunPhysicsWithNoController = true; // bots have no controller; the brain drives the body
	const int32 I = M->AddCharacter(C, Seat.Hero, FMath::Max(Seat.Team, 0), false, true);
	FSimUnit* U = M->GetSim()->UnitAt(I);
	if (!U) { C->Destroy(); return; }
	Director.Adopt(*U, Seat.Difficulty);
	U->Name = NameRules::BotName(Seats++, NameSeed);
	Bots.Add(I, C);
	UE_LOG(LogOtukenAI, Log, TEXT("Bot %s (%s) joined team %d"), *U->Name, *Seat.Hero, U->C.Team);
}

void UOtukenBotSubsystem::RemoveBot(int32 Index)
{
	Director.Forget(Index);
	if (TWeakObjectPtr<AOtukenCharacter>* C = Bots.Find(Index)) if (C->IsValid()) (*C)->Destroy();
	Bots.Remove(Index);
}
