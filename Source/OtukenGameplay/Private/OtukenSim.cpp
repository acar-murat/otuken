// Match loop, units, damage/heal/status plumbing, carries, dashes, kills (Godot match.gd / abilities.gd order).
#include "OtukenSim.h"
#include "OtukenModes.h"

namespace Otuken
{
	static int32 SI(EStatus S) { return static_cast<int32>(S); }

	FSimUnit::FSimUnit()
	{
		for (int32 I = 0; I < UE_ARRAY_COUNT(StatusSrc); ++I) { StatusSrc[I] = -1; StatusSlot[I] = EAbilitySlot::Fire; }
	}
	FSimUnit::~FSimUnit() = default;

	void FSimUnit::Sync()
	{
		const FVector P = Pos();
		C.X = P.Y; C.Z = P.X; C.Y = P.Z; C.Yaw = Yaw;
	}

	FOtukenSim::FOtukenSim() = default;
	FOtukenSim::~FOtukenSim() = default;

	TArray<FCombatant*> FOtukenSim::Combatants() const
	{
		TArray<FCombatant*> All;
		for (const TUniquePtr<FSimUnit>& U : Units) if (U->bActive) All.Add(&U->C);
		return All;
	}

	// ---- roster -------------------------------------------------------------------------------------------------

	void FOtukenSim::ApplyHero(FSimUnit& U, const FString& Key, bool bChange)
	{
		const FHeroSpec* H = HeroCatalog::Get(Key);
		if (!H) H = &HeroCatalog::All()[0];
		U.Hero = H;
		if (bChange) KillRules::ChangeHero(U.C, H->Stats, &H->Passive());
		else U.C.ApplyHero(H->Stats, &H->Passive());
		U.Kit = FHeroKit::Make(H->Stats.Key);
		U.Ammo = H->Stats.Magazine;
		U.ReloadT = 0.f;
	}

	FSimUnit& FOtukenSim::AddUnit(const FString& HeroKey, int32 Team, ISimBody* Body, bool bHuman, bool bBot)
	{
		TUniquePtr<FSimUnit>& Ptr = Units.Add_GetRef(MakeUnique<FSimUnit>());
		FSimUnit& U = *Ptr;
		U.C.Index = Units.Num() - 1;
		U.C.Team = (Mode && Mode->Kind() == EGameModeKind::Ffa) ? U.C.Index : Team;
		U.C.bIsHuman = bHuman;
		U.bBot = bBot;
		U.Body = Body;
		U.SpawnSlot = Rng.RandRange(0, MatchRules::TeamSize - 1);
		ApplyHero(U, HeroKey, false);
		U.Yaw = MatchRules::SpawnYaw(U.C.Team == 1 ? 1 : 0);
		if (Body) { Body->Teleport(SpawnFor(U)); Body->SetVelocity(FVector::ZeroVector); }
		U.Sync();
		ApplyBodyState(U);
		return U;
	}

	void FOtukenSim::RemoveUnit(int32 Index)
	{
		FSimUnit* U = UnitAt(Index);
		if (!U) return;
		ClearLinks(*U);
		if (U->C.bAlive && Mode) { U->C.bAlive = false; Mode->OnKilled(*this, *U, nullptr); }
		U->bActive = false;
		U->Body = nullptr;
	}

	void FOtukenSim::StartMatch(EGameModeKind Kind)
	{
		Mode = FModeRules::Make(Kind);
		Time = 0.f;
		Projectiles.Reset(); Zones.Reset(); Summons.Reset();
		if (Kind == EGameModeKind::Ffa) for (TUniquePtr<FSimUnit>& U : Units) U->C.Team = U->C.Index;
		Mode->Setup(*this);
		if (Kits.Num() == 0) DefaultKits();
		RespawnAll();
	}

	void FOtukenSim::DefaultKits()
	{
		Kits.Reset();
		Kits.Add({ FVector(14.f, 0.f, 0.f), true }); Kits.Add({ FVector(-14.f, 0.f, 0.f), true });
		for (float SX : { -1.f, 1.f }) for (float SY : { -1.f, 1.f }) Kits.Add({ FVector(18.f * SX, 25.f * SY, 0.f), false });
	}

	FVector FOtukenSim::SpawnFor(const FSimUnit& U)
	{
		FVector P;
		if (Mode && Mode->Kind() == EGameModeKind::Ffa)
		{
			// 12 outer + 4 inner candidates; the one farthest from the nearest living hero, plus 0..6 m noise (SPEC 7.6.2).
			float Best = -1.f;
			for (int32 I = 0; I < 16; ++I)
			{
				const bool bOuter = I < 12;
				const float A = bOuter ? FMath::DegreesToRadians(15.f + 30.f * I) : FMath::DegreesToRadians(45.f + 90.f * (I - 12));
				const float RX = bOuter ? 39.2f : 16.8f, RZ = bOuter ? 24.5f : 12.6f;
				const FVector C(FMath::Sin(A) * RZ, FMath::Cos(A) * RX, 0.f);
				float Near = 999.f;
				for (const TUniquePtr<FSimUnit>& O : Units)
					if (O.Get() != &U && O->bActive && O->C.bAlive) Near = FMath::Min(Near, SimSpace::Dist2D(O->Pos(), C));
				const float Score = Near + Rng.FRandRange(0.f, 6.f);
				if (Score > Best) { Best = Score; P = C; }
			}
		}
		else P = SimSpace::SpawnPoint(U.C.Team == 1 ? 1 : 0, U.SpawnSlot);
		P.Z = GroundZ(P.X, P.Y) + 0.05f;
		return P;
	}

	void FOtukenSim::Respawn(FSimUnit& U)
	{
		if (!U.PendingHero.IsEmpty()) { ApplyHero(U, U.PendingHero, true); U.PendingHero.Reset(); }
		ClearLinks(U);
		KillRules::Respawn(U.C);
		if (U.bDashing) { U.bDashing = false; if (U.Body) U.Body->SetDash(false, FVector::ZeroVector, 0.f, false); }
		U.Extra = FVector::ZeroVector;
		U.Ammo = U.MaxAmmo();
		U.ReloadT = 0.f;
		U.SpawnSlot = Rng.RandRange(0, MatchRules::TeamSize - 1);
		const FVector P = SpawnFor(U);
		U.Yaw = (Mode && Mode->Kind() == EGameModeKind::Ffa) ? SimSpace::YawTo(P, FVector::ZeroVector) : MatchRules::SpawnYaw(U.C.Team == 1 ? 1 : 0);
		if (U.Body) { U.Body->Teleport(P); U.Body->SetVelocity(FVector::ZeroVector); U.Body->OnRespawn(); }
		U.Sync();
		ApplyBodyState(U);
		if (OnRespawn) OnRespawn(U.Index());
	}

	void FOtukenSim::RespawnAll()
	{
		for (TUniquePtr<FSimUnit>& U : Units) if (U->bActive) Respawn(*U);
	}

	bool FOtukenSim::ChangeHero(FSimUnit& U, const FString& Key)
	{
		if (!HeroCatalog::Get(Key) || Key == U.C.HeroKey) return false;
		for (const TUniquePtr<FSimUnit>& O : Units)
			if (O.Get() != &U && O->bActive && O->C.Team == U.C.Team && (O->C.HeroKey == Key || O->PendingHero == Key)) return false;
		const FVector Home(MatchRules::SpawnZ, MatchRules::SpawnX[U.C.Team == 1 ? 1 : 0], 0.f);
		const bool bHomeTeam = U.C.Team == 0 || U.C.Team == 1;
		if (U.C.bAlive && bHomeTeam && SimSpace::Dist2D(U.Pos(), Home) <= MatchRules::HeroChangeRadius)
		{
			ClearLinks(U);
			ApplyHero(U, Key, true);
			U.PendingHero.Reset();
			ApplyBodyState(U);
		}
		else U.PendingHero = Key;
		return true;
	}

	// ---- the tick -----------------------------------------------------------------------------------------------

	void FOtukenSim::Step(float Dt)
	{
		if (OnBeforeStep) OnBeforeStep(*this, Dt); // bots write their commands here
		Time += Dt;
		++TickCount;
		for (int32 I = 0; I < Units.Num(); ++I) if (Units[I]->bActive) StepUnit(*Units[I], Dt);
		StepDashes(Dt);
		StepProjectiles(Dt);
		StepZones(Dt);
		StepSummons(Dt);
		StepHealing(Dt);
		if (Mode && !bPractice && !Mode->IsOver()) Mode->Step(*this, Dt);
		for (TUniquePtr<FSimUnit>& U : Units) if (U->bActive) U->Sync();
	}

	void FOtukenSim::StepUnit(FSimUnit& U, float Dt)
	{
		U.Sync();
		for (float& T : U.Cd) T -= Dt;
		U.SinceFire += Dt;
		if (U.ReloadT > 0.f && (U.ReloadT -= Dt) <= 0.f) { U.ReloadT = 0.f; U.Ammo = U.MaxAmmo(); }
		TArray<EStatus> Ended;
		U.C.Status.Tick(Dt, &Ended);
		for (EStatus E : Ended) OnStatusEnded(U, E);

		if (!U.C.bAlive)
		{
			if (U.C.RespawnTimer > 0.f && !(Mode && Mode->IsOver()))
			{
				U.C.RespawnTimer -= Dt;
				if (U.C.RespawnTimer <= 0.f) Respawn(U);
			}
			ApplyBodyState(U);
			return;
		}

		StepLinks(U);
		for (int32 N = U.Pulse.Step(Dt); N > 0 && U.C.bAlive; --N) UnitPulse(U);
		if (!U.C.bAlive) return;
		PoolRules::Tick(U.C, Dt);
		Carry(U);

		const FSimCommand& Cmd = U.Cmd;
		U.Yaw = Cmd.Yaw;
		U.Pitch = SimSpace::ClampPitch(Cmd.Pitch);
		ApplyBodyState(U);
		if (bPractice && !U.C.bIsHuman) return;

		const FStatusSet& S = U.C.Status;
		if (!S.CanAct() || S.Has(EStatus::Under)) return;
		if (Cmd.Has(ECommandButtons::Reload)) TryReload(U);
		if (Cmd.Has(ECommandButtons::Fire) && S.CanFire()) TryFire(U);
		if (Cmd.Has(ECommandButtons::Alt) && S.CanFire()) TrySlot(U, EAbilitySlot::Alt);
		if (Cmd.Has(ECommandButtons::Skill1)) TrySlot(U, EAbilitySlot::Skill1);
		if (Cmd.Has(ECommandButtons::Skill2)) TrySlot(U, EAbilitySlot::Skill2);
		if (Cmd.Has(ECommandButtons::Ult)) TryUlt(U);
	}

	void FOtukenSim::ApplyBodyState(FSimUnit& U)
	{
		if (!U.Body) return;
		const FStatusSet& S = U.C.Status;
		const bool bAlive = U.C.bAlive;
		const float Speed = MovementRules::Speed(U.Hero->Stats.MoveSpeed, Mode ? Mode->SpeedMul(U) : 1.f, S);
		const bool bCan = bAlive && S.CanMove() && !S.Has(EStatus::Swallowed) && !S.Has(EStatus::Riding);
		U.Body->SetMoveState(Speed, bCan, S.Has(EStatus::Astray), U.Extra);
		const bool bGhost = !bAlive || S.IsGhost();
		const bool bInvisible = !bAlive || S.Has(EStatus::Swallowed) || S.Has(EStatus::Riding) || S.IsSunk();
		const bool bCarried = bAlive && (S.Has(EStatus::Swallowed) || S.Has(EStatus::Riding));
		if (bGhost != U.bGhostApplied || bInvisible != U.bCarriedApplied)
		{
			U.Body->SetGhost(bGhost, bInvisible);
			U.bGhostApplied = bGhost;
			U.bCarriedApplied = bInvisible;
		}
		U.Body->SetCarried(bCarried);
	}

	// ---- slots (Godot _try_fire / _try_slot / _try_ult) --------------------------------------------------------------

	bool FOtukenSim::TryFire(FSimUnit& U)
	{
		if (U.Cd[0] > 0.f || !U.C.bAlive || !U.Kit || U.IsReloading()) return false;
		if (U.MaxAmmo() > 0 && U.Ammo <= 0) { TryReload(U); return false; }
		U.Cd[0] = U.Data(EAbilitySlot::Fire).Cooldown;
		if (U.MaxAmmo() > 0 && --U.Ammo <= 0) U.ReloadT = U.Hero->Stats.ReloadTime; // auto-reload when empty
		BreakDisguise(U);
		FAbilityCtx X{ *this, U, EAbilitySlot::Fire };
		U.Kit->Fire(X);
		U.SinceFire = 0.f;
		++U.FireCount;
		if (OnAbility) OnAbility(U.Index(), EAbilitySlot::Fire);
		return true;
	}

	bool FOtukenSim::TrySlot(FSimUnit& U, EAbilitySlot Slot)
	{
		const int32 I = static_cast<int32>(Slot);
		if (I < 1 || I > 3 || U.Cd[I] > 0.f || !U.C.bAlive || !U.Kit) return false;
		FAbilityCtx X{ *this, U, Slot };
		const bool bOk = Slot == EAbilitySlot::Alt ? U.Kit->Alt(X) : (Slot == EAbilitySlot::Skill1 ? U.Kit->Skill1(X) : U.Kit->Skill2(X));
		if (!bOk) { U.Cd[I] = CombatRules::AbilityRetryDelay; return false; }
		if (!(Slot == EAbilitySlot::Skill2 && U.C.HeroKey == TEXT("albasti"))) BreakDisguise(U);
		U.ReloadT = 0.f; // abilities cancel a reload
		U.Cd[I] = U.Data(Slot).Cooldown;
		if (OnAbility) OnAbility(U.Index(), Slot);
		return true;
	}

	bool FOtukenSim::TryUlt(FSimUnit& U)
	{
		if (U.C.Ult < CombatRules::UltMax || !U.C.bAlive || !U.C.Status.CanAct() || !U.Kit) return false;
		U.C.Ult = 0.f;
		U.ReloadT = 0.f;
		BreakDisguise(U);
		FAbilityCtx X{ *this, U, EAbilitySlot::Ult };
		U.Kit->Ult(X);
		if (OnAbility) OnAbility(U.Index(), EAbilitySlot::Ult);
		return true;
	}

	bool FOtukenSim::TryReload(FSimUnit& U)
	{
		if (!U.C.bAlive || U.MaxAmmo() <= 0 || U.IsReloading() || U.Ammo >= U.MaxAmmo()) return false;
		U.ReloadT = U.Hero->Stats.ReloadTime;
		return true;
	}

	void FOtukenSim::BreakDisguise(FSimUnit& U)
	{
		if (U.C.Status.Has(EStatus::Disguise)) RemoveStatus(U, EStatus::Disguise);
	}

	// ---- damage, healing, statuses ----------------------------------------------------------------------------------

	FDamageResult FOtukenSim::Damage(FSimUnit* Src, FSimUnit& Tgt, float Amount, const FVector& From, EDamageFlags F, EAbilitySlot Slot)
	{
		if (Src) Src->Sync();
		Tgt.Sync();
		const TArray<FCombatant*> All = Combatants();
		const FRosterSaveLocator Saver(All);
		const FDamageResult R = DamagePipeline::Apply(Src ? &Src->C : nullptr, Tgt.C, FDamageEvent(Amount, From.Y, From.X, F), Time, &Saver);
		if (!R.Landed()) return R;

		const bool bHead = EnumHasAnyFlags(F, EDamageFlags::Headshot);
		const bool bOverTime = EnumHasAnyFlags(F, EDamageFlags::Quiet | EDamageFlags::OverTime);
		const bool bMelee = EnumHasAnyFlags(F, EDamageFlags::Melee);
		const bool bUlt = Slot == EAbilitySlot::Ult && !bOverTime;
		const bool bProjectile = EnumHasAnyFlags(F, EDamageFlags::Projectile);
		const bool bHeavy = Src && Src->Hero && Src->Hero->Stats.Kit == EKit::Tank;
		if (OnHit)
		{
			FHitEvent E;
			E.SourceIndex = Src ? Src->Index() : -1;
			E.TargetIndex = Tgt.Index();
			E.Kind = FHitEvent::KindOf(R, bHead, bOverTime);
			E.Amount = R.Amount;
			E.bMelee = bMelee; E.bUlt = bUlt; E.bKilled = R.bKilled;
			const FVector At = Tgt.Pos() + FVector(0, 0, bHead ? 1.7f : 1.1f); // sim space, metres
			E.X = At.X; E.Y = At.Y; E.Z = At.Z;
			E.Hitstop = bOverTime ? 0.f : FHitEvent::HitstopFor(bMelee, bUlt, bHeavy, bProjectile);
			OnHit(E);
		}
		if (R.bKilled) Kill(Tgt, Src);
		return R;
	}

	float FOtukenSim::Heal(FSimUnit* Src, FSimUnit& Tgt, float Amount)
	{
		return HealRules::Apply(Src ? &Src->C : nullptr, Tgt.C, Amount);
	}

	void FOtukenSim::Give(FSimUnit* Src, EAbilitySlot Slot, FSimUnit& Tgt, EStatus Id, float T, bool bValue, float V, bool bSet)
	{
		if (!Tgt.C.bAlive || Id == EStatus::None) return;
		FStatusSet& S = Tgt.C.Status;
		if (bSet) { S.Set(Id, T); if (bValue && S.Has(Id)) S.Give(Id, 0.f, V); }
		else if (bValue) S.Give(Id, T, V);
		else S.Give(Id, T);
		if (Src) { Tgt.StatusSrc[SI(Id)] = Src->Index(); Tgt.StatusSlot[SI(Id)] = Slot; }
		if (Id == EStatus::Root || Id == EStatus::Swallowed || Id == EStatus::Hidden) EndDash(Tgt, false); // SPEC 4.3.1
		ApplyBodyState(Tgt);
	}

	void FOtukenSim::RemoveStatus(FSimUnit& U, EStatus Id)
	{
		if (!U.C.Status.Has(Id)) return;
		U.C.Status.Remove(Id);
		OnStatusEnded(U, Id);
	}

	void FOtukenSim::Push(FSimUnit& U, const FVector& V)
	{
		const FStatusSet& S = U.C.Status;
		if (!U.C.bAlive || !U.Body || S.Has(EStatus::Swallowed) || S.Has(EStatus::Riding) || S.Has(EStatus::Hidden)) return;
		U.Body->AddVelocity(V);
	}

	void FOtukenSim::OnStatusEnded(FSimUnit& U, EStatus Id)
	{
		switch (Id)
		{
		case EStatus::Swallowed: SpitOut(U); break;
		case EStatus::Riding: ThrowOff(U); break;
		case EStatus::Tether: U.Extra = FVector::ZeroVector; break;
		default: break;
		}
		ApplyBodyState(U);
	}

	/** Toll of Sheep ends: 2.2 m in front of the giant, 6 m/s forward and 4 up, stunned 0.4 s (SPEC 2.6.5.5). */
	void FOtukenSim::SpitOut(FSimUnit& U)
	{
		U.C.Status.Remove(EStatus::Swallowed);
		FSimUnit* Giant = UnitAt(U.StatusSrc[SI(EStatus::Swallowed)]);
		ApplyBodyState(U);
		if (!Giant || !U.C.bAlive || !U.Body) return;
		const FAbilityData& A = Giant->Data(U.StatusSlot[SI(EStatus::Swallowed)]);
		const FVector F = Giant->Facing();
		FVector P = Giant->Pos() + F * A.Get(AbilityKeys::SpitAhead, 2.2f);
		P.Z = FMath::Max(P.Z, GroundZ(P.X, P.Y));
		U.Body->Teleport(P);
		U.Body->SetVelocity(F * A.Get(AbilityKeys::SpitSpeed, 6.f) + FVector(0, 0, A.Get(AbilityKeys::SpitUp, 4.f)));
		Give(Giant, U.StatusSlot[SI(EStatus::Swallowed)], U, EStatus::Stun, A.Get(AbilityKeys::SpitStun, 0.4f), false, 0.f);
	}

	/** Ride the Chest ends: thrown back at 4 m/s with 5 up; the target is freed (SPEC 2.6.6.4). */
	void FOtukenSim::ThrowOff(FSimUnit& Rider)
	{
		Rider.C.Status.Remove(EStatus::Riding);
		for (TUniquePtr<FSimUnit>& T : Units)
			if (T->StatusSrc[SI(EStatus::Pinned)] == Rider.Index() && T->C.Status.Has(EStatus::Pinned)) { T->C.Status.Remove(EStatus::Pinned); ApplyBodyState(*T); }
		ApplyBodyState(Rider);
		if (!Rider.C.bAlive || !Rider.Body) return;
		const FAbilityData& A = Rider.Data(Rider.StatusSlot[SI(EStatus::Riding)]);
		FVector P = Rider.Pos();
		P.Z = FMath::Max(P.Z, GroundZ(P.X, P.Y) + 0.1f);
		Rider.Body->Teleport(P);
		Rider.Body->SetVelocity(-Rider.Facing() * A.Get(AbilityKeys::ThrowBack, 4.f) + FVector(0, 0, A.Get(AbilityKeys::ThrowUp, 5.f)));
	}

	FSimUnit* FOtukenSim::RideTarget(const FSimUnit& Rider) const
	{
		for (const TUniquePtr<FSimUnit>& T : Units)
			if (T->bActive && T->C.bAlive && T->C.Status.Has(EStatus::Pinned) && T->StatusSrc[SI(EStatus::Pinned)] == Rider.Index()) return T.Get();
		return nullptr;
	}

	void FOtukenSim::Carry(FSimUnit& U)
	{
		if (!U.Body) return;
		const FStatusSet& S = U.C.Status;
		if (S.Has(EStatus::Swallowed))
		{
			if (FSimUnit* G = UnitAt(U.StatusSrc[SI(EStatus::Swallowed)]))
				U.Body->Teleport(G->Pos() + FVector(0, 0, G->Data(U.StatusSlot[SI(EStatus::Swallowed)]).Get(AbilityKeys::CarryUp, 0.6f)));
		}
		else if (S.Has(EStatus::Riding))
		{
			if (FSimUnit* T = RideTarget(U)) U.Body->Teleport(T->Pos() + FVector(0, 0, 1.f) - T->Facing() * 0.3f);
		}
		else return;
		U.Body->SetVelocity(FVector::ZeroVector);
	}

	/** Tether pull and break; ride ends on a dead or untouchable target. */
	void FOtukenSim::StepLinks(FSimUnit& U)
	{
		const FStatusSet& S = U.C.Status;
		U.Extra = FVector::ZeroVector;
		if (S.Has(EStatus::Tether))
		{
			FSimUnit* Src = UnitAt(U.StatusSrc[SI(EStatus::Tether)]);
			const float D = Src ? SimSpace::Dist2D(U.Pos(), Src->Pos()) : 999.f;
			const FAbilityData* A = Src ? &Src->Data(U.StatusSlot[SI(EStatus::Tether)]) : nullptr;
			if (!Src || !Src->C.bAlive || D > A->Get(AbilityKeys::BreakRange, 18.f)) RemoveStatus(U, EStatus::Tether);
			else if (D > A->Get(AbilityKeys::PullBeyond, 5.f))
			{
				Give(Src, EAbilitySlot::Skill1, U, EStatus::Pulled, 0.1f, false, 0.f);
				U.Extra = SimSpace::FlatDir(U.Pos(), Src->Pos()) * A->Get(AbilityKeys::PullSpeed, 6.f);
			}
		}
		if (S.Has(EStatus::Riding))
		{
			FSimUnit* T = RideTarget(U);
			if (!T || T->C.Status.IsUntouchable()) RemoveStatus(U, EStatus::Riding);
		}
	}

	/** The shared 0.5 s pulse (SPEC 3.8.2): burn, swallow, ride, tether, hidden. */
	void FOtukenSim::UnitPulse(FSimUnit& U)
	{
		const FStatusSet& S = U.C.Status;
		if (S.Has(EStatus::Burn)) PulseDamage(U, EStatus::Burn, 2.5f, EDamageFlags::Quiet | EDamageFlags::OverTime);
		if (S.Has(EStatus::Swallowed)) PulseDamage(U, EStatus::Swallowed, 15.f, EDamageFlags::Pure | EDamageFlags::Quiet | EDamageFlags::OverTime);
		if (S.Has(EStatus::Pinned)) PulseDamage(U, EStatus::Pinned, 12.5f, EDamageFlags::OverTime);
		if (!U.C.bAlive) return;
		if (S.Has(EStatus::Tether)) PulseHeal(U, EStatus::Tether, 12.5f);
		if (S.Has(EStatus::Hidden)) PulseHeal(U, EStatus::Hidden, 10.f);
	}

	void FOtukenSim::PulseDamage(FSimUnit& U, EStatus Id, float Fallback, EDamageFlags F)
	{
		if (!U.C.bAlive) return;
		FSimUnit* Src = UnitAt(U.StatusSrc[SI(Id)]);
		const EAbilitySlot Slot = U.StatusSlot[SI(Id)];
		const float Amt = Src ? Src->Data(Slot).Get(AbilityKeys::DamagePerPulse, Fallback) : Fallback;
		Damage(Src, U, Amt, Src ? Src->Pos() : U.Pos(), F, Slot);
	}

	void FOtukenSim::PulseHeal(FSimUnit& U, EStatus Id, float Fallback)
	{
		FSimUnit* Src = UnitAt(U.StatusSrc[SI(Id)]);
		Heal(Src, U, Src ? Src->Data(U.StatusSlot[SI(Id)]).Get(AbilityKeys::HealPerPulse, Fallback) : Fallback);
	}

	// ---- kills ------------------------------------------------------------------------------------------------------

	void FOtukenSim::Kill(FSimUnit& Victim, FSimUnit* Killer)
	{
		Victim.Sync();
		const FKillResult KR = KillRules::Apply(Victim.C, Killer ? &Killer->C : nullptr, Time, Combatants());
		EndDash(Victim, false);
		ClearLinks(Victim);
		if (Victim.Body) Victim.Body->SetVelocity(FVector::ZeroVector);
		for (FZone& Z : Zones) if (Z.Owner == Victim.Index() && Z.S.Kind == EZoneKind::Dome) Z.bDead = true; // Copper Palace stops
		if (Mode) Mode->OnKilled(*this, Victim, Killer);
		ApplyBodyState(Victim);
		if (OnKill) OnKill(KR);
	}

	/** Release everyone this unit swallowed, rode or tethered (death, respawn, hero change). */
	void FOtukenSim::ClearLinks(FSimUnit& U)
	{
		for (TUniquePtr<FSimUnit>& O : Units)
		{
			if (O.Get() == &U || !O->bActive) continue;
			if (O->C.Status.Has(EStatus::Swallowed) && O->StatusSrc[SI(EStatus::Swallowed)] == U.Index()) SpitOut(*O);
			if (O->C.Status.Has(EStatus::Pinned) && O->StatusSrc[SI(EStatus::Pinned)] == U.Index()) { O->C.Status.Remove(EStatus::Pinned); ApplyBodyState(*O); }
			if (O->C.Status.Has(EStatus::Riding) && !RideTarget(*O)) RemoveStatus(*O, EStatus::Riding);
		}
		for (int32& S : U.StatusSrc) S = -1;
		U.Extra = FVector::ZeroVector;
	}

	void FOtukenSim::Revive(FSimUnit& U, float Fraction, float Over, float Invuln)
	{
		if (U.C.bAlive) return;
		KillRules::Revive(U.C, Fraction, Over, Invuln);
		const FVector P(U.C.DeathZ, U.C.DeathX, GroundZ(U.C.DeathZ, U.C.DeathX) + 0.05f);
		if (U.Body) { U.Body->Teleport(P); U.Body->SetVelocity(FVector::ZeroVector); U.Body->OnRespawn(); }
		U.Sync();
		ApplyBodyState(U);
		if (OnRevive) OnRevive(U.Index());
	}

	// ---- dashes -----------------------------------------------------------------------------------------------------

	void FOtukenSim::StartDash(FSimUnit& U, const FDashSpec& D)
	{
		const FStatusSet& S = U.C.Status;
		if (!U.C.bAlive || S.Has(EStatus::Root) || S.Has(EStatus::Swallowed) || S.Has(EStatus::Hidden)) return;
		U.bDashing = true;
		U.Dash = D;
		U.DashT = 0.f;
		U.DashTrailT = 0.f;
		U.DashHit.Reset();
		FVector Dir = D.Dir; Dir.Z = 0;
		U.DashDir = Dir.SizeSquared() > 1e-6 ? Dir.GetSafeNormal() : U.Facing();
		if (U.Body)
		{
			U.Body->SetDash(true, U.DashDir, D.Speed, D.bSteer);
			if (D.JumpUp > 0.f) U.Body->AddVelocity(FVector(0, 0, D.JumpUp));
		}
	}

	void FOtukenSim::EndDash(FSimUnit& U, bool bLanded)
	{
		if (!U.bDashing) return;
		U.bDashing = false;
		if (U.Body) U.Body->SetDash(false, FVector::ZeroVector, 0.f, false);
		if (U.C.bAlive && U.Kit) { FAbilityCtx X{ *this, U, U.Dash.Slot }; U.Kit->OnDashEnd(X, U.Dash, bLanded); }
	}

	void FOtukenSim::StepDashes(float Dt)
	{
		static constexpr float TrailInterval = 0.07f, TrailRadius = 1.4f, TrailLife = 5.f; // shared wolf-dash rule [19.9.2]
		for (int32 I = 0; I < Units.Num(); ++I)
		{
			FSimUnit& U = *Units[I];
			if (!U.bActive || !U.bDashing) continue;
			const FDashSpec D = U.Dash;
			U.DashT += Dt;
			if (D.ContactDamage > 0.f || D.ContactHeal > 0.f)
			{
				for (TUniquePtr<FSimUnit>& E : Units)
				{
					if (!E->bActive || !E->C.bAlive || E->C.Team == U.C.Team || U.DashHit.Contains(E->Index())) continue;
					if (SimSpace::Dist2D(E->Pos(), U.Pos()) >= U.Radius() + E->Radius() + D.ContactPad) continue;
					U.DashHit.Add(E->Index());
					if (D.ContactDamage > 0.f) Damage(&U, *E, D.ContactDamage, U.Pos(), EDamageFlags::Ability | EDamageFlags::Melee, D.Slot);
					if (D.ContactHeal > 0.f) Heal(&U, U, D.ContactHeal);
				}
			}
			const FAbilityData& A = U.Data(D.Slot);
			float Haste;
			if (A.TryGet(AbilityKeys::TrailHaste, Haste))
			{
				U.DashTrailT -= Dt;
				if (U.DashTrailT <= 0.f)
				{
					U.DashTrailT += A.Get(AbilityKeys::TrailInterval, TrailInterval);
					AddZone(U, { EZoneKind::Trail, U.Pos(), TrailRadius, TrailLife, D.Slot });
				}
			}
			if (!U.bDashing) continue;
			if (U.DashT >= D.Duration) EndDash(U, U.Grounded());
			else if (D.EndAfter > 0.f && U.DashT >= D.EndAfter && U.Grounded()) EndDash(U, true);
		}
	}

	void FOtukenSim::Dig(float X, float Y, float R)
	{
		if (World) World->Dig(X, Y, R);
		if (OnDig) OnDig(X, Y, R);
	}
}
