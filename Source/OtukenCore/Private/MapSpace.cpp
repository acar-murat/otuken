#include "MapSpace.h"

namespace Otuken::MapSpace
{
	FVector ToUE(float RuleX, float RuleZ, float RuleY)
	{
		return FVector(RuleZ * CmPerMetre, RuleX * CmPerMetre, RuleY * CmPerMetre);
	}

	void FromUE(const FVector& P, float& OutRuleX, float& OutRuleZ, float& OutRuleY)
	{
		OutRuleX = static_cast<float>(P.Y) / CmPerMetre;
		OutRuleZ = static_cast<float>(P.X) / CmPerMetre;
		OutRuleY = static_cast<float>(P.Z) / CmPerMetre;
	}

	void FromUE(const FVector& P, float& OutRuleX, float& OutRuleZ)
	{
		float Unused;
		FromUE(P, OutRuleX, OutRuleZ, Unused);
	}

	float YawFromRuleDir(float RuleDirDeg)
	{
		return 90.f - RuleDirDeg;
	}
}
