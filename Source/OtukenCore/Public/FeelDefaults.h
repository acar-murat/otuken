#pragma once

#include "CoreMinimal.h"

namespace Otuken
{
	struct FDamageResult;

	/**
	 * Game-feel numbers from docs/SPEC.md 4.6, as engine-light defaults. The tunable copy (a Developer Settings
	 * object in OtukenSettings) starts from these. G = Godot parity, P = proposed, tune on a device.
	 *
	 * Golden rule (4.6.1): everything here except the "simulation" group is LOCAL and COSMETIC. It never writes
	 * host state and never changes global time dilation; slow motion only in killcam / replay.
	 */
	namespace FeelDefaults
	{
		// hit marker (G), px
		inline constexpr float MarkerInnerRadius = 8.f, MarkerOuterRadius = 17.f, MarkerOuterHead = 22.f, MarkerOuterKill = 24.f;
		inline constexpr float MarkerPopScale = 1.35f, MarkerPopTime = 0.08f;
		inline constexpr float MarkerLife = 0.3f, MarkerLifeKill = 0.45f, KillRingRadius = 30.f;
		// damage numbers (G)
		inline constexpr float DamageNumberMergeGap = 1.f, DamageNumberSize = 34.f, DamageNumberSizeHead = 42.f;
		inline constexpr float DamageNumberSwell = 1.45f, DamageNumberSwellTime = 0.12f, DamageNumberLife = 1.4f;
		// hit sounds (G + P throttle)
		inline constexpr float HitTickDb = -9.f, HitTickLength = 0.035f, HitTickMinInterval = 0.05f;
		inline constexpr float HeadshotDb = -3.f, HeadshotLength = 0.16f;
		// flashes (P hit flash, G hurt)
		inline constexpr float HitFlash = 0.08f;
		inline constexpr float HurtFlash = 0.45f;
		inline constexpr float HitArcFade = 1.2f, HitArcMerge = 2.f;
		inline constexpr int32 HitArcMax = 6;
		// trauma shake (P): shake = trauma^2
		inline constexpr float TraumaDamageTaken = 0.15f;
		inline constexpr float TraumaExplosionNear = 0.3f;
		inline constexpr float TraumaEnemyUltNear = 0.6f;
		inline constexpr float TraumaSlamNear = 0.2f, TraumaSlamRange = 8.f;
		inline constexpr float TraumaOwnFire = 0.f;
		inline constexpr float TraumaDecayPerSecond = 1.2f;
		inline constexpr float ShakeMaxRollDeg = 1.5f;
		inline constexpr float GodotShakeScale = 0.02f, GodotShakeDecay = 2.5f;
		// viewmodel and melee swing (G)
		inline constexpr float ViewKickZ = 0.06f, ViewKickPitch = 0.1f, ViewKickDecay = 8.f;
		inline constexpr float MeleeSwingAmplitude = 0.9f, MeleeSwingDecay = 4.f;
		// FOV kick (P)
		inline constexpr float FovKickDash = 4.f, FovKickUlt = 6.f, FovKickReturn = 0.2f, FovBase = 72.f, FovKickMax = 8.f;
		// local hitstop (P): melee and ult hits only, never projectiles
		inline constexpr float HitstopLight = 0.05f;
		inline constexpr float HitstopHeavy = 0.09f;
		inline constexpr float HitstopCap = 0.12f;
		inline constexpr float HitstopEarthshaker = 0.15f; // test value, above the cap on purpose
		// impact frame (P)
		inline constexpr float ImpactFrame = 0.033f;
		// low HP (G)
		inline constexpr float LowHpFraction = 0.3f, LowHpPulse = 5.f;
		// haptics (G + P throttle)
		inline constexpr float HapticKill = 0.045f, HapticKillStrength = 0.8f, HapticHead = 0.018f, HapticHeadStrength = 0.4f, HapticThrottle = 0.08f;
		// response targets
		inline constexpr float ResponseTarget = 0.1f, ResponseTargetPhone = 0.03f;

		// ---- simulation (NOT cosmetic: identical on host and clients) [DECIDE] ----
		inline constexpr float CoyoteTime = 0.1f;
		inline constexpr float InputBuffer = 0.12f;
	}

	/** Feedback tier of a confirmed hit. */
	enum class EHitKind : uint8
	{
		Body = 0,
		Headshot,
		Absorbed, // only pools took it
		OverTime, // DoT and zone pulses: quiet, no marker or tick
		Kill,
	};

	/** The single hit-feedback event. Consumers (UI, audio, vfx) are cosmetic only. */
	struct OTUKENCORE_API FHitEvent
	{
		int32 SourceIndex = -1;
		int32 TargetIndex = -1;
		EHitKind Kind = EHitKind::Body;
		float Amount = 0.f;
		bool bMelee = false;
		bool bUlt = false;
		bool bKilled = false;
		float X = 0.f, Y = 0.f, Z = 0.f;
		float Hitstop = 0.f;

		static EHitKind KindOf(const FDamageResult& R, bool bHeadshot, bool bOverTime);
		/** Melee and ult hits only (never projectiles): light 50 ms, heavy 90 ms, capped at 120 ms. */
		static float HitstopFor(bool bMelee, bool bUlt, bool bHeavy, bool bProjectile);
	};
}
