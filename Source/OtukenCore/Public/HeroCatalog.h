#pragma once

#include "CoreMinimal.h"
#include "HeroData.h"

namespace Otuken
{
	/** Keys for FAbilityData::Extra. Add new keys here, never inline strings elsewhere. */
	namespace AbilityKeys
	{
		inline constexpr const TCHAR* AimLift = TEXT("aimLift");
		inline constexpr const TCHAR* Count = TEXT("count");
		inline constexpr const TCHAR* Spread = TEXT("spread");
		inline constexpr const TCHAR* ZoneRadius = TEXT("zoneRadius");
		inline constexpr const TCHAR* ZoneLife = TEXT("zoneLife");
		inline constexpr const TCHAR* MaxActive = TEXT("maxActive");
		inline constexpr const TCHAR* DamagePerPulse = TEXT("damagePerPulse");
		inline constexpr const TCHAR* HealPerPulse = TEXT("healPerPulse");
		inline constexpr const TCHAR* ImpactHeal = TEXT("impactHeal");
		inline constexpr const TCHAR* ImpactHealRadius = TEXT("impactHealRadius");
		inline constexpr const TCHAR* FrontMul = TEXT("frontMul");
		inline constexpr const TCHAR* SpeedMul = TEXT("speedMul");
		inline constexpr const TCHAR* JumpUp = TEXT("jumpUp");
		inline constexpr const TCHAR* EndAfter = TEXT("endAfter");
		inline constexpr const TCHAR* LandRadius = TEXT("landRadius");
		inline constexpr const TCHAR* ContactPad = TEXT("contactPad");
		inline constexpr const TCHAR* Invuln = TEXT("invuln");
		inline constexpr const TCHAR* TrailInterval = TEXT("trailInterval");
		inline constexpr const TCHAR* TrailRadius = TEXT("trailRadius");
		inline constexpr const TCHAR* TrailLife = TEXT("trailLife");
		inline constexpr const TCHAR* TrailHaste = TEXT("trailHaste");
		inline constexpr const TCHAR* TrailHasteTime = TEXT("trailHasteTime");
		inline constexpr const TCHAR* DamageMul = TEXT("damageMul");
		inline constexpr const TCHAR* DamageMulFallen = TEXT("damageMulFallen");
		inline constexpr const TCHAR* Overhealth = TEXT("overhealth");
		inline constexpr const TCHAR* AllyRadius = TEXT("allyRadius");
		inline constexpr const TCHAR* FoeRadius = TEXT("foeRadius");
		inline constexpr const TCHAR* SummonCount = TEXT("summonCount");
		inline constexpr const TCHAR* SummonLife = TEXT("summonLife");
		inline constexpr const TCHAR* SummonAhead = TEXT("summonAhead");
		inline constexpr const TCHAR* SummonSpread = TEXT("summonSpread");
		inline constexpr const TCHAR* SummonSpeed = TEXT("summonSpeed");
		inline constexpr const TCHAR* SummonTurnRate = TEXT("summonTurnRate");
		inline constexpr const TCHAR* SummonHuntRange = TEXT("summonHuntRange");
		inline constexpr const TCHAR* SummonBite = TEXT("summonBite");
		inline constexpr const TCHAR* SummonBiteInterval = TEXT("summonBiteInterval");
		inline constexpr const TCHAR* SummonBitePad = TEXT("summonBitePad");
		inline constexpr const TCHAR* SearchRange = TEXT("searchRange");
		inline constexpr const TCHAR* FallbackRange = TEXT("fallbackRange");
		inline constexpr const TCHAR* FallbackAhead = TEXT("fallbackAhead");
		inline constexpr const TCHAR* FallbackHpFraction = TEXT("fallbackHpFraction");
		inline constexpr const TCHAR* ChargeMax = TEXT("chargeMax");
		inline constexpr const TCHAR* ChargeDelay = TEXT("chargeDelay");
		inline constexpr const TCHAR* ChargeTime = TEXT("chargeTime");
		inline constexpr const TCHAR* DownAimPitch = TEXT("downAimPitch");
		inline constexpr const TCHAR* DownAimSpeedMul = TEXT("downAimSpeedMul");
		inline constexpr const TCHAR* HomingRange = TEXT("homingRange");
		inline constexpr const TCHAR* HomingCone = TEXT("homingCone");
		inline constexpr const TCHAR* HomingRate = TEXT("homingRate");
		inline constexpr const TCHAR* TrenchHeight = TEXT("trenchHeight");
		inline constexpr const TCHAR* TrenchRadius = TEXT("trenchRadius");
		inline constexpr const TCHAR* TrenchStep = TEXT("trenchStep");
		inline constexpr const TCHAR* PullBeyond = TEXT("pullBeyond");
		inline constexpr const TCHAR* PullSpeed = TEXT("pullSpeed");
		inline constexpr const TCHAR* BreakRange = TEXT("breakRange");
		inline constexpr const TCHAR* ReviveRange = TEXT("reviveRange");
		inline constexpr const TCHAR* ReviveHealthFraction = TEXT("reviveHealthFraction");
		inline constexpr const TCHAR* ReviveOverhealth = TEXT("reviveOverhealth");
		inline constexpr const TCHAR* ReviveInvuln = TEXT("reviveInvuln");
		inline constexpr const TCHAR* HealRadius = TEXT("healRadius");
		inline constexpr const TCHAR* SelfFactor = TEXT("selfFactor");
		inline constexpr const TCHAR* CarryUp = TEXT("carryUp");
		inline constexpr const TCHAR* SpitAhead = TEXT("spitAhead");
		inline constexpr const TCHAR* SpitSpeed = TEXT("spitSpeed");
		inline constexpr const TCHAR* SpitUp = TEXT("spitUp");
		inline constexpr const TCHAR* SpitStun = TEXT("spitStun");
		inline constexpr const TCHAR* Crater = TEXT("crater");
		inline constexpr const TCHAR* LaunchUp = TEXT("launchUp");
		inline constexpr const TCHAR* Push = TEXT("push");
		inline constexpr const TCHAR* PushUp = TEXT("pushUp");
		inline constexpr const TCHAR* ThrowBack = TEXT("throwBack");
		inline constexpr const TCHAR* ThrowUp = TEXT("throwUp");
		inline constexpr const TCHAR* BotSight = TEXT("botSight");
		inline constexpr const TCHAR* PlayerMarkerRange = TEXT("playerMarkerRange");
		inline constexpr const TCHAR* AimRay = TEXT("aimRay");
		inline constexpr const TCHAR* FallTime = TEXT("fallTime");
		inline constexpr const TCHAR* Falloff = TEXT("falloff");
		inline constexpr const TCHAR* SlowRefresh = TEXT("slowRefresh");
		inline constexpr const TCHAR* NoHealRefresh = TEXT("noHealRefresh");
		inline constexpr const TCHAR* MinVelocity = TEXT("minVelocity");
		inline constexpr const TCHAR* Steerable = TEXT("steerable");
		inline constexpr const TCHAR* HealFraction = TEXT("healFraction");
		inline constexpr const TCHAR* NeedOverhealthBelow = TEXT("needOverhealthBelow");
		inline constexpr const TCHAR* HurtFraction = TEXT("hurtFraction");
	}

	/**
	 * The spec baseline for all 12 heroes, in code (metres, seconds, radians, already multiplied by M).
	 * Single source for the editor data-asset generator and for the automation tests.
	 */
	namespace HeroCatalog
	{
		inline constexpr float TankHp = 525.f, WolfHp = 262.f, ArcherHp = 225.f, HealerHp = 250.f;
		inline constexpr float TankSpeed = 2.775f, WolfSpeed = 3.885f, ArcherSpeed = 3.2375f, HealerSpeed = 3.367f;
		inline constexpr float TankRadius = 0.592f, WolfRadius = 0.4625f, ArcherRadius = 0.444f, HealerRadius = 0.444f;
		inline constexpr float HealerAura = 13.f;   // HP/s to allies; self gets half
		inline constexpr float AuraRadius = 3.145f; // 1.7 M
		/** Ammo [DECIDE]: a full magazine kills a same-kit target with room to spare, reload ~1.4-1.5 s. */
		inline constexpr int32 ArcherMagazine = 12, HealerMagazine = 20;
		inline constexpr float ArcherReload = 1.4f, HealerReload = 1.5f;

		/** All heroes in menu order: the 8 original, then Bozkurt, Ulgen, Sahmaran, Kara Kam. */
		OTUKENCORE_API const TArray<FHeroSpec>& All();
		OTUKENCORE_API const FHeroSpec* Get(const FString& Key);
		OTUKENCORE_API int32 IndexOf(const FString& Key);
		OTUKENCORE_API ERole RoleOf(EKit Kit);
	}
}
