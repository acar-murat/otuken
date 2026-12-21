// Kara Kam (SPEC 2.6.12).
#include "HeroKits.h"

namespace Otuken
{
	class FKamKit final : public FHeroKit
	{
		// Drumbeat: Kam and allies within 6 m heal 30 and get haste 0.25 for 3 s.
		virtual bool Alt(FAbilityCtx& X) override
		{
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), X.A().Radius)) { X.Heal(*U, X.A().Heal); X.GiveStatuses(*U); }
			return true;
		}
		// Spirit Call: picked ally if hurt (< 98%) or overhealth < 30; else most hurt other ally within 15 m; else fail.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const float Frac = A.Get(AK::FallbackHpFraction, 0.98f);
			FSimUnit* T = X.Pick(false);
			if (T && !(T->C.HealthFraction() < Frac || T->C.Overhealth < A.Get(AK::NeedOverhealthBelow, 30.f))) T = nullptr;
			if (!T) T = X.MostHurtAlly(A.Get(AK::FallbackRange, 15.f), Frac);
			if (!T) return false;
			X.Heal(*T, A.Heal);
			X.Overhealth(*T, A.Get(AK::Overhealth, 30.f));
			return true;
		}
		// Trance: foes within 10 m touching him or within 60 deg of his facing, in sight: blind 1.5 s, slow 0.3.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			for (FSimUnit* E : X.Cone(X.A().Range, X.A().Arc, true)) X.GiveStatuses(*E);
			return true;
		}
		// Spirit Shield: allies within 10 m, Kam included: invuln >= 2.5 s, heal 50% of max health.
		virtual void Ult(FAbilityCtx& X) override
		{
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), X.A().Radius)) { X.Give(*U, X.A().Status, X.A().StatusTime); X.Heal(*U, U->C.MaxHealth * X.A().Get(AK::HealFraction, 0.5f)); }
		}
	};
	TUniquePtr<FHeroKit> MakeKamKit() { return MakeUnique<FKamKit>(); }
}
