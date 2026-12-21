// Ulgen (SPEC 2.6.10).
#include "HeroKits.h"

namespace Otuken
{
	class FUlgenKit final : public FHeroKit
	{
		// Thunderclap: foes within 4 m take 30 and slow 0.4 for 1.5 s. Never fails.
		virtual bool Alt(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), X.A().Radius)) { X.Damage(*E, X.A().Damage, X.Me.Pos()); X.GiveStatuses(*E); }
			return true;
		}
		// Sky Ward: player picks; bot takes the most hurt other ally below 60%; else himself. Overhealth >= 80.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			FSimUnit* T = X.IsBot() ? X.MostHurtAlly(A.Range, A.Get(AK::HurtFraction, 0.6f)) : X.Pick(false);
			X.Overhealth(T ? *T : X.Me, A.Get(AK::Overhealth, 80.f));
			return true;
		}
		// Lightning: picked foe within 30 m: 60 damage and blind 1 s. No target = fail.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			FSimUnit* T = X.Pick(true);
			if (!T) return false;
			X.Damage(*T, X.A().Damage, X.Me.Pos());
			X.Give(*T, X.A().Status, X.A().StatusTime);
			return true;
		}
		// Wrath of the Sky: foes within 9 m: 110 damage, rooted 1.2 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), X.A().Radius)) { X.Damage(*E, X.A().Damage, X.Me.Pos()); X.Give(*E, X.A().Status, X.A().StatusTime); }
		}
	};
	TUniquePtr<FHeroKit> MakeUlgenKit() { return MakeUnique<FUlgenKit>(); }
}
