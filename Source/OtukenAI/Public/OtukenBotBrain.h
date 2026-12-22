// Bots (docs/SPEC.md 5, 7.1): one utility brain at 20 Hz, port of Godot scripts/brain.gd plus the four new heroes'
// rules. Plain C++ on the match simulation, so it runs the same on the host and in automation tests. Sim space, metres.
#pragma once

#include "CoreMinimal.h"
#include "OtukenSim.h"

namespace Otuken::Bots
{
	// Difficulty profiles (SPEC 5.1) and names (5.7) live in OtukenCore: FBotProfile, NameRules.
	OTUKENAI_API EDifficulty ParseDifficulty(const FString& Name);

	/** Path finding for the brain. Null = walk straight at the goal (SPEC 5.5.4). */
	class INavQuery
	{
	public:
		virtual ~INavQuery() = default;
		virtual bool FindPath(const FVector& From, const FVector& To, TArray<FVector>& OutPoints) const = 0;
		virtual int32 Version() const { return 0; }
	};

	/** Which slots a bot wants this think (SPEC 5.6). */
	struct FChoice { bool bAlt = false, bSkill1 = false, bSkill2 = false, bUlt = false; };

	/** Per-bot memory (Godot u.ai). */
	struct FBotState
	{
		FBotProfile Profile;
		int32 Target = -1, Ward = -1;
		float ThinkT = 0.f, Seen = 0.f, StrafeT = 0.f, Strafe = 1.f, OffT = 0.f, Jit = 0.f;
		FVector2D Off = FVector2D::ZeroVector;
		float ChkT = 0.f, UnT = 0.f, UnA = 0.f;
		FVector Last = FVector(1e6f); // far away, so the first check never counts as stuck
		TArray<FVector> Path;
		int32 PathI = 0, PathVersion = -1;
		float PathT = 0.f;
		FVector PathGoal = FVector(1e6f);
		FChoice Abil;
		bool bHasAbil = false;
		bool bFire = false;
		FVector2D Move = FVector2D::ZeroVector; // world-space move direction, kept between thinks
	};

	/** Preferred fighting distance per kit (SPEC 5.3.1). */
	OTUKENAI_API float PreferredDistance(EKit Kit);
	/** Mode goal plus the personal offset (SPEC 5.3.6, 7.2.7, 7.3.8, 7.4.12, 7.5.1, 7.6.3). */
	OTUKENAI_API FVector GoalFor(const FOtukenSim& Sim, const FSimUnit& U, const FVector2D& Off);
	OTUKENAI_API FVector HomeOf(const FSimUnit& U);
	/** Ability rules for every hero. T may be null. */
	OTUKENAI_API FChoice ChooseAbilities(const FOtukenSim& Sim, const FSimUnit& U, const FSimUnit* T, float Dist, bool bReady, float Seen, float Reaction);
	/** Units near U (excluding U): foes or allies, optionally only those below a total-HP fraction. */
	OTUKENAI_API int32 CountNear(const FOtukenSim& Sim, const FSimUnit& U, float Radius, bool bFoes, float Below = 2.f);

	/** One think (Dt = time since the last think). Writes U.Cmd. */
	OTUKENAI_API void Think(FOtukenSim& Sim, FSimUnit& U, FBotState& A, float Dt, const INavQuery* Nav);

	/** A bot seat to fill. Team -1 in free-for-all (the sim gives each unit its own side). */
	struct FSeat { int32 Team = 0; FString Hero; EDifficulty Difficulty = EDifficulty::Normal; };

	/**
	 * Empty seats so the match is full (SPEC 7.1): 5 per team, 8 in free-for-all. Heroes drawn from all 12, unique
	 * within a team (unique overall in FFA). The team with a human gets ally bots; the rest use Difficulty.
	 */
	OTUKENAI_API TArray<FSeat> PlanFill(const FOtukenSim& Sim, EGameModeKind Mode, EDifficulty Difficulty, FRandomStream& Rng);

	/** Drives every bot unit of a sim: staggered 20 Hz thinks, held buttons between thinks (SPEC 5.2.1). */
	class OTUKENAI_API FDirector
	{
	public:
		const INavQuery* Nav = nullptr;
		TMap<int32, FBotState> States;

		/** Mark U as a bot with this profile (sets its damage multiplier). */
		void Adopt(FSimUnit& U, EDifficulty D);
		void Forget(int32 Index) { States.Remove(Index); }
		/** Call before each sim step (FOtukenSim::OnBeforeStep). */
		void Step(FOtukenSim& Sim, float Dt);
	};
}
