// Port of Godot scripts/brain.gd and the bot parts of match.gd / mode_*.gd (docs/SPEC.md 5, 7).
#include "OtukenBotBrain.h"
#include "OtukenModes.h"

namespace Otuken::Bots
{
	namespace
	{
		constexpr float Sight = 14.06f;           // 7.6M (SPEC 5.2.3)
		constexpr float NightmareSight = 6.f;
		constexpr float CampGuard = 3.7f;         // 2M (SPEC 5.2.4)
		constexpr float WeakBonus = 2.22f;        // 1.2M (SPEC 5.2.5)
		constexpr float WardRange = 20.35f;       // 11M (SPEC 5.3.5)
		constexpr float ThinkStride = 3;          // every 3rd tick (SPEC 5.2.1)

		FVector2D P2(const FVector& V) { return FVector2D(V.X, V.Y); }
		float D2(const FSimUnit& A, const FSimUnit& B) { return FVector2D::Distance(P2(A.Pos()), P2(B.Pos())); }
		float Frac(const FSimUnit& U) { return U.C.TotalFraction(); }
		bool IsMelee(const FSimUnit& U) { return U.Hero && U.Hero->Fire().Shape == EAbilityShape::Melee; }
		EKit KitOf(const FSimUnit& U) { return U.Hero ? U.Hero->Stats.Kit : EKit::Archer; }
		bool Usable(const FSimUnit* T) { return T && T->bActive && T->C.bAlive && !T->C.Status.IsUntouchable() && !T->C.Status.Has(EStatus::Disguise); }
		bool IsFfa(const FOtukenSim& S) { return S.Mode && S.Mode->Kind() == EGameModeKind::Ffa; }

		FVector2D NavDir(FOtukenSim& Sim, FSimUnit& U, FBotState& A, const FVector2D& Goal, float Dt, const INavQuery* Nav)
		{
			const FVector2D Me = P2(U.Pos());
			if (Nav)
			{
				A.PathT -= Dt;
				const bool bStale = FVector2D::Distance(P2(A.PathGoal), Goal) > 1.5f || A.PathT <= 0.f || A.PathVersion != Nav->Version() || A.PathI >= A.Path.Num();
				if (bStale)
				{
					A.Path.Reset();
					Nav->FindPath(U.Pos(), FVector(Goal.X, Goal.Y, Sim.GroundZ(Goal.X, Goal.Y)), A.Path);
					A.PathI = 1;
					A.PathGoal = FVector(Goal.X, Goal.Y, 0.f);
					A.PathT = 0.6f;
					A.PathVersion = Nav->Version();
				}
				while (A.PathI < A.Path.Num() && FVector2D::Distance(P2(A.Path[A.PathI]), Me) < 0.6f) ++A.PathI;
				if (A.PathI < A.Path.Num())
				{
					const FVector2D D = P2(A.Path[A.PathI]) - Me;
					if (D.SizeSquared() > 1e-4f) return D.GetSafeNormal();
				}
			}
			const FVector2D G = Goal - Me;
			return G.SizeSquared() > 1e-4f ? G.GetSafeNormal() : FVector2D::ZeroVector;
		}

		float RotateToward(float From, float To, float MaxStep)
		{
			const float Delta = FMath::FindDeltaAngleRadians(From, To);
			return From + FMath::Clamp(Delta, -MaxStep, MaxStep);
		}
	}

	EDifficulty ParseDifficulty(const FString& N)
	{
		const FString L = N.ToLower();
		if (L == TEXT("easy") || L == TEXT("kolay")) return EDifficulty::Easy;
		if (L == TEXT("hard") || L == TEXT("zor")) return EDifficulty::Hard;
		return EDifficulty::Normal;
	}

	float PreferredDistance(EKit Kit)
	{
		switch (Kit)
		{
		case EKit::Tank: return 0.481f;
		case EKit::Wolf: return 0.37f;
		case EKit::Healer: return 5.365f;
		default: return 6.66f;
		}
	}

	FVector HomeOf(const FSimUnit& U)
	{
		return FVector(MatchRules::SpawnZ, MatchRules::SpawnX[U.C.Team == 1 ? 1 : 0], 0.f);
	}

	int32 CountNear(const FOtukenSim& Sim, const FSimUnit& U, float Radius, bool bFoes, float Below)
	{
		int32 N = 0;
		for (const TUniquePtr<FSimUnit>& O : Sim.Units)
		{
			if (O.Get() == &U || !O->bActive || !O->C.bAlive || (O->C.Team != U.C.Team) != bFoes) continue;
			if (bFoes && O->C.Status.IsUntouchable()) continue;
			if (D2(U, *O) < Radius && Frac(*O) < Below) ++N;
		}
		return N;
	}

	FVector GoalFor(const FOtukenSim& Sim, const FSimUnit& U, const FVector2D& Off)
	{
		const FVector O(Off.X, Off.Y, 0.f);
		const FModeRules* M = Sim.Mode.Get();
		const EGameModeKind K = M ? M->Kind() : EGameModeKind::Control;
		switch (K)
		{
		case EGameModeKind::Ctf:
		{
			const FCtfState& C = static_cast<const FCtfMode*>(M)->Ctf;
			const int32 Me = U.C.Team == 1 ? 1 : 0;
			const FCtfState::FFlag& Own = C.Flags[Me];
			const FCtfState::FFlag& Foe = C.Flags[1 - Me];
			if (Foe.State == FCtfState::EFlag::Carried && Foe.Carrier == U.Index()) return FCtfState::Home(Me);
			if (Own.State == FCtfState::EFlag::Carried) if (const FSimUnit* Cr = Sim.UnitAt(Own.Carrier)) return Cr->Pos();
			if (Own.State == FCtfState::EFlag::Dropped) return Own.Pos;
			if (Foe.State == FCtfState::EFlag::Carried) if (const FSimUnit* Cr = Sim.UnitAt(Foe.Carrier)) return Cr->Pos() + O * 0.6f;
			// Raider: offset toward +y, or any Wolf kit (SPEC 7.3.8 [FIX]).
			const bool bRaider = Off.Y > 0.f || KitOf(U) == EKit::Wolf;
			if (bRaider) return Foe.Pos + O * 0.5f;
			const FVector Toward = (FVector::ZeroVector - FCtfState::Home(Me)).GetSafeNormal2D();
			return FCtfState::Home(Me) + O * 0.7f + Toward * 2.5f;
		}
		case EGameModeKind::Escort:
		{
			const FEscortMode* E = static_cast<const FEscortMode*>(M);
			if (U.C.Team == 0) return E->CartPos() + O * 0.45f;
			FEscortMode Ahead; // road point 3.5 m ahead of the cart
			Ahead.Road = E->Road;
			Ahead.Cart = E->Cart;
			Ahead.Cart.Dist = FMath::Min(E->Cart.Length, E->Cart.Dist + 3.5f);
			return Ahead.CartPos() + O * 0.6f;
		}
		case EGameModeKind::Deathmatch:
		{
			const FVector Foe(MatchRules::SpawnZ, MatchRules::SpawnX[U.C.Team == 1 ? 0 : 1], 0.f);
			return Foe * 0.35f + O * 1.6f;
		}
		case EGameModeKind::Ffa:
		{
			float Best = TNumericLimits<float>::Max();
			FVector At = FVector::ZeroVector;
			for (const TUniquePtr<FSimUnit>& X : Sim.Units)
				if (X.Get() != &U && X->bActive && X->C.bAlive) { const float D = D2(U, *X); if (D < Best) { Best = D; At = X->Pos(); } }
			return Best < TNumericLimits<float>::Max() ? At + O * 0.5f : O * 1.6f;
		}
		default: return O; // control point at the centre
		}
	}

	FChoice ChooseAbilities(const FOtukenSim& Sim, const FSimUnit& U, const FSimUnit* T, float D, bool bReady, float Seen, float Reaction)
	{
		FChoice C;
		const float Hp = Frac(U);
		const bool bT = T != nullptr;
		const int32 Hurt = CountNear(Sim, U, 15.f, false, 0.5f);
		const FString& K = U.C.HeroKey;
		auto Foes = [&](float R) { return CountNear(Sim, U, R, true); };
		auto Allies = [&](float R, float Below = 2.f) { return CountNear(Sim, U, R, false, Below); };
		const bool bMarked = bT && T->C.Status.Has(EStatus::Mark);
		if (K == TEXT("alp"))
		{
			C.bAlt = bReady && D > 4.f && D < 16.f;
			C.bSkill1 = bT && D < 5.92f && Hp < 0.85f;
			C.bSkill2 = bReady && D > 5.f && D < 10.f;
			C.bUlt = Foes(6.f) >= 1 && Allies(12.f) >= 2;
		}
		else if (K == TEXT("asena"))
		{
			C.bAlt = bReady && D > 3.f && D < 22.f;
			C.bSkill1 = bReady && D < 10.f;
			C.bSkill2 = bReady && D > 1.7f && D < 4.8f;
			C.bUlt = bT && D < 7.77f;
		}
		else if (K == TEXT("mergen"))
		{
			C.bAlt = bT && D < 6.f;
			C.bSkill1 = bReady && D < 30.f && !bMarked;
			C.bSkill2 = bT && (Hp < 0.4f || D < 2.5f);
			C.bUlt = bReady && Seen > Reaction + 0.3f;
		}
		else if (K == TEXT("umay"))
		{
			C.bAlt = Hp < 0.55f || Allies(4.4f, 0.6f) > 0;
			C.bSkill1 = Hurt > 0;
			C.bSkill2 = bReady && D < 12.f;
			int32 Fallen = 0;
			for (const TUniquePtr<FSimUnit>& A : Sim.Units)
				if (A->bActive && A->C.Team == U.C.Team && !A->C.bAlive && FVector2D::Distance(FVector2D(A->C.DeathZ, A->C.DeathX), P2(U.Pos())) < 15.f) ++Fallen;
			C.bUlt = Fallen >= 1 || Allies(6.f, 0.5f) >= 2 || Hp < 0.3f;
		}
		else if (K == TEXT("tepegoz"))
		{
			C.bAlt = bReady && D < 5.5f;
			C.bSkill1 = bT && Hp < 0.75f && D < 8.f;
			C.bSkill2 = bT && D < 3.6f;
			const int32 N = Foes(4.255f);
			C.bUlt = N >= 2 || (N >= 1 && Hp < 0.45f);
		}
		else if (K == TEXT("albasti"))
		{
			C.bAlt = bReady && D > 1.5f && D < 4.f;
			C.bSkill1 = bReady && D < 8.f && KitOf(*T) != EKit::Tank;
			C.bSkill2 = !bT || D > 9.f;
			C.bUlt = Foes(16.f) >= 2;
		}
		else if (K == TEXT("sulmus"))
		{
			C.bAlt = bReady && D < 9.f;
			C.bSkill1 = bReady && D < 15.f;
			C.bSkill2 = bT && Hp < 0.45f;
			C.bUlt = bReady && D < 35.f;
		}
		else if (K == TEXT("erlik"))
		{
			C.bAlt = bReady && D < 2.8f;
			C.bSkill1 = bT;
			C.bSkill2 = Hp < 0.3f || Allies(15.f, 0.3f) > 0;
			C.bUlt = Foes(6.f) >= 2 || Hurt >= 2;
		}
		else if (K == TEXT("bozkurt"))
		{
			C.bAlt = bReady && D < 22.f && !bMarked;
			C.bSkill1 = bReady && D > 3.f && D < 10.f;
			C.bSkill2 = !bT || D > 12.f;
			C.bUlt = Allies(14.f) >= 2 && Foes(15.f) >= 1;
		}
		else if (K == TEXT("ulgen"))
		{
			C.bAlt = bT && D < 4.f;
			bool bAllyLow = false;
			for (const TUniquePtr<FSimUnit>& A : Sim.Units)
				if (A.Get() != &U && A->bActive && A->C.bAlive && A->C.Team == U.C.Team && Frac(*A) < 0.6f && D2(U, *A) < 18.f && Sim.Sees(U.Chest(), A->Chest())) bAllyLow = true;
			C.bSkill1 = bAllyLow || Hp < 0.5f;
			C.bSkill2 = bReady && D < 30.f;
			const int32 N = Foes(9.f);
			C.bUlt = N >= 2 || (N >= 1 && Hp < 0.4f);
		}
		else if (K == TEXT("sahmaran"))
		{
			C.bAlt = bReady && D < 18.f;
			C.bSkill1 = bReady && D < 14.f;
			C.bSkill2 = Hp < 0.45f;
			C.bUlt = Foes(7.f) >= 2 || Allies(6.f, 0.6f) >= 2;
		}
		else if (K == TEXT("kam"))
		{
			C.bAlt = Hp < 0.6f || Allies(6.f, 0.9f) >= 2;
			C.bSkill1 = Allies(15.f, 0.9f) > 0;
			C.bSkill2 = Foes(10.f) >= 2 || Foes(4.f) >= 1;
			C.bUlt = Allies(10.f, 0.4f) >= 2 || Foes(12.f) >= 3;
		}
		C.bAlt &= U.Cooldown(EAbilitySlot::Alt) <= 0.f;
		C.bSkill1 &= U.Cooldown(EAbilitySlot::Skill1) <= 0.f;
		C.bSkill2 &= U.Cooldown(EAbilitySlot::Skill2) <= 0.f;
		C.bUlt &= U.C.Ult >= CombatRules::UltMax;
		return C;
	}

	void Think(FOtukenSim& Sim, FSimUnit& U, FBotState& A, float Dt, const INavQuery* Nav)
	{
		FRandomStream& R = Sim.Rng;
		const EKit Kit = KitOf(U);
		const FStatusSet& St = U.C.Status;
		const FVector2D Me = P2(U.Pos());
		A.ThinkT -= Dt; A.StrafeT -= Dt; A.OffT -= Dt;
		if (A.StrafeT <= 0.f) { A.Strafe = -A.Strafe; A.StrafeT = R.FRandRange(0.7f, 1.8f); }
		if (A.OffT <= 0.f) { A.OffT = R.FRandRange(3.f, 6.f); A.Off = FVector2D(R.FRandRange(-1.665f, 1.665f), R.FRandRange(-1.665f, 1.665f)); }

		const bool bFresh = A.ThinkT <= 0.f;
		if (bFresh)
		{
			A.ThinkT = R.FRandRange(0.18f, 0.3f);
			const float See = St.Has(EStatus::Blind) ? 0.f : (St.Has(EStatus::Nightmare) ? NightmareSight : Sight);
			int32 Best = -1; float BestS = TNumericLimits<float>::Max();
			for (const TUniquePtr<FSimUnit>& E : Sim.Units)
			{
				if (!E->bActive || !E->C.bAlive || E->C.Team == U.C.Team || !Usable(E.Get())) continue;
				if (!IsFfa(Sim) && SimSpace::Dist2D(E->Pos(), HomeOf(*E)) < CampGuard) continue; // do not dive into camps
				const float D = D2(U, *E);
				if (D > See) continue;
				const float S = D - (Frac(*E) < 0.4f ? WeakBonus : 0.f);
				if (S < BestS && Sim.Sees(U.Chest(), E->Chest())) { BestS = S; Best = E->Index(); }
			}
			if (Best != A.Target) { A.Target = Best; A.Seen = 0.f; }
			if (Kit == EKit::Healer)
			{
				int32 W = -1; float WR = 2.f;
				for (const TUniquePtr<FSimUnit>& O : Sim.Units)
				{
					if (O.Get() == &U || !O->bActive || !O->C.bAlive || O->C.Team != U.C.Team) continue;
					const float RR = Frac(*O) - (O->C.bIsHuman ? 0.08f : 0.f);
					if (D2(U, *O) < WardRange && RR < WR) { WR = RR; W = O->Index(); }
				}
				A.Ward = W;
			}
		}

		FSimUnit* T = Sim.UnitAt(A.Target);
		if (!Usable(T) || St.Has(EStatus::Blind)) T = nullptr;
		if (T) A.Seen += Dt;
		const float Hp = Frac(U);
		const float Dist = T ? D2(U, *T) : 0.f;
		FSimUnit* Ward = Sim.UnitAt(A.Ward);
		if (Ward && !Ward->C.bAlive) Ward = nullptr;
		FVector2D Mv = FVector2D::ZeroVector;
		bool bGoal = false; FVector2D Goal;
		const float Pref = PreferredDistance(Kit);
		const FVector2D Home = P2(HomeOf(U));

		// Hurt: a ready kit close by (or badly hurt and nearer than home), else home (SPEC 5.3.4).
		int32 KitI = -1; float KitD = TNumericLimits<float>::Max();
		if (Hp < 0.5f)
			for (int32 I = 0; I < Sim.Kits.Num(); ++I)
				if (Sim.Kits[I].Back <= 0.f) { const float D = FVector2D::Distance(Me, P2(Sim.Kits[I].Pos)); if (D < KitD) { KitD = D; KitI = I; } }
		if (KitI >= 0 && (KitD < 9.f || (Hp < 0.28f && KitD < FVector2D::Distance(Me, Home)))) { bGoal = true; Goal = P2(Sim.Kits[KitI].Pos); }
		else if (Hp < 0.28f && Kit != EKit::Tank && !IsFfa(Sim) && FVector2D::Distance(Me, Home) > CampGuard) { bGoal = true; Goal = Home; }
		else if (T)
		{
			const FVector2D Dir = (P2(T->Pos()) - Me) / FMath::Max(Dist, 0.001f);
			if (Dist > Pref + 0.925f) Mv = Dist > 4.f ? NavDir(Sim, U, A, P2(T->Pos()), Dt, Nav) : Dir;
			else if (Dist < Pref - 1.295f) Mv = -Dir;
			const float Sw = (Kit == EKit::Tank || Kit == EKit::Wolf) ? 0.35f : 0.8f;
			Mv += FVector2D(-Dir.Y, Dir.X) * (A.Strafe * Sw);
			if (Kit == EKit::Healer && Ward && D2(U, *Ward) > 3.33f) Mv = Mv * 0.4f + NavDir(Sim, U, A, P2(Ward->Pos()), Dt, Nav);
		}
		else if (Kit == EKit::Healer && Ward && D2(U, *Ward) > 2.96f && Frac(*Ward) < 0.95f) { bGoal = true; Goal = P2(Ward->Pos()); }
		else { bGoal = true; Goal = P2(GoalFor(Sim, U, A.Off)); }
		if (bGoal && FVector2D::Distance(Me, Goal) > 0.444f) Mv = NavDir(Sim, U, A, Goal, Dt, Nav);

		// Unstick (SPEC 5.3.7).
		A.ChkT -= Dt;
		if (A.ChkT <= 0.f)
		{
			A.ChkT = 0.5f;
			if (FVector2D::Distance(Me, P2(A.Last)) < 0.259f && Mv.Size() > 0.5f && !T) { A.UnT = 0.7f; A.UnA = R.FRand() * 2.f * PI; A.Path.Reset(); }
			A.Last = U.Pos();
		}
		if (A.UnT > 0.f) { A.UnT -= Dt; Mv = FVector2D(FMath::Cos(A.UnA), FMath::Sin(A.UnA)); }
		if (Mv.Size() > 1.f) Mv.Normalize();
		A.Move = Mv;

		float Yaw = U.Cmd.Yaw, Pitch = U.Cmd.Pitch;
		A.bFire = false;
		if (T)
		{
			// Chest aim, horizontal lead for projectiles, low-pass jitter (SPEC 5.4).
			FVector Aim = T->Chest();
			const FAbilityData& F = U.Hero->Fire();
			if (!IsMelee(U) && F.Speed > 0.f) { FVector V = T->Vel(); V.Z = 0.f; Aim += V * (Dist / F.Speed * 0.85f); }
			const FVector To = Aim - U.Eye();
			A.Jit += (R.FRandRange(-1.f, 1.f) * A.Profile.AimJitter - A.Jit) * FMath::Min(1.f, Dt * 4.f);
			Yaw = FMath::Atan2(To.Y, To.X) + A.Jit;
			Pitch = FMath::Atan2(To.Z, FVector2D(To.X, To.Y).Size()) + A.Jit * 0.4f;
			const float Rng = IsMelee(U) ? F.Range + U.Radius() + T->Radius() * 0.6f : F.Range * 0.92f;
			A.bFire = A.Seen > A.Profile.Reaction && Dist < Rng;
		}
		else if (Mv.SizeSquared() > 1e-4f)
		{
			Yaw = RotateToward(Yaw, FMath::Atan2(Mv.Y, Mv.X), Dt * 8.f);
			Pitch = FMath::FInterpConstantTo(Pitch, 0.f, Dt, 1.f);
		}

		if (bFresh || !A.bHasAbil)
		{
			A.Abil = ChooseAbilities(Sim, U, T, Dist, T && A.Seen > A.Profile.Reaction, A.Seen, A.Profile.Reaction);
			A.bHasAbil = true;
		}

		FSimCommand& C = U.Cmd;
		C.Yaw = Yaw;
		C.Pitch = SimSpace::ClampPitch(Pitch);
		const FVector2D Fwd(FMath::Cos(Yaw), FMath::Sin(Yaw)), Right(-FMath::Sin(Yaw), FMath::Cos(Yaw));
		C.MoveY = FVector2D::DotProduct(Mv, Fwd);
		C.MoveX = FVector2D::DotProduct(Mv, Right);
		ECommandButtons B = ECommandButtons::None;
		if (A.bFire) B |= ECommandButtons::Fire;
		if (A.Abil.bAlt && U.Cooldown(EAbilitySlot::Alt) <= 0.f) B |= ECommandButtons::Alt;
		if (A.Abil.bSkill1 && U.Cooldown(EAbilitySlot::Skill1) <= 0.f) B |= ECommandButtons::Skill1;
		if (A.Abil.bSkill2 && U.Cooldown(EAbilitySlot::Skill2) <= 0.f) B |= ECommandButtons::Skill2;
		if (A.Abil.bUlt && U.C.Ult >= CombatRules::UltMax) B |= ECommandButtons::Ult;
		C.Buttons = B;
	}

	TArray<FSeat> PlanFill(const FOtukenSim& Sim, EGameModeKind Mode, EDifficulty Difficulty, FRandomStream& Rng)
	{
		TArray<FSeat> Out;
		const TArray<FHeroSpec>& All = HeroCatalog::All();
		auto Draw = [&](TFunctionRef<bool(const FString&)> Taken) -> FString
		{
			TArray<FString> Pool;
			for (const FHeroSpec& H : All) if (!Taken(H.Stats.Key)) Pool.Add(H.Stats.Key);
			return Pool.Num() ? Pool[Rng.RandRange(0, Pool.Num() - 1)] : All[Rng.RandRange(0, All.Num() - 1)].Stats.Key;
		};
		if (Mode == EGameModeKind::Ffa)
		{
			int32 N = 0;
			for (const TUniquePtr<FSimUnit>& U : Sim.Units) N += U->bActive ? 1 : 0;
			while (N < MatchRules::Ffa::Size)
			{
				const FString H = Draw([&](const FString& K)
				{
					for (const TUniquePtr<FSimUnit>& U : Sim.Units) if (U->bActive && U->C.HeroKey == K) return true;
					for (const FSeat& S : Out) if (S.Hero == K) return true;
					return false;
				});
				Out.Add({ -1, H, Difficulty });
				++N;
			}
			return Out;
		}
		for (int32 Team = 0; Team < 2; ++Team)
		{
			int32 N = 0; bool bHuman = false;
			for (const TUniquePtr<FSimUnit>& U : Sim.Units)
				if (U->bActive && U->C.Team == Team) { ++N; bHuman |= U->C.bIsHuman; }
			for (; N < MatchRules::TeamSize; ++N)
			{
				const FString H = Draw([&](const FString& K)
				{
					for (const TUniquePtr<FSimUnit>& U : Sim.Units) if (U->bActive && U->C.Team == Team && U->C.HeroKey == K) return true;
					for (const FSeat& S : Out) if (S.Team == Team && S.Hero == K) return true;
					return false;
				});
				Out.Add({ Team, H, bHuman ? EDifficulty::Ally : Difficulty });
			}
		}
		return Out;
	}

	void FDirector::Adopt(FSimUnit& U, EDifficulty D)
	{
		U.bBot = true;
		FBotState& S = States.FindOrAdd(U.Index());
		S = FBotState();
		S.Profile = FBotProfile::For(D);
		U.C.DamageMul = S.Profile.DamageMul;
	}

	void FDirector::Step(FOtukenSim& Sim, float Dt)
	{
		for (const TUniquePtr<FSimUnit>& P : Sim.Units)
		{
			FSimUnit& U = *P;
			FBotState* S = U.bActive && U.bBot ? States.Find(U.Index()) : nullptr;
			if (!S) continue;
			if (Sim.bPractice || !U.C.bAlive || (Sim.Mode && Sim.Mode->IsOver())) { U.Cmd.MoveX = U.Cmd.MoveY = 0.f; U.Cmd.Buttons = ECommandButtons::None; continue; }
			if ((Sim.TickCount + U.Index()) % static_cast<int32>(ThinkStride) == 0) Think(Sim, U, *S, Dt * ThinkStride, Nav);
			else U.Cmd.Buttons &= (ECommandButtons::Fire | ECommandButtons::Alt); // one-shot presses are not repeated
		}
	}
}
