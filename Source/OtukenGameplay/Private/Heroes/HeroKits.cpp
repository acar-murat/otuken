#include "HeroKits.h"

namespace Otuken
{
	TUniquePtr<FHeroKit> FHeroKit::Make(const FString& Key)
	{
		if (Key == TEXT("asena")) return MakeAsenaKit();
		if (Key == TEXT("mergen")) return MakeMergenKit();
		if (Key == TEXT("umay")) return MakeUmayKit();
		if (Key == TEXT("tepegoz")) return MakeTepegozKit();
		if (Key == TEXT("albasti")) return MakeAlbastiKit();
		if (Key == TEXT("sulmus")) return MakeSulmusKit();
		if (Key == TEXT("erlik")) return MakeErlikKit();
		if (Key == TEXT("bozkurt")) return MakeBozkurtKit();
		if (Key == TEXT("ulgen")) return MakeUlgenKit();
		if (Key == TEXT("sahmaran")) return MakeSahmaranKit();
		if (Key == TEXT("kam")) return MakeKamKit();
		return MakeAlpKit();
	}
}
