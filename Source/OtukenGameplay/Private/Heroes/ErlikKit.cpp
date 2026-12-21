// Erlik (SPEC 2.6.8).
#include "HeroKits.h"

namespace Otuken
{
	class FErlikKit final : public FHeroKit
	{
		// Anvil Strike: foes in the 0.9 rad cone within 3 m: 40 damage, 5 m/s up, pushed 1.6 m outward.
		virtual bool Alt(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			for (FSimUnit* E : X.Cone(A.Range, A.Arc, true))
			{
				X.Damage(*E, A.Damage, X.Me.Pos());
				X.Push(*E, FAbilityCtx::Knock(X.Me.Pos(), *E, A.Get(AK::Push, 1.6f), A.Get(AK::LaunchUp, 5.f)));
			}
			return true;
		}
		// Judge of the Dead: never fails. Shade at the nearest fallen foe within 15 m in its shape, else 1.2 m ahead.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const FVector P = X.Me.Pos();
			const FSimUnit* Best = nullptr;
			float BD = A.Get(AK::SearchRange, 15.f);
			for (const TUniquePtr<FSimUnit>& U : X.Sim.Units)
			{
				if (!U->bActive || U->C.bAlive || U->C.Team == X.Me.C.Team) continue;
				const float D = CombatMath::Distance2D(U->C.DeathX, U->C.DeathZ, P.Y, P.X);
				if (D <= BD) { BD = D; Best = U.Get(); }
			}
			FSummonSpec M;
			M.Kind = ESummonKind::Shade;
			M.Yaw = X.Me.Yaw;
			if (Best) { M.Pos = FVector(Best->C.DeathZ, Best->C.DeathX, P.Z); M.Shape = Best->C.HeroKey; }
			else
			{
				M.Pos = P + X.Me.Facing() * A.Get(AK::FallbackAhead, 1.2f);
				TArray<FString> Horde;
				for (const FHeroSpec& H : HeroCatalog::All()) if (H.Stats.Side == ESide::ErlikHorde) Horde.Add(H.Stats.Key);
				M.Shape = Horde[FMath::Min(Horde.Num() - 1, static_cast<int32>(X.Random01() * Horde.Num()))];
			}
			M.Life = A.Get(AK::SummonLife, 8.f); M.Speed = A.Get(AK::SummonSpeed, 4.44f);
			M.Bite = A.Get(AK::SummonBite, 18.f); M.BiteInterval = A.Get(AK::SummonBiteInterval, 0.5f);
			X.Summon(M);
			return true;
		}
		// Hidden Soil: ally nearest the aim within 15 m / 0.4 rad, else himself (heal pulses in the sim).
		virtual bool Skill2(FAbilityCtx& X) override
		{
			FSimUnit* T = X.Pick(false);
			X.Give(T ? *T : X.Me, X.A().Status, X.A().StatusTime);
			return true;
		}
		// Copper Palace: dome at his feet (ends when he dies).
		virtual void Ult(FAbilityCtx& X) override
		{
			X.AddZone({ EZoneKind::Dome, X.Me.Pos(), X.A().Radius, X.A().Duration, EAbilitySlot::Ult });
		}
		// Tamu Fire: a foe hit burns 3 s; on any impact allies within 2.5 m, Erlik included, heal 12.
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& Spec, const FVector& At, FSimUnit* Target) override
		{
			if (Spec.Slot != EAbilitySlot::Fire) return;
			const FAbilityData& A = X.A();
			if (Target && Target->C.Team != X.Me.C.Team) X.Give(*Target, A.Status, A.StatusTime);
			for (FSimUnit* U : X.AlliesIn(At, A.Get(AK::ImpactHealRadius, 2.5f))) X.Heal(*U, A.Get(AK::ImpactHeal, 12.f));
		}
	};
	TUniquePtr<FHeroKit> MakeErlikKit() { return MakeUnique<FErlikKit>(); }
}
