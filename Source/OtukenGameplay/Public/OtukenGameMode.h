// Host-only match setup. URL options: ?mode=control|ctf|escort|deathmatch|ffa  ?hero=<key>  ?practice
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "OtukenCore.h"
#include "OtukenGameMode.generated.h"

UCLASS()
class OTUKENGAMEPLAY_API AOtukenGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	AOtukenGameMode();

	virtual void InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage) override;
	virtual FString InitNewPlayer(APlayerController* NewPlayerController, const FUniqueNetIdRepl& UniqueId, const FString& Options, const FString& Portal) override;
	virtual void RestartPlayer(AController* NewPlayer) override;

	static Otuken::EGameModeKind ParseMode(const FString& Name);

private:
	Otuken::EGameModeKind ModeKind = Otuken::EGameModeKind::Deathmatch;
	TMap<TWeakObjectPtr<AController>, FString> PickedHero;
};
