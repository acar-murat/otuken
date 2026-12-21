// Status rules (docs/SPEC.md 3.8). Mirrors the Unity EditMode StatusSetTests.
#include "OtukenTestKit.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;

static constexpr float SEps = 1e-4f;

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_LongerTime, "Otuken.Core.StatusSet.GiveKeepsTheLongerTime", Otuken::Tests::Flags)
bool FOtkStatus_LongerTime::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Slow, 2.f, 0.4f);
	S.Give(EStatus::Slow, 0.3f, 0.45f);
	OTK_NEAR(TEXT("kept 2 s"), S.Time(EStatus::Slow), 2.f, SEps);
	S.Give(EStatus::Slow, 5.f);
	OTK_NEAR(TEXT("grew to 5 s"), S.Time(EStatus::Slow), 5.f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_ValueOverwrite, "Otuken.Core.StatusSet.GiveOverwritesTheValueEvenWhenTimeDoesNotGrow", Otuken::Tests::Flags)
bool FOtkStatus_ValueOverwrite::RunTest(const FString&)
{
	// Spec example: Pack haste 0.3 for 8 s, then Asena's trail haste 0.35 for 1.2 s.
	FStatusSet S;
	S.Give(EStatus::Haste, 8.f, 0.3f);
	S.Give(EStatus::Haste, 1.2f, 0.35f);
	OTK_NEAR(TEXT("time"), S.Time(EStatus::Haste), 8.f, SEps);
	OTK_NEAR(TEXT("value"), S.Value(EStatus::Haste), 0.35f, SEps);
	S.Tick(5.f);
	OTK_NEAR(TEXT("the stronger value lasts the whole 8 s"), S.Value(EStatus::Haste), 0.35f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_NoValueKeeps, "Otuken.Core.StatusSet.GiveWithoutValueKeepsTheStoredValue", Otuken::Tests::Flags)
bool FOtkStatus_NoValueKeeps::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Slow, 2.f, 0.4f);
	S.Give(EStatus::Slow, 3.f);
	OTK_NEAR(TEXT("value"), S.Value(EStatus::Slow), 0.4f, SEps);
	OTK_NEAR(TEXT("time"), S.Time(EStatus::Slow), 3.f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_ValueZero, "Otuken.Core.StatusSet.ValueIsZeroWhenNotActive", Otuken::Tests::Flags)
bool FOtkStatus_ValueZero::RunTest(const FString&)
{
	FStatusSet S;
	OTK_NEAR(TEXT("empty"), S.Value(EStatus::Haste), 0.f, SEps);
	S.Give(EStatus::Haste, 1.f, 0.3f);
	S.Tick(1.01f);
	TestFalse(TEXT("expired"), S.Has(EStatus::Haste));
	OTK_NEAR(TEXT("expired value"), S.Value(EStatus::Haste), 0.f, SEps);
	S.Give(EStatus::Haste, 1.f);
	OTK_NEAR(TEXT("an expired value is erased, not revived"), S.Value(EStatus::Haste), 0.f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_TickEnded, "Otuken.Core.StatusSet.TickReportsEndedStatusesOnce", Otuken::Tests::Flags)
bool FOtkStatus_TickEnded::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Blind, 2.f);
	S.Give(EStatus::Reveal, 4.f);
	TArray<EStatus> Ended;
	S.Tick(1.9f, &Ended);
	TestEqual(TEXT("none yet"), Ended.Num(), 0);
	S.Tick(0.2f, &Ended);
	TestTrue(TEXT("blind ended"), Ended.Num() == 1 && Ended[0] == EStatus::Blind);
	Ended.Reset();
	S.Tick(0.2f, &Ended);
	TestEqual(TEXT("reported once"), Ended.Num(), 0);
	S.Tick(2.f, &Ended);
	TestTrue(TEXT("reveal ended"), Ended.Num() == 1 && Ended[0] == EStatus::Reveal);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Set, "Otuken.Core.StatusSet.SetOverwritesTimeLikeEarthshakersStun", Otuken::Tests::Flags)
bool FOtkStatus_Set::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Stun, 0.8f); // Tiger's Leap: max-ed
	S.Set(EStatus::Stun, 1.6f);  // Earthshaker: set
	OTK_NEAR(TEXT("set"), S.Time(EStatus::Stun), 1.6f, SEps);
	S.Give(EStatus::Stun, 0.4f); // spat out: max-ed, keeps 1.6
	OTK_NEAR(TEXT("max keeps"), S.Time(EStatus::Stun), 1.6f, SEps);
	S.Set(EStatus::Stun, 0.5f);
	OTK_NEAR(TEXT("set lowers"), S.Time(EStatus::Stun), 0.5f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Remove, "Otuken.Core.StatusSet.RemoveAndClearAll", Otuken::Tests::Flags)
bool FOtkStatus_Remove::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Root, 1.5f);
	S.Give(EStatus::Burn, 3.f);
	S.Remove(EStatus::Root);
	TestFalse(TEXT("root removed"), S.Has(EStatus::Root));
	TestTrue(TEXT("burn kept"), S.Has(EStatus::Burn));
	S.ClearAll();
	TestFalse(TEXT("cleared"), S.Has(EStatus::Burn));
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Untouchable, "Otuken.Core.StatusSet.UntouchableIsInvulnHiddenUnderOrSwallowed", Otuken::Tests::Flags)
bool FOtkStatus_Untouchable::RunTest(const FString&)
{
	for (EStatus Id : { EStatus::Invuln, EStatus::Hidden, EStatus::Under, EStatus::Swallowed })
	{
		FStatusSet S;
		S.Give(Id, 1.f);
		TestTrue(*FString::Printf(TEXT("untouchable %d"), static_cast<int32>(Id)), S.IsUntouchable());
	}
	FStatusSet R;
	R.Give(EStatus::Riding, 2.5f);
	TestFalse(TEXT("riding Albasti is a ghost but not untouchable"), R.IsUntouchable());
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_CanAct, "Otuken.Core.StatusSet.CanActCanFireCanMove", Otuken::Tests::Flags)
bool FOtkStatus_CanAct::RunTest(const FString&)
{
	FStatusSet S;
	TestTrue(TEXT("free"), S.CanAct() && S.CanFire() && S.CanMove());

	S.Give(EStatus::Astray, 2.5f);
	TestTrue(TEXT("astray still allows skills and ult"), S.CanAct());
	TestFalse(TEXT("astray blocks fire and alt"), S.CanFire());
	S.ClearAll();

	S.Give(EStatus::Root, 1.5f);
	TestFalse(TEXT("root stops movement"), S.CanMove());
	TestTrue(TEXT("rooted units can still shoot and use abilities"), S.CanAct());
	S.ClearAll();

	for (EStatus Id : { EStatus::Stun, EStatus::Hidden, EStatus::Swallowed, EStatus::Pinned, EStatus::Riding, EStatus::Under })
	{
		FStatusSet T;
		T.Give(Id, 1.f);
		TestFalse(*FString::Printf(TEXT("cannot act %d"), static_cast<int32>(Id)), T.CanAct());
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Outgoing, "Otuken.Core.StatusSet.OutgoingMultiplierLament2ReplacesLamentNightmareStacks", Otuken::Tests::Flags)
bool FOtkStatus_Outgoing::RunTest(const FString&)
{
	FStatusSet S;
	S.Give(EStatus::Lament, 8.f);
	OTK_NEAR(TEXT("lament"), S.OutgoingMultiplier(), 1.25f, SEps);
	S.Give(EStatus::Lament2, 8.f);
	OTK_NEAR(TEXT("lament2"), S.OutgoingMultiplier(), 1.5f, SEps);
	S.Give(EStatus::Nightmare, 6.f);
	OTK_NEAR(TEXT("nightmare"), S.OutgoingMultiplier(), 1.5f * 0.7f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Speed, "Otuken.Core.StatusSet.SpeedFormula", Otuken::Tests::Flags)
bool FOtkStatus_Speed::RunTest(const FString&)
{
	FStatusSet S;
	OTK_NEAR(TEXT("tank"), MovementRules::Speed(HeroCatalog::TankSpeed, 1.f, S), 2.775f, SEps);
	S.Give(EStatus::FeltShield, 3.f);
	OTK_NEAR(TEXT("felt shield"), MovementRules::Speed(HeroCatalog::TankSpeed, 1.f, S), 2.775f * 0.6f, SEps);
	S.ClearAll();
	S.Give(EStatus::Haste, 8.f, 0.3f);
	S.Give(EStatus::Slow, 2.f, 0.4f);
	OTK_NEAR(TEXT("carrier, haste and slow"), MovementRules::Speed(HeroCatalog::WolfSpeed, 0.85f, S), 3.885f * 0.85f * 0.9f, SEps);
	S.ClearAll();
	S.Give(EStatus::Slow, 2.f, 0.9f);
	S.Give(EStatus::Pinned, 2.5f);
	OTK_NEAR(TEXT("never below 0.3 m/s"), MovementRules::Speed(HeroCatalog::TankSpeed, 1.f, S), 0.3f, SEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkStatus_Pulse, "Otuken.Core.StatusSet.PulseClockUnitWaitsZoneFiresAtOnce", Otuken::Tests::Flags)
bool FOtkStatus_Pulse::RunTest(const FString&)
{
	FPulseClock Unit(0.5f, false);
	TestEqual(TEXT("unit waits"), Unit.Step(0.25f), 0);
	TestEqual(TEXT("unit fires"), Unit.Step(0.25f), 1);
	FPulseClock Zone(0.5f, true);
	TestEqual(TEXT("zone fires at once"), Zone.Step(1.f / 60.f), 1);
	TestEqual(TEXT("two more"), Zone.Step(1.f), 2);
	return true;
}

#endif
