#include "HeroCatalog.h"
#include "DamagePipeline.h"

// Ported from the engine-free C# catalog of the Unity rebuild (same numbers, same order).
// Non-ASCII names use \u escapes so the source stays ASCII.

namespace Otuken
{
	namespace
	{
		using namespace AbilityKeys;
		using K = EAbilityShape;
		using P = EProjectileKind;
		using S = EStatus;

		FHeroStats MakeStats(const TCHAR* Key, const TCHAR* Name, ESide Side, EKit Kit, EPassive Passive, const TCHAR* Color, int32 Difficulty,
			std::initializer_list<const TCHAR*> Strong, std::initializer_list<const TCHAR*> Weak)
		{
			FHeroStats H;
			H.Key = Key;
			H.DisplayName = Name;
			H.Side = Side;
			H.Kit = Kit;
			H.Role = HeroCatalog::RoleOf(Kit);
			H.Passive = Passive;
			H.ColorHex = Color;
			H.Difficulty = Difficulty;
			H.ModelKey = Key;
			for (const TCHAR* T : Strong) H.StrongAgainst.Add(T);
			for (const TCHAR* T : Weak) H.WeakAgainst.Add(T);
			switch (Kit)
			{
			case EKit::Tank: H.TotalHealth = HeroCatalog::TankHp; H.MoveSpeed = HeroCatalog::TankSpeed; H.CapsuleRadius = HeroCatalog::TankRadius; break;
			case EKit::Wolf: H.TotalHealth = HeroCatalog::WolfHp; H.MoveSpeed = HeroCatalog::WolfSpeed; H.CapsuleRadius = HeroCatalog::WolfRadius; break;
			case EKit::Archer: H.TotalHealth = HeroCatalog::ArcherHp; H.MoveSpeed = HeroCatalog::ArcherSpeed; H.CapsuleRadius = HeroCatalog::ArcherRadius;
				H.Magazine = HeroCatalog::ArcherMagazine; H.ReloadTime = HeroCatalog::ArcherReload; break;
			default: H.TotalHealth = HeroCatalog::HealerHp; H.MoveSpeed = HeroCatalog::HealerSpeed; H.CapsuleRadius = HeroCatalog::HealerRadius;
				H.Magazine = HeroCatalog::HealerMagazine; H.ReloadTime = HeroCatalog::HealerReload; break;
			}
			return H;
		}

		FAbilityData Ab(EAbilityShape Shape, float Cooldown = 0.f)
		{
			FAbilityData A;
			A.Shape = Shape;
			A.Cooldown = Cooldown;
			return A;
		}

		FAbilityData Melee(float Cd, float Dmg, float Range, float Arc)
		{
			FAbilityData A = Ab(K::Melee, Cd);
			A.Damage = Dmg; A.Range = Range; A.Arc = Arc;
			return A;
		}

		FAbilityData Shot(float Cd, float Dmg, float Speed, float Range, float Radius, EProjectileKind Kind)
		{
			FAbilityData A = Ab(K::Projectile, Cd);
			A.Damage = Dmg; A.Speed = Speed; A.Range = Range; A.Radius = Radius; A.Projectile = Kind;
			A.Gravity = CombatRules::GravityFor(Kind);
			return A;
		}

		FAbilityData TankFire() { return Melee(0.55f, 42.f, 1.295f, 1.7f); }
		FAbilityData WolfFire() { return Melee(0.28f, 22.f, 0.925f, 1.4f); }
		FAbilityData ArcherFire(EProjectileKind Kd) { return Shot(0.42f, 30.f, 17.575f, 11.84f, 0.148f, Kd); }
		FAbilityData HealerFire(EProjectileKind Kd) { return Shot(0.30f, 15.f, 13.32f, 7.955f, 0.185f, Kd); }

		FAbilityData Passive() { return Ab(K::Passive); }

		FHeroSpec Spec(const FHeroStats& St, FAbilityData Fire, FAbilityData Alt, FAbilityData Skill1, FAbilityData Skill2, FAbilityData Ult, FAbilityData Pas)
		{
			FHeroSpec H;
			H.Stats = St;
			Fire.Slot = EAbilitySlot::Fire;
			Alt.Slot = EAbilitySlot::Alt;
			Skill1.Slot = EAbilitySlot::Skill1;
			Skill2.Slot = EAbilitySlot::Skill2;
			Ult.Slot = EAbilitySlot::Ult;
			Pas.Slot = EAbilitySlot::Passive;
			if (Pas.Shape == K::None) Pas.Shape = K::Passive;
			H.Abilities[0] = MoveTemp(Fire);
			H.Abilities[1] = MoveTemp(Alt);
			H.Abilities[2] = MoveTemp(Skill1);
			H.Abilities[3] = MoveTemp(Skill2);
			H.Abilities[4] = MoveTemp(Ult);
			H.Abilities[5] = MoveTemp(Pas);
			return H;
		}

		// ---- Tengri's Host ----

		FHeroSpec Alp()
		{
			FHeroStats St = MakeStats(TEXT("alp"), TEXT("Alp Er Tunga"), ESide::TengriHost, EKit::Tank, EPassive::BraveMan, TEXT("E8B54A"), 1,
				{ TEXT("mergen"), TEXT("sulmus") }, { TEXT("albasti"), TEXT("tepegoz") });
			St.Gait = { 2.6f, 0.45f, TEXT("armored"), false }; // Godot unit.gd GAIT
			St.Armour = 150.f;

			FAbilityData Alt = Ab(K::Projectile, 4.f); // Short Axe
			Alt.Damage = 50.f; Alt.Speed = 21.f; Alt.Range = 32.f; Alt.Radius = 0.22f; Alt.Projectile = P::Axe; Alt.Gravity = 9.f;
			Alt.Extra = { { AimLift, 0.1f } };

			FAbilityData Sk1 = Ab(K::Self, 9.f); // Felt Shield
			Sk1.Duration = 3.f; Sk1.Status = S::FeltShield; Sk1.StatusTime = 3.f;
			Sk1.Extra = { { FrontMul, CombatRules::FeltShieldMul }, { SpeedMul, CombatRules::FeltShieldSpeedMul } };

			FAbilityData Sk2 = Ab(K::Dash, 8.f); // Tiger's Leap
			Sk2.Speed = 14.f; Sk2.Duration = 0.9f; Sk2.Damage = 40.f; Sk2.Radius = 2.8f; Sk2.Status = S::Stun; Sk2.StatusTime = 0.8f;
			Sk2.Extra = { { JumpUp, 7.5f }, { EndAfter, 0.2f }, { LandRadius, 2.8f } };

			FAbilityData Ult = Ab(K::Radius); // Lament of the Brave
			Ult.Radius = 12.f; Ult.Duration = 8.f; Ult.Status = S::Lament; Ult.StatusTime = 8.f; Ult.Status2 = S::LamentSource; Ult.Status2Time = 8.f;
			Ult.Extra = { { DamageMul, CombatRules::LamentMul }, { DamageMulFallen, CombatRules::Lament2Mul }, { Overhealth, 75.f } };

			FAbilityData Pas = Passive(); // Brave Man
			Pas.Value = 0.75f; Pas.Arc = CombatRules::FrontHalfAngle;

			return Spec(St, TankFire(), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Asena()
		{
			FHeroStats St = MakeStats(TEXT("asena"), TEXT("Asena"), ESide::TengriHost, EKit::Wolf, EPassive::SoleSurvivor, TEXT("C3CCD6"), 2,
				{ TEXT("mergen"), TEXT("erlik") }, { TEXT("tepegoz"), TEXT("alp") });
			St.Gait = { 2.2f, 0.75f, TEXT("light"), false }; // Godot unit.gd GAIT

			FAbilityData Alt = Ab(K::Projectile, 1.2f); // Sling
			Alt.Damage = 20.f; Alt.Speed = 34.f; Alt.Range = 26.f; Alt.Radius = 0.1f; Alt.Projectile = P::Stone; Alt.Gravity = 3.f;

			FAbilityData Sk1 = Ab(K::Cone, 10.f); // Sirius
			Sk1.Range = 12.f; Sk1.Arc = 0.55f; Sk1.bLineOfSight = true;
			Sk1.Status = S::Blind; Sk1.StatusTime = 2.f; Sk1.Status2 = S::Reveal; Sk1.Status2Time = 4.f;

			FAbilityData Sk2 = Ab(K::Dash, 7.f); // The Way Out
			Sk2.Speed = 20.f; Sk2.Duration = 0.26f; Sk2.Damage = 45.f;
			Sk2.Extra = { { ContactPad, 0.3f }, { Invuln, 0.2f }, { TrailInterval, 0.07f }, { TrailRadius, 1.4f }, { TrailLife, 5.f },
				{ TrailHaste, 0.35f }, { TrailHasteTime, 1.2f } };

			FAbilityData Ult = Ab(K::Summon); // Leader of the Pack
			Ult.Radius = 15.f; Ult.Duration = 8.f; Ult.Status = S::Haste; Ult.StatusTime = 8.f; Ult.StatusValue = 0.3f;
			Ult.Status2 = S::Sight; Ult.Status2Time = 8.f;
			Ult.Extra = { { SummonCount, 3.f }, { SummonLife, 7.f }, { SummonAhead, 0.6f }, { SummonSpread, 0.7f }, { SummonHuntRange, 16.65f },
				{ SummonTurnRate, 10.f }, { SummonSpeed, 5.365f }, { SummonBite, 14.f }, { SummonBiteInterval, 0.45f }, { SummonBitePad, 0.2f } };

			FAbilityData Pas = Passive(); // Sole Survivor
			Pas.Range = 12.f; Pas.Status = S::Invuln; Pas.StatusTime = 0.5f;

			return Spec(St, WolfFire(), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Mergen()
		{
			FHeroStats St = MakeStats(TEXT("mergen"), TEXT("Mergen"), ESide::TengriHost, EKit::Archer, EPassive::SeventhFloor, TEXT("9BE37A"), 2,
				{ TEXT("tepegoz"), TEXT("erlik") }, { TEXT("asena"), TEXT("albasti") });
			St.Gait = { 2.5f, 0.5f, TEXT("light"), false }; // Godot unit.gd GAIT

			St.Magazine = 0; St.ReloadTime = 0.f; // charged bow: no ammo
			FAbilityData Fire = ArcherFire(P::Arrow); // Bow of the Seventh Sky
			Fire.Extra = { { ChargeMax, 60.f }, { ChargeDelay, 0.4f }, { ChargeTime, 1.f }, { DownAimPitch, -0.05f }, { DownAimSpeedMul, 1.25f } };

			FAbilityData Alt = Ab(K::Projectile, 10.f); // Hunter's Snare
			Alt.Speed = 15.f; Alt.Range = 24.f; Alt.Radius = 0.12f; Alt.Projectile = P::Snare; Alt.Gravity = 14.f;
			Alt.Status = S::Root; Alt.StatusTime = 1.5f;
			Alt.Extra = { { AimLift, 0.2f }, { ZoneRadius, 1.3f }, { ZoneLife, 20.f }, { MaxActive, 2.f } };

			FAbilityData Sk1 = Ab(K::Targeted, 9.f); // Judgment
			Sk1.Range = 35.f; Sk1.Arc = 0.2f; Sk1.ArcBot = 0.4f; Sk1.bLineOfSight = true;
			Sk1.Status = S::Mark; Sk1.StatusTime = 6.f; Sk1.StatusValue = CombatRules::MarkMul;

			FAbilityData Sk2 = Ab(K::Dash, 8.f); // White Horse
			Sk2.Speed = 9.38875f; Sk2.Duration = 0.8f;
			Sk2.Extra = { { SpeedMul, 2.9f }, { Steerable, 1.f }, { MinVelocity, 0.5f } };

			FAbilityData Ult = Ab(K::Projectile); // Arrow of Tengri
			Ult.Damage = 170.f; Ult.Speed = 28.f; Ult.Range = 54.f; Ult.Radius = 0.26f; Ult.Projectile = P::Tengri; Ult.bPierce = true; Ult.bGhost = true;
			Ult.Extra = { { HomingRange, 30.f }, { HomingCone, 0.6f }, { HomingRate, 3.f }, { TrenchHeight, 3.f }, { TrenchRadius, 1.1f }, { TrenchStep, 2.2f } };

			FAbilityData Pas = Passive(); // Seventh Floor
			Pas.Value = 1.2f; Pas.Range = 1.f;

			return Spec(St, Fire, Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Umay()
		{
			FHeroStats St = MakeStats(TEXT("umay"), TEXT("Umay"), ESide::TengriHost, EKit::Healer, EPassive::SheIsNear, TEXT("F6E6B8"), 2,
				{ TEXT("sulmus"), TEXT("albasti") }, { TEXT("asena"), TEXT("mergen") });
			St.Gait = { 2.4f, 0.3f, TEXT("medium"), false }; // Godot unit.gd GAIT
			St.Shield = 75.f;

			FAbilityData Fire = HealerFire(P::Light); // Tresses of Light
			Fire.Heal = 20.f;

			FAbilityData Alt = Ab(K::Radius, 8.f); // Mother's Blessing
			Alt.Heal = 90.f; Alt.Radius = 4.4f;

			FAbilityData Sk1 = Ab(K::Targeted, 10.f); // Cradle String
			Sk1.Range = 18.f; Sk1.Arc = 0.5f; Sk1.Duration = 5.f; Sk1.Status = S::Tether; Sk1.StatusTime = 5.f;
			Sk1.Extra = { { FallbackRange, 15.f }, { FallbackHpFraction, 0.98f }, { HealPerPulse, 12.5f }, { PullBeyond, 5.f }, { PullSpeed, 6.f },
				{ BreakRange, 18.f } };

			FAbilityData Sk2 = Ab(K::Projectile, 9.f); // Od Ana's Spark
			Sk2.Speed = 16.f; Sk2.Range = 24.f; Sk2.Radius = 0.15f; Sk2.Projectile = P::Ember; Sk2.Gravity = 14.f;
			Sk2.Status = S::NoHeal; Sk2.StatusTime = 0.6f;
			Sk2.Extra = { { AimLift, 0.18f }, { ZoneRadius, 3.f }, { ZoneLife, 4.f }, { DamagePerPulse, 6.f }, { NoHealRefresh, 0.6f } };

			FAbilityData Ult = Ab(K::Radius); // Return of the Soul
			Ult.Radius = 6.f; Ult.Status = S::Invuln; Ult.StatusTime = 2.f;
			Ult.Extra = { { ReviveRange, 15.f }, { ReviveHealthFraction, 0.5f }, { ReviveOverhealth, 50.f }, { ReviveInvuln, 2.f }, { HealRadius, 6.f } };

			FAbilityData Pas = Passive(); // She Is Near
			Pas.Heal = HeroCatalog::HealerAura; Pas.Radius = HeroCatalog::AuraRadius;
			Pas.Extra = { { SelfFactor, 0.5f } };

			return Spec(St, Fire, Alt, Sk1, Sk2, Ult, Pas);
		}

		// ---- Erlik's Horde ----

		FHeroSpec Tepegoz()
		{
			FHeroStats St = MakeStats(TEXT("tepegoz"), TEXT("Tepegöz"), ESide::ErlikHorde, EKit::Tank, EPassive::Giant, TEXT("B5834F"), 1,
				{ TEXT("asena"), TEXT("umay") }, { TEXT("mergen"), TEXT("sulmus") });
			St.Gait = { 3.3f, 0.2f, TEXT("heavy"), false }; // Godot unit.gd GAIT
			St.TotalHealth = 700.f;
			St.Armour = 200.f;
			St.HeadshotMul = CombatRules::GiantHeadshotMul;

			FAbilityData Alt = Ab(K::Cone, 5.f); // Stamp
			Alt.Range = 6.f; Alt.Arc = 0.7f; Alt.bLineOfSight = true; Alt.Damage = 35.f;
			Alt.Status = S::Slow; Alt.StatusTime = 2.f; Alt.StatusValue = 0.4f;

			FAbilityData Sk1 = Ab(K::Self, 12.f); // The Peri's Ring
			Sk1.Duration = 5.f; Sk1.Status = S::Ring; Sk1.StatusTime = 5.f;

			FAbilityData Sk2 = Ab(K::Targeted, 11.f); // Toll of Sheep
			Sk2.Range = 3.8f; Sk2.Arc = 0.9f; Sk2.Status = S::Swallowed; Sk2.StatusTime = 2.f;
			Sk2.Extra = { { DamagePerPulse, 15.f }, { CarryUp, 0.6f }, { SpitAhead, 2.2f }, { SpitSpeed, 6.f }, { SpitUp, 4.f }, { SpitStun, 0.4f } };

			FAbilityData Ult = Ab(K::Radius); // Earthshaker
			Ult.Radius = 4.625f; Ult.Damage = 70.f; Ult.Status = S::Stun; Ult.StatusTime = 1.6f;
			Ult.Extra = { { Crater, 3.f }, { LaunchUp, 6.f }, { Push, 1.48f } };

			FAbilityData Pas = Passive(); // Giant
			Pas.Value = CombatRules::GiantHeadshotMul;

			return Spec(St, Melee(0.65f, 48.f, 1.48f, 1.9f), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Albasti()
		{
			FHeroStats St = MakeStats(TEXT("albasti"), TEXT("Albastı"), ESide::ErlikHorde, EKit::Wolf, EPassive::Guilt, TEXT("FF9A6A"), 3,
				{ TEXT("mergen"), TEXT("umay") }, { TEXT("alp"), TEXT("tepegoz") });
			St.Shield = 50.f;
			St.Gait = { 2.4f, 0.45f, TEXT(""), true };

			FAbilityData Alt = Ab(K::Dash, 5.f); // Lung Thief
			Alt.Speed = 17.f; Alt.Duration = 0.2f; Alt.Damage = 35.f; Alt.Heal = 35.f;
			Alt.Extra = { { ContactPad, 0.3f } };

			FAbilityData Sk1 = Ab(K::Targeted, 10.f); // Ride the Chest
			Sk1.Range = 9.f; Sk1.Arc = 0.5f; Sk1.ArcBot = 0.8f; Sk1.Duration = 2.5f;
			Sk1.Status = S::Pinned; Sk1.StatusTime = 2.5f; Sk1.Status2 = S::Riding; Sk1.Status2Time = 2.5f;
			Sk1.Extra = { { DamagePerPulse, 12.5f }, { SpeedMul, 0.5f }, { ThrowBack, 4.f }, { ThrowUp, 5.f } };

			FAbilityData Sk2 = Ab(K::Self, 12.f); // Shapeshift
			Sk2.Duration = 6.f; Sk2.Status = S::Disguise; Sk2.StatusTime = 6.f; Sk2.Status2 = S::Haste; Sk2.Status2Time = 6.f; Sk2.Status2Value = 0.2f;

			FAbilityData Ult = Ab(K::Radius); // Nightmare
			Ult.Radius = 16.f; Ult.Status = S::Nightmare; Ult.StatusTime = 6.f;
			Ult.Extra = { { DamageMul, CombatRules::NightmareMul }, { BotSight, 6.f }, { PlayerMarkerRange, 8.f } };

			FAbilityData Pas = Passive(); // Guilt
			Pas.Value = 1.3f; Pas.Duration = CombatRules::GuiltTime;

			return Spec(St, Melee(0.26f, 24.f, 0.925f, 1.4f), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Sulmus()
		{
			FHeroStats St = MakeStats(TEXT("sulmus"), TEXT("Şulmus"), ESide::ErlikHorde, EKit::Archer, EPassive::Tempter, TEXT("B98AFF"), 3,
				{ TEXT("tepegoz"), TEXT("alp") }, { TEXT("asena"), TEXT("mergen") });
			St.Gait = { 2.4f, 0.65f, TEXT("light"), false }; // Godot unit.gd GAIT
			St.Shield = 75.f;

			FAbilityData Alt = Ab(K::Projectile, 7.f); // Hex Fan
			Alt.Damage = 28.f; Alt.Speed = 18.5f; Alt.Range = 11.f; Alt.Radius = 0.15f; Alt.Projectile = P::Curse;
			Alt.Extra = { { Count, 5.f }, { Spread, 0.12f } };

			FAbilityData Sk1 = Ab(K::Projectile, 9.f); // Lead Astray
			Sk1.Damage = 20.f; Sk1.Speed = 24.f; Sk1.Range = 22.f; Sk1.Radius = 0.14f; Sk1.Projectile = P::Astray;
			Sk1.Status = S::Astray; Sk1.StatusTime = 2.5f;

			FAbilityData Sk2 = Ab(K::Dash, 9.f); // Up From Below
			Sk2.Speed = 6.475f; Sk2.Duration = 1.5f; Sk2.Status = S::Under; Sk2.StatusTime = 1.5f;
			Sk2.Extra = { { SpeedMul, 2.f }, { Steerable, 1.f } };

			FAbilityData Ult = Ab(K::Radius); // Black Comet
			Ult.Radius = 4.5f; Ult.Damage = 130.f; Ult.Duration = 1.2f;
			Ult.Extra = { { AimRay, 45.f }, { FallbackAhead, 20.f }, { FallTime, 1.2f }, { Crater, 3.f }, { LaunchUp, 5.f }, { Falloff, 0.6f } };

			FAbilityData Pas = Passive(); // Tempter
			Pas.Value = 3.f;

			return Spec(St, ArcherFire(P::Curse), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Erlik()
		{
			FHeroStats St = MakeStats(TEXT("erlik"), TEXT("Erlik"), ESide::ErlikHorde, EKit::Healer, EPassive::Tribute, TEXT("E0566E"), 2,
				{ TEXT("alp"), TEXT("tepegoz") }, { TEXT("asena"), TEXT("albasti") });
			St.Gait = { 2.8f, 0.25f, TEXT("heavy"), false }; // Godot unit.gd GAIT
			St.Armour = 75.f;

			FAbilityData Fire = HealerFire(P::Tamu); // Tamu Fire
			Fire.Speed = 14.8f; Fire.Status = S::Burn; Fire.StatusTime = 3.f;
			Fire.Extra = { { DamagePerPulse, 2.5f }, { ImpactHeal, 12.f }, { ImpactHealRadius, 2.5f } };

			FAbilityData Alt = Ab(K::Cone, 4.f); // Anvil Strike
			Alt.Range = 3.f; Alt.Arc = 0.9f; Alt.Damage = 40.f;
			Alt.Extra = { { LaunchUp, 5.f }, { Push, 1.6f }, { PushUp, 0.2f } };

			FAbilityData Sk1 = Ab(K::Summon, 14.f); // Judge of the Dead
			Sk1.Extra = { { SearchRange, 15.f }, { FallbackAhead, 1.2f }, { SummonLife, 8.f }, { SummonSpeed, 4.44f }, { SummonBite, 18.f },
				{ SummonBiteInterval, 0.5f } };

			FAbilityData Sk2 = Ab(K::Targeted, 12.f); // Hidden Soil
			Sk2.Range = 15.f; Sk2.Arc = 0.4f; Sk2.Status = S::Hidden; Sk2.StatusTime = 3.f;
			Sk2.Extra = { { HealPerPulse, 10.f } };

			FAbilityData Ult = Ab(K::Zone); // Copper Palace
			Ult.Radius = 6.5f; Ult.Duration = 8.f; Ult.Status = S::Slow; Ult.StatusTime = 0.3f; Ult.StatusValue = 0.45f;
			Ult.Extra = { { HealPerPulse, 15.f }, { DamagePerPulse, 5.f }, { SlowRefresh, 0.3f } };

			FAbilityData Pas = Passive(); // Tribute
			Pas.Value = 8.f; Pas.Range = KillRules::TributeRadius;

			return Spec(St, Fire, Alt, Sk1, Sk2, Ult, Pas);
		}

		// ---- heroes added on the 2026 Unity branch ----

		FHeroSpec Bozkurt()
		{
			FHeroStats St = MakeStats(TEXT("bozkurt"), TEXT("Bozkurt"), ESide::TengriHost, EKit::Wolf, EPassive::PackSense, TEXT("8FA9BC"), 2,
				{ TEXT("albasti"), TEXT("mergen"), TEXT("sahmaran") }, { TEXT("tepegoz"), TEXT("alp"), TEXT("erlik") });
			St.MoveSpeed = HeroCatalog::WolfSpeed * 1.05f;
			St.ModelKey = TEXT("asena");
			St.Gait = { 2.1f, 0.8f, TEXT("light"), false };

			FAbilityData Alt = Ab(K::Targeted, 8.f); // Howl
			Alt.Range = 25.f; Alt.Arc = 0.35f; Alt.ArcBot = 0.6f; Alt.bLineOfSight = true;
			Alt.Status = S::Reveal; Alt.StatusTime = 5.f; Alt.Status2 = S::Mark; Alt.Status2Time = 4.f; Alt.Status2Value = CombatRules::MarkMul;

			FAbilityData Sk1 = Ab(K::Dash, 9.f); // Ergenekon Path
			Sk1.Speed = 20.f; Sk1.Duration = 0.26f; Sk1.Damage = 40.f;
			Sk1.Extra = { { ContactPad, 0.3f }, { TrailRadius, 2.2f }, { TrailLife, 4.f }, { TrailHaste, 0.35f }, { TrailHasteTime, 1.2f } };

			FAbilityData Sk2 = Ab(K::Radius, 12.f); // Keen Nose
			Sk2.Radius = 20.f; Sk2.Status = S::Reveal; Sk2.StatusTime = 4.f; Sk2.Status2 = S::Haste; Sk2.Status2Time = 3.f; Sk2.Status2Value = 0.3f;

			FAbilityData Ult = Ab(K::Radius); // Grey Wolf's Road
			Ult.Radius = 14.f; Ult.Duration = 6.f; Ult.Status = S::Haste; Ult.StatusTime = 6.f; Ult.StatusValue = 0.35f;
			Ult.Status2 = S::Reveal; Ult.Status2Time = 6.f;
			Ult.Extra = { { Overhealth, 50.f }, { AllyRadius, 14.f }, { FoeRadius, 30.f } };

			FAbilityData Pas = Passive(); // Pack Sense
			Pas.Value = 1.15f;

			return Spec(St, Melee(0.28f, 21.f, 0.925f, 1.4f), Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Ulgen()
		{
			FHeroStats St = MakeStats(TEXT("ulgen"), TEXT("Ülgen"), ESide::TengriHost, EKit::Archer, EPassive::SeatOfTheSky, TEXT("8FD6FF"), 2,
				{ TEXT("erlik"), TEXT("albasti"), TEXT("asena") }, { TEXT("mergen"), TEXT("sulmus") });
			St.ModelKey = TEXT("mergen");
			St.Gait = { 2.6f, 0.3f, TEXT("light"), false };

			FAbilityData Fire = ArcherFire(P::SkyBolt); // Sky Bolts
			Fire.Damage = 26.f;
			Fire.Speed = 17.575f * 1.15f;

			FAbilityData Alt = Ab(K::Radius, 6.f); // Thunderclap
			Alt.Radius = 4.f; Alt.Damage = 30.f; Alt.Status = S::Slow; Alt.StatusTime = 1.5f; Alt.StatusValue = 0.4f;

			FAbilityData Sk1 = Ab(K::Targeted, 12.f); // Sky Ward
			Sk1.Range = 18.f; Sk1.Arc = 0.5f;
			Sk1.Extra = { { Overhealth, 80.f }, { HurtFraction, 0.6f } };

			FAbilityData Sk2 = Ab(K::Targeted, 9.f); // Lightning
			Sk2.Range = 30.f; Sk2.Arc = 0.18f; Sk2.ArcBot = 0.4f; Sk2.bLineOfSight = true; Sk2.Damage = 60.f;
			Sk2.Status = S::Blind; Sk2.StatusTime = 1.f;

			FAbilityData Ult = Ab(K::Radius); // Wrath of the Sky
			Ult.Radius = 9.f; Ult.Damage = 110.f; Ult.Status = S::Root; Ult.StatusTime = 1.2f;

			FAbilityData Pas = Passive(); // Seat of the Sky
			Pas.Value = 0.85f; Pas.Range = 1.f;

			return Spec(St, Fire, Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Sahmaran()
		{
			FHeroStats St = MakeStats(TEXT("sahmaran"), TEXT("Şahmaran"), ESide::ErlikHorde, EKit::Archer, EPassive::Venom, TEXT("5FD38A"), 2,
				{ TEXT("umay"), TEXT("ulgen"), TEXT("albasti") }, { TEXT("mergen"), TEXT("asena") });
			St.TotalHealth = 240.f;
			St.ModelKey = TEXT("albasti");
			St.Gait = { 2.6f, 0.3f, TEXT(""), true };

			FAbilityData Fire = ArcherFire(P::VenomDart); // Venom Darts
			Fire.Damage = 24.f;

			FAbilityData Alt = Ab(K::Projectile, 8.f); // Venom Spit
			Alt.Speed = 16.f; Alt.Range = 24.f; Alt.Radius = 0.15f; Alt.Projectile = P::VenomSpit; Alt.Gravity = 6.f;
			Alt.Status = S::NoHeal; Alt.StatusTime = 0.6f;
			Alt.Extra = { { AimLift, 0.12f }, { ZoneRadius, 3.f }, { ZoneLife, 4.f }, { DamagePerPulse, 6.f }, { NoHealRefresh, 0.6f } };

			FAbilityData Sk1 = Ab(K::Targeted, 12.f); // Serpent's Gaze
			Sk1.Range = 14.f; Sk1.Arc = 0.3f; Sk1.ArcBot = 0.5f;
			Sk1.Status = S::Root; Sk1.StatusTime = 1.5f; Sk1.Status2 = S::Reveal; Sk1.Status2Time = 3.f;

			FAbilityData Sk2 = Ab(K::Self, 14.f); // Shed Skin
			Sk2.Heal = 60.f; Sk2.Status = S::Haste; Sk2.StatusTime = 2.f; Sk2.StatusValue = 0.5f; Sk2.Status2 = S::Invuln; Sk2.Status2Time = 0.4f;

			FAbilityData Ult = Ab(K::Zone); // Queen of Serpents
			Ult.Radius = 6.f; Ult.Duration = 6.f; Ult.Status = S::Slow; Ult.StatusTime = 0.3f; Ult.StatusValue = 0.45f;
			Ult.Extra = { { HealPerPulse, 15.f }, { DamagePerPulse, 5.f }, { SlowRefresh, 0.3f } };

			FAbilityData Pas = Passive(); // Venom
			Pas.Status = S::NoHeal; Pas.StatusTime = 1.f;

			return Spec(St, Fire, Alt, Sk1, Sk2, Ult, Pas);
		}

		FHeroSpec Kam()
		{
			FHeroStats St = MakeStats(TEXT("kam"), TEXT("Kara Kam"), ESide::ErlikHorde, EKit::Healer, EPassive::SpiritDrum, TEXT("D9A441"), 2,
				{ TEXT("albasti"), TEXT("asena") }, { TEXT("mergen"), TEXT("sulmus") });
			St.TotalHealth = 260.f;
			St.ModelKey = TEXT("umay");
			St.Gait = { 2.6f, 0.55f, TEXT("light"), false };

			FAbilityData Alt = Ab(K::Radius, 9.f); // Drumbeat
			Alt.Radius = 6.f; Alt.Heal = 30.f; Alt.Status = S::Haste; Alt.StatusTime = 3.f; Alt.StatusValue = 0.25f;

			FAbilityData Sk1 = Ab(K::Targeted, 10.f); // Spirit Call
			Sk1.Range = 18.f; Sk1.Arc = 0.5f; Sk1.Heal = 80.f; Sk1.bLineOfSight = true;
			Sk1.Extra = { { Overhealth, 30.f }, { FallbackRange, 15.f }, { FallbackHpFraction, 0.98f }, { NeedOverhealthBelow, 30.f } };

			FAbilityData Sk2 = Ab(K::Cone, 12.f); // Trance
			Sk2.Range = 10.f; Sk2.Arc = 1.0471976f; Sk2.bLineOfSight = true;
			Sk2.Status = S::Blind; Sk2.StatusTime = 1.5f; Sk2.Status2 = S::Slow; Sk2.Status2Time = 1.5f; Sk2.Status2Value = 0.3f;

			FAbilityData Ult = Ab(K::Radius); // Spirit Shield
			Ult.Radius = 10.f; Ult.Status = S::Invuln; Ult.StatusTime = 2.5f;
			Ult.Extra = { { HealFraction, 0.5f } };

			FAbilityData Pas = Passive(); // Spirit Drum
			Pas.Heal = 10.f; Pas.Radius = HeroCatalog::AuraRadius;
			Pas.Extra = { { SelfFactor, 0.5f } };

			return Spec(St, HealerFire(P::SpiritBolt), Alt, Sk1, Sk2, Ult, Pas);
		}

		TArray<FHeroSpec> BuildAll()
		{
			TArray<FHeroSpec> List;
			List.Add(Alp()); List.Add(Asena()); List.Add(Mergen()); List.Add(Umay());
			List.Add(Tepegoz()); List.Add(Albasti()); List.Add(Sulmus()); List.Add(Erlik());
			List.Add(Bozkurt()); List.Add(Ulgen()); List.Add(Sahmaran()); List.Add(Kam());
			return List;
		}
	}

	const TArray<FHeroSpec>& HeroCatalog::All()
	{
		static const TArray<FHeroSpec> Heroes = BuildAll();
		return Heroes;
	}

	const FHeroSpec* HeroCatalog::Get(const FString& Key)
	{
		for (const FHeroSpec& H : All())
		{
			if (H.Stats.Key == Key) return &H;
		}
		return nullptr;
	}

	int32 HeroCatalog::IndexOf(const FString& Key)
	{
		const TArray<FHeroSpec>& Heroes = All();
		for (int32 I = 0; I < Heroes.Num(); ++I)
		{
			if (Heroes[I].Stats.Key == Key) return I;
		}
		return -1;
	}

	ERole HeroCatalog::RoleOf(EKit Kit)
	{
		return Kit == EKit::Tank ? ERole::Tank : (Kit == EKit::Healer ? ERole::Support : ERole::Damage);
	}
}
