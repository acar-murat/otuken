#include "OtukenGameState.h"
#include "Net/UnrealNetwork.h"

FOtukenEvents::FOnHit& FOtukenEvents::OnHit() { static FOnHit D; return D; }
FOtukenEvents::FOnShot& FOtukenEvents::OnShot() { static FOnShot D; return D; }
FOtukenEvents::FOnFx& FOtukenEvents::OnFx() { static FOnFx D; return D; }
FOtukenEvents::FOnLocalFire& FOtukenEvents::OnLocalFire() { static FOnLocalFire D; return D; }

AOtukenGameState::AOtukenGameState()
{
	SetNetUpdateFrequency(15.f);
}

void AOtukenGameState::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AOtukenGameState, Mode);
}

void AOtukenGameState::MulticastHit_Implementation(const FOtukenHitRep& H)
{
	Otuken::FHitEvent E;
	E.SourceIndex = H.Source; E.TargetIndex = H.Target;
	E.Kind = static_cast<Otuken::EHitKind>(H.Kind);
	E.Amount = H.Amount; E.Hitstop = H.Hitstop;
	E.bMelee = (H.Flags & 1) != 0; E.bUlt = (H.Flags & 2) != 0; E.bKilled = (H.Flags & 4) != 0;
	E.X = H.At.X; E.Y = H.At.Y; E.Z = H.At.Z;
	FOtukenEvents::OnHit().Broadcast(E);
}

void AOtukenGameState::MulticastShot_Implementation(const FOtukenShotRep& S)
{
	FOtukenEvents::OnShot().Broadcast(S);
}

void AOtukenGameState::MulticastFx_Implementation(const FOtukenFxRep& Fx)
{
	FOtukenEvents::OnFx().Broadcast(Fx);
}
