// Ability building blocks shared by the hero kits (Godot abilities.gd pick/_foes_in/_foes_ahead, match.gd melee).
#include "OtukenSim.h"

namespace Otuken
{
	const FAbilityData& FAbilityCtx::A() const { return Me.Data(Slot); }
	float FAbilityCtx::Now() const { return Sim.Time; }
	bool FAbilityCtx::IsBot() const { return Me.bBot; }
	float FAbilityCtx::Random01() const { return Sim.Rng.FRand(); }

	FDamageResult FAbilityCtx::Damage(FSimUnit& T, float Amount, const FVector& From, EDamageFlags F) { return Sim.Damage(&Me, T, Amount, From, F, Slot); }
	float FAbilityCtx::Heal(FSimUnit& T, float Amount) { return Sim.Heal(&Me, T, Amount); }
	void FAbilityCtx::Give(FSimUnit& T, EStatus S, float Time) { Sim.Give(&Me, Slot, T, S, Time, false, 0.f); }
	void FAbilityCtx::Give(FSimUnit& T, EStatus S, float Time, float Value) { Sim.Give(&Me, Slot, T, S, Time, true, Value); }
	void FAbilityCtx::Set(FSimUnit& T, EStatus S, float Time) { Sim.Give(&Me, Slot, T, S, Time, false, 0.f, true); }
	void FAbilityCtx::Remove(FSimUnit& T, EStatus S) { Sim.RemoveStatus(T, S); }
	void FAbilityCtx::Overhealth(FSimUnit& T, float AtLeast) { if (T.C.bAlive) HealRules::GrantOverhealth(T.C, AtLeast); }
	void FAbilityCtx::Push(FSimUnit& T, const FVector& V) { Sim.Push(T, V); }
	void FAbilityCtx::StartDash(const FDashSpec& D) { Sim.StartDash(Me, D); }
	void FAbilityCtx::CancelDash(FSimUnit& T) { Sim.EndDash(T, false); }
	int32 FAbilityCtx::AddZone(const FZoneSpec& Z) { return Sim.AddZone(Me, Z); }
	int32 FAbilityCtx::Summon(const FSummonSpec& S) { return Sim.AddSummon(Me, S); }
	void FAbilityCtx::Dig(float X, float Y, float R) { Sim.Dig(X, Y, R); }
	void FAbilityCtx::Revive(FSimUnit& T, float Fraction, float Over, float Invuln) { Sim.Revive(T, Fraction, Over, Invuln); }
	void FAbilityCtx::SetHealth(FSimUnit& T, float Health) { if (T.C.bAlive) T.C.Health = FMath::Clamp(Health, 1.f, T.C.MaxHealth); }
	bool FAbilityCtx::Sees(const FSimUnit& T) const { return Sim.Sees(Me.Eye(), T.Chest()); }

	void FAbilityCtx::GiveStatuses(FSimUnit& T)
	{
		const FAbilityData& D = A();
		if (D.Status != EStatus::None) { if (D.StatusValue != 0.f) Give(T, D.Status, D.StatusTime, D.StatusValue); else Give(T, D.Status, D.StatusTime); }
		if (D.Status2 != EStatus::None) { if (D.Status2Value != 0.f) Give(T, D.Status2, D.Status2Time, D.Status2Value); else Give(T, D.Status2, D.Status2Time); }
	}

	bool FAbilityCtx::Melee()
	{
		const FAbilityData& D = A();
		const FVector P = Me.Pos();
		for (FSimUnit* E : FoesIn(P, D.Range + Me.Radius() + 2.f))
		{
			const float Dist = SimSpace::Dist2D(E->Pos(), P);
			if (Dist > D.Range + Me.Radius() + E->Radius() * 0.6f) continue;
			if (FMath::Abs(E->Pos().Z - P.Z) > 1.8f) continue; // out of reach above or below
			if (Dist > Me.Radius() + E->Radius() + 0.1f && CombatMath::AngleDiff(SimSpace::YawTo(P, E->Pos()), Me.Yaw) > D.Arc * 0.5f) continue;
			if (!Sim.Sees(Me.Chest(), E->Chest())) continue;
			EDamageFlags F = EDamageFlags::Melee;
			if (Me.Pitch > 0.05f && Dist < D.Range + Me.Radius()) F |= EDamageFlags::Headshot;
			Damage(*E, D.Damage, P, F);
		}
		return true;
	}

	bool FAbilityCtx::Shoot(float YawOffset, float DamageOverride, float SpeedMul)
	{
		const FAbilityData& D = A();
		FVector Dir = Me.AimDir();
		const float Lift = D.Get(AbilityKeys::AimLift);
		if (Lift != 0.f) Dir = (Dir + FVector(0, 0, Lift)).GetSafeNormal();
		if (YawOffset != 0.f) Dir = Dir.RotateAngleAxis(FMath::RadiansToDegrees(YawOffset), FVector::UpVector);
		FShotSpec S;
		S.Origin = Me.Eye() + Dir * (Me.Radius() + 0.15f);
		S.Dir = Dir;
		S.Damage = DamageOverride >= 0.f ? DamageOverride : D.Damage;
		S.Speed = D.Speed * SpeedMul;
		S.Range = D.Range; S.Radius = D.Radius; S.Gravity = D.Gravity;
		S.Kind = D.Projectile; S.bPierce = D.bPierce; S.bGhost = D.bGhost; S.Slot = Slot;
		Sim.Shoot(Me, S);
		return true;
	}

	int32 FAbilityCtx::Shoot(const FShotSpec& S) { return Sim.Shoot(Me, S); }

	TArray<FSimUnit*> FAbilityCtx::FoesIn(const FVector& Center, float Radius) const
	{
		TArray<FSimUnit*> Out;
		for (const TUniquePtr<FSimUnit>& E : Sim.Units)
			if (E->bActive && E->C.bAlive && E->C.Team != Me.C.Team && !E->C.Status.IsUntouchable() && SimSpace::Dist2D(E->Pos(), Center) < Radius) Out.Add(E.Get());
		return Out;
	}

	TArray<FSimUnit*> FAbilityCtx::AlliesIn(const FVector& Center, float Radius) const
	{
		TArray<FSimUnit*> Out;
		for (const TUniquePtr<FSimUnit>& E : Sim.Units)
			if (E->bActive && E->C.bAlive && E->C.Team == Me.C.Team && SimSpace::Dist2D(E->Pos(), Center) < Radius) Out.Add(E.Get());
		return Out;
	}

	TArray<FSimUnit*> FAbilityCtx::Cone(float Range, float HalfAngle, bool /*bSight: Godot always checks*/) const
	{
		TArray<FSimUnit*> Out;
		const FVector P = Me.Pos();
		for (FSimUnit* E : FoesIn(P, Range))
		{
			const float D = SimSpace::Dist2D(E->Pos(), P);
			if ((D < Me.Radius() + E->Radius() || CombatMath::AngleDiff(SimSpace::YawTo(P, E->Pos()), Me.Yaw) < HalfAngle) && Sim.Sees(Me.Chest(), E->Chest()))
				Out.Add(E);
		}
		return Out;
	}

	FSimUnit* FAbilityCtx::Pick(bool bFoes) const
	{
		const FAbilityData& D = A();
		return Pick(bFoes, D.Range, D.ArcFor(IsBot()), true);
	}

	FSimUnit* FAbilityCtx::Pick(bool bFoes, float Range, float ConeAngle, bool bSight) const
	{
		FSimUnit* Best = nullptr;
		float BestA = ConeAngle;
		const FVector Aim = Me.AimDir(), Eye = Me.Eye();
		for (const TUniquePtr<FSimUnit>& E : Sim.Units)
		{
			if (!E->bActive || !E->C.bAlive || E.Get() == &Me || (E->C.Team != Me.C.Team) != bFoes) continue;
			if (bFoes && E->C.Status.IsUntouchable()) continue;
			const FVector To = E->Chest() - Eye;
			if (To.Size() > Range) continue;
			const float Ang = FMath::Acos(FMath::Clamp(FVector::DotProduct(Aim, To.GetSafeNormal()), -1.0, 1.0));
			if (Ang < BestA && (!bSight || Sim.Sees(Eye, E->Chest()))) { BestA = Ang; Best = E.Get(); }
		}
		return Best;
	}

	FSimUnit* FAbilityCtx::MostHurtAlly(float Range, float Below) const
	{
		FSimUnit* Best = nullptr;
		float BF = Below;
		for (FSimUnit* U : AlliesIn(Me.Pos(), Range))
		{
			if (U == &Me) continue;
			const float F = U->C.HealthFraction();
			if (F < BF && Sees(*U)) { BF = F; Best = U; }
		}
		return Best;
	}

	FDashSpec FAbilityCtx::Dash(const FVector& Dir, float Speed) const
	{
		const FAbilityData& D = A();
		FDashSpec S;
		S.Dir = Dir; S.Speed = Speed; S.Duration = D.Duration;
		S.JumpUp = D.Get(AbilityKeys::JumpUp); S.EndAfter = D.Get(AbilityKeys::EndAfter);
		S.ContactPad = D.Get(AbilityKeys::ContactPad, 0.3f);
		S.bSteer = D.Get(AbilityKeys::Steerable) > 0.f;
		S.Slot = Slot;
		return S;
	}

	FVector FAbilityCtx::Knock(const FVector& From, const FSimUnit& T, float Metres, float Up)
	{
		return SimSpace::FlatDir(From, T.Pos()) * (Metres * WorldConst::Acceleration) + FVector(0, 0, Up);
	}

	bool FHeroKit::Fire(FAbilityCtx& X)
	{
		return X.A().Shape == EAbilityShape::Melee ? X.Melee() : X.Shoot();
	}
}
