#include "CombatRules.h"
#include "StatusSet.h"
#include <cmath>

namespace Otuken
{
	float CombatRules::GravityFor(EProjectileKind Kind)
	{
		switch (Kind)
		{
		case EProjectileKind::Axe: return 9.f;
		case EProjectileKind::Stone: return 3.f;
		case EProjectileKind::VenomSpit: return 6.f; // own kind, gravity 6 (SPEC 19.9.3)
		case EProjectileKind::Snare: return 14.f;
		case EProjectileKind::Ember: return 14.f;
		default: return 0.f;
		}
	}

	void CombatMath::Forward(float Yaw, float& OutX, float& OutZ)
	{
		OutX = std::sin(Yaw);
		OutZ = std::cos(Yaw);
	}

	float CombatMath::YawTo(float FromX, float FromZ, float ToX, float ToZ)
	{
		return std::atan2(ToX - FromX, ToZ - FromZ);
	}

	float CombatMath::AngleDiff(float A, float B)
	{
		float D = std::fmod(A - B, TwoPi);
		if (D < 0.f) D += TwoPi;
		if (D > Pi) D = TwoPi - D;
		return D;
	}

	bool CombatMath::IsFrontal(float X, float Z, float Yaw, float FromX, float FromZ, float HalfAngle)
	{
		return AngleDiff(YawTo(X, Z, FromX, FromZ), Yaw) < HalfAngle;
	}

	float CombatMath::Distance2D(float AX, float AZ, float BX, float BZ)
	{
		const float DX = AX - BX, DZ = AZ - BZ;
		return std::sqrt(DX * DX + DZ * DZ);
	}

	float MovementRules::Speed(float KitSpeed, float ModeMul, const FStatusSet& S)
	{
		float V = KitSpeed * ModeMul;
		if (S.Has(EStatus::FeltShield)) V *= CombatRules::FeltShieldSpeedMul;
		V *= 1.f + S.Value(EStatus::Haste) - S.Value(EStatus::Slow);
		if (S.Has(EStatus::Pinned)) V *= 0.5f;
		return V < WorldConst::MinMoveSpeed ? WorldConst::MinMoveSpeed : V;
	}

	void MovementRules::StepVertical(float& Y, float& VY, float Dt)
	{
		Y += VY * Dt - 0.5f * WorldConst::Gravity * Dt * Dt;
		VY -= WorldConst::Gravity * Dt;
	}

	float MovementRules::Ease(float Current, float Target, float Dt)
	{
		float K = Dt * WorldConst::Acceleration;
		if (K > 1.f) K = 1.f;
		return Current + (Target - Current) * K;
	}

	int32 FPulseClock::Step(float Dt)
	{
		Elapsed += Dt;
		int32 Count = 0;
		while (Interval > 0.f && Elapsed >= Interval)
		{
			Elapsed -= Interval;
			++Count;
		}
		return Count;
	}
}
