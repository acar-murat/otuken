#pragma once

#include "CoreMinimal.h"
#include "OtukenEnums.h"

namespace Otuken
{
	struct FCombatant;

	/** Rules shared by every mode, plus one nested namespace of constants per mode. */
	namespace MatchRules
	{
		inline constexpr int32 TeamSize = 5;
		inline constexpr int32 MaxPlayers = 10;
		inline constexpr float RespawnHuman = 5.f;
		inline constexpr float RespawnBot = 6.f;
		inline constexpr float SpawnProtection = 1.5f;
		inline constexpr float SpawnHealPerSecond = 70.f;
		inline constexpr float SpawnRadius = 3.3f;
		inline constexpr float SpawnRingRadius = 1.48f;
		inline constexpr float HeroChangeRadius = 10.f;
		inline constexpr float NavWaitTimeout = 20.f;
		inline constexpr float LoadWaitTimeout = 25.f;
		inline constexpr float SpawnX[2] = { -50.f, 50.f };
		inline constexpr float SpawnZ = 0.f;

		/** Team 0 faces +X, team 1 faces -X (rule yaw). */
		OTUKENCORE_API float SpawnYaw(int32 Team);
		/** Slot on the half ring: angle = slot/5*pi - pi/2 + pi/10, mirrored for team 1. */
		OTUKENCORE_API void SpawnSlot(int32 Team, int32 Slot, float& OutX, float& OutZ);
		OTUKENCORE_API float MatchTime(EGameModeKind Mode);
		inline bool HasSpawnHealing(EGameModeKind Mode) { return Mode != EGameModeKind::Ffa; }

		namespace Control
		{
			inline constexpr float MatchTime = 360.f;
			inline constexpr float PointX = 0.f, PointZ = 0.f, PointRadius = 3.4f;
			inline constexpr float CaptureBase = 16.f;
			inline constexpr float CapturePerUnit = 6.f;
			inline constexpr float DecayRate = 12.f;
			inline constexpr float ScorePerSecond = 1.4f;
			inline constexpr float WinScore = 100.f;
			inline constexpr float ContestedCap = 99.f;
		}

		namespace Ctf
		{
			inline constexpr float RoundTime = 180.f;
			inline constexpr int32 RoundsToWin = 2;
			inline constexpr int32 MaxRounds = 5;
			inline constexpr float RoundBreak = 4.f;
			inline constexpr float HomeX[2] = { -43.f, 43.f };
			inline constexpr float HomeZ = 0.f;
			inline constexpr float TouchRadius = 1.5f;
			inline constexpr float ScoreRadius = 2.1f;
			inline constexpr float CarrierSpeedMul = 0.85f;
			inline constexpr float AutoReturn = 12.f;
		}

		namespace Escort
		{
			inline constexpr int32 AttackTeam = 0;
			inline constexpr float StartTime = 240.f;
			inline constexpr float Checkpoints[2] = { 0.3f, 0.62f };
			inline constexpr float CheckpointBonus = 90.f;
			inline constexpr float Radius = 4.f;
			inline constexpr float SpeedByEscorts[4] = { 0.f, 0.95f, 1.1f, 1.25f };
			inline constexpr float HealPerSecond = 12.f;
			inline constexpr float RollbackAfter = 10.f;
			inline constexpr float RollbackSpeed = 0.4f;
			inline constexpr float OvertimeGrace = 3.f;
			OTUKENCORE_API float CartSpeed(int32 Attackers, int32 Defenders);
		}

		namespace Deathmatch
		{
			inline constexpr float MatchTime = 480.f;
			inline constexpr int32 KillsToWin = 30;
		}

		namespace Ffa
		{
			inline constexpr int32 Size = 8;
			inline constexpr float MatchTime = 420.f;
			inline constexpr int32 KillsToWin = 20;
		}

		namespace HealthKits
		{
			inline constexpr float TouchRadius = 1.2f;
			inline constexpr float SmallHeal = 75.f, SmallRespawn = 12.f;
			inline constexpr float BigHeal = 250.f, BigRespawn = 25.f;
			/** Takes a kit only when total (incl. overhealth) is below total max - 1 and NoHeal is off [FIX 19.4.7]. */
			OTUKENCORE_API bool Wants(const FCombatant& C);
		}
	}

	/** The Kut Tree point. Pure state machine, stepped by the Control mode in Gameplay. */
	class OTUKENCORE_API FControlPoint
	{
	public:
		/** -100 (team 1) .. +100 (team 0). */
		float Progress = 0.f;
		/** -1 none, else team. */
		int32 Owner = -1;
		float Score[2] = { 0.f, 0.f };
		/** -2 running, -1 draw, else winning team. */
		int32 Winner = -2;

		bool IsContested() const { return bContested; }
		void Step(float Dt, int32 OnPoint0, int32 OnPoint1);
		/** At timeout: higher score wins; equal: the owner wins; no owner: draw (-1). */
		int32 ResolveTimeout();

	private:
		bool bContested = false;
	};

	/** Bot difficulty profile: only these three numbers change between difficulties. */
	struct OTUKENCORE_API FBotProfile
	{
		float DamageMul = 0.8f;
		float AimJitter = 0.14f; // radians
		float Reaction = 0.4f;   // seconds

		FBotProfile() = default;
		FBotProfile(float InDmg, float InJitter, float InReact) : DamageMul(InDmg), AimJitter(InJitter), Reaction(InReact) {}

		static FBotProfile For(EDifficulty D) { return For(D, EDifficulty::Normal); }
		/** Replacement resolves to the room difficulty [FIX 19.5.1]; never to damage x1 / jitter 0 / reaction 0. */
		static FBotProfile For(EDifficulty D, EDifficulty Room);
	};

	/** Bot names and player-name limits. */
	namespace NameRules
	{
		OTUKENCORE_API int32 BotNameCount();
		OTUKENCORE_API const TCHAR* BotNameAt(int32 I);
		/** 41 names stepped by 7 from a per-match seed. */
		OTUKENCORE_API const TCHAR* BotName(int32 Seat, int32 Seed);
		inline constexpr int32 MaxNameLength = 16;
		inline constexpr int32 MinNameLength = 3;
	}
}
