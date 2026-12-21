// Tepegoz (SPEC 2.6.5).
#include "HeroKits.h"

namespace Otuken
{
	class FTepegozKit final : public FHeroKit
	{
		// Stamp: foes in the 0.7 rad cone within 6 m in sight take 35 and slow 0.4 for 2 s.
		virtual bool Alt(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.Cone(X.A().Range, X.A().Arc, true)) { X.Damage(*E, X.A().Damage, X.Me.Pos()); X.GiveStatuses(*E); }
			return true;
		}
		// The Peri's Ring: only headshots (or pure damage) hurt him for 5 s.
		virtual bool Skill1(FAbilityCtx& X) override { X.GiveStatuses(X.Me); return true; }
		// Toll of Sheep: swallow the foe nearest the aim within 3.8 m / 0.9 rad (carry, pulses, spit-out in the sim).
		virtual bool Skill2(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			FSimUnit* T = X.Pick(true, A.Range, A.Arc, false);
			if (!T || T->C.Status.Has(St::Swallowed)) return false;
			X.Give(*T, A.Status, A.StatusTime);
			return true;
		}
		// Earthshaker: crater r 3; foes within 4.625 m: stun 1.6 s SET, 6 m/s up, pushed 1.48 m, 70 damage.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const FVector P = X.Me.Pos();
			X.Dig(P.X, P.Y, A.Get(AK::Crater, 3.f));
			for (FSimUnit* E : X.FoesIn(P, A.Radius))
			{
				X.Set(*E, St::Stun, A.StatusTime);
				X.Push(*E, FAbilityCtx::Knock(P, *E, A.Get(AK::Push, 1.48f), A.Get(AK::LaunchUp, 6.f)));
				X.Damage(*E, A.Damage, P, EDamageFlags::Ability | EDamageFlags::Melee);
			}
		}
	};
	TUniquePtr<FHeroKit> MakeTepegozKit() { return MakeUnique<FTepegozKit>(); }
}
