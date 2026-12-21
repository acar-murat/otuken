// Damage pipeline, pools, healing, kills (docs/SPEC.md 3.3-3.7). Mirrors the Unity EditMode DamagePipelineTests.
#include "OtukenTestKit.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;

static constexpr float Eps = 1e-3f;

// ---- gates ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_NoFriendlyFire, "Otuken.Core.DamagePipeline.NoFriendlyFireNoSelfDamageNoDamageToDead", Otuken::Tests::Flags)
bool FOtkDamage_NoFriendlyFire::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("asena"), 0);
	FCombatant& B = U.Make(TEXT("mergen"), 0, 5.f);
	TestEqual(TEXT("ally"), I(DamagePipeline::Apply(&A, B, FromBehind(50), Now).Outcome), I(EDamageOutcome::SameTeam));
	TestEqual(TEXT("self"), I(DamagePipeline::Apply(&A, A, FromBehind(50), Now).Outcome), I(EDamageOutcome::SameTeam));
	FCombatant& Foe = U.Make(TEXT("mergen"), 1, 5.f);
	Foe.bAlive = false;
	TestEqual(TEXT("dead"), I(DamagePipeline::Apply(&A, Foe, FromBehind(50), Now).Outcome), I(EDamageOutcome::TargetDead));
	OTK_NEAR(TEXT("ally untouched"), B.Health, 225.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Untouchable, "Otuken.Core.DamagePipeline.UntouchableBlocksAllButPureButStampsHitTime", Otuken::Tests::Flags)
bool FOtkDamage_Untouchable::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("tepegoz"), 0);
	FCombatant& T = U.Make(TEXT("mergen"), 1, 5.f);
	T.Status.Give(EStatus::Swallowed, 2.f);
	FDamageResult R = DamagePipeline::Apply(&A, T, FromBehind(30), Now);
	TestEqual(TEXT("blocked"), I(R.Outcome), I(EDamageOutcome::Untouchable));
	OTK_NEAR(TEXT("hit time stamped"), T.LastHitBy[A.Index], Now, Eps);
	R = DamagePipeline::Apply(&A, T, FromBehind(15, EDamageFlags::Pure), Now);
	TestEqual(TEXT("pure lands"), I(R.Outcome), I(EDamageOutcome::Applied));
	OTK_NEAR(TEXT("health"), T.Health, 210.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_PerisRing, "Otuken.Core.DamagePipeline.PerisRingOnlyHeadshotsHurtAndCountTriple", Otuken::Tests::Flags)
bool FOtkDamage_PerisRing::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("mergen"), 0);
	FCombatant& T = U.Make(TEXT("tepegoz"), 1, 5.f);
	T.Status.Give(EStatus::Ring, 5.f);
	TestEqual(TEXT("body blocked"), I(DamagePipeline::Apply(&A, T, FromBehind(30), Now).Outcome), I(EDamageOutcome::RingBlocked));
	const FDamageResult R = DamagePipeline::Apply(&A, T, FromBehind(30, EDamageFlags::Headshot), Now);
	TestEqual(TEXT("headshot lands"), I(R.Outcome), I(EDamageOutcome::Applied));
	OTK_NEAR(TEXT("x3"), R.Amount, 90.f, Eps);
	OTK_NEAR(TEXT("armour takes 70% of 90"), R.FromArmour, 63.f, Eps);
	OTK_NEAR(TEXT("armour left"), T.Armour, 137.f, Eps);
	OTK_NEAR(TEXT("health"), T.Health, 500.f, Eps);
	return true;
}

// ---- multipliers ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Headshot, "Otuken.Core.DamagePipeline.HeadshotIs1Point5AndBotDifficultyScales", Otuken::Tests::Flags)
bool FOtkDamage_Headshot::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("mergen"), 0);
	A.DamageMul = FBotProfile::For(EDifficulty::Easy).DamageMul;
	FCombatant& T = U.Make(TEXT("asena"), 1, 5.f);
	const FDamageResult R = DamagePipeline::Apply(&A, T, FromBehind(30, EDamageFlags::Headshot), Now);
	OTK_NEAR(TEXT("amount"), R.Amount, 30.f * 0.55f * 1.5f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_LamentOrder, "Otuken.Core.DamagePipeline.LamentLament2NightmareMarkInOrder", Otuken::Tests::Flags)
bool FOtkDamage_LamentOrder::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("asena"), 0);
	FCombatant& T = U.Make(TEXT("mergen"), 1, 5.f);
	A.Status.Give(EStatus::Lament, 8.f);
	A.Status.Give(EStatus::Nightmare, 6.f);
	T.Status.Give(EStatus::Mark, 6.f);
	OTK_NEAR(TEXT("lament"), DamagePipeline::Apply(&A, T, FromBehind(20), Now).Amount, 20.f * 1.25f * 0.7f * 1.25f, Eps);
	A.Status.Give(EStatus::Lament2, 8.f);
	OTK_NEAR(TEXT("Lament2 replaces Lament"), DamagePipeline::Apply(&A, T, FromBehind(20), Now).Amount, 20.f * 1.5f * 0.7f * 1.25f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_SeventhFloor, "Otuken.Core.DamagePipeline.SeventhFloorOnlyMoreThanOneMetreAbove", Otuken::Tests::Flags)
bool FOtkDamage_SeventhFloor::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("mergen"), 0, 0.f, 0.f, 1.f);
	FCombatant& T = U.Make(TEXT("asena"), 1, 5.f);
	OTK_NEAR(TEXT("exactly 1 m is not enough"), DamagePipeline::Apply(&A, T, FromBehind(30), Now).Amount, 30.f, Eps);
	A.Y = 1.01f;
	OTK_NEAR(TEXT("x1.2"), DamagePipeline::Apply(&A, T, FromBehind(30), Now).Amount, 36.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Guilt, "Otuken.Core.DamagePipeline.GuiltAgainstUnitsThatKilledHerTeam", Otuken::Tests::Flags)
bool FOtkDamage_Guilt::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("albasti"), 1);
	FCombatant& T = U.Make(TEXT("mergen"), 0, 5.f);
	OTK_NEAR(TEXT("innocent"), DamagePipeline::Apply(&A, T, FromBehind(24), Now).Amount, 24.f, Eps);
	T.GuiltyUntil[1] = Now + 12.f;
	OTK_NEAR(TEXT("guilty"), DamagePipeline::Apply(&A, T, FromBehind(24), Now).Amount, 24.f * 1.3f, Eps);
	OTK_NEAR(TEXT("guilt has run out"), DamagePipeline::Apply(&A, T, FromBehind(24), Now + 12.f).Amount, 24.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Front, "Otuken.Core.DamagePipeline.BraveManAndFeltShieldOnlyFromTheFront", Otuken::Tests::Flags)
bool FOtkDamage_Front::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("asena"), 1, 0.f);
	FCombatant& Alp = U.Make(TEXT("alp"), 0, 5.f);
	Alp.Yaw = MatchRules::SpawnYaw(1); // facing -X, toward the attacker
	OTK_NEAR(TEXT("brave man"), DamagePipeline::Apply(&A, Alp, FromBehind(100), Now).Amount, 100.f * 0.75f, Eps);
	Alp.Status.Give(EStatus::FeltShield, 3.f);
	OTK_NEAR(TEXT("felt shield"), DamagePipeline::Apply(&A, Alp, FromBehind(100), Now).Amount, 100.f * 0.75f * 0.15f, Eps);
	Alp.Yaw = MatchRules::SpawnYaw(0); // back to the attacker
	OTK_NEAR(TEXT("from behind"), DamagePipeline::Apply(&A, Alp, FromBehind(100), Now).Amount, 100.f, Eps);
	Alp.Yaw = MatchRules::SpawnYaw(1) + 1.2f;
	OTK_NEAR(TEXT("1.2 rad still front"), DamagePipeline::Apply(&A, Alp, FromBehind(100), Now).Amount, 100.f * 0.75f * 0.15f, Eps);
	Alp.Yaw = MatchRules::SpawnYaw(1) + 1.3f;
	OTK_NEAR(TEXT("1.3 rad is not"), DamagePipeline::Apply(&A, Alp, FromBehind(100), Now).Amount, 100.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_NewPassives, "Otuken.Core.DamagePipeline.NewHeroPassivesPackSenseSeatOfTheSkyVenom", Otuken::Tests::Flags)
bool FOtkDamage_NewPassives::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Boz = U.Make(TEXT("bozkurt"), 0);
	FCombatant& T = U.Make(TEXT("mergen"), 1, 5.f);
	T.Yaw = MatchRules::SpawnYaw(0);
	OTK_NEAR(TEXT("unrevealed"), DamagePipeline::Apply(&Boz, T, FromBehind(21), Now).Amount, 21.f, Eps);
	T.Status.Give(EStatus::Reveal, 5.f);
	OTK_NEAR(TEXT("pack sense"), DamagePipeline::Apply(&Boz, T, FromBehind(21), Now).Amount, 21.f * 1.15f, Eps);

	FCombatant& Ulgen = U.Make(TEXT("ulgen"), 0, 5.f, 0.f, 1.5f);
	FCombatant& Low = U.Make(TEXT("sulmus"), 1, 0.f);
	OTK_NEAR(TEXT("seat of the sky"), DamagePipeline::Apply(&Low, Ulgen, FromBehind(30), Now).Amount, 30.f * 0.85f, Eps);
	Ulgen.Y = 1.f;
	OTK_NEAR(TEXT("not high enough"), DamagePipeline::Apply(&Low, Ulgen, FromBehind(30), Now).Amount, 30.f, Eps);

	FCombatant& Sah = U.Make(TEXT("sahmaran"), 1);
	FCombatant& V = U.Make(TEXT("asena"), 0, 5.f);
	DamagePipeline::Apply(&Sah, V, FromBehind(24), Now);
	OTK_NEAR(TEXT("venom noheal"), V.Status.Time(EStatus::NoHeal), 1.f, Eps);
	return true;
}

// ---- pools ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_PoolOrder, "Otuken.Core.DamagePipeline.PoolsOverhealthThenShieldThenHealth", Otuken::Tests::Flags)
bool FOtkDamage_PoolOrder::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("asena"), 0);
	FCombatant& Umay = U.Make(TEXT("umay"), 1, 5.f);
	Umay.Yaw = MatchRules::SpawnYaw(0);
	Umay.Overhealth = 20.f;
	const FDamageResult R = DamagePipeline::Apply(&A, Umay, FromBehind(100), Now);
	OTK_NEAR(TEXT("overhealth"), R.FromOverhealth, 20.f, Eps);
	OTK_NEAR(TEXT("shield"), R.FromShield, 75.f, Eps);
	OTK_NEAR(TEXT("health lost"), R.HealthLost, 5.f, Eps);
	OTK_NEAR(TEXT("health"), Umay.Health, 170.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Armour, "Otuken.Core.DamagePipeline.ArmourTakes70PercentSpillConvertedBack", Otuken::Tests::Flags)
bool FOtkDamage_Armour::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("mergen"), 1);
	FCombatant& Alp = U.Make(TEXT("alp"), 0, 5.f); // facing +X: back to the attacker
	FDamageResult R = DamagePipeline::Apply(&A, Alp, FromBehind(100), Now);
	OTK_NEAR(TEXT("from armour"), R.FromArmour, 70.f, Eps);
	OTK_NEAR(TEXT("no health lost"), R.HealthLost, 0.f, Eps);
	OTK_NEAR(TEXT("armour left"), Alp.Armour, 80.f, Eps);

	R = DamagePipeline::Apply(&A, Alp, FromBehind(300), Now);
	OTK_NEAR(TEXT("rest of armour"), R.FromArmour, 80.f, Eps);
	OTK_NEAR(TEXT("spill at full value"), R.HealthLost, (300.f * 0.7f - 80.f) / 0.7f, Eps);
	OTK_NEAR(TEXT("armour gone"), Alp.Armour, 0.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_ShieldDelay, "Otuken.Core.DamagePipeline.EveryAbsorbResetsShieldRegenDelay", Otuken::Tests::Flags)
bool FOtkDamage_ShieldDelay::RunTest(const FString&)
{
	FUnits U;
	FCombatant& A = U.Make(TEXT("asena"), 0);
	FCombatant& T = U.Make(TEXT("albasti"), 1, 5.f);
	T.Yaw = MatchRules::SpawnYaw(0);
	DamagePipeline::Apply(&A, T, FromBehind(30), Now);
	OTK_NEAR(TEXT("shield hit"), T.Shield, 20.f, Eps);
	PoolRules::Tick(T, 2.9f);
	OTK_NEAR(TEXT("no regen before 3 s"), T.Shield, 20.f, Eps);
	DamagePipeline::Apply(&A, T, FromBehind(5), Now); // fully absorbed, still resets
	PoolRules::Tick(T, 2.9f);
	OTK_NEAR(TEXT("reset"), T.Shield, 15.f, Eps);
	PoolRules::Tick(T, 0.2f);
	OTK_NEAR(TEXT("regen 35/s"), T.Shield, 15.f + 35.f * 0.2f, Eps);
	PoolRules::Tick(T, 10.f);
	OTK_NEAR(TEXT("capped"), T.Shield, 50.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_OverhealthDecay, "Otuken.Core.DamagePipeline.OverhealthDecaysThreePerSecond", Otuken::Tests::Flags)
bool FOtkDamage_OverhealthDecay::RunTest(const FString&)
{
	FUnits U;
	FCombatant& C = U.Make(TEXT("alp"), 0);
	HealRules::GrantOverhealth(C, 75.f);
	PoolRules::Tick(C, 2.f);
	OTK_NEAR(TEXT("decay"), C.Overhealth, 69.f, Eps);
	HealRules::GrantOverhealth(C, 50.f);
	OTK_NEAR(TEXT("raised to at least, never lowered"), C.Overhealth, 69.f, Eps);
	return true;
}

// ---- Sole Survivor ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_SoleSurvivor, "Otuken.Core.DamagePipeline.SoleSurvivorSavesAllyWithin12mOncePerLife", Otuken::Tests::Flags)
bool FOtkDamage_SoleSurvivor::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Foe = U.Make(TEXT("tepegoz"), 1, 0.f);
	FCombatant& Asena = U.Make(TEXT("asena"), 0, 15.f);
	FCombatant& Ally = U.Make(TEXT("mergen"), 0, 5.f);
	Ally.Yaw = MatchRules::SpawnYaw(0);
	FCombatant* All[] = { &Foe, &Asena, &Ally };
	const FRosterSaveLocator Saver(All);

	FDamageResult R = DamagePipeline::Apply(&Foe, Ally, FromBehind(500), Now, &Saver);
	TestTrue(TEXT("saved"), R.bSaved);
	TestFalse(TEXT("not killed"), R.bKilled);
	OTK_NEAR(TEXT("1 health"), Ally.Health, 1.f, Eps);
	OTK_NEAR(TEXT("0.5 s invuln"), Ally.Status.Time(EStatus::Invuln), 0.5f, Eps);
	TestTrue(TEXT("save used"), Asena.bSaveUsed);

	Ally.Status.Remove(EStatus::Invuln);
	R = DamagePipeline::Apply(&Foe, Ally, FromBehind(500), Now, &Saver);
	TestTrue(TEXT("the save is used up"), R.bKilled);

	KillRules::Respawn(Asena);
	TestFalse(TEXT("resets when Asena respawns"), Asena.bSaveUsed);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_SoleSurvivorLimits, "Otuken.Core.DamagePipeline.SoleSurvivorNotBeyond12mNotAsenaHerself", Otuken::Tests::Flags)
bool FOtkDamage_SoleSurvivorLimits::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Foe = U.Make(TEXT("tepegoz"), 1, 0.f);
	FCombatant& Asena = U.Make(TEXT("asena"), 0, 18.f);
	FCombatant& Ally = U.Make(TEXT("mergen"), 0, 5.f);
	FCombatant* All[] = { &Foe, &Asena, &Ally };
	const FRosterSaveLocator Far(All);
	FDamageResult R = DamagePipeline::Apply(&Foe, Ally, FromBehind(500), Now, &Far);
	TestTrue(TEXT("13 m away"), R.bKilled);

	FCombatant& Asena2 = U.Make(TEXT("asena"), 0, 5.f);
	Asena2.Yaw = MatchRules::SpawnYaw(0);
	FCombatant* All3[] = { &Foe, &Asena2 };
	const FRosterSaveLocator Self(All3);
	R = DamagePipeline::Apply(&Foe, Asena2, FromBehind(500), Now, &Self);
	TestTrue(TEXT("she cannot save herself"), R.bKilled);
	return true;
}

// ---- ult charge ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_UltCharge, "Otuken.Core.DamagePipeline.UltChargeDamageOver6IncludesAbsorbedTempterDrains3", Otuken::Tests::Flags)
bool FOtkDamage_UltCharge::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Sul = U.Make(TEXT("sulmus"), 1);
	FCombatant& Alp = U.Make(TEXT("alp"), 0, 5.f);
	Alp.Ult = 2.f;
	const FDamageResult R = DamagePipeline::Apply(&Sul, Alp, FromBehind(30), Now);
	OTK_NEAR(TEXT("all absorbed"), R.HealthLost, 0.f, Eps);
	OTK_NEAR(TEXT("pool-absorbed damage still charges"), Sul.Ult, 30.f / 6.f, Eps);
	OTK_NEAR(TEXT("dealt"), Sul.Dealt, 30.f, Eps);
	OTK_NEAR(TEXT("drained 3, floored at 0"), Alp.Ult, 0.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_UltPassive, "Otuken.Core.DamagePipeline.UltChargePassiveAndCap", Otuken::Tests::Flags)
bool FOtkDamage_UltPassive::RunTest(const FString&)
{
	FUnits U;
	FCombatant& C = U.Make(TEXT("umay"), 0);
	PoolRules::Tick(C, 10.f);
	OTK_NEAR(TEXT("0.9/s"), C.Ult, 9.f, Eps);
	C.AddUlt(500.f);
	OTK_NEAR(TEXT("cap"), C.Ult, 100.f, Eps);
	C.bAlive = false;
	C.Ult = 50.f;
	PoolRules::Tick(C, 10.f);
	OTK_NEAR(TEXT("only builds while alive"), C.Ult, 50.f, Eps);
	return true;
}

// ---- healing ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_HealOrder, "Otuken.Core.DamagePipeline.HealHealthThenArmourThenShieldNoOverhealthUltOver5", Otuken::Tests::Flags)
bool FOtkDamage_HealOrder::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Erlik = U.Make(TEXT("erlik"), 1);
	Erlik.Health = 100.f;
	Erlik.Armour = 50.f;
	FCombatant& Healer = U.Make(TEXT("kam"), 1);
	const float Got = HealRules::Apply(&Healer, Erlik, 200.f);
	OTK_NEAR(TEXT("healed"), Got, 75.f + 25.f, Eps);
	OTK_NEAR(TEXT("health"), Erlik.Health, 175.f, Eps);
	OTK_NEAR(TEXT("armour"), Erlik.Armour, 75.f, Eps);
	OTK_NEAR(TEXT("no overhealth"), Erlik.Overhealth, 0.f, Eps);
	OTK_NEAR(TEXT("ult /5"), Healer.Ult, 100.f / 5.f, Eps);
	OTK_NEAR(TEXT("healed stat"), Healer.Healed, 100.f, Eps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_HealBlocked, "Otuken.Core.DamagePipeline.HealBlockedByNoHealAndOnDeadKitsGiveNoUlt", Otuken::Tests::Flags)
bool FOtkDamage_HealBlocked::RunTest(const FString&)
{
	FUnits U;
	FCombatant& T = U.Make(TEXT("mergen"), 0);
	T.Health = 100.f;
	T.Status.Give(EStatus::NoHeal, 0.6f);
	OTK_NEAR(TEXT("noheal"), HealRules::Apply(nullptr, T, 75.f), 0.f, Eps);
	TestFalse(TEXT("noheal unit does not take a kit [FIX 19.4.7]"), MatchRules::HealthKits::Wants(T));
	T.Status.ClearAll();
	TestTrue(TEXT("hurt unit wants a kit"), MatchRules::HealthKits::Wants(T));
	OTK_NEAR(TEXT("kit heal"), HealRules::Apply(nullptr, T, 75.f), 75.f, Eps);
	T.bAlive = false;
	OTK_NEAR(TEXT("dead"), HealRules::Apply(nullptr, T, 75.f), 0.f, Eps);
	return true;
}

// ---- kills ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Kill, "Otuken.Core.DamagePipeline.KillCreditGuiltTributeRespawnAndAssists", Otuken::Tests::Flags)
bool FOtkDamage_Kill::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Killer = U.Make(TEXT("albasti"), 1, 0.f);
	FCombatant& Erlik = U.Make(TEXT("erlik"), 1, 10.f);
	FCombatant& Victim = U.Make(TEXT("mergen"), 0, 5.f);
	FCombatant& Human = U.Make(TEXT("ulgen"), 1, -20.f);
	Human.bIsHuman = true;
	Victim.LastHitBy[Human.Index] = Now - 7.f;
	FCombatant* All[] = { &Killer, &Erlik, &Victim, &Human };

	const FKillResult R = KillRules::Apply(Victim, &Killer, Now, All);
	TestFalse(TEXT("dead"), Victim.bAlive);
	TestEqual(TEXT("deaths"), Victim.Deaths, 1);
	OTK_NEAR(TEXT("bot respawn"), Victim.RespawnTimer, MatchRules::RespawnBot, Eps);
	TestEqual(TEXT("kills"), Killer.Kills, 1);
	OTK_NEAR(TEXT("kill ult"), Killer.Ult, 10.f, Eps);
	OTK_NEAR(TEXT("guilty"), Killer.GuiltyUntil[0], Now + 12.f, Eps);
	OTK_NEAR(TEXT("Tribute within 15 m"), Erlik.Ult, 8.f, Eps);
	TestEqual(TEXT("one assist"), R.Assists.Num(), 1);
	if (R.Assists.Num() == 1) TestEqual(TEXT("human assists"), R.Assists[0], Human.Index);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_LamentFallen, "Otuken.Core.DamagePipeline.KillAlpFallsDuringLamentAlliesGetLament2", Otuken::Tests::Flags)
bool FOtkDamage_LamentFallen::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Alp = U.Make(TEXT("alp"), 0, 0.f);
	FCombatant& Ally = U.Make(TEXT("asena"), 0, 3.f);
	FCombatant& Foe = U.Make(TEXT("tepegoz"), 1, 2.f);
	Alp.Status.Give(EStatus::LamentSource, 8.f);
	Alp.Status.Give(EStatus::Lament, 8.f);
	Ally.Status.Give(EStatus::Lament, 8.f);
	Ally.Status.Tick(3.f);
	FCombatant* All[] = { &Alp, &Ally, &Foe };
	const FKillResult R = KillRules::Apply(Alp, &Foe, Now, All);
	TestTrue(TEXT("lament fallen"), R.bLamentFallen);
	OTK_NEAR(TEXT("lament2 time"), Ally.Status.Time(EStatus::Lament2), 5.f, Eps);
	OTK_NEAR(TEXT("x1.5"), Ally.Status.OutgoingMultiplier(), 1.5f, Eps);
	TestFalse(TEXT("the victim's statuses are cleared"), Alp.Status.Has(EStatus::Lament));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Respawn, "Otuken.Core.DamagePipeline.RespawnRefillsAndProtectsHeroChangeResetsUlt", Otuken::Tests::Flags)
bool FOtkDamage_Respawn::RunTest(const FString&)
{
	FUnits U;
	FCombatant& C = U.Make(TEXT("umay"), 0);
	C.bIsHuman = true;
	FCombatant* All[] = { &C };
	KillRules::Apply(C, nullptr, Now, All);
	OTK_NEAR(TEXT("human respawn"), C.RespawnTimer, MatchRules::RespawnHuman, Eps);
	C.Ult = 60.f;
	KillRules::Respawn(C);
	TestTrue(TEXT("alive"), C.bAlive);
	OTK_NEAR(TEXT("health"), C.Health, 175.f, Eps);
	OTK_NEAR(TEXT("shield"), C.Shield, 75.f, Eps);
	OTK_NEAR(TEXT("spawn protection"), C.Status.Time(EStatus::Invuln), 1.5f, Eps);
	OTK_NEAR(TEXT("charge survives death"), C.Ult, 60.f, Eps);
	const FHeroSpec* Tep = HeroCatalog::Get(TEXT("tepegoz"));
	KillRules::ChangeHero(C, Tep->Stats, &Tep->Passive());
	OTK_NEAR(TEXT("ult reset"), C.Ult, 0.f, Eps);
	OTK_NEAR(TEXT("giant headshot"), C.HeadshotMul, 3.f, Eps);
	return true;
}

// ---- control point, movement, feel ----

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_ControlPoint, "Otuken.Core.MatchRules.ControlPointCaptureContestAndCap", Otuken::Tests::Flags)
bool FOtkDamage_ControlPoint::RunTest(const FString&)
{
	FControlPoint P;
	for (int32 Tick = 0; Tick < 300; ++Tick) P.Step(1.f / 60.f, 1, 0); // 5 s at 22/s
	TestEqual(TEXT("owner"), P.Owner, 0);
	P.Step(1.f, 1, 1);
	TestTrue(TEXT("contested"), P.IsContested());
	P.Score[0] = 98.9f;
	P.Step(1.f, 1, 1);
	OTK_NEAR(TEXT("capped at 99 while an enemy stands on the point"), P.Score[0], 99.f, Eps);
	TestEqual(TEXT("running"), P.Winner, -2);
	P.Step(1.f, 1, 0);
	TestEqual(TEXT("won"), P.Winner, 0);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Jump, "Otuken.Core.Movement.JumpApexAndAirtimeAt60Hz", Otuken::Tests::Flags)
bool FOtkDamage_Jump::RunTest(const FString&)
{
	float Y = 0.f, VY = WorldConst::JumpSpeed, Apex = 0.f, T = 0.f;
	for (int32 Guard = 0; Guard < 1000; ++Guard)
	{
		MovementRules::StepVertical(Y, VY, WorldConst::SimulationDt);
		T += WorldConst::SimulationDt;
		if (Y > Apex) Apex = Y;
		if (Y <= 0.f) break;
	}
	OTK_NEAR(TEXT("apex"), Apex, 1.17f, 0.02f);
	OTK_NEAR(TEXT("airtime"), T, 0.63f, 0.02f);
	OTK_NEAR(TEXT("gravity scale for the CMC"), Units::GravityScale, WorldConst::Gravity / 9.8f, 0.001f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_Hitstop, "Otuken.Core.Feel.HitstopMeleeAndUltOnlyCapped", Otuken::Tests::Flags)
bool FOtkDamage_Hitstop::RunTest(const FString&)
{
	OTK_NEAR(TEXT("none"), FHitEvent::HitstopFor(false, false, false, true), 0.f, Eps);
	OTK_NEAR(TEXT("never on projectiles"), FHitEvent::HitstopFor(true, false, false, true), 0.f, Eps);
	OTK_NEAR(TEXT("light"), FHitEvent::HitstopFor(true, false, false, false), 0.05f, Eps);
	OTK_NEAR(TEXT("heavy"), FHitEvent::HitstopFor(true, false, true, false), 0.09f, Eps);
	TestTrue(TEXT("cap"), FHitEvent::HitstopFor(false, true, true, false) <= FeelDefaults::HitstopCap);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_VenomAbsorbed, "Otuken.Core.DamagePipeline.VenomNoHealGivenEvenWhenPoolsAbsorb", Otuken::Tests::Flags)
bool FOtkDamage_VenomAbsorbed::RunTest(const FString&)
{
	FUnits U;
	FCombatant& Sah = U.Make(TEXT("sahmaran"), 1);
	FCombatant& Alp = U.Make(TEXT("alp"), 0, 5.f);
	const FDamageResult R = DamagePipeline::Apply(&Sah, Alp, FromBehind(24), Now);
	OTK_NEAR(TEXT("absorbed"), R.HealthLost, 0.f, Eps);
	TestTrue(TEXT("noheal"), Alp.Status.Has(EStatus::NoHeal));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkDamage_VenomSpit, "Otuken.Core.HeroCatalog.VenomSpitIsOwnKindWithGravity6", Otuken::Tests::Flags)
bool FOtkDamage_VenomSpit::RunTest(const FString&)
{
	OTK_NEAR(TEXT("venom spit gravity"), CombatRules::GravityFor(EProjectileKind::VenomSpit), 6.f, Eps);
	OTK_NEAR(TEXT("stone unchanged"), CombatRules::GravityFor(EProjectileKind::Stone), 3.f, Eps);
	const FAbilityData& Spit = (*HeroCatalog::Get(TEXT("sahmaran")))[EAbilitySlot::Alt];
	TestTrue(TEXT("kind"), Spit.Projectile == EProjectileKind::VenomSpit);
	OTK_NEAR(TEXT("gravity"), Spit.Gravity, 6.f, Eps);
	return true;
}

#endif
