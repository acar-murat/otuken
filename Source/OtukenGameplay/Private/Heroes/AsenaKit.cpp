// Asena (SPEC 2.6.2).
#include "HeroKits.h"

namespace Otuken
{
	class FAsenaKit final : public FHeroKit
	{
		virtual bool Alt(FAbilityCtx& X) override { return X.Shoot(); } // Sling
		// Sirius: foes in the 0.55 rad cone (or touching) within 12 m in sight: blind 2 s, reveal 4 s.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.Cone(X.A().Range, X.A().Arc, true)) X.GiveStatuses(*E);
			return true;
		}
		// The Way Out: 20 m/s for 0.26 s, 45 per foe touched, 0.2 s invulnerable; trails dropped by the sim.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			X.Give(X.Me, St::Invuln, X.A().Get(AK::Invuln, 0.2f));
			FDashSpec D = X.Dash(X.Me.Facing(), X.A().Speed);
			D.ContactDamage = X.A().Damage;
			X.StartDash(D);
			return true;
		}
		// Leader of the Pack: 3 wolves 0.6 m ahead at -0.7, 0, +0.7 rad; allies within 15 m: haste 0.3 and sight 8 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const int32 N = static_cast<int32>(A.Get(AK::SummonCount, 3.f));
			for (int32 I = 0; I < N; ++I)
			{
				FSummonSpec M;
				M.Kind = ESummonKind::SpiritWolf;
				M.Yaw = X.Me.Yaw + (I - (N - 1) * 0.5f) * A.Get(AK::SummonSpread, 0.7f);
				M.Pos = X.Me.Pos() + SimSpace::Forward(M.Yaw) * A.Get(AK::SummonAhead, 0.6f);
				M.Life = A.Get(AK::SummonLife, 7.f); M.Speed = A.Get(AK::SummonSpeed, 5.365f); M.TurnRate = A.Get(AK::SummonTurnRate, 10.f);
				M.HuntRange = A.Get(AK::SummonHuntRange, 16.65f); M.Bite = A.Get(AK::SummonBite, 14.f);
				M.BiteInterval = A.Get(AK::SummonBiteInterval, 0.45f); M.BitePad = A.Get(AK::SummonBitePad, 0.2f);
				M.Shape = TEXT("asena");
				X.Summon(M);
			}
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), A.Radius)) X.GiveStatuses(*U);
		}
	};
	TUniquePtr<FHeroKit> MakeAsenaKit() { return MakeUnique<FAsenaKit>(); }
}
