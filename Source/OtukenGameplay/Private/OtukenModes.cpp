// Mode rules (docs/SPEC.md 7.2-7.6).
#include "OtukenModes.h"
#include "OtukenSim.h"

namespace Otuken
{
	int32 KillRace::Decide(TArrayView<const int32> Scores, int32 ToWin, bool bTimeout)
	{
		int32 Best = -1, BestScore = -1, Count = 0;
		for (int32 I = 0; I < Scores.Num(); ++I)
		{
			if (Scores[I] > BestScore) { BestScore = Scores[I]; Best = I; Count = 1; }
			else if (Scores[I] == BestScore) ++Count;
		}
		if (Best < 0) return bTimeout ? -1 : -2;
		if (Count == 1 && BestScore >= ToWin) return Best;
		if (bTimeout) return Count == 1 ? Best : -1;
		return -2;
	}

	// ---- escort -----------------------------------------------------------------------------------------------------

	void FEscortCart::Step(float Dt, float Now, int32 Attackers, int32 Defenders)
	{
		using namespace MatchRules::Escort;
		if (Winner != -2) return;
		NoAttackerT = Attackers > 0 ? 0.f : NoAttackerT + Dt;
		const float Speed = CartSpeed(Attackers, Defenders);
		if (Speed > 0.f) Dist = FMath::Min(Length, Dist + Speed * Dt);
		else if (Attackers == 0 && NoAttackerT >= RollbackAfter) Dist = FMath::Max(LastCheckpoint(), Dist - RollbackSpeed * Dt);
		while (Reached < 2 && Dist >= Checkpoints[Reached] * Length) { Deadline = FMath::Max(Deadline, Now) + CheckpointBonus; ++Reached; }
		if (Dist >= Length) { Winner = AttackTeam; return; }
		if (Now >= Deadline)
		{
			if (Attackers > 0) { bOvertime = true; Grace = OvertimeGrace; }
			else if (bOvertime) { Grace -= Dt; if (Grace <= 0.f) Winner = 1 - AttackTeam; }
			else Winner = 1 - AttackTeam;
		}
	}

	// ---- CTF --------------------------------------------------------------------------------------------------------

	void FCtfState::ResetFlags()
	{
		for (int32 T = 0; T < 2; ++T) { Flags[T] = FFlag(); Flags[T].Pos = Home(T); }
	}

	FCtfState::ETouch FCtfState::Touch(int32 Index, int32 Team, const FVector& Pos, bool bCanTouch)
	{
		using namespace MatchRules::Ctf;
		if (Winner != -2 || InBreak() || !bCanTouch || Team < 0 || Team > 1) return ETouch::None;
		FFlag& Own = Flags[Team];
		FFlag& Enemy = Flags[1 - Team];
		if (Own.State == EFlag::Dropped && FVector::Dist2D(Pos, Own.Pos) <= TouchRadius)
		{
			Own = FFlag(); Own.Pos = Home(Team);
			return ETouch::Returned;
		}
		if (Enemy.State != EFlag::Carried && FVector::Dist2D(Pos, Enemy.Pos) <= TouchRadius)
		{
			Enemy.State = EFlag::Carried; Enemy.Carrier = Index; Enemy.Pos = Pos;
			return ETouch::Seized;
		}
		if (Enemy.State == EFlag::Carried && Enemy.Carrier == Index && Own.State == EFlag::Home && FVector::Dist2D(Pos, Home(Team)) <= ScoreRadius)
		{
			EndRound(Team);
			return ETouch::Scored;
		}
		return ETouch::None;
	}

	void FCtfState::Drop(int32 Carrier, const FVector& At)
	{
		const int32 T = CarriedBy(Carrier);
		if (T < 0) return;
		Flags[T].State = EFlag::Dropped; Flags[T].Carrier = -1; Flags[T].Pos = At; Flags[T].DropT = 0.f;
	}

	void FCtfState::Step(float Dt)
	{
		if (Winner != -2) return;
		if (InBreak())
		{
			BreakLeft -= Dt;
			if (BreakLeft <= 0.f) { BreakLeft = 0.f; bRespawnAll = true; }
			return;
		}
		for (int32 T = 0; T < 2; ++T)
			if (Flags[T].State == EFlag::Dropped && (Flags[T].DropT += Dt) >= MatchRules::Ctf::AutoReturn) { Flags[T] = FFlag(); Flags[T].Pos = Home(T); }
		RoundLeft -= Dt;
		if (RoundLeft <= 0.f) EndRound(-1); // timed-out round is drawn
	}

	void FCtfState::EndRound(int32 W)
	{
		using namespace MatchRules::Ctf;
		if (W >= 0 && ++RoundWins[W] >= RoundsToWin) { Winner = W; return; }
		if (Round >= MaxRounds) { Winner = RoundWins[0] == RoundWins[1] ? -1 : (RoundWins[0] > RoundWins[1] ? 0 : 1); return; }
		++Round;
		RoundLeft = RoundTime;
		BreakLeft = RoundBreak;
		ResetFlags();
	}

	// ---- mode classes -----------------------------------------------------------------------------------------------

	TUniquePtr<FModeRules> FModeRules::Make(EGameModeKind Kind)
	{
		switch (Kind)
		{
		case EGameModeKind::Control: return MakeUnique<FControlMode>();
		case EGameModeKind::Ctf: return MakeUnique<FCtfMode>();
		case EGameModeKind::Escort: return MakeUnique<FEscortMode>();
		case EGameModeKind::Ffa: return MakeUnique<FFfaMode>();
		default: return MakeUnique<FDeathmatchMode>();
		}
	}

	static void TeamKills(const FOtukenSim& S, int32 (&Out)[2])
	{
		Out[0] = Out[1] = 0;
		for (const TUniquePtr<FSimUnit>& U : S.Units) if (U->C.Team == 0 || U->C.Team == 1) Out[U->C.Team] += U->C.Kills;
	}

	void FDeathmatchMode::Step(FOtukenSim& S, float Dt)
	{
		TimeLeft = FMath::Max(0.f, TimeLeft - Dt);
		int32 K[2]; TeamKills(S, K);
		Winner = KillRace::Decide(MakeArrayView(K, 2), MatchRules::Deathmatch::KillsToWin, TimeLeft <= 0.f);
	}

	void FDeathmatchMode::Scores(const FOtukenSim& S, float& Out0, float& Out1) const
	{
		int32 K[2]; TeamKills(S, K);
		Out0 = K[0]; Out1 = K[1];
	}

	void FFfaMode::Step(FOtukenSim& S, float Dt)
	{
		TimeLeft = FMath::Max(0.f, TimeLeft - Dt);
		TArray<int32, TInlineAllocator<8>> K;
		for (const TUniquePtr<FSimUnit>& U : S.Units) K.Add(U->bActive ? U->C.Kills : -1);
		Winner = KillRace::Decide(K, MatchRules::Ffa::KillsToWin, TimeLeft <= 0.f);
		int32 Top = 0, N = 0;
		for (int32 V : K) { if (V > Top) { Top = V; N = 1; } else if (V == Top) ++N; }
		bSuddenDeath = Winner == -2 && Top >= MatchRules::Ffa::KillsToWin && N > 1; // shown as SUDDEN DEATH [19.5.5]
	}

	void FFfaMode::Scores(const FOtukenSim& S, float& Out0, float& Out1) const
	{
		Out0 = Out1 = 0.f;
		for (const TUniquePtr<FSimUnit>& U : S.Units)
		{
			const float K = U->C.Kills;
			if (K > Out0) { Out1 = Out0; Out0 = K; } else if (K > Out1) Out1 = K;
		}
	}

	void FControlMode::Step(FOtukenSim& S, float Dt)
	{
		using namespace MatchRules::Control;
		TimeLeft = FMath::Max(0.f, TimeLeft - Dt);
		int32 On[2] = { 0, 0 };
		for (const TUniquePtr<FSimUnit>& U : S.Units)
			if (U->bActive && U->C.bAlive && (U->C.Team == 0 || U->C.Team == 1) && U->C.Status.CountsOnObjective()
				&& SimSpace::Dist2D(U->Pos(), FVector(PointZ, PointX, 0.f)) <= PointRadius) ++On[U->C.Team];
		Point.Step(Dt, On[0], On[1]);
		Winner = Point.Winner != -2 ? Point.Winner : (TimeLeft <= 0.f ? Point.ResolveTimeout() : -2);
	}

	void FEscortMode::SetRoad(const TArray<FVector>& Points)
	{
		Road = Points;
		Cart.Length = 0.f;
		for (int32 I = 1; I < Road.Num(); ++I) Cart.Length += FVector::Dist2D(Road[I - 1], Road[I]);
		Cart.Length = FMath::Max(Cart.Length, 1.f);
	}

	void FEscortMode::Setup(FOtukenSim& S)
	{
		FModeRules::Setup(S);
		if (Road.Num() < 2)
		{
			TArray<FVector> P;
			for (int32 I = 0; I <= 40; ++I) { const float Y = -46.f + 92.f * I / 40.f; P.Add(FVector(10.f * FMath::Sin(Y / 46.f * PI), Y, 0.f)); }
			SetRoad(P);
		}
		const float Length = Cart.Length;
		Cart = FEscortCart();
		Cart.Length = Length;
	}

	FVector FEscortMode::CartPos() const
	{
		float Left = Cart.Dist;
		for (int32 I = 1; I < Road.Num(); ++I)
		{
			const float L = FVector::Dist2D(Road[I - 1], Road[I]);
			if (Left <= L) return FMath::Lerp(Road[I - 1], Road[I], L > 0.f ? Left / L : 0.f);
			Left -= L;
		}
		return Road.Num() ? Road.Last() : FVector::ZeroVector;
	}

	void FEscortMode::Step(FOtukenSim& S, float Dt)
	{
		using namespace MatchRules::Escort;
		const FVector C = CartPos();
		int32 Att = 0, Def = 0;
		for (const TUniquePtr<FSimUnit>& U : S.Units)
		{
			if (!U->bActive || !U->C.bAlive || !U->C.Status.CountsOnObjective() || SimSpace::Dist2D(U->Pos(), C) > Radius) continue;
			if (U->C.Team == AttackTeam) { ++Att; HealRules::Apply(nullptr, U->C, HealPerSecond * Dt); } else ++Def;
		}
		Cart.Step(Dt, S.Time, Att, Def);
		TimeLeft = FMath::Max(0.f, Cart.Deadline - S.Time);
		Winner = Cart.Winner;
	}

	void FEscortMode::Scores(const FOtukenSim& S, float& Out0, float& Out1) const
	{
		Out0 = Cart.AttackScore();
		Out1 = Cart.DefenceScore(S.Time);
	}

	void FCtfMode::Step(FOtukenSim& S, float Dt)
	{
		for (int32 T = 0; T < 2; ++T)
		{
			FCtfState::FFlag& F = Ctf.Flags[T];
			if (F.State != FCtfState::EFlag::Carried) continue;
			FSimUnit* C = S.UnitAt(F.Carrier);
			if (!C || !C->C.bAlive) { Ctf.Drop(F.Carrier, F.Pos); continue; }
			if (C->C.Status.Has(EStatus::Hidden) || C->C.Status.Has(EStatus::Swallowed)) { Ctf.Drop(F.Carrier, C->Pos()); continue; }
			F.Pos = C->Pos();
		}
		for (const TUniquePtr<FSimUnit>& U : S.Units)
			if (U->bActive && U->C.bAlive) Ctf.Touch(U->Index(), U->C.Team, U->Pos(), U->C.Status.CanTouchFlag());
		Ctf.Step(Dt);
		if (Ctf.bRespawnAll) { Ctf.bRespawnAll = false; S.RespawnAll(); }
		TimeLeft = Ctf.InBreak() ? Ctf.BreakLeft : Ctf.RoundLeft;
		Winner = Ctf.Winner;
	}

	void FCtfMode::OnKilled(FOtukenSim& S, FSimUnit& Victim, FSimUnit* Killer)
	{
		Ctf.Drop(Victim.Index(), Victim.Pos());
	}

	float FCtfMode::SpeedMul(const FSimUnit& U) const
	{
		return Ctf.CarriedBy(U.Index()) >= 0 ? MatchRules::Ctf::CarrierSpeedMul : 1.f;
	}
}
