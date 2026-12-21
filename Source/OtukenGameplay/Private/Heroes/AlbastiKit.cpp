// Albasti (SPEC 2.6.6).
#include "HeroKits.h"

namespace Otuken
{
	class FAlbastiKit final : public FHeroKit
	{
		// Lung Thief: 17 m/s lunge for 0.2 s; 35 per foe touched, she heals 35 per foe.
		virtual bool Alt(FAbilityCtx& X) override
		{
			FDashSpec D = X.Dash(X.Me.Facing(), X.A().Speed);
			D.ContactDamage = X.A().Damage;
			D.ContactHeal = X.A().Heal;
			X.StartDash(D);
			return true;
		}
		// Ride the Chest: picked foe within 9 m (bots 0.8 rad); fail if already pinned.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			FSimUnit* T = X.Pick(true);
			if (!T || T->C.Status.Has(St::Pinned)) return false;
			X.Give(*T, A.Status, A.StatusTime);
			X.Give(X.Me, A.Status2, A.Status2Time);
			return true;
		}
		// Shapeshift: a random enemy with a different hero; disguise value = catalog index + 1. Fail if none.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			TArray<FSimUnit*> Valid;
			for (const TUniquePtr<FSimUnit>& U : X.Sim.Units)
				if (U->bActive && U->C.Team != X.Me.C.Team && U->C.HeroKey != X.Me.C.HeroKey) Valid.Add(U.Get());
			if (Valid.Num() == 0) return false;
			const FSimUnit* Shape = Valid[FMath::Min(Valid.Num() - 1, static_cast<int32>(X.Random01() * Valid.Num()))];
			const FAbilityData& A = X.A();
			X.Give(X.Me, A.Status, A.StatusTime, HeroCatalog::IndexOf(Shape->C.HeroKey) + 1.f);
			X.Give(X.Me, A.Status2, A.Status2Time, A.Status2Value);
			return true;
		}
		// Nightmare: every foe within 16 m, no sight needed.
		virtual void Ult(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), X.A().Radius)) X.GiveStatuses(*E);
		}
	};
	TUniquePtr<FHeroKit> MakeAlbastiKit() { return MakeUnique<FAlbastiKit>(); }
}
