// Sound and effects: the clip table and footstep rules (SPEC 14), the effect palette and ramps (SPEC 15), the imported
// assets, and the sim's cosmetic events that drive both.
#include "OtukenTestKit.h"
#include "OtukenSim.h"
#include "OtukenAudio.h"
#include "OtukenVfx.h"
#include "Sound/SoundWave.h"
#include "Materials/MaterialInterface.h"

#if WITH_DEV_AUTOMATION_TESTS

using namespace Otuken;
using namespace Otuken::Tests;

namespace
{
	struct FBody final : ISimBody
	{
		FVector P = FVector::ZeroVector, V = FVector::ZeroVector;
		virtual FVector GetPos() const override { return P; }
		virtual FVector GetVel() const override { return V; }
		virtual bool IsGrounded() const override { return true; }
		virtual void Teleport(const FVector& In) override { P = In; }
		virtual void SetVelocity(const FVector& In) override { V = In; }
		virtual void AddVelocity(const FVector& In) override { V += In; }
		virtual void SetMoveState(float, bool, bool, const FVector&) override {}
		virtual void SetDash(bool, const FVector&, float, bool) override {}
		virtual void SetGhost(bool, bool) override {}
		virtual void SetCarried(bool) override {}
	};
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAudio_Clips, "Otuken.Audio.Clips.MatchTheSpecTable", Otuken::Tests::Flags)
bool FOtkAudio_Clips::RunTest(const FString&)
{
	const AudioMix::FClip* Tick = AudioMix::Find(TEXT("tick"));
	const AudioMix::FClip* Boom = AudioMix::Find(TEXT("boom"));
	const AudioMix::FClip* Cap = AudioMix::Find(TEXT("cap"));
	if (!TestNotNull(TEXT("tick"), Tick) || !TestNotNull(TEXT("boom"), Boom) || !TestNotNull(TEXT("cap"), Cap)) return false;
	OTK_NEAR(TEXT("tick -9 dB"), Tick->Db, -9.f, 1e-4f);
	OTK_NEAR(TEXT("tick fixed pitch"), Tick->Pitch, 0.f, 1e-4f);
	OTK_NEAR(TEXT("boom -1 dB"), Boom->Db, -1.f, 1e-4f);
	TestEqual(TEXT("cap plays the gong file"), FString(Cap->File), FString(TEXT("gong")));
	TestNull(TEXT("unknown clip"), AudioMix::Find(TEXT("nope")));
	TestEqual(TEXT("29 clips"), AudioMix::All().Num(), 29);
	OTK_NEAR(TEXT("-6 dB is about half"), AudioMix::DbToLinear(-6.f), 0.501f, 0.001f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAudio_Steps, "Otuken.Audio.Footsteps.ClassesAndVariants", Otuken::Tests::Flags)
bool FOtkAudio_Steps::RunTest(const FString&)
{
	const AudioMix::FStepClass* Heavy = AudioMix::FindStep(TEXT("heavy"));
	if (!TestNotNull(TEXT("heavy"), Heavy)) return false;
	OTK_NEAR(TEXT("heavy -4 dB"), Heavy->Db, -4.f, 1e-4f);
	OTK_NEAR(TEXT("heavy heard 30 m"), Heavy->AudibleM, 30.f, 1e-4f);
	TestNull(TEXT("hover heroes are silent"), AudioMix::FindStep(TEXT("")));
	OTK_NEAR(TEXT("self -10"), AudioMix::StepRelDb(true, true), -10.f, 1e-4f);
	OTK_NEAR(TEXT("ally -7"), AudioMix::StepRelDb(false, true), -7.f, 1e-4f);
	OTK_NEAR(TEXT("enemy 0"), AudioMix::StepRelDb(false, false), 0.f, 1e-4f);
	for (int32 R = 0; R < 50; ++R)
		for (int32 Last = 0; Last < AudioMix::StepVariants; ++Last)
			if (AudioMix::NextVariant(R, Last) == Last) { AddError(TEXT("a variant repeated")); return false; }
	// gaits carried over from Godot
	TestEqual(TEXT("Alp armoured"), FString(HeroCatalog::Get(TEXT("alp"))->Stats.Gait.Steps), FString(TEXT("armored")));
	TestEqual(TEXT("Tepegoz heavy"), FString(HeroCatalog::Get(TEXT("tepegoz"))->Stats.Gait.Steps), FString(TEXT("heavy")));
	TestTrue(TEXT("Albasti hovers"), HeroCatalog::Get(TEXT("albasti"))->Stats.Gait.bHover);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkVfx_Palette, "Otuken.Vfx.Palette.RampAndGlowCap", Otuken::Tests::Flags)
bool FOtkVfx_Palette::RunTest(const FString&)
{
	const FLinearColor Born = FxPalette::Ramp(FxPalette::Curse, 0.f);
	TestTrue(TEXT("white-hot at birth"), Born.G > FxPalette::Curse.G);
	TestTrue(TEXT("true colour at 18%"), FxPalette::Ramp(FxPalette::Curse, 0.18f).Equals(FxPalette::Curse, 1e-3f));
	TestTrue(TEXT("darker at 55%"), FxPalette::Ramp(FxPalette::Curse, 0.6f).B < FxPalette::Curse.B);
	OTK_NEAR(TEXT("glow cap 1.6"), FxPalette::GlowSize(10.f), 1.6f, 1e-4f);
	OTK_NEAR(TEXT("small glow x0.6"), FxPalette::GlowSize(1.f), 0.6f, 1e-4f);
	OTK_NEAR(TEXT("ease-out-expo ends at 1"), FxPalette::EaseOutExpo(1.f), 1.f, 1e-4f);
	TestTrue(TEXT("ease-out-expo is fast early"), FxPalette::EaseOutExpo(0.2f) > 0.7f);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkAudioVfx_Assets, "Otuken.Audio.Assets.Imported", Otuken::Tests::Flags)
bool FOtkAudioVfx_Assets::RunTest(const FString&)
{
	auto Has = [](const FString& Path) { return LoadObject<UObject>(nullptr, *Path, nullptr, LOAD_NoWarn | LOAD_Quiet) != nullptr; };
	for (const AudioMix::FClip& C : AudioMix::All())
		TestTrue(FString::Printf(TEXT("clip %s"), C.Name), Has(FString::Printf(TEXT("/Game/Otuken/Audio/%s.%s"), C.File, C.File)));
	for (const TCHAR* K : { TEXT("light"), TEXT("medium"), TEXT("armored"), TEXT("heavy") })
		for (int32 V = 0; V < AudioMix::StepVariants; ++V)
			TestTrue(FString::Printf(TEXT("step %s %d"), K, V), Has(FString::Printf(TEXT("/Game/Otuken/Audio/step_%s_%d.step_%s_%d"), K, V, K, V)));
	for (const TCHAR* M : { TEXT("MI_FxSoft"), TEXT("MI_FxRing"), TEXT("M_FxSmoke"), TEXT("M_FxSolid"), TEXT("M_FxDome"), TEXT("M_FxFlash") })
		TestTrue(FString::Printf(TEXT("material %s"), M), Has(FString::Printf(TEXT("/Game/Otuken/Fx/%s.%s"), M, M)));
	const USoundWave* Wind = LoadObject<USoundWave>(nullptr, TEXT("/Game/Otuken/Audio/wind.wind"));
	TestTrue(TEXT("wind loops"), Wind && Wind->bLooping);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FOtkSim_CosmeticEvents, "Otuken.Gameplay.Events.CosmeticHooks", Otuken::Tests::Flags)
bool FOtkSim_CosmeticEvents::RunTest(const FString&)
{
	FOtukenSim Sim;
	Sim.StartMatch(EGameModeKind::Deathmatch);
	Sim.Kits.Reset();
	FBody B;
	FSimUnit& U = Sim.AddUnit(TEXT("umay"), 0, &B, true);
	U.Cmd.Yaw = U.Yaw = 0.f;
	U.Sync();

	int32 ShotId = -1, ImpactId = -2, Digs = 0, Respawns = 0, Abilities = 0;
	Sim.OnShot = [&](const FProjectile& P) { ShotId = P.Id; };
	Sim.OnImpact = [&](const FProjectile& P, const FVector&, int32 Target) { ImpactId = P.Id; TestEqual(TEXT("nothing hit"), Target, -1); };
	Sim.OnDig = [&](float, float, float R) { ++Digs; OTK_NEAR(TEXT("dig radius"), R, 3.f, 1e-4f); };
	Sim.OnRespawn = [&](int32 I) { ++Respawns; TestEqual(TEXT("respawned unit"), I, U.Index()); };
	Sim.OnAbility = [&](int32, EAbilitySlot S) { if (S == EAbilitySlot::Fire) ++Abilities; };

	TestTrue(TEXT("fired"), Sim.TryFire(U));
	for (int32 I = 0; I < 240; ++I) Sim.Step(WorldConst::SimulationDt); // the shot runs out of range in open air
	TestTrue(TEXT("a shot was sent"), ShotId > 0);
	TestEqual(TEXT("its impact carries the same id"), ImpactId, ShotId);
	TestEqual(TEXT("fire announced once"), Abilities, 1);
	Sim.Dig(0.f, 0.f, 3.f);
	TestEqual(TEXT("dig event"), Digs, 1);
	Sim.Respawn(U);
	TestEqual(TEXT("respawn event"), Respawns, 1);
	return true;
}

#endif
