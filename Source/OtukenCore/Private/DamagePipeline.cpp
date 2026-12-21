#include "DamagePipeline.h"
#include "MatchRules.h"

namespace Otuken
{
	FCombatant* FRosterSaveLocator::FindSaver(const FCombatant& Target) const
	{
		return DamagePipeline::FindSoleSurvivor(All, Target);
	}

	FDamageResult DamagePipeline::Apply(FCombatant* Src, FCombatant& Tgt, const FDamageEvent& E, float Now, const IDeathSaveLocator* Saver)
	{
		FDamageResult R;

		// 1
		if (!Tgt.bAlive) { R.Outcome = EDamageOutcome::TargetDead; return R; }
		if (Src && Src->Team == Tgt.Team) { R.Outcome = EDamageOutcome::SameTeam; return R; }
		if (Tgt.bGodMode) { R.Outcome = EDamageOutcome::GodMode; return R; }

		// 2
		if (Src && Src->Index >= 0 && Src->Index < FCombatant::MaxUnits) Tgt.LastHitBy[Src->Index] = Now;

		// 3, 4
		if (!E.IsPure() && Tgt.Status.IsUntouchable()) { R.Outcome = EDamageOutcome::Untouchable; return R; }
		if (Tgt.Status.Has(EStatus::Ring) && !E.IsHeadshot() && !E.IsPure()) { R.Outcome = EDamageOutcome::RingBlocked; return R; }

		float Amt = E.Amount;
		if (Src) Amt *= Src->DamageMul;                                          // 5
		if (E.IsHeadshot()) Amt *= Tgt.HeadshotMul;                              // 6
		if (Src)
		{
			if (Src->Status.Has(EStatus::Lament2)) Amt *= CombatRules::Lament2Mul; // 7
			else if (Src->Status.Has(EStatus::Lament)) Amt *= CombatRules::LamentMul;
			if (Src->Status.Has(EStatus::Nightmare)) Amt *= CombatRules::NightmareMul; // 8
		}
		if (Tgt.Status.Has(EStatus::Mark)) Amt *= CombatRules::MarkMul;          // 9
		if (Src)
		{
			// 10
			if (Src->Passive == EPassive::PackSense && Tgt.Status.Has(EStatus::Reveal)) Amt *= Src->PassiveValue;
			if (Src->Passive == EPassive::Venom && Src->PassiveTime > 0.f) Tgt.Status.Give(EStatus::NoHeal, Src->PassiveTime);
			// 11
			if (Tgt.Passive == EPassive::SeatOfTheSky && Tgt.Y > Src->Y + Tgt.PassiveRange) Amt *= Tgt.PassiveValue;
			// 12
			if (Src->Passive == EPassive::SeventhFloor && Src->Y - Tgt.Y > Src->PassiveRange) Amt *= Src->PassiveValue;
			// 13
			if (Src->Passive == EPassive::Guilt && IsGuiltyToward(Tgt, Src->Team, Now)) Amt *= Src->PassiveValue;
		}
		// 14
		if (CombatMath::IsFrontal(Tgt.X, Tgt.Z, Tgt.Yaw, E.FromX, E.FromZ))
		{
			if (Tgt.Passive == EPassive::BraveMan) Amt *= Tgt.PassiveValue;
			if (Tgt.Status.Has(EStatus::FeltShield)) Amt *= CombatRules::FeltShieldMul;
		}

		R.Amount = Amt;

		// 15
		float Rest = Absorb(Tgt, Amt, R);

		// 16
		if (Rest >= Tgt.Health && Saver)
		{
			if (FCombatant* S = Saver->FindSaver(Tgt))
			{
				Rest = Tgt.Health - 1.f;
				if (Rest < 0.f) Rest = 0.f;
				Tgt.Status.Give(EStatus::Invuln, S->PassiveTime > 0.f ? S->PassiveTime : 0.5f);
				S->bSaveUsed = true;
				R.bSaved = true;
				R.SaverIndex = S->Index;
			}
		}

		// 17
		Tgt.Health -= Rest;
		R.HealthLost = Rest;
		R.Outcome = EDamageOutcome::Applied;
		if (Src)
		{
			Src->Dealt += Amt;
			Src->AddUlt(Amt / CombatRules::UltDamageDivisor);
			if (Src->Passive == EPassive::Tempter) Tgt.AddUlt(-Src->PassiveValue);
		}

		// 18
		if (Tgt.Health <= 0.f)
		{
			Tgt.Health = 0.f;
			R.bKilled = true;
		}
		return R;
	}

	float DamagePipeline::Absorb(FCombatant& T, float D, FDamageResult& R)
	{
		T.SinceAbsorb = 0.f;
		if (D <= 0.f) return 0.f;
		if (T.Overhealth > 0.f)
		{
			const float Take = D < T.Overhealth ? D : T.Overhealth;
			T.Overhealth -= Take;
			D -= Take;
			R.FromOverhealth = Take;
		}
		if (D > 0.f && T.Shield > 0.f)
		{
			const float Take = D < T.Shield ? D : T.Shield;
			T.Shield -= Take;
			D -= Take;
			R.FromShield = Take;
		}
		if (D > 0.f && T.Armour > 0.f)
		{
			const float Keep = 1.f - CombatRules::ArmourCut;
			const float Cut = D * Keep;
			const float Take = Cut < T.Armour ? Cut : T.Armour;
			T.Armour -= Take;
			R.FromArmour = Take;
			D = (Cut - Take) / Keep;
		}
		return D;
	}

	float DamagePipeline::Absorb(FCombatant& T, float D)
	{
		FDamageResult R;
		return Absorb(T, D, R);
	}

	bool DamagePipeline::IsGuiltyToward(const FCombatant& C, int32 Team, float Now)
	{
		return Team >= 0 && Team < FCombatant::MaxTeams && C.GuiltyUntil[Team] > Now;
	}

	FCombatant* DamagePipeline::FindSoleSurvivor(TArrayView<FCombatant* const> All, const FCombatant& Target)
	{
		for (FCombatant* A : All)
		{
			if (!A || A == &Target || !A->bAlive || A->bSaveUsed) continue;
			if (A->Passive != EPassive::SoleSurvivor || A->Team != Target.Team) continue;
			if (A->DistanceTo(Target) <= A->PassiveRange) return A;
		}
		return nullptr;
	}

	// ---- healing ----

	static float FillPool(float& Pool, float Max, float Amount)
	{
		const float Room = Max - Pool;
		if (Room <= 0.f || Amount <= 0.f) return Amount;
		const float Add = Amount < Room ? Amount : Room;
		Pool += Add;
		return Amount - Add;
	}

	float HealRules::Apply(FCombatant* Src, FCombatant& Tgt, float Amount)
	{
		if (!Tgt.bAlive || Amount <= 0.f || Tgt.Status.Has(EStatus::NoHeal)) return 0.f;
		float Left = Amount;
		Left = FillPool(Tgt.Health, Tgt.MaxHealth, Left);
		Left = FillPool(Tgt.Armour, Tgt.MaxArmour, Left);
		Left = FillPool(Tgt.Shield, Tgt.MaxShield, Left);
		const float Actual = Amount - Left;
		if (Src && Actual > 0.f)
		{
			Src->Healed += Actual;
			Src->AddUlt(Actual / CombatRules::UltHealDivisor);
		}
		return Actual;
	}

	void HealRules::GrantOverhealth(FCombatant& Tgt, float AtLeast)
	{
		if (Tgt.Overhealth < AtLeast) Tgt.Overhealth = AtLeast;
	}

	// ---- pools ----

	void PoolRules::Tick(FCombatant& C, float Dt)
	{
		if (!C.bAlive) return;
		C.SinceAbsorb += Dt;
		if (C.Overhealth > 0.f)
		{
			C.Overhealth -= CombatRules::OverhealthDecayPerSecond * Dt;
			if (C.Overhealth < 0.f) C.Overhealth = 0.f;
		}
		if (C.SinceAbsorb >= CombatRules::ShieldRegenDelay && C.Shield < C.MaxShield)
		{
			C.Shield += CombatRules::ShieldRegenPerSecond * Dt;
			if (C.Shield > C.MaxShield) C.Shield = C.MaxShield;
		}
		C.AddUlt(CombatRules::UltPerSecond * Dt);
	}

	// ---- kills ----

	FKillResult KillRules::Apply(FCombatant& Victim, FCombatant* Killer, float Now, TArrayView<FCombatant* const> All)
	{
		FKillResult R;
		R.KillerIndex = Killer ? Killer->Index : -1;
		R.VictimIndex = Victim.Index;

		Victim.bAlive = false;
		Victim.Deaths++;
		Victim.Streak = 0;
		Victim.DeathX = Victim.X;
		Victim.DeathZ = Victim.Z;
		Victim.RespawnTimer = Victim.bIsHuman ? MatchRules::RespawnHuman : MatchRules::RespawnBot;

		// Alp fell during his ult: allies keep the rest of their Lament time as Lament2.
		if (Victim.Status.Has(EStatus::LamentSource))
		{
			R.bLamentFallen = true;
			for (FCombatant* A : All)
			{
				if (!A || A == &Victim || !A->bAlive || A->Team != Victim.Team) continue;
				const float Left = A->Status.Time(EStatus::Lament);
				if (Left > 0.f) A->Status.Give(EStatus::Lament2, Left);
			}
		}

		Victim.Status.ClearAll();
		Victim.Overhealth = 0.f;

		if (Killer && Killer != &Victim)
		{
			Killer->Kills++;
			Killer->AddUlt(CombatRules::UltPerKill);
			if (Victim.Team >= 0 && Victim.Team < FCombatant::MaxTeams)
				Killer->GuiltyUntil[Victim.Team] = Now + CombatRules::GuiltTime;
			Killer->Streak++;
			if (Killer->Streak > Killer->BestStreak) Killer->BestStreak = Killer->Streak;
			Killer->LastKillTime = Now;
			R.KillerStreak = Killer->Streak;
		}

		// Tribute: every living holder within its range gains ult, for any death.
		for (FCombatant* A : All)
		{
			if (!A || !A->bAlive || A->Passive != EPassive::Tribute) continue;
			const float Range = A->PassiveRange > 0.f ? A->PassiveRange : TributeRadius;
			if (CombatMath::Distance2D(A->X, A->Z, Victim.DeathX, Victim.DeathZ) <= Range)
			{
				A->AddUlt(A->PassiveValue);
				R.TributeCount++;
			}
		}

		// Assists: a foe of the victim, not the killer, who hit the victim within the window.
		for (FCombatant* A : All)
		{
			if (!A || A == Killer || A == &Victim || A->Team == Victim.Team) continue;
			if (CombatRules::AssistHumansOnly && !A->bIsHuman) continue;
			if (A->Index < 0 || A->Index >= FCombatant::MaxUnits) continue;
			if (Now - Victim.LastHitBy[A->Index] <= CombatRules::AssistWindow)
			{
				A->Assists++;
				R.Assists.Add(A->Index);
			}
		}
		return R;
	}

	void KillRules::Respawn(FCombatant& C)
	{
		C.bAlive = true;
		C.RespawnTimer = 0.f;
		C.Status.ClearAll();
		C.Refill();
		C.Status.Set(EStatus::Invuln, MatchRules::SpawnProtection);
		C.bSaveUsed = false;
		C.ResetHitTable();
	}

	void KillRules::Revive(FCombatant& C, float HealthFraction, float Overhealth, float Invuln)
	{
		C.bAlive = true;
		C.RespawnTimer = 0.f;
		C.Status.ClearAll();
		C.Armour = C.MaxArmour;
		C.Shield = C.MaxShield;
		C.Health = C.MaxHealth * HealthFraction;
		C.Overhealth = Overhealth;
		C.Status.Give(EStatus::Invuln, Invuln);
		C.bSaveUsed = false;
	}

	void KillRules::ChangeHero(FCombatant& C, const FHeroStats& Hero, const FAbilityData* PassiveData)
	{
		C.ApplyHero(Hero, PassiveData);
		C.Ult = 0.f;
		C.Status.ClearAll();
	}
}
