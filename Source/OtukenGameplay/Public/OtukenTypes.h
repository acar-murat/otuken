// Replicated structs and the native event hub. Positions in events are sim space (metres, Unreal axes).
#pragma once

#include "CoreMinimal.h"
#include "OtukenCore.h"
#include "OtukenTypes.generated.h"

/** One player command, sent by the owning client every frame (held buttons, so a lost packet loses nothing). */
USTRUCT()
struct FOtukenCommand
{
	GENERATED_BODY()
	UPROPERTY() float MoveX = 0.f;
	UPROPERTY() float MoveY = 0.f;
	UPROPERTY() float Yaw = 0.f;   // rad
	UPROPERTY() float Pitch = 0.f; // rad
	UPROPERTY() uint8 Buttons = 0; // Otuken::ECommandButtons
};

/** The rules state of one unit for HUD, feel and client prediction. */
USTRUCT(BlueprintType)
struct FOtukenUnitRep
{
	GENERATED_BODY()
	UPROPERTY(BlueprintReadOnly) int32 Index = -1;
	UPROPERTY(BlueprintReadOnly) int32 Team = 0;
	UPROPERTY(BlueprintReadOnly) bool bAlive = true;
	UPROPERTY(BlueprintReadOnly) float Health = 0.f;
	UPROPERTY(BlueprintReadOnly) float MaxHealth = 0.f;
	UPROPERTY(BlueprintReadOnly) float Armour = 0.f;
	UPROPERTY(BlueprintReadOnly) float MaxArmour = 0.f;
	UPROPERTY(BlueprintReadOnly) float Shield = 0.f;
	UPROPERTY(BlueprintReadOnly) float MaxShield = 0.f;
	UPROPERTY(BlueprintReadOnly) float Overhealth = 0.f;
	UPROPERTY(BlueprintReadOnly) float Ult = 0.f;
	/** Fire, Alt, Skill1, Skill2 seconds left. */
	UPROPERTY() float Cooldowns[4] = { 0.f, 0.f, 0.f, 0.f };
	UPROPERTY(BlueprintReadOnly) int32 Ammo = 0;
	UPROPERTY(BlueprintReadOnly) int32 MaxAmmo = 0;
	UPROPERTY(BlueprintReadOnly) float ReloadLeft = 0.f;
	/** Bit per Otuken::EStatus. */
	UPROPERTY(BlueprintReadOnly) int32 StatusBits = 0;
	UPROPERTY(BlueprintReadOnly) float MoveSpeed = 3.f; // m/s
	UPROPERTY(BlueprintReadOnly) bool bCanMove = true;
	UPROPERTY(BlueprintReadOnly) bool bAstray = false;
	UPROPERTY(BlueprintReadOnly) bool bCarried = false;
	UPROPERTY() FVector_NetQuantize10 Extra = FVector::ZeroVector; // cm/s
	UPROPERTY(BlueprintReadOnly) int32 Kills = 0;
	UPROPERTY(BlueprintReadOnly) int32 Deaths = 0;
	UPROPERTY(BlueprintReadOnly) int32 Assists = 0;
	UPROPERTY(BlueprintReadOnly) float RespawnLeft = 0.f;

	bool Has(Otuken::EStatus S) const { return (StatusBits & (1 << static_cast<int32>(S))) != 0; }
};

/** A dash in progress, so the owning client predicts it with the same velocity override. */
USTRUCT()
struct FOtukenDashRep
{
	GENERATED_BODY()
	UPROPERTY() bool bOn = false;
	UPROPERTY() bool bSteer = false;
	UPROPERTY() FVector_NetQuantizeNormal Dir = FVector::ForwardVector;
	UPROPERTY() float Speed = 0.f; // cm/s
};

/** Mode state for the HUD (SPEC 7). */
USTRUCT(BlueprintType)
struct FOtukenModeRep
{
	GENERATED_BODY()
	UPROPERTY(BlueprintReadOnly) uint8 Kind = 3;
	UPROPERTY(BlueprintReadOnly) float TimeLeft = 0.f;
	UPROPERTY(BlueprintReadOnly) float Score0 = 0.f;
	UPROPERTY(BlueprintReadOnly) float Score1 = 0.f;
	/** -2 running, -1 draw, else team. */
	UPROPERTY(BlueprintReadOnly) int32 Winner = -2;
	UPROPERTY(BlueprintReadOnly) float Progress = 0.f;   // control
	UPROPERTY(BlueprintReadOnly) int32 PointOwner = -1;  // control
	UPROPERTY(BlueprintReadOnly) bool bContested = false;
	UPROPERTY(BlueprintReadOnly) int32 Round = 1;        // ctf
	UPROPERTY(BlueprintReadOnly) uint8 FlagState0 = 0;
	UPROPERTY(BlueprintReadOnly) uint8 FlagState1 = 0;
	UPROPERTY(BlueprintReadOnly) FVector_NetQuantize10 FlagPos0 = FVector::ZeroVector; // cm
	UPROPERTY(BlueprintReadOnly) FVector_NetQuantize10 FlagPos1 = FVector::ZeroVector;
	UPROPERTY(BlueprintReadOnly) FVector_NetQuantize10 CartPos = FVector::ZeroVector;  // escort, cm
	UPROPERTY(BlueprintReadOnly) bool bOvertime = false;
	UPROPERTY(BlueprintReadOnly) bool bSuddenDeath = false;
	UPROPERTY(BlueprintReadOnly) int32 KitReadyMask = 0;
};

USTRUCT()
struct FOtukenHitRep
{
	GENERATED_BODY()
	UPROPERTY() int8 Source = -1;
	UPROPERTY() int8 Target = -1;
	UPROPERTY() uint8 Kind = 0;
	UPROPERTY() uint8 Flags = 0; // 1 melee, 2 ult, 4 killed
	UPROPERTY() float Amount = 0.f;
	UPROPERTY() float Hitstop = 0.f;
	UPROPERTY() FVector_NetQuantize10 At = FVector::ZeroVector; // metres, sim space
};

/** A projectile spawn, for cosmetic flight on every client. */
USTRUCT(BlueprintType)
struct FOtukenShotRep
{
	GENERATED_BODY()
	UPROPERTY() int8 Owner = -1;
	UPROPERTY() uint8 Kind = 0;
	UPROPERTY() FVector_NetQuantize10 Origin = FVector::ZeroVector;   // cm
	UPROPERTY() FVector_NetQuantize10 Velocity = FVector::ZeroVector; // cm/s
	UPROPERTY() float Gravity = 0.f; // cm/s^2
	UPROPERTY() float Range = 0.f;   // cm
	UPROPERTY() float Radius = 0.f;  // cm
	/** Sim projectile id, so the impact event can end the matching cosmetic flight. */
	UPROPERTY() int32 Id = 0;
	UPROPERTY() uint8 Slot = 0; // EAbilitySlot
};

/** What a cosmetic event is about (FOtukenFxRep::Type). */
namespace OtukenFx
{
	enum EType : uint8
	{
		Ability = 0, // Unit cast Sub (EAbilitySlot); Pos its feet, Dir its aim
		Zone,        // Unit placed a zone: Sub EZoneKind, Pos, Radius, Life
		Kill,        // Unit (victim) killed by Other (-1: no killer); Pos the victim's feet
		Impact,      // projectile Id of Unit, kind Sub, ended at Pos; Other the unit hit (-1: world or range)
		Dig,         // crater at Pos, Radius (flat radius)
		Revive,      // Unit came back where it fell
		Respawn,     // Unit came back at its camp
		KitTaken,    // Unit took health kit Other at Pos
		Summon,      // Unit summoned Sub (ESummonKind) at Pos, Life
	};
}

/** One cosmetic event (sound, effect) for every machine. Positions in centimetres, world space. */
USTRUCT(BlueprintType)
struct FOtukenFxRep
{
	GENERATED_BODY()
	UPROPERTY() uint8 Type = 0;
	UPROPERTY() uint8 Sub = 0;
	UPROPERTY() int8 Unit = -1;
	UPROPERTY() int8 Other = -1;
	UPROPERTY() FVector_NetQuantize10 Pos = FVector::ZeroVector;
	UPROPERTY() FVector_NetQuantizeNormal Dir = FVector::ForwardVector;
	UPROPERTY() float Radius = 0.f; // metres
	UPROPERTY() float Life = 0.f;   // seconds
	UPROPERTY() int32 Id = 0;
};

/** Native hub for cosmetic consumers (audio, vfx, UI). Fired on every machine from replicated events. */
struct OTUKENGAMEPLAY_API FOtukenEvents
{
	DECLARE_MULTICAST_DELEGATE_OneParam(FOnHit, const Otuken::FHitEvent&);
	DECLARE_MULTICAST_DELEGATE_OneParam(FOnShot, const FOtukenShotRep&);
	DECLARE_MULTICAST_DELEGATE_OneParam(FOnFx, const FOtukenFxRep&);
	/** The local player's own primary fire on the press frame (predicted, SPEC 4.6.2): hero key, melee. */
	DECLARE_MULTICAST_DELEGATE_TwoParams(FOnLocalFire, FName, bool);
	/** The single hit event (Core FHitEvent). */
	static FOnHit& OnHit();
	static FOnShot& OnShot();
	static FOnFx& OnFx();
	static FOnLocalFire& OnLocalFire();
};
