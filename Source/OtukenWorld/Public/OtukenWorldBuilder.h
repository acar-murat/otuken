// Builds one of the five maps at runtime (docs/SPEC.md 6, 3.12): chunked terrain with collision from FHeightField,
// walls and cover from the layout grid, bushes, kits, camps, objectives, landmarks, lighting, sky and fog.
// One per level. The server picks the map (BuildMap); the key and the crater events replicate, nothing else:
// every machine builds the same world from the same data. Units: Unreal cm; rule metres via Otuken::MapSpace.
#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "Templates/Function.h"
#include "HeightField.h"
#include "MapLayout.h"
#include "OtukenWorldBuilder.generated.h"

class UProceduralMeshComponent;
class UInstancedStaticMeshComponent;
class UStaticMesh;
class UMaterialInterface;
class UMaterialInstanceDynamic;
class UDirectionalLightComponent;
class USkyAtmosphereComponent;
class USkyLightComponent;
class UExponentialHeightFogComponent;
class UPostProcessComponent;
class UPointLightComponent;

/** One crater as it travels over the network: rule metres (x, z) and the bowl radius at the surface. */
USTRUCT(BlueprintType)
struct OTUKENWORLD_API FOtukenCraterNet
{
	GENERATED_BODY()

	UPROPERTY() float X = 0.f;
	UPROPERTY() float Z = 0.f;
	UPROPERTY() float RadiusFlat = 0.f;
};

/** A healing spot for gameplay to spawn pickups on. */
USTRUCT(BlueprintType)
struct OTUKENWORLD_API FOtukenKitSpot
{
	GENERATED_BODY()

	UPROPERTY(BlueprintReadOnly, Category = "Otuken|World") FVector Location = FVector::ZeroVector;
	UPROPERTY(BlueprintReadOnly, Category = "Otuken|World") bool bBig = false;
};

/**
 * Per-map light and air (spec 6.6.5, decided: a strong mood per map). Colours linear. Sun angles are Godot-style
 * rotations (x pitch, y yaw) in rule space; the builder converts them. Fog is capped so units stay readable.
 */
struct FOtukenMapMood
{
	const TCHAR* Name = TEXT("");
	FLinearColor Sun = FLinearColor(1.f, 0.92f, 0.8f);
	float SunPitchDeg = -48.f;    // elevation below the horizon line: -48 = 48 degrees up
	float SunYawDeg = -35.f;
	float SunLux = 11.5f;
	float SunSourceAngle = 0.53f; // softer shadows when larger (overcast)
	float SkyLight = 1.0f;
	FLinearColor SkyTint = FLinearColor::White;  // sky light colour multiplier
	float Rayleigh = 1.0f;        // sky blueness
	float Mie = 1.0f;             // haze around the sun
	FLinearColor Fog = FLinearColor(0.72f, 0.7f, 0.62f);
	float FogDensity = 0.012f;
	float FogFalloff = 0.12f;
	float FogMaxOpacity = 0.6f;   // readability cap
	float FogStartCm = 1500.f;    // no fog in close combat
	bool bVolumetricFog = false;  // desktop only
	float VolumetricExtinction = 0.4f;
	float Saturation = 1.0f;
	float WhiteTemp = 6500.f;
	float ExposureBias = 0.f;
	float Bloom = 0.675f;
	float Vignette = 0.4f;
	/** Mobile keeps the colours and sun but drops these to cheap values. */
	FOtukenMapMood ForMobile() const
	{
		FOtukenMapMood M = *this;
		M.bVolumetricFog = false;
		M.FogDensity = FMath::Min(FogDensity, 0.02f);
		M.Bloom = FMath::Min(Bloom, 0.4f);
		M.Vignette = 0.f;
		return M;
	}
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE(FOtukenGroundChanged);
DECLARE_DYNAMIC_MULTICAST_DELEGATE(FOtukenWorldBuilt);

UCLASS()
class OTUKENWORLD_API AOtukenWorldBuilder : public AActor
{
	GENERATED_BODY()

public:
	AOtukenWorldBuilder();

	/** The builder in this world, or null. */
	static AOtukenWorldBuilder* Get(const UObject* WorldContext);

	/** Server: build this map (otuken, orhun, ergenekon, olum, herkes). Replicates the key; clients follow. */
	UFUNCTION(BlueprintCallable, BlueprintAuthorityOnly, Category = "Otuken|World")
	void BuildMap(FName Key);

	/** Server: blast a crater at an Unreal location, RadiusFlat metres across at the surface (spec 3.12). */
	UFUNCTION(BlueprintCallable, BlueprintAuthorityOnly, Category = "Otuken|World")
	void BlastCrater(FVector Location, float RadiusFlatMetres);

	/** Server: smooth every crater away (between matches). */
	UFUNCTION(BlueprintCallable, BlueprintAuthorityOnly, Category = "Otuken|World")
	void ResetCraters();

	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	FName GetMapKey() const { return MapKey; }

	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	bool IsBuilt() const { return Field.IsValid(); }

	/** Ground height (cm) under an Unreal location, craters included. */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	float GroundHeightAt(const FVector& Location) const;

	/** True when the target stands in a bush and the viewer is an enemy more than 4 m away (allies always see). */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	bool IsConcealedFrom(const FVector& Viewer, int32 ViewerTeam, const FVector& Target, int32 TargetTeam) const;

	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	bool IsInBush(const FVector& Location) const;

	/** Spawn slot (0-4) of a team camp, on the ground. */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	FVector GetSpawnPoint(int32 Team, int32 Slot) const;

	/** Control point centre on the ground; radius 3.4 m. */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	FVector GetControlPoint() const;

	/** CTF flag home of a team (orhun), or the camp when the map has none. */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	FVector GetFlagHome(int32 Team) const;

	/** Escort road polyline on the ground (ergenekon), empty elsewhere. */
	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	TArray<FVector> GetEscortPath() const;

	UFUNCTION(BlueprintPure, Category = "Otuken|World")
	TArray<FOtukenKitSpot> GetKitSpots() const;

	/** Kut Tree light colour: -1 neutral gold, else the owning team's colour (spec 6.4.5). Call on every machine. */
	UFUNCTION(BlueprintCallable, Category = "Otuken|World")
	void SetControlOwner(int32 Team);

	/** C++ access to the rule-space data (null / empty before BuildMap). */
	const Otuken::FHeightField* GetHeightField() const { return Field.Get(); }
	const Otuken::FMapLayout& GetLayout() const { return Layout; }
	const Otuken::FMapDef* GetMapDef() const { return MapDef; }

	/** Fires after craters changed the ground (bots, cart, decals). The nav mesh refresh follows 0.6 s after the last dig. */
	UPROPERTY(BlueprintAssignable, Category = "Otuken|World")
	FOtukenGroundChanged OnGroundChanged;

	UPROPERTY(BlueprintAssignable, Category = "Otuken|World")
	FOtukenWorldBuilt OnWorldBuilt;

	/** Map built at BeginPlay on the server when nothing else calls BuildMap. -OtukenMap=<key> overrides it. */
	UPROPERTY(EditAnywhere, Category = "Otuken|World")
	FName DefaultMapKey = TEXT("otuken");

	/** Imported models (UOtukenModelLibrary); placeholders where it has none. */
	UPROPERTY(EditAnywhere, Category = "Otuken|World", meta = (MustImplement = "/Script/OtukenWorld.OtukenModelLookup"))
	TObjectPtr<UObject> ModelLibrary;

	/** Ground material: reads vertex colour (grass, dry, soil, rock tints). Replace with the layered ground material. */
	UPROPERTY(EditAnywhere, Category = "Otuken|World")
	TObjectPtr<UMaterialInterface> GroundMaterial;

	/** Material with a vector parameter "Color", used to tint placeholder props. */
	UPROPERTY(EditAnywhere, Category = "Otuken|World")
	TObjectPtr<UMaterialInterface> PropMaterial;

	/** Terrain chunk size in grid cells (0.5 m each). */
	static constexpr int32 ChunkCells = 32;
	static constexpr float NavRebuildDelay = 0.6f;

	static FOtukenMapMood MoodFor(const FString& MapKey);

	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

protected:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;

private:
	UFUNCTION() void OnRep_MapKey();
	UFUNCTION() void OnRep_Craters();

	void BuildLocal(FName Key);
	void ClearBuilt();
	void BuildTerrain();
	void BuildTerrainChunk(int32 Cx, int32 Cz);
	void BuildBackdrop();
	void BuildWalls();
	void BuildObstacles();
	void BuildScatter();
	void BuildObjectives();
	void BuildLandmarks();
	void ApplyLighting();
	void ApplyCraterLocal(const FOtukenCraterNet& C);
	void MarkChunksDirty(const Otuken::FCellSpan& Span);
	void RefreshNavigation();
	bool IsMobile() const;

	/** Placeholder or imported mesh instanced per kind. Scale is relative to a 1 m engine shape. */
	UInstancedStaticMeshComponent* Instances(FName Key, UStaticMesh* Shape, const FLinearColor& Tint, bool bCollide, bool bShadows = true);
	void AddBox(FName Key, const FLinearColor& Tint, const FVector& Centre, const FVector& SizeCm, float YawDeg, bool bCollide);
	void AddCylinder(FName Key, const FLinearColor& Tint, const FVector& Centre, float RadiusCm, float HeightCm, bool bCollide);
	void AddProp(FName Key, const FVector& Ground, float YawDeg, TFunctionRef<void()> Placeholder);
	UPointLightComponent* AddPointLight(const FVector& Location, const FLinearColor& Colour, float Intensity, float RadiusCm);
	FVector RuleToUE(float X, float Z, float YAboveGround = 0.f) const;
	FVector RuleToUEBase(float X, float Z, float YAboveGround = 0.f) const;
	UStaticMesh* LookupProp(FName Key) const;

	UPROPERTY(ReplicatedUsing = OnRep_MapKey)
	FName MapKey;

	UPROPERTY(ReplicatedUsing = OnRep_Craters)
	TArray<FOtukenCraterNet> Craters;

	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<USceneComponent> Root;
	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<UDirectionalLightComponent> Sun;
	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<USkyAtmosphereComponent> SkyAtmosphere;
	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<USkyLightComponent> SkyLight;
	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<UExponentialHeightFogComponent> Fog;
	UPROPERTY(VisibleAnywhere, Category = "Otuken|World")
	TObjectPtr<UPostProcessComponent> PostProcess;

	UPROPERTY(Transient) TArray<TObjectPtr<UProceduralMeshComponent>> Chunks;
	UPROPERTY(Transient) TObjectPtr<UProceduralMeshComponent> Backdrop;
	/** A map-wide navigation invoker at the field centre, so the runtime nav mesh covers the whole field. */
	UPROPERTY(VisibleAnywhere) TObjectPtr<class UNavigationInvokerComponent> FieldNav;
	UPROPERTY(Transient) TMap<FName, TObjectPtr<UInstancedStaticMeshComponent>> InstanceSets;
	UPROPERTY(Transient) TArray<TObjectPtr<UPointLightComponent>> PointLights;
	UPROPERTY(Transient) TObjectPtr<UPointLightComponent> KutTreeLight;

	UPROPERTY() TObjectPtr<UStaticMesh> CubeMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> CylinderMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> SphereMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> ConeMesh;

	TUniquePtr<Otuken::FHeightField> Field;
	Otuken::FMapLayout Layout;
	const Otuken::FMapDef* MapDef = nullptr;
	int32 ChunksX = 0;
	int32 ChunksZ = 0;
	int32 AppliedCraters = 0;
	TSet<int32> DirtyNavChunks;
	FTimerHandle NavTimer;
};
