// Local, cosmetic feel (docs/SPEC.md 4.5-4.6) and the movement numbers. Pure: tested without a world.
// Nothing here writes host state or touches time dilation.
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"

namespace Otuken
{
	/** Godot movement model (SPEC 4.1): the numbers the CMC is tuned to, in metres. */
	namespace MoveModel
	{
		/** Godot's look rate: 0.0024 rad per mouse count, times sensitivity 0.4-2.0. */
		inline constexpr float MouseRadPerCount = 0.0024f;
		inline constexpr float MinSensitivity = 0.4f, MaxSensitivity = 2.f;
		/** CMC values in centimetres. */
		inline constexpr float JumpZVelocityCm = WorldConst::JumpSpeed * Units::CmPerMetre;  // 750
		inline constexpr float CapsuleHalfHeightCm = WorldConst::CapsuleHeight * 50.f;        // 100
		inline constexpr float EyeAboveCentreCm = (WorldConst::EyeHeight - WorldConst::CapsuleHeight * 0.5f) * Units::CmPerMetre; // 62
		/** One horizontal step as the CMC does it (axis-wise ease, same on ground and in air). */
		inline FVector2D EaseVelocity(const FVector2D& Vel, const FVector2D& Target, float Dt)
		{
			return FVector2D(MovementRules::Ease(Vel.X, Target.X, Dt), MovementRules::Ease(Vel.Y, Target.Y, Dt));
		}
		/** Jump apex height (m) and air time (s) for a given gravity scale on Unreal's 980 cm/s^2. */
		inline float ApexFor(float GravityScale) { const float G = 9.8f * GravityScale; return WorldConst::JumpSpeed * WorldConst::JumpSpeed / (2.f * G); }
		inline float AirTimeFor(float GravityScale) { return 2.f * WorldConst::JumpSpeed / (9.8f * GravityScale); }
	}

	/** Viewmodel kick and swing, bob, trauma shake and FOV kick. One per local player. */
	struct OTUKENGAMEPLAY_API FViewFeel
	{
		static constexpr float ShakeMaxAngleDeg = 2.5f; // trauma 1 ~ Godot's strongest shake

		float Kick = 0.f, Swing = 0.f, Trauma = 0.f, FovKick = 0.f, FovPeak = 0.f, Clock = 0.f;
		bool bMoving = false;
		float ShakeScale = 1.f; // settings slider 0..1

		/** Own shot on the press frame (predicted). Melee heroes swing instead of kicking. */
		void OnShot(bool bMelee) { Kick = 1.f; if (bMelee && Swing <= 0.f) Swing = 1.f; }
		void AddTrauma(float T) { Trauma = FMath::Clamp(Trauma + T, 0.f, 1.f); }
		/** +4 dash, +6 ult; never past base + 8. */
		void OnFovKick(float Deg) { FovKick = FMath::Min(FeelDefaults::FovKickMax, FMath::Max(FovKick, Deg)); FovPeak = FovKick; }
		void Tick(float Dt, float Speed2D);
		float Shake() const { return Trauma * Trauma * ShakeScale; }
		/** Shake rotation (deg): pitch, yaw, roll from smooth noise. */
		FRotator ShakeRotation() const;
		/** Player setting (Settings > FOV), vertical degrees. */
		float FovBase = FeelDefaults::FovBase;
		float VerticalFov() const { return FovBase + FovKick; }
		/** Viewmodel root offset (camera space, cm: X forward, Y right, Z up) and pitch (deg). */
		FVector ViewmodelOffset(bool bMelee) const;
		float ViewmodelPitchDeg(bool bMelee) const { return FMath::RadiansToDegrees(0.1f * (bMelee ? 0.f : Kick)); }
		/** Right-hand swing angle (rad) about (0.4, 0, 1): 0.9 sin(pi s), s running 0 -> 1. */
		float SwingAngle() const { return Swing > 0.f ? FeelDefaults::MeleeSwingAmplitude * FMath::Sin(PI * (1.f - Swing)) : 0.f; }
		/** Unreal wants horizontal FOV: convert the spec's vertical FOV for an aspect ratio. */
		static float HorizontalFov(float VerticalDeg, float Aspect);
	};

	/** First / third person rig (SPEC 4.5): local only, never replicated. Godot's shoulder numbers. */
	struct OTUKENGAMEPLAY_API FCameraRig
	{
		static constexpr float TpsBack = 1.5f * WorldConst::M;   // 2.775 m
		static constexpr float TpsRight = 0.36f * WorldConst::M; // 0.666 m
		static constexpr float TpsUp = 0.14f * WorldConst::M;    // 0.259 m
		static constexpr float MinDist = 0.3f;
		static constexpr float EaseOut = 4.f;
		static constexpr float AimRange = 120.f;

		bool bThirdPerson = false; // PC default first person
		float Shoulder = 1.f;      // +1 right, -1 left

		void Toggle() { bThirdPerson = !bThirdPerson; }
		void SwapShoulder() { Shoulder = -Shoulder; }
		/** Spring-arm socket offset (cm) from the eye: right and up. */
		FVector SocketOffsetCm() const { return FVector(0.f, Shoulder * TpsRight * 100.f, TpsUp * 100.f); }
		float ArmLengthCm() const { return TpsBack * 100.f; }
		bool ShowsViewmodel(bool bAlive) const { return bAlive && !bThirdPerson; }
		bool ShowsOwnBody() const { return bThirdPerson; }
		/** Godot's pull-in: snap in when blocked, ease back out at 4/s. */
		static float StepDistance(float Current, float Want, float Dt)
		{
			Want = FMath::Max(MinDist, Want);
			return Want < Current ? Want : FMath::Lerp(Current, Want, 1.f - FMath::Exp(-Dt * EaseOut));
		}
		/** Yaw/pitch (rad) from the eye toward a crosshair hit point, so shots land where the camera points. */
		static void AimAt(const FVector& Eye, const FVector& Target, float& OutYaw, float& OutPitch)
		{
			const FVector D = (Target - Eye).GetSafeNormal();
			OutYaw = FMath::Atan2(D.Y, D.X);
			OutPitch = FMath::Asin(FMath::Clamp(D.Z, -1.0, 1.0));
		}
	};
}
