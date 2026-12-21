// Bozkurt (SPEC 2.6.9).
#include "HeroKits.h"

namespace Otuken
{
	class FBozkurtKit final : public FHeroKit
	{
		// Howl: picked foe within 25 m: reveal 5 s, mark 4 s. No target = fail.
		virtual bool Alt(FAbilityCtx& X) override
		{
			FSimUnit* T = X.Pick(true);
			if (!T) return false;
			X.GiveStatuses(*T);
			return true;
		}
		// Ergenekon Path: trail zone (r 2.2, 4 s) at the start, then the wolf dash (40 per foe). No invulnerability.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			X.AddZone({ EZoneKind::Trail, X.Me.Pos(), A.Get(AK::TrailRadius, 2.2f), A.Get(AK::TrailLife, 4.f), EAbilitySlot::Skill1 });
			FDashSpec D = X.Dash(X.Me.Facing(), A.Speed);
			D.ContactDamage = A.Damage;
			X.StartDash(D);
			return true;
		}
		// Keen Nose: foes within 20 m revealed 4 s; he gets haste 0.3 for 3 s. Never fails.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), A.Radius)) X.Give(*E, A.Status, A.StatusTime);
			X.Give(X.Me, A.Status2, A.Status2Time, A.Status2Value);
			return true;
		}
		// Grey Wolf's Road: allies within 14 m haste 0.35 / 6 s and overhealth >= 50; foes within 30 m revealed 6 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			for (FSimUnit* U : X.AlliesIn(X.Me.Pos(), A.Get(AK::AllyRadius, A.Radius))) { X.Give(*U, A.Status, A.StatusTime, A.StatusValue); X.Overhealth(*U, A.Get(AK::Overhealth, 50.f)); }
			for (FSimUnit* E : X.FoesIn(X.Me.Pos(), A.Get(AK::FoeRadius, 30.f))) X.Give(*E, A.Status2, A.Status2Time);
		}
	};
	TUniquePtr<FHeroKit> MakeBozkurtKit() { return MakeUnique<FBozkurtKit>(); }
}
