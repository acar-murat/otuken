#include "OtukenMatchSubsystem.h"
#include "OtukenCharacter.h"
#include "OtukenGameState.h"
#include "OtukenModes.h"
#include "OtukenGameplay.h"
#include "Engine/World.h"

using namespace Otuken;

namespace
{
	/** World queries by trace against static and dynamic world geometry (pawns excluded). Metres in, metres out. */
	class FTraceWorld final : public ISimWorld
	{
	public:
		explicit FTraceWorld(UWorld* In) : World(In) {}
		virtual float GroundHeight(float X, float Y) const override
		{
			FVector Hit;
			return Raycast(FVector(X, Y, 200.f), FVector(X, Y, -100.f), Hit) ? Hit.Z : 0.f;
		}
		virtual bool Raycast(const FVector& From, const FVector& To, FVector& OutHit) const override
		{
			UWorld* W = World.Get();
			if (!W) return false;
			FHitResult H;
			FCollisionObjectQueryParams Obj;
			Obj.AddObjectTypesToQuery(ECC_WorldStatic);
			Obj.AddObjectTypesToQuery(ECC_WorldDynamic);
			if (!W->LineTraceSingleByObjectType(H, From * 100.f, To * 100.f, Obj, FCollisionQueryParams(SCENE_QUERY_STAT(OtukenSim), false))) return false;
			OutHit = H.ImpactPoint / 100.f;
			return true;
		}
		// Dig: the terrain module (OtukenWorld) applies craters; until then the ground stays as it is.
	private:
		TWeakObjectPtr<UWorld> World;
	};
}

bool UOtukenMatchSubsystem::ShouldCreateSubsystem(UObject* Outer) const
{
	const UWorld* W = Cast<UWorld>(Outer);
	return W && (W->WorldType == EWorldType::Game || W->WorldType == EWorldType::PIE);
}

void UOtukenMatchSubsystem::Initialize(FSubsystemCollectionBase& Collection)
{
	Super::Initialize(Collection);
	Sim = MakeUnique<FOtukenSim>();
	WorldAdapter = MakeUnique<FTraceWorld>(GetWorld());
	Sim->World = WorldAdapter.Get();
	Sim->OnHit = [this](const FHitEvent& E)
	{
		if (AOtukenGameState* GS = GetWorld()->GetGameState<AOtukenGameState>())
		{
			FOtukenHitRep H;
			H.Source = static_cast<int8>(E.SourceIndex); H.Target = static_cast<int8>(E.TargetIndex);
			H.Kind = static_cast<uint8>(E.Kind); H.Amount = E.Amount; H.Hitstop = E.Hitstop;
			H.Flags = (E.bMelee ? 1 : 0) | (E.bUlt ? 2 : 0) | (E.bKilled ? 4 : 0);
			H.At = FVector(E.X, E.Y, E.Z);
			GS->MulticastHit(H);
		}
	};
	Sim->OnShot = [this](const FProjectile& P)
	{
		if (AOtukenGameState* GS = GetWorld()->GetGameState<AOtukenGameState>())
		{
			FOtukenShotRep S;
			S.Owner = static_cast<int8>(P.Owner); S.Kind = static_cast<uint8>(P.S.Kind);
			S.Origin = P.Pos * 100.f; S.Velocity = P.Vel * 100.f; S.Gravity = P.S.Gravity * 100.f;
			S.Range = P.S.Range * 100.f; S.Radius = P.S.Radius * 100.f;
			S.Id = P.Id; S.Slot = static_cast<uint8>(P.S.Slot);
			GS->MulticastShot(S);
		}
	};
	auto Send = [this](uint8 Type, int32 Unit, const FVector& PosM, auto&& Fill)
	{
		if (AOtukenGameState* GS = GetWorld()->GetGameState<AOtukenGameState>())
		{
			FOtukenFxRep F;
			F.Type = Type; F.Unit = static_cast<int8>(Unit); F.Pos = PosM * 100.f;
			Fill(F);
			GS->MulticastFx(F);
		}
	};
	Sim->OnAbility = [this, Send](int32 Unit, EAbilitySlot Slot)
	{
		const FSimUnit* U = Sim->UnitAt(Unit);
		if (!U) return;
		Send(OtukenFx::Ability, Unit, U->Pos(), [&](FOtukenFxRep& F) { F.Sub = static_cast<uint8>(Slot); F.Dir = U->AimDir(); });
	};
	Sim->OnZone = [Send](const FZone& Z)
	{
		Send(OtukenFx::Zone, Z.Owner, Z.S.Pos, [&](FOtukenFxRep& F) { F.Sub = static_cast<uint8>(Z.S.Kind); F.Radius = Z.S.Radius; F.Life = Z.S.Life; F.Id = Z.Id; });
	};
	Sim->OnKill = [this, Send](const FKillResult& K)
	{
		const FSimUnit* V = Sim->UnitAt(K.VictimIndex);
		Send(OtukenFx::Kill, K.VictimIndex, V ? V->Pos() : FVector::ZeroVector, [&](FOtukenFxRep& F) { F.Other = static_cast<int8>(K.KillerIndex); });
	};
	Sim->OnImpact = [Send](const FProjectile& P, const FVector& At, int32 Target)
	{
		Send(OtukenFx::Impact, P.Owner, At, [&](FOtukenFxRep& F)
		{
			F.Sub = static_cast<uint8>(P.S.Kind); F.Other = static_cast<int8>(Target); F.Id = P.Id;
			F.Dir = P.Vel.GetSafeNormal(); F.Radius = P.S.Radius;
		});
	};
	Sim->OnSummon = [Send](const FSummon& M)
	{
		Send(OtukenFx::Summon, M.Owner, M.Pos, [&](FOtukenFxRep& F) { F.Sub = static_cast<uint8>(M.S.Kind); F.Life = M.S.Life; F.Id = M.Id; });
	};
	Sim->OnDig = [this, Send](float X, float Y, float R)
	{
		Send(OtukenFx::Dig, -1, FVector(X, Y, Sim->GroundZ(X, Y)), [&](FOtukenFxRep& F) { F.Radius = R; });
	};
	Sim->OnRevive = [this, Send](int32 Unit)
	{
		if (const FSimUnit* U = Sim->UnitAt(Unit)) Send(OtukenFx::Revive, Unit, U->Pos(), [](FOtukenFxRep&) {});
	};
	Sim->OnRespawn = [this, Send](int32 Unit)
	{
		if (const FSimUnit* U = Sim->UnitAt(Unit)) Send(OtukenFx::Respawn, Unit, U->Pos(), [](FOtukenFxRep&) {});
	};
	Sim->OnKitTaken = [this, Send](int32 Kit, int32 Unit)
	{
		const FVector P = Sim->Kits.IsValidIndex(Kit) ? Sim->Kits[Kit].Pos : FVector::ZeroVector;
		Send(OtukenFx::KitTaken, Unit, P, [&](FOtukenFxRep& F) { F.Other = static_cast<int8>(Kit); });
	};
}

void UOtukenMatchSubsystem::Deinitialize()
{
	Sim.Reset();
	WorldAdapter.Reset();
	Super::Deinitialize();
}

TStatId UOtukenMatchSubsystem::GetStatId() const { RETURN_QUICK_DECLARE_CYCLE_STAT(UOtukenMatchSubsystem, STATGROUP_Tickables); }

bool UOtukenMatchSubsystem::IsAuthority() const { return GetWorld() && GetWorld()->GetNetMode() != NM_Client; }

void UOtukenMatchSubsystem::StartMatch(EGameModeKind Kind)
{
	if (!IsAuthority() || !Sim) return;
	Sim->StartMatch(Kind);
	UE_LOG(LogOtukenGameplay, Log, TEXT("Match started, mode %d"), static_cast<int32>(Kind));
}

int32 UOtukenMatchSubsystem::AddCharacter(AOtukenCharacter* Character, const FString& Hero, int32 Team, bool bHuman, bool bBot)
{
	if (!IsAuthority() || !Sim || !Character) return -1;
	FSimUnit& U = Sim->AddUnit(Hero, Team, Character, bHuman, bBot);
	Character->bBotDriven = bBot;
	Characters.SetNum(Sim->Units.Num());
	Characters[U.Index()] = Character;
	Character->SimIndex = U.Index();
	if (AController* C = Character->GetController()) C->SetControlRotation(FRotator(0.f, FMath::RadiansToDegrees(U.Yaw), 0.f));
	Character->PushState(U);
	return U.Index();
}

void UOtukenMatchSubsystem::RemoveCharacter(int32 Index)
{
	if (Sim) Sim->RemoveUnit(Index);
	if (Characters.IsValidIndex(Index)) Characters[Index] = nullptr;
}

bool UOtukenMatchSubsystem::ChangeHero(int32 Index, const FString& Hero)
{
	FSimUnit* U = Sim ? Sim->UnitAt(Index) : nullptr;
	return U && Sim->ChangeHero(*U, Hero);
}

void UOtukenMatchSubsystem::Tick(float DeltaTime)
{
	Super::Tick(DeltaTime);
	if (!IsAuthority() || !Sim) return;
	// Fixed 60 Hz: identical rules at any frame rate; at most 5 steps per frame after a hitch.
	Accumulator = FMath::Min(Accumulator + DeltaTime, WorldConst::SimulationDt * 5.f);
	bool bStepped = false;
	while (Accumulator >= WorldConst::SimulationDt)
	{
		Accumulator -= WorldConst::SimulationDt;
		for (int32 I = 0; I < Characters.Num(); ++I)
		{
			FSimUnit* U = Sim->UnitAt(I);
			AOtukenCharacter* C = Characters[I].Get();
			if (!U || !C || U->bBot) continue; // bots write U->Cmd in Sim->OnBeforeStep
			const FOtukenCommand& In = C->Cmd;
			U->Cmd.MoveX = In.MoveX; U->Cmd.MoveY = In.MoveY; U->Cmd.Yaw = In.Yaw; U->Cmd.Pitch = In.Pitch;
			U->Cmd.Buttons = static_cast<ECommandButtons>(In.Buttons);
		}
		Sim->Step(WorldConst::SimulationDt);
		bStepped = true;
		// Bot bodies move from the command their brain wrote.
		for (int32 I = 0; I < Characters.Num(); ++I)
			if (FSimUnit* U = Sim->UnitAt(I)) if (U->bBot) if (AOtukenCharacter* C = Characters[I].Get())
			{
				C->Cmd.MoveX = U->Cmd.MoveX; C->Cmd.MoveY = U->Cmd.MoveY; C->Cmd.Yaw = U->Cmd.Yaw; C->Cmd.Pitch = U->Cmd.Pitch;
				C->Cmd.Buttons = static_cast<uint8>(U->Cmd.Buttons);
			}
	}
	if (bStepped) Publish();
}

void UOtukenMatchSubsystem::Publish()
{
	for (int32 I = 0; I < Characters.Num(); ++I)
		if (FSimUnit* U = Sim->UnitAt(I)) if (AOtukenCharacter* C = Characters[I].Get()) C->PushState(*U);

	AOtukenGameState* GS = GetWorld()->GetGameState<AOtukenGameState>();
	FModeRules* M = Sim->Mode.Get();
	if (!GS || !M) return;
	FOtukenModeRep R;
	R.Kind = static_cast<uint8>(M->Kind());
	R.TimeLeft = M->TimeLeft;
	M->Scores(*Sim, R.Score0, R.Score1);
	R.Winner = M->Winner;
	switch (M->Kind())
	{
	case EGameModeKind::Control:
	{
		const FControlMode* C = static_cast<const FControlMode*>(M);
		R.Progress = C->Point.Progress; R.PointOwner = C->Point.Owner; R.bContested = C->Point.IsContested();
		break;
	}
	case EGameModeKind::Ctf:
	{
		const FCtfState& C = static_cast<const FCtfMode*>(M)->Ctf;
		R.Round = C.Round;
		R.FlagState0 = static_cast<uint8>(C.Flags[0].State); R.FlagState1 = static_cast<uint8>(C.Flags[1].State);
		R.FlagPos0 = C.Flags[0].Pos * 100.f; R.FlagPos1 = C.Flags[1].Pos * 100.f;
		break;
	}
	case EGameModeKind::Escort:
	{
		const FEscortMode* E = static_cast<const FEscortMode*>(M);
		R.CartPos = E->CartPos() * 100.f; R.bOvertime = E->Cart.bOvertime;
		break;
	}
	case EGameModeKind::Ffa: R.bSuddenDeath = static_cast<const FFfaMode*>(M)->bSuddenDeath; break;
	default: break;
	}
	for (int32 K = 0; K < Sim->Kits.Num() && K < 31; ++K) if (Sim->Kits[K].Back <= 0.f) R.KitReadyMask |= 1 << K;
	GS->Mode = R;
}
