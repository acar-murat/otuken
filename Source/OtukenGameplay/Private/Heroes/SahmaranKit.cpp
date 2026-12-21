// Sahmaran (SPEC 2.6.11).
#include "HeroKits.h"

namespace Otuken
{
	class FSahmaranKit final : public FHeroKit
	{
		// Venom Spit: lobbed, no damage; leaves a poison pool with ember rules.
		virtual bool Alt(FAbilityCtx& X) override { return X.Shoot(); }
		// Serpent's Gaze: picked foe within 14 m: root 1.5 s (ends dashes), reveal 3 s. No target = fail.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			FSimUnit* T = X.Pick(true);
			if (!T) return false;
			X.GiveStatuses(*T);
			X.CancelDash(*T);
			return true;
		}
		// Shed Skin: clear slow, root, burn, noheal; heal 60, haste 0.5 / 2 s, invuln >= 0.4 s. Never fails.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			for (EStatus Id : { St::Slow, St::Root, St::Burn, St::NoHeal }) X.Remove(X.Me, Id);
			X.Heal(X.Me, X.A().Heal);
			X.GiveStatuses(X.Me);
			return true;
		}
		// Queen of Serpents: dome zone (Copper Palace rules), r 6 for 6 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			X.AddZone({ EZoneKind::Dome, X.Me.Pos(), X.A().Radius, X.A().Duration, EAbilitySlot::Ult });
		}
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& Spec, const FVector& At, FSimUnit* Target) override
		{
			if (Spec.Slot != EAbilitySlot::Alt) return;
			X.AddZone({ EZoneKind::Ember, At, X.A().Get(AK::ZoneRadius, 3.f), X.A().Get(AK::ZoneLife, 4.f), EAbilitySlot::Alt });
		}
	};
	TUniquePtr<FHeroKit> MakeSahmaranKit() { return MakeUnique<FSahmaranKit>(); }
}
