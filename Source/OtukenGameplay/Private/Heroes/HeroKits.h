// One kit class per hero (docs/SPEC.md 2.6). Each hero file defines its class and a Make<Hero>Kit() factory.
#pragma once

#include "OtukenSim.h"

namespace Otuken
{
#define OTK_KIT(Name) TUniquePtr<FHeroKit> Make##Name##Kit();
	OTK_KIT(Alp) OTK_KIT(Asena) OTK_KIT(Mergen) OTK_KIT(Umay) OTK_KIT(Tepegoz) OTK_KIT(Albasti)
	OTK_KIT(Sulmus) OTK_KIT(Erlik) OTK_KIT(Bozkurt) OTK_KIT(Ulgen) OTK_KIT(Sahmaran) OTK_KIT(Kam)
#undef OTK_KIT

	using St = EStatus;
	namespace AK = AbilityKeys;
}
