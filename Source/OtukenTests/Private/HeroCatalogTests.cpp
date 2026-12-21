// Health pools and cooldowns for all 12 heroes (docs/SPEC.md 2.4, 2.5, 20.2.7). Mirrors the Unity EditMode
// Pools_AreCarvedOutOfTheKitTotal and Cooldowns_MatchTheSpecTable_ForAll12 tests.
#include "OtukenTestKit.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;

static constexpr float CEps = 1e-3f;

namespace
{
	struct FPoolRow { const TCHAR* Key; float Health, Armour, Shield; };
	struct FCooldownRow { const TCHAR* Key; float Alt, Skill1, Skill2; };

	const FPoolRow GPools[] =
	{
		{ TEXT("alp"), 375, 150, 0 }, { TEXT("asena"), 262, 0, 0 }, { TEXT("mergen"), 225, 0, 0 }, { TEXT("umay"), 175, 0, 75 },
		{ TEXT("tepegoz"), 500, 200, 0 }, { TEXT("albasti"), 212, 0, 50 }, { TEXT("sulmus"), 150, 0, 75 }, { TEXT("erlik"), 175, 75, 0 },
		{ TEXT("bozkurt"), 262, 0, 0 }, { TEXT("ulgen"), 225, 0, 0 }, { TEXT("sahmaran"), 240, 0, 0 }, { TEXT("kam"), 260, 0, 0 },
	};

	const FCooldownRow GCooldowns[] =
	{
		{ TEXT("alp"), 4, 9, 8 }, { TEXT("asena"), 1.2f, 10, 7 }, { TEXT("mergen"), 10, 9, 8 }, { TEXT("umay"), 8, 10, 9 },
		{ TEXT("tepegoz"), 5, 12, 11 }, { TEXT("albasti"), 5, 10, 12 }, { TEXT("sulmus"), 7, 9, 9 }, { TEXT("erlik"), 4, 14, 12 },
		{ TEXT("bozkurt"), 8, 9, 12 }, { TEXT("ulgen"), 6, 12, 9 }, { TEXT("sahmaran"), 8, 12, 14 }, { TEXT("kam"), 9, 10, 12 },
	};
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkCatalog_Roster, "Otuken.Core.HeroCatalog.TwelveHeroesInMenuOrderWithSixSlots", Otuken::Tests::Flags)
bool FOtkCatalog_Roster::RunTest(const FString&)
{
	const TArray<FHeroSpec>& All = HeroCatalog::All();
	TestEqual(TEXT("12 heroes"), All.Num(), 12);
	const TCHAR* Order[] = { TEXT("alp"), TEXT("asena"), TEXT("mergen"), TEXT("umay"), TEXT("tepegoz"), TEXT("albasti"),
		TEXT("sulmus"), TEXT("erlik"), TEXT("bozkurt"), TEXT("ulgen"), TEXT("sahmaran"), TEXT("kam") };
	for (int32 I = 0; I < All.Num() && I < 12; ++I)
	{
		TestEqual(*FString::Printf(TEXT("order %d"), I), All[I].Stats.Key, FString(Order[I]));
		TestEqual(*FString::Printf(TEXT("index of %s"), Order[I]), HeroCatalog::IndexOf(Order[I]), I);
		for (int32 S = 0; S < static_cast<int32>(EAbilitySlot::Count); ++S)
		{
			TestTrue(*FString::Printf(TEXT("%s slot %d"), Order[I], S), All[I].Abilities[S].Slot == static_cast<EAbilitySlot>(S));
		}
		TestTrue(*FString::Printf(TEXT("%s passive shape"), Order[I]), All[I].Passive().Shape == EAbilityShape::Passive);
		TestTrue(*FString::Printf(TEXT("%s role from kit"), Order[I]), All[I].Stats.Role == HeroCatalog::RoleOf(All[I].Stats.Kit));
	}
	TestNull(TEXT("unknown hero"), HeroCatalog::Get(TEXT("nobody")));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkCatalog_Pools, "Otuken.Core.HeroCatalog.PoolsAreCarvedOutOfTheKitTotalForAll12", Otuken::Tests::Flags)
bool FOtkCatalog_Pools::RunTest(const FString&)
{
	TestEqual(TEXT("one row per hero"), static_cast<int32>(UE_ARRAY_COUNT(GPools)), HeroCatalog::All().Num());
	for (const FPoolRow& Row : GPools)
	{
		FUnits U;
		const FCombatant& C = U.Make(Row.Key, 0);
		OTK_NEAR(*FString::Printf(TEXT("%s health"), Row.Key), C.MaxHealth, Row.Health, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s armour"), Row.Key), C.MaxArmour, Row.Armour, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s shield"), Row.Key), C.MaxShield, Row.Shield, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s starts full"), Row.Key), C.Total(), C.TotalMax(), CEps);
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkCatalog_Cooldowns, "Otuken.Core.HeroCatalog.CooldownsMatchTheSpecTableForAll12", Otuken::Tests::Flags)
bool FOtkCatalog_Cooldowns::RunTest(const FString&)
{
	TestEqual(TEXT("one row per hero"), static_cast<int32>(UE_ARRAY_COUNT(GCooldowns)), HeroCatalog::All().Num());
	for (const FCooldownRow& Row : GCooldowns)
	{
		const FHeroSpec* H = HeroCatalog::Get(Row.Key);
		if (!TestNotNull(Row.Key, H)) continue;
		OTK_NEAR(*FString::Printf(TEXT("%s alt"), Row.Key), (*H)[EAbilitySlot::Alt].Cooldown, Row.Alt, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s skill"), Row.Key), (*H)[EAbilitySlot::Skill1].Cooldown, Row.Skill1, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s skill2"), Row.Key), (*H)[EAbilitySlot::Skill2].Cooldown, Row.Skill2, CEps);
		OTK_NEAR(*FString::Printf(TEXT("%s ult has no cooldown"), Row.Key), (*H)[EAbilitySlot::Ult].Cooldown, 0.f, CEps);
		TestTrue(*FString::Printf(TEXT("%s fire has a rate"), Row.Key), (*H)[EAbilitySlot::Fire].Cooldown > 0.f);
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkCatalog_Extras, "Otuken.Core.HeroCatalog.ExtraValuesAndKitNumbers", Otuken::Tests::Flags)
bool FOtkCatalog_Extras::RunTest(const FString&)
{
	const FHeroSpec& Asena = *HeroCatalog::Get(TEXT("asena"));
	OTK_NEAR(TEXT("wolf hunt range 9M"), Asena[EAbilitySlot::Ult].Get(AbilityKeys::SummonHuntRange), 16.65f, CEps);
	OTK_NEAR(TEXT("missing key falls back"), Asena[EAbilitySlot::Ult].Get(TEXT("nope"), -1.f), -1.f, CEps);
	OTK_NEAR(TEXT("bozkurt speed"), HeroCatalog::Get(TEXT("bozkurt"))->Stats.MoveSpeed, HeroCatalog::WolfSpeed * 1.05f, CEps);
	OTK_NEAR(TEXT("tepegoz headshot x3"), HeroCatalog::Get(TEXT("tepegoz"))->Stats.HeadshotMul, 3.f, CEps);
	OTK_NEAR(TEXT("arrow of tengri"), HeroCatalog::Get(TEXT("mergen"))->Abilities[4].Damage, 170.f, CEps);
	TestTrue(TEXT("turkish display names"), HeroCatalog::Get(TEXT("tepegoz"))->Stats.DisplayName == FString(TEXT("Tepegöz")));
	TestEqual(TEXT("41 bot names"), NameRules::BotNameCount(), 41);
	return true;
}

#endif
