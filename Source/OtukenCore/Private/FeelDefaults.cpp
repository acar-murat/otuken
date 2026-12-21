#include "FeelDefaults.h"
#include "DamagePipeline.h"

namespace Otuken
{
	EHitKind FHitEvent::KindOf(const FDamageResult& R, bool bHeadshot, bool bOverTime)
	{
		if (R.bKilled) return EHitKind::Kill;
		if (bOverTime) return EHitKind::OverTime;
		if (bHeadshot) return EHitKind::Headshot;
		return R.HealthLost <= 0.f ? EHitKind::Absorbed : EHitKind::Body;
	}

	float FHitEvent::HitstopFor(bool bMelee, bool bUlt, bool bHeavy, bool bProjectile)
	{
		if (bProjectile || (!bMelee && !bUlt)) return 0.f;
		const float T = bHeavy || bUlt ? FeelDefaults::HitstopHeavy : FeelDefaults::HitstopLight;
		return T > FeelDefaults::HitstopCap ? FeelDefaults::HitstopCap : T;
	}
}
