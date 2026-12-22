// Bots (SPEC 5, 7.1) and movement guards (SPEC 4.2.3-4.2.5).
#include "OtukenTestKit.h"
#include "OtukenSim.h"
#include "OtukenModes.h"
#include "OtukenMoveGuard.h"
#include "OtukenBotBrain.h"
#include "OtukenFeel.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;
using namespace Otuken::Bots;

namespace
{
	constexpr float Dt = WorldConst::SimulationDt;

	/** A kinematic body that walks by its unit's command (eased velocity, flat ground), like the CMC does. */
	struct FWalkBody final : ISimBody
	{
		FVector P = FVector::ZeroVector, V = FVector::ZeroVector;
		float Speed = 3.f; bool bCan = true, bReverse = false, bDash = false; FVector DashDir = FVector::ForwardVector; float DashSpeed = 0.f;
		virtual FVector GetPos() const override { return P; }
		virtual FVector GetVel() const override { return V; }
		virtual bool IsGrounded() const override { return true; }
		virtual void Teleport(const FVector& In) override { P = In; }
		virtual void SetVelocity(const FVector& In) override { V = In; }
		virtual void AddVelocity(const FVector& In) override { V += In; }
		virtual void SetMoveState(float S, bool bC, bool bR, const FVector&) override { Speed = S; bCan = bC; bReverse = bR; }
		virtual void SetDash(bool bOn, const FVector& D, float S, bool) override { bDash = bOn; DashDir = D; DashSpeed = S; }
		virtual void SetGhost(bool, bool) override {}
		virtual void SetCarried(bool) override {}
		void Walk(const FSimCommand& C, float R)
		{
			FVector2D Wish(0, 0);
			if (bCan)
			{
				const FVector2D F(FMath::Cos(C.Yaw), FMath::Sin(C.Yaw)), Rt(-FMath::Sin(C.Yaw), FMath::Cos(C.Yaw));
				Wish = (F * C.MoveY + Rt * C.MoveX).GetClampedToMaxSize(1.f) * (bReverse ? -1.f : 1.f);
			}
			FVector2D Vel = bDash ? FVector2D(DashDir.X, DashDir.Y) * DashSpeed : MoveModel::EaseVelocity(FVector2D(V.X, V.Y), Wish * Speed, Dt);
			V = FVector(Vel.X, Vel.Y, 0.f);
			const FVector2D Np = MoveGuard::ClampToField(FVector2D(P.X, P.Y) + Vel * Dt, R);
			P = FVector(Np.X, Np.Y, 0.f);
		}
	};

	struct FBotMatch
	{
		FOtukenSim Sim;
		FDirector Dir;
		TArray<TUniquePtr<FWalkBody>> Bodies;
		explicit FBotMatch(EGameModeKind Mode, bool bHuman)
		{
			Sim.StartMatch(Mode);
			if (bHuman) Add(TEXT("alp"), 0, true, EDifficulty::Normal);
			FRandomStream R(7);
			for (const FSeat& S : PlanFill(Sim, Mode, EDifficulty::Normal, R)) Add(*S.Hero, FMath::Max(S.Team, 0), false, S.Difficulty);
			Sim.OnBeforeStep = [this](FOtukenSim& S, float D) { Dir.Step(S, D); };
		}
		FSimUnit& Add(const TCHAR* Hero, int32 Team, bool bHuman, EDifficulty D)
		{
			FWalkBody* B = Bodies.Add_GetRef(MakeUnique<FWalkBody>()).Get();
			FSimUnit& U = Sim.AddUnit(Hero, Team, B, bHuman, !bHuman);
			if (!bHuman) Dir.Adopt(U, D);
			return U;
		}
		void Run(float Seconds)
		{
			for (int32 I = 0, N = FMath::RoundToInt(Seconds / Dt); I < N && !(Sim.Mode && Sim.Mode->IsOver()); ++I)
			{
				Sim.Step(Dt);
				for (int32 K = 0; K < Bodies.Num(); ++K) if (FSimUnit* U = Sim.UnitAt(K)) Bodies[K]->Walk(U->Cmd, U->Radius());
			}
		}
		float Dealt() const { float D = 0.f; for (const TUniquePtr<FSimUnit>& U : Sim.Units) D += U->C.Dealt; return D; }
	};
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Profiles, "Otuken.AI.Difficulty.Profiles", Otuken::Tests::Flags)
bool FOtkAI_Profiles::RunTest(const FString&)
{
	TestEqual(TEXT("parse easy"), static_cast<int32>(ParseDifficulty(TEXT("Kolay"))), static_cast<int32>(EDifficulty::Easy));
	TestEqual(TEXT("parse hard"), static_cast<int32>(ParseDifficulty(TEXT("hard"))), static_cast<int32>(EDifficulty::Hard));
	TestEqual(TEXT("unknown -> normal"), static_cast<int32>(ParseDifficulty(TEXT("x"))), static_cast<int32>(EDifficulty::Normal));
	FOtukenSim Sim; Sim.StartMatch(EGameModeKind::Deathmatch);
	FWalkBody B; FSimUnit& U = Sim.AddUnit(TEXT("alp"), 1, &B, false, true);
	FDirector D; D.Adopt(U, EDifficulty::Easy);
	OTK_NEAR(TEXT("easy damage x0.55"), U.C.DamageMul, 0.55f, 1e-4f);
	OTK_NEAR(TEXT("easy reaction 0.7"), D.States[U.Index()].Profile.Reaction, 0.7f, 1e-4f);
	D.Adopt(U, EDifficulty::Ally);
	OTK_NEAR(TEXT("ally jitter 0.13"), D.States[U.Index()].Profile.AimJitter, 0.13f, 1e-4f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Fill, "Otuken.AI.Roster.FillsEveryMode", Otuken::Tests::Flags)
bool FOtkAI_Fill::RunTest(const FString&)
{
	for (EGameModeKind M : { EGameModeKind::Control, EGameModeKind::Ctf, EGameModeKind::Escort, EGameModeKind::Deathmatch, EGameModeKind::Ffa })
	{
		FBotMatch X(M, true);
		const int32 Want = M == EGameModeKind::Ffa ? MatchRules::Ffa::Size : 2 * MatchRules::TeamSize;
		TestEqual(TEXT("seats filled"), X.Sim.Units.Num(), Want);
		TSet<FString> Seen[2]; TSet<FString> All;
		for (const TUniquePtr<FSimUnit>& U : X.Sim.Units)
		{
			if (M == EGameModeKind::Ffa) { TestFalse(TEXT("FFA heroes unique"), All.Contains(U->C.HeroKey)); All.Add(U->C.HeroKey); continue; }
			TestFalse(TEXT("heroes unique within a team"), Seen[U->C.Team].Contains(U->C.HeroKey));
			Seen[U->C.Team].Add(U->C.HeroKey);
			if (U->bBot && U->C.Team == 0) OTK_NEAR(TEXT("ally profile on the human's team"), U->C.DamageMul, 0.8f, 1e-4f);
		}
		if (M != EGameModeKind::Ffa) { TestEqual(TEXT("5 per side"), Seen[0].Num(), 5); TestEqual(TEXT("5 per side"), Seen[1].Num(), 5); }
		FRandomStream R(1);
		TestEqual(TEXT("full roster needs no more"), PlanFill(X.Sim, M, EDifficulty::Normal, R).Num(), 0);
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Fires, "Otuken.AI.Brain.TargetsAimsAndFiresAfterReaction", Otuken::Tests::Flags)
bool FOtkAI_Fires::RunTest(const FString&)
{
	FOtukenSim Sim; Sim.StartMatch(EGameModeKind::Deathmatch); Sim.Kits.Reset();
	FWalkBody BB, FB;
	FSimUnit& Bot = Sim.AddUnit(TEXT("mergen"), 0, &BB, false, true);
	FSimUnit& Foe = Sim.AddUnit(TEXT("alp"), 1, &FB, true);
	BB.P = FVector(0, 0, 0); FB.P = FVector(0, 8.f, 0); Bot.Sync(); Foe.Sync();
	FDirector D; D.Adopt(Bot, EDifficulty::Hard);
	FBotState& S = D.States[Bot.Index()];
	Think(Sim, Bot, S, 0.05f, nullptr);
	TestEqual(TEXT("picks the visible foe"), S.Target, Foe.Index());
	TestFalse(TEXT("no fire before reaction"), Bot.Cmd.Has(ECommandButtons::Fire));
	OTK_NEAR(TEXT("aims along +Y"), FMath::Abs(FMath::FindDeltaAngleRadians(Bot.Cmd.Yaw, HALF_PI)), 0.f, 0.1f);
	for (int32 I = 0; I < 6; ++I) Think(Sim, Bot, S, 0.05f, nullptr);
	TestTrue(TEXT("fires after reaction"), Bot.Cmd.Has(ECommandButtons::Fire));
	FB.P = FVector(0, 30.f, 0); Foe.Sync(); S.ThinkT = 0.f;
	Think(Sim, Bot, S, 0.05f, nullptr);
	TestEqual(TEXT("out of sight range: no target"), S.Target, -1);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Retreat, "Otuken.AI.Brain.RetreatsWhenLow", Otuken::Tests::Flags)
bool FOtkAI_Retreat::RunTest(const FString&)
{
	FOtukenSim Sim; Sim.StartMatch(EGameModeKind::Deathmatch); Sim.Kits.Reset();
	FWalkBody BB;
	FSimUnit& Bot = Sim.AddUnit(TEXT("mergen"), 0, &BB, false, true);
	BB.P = FVector(0, 0, 0); Bot.Sync();
	Bot.C.Health = Bot.C.MaxHealth * 0.1f; Bot.C.Armour = 0.f; Bot.C.Shield = 0.f;
	FDirector D; D.Adopt(Bot, EDifficulty::Normal);
	Think(Sim, Bot, D.States[Bot.Index()], 0.05f, nullptr);
	const FVector2D Home(MatchRules::SpawnZ, MatchRules::SpawnX[0]);
	const FVector2D Mv = D.States[Bot.Index()].Move;
	TestTrue(TEXT("heads home below 28%"), FVector2D::DotProduct(Mv, Home.GetSafeNormal()) > 0.9f);
	// A ready kit within 9 m wins over home.
	Sim.Kits.Add({ FVector(5.f, 0.f, 0.f), false });
	Think(Sim, Bot, D.States[Bot.Index()], 0.05f, nullptr);
	TestTrue(TEXT("goes to the kit"), D.States[Bot.Index()].Move.X > 0.9f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Abilities, "Otuken.AI.Brain.AbilityRules", Otuken::Tests::Flags)
bool FOtkAI_Abilities::RunTest(const FString&)
{
	FOtukenSim Sim; Sim.StartMatch(EGameModeKind::Deathmatch); Sim.Kits.Reset();
	FWalkBody B0, B1, B2;
	FSimUnit& Tep = Sim.AddUnit(TEXT("tepegoz"), 0, &B0, false, true);
	FSimUnit& F1 = Sim.AddUnit(TEXT("alp"), 1, &B1, true);
	FSimUnit& F2 = Sim.AddUnit(TEXT("asena"), 1, &B2, true);
	B0.P = FVector(0, 0, 0); B1.P = FVector(2, 0, 0); B2.P = FVector(0, 2, 0);
	for (FSimUnit* U : { &Tep, &F1, &F2 }) U->Sync();
	for (float& C : Tep.Cd) C = 0.f;
	Tep.C.Ult = 0.f;
	FChoice C = ChooseAbilities(Sim, Tep, &F1, 2.f, true, 1.f, 0.4f);
	TestFalse(TEXT("no ult without charge"), C.bUlt);
	TestTrue(TEXT("alt when ready and close"), C.bAlt);
	TestTrue(TEXT("skill2 within 3.6 m"), C.bSkill2);
	Tep.C.Ult = CombatRules::UltMax;
	TestTrue(TEXT("ult with two foes within 4.255 m"), ChooseAbilities(Sim, Tep, &F1, 2.f, true, 1.f, 0.4f).bUlt);
	B2.P = FVector(0, 10, 0); F2.Sync();
	TestFalse(TEXT("one foe at full HP: no ult"), ChooseAbilities(Sim, Tep, &F1, 2.f, true, 1.f, 0.4f).bUlt);
	Tep.Cd[1] = 5.f;
	TestFalse(TEXT("cooldown blocks alt"), ChooseAbilities(Sim, Tep, &F1, 2.f, true, 1.f, 0.4f).bAlt);
	// Every hero has rules (none silent with a ready target in reach and full charge).
	for (const FHeroSpec& H : HeroCatalog::All())
	{
		FOtukenSim S2; S2.StartMatch(EGameModeKind::Deathmatch);
		FWalkBody X0, X1;
		FSimUnit& U = S2.AddUnit(H.Stats.Key, 0, &X0, false, true);
		FSimUnit& T = S2.AddUnit(TEXT("mergen"), 1, &X1, true);
		X0.P = FVector(0, 0, 0); X1.P = FVector(3.f, 0, 0); U.Sync(); T.Sync();
		for (float& Cd : U.Cd) Cd = 0.f;
		U.C.Health = U.C.MaxHealth * 0.2f; U.C.Armour = U.C.Shield = 0.f;
		const FChoice Any = ChooseAbilities(S2, U, &T, 3.f, true, 2.f, 0.4f);
		TestTrue(*FString::Printf(TEXT("%s uses something"), *H.Stats.Key), Any.bAlt || Any.bSkill1 || Any.bSkill2);
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Goals, "Otuken.AI.Goals.PerMode", Otuken::Tests::Flags)
bool FOtkAI_Goals::RunTest(const FString&)
{
	{
		FBotMatch X(EGameModeKind::Control, false);
		const FVector G = GoalFor(X.Sim, *X.Sim.Units[0], FVector2D(1.f, -1.f));
		OTK_NEAR(TEXT("control: point + offset"), FVector2D(G.X, G.Y).Size(), FMath::Sqrt(2.f), 1e-3f);
	}
	{
		FBotMatch X(EGameModeKind::Deathmatch, false);
		const FSimUnit& U = *X.Sim.Units[0];
		const FVector G = GoalFor(X.Sim, U, FVector2D::ZeroVector);
		OTK_NEAR(TEXT("tdm: 35% toward the enemy spawn"), G.Y, MatchRules::SpawnX[U.C.Team == 1 ? 0 : 1] * 0.35f, 1e-3f);
	}
	{
		FBotMatch X(EGameModeKind::Escort, false);
		const FEscortMode* E = static_cast<const FEscortMode*>(X.Sim.Mode.Get());
		for (const TUniquePtr<FSimUnit>& U : X.Sim.Units)
		{
			const FVector G = GoalFor(X.Sim, *U, FVector2D::ZeroVector);
			const float D = FVector::Dist2D(G, E->CartPos());
			if (U->C.Team == 0) OTK_NEAR(TEXT("attackers on the cart"), D, 0.f, 1e-3f);
			else OTK_NEAR(TEXT("defenders 3.5 m ahead"), D, 3.5f, 0.05f);
		}
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAI_Offline, "Otuken.AI.Match.OfflineFiveVFiveEveryMode", Otuken::Tests::Flags)
bool FOtkAI_Offline::RunTest(const FString&)
{
	for (EGameModeKind M : { EGameModeKind::Control, EGameModeKind::Ctf, EGameModeKind::Escort, EGameModeKind::Deathmatch, EGameModeKind::Ffa })
	{
		FBotMatch X(M, false);
		X.Run(90.f);
		const FString Name = FString::Printf(TEXT("mode %d"), static_cast<int32>(M));
		TestTrue(Name + TEXT(": bots fight"), X.Dealt() > 0.f);
		float Abil = 0.f;
		for (const TUniquePtr<FSimUnit>& U : X.Sim.Units) Abil += U->C.Kills + U->C.Deaths;
		TestTrue(Name + TEXT(": someone dies"), Abil > 0.f);
		if (M == EGameModeKind::Control)
		{
			const FControlMode* C = static_cast<const FControlMode*>(X.Sim.Mode.Get());
			TestTrue(TEXT("control: point taken"), C->Point.Owner >= 0 || FMath::Abs(C->Point.Progress) > 0.f);
		}
		if (M == EGameModeKind::Escort)
			TestTrue(TEXT("escort: cart moved"), static_cast<const FEscortMode*>(X.Sim.Mode.Get())->Cart.Dist > 0.f);
	}
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMove_Guards, "Otuken.Gameplay.Movement.Guards", Otuken::Tests::Flags)
bool FOtkMove_Guards::RunTest(const FString&)
{
	// Field clamp: sim X = rule z in [-36 + r, 36 - r], sim Y = rule x in [-56 + r, 56 - r].
	const FVector2D C = MoveGuard::ClampToField(FVector2D(50.f, -70.f), 0.5f);
	OTK_NEAR(TEXT("clamp z"), C.X, 35.5f, 1e-4f);
	OTK_NEAR(TEXT("clamp x"), C.Y, -55.5f, 1e-4f);
	TestTrue(TEXT("inside untouched"), MoveGuard::ClampToField(FVector2D(3.f, 4.f), 0.5f).Equals(FVector2D(3.f, 4.f)));
	// Anti-sink: only when more than 0.35 m under.
	float Z = 0.f;
	TestFalse(TEXT("0.3 m under is fine"), MoveGuard::AntiSink(-0.3f, 0.f, Z));
	TestTrue(TEXT("0.4 m under is lifted"), MoveGuard::AntiSink(-0.4f, 0.f, Z));
	OTK_NEAR(TEXT("put on top + 0.1"), Z, 0.1f, 1e-4f);
	// Escape hop: 0.6 s pushing while stuck 0.4 m+ under the base ground, then a 0.6 s rest.
	MoveGuard::FHop H;
	int32 Hops = 0, FirstAt = -1;
	for (int32 I = 0; I < 150; ++I) if (H.Step(5.f, 0.5f, -0.6f, 0.f, true, Dt)) { ++Hops; if (FirstAt < 0) FirstAt = I; }
	TestTrue(TEXT("hops after 0.6 s"), FirstAt >= 35 && FirstAt <= 37);
	TestEqual(TEXT("rests 0.6 s between hops (2.5 s -> 2 hops)"), Hops, 2);
	MoveGuard::FHop H2;
	bool bAny = false;
	for (int32 I = 0; I < 120; ++I) bAny |= H2.Step(5.f, 0.5f, -0.2f, 0.f, true, Dt);
	TestFalse(TEXT("not low enough: no hop (a hill, not a crater)"), bAny);
	MoveGuard::FHop H3;
	bAny = false;
	for (int32 I = 0; I < 120; ++I) bAny |= H3.Step(5.f, 3.f, -0.6f, 0.f, true, Dt);
	TestFalse(TEXT("moving fine: no hop"), bAny);
	OTK_NEAR(TEXT("hop 1.2 x jump"), MoveGuard::HopUp, 1.2f * MoveModel::JumpZVelocityCm / 100.f, 1e-4f);
	return true;
}

#endif
