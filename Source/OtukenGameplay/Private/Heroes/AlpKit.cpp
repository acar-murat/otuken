// Alp Er Tunga (SPEC 2.6.1).
#include "HeroKits.h"

namespace Otuken
{
	class FAlpKit final : public FHeroKit
	{
		// Short Axe: along normalize(aim + (0, 0, 0.1)).
		virtual bool Alt(FAbilityCtx& X) override { return X.Shoot(); }
		// Felt Shield: frontal x0.15 and own speed x0.6 come from the status in Core.
		virtual bool Skill1(FAbilityCtx& X) override { X.GiveStatuses(X.Me); return true; }
		// Tiger's Leap: 14 m/s along facing with a 7.5 m/s jump; no damage in flight.
		virtual bool Skill2(FAbilityCtx& X) override { X.StartDash(X.Dash(X.Me.Facing(), X.A().Speed)); return true; }
		// Landing: foes within 2.8 m take 40 and are stunned 0.8 s (max with any stun).
		virtual void OnDashEnd(FAbilityCtx& X, const FDashSpec& D, bool bLanded) override
		{
			const FAbilityData& A = X.A();
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), A.Get(AK::LandRadius, A.Radius)))
			{
				X.Damage(*E, A.Damage, X.Me.Pos(), EDamageFlags::Ability | EDamageFlags::Melee);
				X.Give(*E, A.Status, A.StatusTime);
			}
		}
		// Lament of the Brave: source status on Alp; allies within 12 m get Lament and overhealth >= 75.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			X.Give(X.Me, A.Status2, A.Status2Time);
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), A.Radius)) { X.Give(*U, A.Status, A.StatusTime); X.Overhealth(*U, A.Get(AK::Overhealth, 75.f)); }
		}
	};
	TUniquePtr<FHeroKit> MakeAlpKit() { return MakeUnique<FAlpKit>(); }
}
