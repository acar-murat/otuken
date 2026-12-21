#include "MatchRules.h"
#include "Combatant.h"
#include <cmath>

namespace Otuken
{
	float MatchRules::SpawnYaw(int32 Team)
	{
		return Team == 0 ? CombatMath::Pi * 0.5f : -CombatMath::Pi * 0.5f;
	}

	void MatchRules::SpawnSlot(int32 Team, int32 Slot, float& OutX, float& OutZ)
	{
		const float A = Slot / 5.f * CombatMath::Pi - CombatMath::Pi * 0.5f + CombatMath::Pi / 10.f;
		const float Side = Team == 0 ? 1.f : -1.f;
		OutX = SpawnX[Team == 0 ? 0 : 1] + std::cos(A) * SpawnRingRadius * Side;
		OutZ = SpawnZ + std::sin(A) * SpawnRingRadius;
	}

	float MatchRules::MatchTime(EGameModeKind Mode)
	{
		switch (Mode)
		{
		case EGameModeKind::Control: return Control::MatchTime;
		case EGameModeKind::Ctf: return Ctf::RoundTime;
		case EGameModeKind::Escort: return Escort::StartTime;
		case EGameModeKind::Deathmatch: return Deathmatch::MatchTime;
		case EGameModeKind::Ffa: return Ffa::MatchTime;
		default: return 360.f;
		}
	}

	float MatchRules::Escort::CartSpeed(int32 Attackers, int32 Defenders)
	{
		if (Defenders > 0 || Attackers <= 0) return 0.f;
		return SpeedByEscorts[Attackers >= 3 ? 3 : Attackers];
	}

	bool MatchRules::HealthKits::Wants(const FCombatant& C)
	{
		return C.bAlive && !C.Status.Has(EStatus::NoHeal) && C.Total() < C.TotalMax() - 1.f;
	}

	void FControlPoint::Step(float Dt, int32 OnPoint0, int32 OnPoint1)
	{
		using namespace MatchRules;
		if (Winner != -2) return;
		bContested = OnPoint0 > 0 && OnPoint1 > 0;
		if (bContested)
		{
			// frozen
		}
		else if (OnPoint0 > 0 || OnPoint1 > 0)
		{
			const int32 Count = OnPoint0 > 0 ? OnPoint0 : OnPoint1;
			const float Dir = OnPoint0 > 0 ? 1.f : -1.f;
			Progress += Dir * (Control::CaptureBase + Control::CapturePerUnit * Count) * Dt;
		}
		else
		{
			const float Goal = Owner == 0 ? 100.f : (Owner == 1 ? -100.f : 0.f);
			const float StepAmt = Control::DecayRate * Dt;
			if (Progress < Goal) Progress = FMath::Min(Goal, Progress + StepAmt);
			else if (Progress > Goal) Progress = FMath::Max(Goal, Progress - StepAmt);
		}
		if (Progress >= 100.f) { Progress = 100.f; Owner = 0; }
		if (Progress <= -100.f) { Progress = -100.f; Owner = 1; }

		if (Owner >= 0)
		{
			const int32 EnemyOn = Owner == 0 ? OnPoint1 : OnPoint0;
			const float Cap = EnemyOn > 0 ? Control::ContestedCap : Control::WinScore;
			Score[Owner] = FMath::Min(Score[Owner] + Control::ScorePerSecond * Dt, Cap);
			if (Score[Owner] >= Control::WinScore) Winner = Owner;
		}
	}

	int32 FControlPoint::ResolveTimeout()
	{
		if (Winner != -2) return Winner;
		if (Score[0] > Score[1]) Winner = 0;
		else if (Score[1] > Score[0]) Winner = 1;
		else Winner = Owner >= 0 ? Owner : -1;
		return Winner;
	}

	FBotProfile FBotProfile::For(EDifficulty D, EDifficulty Room)
	{
		if (D == EDifficulty::Replacement) D = Room == EDifficulty::Replacement ? EDifficulty::Normal : Room;
		switch (D)
		{
		case EDifficulty::Easy: return FBotProfile(0.55f, 0.26f, 0.7f);
		case EDifficulty::Normal: return FBotProfile(0.80f, 0.14f, 0.4f);
		case EDifficulty::Hard: return FBotProfile(1.00f, 0.06f, 0.2f);
		case EDifficulty::Ally: return FBotProfile(0.80f, 0.13f, 0.35f);
		default: return FBotProfile(0.80f, 0.14f, 0.4f);
		}
	}

	// Turkish letters as escapes so the source stays ASCII.
	static const TCHAR* const GBotNames[] =
	{
		TEXT("Bilge"), TEXT("Kutlug"), TEXT("Tonyukuk"), TEXT("Kültigin"), TEXT("Bumin"), TEXT("Istemi"), TEXT("Tardu"), TEXT("Ilteriş"),
		TEXT("Köl"), TEXT("Bögü"), TEXT("Tegin"), TEXT("Ayaz"), TEXT("Toygar"), TEXT("Kaya"), TEXT("Tonga"), TEXT("Oguz"), TEXT("Kıyan"),
		TEXT("Bamsı"), TEXT("Beyrek"), TEXT("Kazan"), TEXT("Uruz"),
		TEXT("Selcan"), TEXT("Banuçiçek"), TEXT("Burla"), TEXT("Ayhan"), TEXT("Tomris"), TEXT("Börte"), TEXT("Alaca"), TEXT("Sançar"),
		TEXT("Yağmur"), TEXT("Kunduz"), TEXT("Çağrı"),
		TEXT("Arslan"), TEXT("Böri"), TEXT("Turna"), TEXT("Doğan"), TEXT("Ulaş"), TEXT("Atilla"), TEXT("Tuğrul"), TEXT("Kayra"), TEXT("Umut"),
	};

	int32 NameRules::BotNameCount() { return UE_ARRAY_COUNT(GBotNames); }

	const TCHAR* NameRules::BotNameAt(int32 I) { return GBotNames[I]; }

	const TCHAR* NameRules::BotName(int32 Seat, int32 Seed)
	{
		return GBotNames[FMath::Abs(Seed + Seat * 7) % BotNameCount()];
	}
}
