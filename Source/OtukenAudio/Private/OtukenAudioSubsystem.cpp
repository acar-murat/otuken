#include "OtukenAudioSubsystem.h"
#include "OtukenAudio.h"
#include "OtukenCharacter.h"
#include "OtukenGameMode.h"
#include "OtukenGameState.h"
#include "Components/AudioComponent.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/PlayerController.h"
#include "Kismet/GameplayStatics.h"
#include "Sound/SoundAttenuation.h"
#include "Sound/SoundWave.h"

using namespace Otuken;

namespace
{
	const TCHAR* StepNames[] = { TEXT("light"), TEXT("medium"), TEXT("armored"), TEXT("heavy") };

	int32 StepClassIndex(const FString& Gait)
	{
		for (int32 I = 0; I < 4; ++I) if (Gait == StepNames[I]) return I;
		return -1;
	}

	/** Shot sound by projectile kind (Godot match.gd: arrow bow, curse/tamu strike, else orb; throws whoosh). */
	FName ShotClip(EProjectileKind K)
	{
		switch (K)
		{
		case EProjectileKind::Arrow: case EProjectileKind::Tengri: return TEXT("bow");
		case EProjectileKind::Curse: case EProjectileKind::Tamu: case EProjectileKind::Astray: return TEXT("strike");
		case EProjectileKind::Axe: case EProjectileKind::Stone: case EProjectileKind::Snare: return TEXT("swing");
		default: return TEXT("orb");
		}
	}

	/** The primary-fire sound of a hero (local prediction on the press frame). */
	FName FireClip(const FHeroSpec* H, bool bMelee)
	{
		if (bMelee || !H) return TEXT("swing");
		const FString& K = H->Stats.Key;
		if (K == TEXT("mergen")) return TEXT("bow");
		if (K == TEXT("sulmus") || K == TEXT("erlik")) return TEXT("strike");
		return TEXT("orb");
	}

	/** Extra sound of an ability, heard in the world (SPEC 14.2 triggers). None when the generic cast is enough. */
	FName AbilityClip(const FString& Hero, EAbilitySlot Slot)
	{
		if (Hero == TEXT("alp") && Slot == EAbilitySlot::Skill1) return TEXT("shield");
		if (Hero == TEXT("tepegoz") && Slot == EAbilitySlot::Skill2) return TEXT("swallow");
		if (Hero == TEXT("asena") && Slot == EAbilitySlot::Ult) return TEXT("howl");
		if (Hero == TEXT("bozkurt") && (Slot == EAbilitySlot::Alt || Slot == EAbilitySlot::Ult)) return TEXT("howl");
		if (Hero == TEXT("erlik") && Slot == EAbilitySlot::Skill1) return TEXT("strike");
		// Unity heroes until their own clips exist (SPEC 14.2.3): thunder and drum reuse boom, lightning strike
		if (Hero == TEXT("ulgen") && Slot == EAbilitySlot::Alt) return TEXT("boom");
		if (Hero == TEXT("ulgen") && Slot == EAbilitySlot::Skill2) return TEXT("strike");
		if (Hero == TEXT("kam") && Slot == EAbilitySlot::Alt) return TEXT("boom");
		if (Hero == TEXT("sahmaran") && Slot == EAbilitySlot::Skill1) return TEXT("strike");
		return NAME_None;
	}
}

bool UOtukenAudioSubsystem::ShouldCreateSubsystem(UObject* Outer) const
{
	const UWorld* W = Cast<UWorld>(Outer);
	return W && (W->WorldType == EWorldType::Game || W->WorldType == EWorldType::PIE) && !IsRunningDedicatedServer();
}

void UOtukenAudioSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);
	for (const AudioMix::FClip& C : AudioMix::All())
		if (USoundWave* W = Load(C.File)) Clips.Add(FName(C.Name), W);
	for (int32 K = 0; K < 4; ++K)
		for (int32 V = 0; V < AudioMix::StepVariants; ++V)
			Steps.Add(Load(*FString::Printf(TEXT("step_%s_%d"), StepNames[K], V)));
	if (Clips.Num() < AudioMix::All().Num())
		UE_LOG(LogOtukenAudio, Warning, TEXT("%d of %d clips found under /Game/Otuken/Audio (run tools/import_audio_fx.py)"), Clips.Num(), AudioMix::All().Num());

	HitHandle = FOtukenEvents::OnHit().AddUObject(this, &UOtukenAudioSubsystem::OnHit);
	ShotHandle = FOtukenEvents::OnShot().AddUObject(this, &UOtukenAudioSubsystem::OnShot);
	FxHandle = FOtukenEvents::OnFx().AddUObject(this, &UOtukenAudioSubsystem::OnFx);
	FireHandle = FOtukenEvents::OnLocalFire().AddUObject(this, &UOtukenAudioSubsystem::OnLocalFire);
}

void UOtukenAudioSubsystem::Deinitialize()
{
	FOtukenEvents::OnHit().Remove(HitHandle);
	FOtukenEvents::OnShot().Remove(ShotHandle);
	FOtukenEvents::OnFx().Remove(FxHandle);
	FOtukenEvents::OnLocalFire().Remove(FireHandle);
	if (Music) Music->Stop();
	if (Wind) Wind->Stop();
	Super::Deinitialize();
}

void UOtukenAudioSubsystem::OnWorldBeginPlay(UWorld& InWorld)
{
	Super::OnWorldBeginPlay(InWorld);
	// The front end runs its own game mode; a match runs AOtukenGameMode (or is a client of one).
	const AGameModeBase* GM = InWorld.GetAuthGameMode();
	bMenu = GM && !GM->IsA<AOtukenGameMode>();
	StartAmbience();
}

TStatId UOtukenAudioSubsystem::GetStatId() const { RETURN_QUICK_DECLARE_CYCLE_STAT(UOtukenAudioSubsystem, STATGROUP_Tickables); }

USoundWave* UOtukenAudioSubsystem::Load(const TCHAR* File) const
{
	return LoadObject<USoundWave>(nullptr, *FString::Printf(TEXT("/Game/Otuken/Audio/%s.%s"), File, File), nullptr, LOAD_NoWarn | LOAD_Quiet);
}

USoundAttenuation* UOtukenAudioSubsystem::AttenuationFor(float AudibleM)
{
	const int32 Key = FMath::RoundToInt(AudibleM);
	if (TObjectPtr<USoundAttenuation>* Found = Attenuations.Find(Key)) return *Found;
	USoundAttenuation* A = NewObject<USoundAttenuation>(this);
	FSoundAttenuationSettings& S = A->Attenuation;
	S.bAttenuate = true;
	S.bSpatialize = true;
	S.AttenuationShape = EAttenuationShape::Sphere;
	S.AttenuationShapeExtents = FVector(AudioMix::StepReferenceM * 100.f, 0.f, 0.f);
	S.FalloffDistance = FMath::Max(100.f, (AudibleM - AudioMix::StepReferenceM) * 100.f);
	S.DistanceAlgorithm = EAttenuationDistanceModel::Inverse;
	Attenuations.Add(Key, A);
	return A;
}

void UOtukenAudioSubsystem::Play(FName Clip, float ExtraDb)
{
	const AudioMix::FClip* C = AudioMix::Find(Clip);
	USoundWave* W = C ? Clips.FindRef(Clip) : nullptr;
	if (!W) return;
	const float Pitch = 1.f + FMath::FRandRange(-C->Pitch, C->Pitch);
	UGameplayStatics::PlaySound2D(GetWorld(), W, AudioMix::DbToLinear(C->Db + ExtraDb), Pitch);
	++Played;
}

void UOtukenAudioSubsystem::PlayAt(FName Clip, const FVector& Where, float AudibleM, float ExtraDb)
{
	const AudioMix::FClip* C = AudioMix::Find(Clip);
	USoundWave* W = C ? Clips.FindRef(Clip) : nullptr;
	if (!W) return;
	const float Pitch = 1.f + FMath::FRandRange(-C->Pitch, C->Pitch);
	UGameplayStatics::PlaySoundAtLocation(GetWorld(), W, Where, AudioMix::DbToLinear(C->Db + ExtraDb), Pitch, 0.f, AttenuationFor(AudibleM));
	++Played;
}

AOtukenCharacter* UOtukenAudioSubsystem::LocalHero() const
{
	const APlayerController* PC = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr;
	return PC ? Cast<AOtukenCharacter>(PC->GetPawn()) : nullptr;
}

int32 UOtukenAudioSubsystem::LocalIndex() const
{
	const AOtukenCharacter* C = LocalHero();
	return C ? C->Unit.Index : -1;
}

void UOtukenAudioSubsystem::StartAmbience()
{
	// Home screen: throat singing over the wind. In a match: only the wind, quieter. Both loop.
	UWorld* W = GetWorld();
	if (!W) return;
	if (bMenu)
		if (USoundWave* M = Load(TEXT("menu_music")))
		{
			Music = UGameplayStatics::CreateSound2D(W, M, AudioMix::DbToLinear(AudioMix::MusicDb), 1.f, 0.f, nullptr, false, false);
			if (Music) Music->Play();
		}
	if (USoundWave* Wd = Load(TEXT("wind")))
	{
		Wind = UGameplayStatics::CreateSound2D(W, Wd, AudioMix::DbToLinear(bMenu ? AudioMix::WindMenuDb : AudioMix::WindMatchDb), 1.f, 0.f, nullptr, false, false);
		if (Wind) Wind->Play();
	}
}

void UOtukenAudioSubsystem::Tick(float DeltaTime)
{
	Super::Tick(DeltaTime);
	Now += DeltaTime;
	if (bMenu) return;
	TickLocal(DeltaTime);
	TickMode();
	TickFootsteps(DeltaTime);
}

void UOtukenAudioSubsystem::TickLocal(float Dt)
{
	AOtukenCharacter* C = LocalHero();
	if (!C || C->Unit.Index < 0) return;
	const FOtukenUnitRep& U = C->Unit;
	// heal: one heal of at least 15 HP, 1.5 s apart
	const float Hp = U.Health + U.Overhealth;
	if (PrevHealth >= 0.f && U.bAlive && bPrevAlive && Hp - PrevHealth >= AudioMix::HealMin && Now - LastHeal >= AudioMix::HealGap)
	{
		Play(TEXT("heal"));
		LastHeal = Now;
	}
	PrevHealth = Hp;
	bPrevAlive = U.bAlive;
	// jump: leaving the ground upward
	const UCharacterMovementComponent* M = C->GetCharacterMovement();
	const bool bFalling = M && M->IsFalling();
	if (bFalling && !bPrevFalling && C->GetVelocity().Z > 300.f && U.bAlive) Play(TEXT("jump"));
	bPrevFalling = bFalling;
	// dash start
	if (C->DashRep.bOn && !bPrevDash) Play(TEXT("dash"));
	bPrevDash = C->DashRep.bOn;
}

void UOtukenAudioSubsystem::TickMode()
{
	const AOtukenGameState* GS = GetWorld()->GetGameState<AOtukenGameState>();
	const AOtukenCharacter* Me = LocalHero();
	if (!GS || !Me || Me->Unit.Index < 0) return;
	const FOtukenModeRep& R = GS->Mode;
	if (!bMatchSeen && R.Winner == -2)
	{
		bMatchSeen = true;
		Play(TEXT("horn"));
		PrevPointOwner = R.PointOwner; PrevScore0 = R.Score0; PrevScore1 = R.Score1; PrevWinner = R.Winner;
		return;
	}
	if (!bMatchSeen) return;
	if (PrevWinner == -2 && R.Winner != -2) Play(R.Winner == Me->Unit.Team ? TEXT("win") : TEXT("lose"));
	PrevWinner = R.Winner;
	const EGameModeKind Kind = static_cast<EGameModeKind>(R.Kind);
	if (Kind == EGameModeKind::Control && R.PointOwner >= 0 && R.PointOwner != PrevPointOwner) Play(TEXT("cap"));
	PrevPointOwner = R.PointOwner;
	if (Kind == EGameModeKind::Ctf && (R.Score0 > PrevScore0 || R.Score1 > PrevScore1)) Play(TEXT("cap"));
	PrevScore0 = R.Score0; PrevScore1 = R.Score1;
}

void UOtukenAudioSubsystem::TickFootsteps(float Dt)
{
	WalkerScan -= Dt;
	if (WalkerScan <= 0.f)
	{
		WalkerScan = 1.f;
		for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It)
		{
			if (!Walkers.ContainsByPredicate([&](const FWalker& W) { return W.Char.Get() == *It; }))
				Walkers.Add({ *It, It->GetActorLocation(), 0.f });
		}
		Walkers.RemoveAll([](const FWalker& W) { return !W.Char.IsValid(); });
	}
	const AOtukenCharacter* Me = LocalHero();
	const int32 MyTeam = Me ? Me->Unit.Team : 0;
	for (FWalker& W : Walkers)
	{
		AOtukenCharacter* C = W.Char.Get();
		if (!C) continue;
		const FVector P = C->GetActorLocation();
		const float Moved = FVector::Dist2D(P, W.Last) / 100.f;
		W.Last = P;
		const FHeroSpec* H = C->Spec();
		const UCharacterMovementComponent* M = C->GetCharacterMovement();
		if (!H || H->Stats.Gait.bHover || !C->Unit.bAlive || C->IsHidden() || (M && M->IsFalling()) || Moved > 3.f) { W.Travel = 0.f; continue; }
		const int32 K = StepClassIndex(H->Stats.Gait.Steps);
		if (K < 0) continue;
		W.Travel += Moved;
		if (W.Travel < AudioMix::StepDistance(H->Stats.Gait.Pace)) continue;
		W.Travel = 0.f;
		const int32 V = AudioMix::NextVariant(FMath::Rand(), LastVariant[K]);
		LastVariant[K] = V;
		USoundWave* Wave = Steps.IsValidIndex(K * AudioMix::StepVariants + V) ? Steps[K * AudioMix::StepVariants + V].Get() : nullptr;
		const AudioMix::FStepClass* S = AudioMix::FindStep(H->Stats.Gait.Steps);
		if (!Wave || !S) continue;
		const bool bSelf = C == Me;
		const float Db = S->Db + AudioMix::StepRelDb(bSelf, C->Unit.Team == MyTeam);
		const float Pitch = FMath::FRandRange(0.94f, 1.06f);
		const FVector Feet = P - FVector(0, 0, C->GetSimpleCollisionHalfHeight());
		UGameplayStatics::PlaySoundAtLocation(GetWorld(), Wave, Feet, AudioMix::DbToLinear(Db), Pitch, 0.f, AttenuationFor(S->AudibleM));
		++Played;
	}
}

void UOtukenAudioSubsystem::OnHit(const FHitEvent& E)
{
	if (bMenu || E.Kind == EHitKind::OverTime || E.Amount < 0.5f) return;
	const int32 Me = LocalIndex();
	if (Me < 0) return;
	if (E.SourceIndex == Me && E.TargetIndex != Me)
	{
		Play(E.bMelee ? TEXT("hit") : TEXT("arrowhit"));
		if (Now - LastTick >= AudioMix::TickGap) // rapid hits share one confirmation sound
		{
			LastTick = Now;
			Play(E.Kind == EHitKind::Headshot ? TEXT("headshot") : TEXT("tick"));
		}
	}
	if (E.TargetIndex == Me) Play(TEXT("hurt"));
}

void UOtukenAudioSubsystem::OnLocalFire(FName Hero, bool bMelee)
{
	if (!bMenu) Play(FireClip(HeroCatalog::Get(Hero.ToString()), bMelee));
}

void UOtukenAudioSubsystem::OnShot(const FOtukenShotRep& S)
{
	// Primary fire is predicted on the press frame (OnLocalFire); other own shots sound when the host fires them.
	if (bMenu || S.Owner != LocalIndex() || S.Slot == static_cast<uint8>(EAbilitySlot::Fire)) return;
	Play(ShotClip(static_cast<EProjectileKind>(S.Kind)));
}

void UOtukenAudioSubsystem::OnFx(const FOtukenFxRep& F)
{
	if (bMenu) return;
	const int32 Me = LocalIndex();
	const bool bMine = Me >= 0 && F.Unit == Me;
	switch (F.Type)
	{
	case OtukenFx::Ability:
	{
		const EAbilitySlot Slot = static_cast<EAbilitySlot>(F.Sub);
		if (bMine && Slot == EAbilitySlot::Ult) Play(TEXT("ult"));
		else if (bMine && Slot != EAbilitySlot::Fire) Play(TEXT("skill"));
		FString Hero;
		for (TActorIterator<AOtukenCharacter> It(GetWorld()); It; ++It) if (It->Unit.Index == F.Unit) { Hero = It->HeroKey.ToString(); break; }
		const FName Extra = AbilityClip(Hero, Slot);
		if (!Extra.IsNone())
		{
			if (bMine) Play(Extra);
			else PlayAt(Extra, F.Pos, 30.f);
		}
		break;
	}
	case OtukenFx::Zone:
		if (static_cast<EZoneKind>(F.Sub) == EZoneKind::Ember) PlayAt(TEXT("fire"), F.Pos, 30.f);
		break;
	case OtukenFx::Kill:
		if (Me >= 0 && F.Other == Me && F.Unit != Me) Play(TEXT("kill"));
		if (bMine) Play(TEXT("death"));
		break;
	case OtukenFx::Dig:
		PlayAt(TEXT("boom"), F.Pos, AudioMix::BoomAudibleM);
		break;
	case OtukenFx::Revive:
		if (bMine) Play(TEXT("sparkle")); else PlayAt(TEXT("sparkle"), F.Pos, 30.f);
		break;
	case OtukenFx::Respawn:
		if (bMine) Play(TEXT("respawn"));
		break;
	case OtukenFx::KitTaken:
		if (bMine) Play(TEXT("sparkle"));
		break;
	case OtukenFx::Summon:
		PlayAt(static_cast<ESummonKind>(F.Sub) == ESummonKind::SpiritWolf ? TEXT("howl") : TEXT("strike"), F.Pos, 40.f);
		break;
	default: break;
	}
}
