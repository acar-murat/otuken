#include "StatusSet.h"
#include "CombatRules.h"

namespace Otuken
{
	void FStatusSet::Give(EStatus Id, float T)
	{
		if (Id == EStatus::None) return;
		const int32 I = Idx(Id);
		if (T > TimeLeft[I]) TimeLeft[I] = T;
	}

	void FStatusSet::Give(EStatus Id, float T, float V)
	{
		if (Id == EStatus::None) return;
		const int32 I = Idx(Id);
		if (T > TimeLeft[I]) TimeLeft[I] = T;
		if (TimeLeft[I] > 0.f) Values[I] = V;
	}

	void FStatusSet::Set(EStatus Id, float T)
	{
		if (Id == EStatus::None) return;
		const int32 I = Idx(Id);
		TimeLeft[I] = T > 0.f ? T : 0.f;
		if (TimeLeft[I] <= 0.f) Values[I] = 0.f;
	}

	void FStatusSet::Remove(EStatus Id)
	{
		const int32 I = Idx(Id);
		TimeLeft[I] = 0.f;
		Values[I] = 0.f;
	}

	void FStatusSet::ClearAll()
	{
		for (int32 I = 0; I < N; ++I)
		{
			TimeLeft[I] = 0.f;
			Values[I] = 0.f;
		}
	}

	int32 FStatusSet::Tick(float Dt, TArray<EStatus>* OutEnded)
	{
		int32 Ended = 0;
		for (int32 I = 1; I < N; ++I)
		{
			if (TimeLeft[I] <= 0.f) continue;
			TimeLeft[I] -= Dt;
			if (TimeLeft[I] <= 0.f)
			{
				TimeLeft[I] = 0.f;
				Values[I] = 0.f;
				if (OutEnded) OutEnded->Add(static_cast<EStatus>(I));
				++Ended;
			}
		}
		return Ended;
	}

	float FStatusSet::OutgoingMultiplier() const
	{
		float M = 1.f;
		if (Has(EStatus::Lament2)) M *= CombatRules::Lament2Mul;
		else if (Has(EStatus::Lament)) M *= CombatRules::LamentMul;
		if (Has(EStatus::Nightmare)) M *= CombatRules::NightmareMul;
		return M;
	}
}
