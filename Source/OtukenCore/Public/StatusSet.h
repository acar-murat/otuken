#pragma once

#include "CoreMinimal.h"
#include "OtukenEnums.h"

namespace Otuken
{
	/**
	 * A unit's statuses: seconds left plus an optional value per EStatus (docs/SPEC.md 3.8.1).
	 *
	 * Exact refresh rule (from Godot, keep it):
	 *  - Give keeps the LONGER of the remaining and the new time.
	 *  - If a value is passed it OVERWRITES the stored value, even when the time did not grow.
	 *  - No stacks. Value returns the value only while the status is active.
	 *  - When a timer runs out the value is erased and the id is reported as ended.
	 */
	class OTUKENCORE_API FStatusSet
	{
	public:
		static constexpr int32 N = static_cast<int32>(EStatus::Count);

		FStatusSet() { ClearAll(); }

		/** Seconds left (0 when not active). */
		float Time(EStatus Id) const { return TimeLeft[Idx(Id)]; }
		bool Has(EStatus Id) const { return TimeLeft[Idx(Id)] > 0.f; }
		/** The value while active, otherwise 0. */
		float Value(EStatus Id) const { return TimeLeft[Idx(Id)] > 0.f ? Values[Idx(Id)] : 0.f; }

		/** time = max(time, t). */
		void Give(EStatus Id, float T);
		/** time = max(time, t); value = v (always overwritten while active). */
		void Give(EStatus Id, float T, float V);
		/** Overwrite the time regardless of what is left (Earthshaker's stun, respawn protection). */
		void Set(EStatus Id, float T);
		/** End a status now without reporting it. */
		void Remove(EStatus Id);
		/** End every status (death, respawn, hero change). */
		void ClearAll();
		/** Count every timer down. Ids that ran out are appended to OutEnded (may be null). Returns how many ended. */
		int32 Tick(float Dt, TArray<EStatus>* OutEnded = nullptr);

		// ---- derived rules ----
		/** Invuln, Hidden, Under or Swallowed. Only pure damage gets through. */
		bool IsUntouchable() const { return Has(EStatus::Invuln) || Has(EStatus::Hidden) || Has(EStatus::Under) || Has(EStatus::Swallowed); }
		/** Not stunned, hidden, swallowed, pinned, riding or under. */
		bool CanAct() const
		{
			return !Has(EStatus::Stun) && !Has(EStatus::Hidden) && !Has(EStatus::Swallowed)
				&& !Has(EStatus::Pinned) && !Has(EStatus::Riding) && !Has(EStatus::Under);
		}
		/** Fire and alt are also blocked by Astray (skills and ult are not). */
		bool CanFire() const { return CanAct() && !Has(EStatus::Astray); }
		/** Movement is zeroed by stun, root or hidden. */
		bool CanMove() const { return !Has(EStatus::Stun) && !Has(EStatus::Root) && !Has(EStatus::Hidden); }
		bool IsGhost() const { return Has(EStatus::Hidden) || Has(EStatus::Under) || Has(EStatus::Swallowed) || Has(EStatus::Riding); }
		bool IsSunk() const { return Has(EStatus::Hidden) || Has(EStatus::Under); }
		bool CountsOnObjective() const { return !Has(EStatus::Hidden) && !Has(EStatus::Swallowed); }
		bool CanTouchFlag() const { return !Has(EStatus::Hidden) && !Has(EStatus::Swallowed) && !Has(EStatus::Disguise); }
		/** lament2 1.5 else lament 1.25, times nightmare 0.7. */
		float OutgoingMultiplier() const;

	private:
		static int32 Idx(EStatus Id) { return static_cast<int32>(Id); }

		float TimeLeft[N];
		float Values[N];
	};
}
