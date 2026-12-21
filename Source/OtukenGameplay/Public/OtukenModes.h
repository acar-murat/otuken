// Mode rules (docs/SPEC.md 7). Pure state machines first (tested directly), then the mode classes the sim steps.
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"

namespace Otuken
{
	class FOtukenSim;
	struct FSimUnit;

	/** Kill race (TDM 30, FFA 20). -2 running, -1 draw, else index. A shared top score never wins early (FFA sudden death). */
	namespace KillRace
	{
		OTUKENGAMEPLAY_API int32 Decide(TArrayView<const int32> Scores, int32 ToWin, bool bTimeout);
	}

	/** Escort cart along a road of Length metres (SPEC 7.4). Attackers are team 0. */
	struct OTUKENGAMEPLAY_API FEscortCart
	{
		float Length = 129.5f, Dist = 0.f, Deadline = MatchRules::Escort::StartTime, NoAttackerT = 0.f, Grace = 0.f;
		int32 Reached = 0, Winner = -2;
		bool bOvertime = false;

		float LastCheckpoint() const { return Reached > 0 ? MatchRules::Escort::Checkpoints[Reached - 1] * Length : 0.f; }
		void Step(float Dt, float Now, int32 Attackers, int32 Defenders);
		float AttackScore() const { return 100.f * Dist / Length; }
		float DefenceScore(float Now) const { return 100.f * FMath::Max(0.f, Deadline - Now) / MatchRules::Escort::StartTime; }
	};

	/** CTF flags and rounds (SPEC 7.3). Homes in sim space (X = 0, Y = rule home x). */
	struct OTUKENGAMEPLAY_API FCtfState
	{
		enum class EFlag : uint8 { Home, Carried, Dropped };
		struct FFlag { EFlag State = EFlag::Home; int32 Carrier = -1; FVector Pos = FVector::ZeroVector; float DropT = 0.f; };
		enum class ETouch : uint8 { None, Returned, Seized, Scored };

		FFlag Flags[2];
		int32 RoundWins[2] = { 0, 0 };
		int32 Round = 1, Winner = -2;
		float RoundLeft = MatchRules::Ctf::RoundTime, BreakLeft = 0.f;
		bool bRespawnAll = false;

		FCtfState() { ResetFlags(); }
		static FVector Home(int32 Team) { return FVector(MatchRules::Ctf::HomeZ, MatchRules::Ctf::HomeX[Team == 0 ? 0 : 1], 0.f); }
		void ResetFlags();
		bool InBreak() const { return BreakLeft > 0.f; }
		/** Order per unit: return own dropped flag, seize the enemy flag, score. */
		ETouch Touch(int32 Index, int32 Team, const FVector& Pos, bool bCanTouch);
		void Drop(int32 Carrier, const FVector& At);
		/** Carriers' flags follow them (caller sets Pos); dropped flags return after 12 s; round clock. */
		void Step(float Dt);
		void EndRound(int32 WinnerTeam);
		int32 CarriedBy(int32 Index) const { for (int32 T = 0; T < 2; ++T) if (Flags[T].State == EFlag::Carried && Flags[T].Carrier == Index) return T; return -1; }
	};

	/** Mode interface (SPEC 7.1.8). */
	class OTUKENGAMEPLAY_API FModeRules
	{
	public:
		virtual ~FModeRules() = default;
		virtual EGameModeKind Kind() const = 0;
		virtual void Setup(FOtukenSim& S) { TimeLeft = MatchRules::MatchTime(Kind()); }
		virtual void Step(FOtukenSim& S, float Dt) {}
		virtual void OnKilled(FOtukenSim& S, FSimUnit& Victim, FSimUnit* Killer) {}
		virtual float SpeedMul(const FSimUnit& U) const { return 1.f; }
		/** Shown scores (team 0 / team 1, or top two in FFA). */
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const { Out0 = Out1 = 0.f; }
		bool IsOver() const { return Winner != -2; }

		float TimeLeft = 0.f;
		int32 Winner = -2;
		static TUniquePtr<FModeRules> Make(EGameModeKind Kind);
	};

	class OTUKENGAMEPLAY_API FDeathmatchMode : public FModeRules
	{
	public:
		virtual EGameModeKind Kind() const override { return EGameModeKind::Deathmatch; }
		virtual void Step(FOtukenSim& S, float Dt) override;
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const override;
	};

	class OTUKENGAMEPLAY_API FFfaMode : public FModeRules
	{
	public:
		bool bSuddenDeath = false;
		virtual EGameModeKind Kind() const override { return EGameModeKind::Ffa; }
		virtual void Step(FOtukenSim& S, float Dt) override;
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const override;
	};

	class OTUKENGAMEPLAY_API FControlMode : public FModeRules
	{
	public:
		FControlPoint Point;
		virtual EGameModeKind Kind() const override { return EGameModeKind::Control; }
		virtual void Step(FOtukenSim& S, float Dt) override;
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const override { Out0 = Point.Score[0]; Out1 = Point.Score[1]; }
	};

	class OTUKENGAMEPLAY_API FEscortMode : public FModeRules
	{
	public:
		FEscortCart Cart;
		TArray<FVector> Road;
		virtual EGameModeKind Kind() const override { return EGameModeKind::Escort; }
		virtual void Setup(FOtukenSim& S) override;
		virtual void Step(FOtukenSim& S, float Dt) override;
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const override;
		FVector CartPos() const;
		/** Default road until the map provides one: a gentle S across the field. */
		void SetRoad(const TArray<FVector>& Points);
	};

	class OTUKENGAMEPLAY_API FCtfMode : public FModeRules
	{
	public:
		FCtfState Ctf;
		virtual EGameModeKind Kind() const override { return EGameModeKind::Ctf; }
		virtual void Step(FOtukenSim& S, float Dt) override;
		virtual void OnKilled(FOtukenSim& S, FSimUnit& Victim, FSimUnit* Killer) override;
		virtual float SpeedMul(const FSimUnit& U) const override;
		virtual void Scores(const FOtukenSim& S, float& Out0, float& Out1) const override { Out0 = Ctf.RoundWins[0]; Out1 = Ctf.RoundWins[1]; }
	};
}
