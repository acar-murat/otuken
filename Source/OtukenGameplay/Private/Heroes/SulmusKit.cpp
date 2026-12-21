// Sulmus (SPEC 2.6.7).
#include "HeroKits.h"

namespace Otuken
{
	class FSulmusKit final : public FHeroKit
	{
		static constexpr float CometHeight = 24.f, CometRadius = 0.3f;

		// Hex Fan: 5 bolts at yaw offsets -2..+2 x 0.12 rad.
		virtual bool Alt(FAbilityCtx& X) override
		{
			const int32 N = static_cast<int32>(X.A().Get(AK::Count, 5.f));
			for (int32 I = 0; I < N; ++I) X.Shoot((I - (N - 1) * 0.5f) * X.A().Get(AK::Spread, 0.12f));
			return true;
		}
		// Lead Astray: a unit hit gets astray 2.5 s.
		virtual bool Skill1(FAbilityCtx& X) override { return X.Shoot(); }
		// Up From Below: under 1.5 s and a steerable dash at 2 x speed.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			X.Give(X.Me, A.Status, A.StatusTime);
			X.StartDash(X.Dash(X.Me.Facing(), X.Me.Hero->Stats.MoveSpeed * A.Get(AK::SpeedMul, 2.f)));
			return true;
		}
		// Black Comet: bot target, else the first world hit of a 45 m aim ray, else 20 m ahead; falls for 1.2 s.
		virtual void Ult(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const float Ray = A.Get(AK::AimRay, 45.f);
			FVector Point;
			FSimUnit* T = X.IsBot() ? X.Pick(true, Ray, 0.6f, false) : nullptr;
			if (T) Point = T->Pos();
			else if (!(X.Sim.World && X.Sim.World->Raycast(X.Me.Eye(), X.Me.Eye() + X.Me.AimDir() * Ray, Point)))
				Point = X.Me.Pos() + X.Me.Facing() * A.Get(AK::FallbackAhead, 20.f);
			Point.Y = FMath::Clamp(Point.Y, -WorldConst::FieldHalfX, WorldConst::FieldHalfX);
			Point.X = FMath::Clamp(Point.X, -WorldConst::FieldHalfZ, WorldConst::FieldHalfZ);
			Point.Z = X.Sim.GroundZ(Point.X, Point.Y);
			const float Fall = A.Get(AK::FallTime, A.Duration > 0.f ? A.Duration : 1.2f);
			FShotSpec C;
			C.Origin = Point + FVector(0, 0, CometHeight); C.Dir = -FVector::UpVector;
			C.Speed = CometHeight / Fall; C.Range = CometHeight - 0.01f; C.Radius = CometRadius;
			C.Kind = EProjectileKind::Curse; C.bPierce = true; C.bGhost = true; C.Slot = EAbilitySlot::Ult;
			X.Shoot(C); // lands at the end of its range, exactly on the ground point
		}
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& Spec, const FVector& At, FSimUnit* Target) override
		{
			const FAbilityData& A = X.A();
			if (Spec.Slot == EAbilitySlot::Skill1)
			{
				if (Target && Target->C.Team != X.Me.C.Team) X.Give(*Target, A.Status, A.StatusTime);
				return;
			}
			if (Spec.Slot != EAbilitySlot::Ult || Target) return;
			// Blast: crater r 3; foes within 4.5 m take 130 x (1 - 0.6 d / 4.5) and 5 m/s up.
			X.Dig(At.X, At.Y, A.Get(AK::Crater, 3.f));
			for (FSimUnit* E : X.FoesIn(At, A.Radius))
			{
				const float D = SimSpace::Dist2D(E->Pos(), At);
				X.Damage(*E, A.Damage * (1.f - A.Get(AK::Falloff, 0.6f) * D / A.Radius), At);
				X.Push(*E, FVector(0, 0, A.Get(AK::LaunchUp, 5.f)));
			}
		}
	};
	TUniquePtr<FHeroKit> MakeSulmusKit() { return MakeUnique<FSulmusKit>(); }
}
