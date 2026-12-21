// Gameplay logic: movement numbers vs Godot, camera rig and feel, mode rules, kit cooldown/charge/ammo flow.
#include "OtukenTestKit.h"
#include "OtukenSim.h"
#include "OtukenModes.h"
#include "OtukenFeel.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;

namespace
{
	constexpr float GEps = 1e-3f;
	constexpr float Dt = WorldConst::SimulationDt;

	struct FTestBody final : ISimBody
	{
		FVector P = FVector::ZeroVector, V = FVector::ZeroVector;
		bool bDash = false;
		virtual FVector GetPos() const override { return P; }
		virtual FVector GetVel() const override { return V; }
		virtual bool IsGrounded() const override { return true; }
		virtual void Teleport(const FVector& In) override { P = In; }
		virtual void SetVelocity(const FVector& In) override { V = In; }
		virtual void AddVelocity(const FVector& In) override { V += In; }
		virtual void SetMoveState(float, bool, bool, const FVector&) override {}
		virtual void SetDash(bool bOn, const FVector&, float, bool) override { bDash = bOn; }
		virtual void SetGhost(bool, bool) override {}
		virtual void SetCarried(bool) override {}
	};

	/** A deathmatch on flat ground with no world; units placed by hand, facing +X. */
	struct FFixture
	{
		FOtukenSim Sim;
		TArray<TUniquePtr<FTestBody>> Bodies;
		FFixture() { Sim.StartMatch(EGameModeKind::Deathmatch); Sim.Kits.Reset(); }
		FSimUnit& Add(const TCHAR* Hero, int32 Team, float X, float Y = 0.f)
		{
			FTestBody* B = Bodies.Add_GetRef(MakeUnique<FTestBody>()).Get();
			FSimUnit& U = Sim.AddUnit(Hero, Team, B, true);
			B->P = FVector(X, Y, 0.f);
			U.Cmd.Yaw = U.Yaw = Team == 0 ? 0.f : PI;
			U.Sync();
			return U;
		}
		void Run(float Seconds) { for (int32 I = 0, N = FMath::RoundToInt(Seconds / Dt); I < N; ++I) Sim.Step(Dt); }
	};
}

// ---- movement and feel -------------------------------------------------------------------------------------------

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMove_Numbers, "Otuken.Gameplay.Movement.GodotNumbers", Otuken::Tests::Flags)
bool FOtkMove_Numbers::RunTest(const FString&)
{
	OTK_NEAR(TEXT("gravity 24 m/s^2"), 9.8f * Units::GravityScale, 24.f, 0.01f);
	OTK_NEAR(TEXT("jump 750 cm/s"), MoveModel::JumpZVelocityCm, 750.f, GEps);
	OTK_NEAR(TEXT("apex ~1.17 m"), MoveModel::ApexFor(Units::GravityScale), 1.17f, 0.01f);
	OTK_NEAR(TEXT("air time ~0.63 s"), MoveModel::AirTimeFor(Units::GravityScale), 0.625f, 0.01f);
	OTK_NEAR(TEXT("capsule half height"), MoveModel::CapsuleHalfHeightCm, 100.f, GEps);
	OTK_NEAR(TEXT("eye above centre"), MoveModel::EyeAboveCentreCm, 62.f, GEps);
	// vel += (target - vel) * min(1, dt * 12): one 60 Hz step reaches 20%, 30 steps 99.88%.
	FVector2D V = MoveModel::EaseVelocity(FVector2D::ZeroVector, FVector2D(HeroCatalog::WolfSpeed, 0.f), Dt);
	OTK_NEAR(TEXT("first step"), V.X, HeroCatalog::WolfSpeed * 0.2f, GEps);
	for (int32 I = 1; I < 30; ++I) V = MoveModel::EaseVelocity(V, FVector2D(HeroCatalog::WolfSpeed, 0.f), Dt);
	OTK_NEAR(TEXT("half a second"), V.X / HeroCatalog::WolfSpeed, 1.f - FMath::Pow(0.8f, 30.f), GEps);
	OTK_NEAR(TEXT("coyote 0.1 s"), FeelDefaults::CoyoteTime, 0.1f, GEps);
	OTK_NEAR(TEXT("jump buffer 0.12 s"), FeelDefaults::InputBuffer, 0.12f, GEps);
	OTK_NEAR(TEXT("mouse rate"), MoveModel::MouseRadPerCount, 0.0024f, 1e-6f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkCamera_Rig, "Otuken.Gameplay.Camera.ModeAndShoulder", Otuken::Tests::Flags)
bool FOtkCamera_Rig::RunTest(const FString&)
{
	FCameraRig R;
	TestFalse(TEXT("PC default first person"), R.bThirdPerson);
	TestTrue(TEXT("FPS shows the viewmodel"), R.ShowsViewmodel(true));
	TestFalse(TEXT("FPS hides own body"), R.ShowsOwnBody());
	R.Toggle();
	TestTrue(TEXT("third person"), R.bThirdPerson);
	TestFalse(TEXT("TPS: no viewmodel"), R.ShowsViewmodel(true));
	TestTrue(TEXT("TPS: body visible"), R.ShowsOwnBody());
	OTK_NEAR(TEXT("back 2.775 m"), R.ArmLengthCm(), 277.5f, 0.01f);
	OTK_NEAR(TEXT("right 0.666 m"), R.SocketOffsetCm().Y, 66.6f, 0.01f);
	OTK_NEAR(TEXT("up 0.259 m"), R.SocketOffsetCm().Z, 25.9f, 0.01f);
	R.SwapShoulder();
	OTK_NEAR(TEXT("left shoulder"), R.SocketOffsetCm().Y, -66.6f, 0.01f);
	OTK_NEAR(TEXT("snap in"), FCameraRig::StepDistance(2.775f, 1.f, Dt), 1.f, GEps);
	OTK_NEAR(TEXT("never under 0.3"), FCameraRig::StepDistance(2.775f, 0.1f, Dt), 0.3f, GEps);
	TestTrue(TEXT("eases out"), FCameraRig::StepDistance(1.f, 2.775f, Dt) > 1.f && FCameraRig::StepDistance(1.f, 2.775f, Dt) < 1.2f);
	float Yaw, Pitch;
	FCameraRig::AimAt(FVector::ZeroVector, FVector(0, 100, 100), Yaw, Pitch);
	OTK_NEAR(TEXT("aim yaw"), Yaw, PI * 0.5f, GEps);
	OTK_NEAR(TEXT("aim pitch"), Pitch, PI * 0.25f, GEps);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkFeel_View, "Otuken.Gameplay.Camera.KickShakeFov", Otuken::Tests::Flags)
bool FOtkFeel_View::RunTest(const FString&)
{
	FViewFeel F;
	F.OnShot(false);
	OTK_NEAR(TEXT("kick"), F.Kick, 1.f, GEps);
	OTK_NEAR(TEXT("kick pushes back 6 cm"), F.ViewmodelOffset(false).X, -6.f, GEps);
	F.Tick(0.0625f, 0.f);
	OTK_NEAR(TEXT("kick decays at 8/s"), F.Kick, 0.5f, GEps);
	F.OnShot(true);
	OTK_NEAR(TEXT("melee swing"), F.Swing, 1.f, GEps);
	F.AddTrauma(0.15f);
	OTK_NEAR(TEXT("shake = trauma^2"), F.Shake(), 0.0225f, GEps);
	F.OnFovKick(FeelDefaults::FovKickUlt);
	F.OnFovKick(20.f);
	OTK_NEAR(TEXT("FOV kick capped at +8"), F.VerticalFov(), FeelDefaults::FovBase + FeelDefaults::FovKickMax, GEps);
	F.Tick(0.21f, 0.f);
	OTK_NEAR(TEXT("back in 0.2 s"), F.VerticalFov(), FeelDefaults::FovBase, GEps);
	OTK_NEAR(TEXT("72 vertical at 16:9"), FViewFeel::HorizontalFov(72.f, 16.f / 9.f), 104.5f, 0.2f);
	return true;
}

// ---- modes -------------------------------------------------------------------------------------------------------

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMode_KillRace, "Otuken.Gameplay.Modes.KillRace", Otuken::Tests::Flags)
bool FOtkMode_KillRace::RunTest(const FString&)
{
	TestEqual(TEXT("TDM 30 wins"), KillRace::Decide({ 30, 12 }, 30, false), 0);
	TestEqual(TEXT("running"), KillRace::Decide({ 29, 12 }, 30, false), -2);
	TestEqual(TEXT("timeout more kills"), KillRace::Decide({ 3, 12 }, 30, true), 1);
	TestEqual(TEXT("timeout tie draws"), KillRace::Decide({ 12, 12 }, 30, true), -1);
	TestEqual(TEXT("FFA tie at 20 keeps going"), KillRace::Decide({ 20, 4, 20, 1 }, 20, false), -2);
	TestEqual(TEXT("FFA unique leader"), KillRace::Decide({ 20, 4, 19, 1 }, 20, false), 0);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMode_Escort, "Otuken.Gameplay.Modes.Escort", Otuken::Tests::Flags)
bool FOtkMode_Escort::RunTest(const FString&)
{
	FEscortCart C;
	float Tm = 0.f;
	for (int32 I = 0; I < 60 * 40; ++I) { Tm += Dt; C.Step(Dt, Tm, 3, 0); }
	OTK_NEAR(TEXT("1.25 m/s with 3"), C.Dist, 50.f, 0.05f);
	TestEqual(TEXT("first checkpoint at 30%"), C.Reached, 1);
	OTK_NEAR(TEXT("+90 s"), C.Deadline, 240.f + 90.f, GEps);
	const float D = C.Dist;
	for (int32 I = 0; I < 60; ++I) { Tm += Dt; C.Step(Dt, Tm, 2, 1); }
	OTK_NEAR(TEXT("a defender stops it"), C.Dist, D, GEps);
	for (int32 I = 0; I < 60 * 30; ++I) { Tm += Dt; C.Step(Dt, Tm, 0, 0); }
	TestTrue(TEXT("rolls back after 10 s"), C.Dist < D);
	TestTrue(TEXT("never past the checkpoint"), C.Dist >= C.LastCheckpoint() - GEps);
	FEscortCart T; T.Deadline = 1.f;
	T.Step(Dt, 1.f, 1, 0);
	TestTrue(TEXT("overtime while attacked"), T.bOvertime && T.Winner == -2);
	for (int32 I = 0; I < 60 * 3 + 2; ++I) T.Step(Dt, 2.f, 0, 0);
	TestEqual(TEXT("defenders win 3 s after the last attacker left"), T.Winner, 1);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMode_Ctf, "Otuken.Gameplay.Modes.Ctf", Otuken::Tests::Flags)
bool FOtkMode_Ctf::RunTest(const FString&)
{
	using E = FCtfState::ETouch;
	FCtfState S;
	const FVector Home0 = FCtfState::Home(0), Home1 = FCtfState::Home(1);
	TestEqual(TEXT("disguised cannot touch"), (int32)S.Touch(1, 0, Home1, false), (int32)E::None);
	TestEqual(TEXT("seize"), (int32)S.Touch(1, 0, Home1, true), (int32)E::Seized);
	S.Drop(1, FVector(0, 10, 0));
	TestEqual(TEXT("own team returns"), (int32)S.Touch(2, 1, FVector(0, 10, 0), true), (int32)E::Returned);
	S.Touch(1, 0, Home1, true);
	TestEqual(TEXT("score at home"), (int32)S.Touch(1, 0, Home0, true), (int32)E::Scored);
	TestEqual(TEXT("round won"), S.RoundWins[0], 1);
	TestTrue(TEXT("4 s break"), S.InBreak());
	S.Step(4.1f);
	TestTrue(TEXT("everyone respawns"), S.bRespawnAll);
	S.Touch(1, 0, Home1, true); S.Drop(1, FVector(0, 0, 0));
	S.Step(12.1f);
	TestEqual(TEXT("auto-return after 12 s"), (int32)S.Flags[1].State, (int32)FCtfState::EFlag::Home);
	S.Touch(1, 0, Home1, true);
	S.Touch(1, 0, Home0, true);
	TestEqual(TEXT("first to 2 rounds"), S.Winner, 0);
	FCtfState D;
	for (int32 R = 0; R < 5; ++R) { D.Step(MatchRules::Ctf::RoundTime + 0.1f); D.Step(MatchRules::Ctf::RoundBreak + 0.1f); }
	TestEqual(TEXT("5 drawn rounds: draw"), D.Winner, -1);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkMode_Control, "Otuken.Gameplay.Modes.Control", Otuken::Tests::Flags)
bool FOtkMode_Control::RunTest(const FString&)
{
	FFixture F;
	F.Sim.StartMatch(EGameModeKind::Control);
	F.Add(TEXT("alp"), 0, 0.f, 1.f);
	F.Run(4.4f);
	FControlMode* M = static_cast<FControlMode*>(F.Sim.Mode.Get());
	TestEqual(TEXT("not yet owned at 4.4 s"), M->Point.Owner, -1);
	F.Run(0.2f);
	TestEqual(TEXT("one hero claims in ~4.5 s"), M->Point.Owner, 0);
	FSimUnit& Foe = F.Add(TEXT("asena"), 1, 1.f, 0.f);
	F.Run(1.f);
	TestTrue(TEXT("contested"), M->Point.IsContested());
	Foe.C.Status.Give(EStatus::Hidden, 5.f);
	F.Run(0.1f);
	TestFalse(TEXT("hidden units never count"), M->Point.IsContested());
	return true;
}

// ---- kits ----------------------------------------------------------------------------------------------------------

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkKit_Cooldowns, "Otuken.Gameplay.Kits.CooldownAndUltFlow", Otuken::Tests::Flags)
bool FOtkKit_Cooldowns::RunTest(const FString&)
{
	FFixture F;
	FSimUnit& M = F.Add(TEXT("mergen"), 0, 0.f);
	OTK_NEAR(TEXT("alt starts ready"), M.Cd[1], 0.f, GEps);
	OTK_NEAR(TEXT("skill starts at 2 s"), M.Cd[2], 2.f, GEps);
	OTK_NEAR(TEXT("skill2 starts at 1 s"), M.Cd[3], 1.f, GEps);
	F.Run(2.05f);
	TestFalse(TEXT("Judgment with no target fails"), F.Sim.TrySlot(M, EAbilitySlot::Skill1));
	OTK_NEAR(TEXT("retry after 0.4 s, no cooldown"), M.Cd[2], CombatRules::AbilityRetryDelay, GEps);
	FSimUnit& Foe = F.Add(TEXT("tepegoz"), 1, 10.f);
	F.Run(0.45f);
	TestTrue(TEXT("Judgment marks"), F.Sim.TrySlot(M, EAbilitySlot::Skill1));
	TestTrue(TEXT("mark"), Foe.C.Status.Has(EStatus::Mark));
	OTK_NEAR(TEXT("cooldown 9 s"), M.Cd[2], 9.f, GEps);
	TestFalse(TEXT("ult needs 100"), F.Sim.TryUlt(M));
	M.C.Ult = 100.f;
	TestTrue(TEXT("ult"), F.Sim.TryUlt(M));
	OTK_NEAR(TEXT("ult resets"), M.C.Ult, 0.f, GEps);
	M.C.Status.Give(EStatus::Stun, 1.f);
	M.C.Ult = 100.f;
	TestFalse(TEXT("no ult while stunned"), F.Sim.TryUlt(M));
	// cooldowns survive death and respawn
	M.C.Status.ClearAll();
	F.Sim.TrySlot(M, EAbilitySlot::Skill2);
	const float Cd = M.Cd[3];
	F.Sim.Damage(&Foe, M, 9999.f, Foe.Pos(), EDamageFlags::None, EAbilitySlot::Fire);
	TestFalse(TEXT("dead"), M.C.bAlive);
	F.Run(MatchRules::RespawnHuman + 0.05f);
	TestTrue(TEXT("respawned after 5 s"), M.C.bAlive);
	TestTrue(TEXT("cooldown kept"), M.Cd[3] > Cd - MatchRules::RespawnHuman - 0.2f && M.Cd[3] < Cd);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkKit_MergenCharge, "Otuken.Gameplay.Kits.MergenChargeAndDownShot", Otuken::Tests::Flags)
bool FOtkKit_MergenCharge::RunTest(const FString&)
{
	FFixture F;
	FSimUnit& M = F.Add(TEXT("mergen"), 0, 0.f);
	F.Run(1.5f);
	F.Sim.TryFire(M);
	OTK_NEAR(TEXT("full draw 60"), F.Sim.Projectiles.Last().S.Damage, 60.f, GEps);
	F.Run(0.45f);
	TestTrue(TEXT("second shot"), F.Sim.TryFire(M));
	OTK_NEAR(TEXT("quick shot: lerp(30, 60, 0.05)"), F.Sim.Projectiles.Last().S.Damage, 31.5f, 0.1f);
	const float Base = F.Sim.Projectiles.Last().S.Speed;
	F.Run(0.45f);
	M.Cmd.Pitch = -0.2f; F.Run(Dt);
	F.Sim.TryFire(M);
	OTK_NEAR(TEXT("aiming down flies x1.25"), F.Sim.Projectiles.Last().S.Speed, Base * 1.25f, GEps);
	TestEqual(TEXT("charged bow has no ammo"), M.MaxAmmo(), 0);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkKit_Ammo, "Otuken.Gameplay.Kits.AmmoAndReload", Otuken::Tests::Flags)
bool FOtkKit_Ammo::RunTest(const FString&)
{
	FFixture F;
	FSimUnit& S = F.Add(TEXT("sulmus"), 0, 0.f);
	TestEqual(TEXT("archer magazine"), S.Ammo, HeroCatalog::ArcherMagazine);
	TestEqual(TEXT("melee: no ammo"), HeroCatalog::Get(TEXT("alp"))->Stats.Magazine, 0);
	TestEqual(TEXT("healer magazine"), HeroCatalog::Get(TEXT("umay"))->Stats.Magazine, HeroCatalog::HealerMagazine);
	for (int32 I = 0; I < HeroCatalog::ArcherMagazine; ++I) { TestTrue(TEXT("shot"), F.Sim.TryFire(S)); F.Run(0.43f); }
	TestEqual(TEXT("empty"), S.Ammo, 0);
	TestTrue(TEXT("auto-reload"), S.IsReloading());
	TestFalse(TEXT("cannot fire while reloading"), F.Sim.TryFire(S));
	F.Run(HeroCatalog::ArcherReload);
	TestEqual(TEXT("full again"), S.Ammo, HeroCatalog::ArcherMagazine);
	F.Sim.TryFire(S);
	TestTrue(TEXT("R reloads"), F.Sim.TryReload(S));
	F.Run(2.f); // skill timers ready
	F.Sim.TryFire(S); F.Run(0.5f);
	F.Sim.TryReload(S);
	TestTrue(TEXT("Up From Below"), F.Sim.TrySlot(S, EAbilitySlot::Skill2));
	TestFalse(TEXT("abilities cancel the reload"), S.IsReloading());
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkKit_Hits, "Otuken.Gameplay.Kits.MeleeProjectileAndKits", Otuken::Tests::Flags)
bool FOtkKit_Hits::RunTest(const FString&)
{
	FFixture F;
	TArray<FHitEvent> Hits;
	F.Sim.OnHit = [&Hits](const FHitEvent& E) { Hits.Add(E); };
	FSimUnit& A = F.Add(TEXT("alp"), 0, 0.f);
	FSimUnit& T = F.Add(TEXT("mergen"), 1, 1.2f);
	TestTrue(TEXT("swing"), F.Sim.TryFire(A));
	OTK_NEAR(TEXT("blade 42"), T.C.Health, 225.f - 42.f, GEps);
	TestEqual(TEXT("one hit event"), Hits.Num(), 1);
	TestTrue(TEXT("tank melee is heavy hitstop"), Hits.Num() == 1 && FMath::IsNearlyEqual(Hits[0].Hitstop, FeelDefaults::HitstopHeavy));

	FFixture G;
	FSimUnit& S = G.Add(TEXT("sulmus"), 0, 0.f);
	FSimUnit& V = G.Add(TEXT("alp"), 1, 6.f);
	V.C.Ult = 50.f;
	S.Pitch = S.Cmd.Pitch = -0.08f; // eye 1.62 m: aim at the chest 6 m ahead
	G.Sim.TryFire(S);
	G.Run(1.f);
	TestTrue(TEXT("bolt landed"), V.C.Total() < V.C.TotalMax());
	TestTrue(TEXT("Tempter drained ult"), V.C.Ult < 50.f);
	TestEqual(TEXT("projectile gone"), G.Sim.Projectiles.Num(), 0);

	FFixture K;
	K.Sim.DefaultKits();
	FSimUnit& H = K.Add(TEXT("asena"), 0, K.Sim.Kits[0].Pos.X, K.Sim.Kits[0].Pos.Y);
	H.C.Health = 100.f;
	H.C.Status.Give(EStatus::NoHeal, 1.f);
	K.Run(0.1f);
	OTK_NEAR(TEXT("NoHeal does not take a kit [FIX 19.4.7]"), K.Sim.Kits[0].Back, 0.f, GEps);
	K.Run(1.f);
	TestTrue(TEXT("kit used once NoHeal ends"), K.Sim.Kits[0].Back > 0.f && H.C.Health > 100.f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkKit_AllHeroes, "Otuken.Gameplay.Kits.EveryHeroEverySlot", Otuken::Tests::Flags)
bool FOtkKit_AllHeroes::RunTest(const FString&)
{
	for (const FHeroSpec& H : HeroCatalog::All())
	{
		FFixture F;
		FSimUnit& Me = F.Add(*H.Stats.Key, 0, 0.f);
		F.Add(TEXT("umay"), 0, -1.5f, 1.f).C.Health = 100.f;
		FSimUnit& Foe = F.Add(H.Stats.Key == TEXT("tepegoz") ? TEXT("alp") : TEXT("tepegoz"), 1, 2.5f);
		F.Run(2.05f);
		const FString K = H.Stats.Key;
		Me.C.Ult = 100.f;
		Me.Cmd.Buttons = ECommandButtons::Ult;
		// the ult resets the meter; its own damage or healing may already refill a little (Godot does the same)
		F.Run(Dt);
		TestTrue(*(K + TEXT(": ult used")), Me.C.Ult < 50.f);
		Me.Cmd.Buttons = ECommandButtons::Fire | ECommandButtons::Alt | ECommandButtons::Skill1 | ECommandButtons::Skill2;
		F.Run(Dt);
		TestTrue(*(K + TEXT(": fire on cooldown")), Me.Cd[0] > 0.f);
		for (int32 Slot = 1; Slot <= 3; ++Slot) TestTrue(*FString::Printf(TEXT("%s: slot %d used or retrying"), *K, Slot), Me.Cd[Slot] > 0.f);
		Me.Cmd.Buttons = ECommandButtons::None;
		F.Run(3.f);
		bool bFelt = Foe.C.Total() < Foe.C.TotalMax() || !Foe.C.bAlive;
		for (EStatus St : { EStatus::Mark, EStatus::Reveal, EStatus::Nightmare, EStatus::Slow, EStatus::Root, EStatus::Blind, EStatus::Stun }) bFelt |= Foe.C.Status.Has(St);
		TestTrue(*(K + TEXT(": the foe felt it")), bFelt);
	}
	return true;
}

#endif
