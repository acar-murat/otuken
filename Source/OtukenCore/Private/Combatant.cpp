#include "Combatant.h"

namespace Otuken
{
	float FAbilityData::Get(const TCHAR* Key, float Fallback) const
	{
		float V;
		return TryGet(Key, V) ? V : Fallback;
	}

	bool FAbilityData::TryGet(const TCHAR* Key, float& OutValue) const
	{
		for (const FNamedValue& NV : Extra)
		{
			if (FCString::Strcmp(NV.Key, Key) == 0)
			{
				OutValue = NV.Value;
				return true;
			}
		}
		OutValue = 0.f;
		return false;
	}

	FCombatant::FCombatant()
	{
		for (float& G : GuiltyUntil) G = 0.f;
		ResetHitTable();
	}

	void FCombatant::ResetHitTable()
	{
		for (float& T : LastHitBy) T = -999.f;
	}

	void FCombatant::ApplyHero(const FHeroStats& Hero, const FAbilityData* PassiveData)
	{
		HeroKey = Hero.Key;
		MaxArmour = Hero.Armour;
		MaxShield = Hero.Shield;
		MaxHealth = Hero.TotalHealth - Hero.Armour - Hero.Shield;
		HeadshotMul = Hero.HeadshotMul > 0.f ? Hero.HeadshotMul : CombatRules::HeadshotMul;
		Passive = Hero.Passive;
		PassiveValue = PassiveData ? PassiveData->Value : 0.f;
		PassiveRange = PassiveData ? PassiveData->Range : 0.f;
		PassiveTime = PassiveData ? PassiveData->StatusTime : 0.f;
		Refill();
	}

	void FCombatant::Refill()
	{
		Health = MaxHealth;
		Armour = MaxArmour;
		Shield = MaxShield;
		Overhealth = 0.f;
		SinceAbsorb = 999.f;
	}

	void FCombatant::AddUlt(float Amount)
	{
		Ult += Amount;
		if (Ult > CombatRules::UltMax) Ult = CombatRules::UltMax;
		if (Ult < 0.f) Ult = 0.f;
	}

	float FCombatant::DistanceTo(const FCombatant& O) const
	{
		return CombatMath::Distance2D(X, Z, O.X, O.Z);
	}
}
