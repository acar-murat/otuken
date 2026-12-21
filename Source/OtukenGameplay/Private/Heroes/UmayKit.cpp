// Umay (SPEC 2.6.4).
#include "HeroKits.h"

namespace Otuken
{
	class FUmayKit final : public FHeroKit
	{
		// Mother's Blessing: 90 to every ally within 4.4 m, Umay included.
		virtual bool Alt(FAbilityCtx& X) override
		{
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), X.A().Radius)) X.Heal(*U, X.A().Heal);
			return true;
		}
		// Cradle String: picked ally, else the most hurt other ally (< 98%) within 15 m in sight, else fail.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			FSimUnit* T = X.Pick(false);
			if (!T) T = X.MostHurtAlly(A.Get(AK::FallbackRange, 15.f), A.Get(AK::FallbackHpFraction, 0.98f));
			if (!T) return false;
			X.Give(*T, A.Status, A.StatusTime); // pulses, pull and break run in the sim
			return true;
		}
		// Od Ana's Spark: lobbed ember that leaves an ember zone.
		virtual bool Skill2(FAbilityCtx& X) override { return X.Shoot(); }
		// Return of the Soul: revive allies who fell within 15 m; living allies within 6 m: health to max, invuln >= 2 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const FVector P = X.Me.Pos();
			for (const TUniquePtr<FSimUnit>& U : X.Sim.Units)
			{
				const FCombatant& C = U->C;
				if (!U->bActive || C.bAlive || C.Team != X.Me.C.Team) continue;
				if (CombatMath::Distance2D(C.DeathX, C.DeathZ, P.Y, P.X) > A.Get(AK::ReviveRange, 15.f)) continue;
				X.Revive(*U, A.Get(AK::ReviveHealthFraction, 0.5f), A.Get(AK::ReviveOverhealth, 50.f), A.Get(AK::ReviveInvuln, 2.f));
			}
			for (FSimUnit* U : X.AlliesIn(P, A.Get(AK::HealRadius, A.Radius))) { X.SetHealth(*U, U->C.MaxHealth); X.Give(*U, St::Invuln, A.StatusTime); }
		}
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& Spec, const FVector& At, FSimUnit* Target) override
		{
			const FAbilityData& A = X.A();
			if (Spec.Slot == EAbilitySlot::Fire)
			{
				if (Target && Target->C.Team == X.Me.C.Team) X.Heal(*Target, A.Heal); // an ally hit is healed 20, the bolt stops
			}
			else if (Spec.Slot == EAbilitySlot::Skill2)
				X.AddZone({ EZoneKind::Ember, At, A.Get(AK::ZoneRadius, 3.f), A.Get(AK::ZoneLife, 4.f), EAbilitySlot::Skill2 });
		}
	};
	TUniquePtr<FHeroKit> MakeUmayKit() { return MakeUnique<FUmayKit>(); }
}
