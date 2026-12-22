// Projectiles (SPEC 3.1), zones (3.9), summons (3.10) and healing sources (3.5, 3.11).
#include "OtukenSim.h"
#include "OtukenModes.h"

namespace Otuken
{
	bool SimSpace::SweepCapsule(const FVector& From, const FVector& To, float R, const FVector& Feet, float CapR, float CapH, float& OutT)
	{
		const FVector A = Feet + FVector(0, 0, CapR), B = Feet + FVector(0, 0, FMath::Max(CapR, CapH - CapR));
		const float Reach = R + CapR;
		FVector P1, P2;
		FMath::SegmentDistToSegmentSafe(From, To, A, B, P1, P2);
		if (FVector::Dist(P1, P2) > Reach) return false;
		const FVector Seg = To - From;
		const float Len2 = Seg.SizeSquared();
		float Hi = Len2 > 1e-10 ? FMath::Clamp(FVector::DotProduct(P1 - From, Seg) / Len2, 0.0, 1.0) : 0.f, Lo = 0.f;
		if (FMath::PointDistToSegment(From, A, B) <= Reach) { OutT = 0.f; return true; }
		for (int32 I = 0; I < 24; ++I) // distance to the axis falls monotonically up to the closest point
		{
			const float Mid = (Lo + Hi) * 0.5f;
			if (FMath::PointDistToSegment(From + Seg * Mid, A, B) <= Reach) Hi = Mid; else Lo = Mid;
		}
		OutT = Hi;
		return true;
	}

	// ---- projectiles ------------------------------------------------------------------------------------------------

	int32 FOtukenSim::Shoot(FSimUnit& Owner, const FShotSpec& S)
	{
		FProjectile& P = Projectiles.AddDefaulted_GetRef();
		P.Id = ++NextId;
		P.Owner = Owner.Index();
		P.HeroKey = Owner.C.HeroKey;
		P.S = S;
		P.S.Dir = S.Dir.SizeSquared() > 1e-8 ? S.Dir.GetSafeNormal() : Owner.AimDir();
		P.Pos = S.Origin;
		P.Vel = P.S.Dir * S.Speed;
		if (OnShot) OnShot(P);
		return P.Id;
	}

	void FOtukenSim::StepProjectiles(float Dt)
	{
		Projectiles.Reserve(Projectiles.Num() + 32); // impacts may shoot: keep references stable
		for (int32 I = 0; I < Projectiles.Num(); ++I) if (!Projectiles[I].bDead) StepProjectile(Projectiles[I], Dt);
		Projectiles.RemoveAll([](const FProjectile& P) { return P.bDead; });
	}

	void FOtukenSim::StepProjectile(FProjectile& P, float Dt)
	{
		FSimUnit* Owner = UnitAt(P.Owner);
		if (!Owner) { P.bDead = true; return; }
		const FVector From = P.Pos;
		P.Vel.Z -= P.S.Gravity * Dt;

		// Arrow of Tengri homing (SPEC 2.6.3.6)
		const FAbilityData& A = Owner->Data(P.S.Slot);
		const float Homing = A.Get(AbilityKeys::HomingRange);
		const float Speed = P.Vel.Size();
		if (Homing > 0.f && Speed > 1e-4f)
		{
			const FSimUnit* Best = nullptr;
			float BestD = TNumericLimits<float>::Max();
			for (const TUniquePtr<FSimUnit>& U : Units)
			{
				if (!U->bActive || !U->C.bAlive || U->C.Team == Owner->C.Team || P.Hit.Contains(U->Index())) continue;
				const FVector To = U->Chest() - P.Pos;
				const float D = To.Size();
				const float Ang = FMath::Acos(FMath::Clamp(FVector::DotProduct(P.Vel / Speed, To.GetSafeNormal()), -1.0, 1.0));
				if (D <= Homing && Ang <= A.Get(AbilityKeys::HomingCone, 0.6f) && D < BestD) { BestD = D; Best = U.Get(); }
			}
			if (Best)
			{
				const FVector Want = (Best->Chest() - P.Pos).GetSafeNormal() * Speed;
				P.Vel = FMath::Lerp(P.Vel, Want, FMath::Min(1.f, Dt * A.Get(AbilityKeys::HomingRate, 3.f))).GetSafeNormal() * Speed;
			}
		}

		const FVector To = From + P.Vel * Dt;
		const FVector Seg = To - From;
		const float Len = Seg.Size();
		float TWall = 2.f;
		FVector WallPt = To, Hit;
		if (!P.S.bGhost && World && Len > 1e-5f && World->Raycast(From, From + Seg / Len * (Len + P.S.Radius), Hit))
		{
			TWall = FMath::Clamp(((Hit - From).Size() - P.S.Radius) / Len, 0.f, 1.f);
			WallPt = Hit;
		}
		if (!P.S.bGhost && !World && To.Z < 0.f && From.Z >= 0.f && Seg.Z < 0.f) // flat ground for tests
		{
			TWall = FMath::Clamp(From.Z / -Seg.Z, 0.0, 1.0);
			WallPt = From + Seg * TWall;
		}

		// Sphere of the stored radius against unit capsules [FIX 19.4.5]; up to 4 pierce hits per tick.
		TArray<TPair<float, FSimUnit*>, TInlineAllocator<8>> Hits;
		for (const TUniquePtr<FSimUnit>& U : Units)
		{
			if (!U->bActive || U->Index() == P.Owner || !U->C.bAlive || P.Hit.Contains(U->Index())) continue;
			const bool bFoe = U->C.Team != Owner->C.Team;
			if (!bFoe && P.S.Kind != EProjectileKind::Light) continue; // only Umay's light touches allies
			const FStatusSet& S = U->C.Status;
			if (S.Has(EStatus::Swallowed) || S.IsSunk()) continue;   // a riding Albasti stays hittable [FIX 19.4.6]
			float T;
			if (SimSpace::SweepCapsule(From, To, P.S.Radius, U->Pos(), U->Radius(), WorldConst::CapsuleHeight, T) && T <= TWall) Hits.Add({ T, U.Get() });
		}
		Hits.Sort([](const TPair<float, FSimUnit*>& L, const TPair<float, FSimUnit*>& R) { return L.Key < R.Key; });
		const int32 N = FMath::Min(Hits.Num(), P.S.bPierce ? 4 : 1);
		for (int32 K = 0; K < N; ++K)
		{
			FSimUnit& U = *Hits[K].Value;
			const FVector At = From + Seg * Hits[K].Key;
			P.Hit.Add(U.Index());
			const bool bHead = !P.S.bPierce && At.Z > U.Pos().Z + WorldConst::HeadLine; // SPEC 3.1.6
			if (P.S.Damage > 0.f && U.C.Team != Owner->C.Team)
			{
				EDamageFlags F = EDamageFlags::Projectile;
				if (bHead) F |= EDamageFlags::Headshot;
				if (P.S.Slot != EAbilitySlot::Fire) F |= EDamageFlags::Ability;
				Damage(Owner, U, P.S.Damage, From, F, P.S.Slot);
			}
			Impact(P, At, &U);
			if (!P.S.bPierce) { P.bDead = true; return; }
		}
		if (TWall <= 1.f) { Impact(P, WallPt, nullptr); P.bDead = true; return; }

		P.Pos = To;
		P.Travelled += Len;
		// Trench: a 1.1 m crater every 2.2 m while within 3 m of the ground inside the field minus 1 m.
		const float TH = A.Get(AbilityKeys::TrenchHeight);
		if (TH > 0.f && P.Pos.Z - GroundZ(P.Pos.X, P.Pos.Y) <= TH && FMath::Abs(P.Pos.Y) <= WorldConst::FieldHalfX - 1.f && FMath::Abs(P.Pos.X) <= WorldConst::FieldHalfZ - 1.f)
		{
			const float Step = A.Get(AbilityKeys::TrenchStep, 2.2f);
			for (P.TrenchAcc += Len; P.TrenchAcc >= Step; P.TrenchAcc -= Step) Dig(P.Pos.X, P.Pos.Y, A.Get(AbilityKeys::TrenchRadius, 1.1f));
		}
		if (P.Travelled >= P.S.Range) { Impact(P, P.Pos, nullptr); P.bDead = true; return; }
		const float CullY = WorldConst::FieldHalfX + WorldConst::ProjectileCullMargin, CullX = WorldConst::FieldHalfZ + WorldConst::ProjectileCullMargin;
		if (FMath::Abs(P.Pos.Y) > CullY || FMath::Abs(P.Pos.X) > CullX || P.Pos.Z < WorldConst::ProjectileCullY) P.bDead = true;
	}

	void FOtukenSim::Impact(FProjectile& P, const FVector& At, FSimUnit* Target)
	{
		FSimUnit* O = UnitAt(P.Owner);
		if (OnImpact) OnImpact(P, At, Target ? Target->Index() : -1);
		if (O && O->Kit && O->C.HeroKey == P.HeroKey) { FAbilityCtx X{ *this, *O, P.S.Slot }; O->Kit->OnImpact(X, P.S, At, Target); }
	}

	// ---- zones ------------------------------------------------------------------------------------------------------

	int32 FOtukenSim::AddZone(FSimUnit& Owner, const FZoneSpec& S)
	{
		const int32 Max = static_cast<int32>(Owner.Data(S.Slot).Get(AbilityKeys::MaxActive));
		if (Max > 0)
		{
			auto Mine = [&](const FZone& Z) { return !Z.bDead && Z.Owner == Owner.Index() && Z.S.Slot == S.Slot && Z.S.Kind == S.Kind; };
			int32 Count = 0;
			for (const FZone& Z : Zones) if (Mine(Z)) ++Count;
			for (FZone& Z : Zones) if (Count >= Max && Mine(Z)) { Z.bDead = true; --Count; } // oldest first
		}
		FZone& Z = Zones.AddDefaulted_GetRef();
		Z.Id = ++NextId;
		Z.Owner = Owner.Index();
		Z.S = S;
		Z.S.Pos.Z = GroundZ(S.Pos.X, S.Pos.Y);
		if (OnZone) OnZone(Z);
		return Z.Id;
	}

	void FOtukenSim::StepZones(float Dt)
	{
		Zones.Reserve(Zones.Num() + 32);
		for (int32 I = 0; I < Zones.Num(); ++I)
		{
			FZone& Z = Zones[I];
			FSimUnit* O = UnitAt(Z.Owner);
			if (Z.bDead || !O) { Z.bDead = true; continue; }
			Z.Age += Dt;
			if (Z.Age >= Z.S.Life) { Z.bDead = true; continue; }
			const FAbilityData& A = O->Data(Z.S.Slot);
			const int32 Pulses = Z.Clock.Step(Dt);
			const FVector C = Z.S.Pos;
			const EZoneKind Kind = Z.S.Kind;
			const float Radius = Z.S.Radius;
			const EAbilitySlot Slot = Z.S.Slot;
			for (int32 J = 0; J < Units.Num(); ++J)
			{
				FSimUnit& U = *Units[J];
				if (!U.bActive || !U.C.bAlive || SimSpace::Dist2D(U.Pos(), C) > Radius) continue;
				const bool bFoe = U.C.Team != O->C.Team;
				if (Kind == EZoneKind::Trail)
				{
					if (!bFoe) Give(O, Slot, U, EStatus::Haste, A.Get(AbilityKeys::TrailHasteTime, 1.2f), true, A.Get(AbilityKeys::TrailHaste, 0.35f));
				}
				else if (Kind == EZoneKind::Snare)
				{
					if (!bFoe || !U.Grounded() || U.C.Status.IsGhost()) continue;
					Give(O, Slot, U, EStatus::Root, A.StatusTime > 0.f ? A.StatusTime : 1.5f, false, 0.f); // root also ends the dash
					Zones[I].bDead = true;
					break;
				}
				else
				{
					const bool bDome = Kind == EZoneKind::Dome;
					if (bFoe)
					{
						if (bDome) Give(O, Slot, U, EStatus::Slow, A.Get(AbilityKeys::SlowRefresh, 0.3f), true, A.StatusValue > 0.f ? A.StatusValue : 0.45f);
						else Give(O, Slot, U, EStatus::NoHeal, A.Get(AbilityKeys::NoHealRefresh, 0.6f), false, 0.f);
						for (int32 K = 0; K < Pulses && U.C.bAlive; ++K)
							Damage(O, U, A.Get(AbilityKeys::DamagePerPulse, bDome ? 5.f : 6.f), C, EDamageFlags::Quiet | EDamageFlags::OverTime, Slot);
					}
					else if (bDome) for (int32 K = 0; K < Pulses; ++K) Heal(O, U, A.Get(AbilityKeys::HealPerPulse, 15.f));
				}
			}
		}
		Zones.RemoveAll([](const FZone& Z) { return Z.bDead; });
	}

	// ---- summons ----------------------------------------------------------------------------------------------------

	int32 FOtukenSim::AddSummon(FSimUnit& Owner, const FSummonSpec& S)
	{
		FSummon& M = Summons.AddDefaulted_GetRef();
		M.Id = ++NextId;
		M.Owner = Owner.Index();
		M.S = S;
		M.Pos = S.Pos;
		M.Pos.Z = GroundZ(M.Pos.X, M.Pos.Y);
		M.Yaw = S.Yaw;
		if (OnSummon) OnSummon(M);
		return M.Id;
	}

	void FOtukenSim::StepSummons(float Dt)
	{
		for (FSummon& M : Summons)
		{
			FSimUnit* O = Units.IsValidIndex(M.Owner) ? Units[M.Owner].Get() : nullptr; // wolves keep running if the owner dies
			M.Age += Dt;
			if (M.Age >= M.S.Life || !O) { M.bDead = true; continue; }
			FSimUnit* Best = nullptr;
			float BestD = TNumericLimits<float>::Max();
			for (const TUniquePtr<FSimUnit>& U : Units)
			{
				const FStatusSet& St = U->C.Status;
				if (!U->bActive || !U->C.bAlive || U->C.Team == O->C.Team || St.IsUntouchable() || St.Has(EStatus::Disguise)) continue;
				const float D = SimSpace::Dist2D(U->Pos(), M.Pos);
				if (D <= M.S.HuntRange && D < BestD) { BestD = D; Best = U.Get(); }
			}
			M.Target = Best ? Best->Index() : -1;
			M.BiteT -= Dt;
			if (Best)
			{
				const float Want = SimSpace::YawTo(M.Pos, Best->Pos());
				const float Diff = FMath::FindDeltaAngleRadians(M.Yaw, Want);
				const float Turn = M.S.TurnRate * Dt;
				M.Yaw += FMath::Clamp(Diff, -Turn, Turn);
				const float Reach = Best->Radius() + M.S.BitePad;
				if (BestD > Reach) M.Pos += SimSpace::Forward(M.Yaw) * FMath::Min(M.S.Speed * Dt, BestD - Reach * 0.9f);
				else if (M.BiteT <= 0.f)
				{
					M.BiteT = M.S.BiteInterval;
					Damage(O, *Best, M.S.Bite, M.Pos, EDamageFlags::Ability, M.S.Kind == ESummonKind::SpiritWolf ? EAbilitySlot::Ult : EAbilitySlot::Skill1);
				}
			}
			M.Pos.Y = FMath::Clamp(M.Pos.Y, -WorldConst::FieldHalfX, WorldConst::FieldHalfX);
			M.Pos.X = FMath::Clamp(M.Pos.X, -WorldConst::FieldHalfZ, WorldConst::FieldHalfZ);
			M.Pos.Z = GroundZ(M.Pos.X, M.Pos.Y);
		}
		Summons.RemoveAll([](const FSummon& M) { return M.bDead; });
	}

	// ---- healing sources --------------------------------------------------------------------------------------------

	void FOtukenSim::StepHealing(float Dt)
	{
		// Kits: first living unit in unit order within 1.2 m that wants it; NoHeal never consumes one [FIX 19.4.7].
		for (int32 K = 0; K < Kits.Num(); ++K)
		{
			FHealthKit& Kit = Kits[K];
			if (Kit.Back > 0.f) { Kit.Back -= Dt; continue; }
			for (const TUniquePtr<FSimUnit>& U : Units)
			{
				if (!U->bActive || !MatchRules::HealthKits::Wants(U->C) || SimSpace::Dist2D(U->Pos(), Kit.Pos) > MatchRules::HealthKits::TouchRadius) continue;
				HealRules::Apply(nullptr, U->C, Kit.bBig ? MatchRules::HealthKits::BigHeal : MatchRules::HealthKits::SmallHeal);
				Kit.Back = Kit.bBig ? MatchRules::HealthKits::BigRespawn : MatchRules::HealthKits::SmallRespawn;
				if (OnKitTaken) OnKitTaken(K, U->Index());
				break;
			}
		}
		const bool bSpawnHeal = !Mode || MatchRules::HasSpawnHealing(Mode->Kind());
		for (const TUniquePtr<FSimUnit>& U : Units)
		{
			if (!U->bActive || !U->C.bAlive) continue;
			if (bSpawnHeal && (U->C.Team == 0 || U->C.Team == 1))
			{
				const FVector Home(MatchRules::SpawnZ, MatchRules::SpawnX[U->C.Team], 0.f);
				if (SimSpace::Dist2D(U->Pos(), Home) < MatchRules::SpawnRadius) HealRules::Apply(nullptr, U->C, MatchRules::SpawnHealPerSecond * Dt);
			}
			const EPassive Pk = U->C.Passive;
			if (Pk == EPassive::SheIsNear || Pk == EPassive::SpiritDrum)
			{
				const FAbilityData& A = U->Data(EAbilitySlot::Passive);
				for (const TUniquePtr<FSimUnit>& O : Units)
				{
					if (!O->bActive || !O->C.bAlive || O->C.Team != U->C.Team || SimSpace::Dist2D(O->Pos(), U->Pos()) >= A.Radius) continue;
					HealRules::Apply(&U->C, O->C, A.Heal * Dt * (O.Get() == U.Get() ? A.Get(AbilityKeys::SelfFactor, 0.5f) : 1.f));
				}
			}
		}
	}
}
