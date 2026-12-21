// Engine-light rules. Units here are the spec's: metres, seconds, radians, Y-up (Unity-style yaw).
// Gameplay converts at the boundary: Unreal centimetres = metres x 100 (see Units below).
#pragma once

#include "CoreMinimal.h"
#include "OtukenEnums.h"

namespace Otuken
{
	class FStatusSet;

	/** Conversion between rule units (metres) and Unreal units (centimetres). */
	namespace Units
	{
		inline constexpr float CmPerMetre = 100.f;
		/** Godot/spec gravity 24 m/s^2 over Unreal's default 980 cm/s^2 (CMC GravityScale, spec 18.2.4). */
		inline constexpr float GravityScale = 2.449f;
		inline constexpr float ToCm(float Metres) { return Metres * CmPerMetre; }
		inline constexpr float ToMetres(float Cm) { return Cm / CmPerMetre; }
	}

	/** World units and engine-wide constants. "M" is the old prototype scale (1.85); values are multiplied out. */
	namespace WorldConst
	{
		inline constexpr float M = 1.85f;

		inline constexpr int32 SimulationHz = 60;
		inline constexpr float SimulationDt = 1.f / SimulationHz;
		inline constexpr int32 BotThinkEveryNTicks = 3; // 20 Hz, staggered by unit index
		inline constexpr int32 SnapshotHz = 15;
		inline constexpr float PulseInterval = 0.5f;    // shared damage/heal-over-time clock

		inline constexpr float Gravity = 24.f;
		inline constexpr float JumpSpeed = 7.5f;        // apex about 1.17 m
		inline constexpr float Acceleration = 12.f;     // vel += (target - vel) * min(1, dt * 12), ground and air
		inline constexpr float CapsuleHeight = 2.f;
		inline constexpr float EyeHeight = 1.62f;
		inline constexpr float HeadLine = 1.5f;
		inline constexpr float ChestHeight = 1.15f;
		inline constexpr float FloorMaxAngleDeg = 48.f;
		inline constexpr float FloorSnap = 0.6f;
		inline constexpr float WallMinSlideAngleDeg = 10.f;
		inline constexpr float PitchLimit = 1.35f;
		inline constexpr float MinMoveSpeed = 0.3f;

		inline constexpr float FieldHalfX = 56.f;
		inline constexpr float FieldHalfZ = 36.f;
		inline constexpr float ProjectileCullMargin = 6.f;
		inline constexpr float ProjectileCullY = -20.f;
		inline constexpr float AntiSinkDepth = 0.35f;

		inline constexpr float HopSlowFraction = 0.3f;
		inline constexpr float HopBelowGround = 0.4f;
		inline constexpr float HopAfter = 0.6f;
		inline constexpr float HopSpeedFactor = 1.2f;
		inline constexpr float HopRest = 0.6f;

		inline constexpr float MaxCraterDepth = 1.2f;
		inline constexpr float NavRebakeDelay = 0.6f;
	}

	/** Damage, heal, pool and ultimate-charge numbers shared by every hero. */
	namespace CombatRules
	{
		inline constexpr float HeadshotMul = 1.5f;
		inline constexpr float GiantHeadshotMul = 3.f;
		inline constexpr float LamentMul = 1.25f;
		inline constexpr float Lament2Mul = 1.5f;
		inline constexpr float NightmareMul = 0.7f;
		inline constexpr float MarkMul = 1.25f;
		inline constexpr float FrontHalfAngle = 1.25f;
		inline constexpr float FeltShieldMul = 0.15f;
		inline constexpr float FeltShieldSpeedMul = 0.6f;
		inline constexpr float ArmourCut = 0.3f;

		inline constexpr float ShieldRegenPerSecond = 35.f;
		inline constexpr float ShieldRegenDelay = 3.f;
		inline constexpr float OverhealthDecayPerSecond = 3.f;

		inline constexpr float UltMax = 100.f;
		inline constexpr float UltPerSecond = 0.9f;
		inline constexpr float UltDamageDivisor = 6.f;
		inline constexpr float UltHealDivisor = 5.f;
		inline constexpr float UltPerKill = 10.f;

		inline constexpr float GuiltTime = 12.f;
		inline constexpr float AssistWindow = 8.f;
		inline constexpr bool AssistHumansOnly = true;
		inline constexpr float StreakWindow = 4.f;

		inline constexpr float AbilityRetryDelay = 0.4f;
		inline constexpr float InitialAltCooldown = 0.f;
		inline constexpr float InitialSkill1Cooldown = 2.f;
		inline constexpr float InitialSkill2Cooldown = 1.f;

		OTUKENCORE_API float GravityFor(EProjectileKind Kind);
	}

	/** Small, deterministic math helpers. */
	namespace CombatMath
	{
		inline constexpr float Pi = 3.14159265358979f;
		inline constexpr float TwoPi = Pi * 2.f;

		/** Yaw 0 looks along +Z, positive turns clockwise seen from above (rule space, not Unreal space). */
		OTUKENCORE_API void Forward(float Yaw, float& OutX, float& OutZ);
		OTUKENCORE_API float YawTo(float FromX, float FromZ, float ToX, float ToZ);
		/** Absolute angle difference in [0, pi]. */
		OTUKENCORE_API float AngleDiff(float A, float B);
		/** True when "from" is within HalfAngle of the facing of a unit at (X, Z) with this yaw. */
		OTUKENCORE_API bool IsFrontal(float X, float Z, float Yaw, float FromX, float FromZ, float HalfAngle = CombatRules::FrontHalfAngle);
		OTUKENCORE_API float Distance2D(float AX, float AZ, float BX, float BZ);
		inline float Clamp01(float V) { return V < 0.f ? 0.f : (V > 1.f ? 1.f : V); }
		inline float Lerp(float A, float B, float T) { return A + (B - A) * T; }
		/** Godot yaw g (direction cos g, sin g on X/Z) to rule yaw (sin u, cos u). */
		inline float YawFromGodot(float GodotYaw) { return Pi * 0.5f - GodotYaw; }
	}

	/** Movement speed formula and vertical step. */
	namespace MovementRules
	{
		/** kit speed x mode mul x 0.6 under Felt Shield x (1 + haste - slow) x 0.5 when pinned, never below 0.3 m/s. */
		OTUKENCORE_API float Speed(float KitSpeed, float ModeMul, const FStatusSet& S);
		/** Exact constant-acceleration step (y += v dt - g dt^2 / 2). */
		OTUKENCORE_API void StepVertical(float& Y, float& VY, float Dt);
		/** One step of the horizontal velocity ease toward the wanted velocity. */
		OTUKENCORE_API float Ease(float Current, float Target, float Dt);
	}

	/** A repeating clock that reports how many pulses happened this step. */
	struct OTUKENCORE_API FPulseClock
	{
		float Interval = WorldConst::PulseInterval;
		float Elapsed = 0.f;

		FPulseClock() = default;
		/** Zones fire on their first frame; unit clocks do not. */
		FPulseClock(float InInterval, bool bFireAtStart)
			: Interval(InInterval), Elapsed(bFireAtStart ? InInterval : 0.f) {}

		int32 Step(float Dt);
	};
}
