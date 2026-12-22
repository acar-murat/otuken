// Boot flow: the startup map (/Engine/Maps/Entry) opens the front end; START reopens it with the bot-match mode.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "OtukenGameMode.h"
#include "OtukenBootGameModes.generated.h"

UCLASS()
class OTUKENAPP_API AOtukenFrontendGameMode : public AGameModeBase
{
	GENERATED_BODY()
public:
	AOtukenFrontendGameMode();
};

/** Offline bot match with the HUD. URL: ?mode= ?map= ?hero= ?difficulty= */
UCLASS()
class OTUKENAPP_API AOtukenBotMatchGameMode : public AOtukenGameMode
{
	GENERATED_BODY()
public:
	AOtukenBotMatchGameMode();
};
