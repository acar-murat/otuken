#include "OtukenWorldBuilder.h"

#include "AI/NavigationSystemBase.h"
#include "NavigationInvokerComponent.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Components/InstancedStaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Components/PostProcessComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Components/SkyLightComponent.h"
#include "Engine/CollisionProfile.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "MapSpace.h"
#include "MatchRules.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "Net/UnrealNetwork.h"
#include "OtukenModelLookup.h"
#include "OtukenWorld.h"
#include "ProceduralMeshComponent.h"
#include "TimerManager.h"
#include "UObject/ConstructorHelpers.h"

using namespace Otuken;

namespace OtukenWorldColours
{
	const FLinearColor Team0(0.25f, 0.85f, 0.80f);
	const FLinearColor Team1(1.0f, 0.36f, 0.28f);
	const FLinearColor Gold(0.91f, 0.71f, 0.29f);
	const FLinearColor Stone(0.42f, 0.40f, 0.36f);
	const FLinearColor DarkStone(0.30f, 0.29f, 0.27f);
	const FLinearColor Wood(0.36f, 0.24f, 0.14f);
	const FLinearColor Adobe(0.62f, 0.50f, 0.36f);
	const FLinearColor Felt(0.86f, 0.82f, 0.72f);
	const FLinearColor Larch(0.16f, 0.28f, 0.12f);
	const FLinearColor Birch(0.40f, 0.55f, 0.20f);
	const FLinearColor BirchBark(0.85f, 0.84f, 0.78f);
	const FLinearColor Bark(0.28f, 0.20f, 0.13f);
	const FLinearColor Bush(0.26f, 0.32f, 0.12f);
	const FLinearColor Horse(0.36f, 0.22f, 0.12f);
	const FLinearColor Cow(0.30f, 0.26f, 0.22f);
	const FLinearColor Kit(0.70f, 0.20f, 0.14f);
	const FLinearColor Iron(0.22f, 0.22f, 0.24f);
	const FLinearColor Fire(1.0f, 0.5f, 0.15f);
	const FLinearColor Water(0.3f, 0.5f, 0.62f);

	FLinearColor TeamColour(int32 Team) { return Team == 0 ? Team0 : Team1; }
}

using namespace OtukenWorldColours;

AOtukenWorldBuilder::AOtukenWorldBuilder()
{
	PrimaryActorTick.bCanEverTick = false;
	bReplicates = true;
	bAlwaysRelevant = true;
	SetNetUpdateFrequency(2.f);

	Root = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	RootComponent = Root;

	// The field is 112 x 72 m (half-diagonal ~66.6 m): one invoker of 75 m keeps every tile of it generated (SPEC 5.5.2).
	FieldNav = CreateDefaultSubobject<UNavigationInvokerComponent>(TEXT("FieldNav"));
	FieldNav->SetGenerationRadii(7500.f, 8000.f);

	Sun = CreateDefaultSubobject<UDirectionalLightComponent>(TEXT("Sun"));
	Sun->SetupAttachment(Root);
	Sun->SetMobility(EComponentMobility::Movable);
	Sun->bAtmosphereSunLight = true;
	Sun->DynamicShadowDistanceMovableLight = 12000.f;
	Sun->DynamicShadowCascades = 4;

	SkyAtmosphere = CreateDefaultSubobject<USkyAtmosphereComponent>(TEXT("SkyAtmosphere"));
	SkyAtmosphere->SetupAttachment(Root);

	SkyLight = CreateDefaultSubobject<USkyLightComponent>(TEXT("SkyLight"));
	SkyLight->SetupAttachment(Root);
	SkyLight->SetMobility(EComponentMobility::Movable);
	SkyLight->bRealTimeCapture = true;
	SkyLight->bLowerHemisphereIsBlack = false;

	Fog = CreateDefaultSubobject<UExponentialHeightFogComponent>(TEXT("Fog"));
	Fog->SetupAttachment(Root);

	PostProcess = CreateDefaultSubobject<UPostProcessComponent>(TEXT("PostProcess"));
	PostProcess->SetupAttachment(Root);
	PostProcess->bUnbound = true;

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cylinder(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sphere(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cone(TEXT("/Engine/BasicShapes/Cone.Cone"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> ShapeMat(TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> VertexMat(TEXT("/Engine/EngineDebugMaterials/VertexColorMaterial.VertexColorMaterial"));
	CubeMesh = Cube.Object;
	CylinderMesh = Cylinder.Object;
	SphereMesh = Sphere.Object;
	ConeMesh = Cone.Object;
	PropMaterial = ShapeMat.Object;
	GroundMaterial = VertexMat.Object;
}

AOtukenWorldBuilder* AOtukenWorldBuilder::Get(const UObject* WorldContext)
{
	UWorld* World = WorldContext ? WorldContext->GetWorld() : nullptr;
	if (!World)
	{
		return nullptr;
	}
	for (TActorIterator<AOtukenWorldBuilder> It(World); It; ++It)
	{
		return *It;
	}
	return nullptr;
}

void AOtukenWorldBuilder::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AOtukenWorldBuilder, MapKey);
	DOREPLIFETIME(AOtukenWorldBuilder, Craters);
}

void AOtukenWorldBuilder::BeginPlay()
{
	Super::BeginPlay();
	SetActorTransform(FTransform::Identity); // terrain vertices are absolute world positions
	if (HasAuthority() && MapKey.IsNone())
	{
		FString FromCommandLine;
		const FName Key = FParse::Value(FCommandLine::Get(), TEXT("OtukenMap="), FromCommandLine) ? FName(*FromCommandLine) : DefaultMapKey;
		BuildMap(Key);
	}
	else if (!MapKey.IsNone() && !IsBuilt())
	{
		OnRep_MapKey();
	}
}

void AOtukenWorldBuilder::EndPlay(const EEndPlayReason::Type Reason)
{
	if (UWorld* World = GetWorld())
	{
		World->GetTimerManager().ClearTimer(NavTimer);
	}
	if (FHeightField::Active == Field.Get()) FHeightField::Active = nullptr;
	Super::EndPlay(Reason);
}

void AOtukenWorldBuilder::BuildMap(FName Key)
{
	if (!HasAuthority())
	{
		return;
	}
	MapKey = FName(*MapCatalog::Get(Key.ToString()).Key); // unknown keys fall back to otuken
	Craters.Reset();
	BuildLocal(MapKey);
}

void AOtukenWorldBuilder::OnRep_MapKey()
{
	BuildLocal(MapKey);
	OnRep_Craters(); // craters that arrived with or before the key
}

void AOtukenWorldBuilder::BuildLocal(FName Key)
{
	ClearBuilt();
	if (!ModelLibrary)
	{
		// Written by tools/import_props.py; when it is not there every prop stays a placeholder.
		ModelLibrary = LoadObject<UObject>(nullptr, TEXT("/Game/Otuken/DA_OtukenModels.DA_OtukenModels"), nullptr, LOAD_NoWarn | LOAD_Quiet);
	}
	MapDef = &MapCatalog::Get(Key.ToString());
	Field = MakeUnique<FHeightField>(*MapDef);
	FHeightField::Active = Field.Get(); // movement guards (anti-sink, escape hop)
	Layout = FMapLayout::Parse(*MapDef);
	AppliedCraters = 0;

	// Spec 6.7.10 order: ground, scatter, obstacles and walls, landmarks, lighting, navigation.
	BuildTerrain();
	BuildBackdrop();
	BuildScatter();
	BuildWalls();
	BuildObstacles();
	BuildObjectives();
	BuildLandmarks();
	ApplyLighting();
	for (int32 I = 0; I < Chunks.Num(); ++I)
	{
		DirtyNavChunks.Add(I);
	}
	RefreshNavigation();
	UE_LOG(LogOtukenWorld, Log, TEXT("Built map %s: %d walls, %d obstacles, %d bushes, %d kits"), *MapDef->Key,
		Layout.Walls.Num(), Layout.Obstacles.Num(), Layout.Bushes.Num(), Layout.Kits.Num());
	OnWorldBuilt.Broadcast();
}

void AOtukenWorldBuilder::ClearBuilt()
{
	auto Kill = [](UActorComponent* C) { if (C) { C->DestroyComponent(); } };
	for (UProceduralMeshComponent* C : Chunks) { Kill(C); }
	for (auto& Pair : InstanceSets) { Kill(Pair.Value); }
	for (UPointLightComponent* L : PointLights) { Kill(L); }
	Kill(Backdrop);
	Chunks.Reset();
	InstanceSets.Reset();
	PointLights.Reset();
	Backdrop = nullptr;
	KutTreeLight = nullptr;
	DirtyNavChunks.Reset();
	if (FHeightField::Active == Field.Get()) FHeightField::Active = nullptr;
	Field.Reset();
	Layout = FMapLayout();
	MapDef = nullptr;
}

// ------------------------------------------------------------------------------------------------ space helpers

FVector AOtukenWorldBuilder::RuleToUE(float X, float Z, float YAboveGround) const
{
	const float G = Field ? Field->Height(X, Z) : 0.f;
	return MapSpace::ToUE(X, Z, G + YAboveGround);
}

FVector AOtukenWorldBuilder::RuleToUEBase(float X, float Z, float YAboveGround) const
{
	const float G = Field ? Field->BaseHeight(X, Z) : 0.f;
	return MapSpace::ToUE(X, Z, G + YAboveGround);
}

float AOtukenWorldBuilder::GroundHeightAt(const FVector& Location) const
{
	float X, Z;
	MapSpace::FromUE(Location, X, Z);
	return Field ? Field->Height(X, Z) * MapSpace::CmPerMetre : 0.f;
}

bool AOtukenWorldBuilder::IsInBush(const FVector& Location) const
{
	float X, Z;
	MapSpace::FromUE(Location, X, Z);
	return Concealment::InBush(Layout.Bushes, X, Z);
}

bool AOtukenWorldBuilder::IsConcealedFrom(const FVector& Viewer, int32 ViewerTeam, const FVector& Target, int32 TargetTeam) const
{
	float Vx, Vz, Tx, Tz;
	MapSpace::FromUE(Viewer, Vx, Vz);
	MapSpace::FromUE(Target, Tx, Tz);
	return Concealment::ConcealedFrom(Layout.Bushes, Vx, Vz, ViewerTeam, Tx, Tz, TargetTeam);
}

FVector AOtukenWorldBuilder::GetSpawnPoint(int32 Team, int32 Slot) const
{
	float X, Z;
	MatchRules::SpawnSlot(Team, Slot, X, Z);
	return RuleToUE(X, Z);
}

FVector AOtukenWorldBuilder::GetControlPoint() const
{
	return RuleToUE(0.f, 0.f);
}

FVector AOtukenWorldBuilder::GetFlagHome(int32 Team) const
{
	const int32 T = Team == 0 ? 0 : 1;
	if (MapDef && MapDef->Flags.IsValidIndex(T))
	{
		return RuleToUE(MapDef->Flags[T].X, MapDef->Flags[T].Y);
	}
	return RuleToUE(T == 0 ? -FHeightField::SpawnX : FHeightField::SpawnX, 0.f);
}

TArray<FVector> AOtukenWorldBuilder::GetEscortPath() const
{
	TArray<FVector> Out;
	if (MapDef)
	{
		for (const FVector2f& P : MapDef->Path)
		{
			Out.Add(RuleToUE(P.X, P.Y));
		}
	}
	return Out;
}

TArray<FOtukenKitSpot> AOtukenWorldBuilder::GetKitSpots() const
{
	TArray<FOtukenKitSpot> Out;
	for (const FMapKit& K : Layout.Kits)
	{
		FOtukenKitSpot S;
		S.Location = RuleToUE(K.X, K.Z);
		S.bBig = K.bBig;
		Out.Add(S);
	}
	return Out;
}

void AOtukenWorldBuilder::SetControlOwner(int32 Team)
{
	if (KutTreeLight)
	{
		KutTreeLight->SetLightColor(Team < 0 ? Gold : TeamColour(Team));
	}
}

bool AOtukenWorldBuilder::IsMobile() const
{
	const UWorld* World = GetWorld();
	return World && World->GetFeatureLevel() < ERHIFeatureLevel::SM5;
}

// ------------------------------------------------------------------------------------------------ terrain

namespace
{
	FLinearColor Mix(const FLinearColor& A, const FLinearColor& B, float T)
	{
		return A + (B - A) * T;
	}

	/** Placeholder ground colour until the layered ground material lands (spec 6.7.1 tints). */
	FLinearColor GroundColour(const FMapDef& Map, float X, float Z, float H, float Ny)
	{
		static const FMapNoise Macro(3, 0.07f, 2);
		static const FMapNoise Detail(9, 0.23f, 2);
		const FLinearColor Grass(0.20f, 0.27f, 0.09f);
		const FLinearColor Dry(0.44f, 0.38f, 0.17f);
		const FLinearColor Soil(0.21f, 0.15f, 0.10f);
		const FLinearColor Road(0.38f, 0.30f, 0.20f);
		const FLinearColor Rock(0.33f, 0.31f, 0.28f);

		const float M = Macro.Get(X, Z) * 0.5f + 0.5f + Detail.Get(X, Z) * 0.12f;
		FLinearColor C = Mix(Grass, Dry, FHeightField::Smoothstep(0.45f, 0.8f, M));

		float RoadDist;
		if (Map.Path.Num() > 1)
		{
			RoadDist = FHeightField::PathDistance(Map.Path, X, Z);
		}
		else
		{
			RoadDist = FMath::Abs(Z - 1.9f * FMath::Sin(X / 50.f * UE_PI)) + (FMath::Abs(X) > 50.f ? 10.f : 0.f);
		}
		C = Mix(C, Road, 1.f - FHeightField::Smoothstep(0.6f, 1.5f, RoadDist));

		// Sacred circle (control) and team camp rings, until decals replace them (spec 6.7.2).
		if (Map.bKutTree)
		{
			const float D = FMath::Sqrt(X * X + Z * Z);
			if (FMath::Abs(D - 3.2f) < 0.25f || FMath::Abs(D - 2.6f) < 0.12f)
			{
				C = Gold;
			}
		}
		for (int32 T = 0; T < 2; ++T)
		{
			const float Sx = T == 0 ? -FHeightField::SpawnX : FHeightField::SpawnX;
			const float D = FMath::Sqrt((X - Sx) * (X - Sx) + Z * Z);
			if (FMath::Abs(D - 3.6f) < 0.2f)
			{
				C = Mix(C, TeamColour(T), 0.8f);
			}
		}

		if (H < -0.2f)
		{
			C = Mix(C, Soil, FHeightField::Smoothstep(-0.2f, -0.5f, H)); // crater floors and dips show soil
		}
		C = Mix(C, Rock, FHeightField::Smoothstep(0.22f, 0.5f, 1.f - Ny));
		C.A = 1.f;
		return C;
	}
}

void AOtukenWorldBuilder::BuildTerrain()
{
	ChunksX = FMath::DivideAndRoundUp(FHeightField::W - 1, ChunkCells);
	ChunksZ = FMath::DivideAndRoundUp(FHeightField::H - 1, ChunkCells);
	Chunks.SetNum(ChunksX * ChunksZ);
	for (int32 Cz = 0; Cz < ChunksZ; ++Cz)
	{
		for (int32 Cx = 0; Cx < ChunksX; ++Cx)
		{
			UProceduralMeshComponent* P = NewObject<UProceduralMeshComponent>(this, MakeUniqueObjectName(this, UProceduralMeshComponent::StaticClass(), *FString::Printf(TEXT("Ground_%d_%d"), Cx, Cz)));
			P->bUseAsyncCooking = true;
			P->SetupAttachment(Root);
			P->SetCollisionProfileName(UCollisionProfile::BlockAll_ProfileName);
			P->SetCanEverAffectNavigation(true);
			P->RegisterComponent();
			Chunks[Cz * ChunksX + Cx] = P;
			BuildTerrainChunk(Cx, Cz);
		}
	}
}

void AOtukenWorldBuilder::BuildTerrainChunk(int32 Cx, int32 Cz)
{
	UProceduralMeshComponent* P = Chunks.IsValidIndex(Cz * ChunksX + Cx) ? Chunks[Cz * ChunksX + Cx].Get() : nullptr;
	if (!P || !Field || !MapDef)
	{
		return;
	}
	const int32 Ix0 = Cx * ChunkCells;
	const int32 Iz0 = Cz * ChunkCells;
	const int32 Ix1 = FMath::Min(Ix0 + ChunkCells, FHeightField::W - 1);
	const int32 Iz1 = FMath::Min(Iz0 + ChunkCells, FHeightField::H - 1);
	const int32 Nx = Ix1 - Ix0 + 1;
	const int32 Nz = Iz1 - Iz0 + 1;

	TArray<FVector> V;
	TArray<FVector> N;
	TArray<FVector2D> UV;
	TArray<FLinearColor> Col;
	TArray<int32> Tri;
	V.Reserve(Nx * Nz);
	N.Reserve(Nx * Nz);
	UV.Reserve(Nx * Nz);
	Col.Reserve(Nx * Nz);
	Tri.Reserve((Nx - 1) * (Nz - 1) * 6);

	const FHeightField& F = *Field;
	auto S = [&F](int32 Ix, int32 Iz)
	{
		return F.Sample(FMath::Clamp(Ix, 0, FHeightField::W - 1), FMath::Clamp(Iz, 0, FHeightField::H - 1));
	};
	for (int32 Iz = Iz0; Iz <= Iz1; ++Iz)
	{
		for (int32 Ix = Ix0; Ix <= Ix1; ++Ix)
		{
			const float X = FHeightField::GridX(Ix);
			const float Z = FHeightField::GridZ(Iz);
			const float H = S(Ix, Iz);
			const float DhDx = (S(Ix + 1, Iz) - S(Ix - 1, Iz)) / (2.f * FHeightField::Spacing);
			const float DhDz = (S(Ix, Iz + 1) - S(Ix, Iz - 1)) / (2.f * FHeightField::Spacing);
			const FVector RuleN = FVector(-DhDx, 1.f, -DhDz).GetSafeNormal(); // rule (x, y, z)
			V.Add(MapSpace::ToUE(X, Z, H));
			N.Add(FVector(RuleN.Z, RuleN.X, RuleN.Y)); // rule -> UE axes (X = z, Y = x, Z = y)
			UV.Add(FVector2D(X * 0.5f, Z * 0.5f));
			Col.Add(GroundColour(*MapDef, X, Z, H, static_cast<float>(RuleN.Y)));
		}
	}
	// Rule +x is UE +Y and rule +z is UE +X, so this winding faces up (+Z) in Unreal.
	for (int32 Z = 0; Z < Nz - 1; ++Z)
	{
		for (int32 X = 0; X < Nx - 1; ++X)
		{
			const int32 I00 = Z * Nx + X;
			const int32 I10 = I00 + 1;
			const int32 I01 = I00 + Nx;
			const int32 I11 = I01 + 1;
			Tri.Append({ I00, I01, I10, I10, I01, I11 });
		}
	}
	P->CreateMeshSection_LinearColor(0, V, Tri, N, UV, Col, TArray<FProcMeshTangent>(), true);
	if (GroundMaterial)
	{
		P->SetMaterial(0, GroundMaterial);
	}
}

void AOtukenWorldBuilder::BuildBackdrop()
{
	// Spec 6.3.5, cheap version: 512 m square, 8 m spacing, sinks under the field, Otuken massif to the north.
	static const FMapNoise Hills(11, 0.012f, 4);
	static const FMapNoise Ridge(5, 0.02f, 4, FMapNoise::EFractal::Ridged);
	const float Half = 256.f;
	const float Step = 8.f;
	const int32 Nv = static_cast<int32>(Half * 2.f / Step) + 1;

	TArray<FVector> V;
	TArray<FVector> N;
	TArray<FVector2D> UV;
	TArray<FLinearColor> Col;
	TArray<int32> Tri;
	TArray<float> Hs;
	Hs.SetNum(Nv * Nv);
	for (int32 Iz = 0; Iz < Nv; ++Iz)
	{
		for (int32 Ix = 0; Ix < Nv; ++Ix)
		{
			const float X = -Half + Ix * Step;
			const float Z = -Half + Iz * Step;
			const float E = FMath::Max(FMath::Abs(X) - MapCatalog::FieldHalfX, FMath::Abs(Z) - MapCatalog::FieldHalfZ);
			float H;
			if (E < 6.f)
			{
				H = -12.f;
			}
			else
			{
				const float Rise = FHeightField::Smoothstep(0.f, 40.f, E);
				H = 4.f + 6.f * Rise + Hills.Get(X, Z) * 9.f * (0.4f + Rise);
				const float Dx = X + 20.f, Dz = Z + 175.f;
				const float Mass = FMath::Exp(-(Dx * Dx + Dz * Dz) / (2.f * 62.f * 62.f));
				const float R = Ridge.Get(X, Z);
				H += 105.f * Mass + R * 38.f * Mass;
				H += FHeightField::Smoothstep(-110.f, -200.f, Z) * (30.f + 25.f * R);
				H *= FHeightField::Smoothstep(6.f, 16.f, E);
			}
			Hs[Iz * Nv + Ix] = H;
		}
	}
	for (int32 Iz = 0; Iz < Nv; ++Iz)
	{
		for (int32 Ix = 0; Ix < Nv; ++Ix)
		{
			const float X = -Half + Ix * Step;
			const float Z = -Half + Iz * Step;
			const float H = Hs[Iz * Nv + Ix];
			const float Hx = Hs[Iz * Nv + FMath::Clamp(Ix + 1, 0, Nv - 1)] - Hs[Iz * Nv + FMath::Clamp(Ix - 1, 0, Nv - 1)];
			const float Hz = Hs[FMath::Clamp(Iz + 1, 0, Nv - 1) * Nv + Ix] - Hs[FMath::Clamp(Iz - 1, 0, Nv - 1) * Nv + Ix];
			const FVector RuleN = FVector(-Hx, 2.f * Step, -Hz).GetSafeNormal();
			V.Add(MapSpace::ToUE(X, Z, H));
			N.Add(FVector(RuleN.Z, RuleN.X, RuleN.Y));
			UV.Add(FVector2D(X * 0.12f, Z * 0.12f));
			FLinearColor C = Mix(FLinearColor(0.24f, 0.29f, 0.13f), FLinearColor(0.36f, 0.34f, 0.30f), FHeightField::Smoothstep(0.15f, 0.45f, 1.f - static_cast<float>(RuleN.Y)));
			C = Mix(C, FLinearColor(0.92f, 0.93f, 0.96f), FHeightField::Smoothstep(62.f, 71.f, H));
			C.A = 1.f;
			Col.Add(C);
		}
	}
	for (int32 Z = 0; Z < Nv - 1; ++Z)
	{
		for (int32 X = 0; X < Nv - 1; ++X)
		{
			const int32 I00 = Z * Nv + X;
			Tri.Append({ I00, I00 + Nv, I00 + 1, I00 + 1, I00 + Nv, I00 + Nv + 1 });
		}
	}
	Backdrop = NewObject<UProceduralMeshComponent>(this, MakeUniqueObjectName(this, UProceduralMeshComponent::StaticClass(), TEXT("Backdrop")));
	Backdrop->SetupAttachment(Root);
	Backdrop->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Backdrop->SetCastShadow(false);
	Backdrop->SetCanEverAffectNavigation(false);
	Backdrop->RegisterComponent();
	Backdrop->CreateMeshSection_LinearColor(0, V, Tri, N, UV, Col, TArray<FProcMeshTangent>(), false);
	if (GroundMaterial)
	{
		Backdrop->SetMaterial(0, GroundMaterial);
	}
}

// ------------------------------------------------------------------------------------------------ props

UStaticMesh* AOtukenWorldBuilder::LookupProp(FName Key) const
{
	const IOtukenModelLookup* Lookup = Cast<IOtukenModelLookup>(ModelLibrary.Get());
	return Lookup ? Lookup->FindPropMesh(Key) : nullptr;
}

UInstancedStaticMeshComponent* AOtukenWorldBuilder::Instances(FName Key, UStaticMesh* Shape, const FLinearColor& Tint, bool bCollide, bool bShadows)
{
	if (TObjectPtr<UInstancedStaticMeshComponent>* Found = InstanceSets.Find(Key))
	{
		return Found->Get();
	}
	UInstancedStaticMeshComponent* I = NewObject<UInstancedStaticMeshComponent>(this, MakeUniqueObjectName(this, UInstancedStaticMeshComponent::StaticClass(), Key));
	I->SetupAttachment(Root);
	I->SetStaticMesh(Shape);
	I->SetMobility(EComponentMobility::Static);
	I->SetCollisionProfileName(bCollide ? UCollisionProfile::BlockAll_ProfileName : UCollisionProfile::NoCollision_ProfileName);
	I->SetCanEverAffectNavigation(bCollide);
	I->SetCastShadow(bShadows);
	I->RegisterComponent();
	if (PropMaterial && Shape && (Shape == CubeMesh || Shape == CylinderMesh || Shape == SphereMesh || Shape == ConeMesh))
	{
		UMaterialInstanceDynamic* M = UMaterialInstanceDynamic::Create(PropMaterial, this);
		M->SetVectorParameterValue(TEXT("Color"), Tint);
		I->SetMaterial(0, M);
	}
	InstanceSets.Add(Key, I);
	return I;
}

void AOtukenWorldBuilder::AddBox(FName Key, const FLinearColor& Tint, const FVector& Centre, const FVector& SizeCm, float YawDeg, bool bCollide)
{
	// Engine cube: 100 cm, pivot at its centre.
	Instances(Key, CubeMesh, Tint, bCollide)->AddInstance(FTransform(FRotator(0.f, YawDeg, 0.f), Centre, SizeCm / 100.f), true);
}

void AOtukenWorldBuilder::AddCylinder(FName Key, const FLinearColor& Tint, const FVector& Centre, float RadiusCm, float HeightCm, bool bCollide)
{
	// Engine cylinder: 100 cm across and tall, pivot at its centre.
	Instances(Key, CylinderMesh, Tint, bCollide)->AddInstance(FTransform(FRotator::ZeroRotator, Centre, FVector(RadiusCm / 50.f, RadiusCm / 50.f, HeightCm / 100.f)), true);
}

void AOtukenWorldBuilder::AddProp(FName Key, const FVector& Ground, float YawDeg, TFunctionRef<void()> Placeholder)
{
	if (UStaticMesh* Mesh = LookupProp(Key))
	{
		const FName SetKey(*FString::Printf(TEXT("Model_%s"), *Key.ToString()));
		const bool bCollide = Key != TEXT("Bush") && Key != TEXT("Horse") && Key != TEXT("Cow") && Key != TEXT("KitSmall") && Key != TEXT("KitBig");
		Instances(SetKey, Mesh, FLinearColor::White, bCollide)->AddInstance(FTransform(FRotator(0.f, YawDeg, 0.f), Ground), true);
		return;
	}
	Placeholder();
}

UPointLightComponent* AOtukenWorldBuilder::AddPointLight(const FVector& Location, const FLinearColor& Colour, float Intensity, float RadiusCm)
{
	UPointLightComponent* L = NewObject<UPointLightComponent>(this);
	L->SetupAttachment(Root);
	L->SetMobility(EComponentMobility::Movable);
	L->SetWorldLocation(Location);
	L->SetIntensityUnits(ELightUnits::Candelas);
	L->SetIntensity(Intensity);
	L->SetLightColor(Colour);
	L->SetAttenuationRadius(RadiusCm);
	L->SetCastShadows(false);
	L->MaxDrawDistance = 4800.f;  // spec 6.7.9: fade from 40 m over 8 m
	L->MaxDistanceFadeRange = 800.f;
	L->RegisterComponent();
	PointLights.Add(L);
	return L;
}

void AOtukenWorldBuilder::BuildWalls()
{
	for (const FMapWall& W : Layout.Walls)
	{
		const float Yaw = MapSpace::YawFromRuleDir(W.DirDeg);
		if (W.IsStone())
		{
			// Spec 6.4.4: sits at the lowest untouched ground of its two ends and middle, 1 m sunk.
			const float Rad = FMath::DegreesToRadians(W.DirDeg);
			const float Hx = FMath::Cos(Rad) * W.Length * 0.5f;
			const float Hz = FMath::Sin(Rad) * W.Length * 0.5f;
			const float Foot = FMath::Min3(Field->BaseHeight(W.X - Hx, W.Z - Hz), Field->BaseHeight(W.X, W.Z), Field->BaseHeight(W.X + Hx, W.Z + Hz));
			const float BoxH = W.Height + 1.f;
			const FVector Centre = MapSpace::ToUE(W.X, W.Z, Foot + BoxH * 0.5f - 1.f);
			const bool bTall = W.Kind == EWallKind::Tall;
			const FName Key = bTall ? FName(TEXT("WallTall")) : FName(TEXT("WallLow"));
			AddProp(Key, MapSpace::ToUE(W.X, W.Z, Foot), Yaw, [&]()
			{
				AddBox(Key, bTall ? Stone : DarkStone, Centre, FVector(W.Length, W.Thick, BoxH) * 100.f, Yaw, true);
			});
			continue;
		}
		const float Foot = Field->BaseHeight(W.X, W.Z);
		FName Key;
		FLinearColor Tint = Wood;
		switch (W.Kind)
		{
		case EWallKind::Fence: Key = TEXT("Fence"); break;
		case EWallKind::Cart: Key = TEXT("Cart"); break;
		case EWallKind::Wagon: Key = TEXT("Wagon"); break;
		case EWallKind::Hut: Key = TEXT("Hut"); Tint = Adobe; break;
		case EWallKind::Crates: Key = TEXT("Crates"); Tint = FLinearColor(0.48f, 0.36f, 0.20f); break;
		default: Key = TEXT("Wall"); break;
		}
		const FVector Centre = MapSpace::ToUE(W.X, W.Z, Foot + W.Height * 0.5f);
		AddProp(Key, MapSpace::ToUE(W.X, W.Z, Foot), Yaw, [&]()
		{
			AddBox(Key, Tint, Centre, FVector(W.Length, W.Thick, W.Height) * 100.f, Yaw, true);
		});
	}
}

void AOtukenWorldBuilder::BuildObstacles()
{
	for (const FMapObstacle& O : Layout.Obstacles)
	{
		const FObstacleShape S = FMapLayout::Shape(O.Kind);
		const float Foot = Field->BaseHeight(O.X, O.Z);
		const FVector Ground = MapSpace::ToUE(O.X, O.Z, Foot);
		const FVector Collider = MapSpace::ToUE(O.X, O.Z, Foot + S.CentreY);
		const float Yaw = static_cast<float>(O.Seed % 360);
		switch (O.Kind)
		{
		case EObstacleKind::Rock:
			AddProp(TEXT("Rock"), Ground, Yaw, [&]()
			{
				AddCylinder(TEXT("Rock"), DarkStone, Collider, S.Radius * 100.f, S.Height * 100.f, true);
				Instances(TEXT("RockCap"), SphereMesh, DarkStone, false)->AddInstance(
					FTransform(FRotator(0.f, Yaw, 0.f), MapSpace::ToUE(O.X, O.Z, Foot + 1.9f), FVector(2.1f, 1.9f, 0.8f)), true);
			});
			break;
		case EObstacleKind::Balbal:
			AddProp(TEXT("Balbal"), Ground, Yaw, [&]()
			{
				AddCylinder(TEXT("Balbal"), Stone, Collider, S.Radius * 100.f * 0.6f, S.Height * 100.f, true);
			});
			break;
		case EObstacleKind::Larch:
		case EObstacleKind::Birch:
		{
			const bool bBirch = O.Kind == EObstacleKind::Birch;
			const FName Key = bBirch ? FName(TEXT("Birch")) : FName(TEXT("Larch"));
			AddProp(Key, Ground, Yaw, [&]()
			{
				const float Trunk = bBirch ? 5.4f : 7.2f;
				AddCylinder(bBirch ? FName(TEXT("BirchTrunk")) : FName(TEXT("LarchTrunk")), bBirch ? BirchBark : Bark,
					MapSpace::ToUE(O.X, O.Z, Foot + Trunk * 0.5f - 0.5f), 22.f, Trunk * 100.f, true);
				if (bBirch)
				{
					Instances(TEXT("BirchCrown"), SphereMesh, Birch, false)->AddInstance(
						FTransform(FRotator::ZeroRotator, MapSpace::ToUE(O.X, O.Z, Foot + 4.4f), FVector(2.6f, 2.6f, 3.4f)), true);
				}
				else
				{
					const bool bGold = O.Seed % 5 == 0; // spec 6.7.7: some larches turn gold
					Instances(bGold ? FName(TEXT("LarchGold")) : FName(TEXT("LarchCrown")), ConeMesh,
						bGold ? FLinearColor(0.62f, 0.45f, 0.12f) : Larch, false)->AddInstance(
						FTransform(FRotator::ZeroRotator, MapSpace::ToUE(O.X, O.Z, Foot + 4.6f), FVector(3.0f, 3.0f, 5.2f)), true);
				}
			});
			break;
		}
		case EObstacleKind::RuinedYurt:
			AddProp(TEXT("RuinedYurt"), Ground, Yaw, [&]()
			{
				const bool bBurnt = O.Seed % 3 == 0;
				AddCylinder(bBurnt ? FName(TEXT("RuinedYurtBurnt")) : FName(TEXT("RuinedYurt")),
					bBurnt ? FLinearColor(0.16f, 0.14f, 0.12f) : FLinearColor(0.55f, 0.50f, 0.42f), MapSpace::ToUE(O.X, O.Z, Foot + 0.6f), S.Radius * 100.f, 120.f, true);
			});
			break;
		case EObstacleKind::Yurt:
			AddProp(TEXT("Yurt"), Ground, Yaw, [&]()
			{
				AddCylinder(TEXT("Yurt"), Felt, MapSpace::ToUE(O.X, O.Z, Foot + 0.75f), S.Radius * 100.f, 150.f, true);
				AddCylinder(TEXT("YurtBand"), FLinearColor(0.62f, 0.2f, 0.14f), MapSpace::ToUE(O.X, O.Z, Foot + 1.2f), S.Radius * 100.f + 3.f, 25.f, false);
				Instances(TEXT("YurtRoof"), ConeMesh, Felt, false)->AddInstance(
					FTransform(FRotator::ZeroRotator, MapSpace::ToUE(O.X, O.Z, Foot + 2.1f), FVector(S.Radius * 2.f, S.Radius * 2.f, 1.3f)), true);
			});
			break;
		case EObstacleKind::KutTree:
			AddProp(TEXT("KutTree"), Ground, 0.f, [&]()
			{
				AddCylinder(TEXT("KutTrunk"), BirchBark, Collider, S.Radius * 100.f, 300.f, true);
				Instances(TEXT("KutCrown"), SphereMesh, FLinearColor(0.75f, 0.62f, 0.18f), false)->AddInstance(
					FTransform(FRotator::ZeroRotator, MapSpace::ToUE(O.X, O.Z, Foot + 4.0f), FVector(4.2f, 4.2f, 3.2f)), true);
			});
			KutTreeLight = AddPointLight(MapSpace::ToUE(O.X, O.Z, Foot + 3.4f), Gold, 1.4f * 60.f, 800.f);
			break;
		}
	}
}

void AOtukenWorldBuilder::BuildScatter()
{
	for (int32 I = 0; I < Layout.Bushes.Num(); ++I)
	{
		const FVector2f& B = Layout.Bushes[I];
		const float Foot = Field->BaseHeight(B.X, B.Y);
		const float Yaw = static_cast<float>((I * 47) % 360);
		AddProp(TEXT("Bush"), MapSpace::ToUE(B.X, B.Y, Foot), Yaw, [&]()
		{
			// Concealment radius 1.2 m: the clump fills it and stands about 1.3 m tall.
			Instances(TEXT("Bush"), SphereMesh, Bush, false)->AddInstance(
				FTransform(FRotator(0.f, Yaw, 0.f), MapSpace::ToUE(B.X, B.Y, Foot + 0.45f), FVector(2.5f, 2.3f, 1.8f)), true);
		});
	}
	for (const FMapAnimal& A : Layout.Herd)
	{
		const float Foot = Field->BaseHeight(A.X, A.Z);
		const float Yaw = static_cast<float>(FMath::RoundToInt(A.X * 37.f + A.Z * 11.f) % 360);
		const FName Key = A.bCow ? FName(TEXT("Cow")) : FName(TEXT("Horse"));
		AddProp(Key, MapSpace::ToUE(A.X, A.Z, Foot), Yaw, [&]()
		{
			Instances(Key, CubeMesh, A.bCow ? Cow : Horse, false)->AddInstance(
				FTransform(FRotator(0.f, Yaw, 0.f), MapSpace::ToUE(A.X, A.Z, Foot + 1.0f), FVector(2.0f, 0.6f, 0.9f)), true);
		});
	}
	for (const FMapKit& K : Layout.Kits)
	{
		const float Foot = Field->BaseHeight(K.X, K.Z);
		const FName Key = K.bBig ? FName(TEXT("KitBig")) : FName(TEXT("KitSmall"));
		AddProp(Key, MapSpace::ToUE(K.X, K.Z, Foot), 0.f, [&]()
		{
			AddCylinder(Key, K.bBig ? Iron : Kit, MapSpace::ToUE(K.X, K.Z, Foot + (K.bBig ? 0.3f : 0.2f)), K.bBig ? 55.f : 25.f, K.bBig ? 60.f : 40.f, false);
		});
	}
}

void AOtukenWorldBuilder::BuildObjectives()
{
	// Camp yurts (spec 6.2.5): two whole yurts per camp outside the clamp, felt band in team colour.
	for (int32 T = 0; T < 2; ++T)
	{
		const float Sx = T == 0 ? -59.5f : 59.5f;
		for (const float Sz : { -4.5f, 4.5f })
		{
			const float Foot = Field->BaseHeight(Sx, Sz);
			AddCylinder(TEXT("CampYurt"), Felt, MapSpace::ToUE(Sx, Sz, Foot + 0.75f), 220.f, 150.f, true);
			AddCylinder(T == 0 ? FName(TEXT("CampBand0")) : FName(TEXT("CampBand1")), TeamColour(T), MapSpace::ToUE(Sx, Sz, Foot + 1.2f), 223.f, 25.f, false);
			Instances(TEXT("YurtRoof"), ConeMesh, Felt, false)->AddInstance(
				FTransform(FRotator::ZeroRotator, MapSpace::ToUE(Sx, Sz, Foot + 2.1f), FVector(4.4f, 4.4f, 1.3f)), true);
		}
	}
	// CTF flag homes: a tug pole with a team-coloured horse-tail (the carried flag itself is gameplay's actor).
	for (int32 T = 0; T < MapDef->Flags.Num() && T < 2; ++T)
	{
		const FVector2f F = MapDef->Flags[T];
		const float Foot = Field->BaseHeight(F.X, F.Y);
		AddCylinder(TEXT("FlagPole"), Wood, MapSpace::ToUE(F.X, F.Y, Foot + 1.9f), 6.f, 380.f, false);
		AddCylinder(T == 0 ? FName(TEXT("FlagBase0")) : FName(TEXT("FlagBase1")), TeamColour(T), MapSpace::ToUE(F.X, F.Y, Foot + 0.02f), 340.f, 4.f, false);
	}
}

// ------------------------------------------------------------------------------------------------ craters

void AOtukenWorldBuilder::BlastCrater(FVector Location, float RadiusFlatMetres)
{
	if (!HasAuthority() || !Field || RadiusFlatMetres <= 0.f)
	{
		return;
	}
	FOtukenCraterNet C;
	MapSpace::FromUE(Location, C.X, C.Z);
	C.RadiusFlat = RadiusFlatMetres;
	Craters.Add(C);
	ApplyCraterLocal(C);
	++AppliedCraters;
}

void AOtukenWorldBuilder::ResetCraters()
{
	if (!HasAuthority())
	{
		return;
	}
	Craters.Reset();
	OnRep_Craters();
}

void AOtukenWorldBuilder::OnRep_Craters()
{
	if (!Field)
	{
		return;
	}
	if (Craters.Num() < AppliedCraters)
	{
		// Reset between matches (or a shrunk list): rebuild the ground and replay what is left.
		Field->ResetCraters();
		AppliedCraters = 0;
		for (int32 Cz = 0; Cz < ChunksZ; ++Cz)
		{
			for (int32 Cx = 0; Cx < ChunksX; ++Cx)
			{
				BuildTerrainChunk(Cx, Cz);
				DirtyNavChunks.Add(Cz * ChunksX + Cx);
			}
		}
		OnGroundChanged.Broadcast();
		if (UWorld* World = GetWorld())
		{
			World->GetTimerManager().SetTimer(NavTimer, this, &AOtukenWorldBuilder::RefreshNavigation, NavRebuildDelay, false);
		}
	}
	for (; AppliedCraters < Craters.Num(); ++AppliedCraters)
	{
		ApplyCraterLocal(Craters[AppliedCraters]);
	}
}

void AOtukenWorldBuilder::ApplyCraterLocal(const FOtukenCraterNet& C)
{
	const FCellSpan Span = Field->Dig(C.X, C.Z, C.RadiusFlat);
	MarkChunksDirty(Span);
	OnGroundChanged.Broadcast();
	if (UWorld* World = GetWorld())
	{
		// Spec 3.12.3: the nav mesh refreshes 0.6 s after the last dig.
		World->GetTimerManager().SetTimer(NavTimer, this, &AOtukenWorldBuilder::RefreshNavigation, NavRebuildDelay, false);
	}
}

void AOtukenWorldBuilder::MarkChunksDirty(const FCellSpan& Span)
{
	if (Span.IsEmpty())
	{
		return;
	}
	// One cell of margin: normals of neighbouring vertices change too.
	const int32 Cx0 = FMath::Clamp((Span.X0 - 1) / ChunkCells, 0, ChunksX - 1);
	const int32 Cx1 = FMath::Clamp((Span.X1 + 1) / ChunkCells, 0, ChunksX - 1);
	const int32 Cz0 = FMath::Clamp((Span.Z0 - 1) / ChunkCells, 0, ChunksZ - 1);
	const int32 Cz1 = FMath::Clamp((Span.Z1 + 1) / ChunkCells, 0, ChunksZ - 1);
	for (int32 Cz = Cz0; Cz <= Cz1; ++Cz)
	{
		for (int32 Cx = Cx0; Cx <= Cx1; ++Cx)
		{
			BuildTerrainChunk(Cx, Cz);
			DirtyNavChunks.Add(Cz * ChunksX + Cx);
		}
	}
}

void AOtukenWorldBuilder::RefreshNavigation()
{
	// Runtime nav mesh (Dynamic generation) picks up the re-cooked chunk collision when its octree data is refreshed.
	for (const int32 I : DirtyNavChunks)
	{
		if (Chunks.IsValidIndex(I) && Chunks[I])
		{
			FNavigationSystem::UpdateComponentData(*Chunks[I]);
		}
	}
	DirtyNavChunks.Reset();
}
