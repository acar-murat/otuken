// Mergen (SPEC 2.6.3).
#include "HeroKits.h"

namespace Otuken
{
	class FMergenKit final : public FHeroKit
	{
	public:
		/** Bow: lerp(30, 60, clamp((since last shot - 0.4) / 1)); aiming down (pitch < -0.05) flies x1.25 faster. */
		static float ChargedDamage(const FAbilityData& A, float SinceFire)
		{
			const float K = FMath::Clamp((SinceFire - A.Get(AK::ChargeDelay, 0.4f)) / A.Get(AK::ChargeTime, 1.f), 0.f, 1.f);
			return FMath::Lerp(A.Damage, A.Get(AK::ChargeMax, 60.f), K);
		}
		virtual bool Fire(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			const float SpeedMul = X.Me.Pitch < A.Get(AK::DownAimPitch, -0.05f) ? A.Get(AK::DownAimSpeedMul, 1.25f) : 1.f;
			return X.Shoot(0.f, ChargedDamage(A, X.Me.SinceFire), SpeedMul);
		}
		// Hunter's Snare: lobbed; lands as a snare zone (max 2, oldest expires).
		virtual bool Alt(FAbilityCtx& X) override { return X.Shoot(); }
		// Judgment: mark the picked foe; no target = fail.
		virtual bool Skill1(FAbilityCtx& X) override
		{
			FSimUnit* T = X.Pick(true);
			if (!T) return false;
			X.GiveStatuses(*T);
			return true;
		}
		// White Horse: speed x2.9 for 0.8 s along velocity (> 0.5 m/s) or facing; steerable.
		virtual bool Skill2(FAbilityCtx& X) override
		{
			const FAbilityData& A = X.A();
			FVector V = X.Me.Vel(); V.Z = 0;
			const FVector Dir = V.Size() > A.Get(AK::MinVelocity, 0.5f) ? V.GetSafeNormal() : X.Me.Facing();
			X.StartDash(X.Dash(Dir, X.Me.Hero->Stats.MoveSpeed * A.Get(AK::SpeedMul, 2.9f)));
			return true;
		}
		// Arrow of Tengri: piercing ghost arrow; homing and trench run in the sim from its data.
		virtual void Ult(FAbilityCtx& X) override { X.Shoot(); }
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& Spec, const FVector& At, FSimUnit* Target) override
		{
			if (Spec.Slot != EAbilitySlot::Alt) return;
			const FAbilityData& A = X.A();
			X.AddZone({ EZoneKind::Snare, At, A.Get(AK::ZoneRadius, 1.3f), A.Get(AK::ZoneLife, 20.f), EAbilitySlot::Alt });
		}
	};
	TUniquePtr<FHeroKit> MakeMergenKit() { return MakeUnique<FMergenKit>(); }
}
