#include "OtukenBootGameModes.h"
#include "OtukenHUD.h"
#include "GameFramework/SpectatorPawn.h"

AOtukenFrontendGameMode::AOtukenFrontendGameMode()
{
	DefaultPawnClass = ASpectatorPawn::StaticClass();
	PlayerControllerClass = AOtukenMenuPlayerController::StaticClass();
}

AOtukenBotMatchGameMode::AOtukenBotMatchGameMode()
{
	HUDClass = AOtukenHUD::StaticClass();
}
