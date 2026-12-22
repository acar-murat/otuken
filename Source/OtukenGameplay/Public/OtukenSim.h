// The authoritative match simulation (docs/SPEC.md 2-3, 7). Plain C++ on top of OtukenCore so it runs the same on
// the host, offline and in automation tests. Space: Unreal axes (X forward, Y right, Z up) in METRES; the actor
// layer converts to centimetres. Core rule space maps as rule.x = Y, rule.z = X, rule.y = Z, and yaw is the same.
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"

namespace Otuken
{
	struct FSimUnit;
	class FOtukenSim;
	class FModeRules;

	namespace SimSpace
	{
		inline FVector Forward(float Yaw) { return FVector(FMath::Cos(Yaw), FMath::Sin(Yaw), 0.f); }
		inline FVector Aim(float Yaw, float Pitch) { const float C = FMath::Cos(Pitch); return FVector(FMath::Cos(Yaw) * C, FMath::Sin(Yaw) * C, FMath::Sin(Pitch)); }
		inline float YawTo(const FVector& A, const FVector& B) { return FMath::Atan2(B.Y - A.Y, B.X - A.X); }
		inline float Dist2D(const FVector& A, const FVector& B) { return FVector::Dist2D(A, B); }
		inline FVector FlatDir(const FVector& From, const FVector& To) { FVector D = To - From; D.Z = 0; return D.GetSafeNormal(); }
		inline float ClampPitch(float P) { return FMath::Clamp(P, -WorldConst::PitchLimit, WorldConst::PitchLimit); }
		/** Team spawn slot (rule x, z) in sim space. */
		inline FVector SpawnPoint(int32 Team, int32 Slot) { float X, Z; MatchRules::SpawnSlot(Team, Slot, X, Z); return FVector(Z, X, 0.f); }
		/** Sphere (radius R) swept From->To against an upright capsule standing at Feet; T in [0,1] of the first touch. */
		OTUKENGAMEPLAY_API bool SweepCapsule(const FVector& From, const FVector& To, float R, const FVector& Feet, float CapR, float CapH, float& OutT);
	}

	/** One player command: view-relative move stick, view angles (rad) and held buttons. */
	struct FSimCommand
	{
		float MoveX = 0.f, MoveY = 0.f, Yaw = 0.f, Pitch = 0.f;
		ECommandButtons Buttons = ECommandButtons::None;
		bool Has(ECommandButtons B) const { return EnumHasAnyFlags(Buttons, B); }
	};

	/** The physical body of a unit (a character on the host, a stub in tests). Metres, sim space. */
	class ISimBody
	{
	public:
		virtual ~ISimBody() = default;
		virtual FVector GetPos() const = 0;
		virtual FVector GetVel() const = 0;
		virtual bool IsGrounded() const = 0;
		virtual void Teleport(const FVector& P) = 0;
		virtual void SetVelocity(const FVector& V) = 0;
		/** Push: X/Y added; Z raised to at least V.Z when V.Z > 0 (launch). */
		virtual void AddVelocity(const FVector& V) = 0;
		/** Movement limits from the rules: speed (m/s), stick allowed, stick reversed (Astray), extra velocity (tether pull). */
		virtual void SetMoveState(float Speed, bool bCanMove, bool bReverse, const FVector& Extra) = 0;
		virtual void SetDash(bool bOn, const FVector& Dir, float Speed, bool bSteer) = 0;
		virtual void SetGhost(bool bGhost, bool bInvisible) = 0;
		/** Carried units (swallowed, riding) are placed by the sim every tick. */
		virtual void SetCarried(bool bCarried) = 0;
		virtual void OnRespawn() {}
	};

	/** World queries. Null world = flat ground at 0 and nothing in the way. */
	class ISimWorld
	{
	public:
		virtual ~ISimWorld() = default;
		virtual float GroundHeight(float X, float Y) const = 0;
		/** First static-world hit on the segment. */
		virtual bool Raycast(const FVector& From, const FVector& To, FVector& OutHit) const = 0;
		virtual void Dig(float X, float Y, float RadiusFlat) {}
	};

	struct FShotSpec
	{
		FVector Origin = FVector::ZeroVector, Dir = FVector::ForwardVector;
		float Damage = 0.f, Speed = 0.f, Range = 0.f, Radius = 0.f, Gravity = 0.f;
		EProjectileKind Kind = EProjectileKind::Orb;
		bool bPierce = false, bGhost = false;
		EAbilitySlot Slot = EAbilitySlot::Fire;
	};

	struct FProjectile
	{
		int32 Id = 0, Owner = -1;
		FString HeroKey;
		FShotSpec S;
		FVector Pos = FVector::ZeroVector, Vel = FVector::ZeroVector;
		float Travelled = 0.f, TrenchAcc = 0.f;
		TArray<int32, TInlineAllocator<4>> Hit;
		bool bDead = false;
	};

	struct FZoneSpec
	{
		EZoneKind Kind = EZoneKind::Trail;
		FVector Pos = FVector::ZeroVector;
		float Radius = 1.f, Life = 1.f;
		EAbilitySlot Slot = EAbilitySlot::Skill1;
	};

	struct FZone
	{
		int32 Id = 0, Owner = -1;
		FZoneSpec S;
		float Age = 0.f;
		FPulseClock Clock = FPulseClock(WorldConst::PulseInterval, true);
		bool bDead = false;
	};

	struct FSummonSpec
	{
		ESummonKind Kind = ESummonKind::SpiritWolf;
		FVector Pos = FVector::ZeroVector;
		float Yaw = 0.f, Life = 7.f, Speed = 5.365f, TurnRate = 10.f, HuntRange = 16.65f, Bite = 14.f, BiteInterval = 0.45f, BitePad = 0.2f;
		FString Shape;
	};

	struct FSummon
	{
		int32 Id = 0, Owner = -1, Target = -1;
		FSummonSpec S;
		FVector Pos = FVector::ZeroVector;
		float Yaw = 0.f, Age = 0.f, BiteT = 0.f;
		bool bDead = false;
	};

	struct FDashSpec
	{
		FVector Dir = FVector::ForwardVector;
		float Speed = 0.f, Duration = 0.f, JumpUp = 0.f, EndAfter = 0.f, ContactDamage = 0.f, ContactHeal = 0.f, ContactPad = 0.3f;
		bool bSteer = false;
		EAbilitySlot Slot = EAbilitySlot::Skill2;
	};

	/** What an ability is resolving for: the sim, the caster and the slot. Building blocks for the hero kits. */
	struct OTUKENGAMEPLAY_API FAbilityCtx
	{
		FOtukenSim& Sim;
		FSimUnit& Me;
		EAbilitySlot Slot;

		const FAbilityData& A() const;
		float Now() const;
		bool IsBot() const;

		FDamageResult Damage(FSimUnit& T, float Amount, const FVector& From, EDamageFlags F = EDamageFlags::Ability);
		float Heal(FSimUnit& T, float Amount);
		void Give(FSimUnit& T, EStatus S, float Time);
		void Give(FSimUnit& T, EStatus S, float Time, float Value);
		void Set(FSimUnit& T, EStatus S, float Time);
		void Remove(FSimUnit& T, EStatus S);
		void Overhealth(FSimUnit& T, float AtLeast);
		void Push(FSimUnit& T, const FVector& V);
		/** Slot's main and second statuses (value only when non-zero). */
		void GiveStatuses(FSimUnit& T);

		/** Melee sweep (SPEC 3.2, Godot reach rule). Always swings. */
		bool Melee();
		/** The slot's projectile along the aim, lifted by AimLift and turned by YawOffset (SPEC 3.1.1). */
		bool Shoot(float YawOffset = 0.f, float DamageOverride = -1.f, float SpeedMul = 1.f);
		int32 Shoot(const FShotSpec& S);

		TArray<FSimUnit*> FoesIn(const FVector& Center, float Radius) const;
		TArray<FSimUnit*> AlliesIn(const FVector& Center, float Radius) const;
		/** Foes within range touching the caster or within HalfAngle of its facing, optionally in sight. */
		TArray<FSimUnit*> Cone(float Range, float HalfAngle, bool bSight) const;
		/** The unit nearest the aim line (Godot pick): slot range, arc (bot arc for bots). */
		FSimUnit* Pick(bool bFoes) const;
		FSimUnit* Pick(bool bFoes, float Range, float Cone, bool bSight) const;
		FSimUnit* MostHurtAlly(float Range, float Below) const;
		bool Sees(const FSimUnit& T) const;

		FDashSpec Dash(const FVector& Dir, float Speed) const;
		void StartDash(const FDashSpec& D);
		void CancelDash(FSimUnit& T);
		int32 AddZone(const FZoneSpec& Z);
		int32 Summon(const FSummonSpec& S);
		void Dig(float X, float Y, float RadiusFlat);
		void Revive(FSimUnit& T, float Fraction, float Over, float Invuln);
		void SetHealth(FSimUnit& T, float Health);
		float Random01() const;
		/** Knock-back so the eased velocity travels about Metres (v = d x 12) plus Up. */
		static FVector Knock(const FVector& From, const FSimUnit& T, float Metres, float Up);
	};

	/** One hero's kit. One class per hero (Private/Heroes). Kits may keep per-unit state. */
	class OTUKENGAMEPLAY_API FHeroKit
	{
	public:
		virtual ~FHeroKit() = default;
		virtual bool Fire(FAbilityCtx& X);
		virtual bool Alt(FAbilityCtx& X) = 0;
		virtual bool Skill1(FAbilityCtx& X) = 0;
		virtual bool Skill2(FAbilityCtx& X) = 0;
		/** Ultimates always succeed. */
		virtual void Ult(FAbilityCtx& X) = 0;
		virtual void OnImpact(FAbilityCtx& X, const FShotSpec& S, const FVector& At, FSimUnit* Target) {}
		virtual void OnDashEnd(FAbilityCtx& X, const FDashSpec& D, bool bLanded) {}
		static TUniquePtr<FHeroKit> Make(const FString& HeroKey);
	};

	struct OTUKENGAMEPLAY_API FSimUnit
	{
		FCombatant C;
		const FHeroSpec* Hero = nullptr;
		TUniquePtr<FHeroKit> Kit;
		ISimBody* Body = nullptr;
		FString Name;
		bool bBot = false, bActive = true;
		int32 SpawnSlot = 0;
		FString PendingHero;

		FSimCommand Cmd;
		float Yaw = 0.f, Pitch = 0.f;
		/** Fire, Alt, Skill1, Skill2 timers. Not reset on respawn (SPEC 2.1.3). */
		float Cd[4] = { 0.f, CombatRules::InitialAltCooldown, CombatRules::InitialSkill1Cooldown, CombatRules::InitialSkill2Cooldown };
		float SinceFire = 999.f;
		int32 FireCount = 0;
		/** Magazine (0 max = no ammo) and reload time left. Auto-reload when empty; abilities cancel a reload. */
		int32 Ammo = 0;
		float ReloadT = 0.f;
		int32 MaxAmmo() const { return Hero ? Hero->Stats.Magazine : 0; }
		bool IsReloading() const { return ReloadT > 0.f; }

		int32 StatusSrc[static_cast<int32>(EStatus::Count)];
		EAbilitySlot StatusSlot[static_cast<int32>(EStatus::Count)];
		FPulseClock Pulse = FPulseClock(WorldConst::PulseInterval, false);
		FVector Extra = FVector::ZeroVector;

		bool bDashing = false;
		FDashSpec Dash;
		float DashT = 0.f, DashTrailT = 0.f;
		TArray<int32, TInlineAllocator<8>> DashHit;
		FVector DashDir = FVector::ForwardVector;
		bool bGhostApplied = false, bCarriedApplied = false;

		FSimUnit();
		~FSimUnit();
		int32 Index() const { return C.Index; }
		FVector Pos() const { return Body ? Body->GetPos() : FVector::ZeroVector; }
		FVector Vel() const { return Body ? Body->GetVel() : FVector::ZeroVector; }
		bool Grounded() const { return !Body || Body->IsGrounded(); }
		float Radius() const { return Hero ? Hero->Stats.CapsuleRadius : 0.45f; }
		FVector Eye() const { return Pos() + FVector(0, 0, WorldConst::EyeHeight); }
		FVector Chest() const { return Pos() + FVector(0, 0, WorldConst::ChestHeight); }
		FVector AimDir() const { return SimSpace::Aim(Yaw, Pitch); }
		FVector Facing() const { return SimSpace::Forward(Yaw); }
		const FAbilityData& Data(EAbilitySlot S) const { return (*Hero)[S]; }
		float Cooldown(EAbilitySlot S) const { return S < EAbilitySlot::Ult ? FMath::Max(0.f, Cd[static_cast<int32>(S)]) : 0.f; }
		/** Copy the body transform into the rules state. */
		void Sync();
	};

	/** Health kits (SPEC 3.11): host decides pickups, replicates a ready bitmask. */
	struct FHealthKit { FVector Pos = FVector::ZeroVector; bool bBig = false; float Back = 0.f; };

	/** The match: units, projectiles, zones, summons, kits and the mode, stepped at a fixed 60 Hz. */
	class OTUKENGAMEPLAY_API FOtukenSim
	{
	public:
		FOtukenSim();
		~FOtukenSim();

		ISimWorld* World = nullptr;
		float Time = 0.f;
		int32 TickCount = 0;
		bool bPractice = false;
		FRandomStream Rng = FRandomStream(1071);
		TArray<TUniquePtr<FSimUnit>> Units;
		TArray<FProjectile> Projectiles;
		TArray<FZone> Zones;
		TArray<FSummon> Summons;
		TArray<FHealthKit> Kits;
		TUniquePtr<FModeRules> Mode;

		// Events (host side). Cosmetic consumers only.
		TFunction<void(const FHitEvent&)> OnHit;
		TFunction<void(const FProjectile&)> OnShot;
		TFunction<void(const FZone&)> OnZone;
		TFunction<void(const FKillResult&)> OnKill;
		TFunction<void(int32 Unit, EAbilitySlot Slot)> OnAbility;
		TFunction<void(int32 Kit, int32 Unit)> OnKitTaken;
		/** A projectile ended: hit a unit (Target >= 0), the world, or ran out of range. */
		TFunction<void(const FProjectile&, const FVector& At, int32 Target)> OnImpact;
		TFunction<void(const FSummon&)> OnSummon;
		TFunction<void(float X, float Y, float R)> OnDig;
		TFunction<void(int32 Unit)> OnRevive;
		TFunction<void(int32 Unit)> OnRespawn;
		/** Called at the start of every Step, before units read their commands (the bot director). */
		TFunction<void(FOtukenSim&, float)> OnBeforeStep;

		FSimUnit& AddUnit(const FString& HeroKey, int32 Team, ISimBody* Body, bool bHuman, bool bBot = false);
		void RemoveUnit(int32 Index);
		void StartMatch(EGameModeKind Kind);
		void Step(float Dt = WorldConst::SimulationDt);
		/** Default kit layout until the map provides one: 2 big at the flanks of the centre, 4 small. */
		void DefaultKits();

		FSimUnit* UnitAt(int32 I) const { return Units.IsValidIndex(I) && Units[I]->bActive ? Units[I].Get() : nullptr; }
		float GroundZ(float X, float Y) const { return World ? World->GroundHeight(X, Y) : 0.f; }
		bool Sees(const FVector& A, const FVector& B) const { FVector H; return !World || !World->Raycast(A, B, H); }
		TArray<FCombatant*> Combatants() const;
		int32 TeamOf(int32 I) const { const FSimUnit* U = UnitAt(I); return U ? U->C.Team : -1; }

		// rules used by kits
		FDamageResult Damage(FSimUnit* Src, FSimUnit& Tgt, float Amount, const FVector& From, EDamageFlags F, EAbilitySlot Slot);
		float Heal(FSimUnit* Src, FSimUnit& Tgt, float Amount);
		void Give(FSimUnit* Src, EAbilitySlot Slot, FSimUnit& Tgt, EStatus Id, float T, bool bValue, float V, bool bSet = false);
		void RemoveStatus(FSimUnit& U, EStatus Id);
		void Push(FSimUnit& U, const FVector& V);
		int32 Shoot(FSimUnit& Owner, const FShotSpec& S);
		int32 AddZone(FSimUnit& Owner, const FZoneSpec& S);
		int32 AddSummon(FSimUnit& Owner, const FSummonSpec& S);
		void StartDash(FSimUnit& U, const FDashSpec& D);
		void EndDash(FSimUnit& U, bool bLanded);
		void Revive(FSimUnit& U, float Fraction, float Over, float Invuln);
		void Respawn(FSimUnit& U);
		void RespawnAll();
		/** Instant while alive within 10 m of home, else at respawn. Unique per team [FIX 19.5.6]. */
		bool ChangeHero(FSimUnit& U, const FString& Key);
		void Dig(float X, float Y, float R);

		// slot use, as Godot's _try_fire / _try_slot / _try_ult (public for tests)
		bool TryFire(FSimUnit& U);
		bool TrySlot(FSimUnit& U, EAbilitySlot S);
		bool TryUlt(FSimUnit& U);
		/** Start a reload (R, or automatically when empty). False when full, reloading or ammo-less. */
		bool TryReload(FSimUnit& U);
		FVector SpawnFor(const FSimUnit& U);

	private:
		int32 NextId = 0;
		void StepUnit(FSimUnit& U, float Dt);
		void StepLinks(FSimUnit& U);
		void UnitPulse(FSimUnit& U);
		void PulseDamage(FSimUnit& U, EStatus Id, float Fallback, EDamageFlags F);
		void PulseHeal(FSimUnit& U, EStatus Id, float Fallback);
		void OnStatusEnded(FSimUnit& U, EStatus Id);
		void SpitOut(FSimUnit& U);
		void ThrowOff(FSimUnit& Rider);
		FSimUnit* RideTarget(const FSimUnit& Rider) const;
		void Carry(FSimUnit& U);
		void ApplyBodyState(FSimUnit& U);
		void Kill(FSimUnit& Victim, FSimUnit* Killer);
		void ClearLinks(FSimUnit& U);
		void BreakDisguise(FSimUnit& U);
		void StepDashes(float Dt);
		void StepProjectiles(float Dt);
		void StepProjectile(FProjectile& P, float Dt);
		void Impact(FProjectile& P, const FVector& At, FSimUnit* Target);
		void StepZones(float Dt);
		void StepSummons(float Dt);
		void StepHealing(float Dt);
		void ApplyHero(FSimUnit& U, const FString& Key, bool bChange);
	};
}
