#include "OtukenGameMode.h"
#include "OtukenCharacter.h"
#include "OtukenGameState.h"
#include "OtukenMatchSubsystem.h"
#include "OtukenPlayerController.h"
#include "Kismet/GameplayStatics.h"
#include "OtukenWorldBuilder.h"
#include "MapCatalog.h"

using namespace Otuken;

AOtukenGameMode::AOtukenGameMode()
{
	DefaultPawnClass = AOtukenCharacter::StaticClass();
	PlayerControllerClass = AOtukenPlayerController::StaticClass();
	GameStateClass = AOtukenGameState::StaticClass();
}

EGameModeKind AOtukenGameMode::ParseMode(const FString& N)
{
	if (N == TEXT("control")) return EGameModeKind::Control;
	if (N == TEXT("ctf")) return EGameModeKind::Ctf;
	if (N == TEXT("escort")) return EGameModeKind::Escort;
	if (N == TEXT("ffa")) return EGameModeKind::Ffa;
	return EGameModeKind::Deathmatch;
}

void AOtukenGameMode::InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage)
{
	Super::InitGame(MapName, Options, ErrorMessage);
	ModeKind = ParseMode(UGameplayStatics::ParseOption(Options, TEXT("mode")).ToLower());
	// A level without a placed world builder (the boot map) gets one: ?map=<key>, else the mode's map.
	if (!AOtukenWorldBuilder::Get(this))
	{
		FString Map = UGameplayStatics::ParseOption(Options, TEXT("map")).ToLower();
		if (Map.IsEmpty() || MapCatalog::Get(Map).Key != Map) Map = MapCatalog::ForMode(ModeKind).Key;
		if (AOtukenWorldBuilder* B = GetWorld()->SpawnActorDeferred<AOtukenWorldBuilder>(AOtukenWorldBuilder::StaticClass(), FTransform::Identity))
		{
			B->DefaultMapKey = FName(*Map);
			B->FinishSpawning(FTransform::Identity);
		}
	}
	if (UOtukenMatchSubsystem* M = GetWorld()->GetSubsystem<UOtukenMatchSubsystem>())
	{
		M->StartMatch(ModeKind);
		if (M->GetSim()) M->GetSim()->bPractice = UGameplayStatics::HasOption(Options, TEXT("practice"));
	}
}

FString AOtukenGameMode::InitNewPlayer(APlayerController* PC, const FUniqueNetIdRepl& UniqueId, const FString& Options, const FString& Portal)
{
	const FString Hero = UGameplayStatics::ParseOption(Options, TEXT("hero")).ToLower();
	PickedHero.Add(PC, HeroCatalog::Get(Hero) ? Hero : FString(TEXT("alp")));
	return Super::InitNewPlayer(PC, UniqueId, Options, Portal);
}

void AOtukenGameMode::RestartPlayer(AController* NewPlayer)
{
	// The sim respawns units in place; a pawn is spawned once per player.
	if (!NewPlayer || NewPlayer->GetPawn()) return;
	UOtukenMatchSubsystem* M = GetWorld()->GetSubsystem<UOtukenMatchSubsystem>();
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	AOtukenCharacter* C = GetWorld()->SpawnActor<AOtukenCharacter>(DefaultPawnClass, FVector(0, 0, 300.f), FRotator::ZeroRotator, P);
	if (!C) return;
	NewPlayer->Possess(C);

	// Fill the smaller team; heroes are unique within a team [FIX 19.5.6].
	int32 Count[2] = { 0, 0 };
	FString Hero = PickedHero.FindRef(NewPlayer);
	if (Hero.IsEmpty()) Hero = TEXT("alp");
	FSimUnit* Clash = nullptr;
	if (M && M->GetSim())
		for (const TUniquePtr<FSimUnit>& U : M->GetSim()->Units) if (U->bActive && (U->C.Team == 0 || U->C.Team == 1)) ++Count[U->C.Team];
	const int32 Team = Count[1] < Count[0] ? 1 : 0;
	if (M && M->GetSim())
	{
		for (const TUniquePtr<FSimUnit>& U : M->GetSim()->Units) if (U->bActive && U->C.Team == Team && U->C.HeroKey == Hero) Clash = U.Get();
		if (Clash)
			for (const FHeroSpec& H : HeroCatalog::All())
			{
				bool bTaken = false;
				for (const TUniquePtr<FSimUnit>& U : M->GetSim()->Units) bTaken |= U->bActive && U->C.Team == Team && U->C.HeroKey == H.Stats.Key;
				if (!bTaken) { Hero = H.Stats.Key; break; }
			}
		M->AddCharacter(C, Hero, Team, true);
	}
}
