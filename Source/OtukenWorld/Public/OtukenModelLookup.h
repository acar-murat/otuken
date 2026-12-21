// Where the world and the heroes get their meshes. The Godot GLB files (assets/heroes, assets/models) are imported
// at editor time with Interchange glTF into a UOtukenModelLibrary asset; until then every lookup misses and the
// world builds placeholder shapes from the engine's basic meshes.
#pragma once

#include "CoreMinimal.h"
#include "Engine/DataAsset.h"
#include "UObject/Interface.h"
#include "OtukenModelLookup.generated.h"

class UStaticMesh;
class USkeletalMesh;

UINTERFACE(MinimalAPI, meta = (CannotImplementInterfaceInBlueprint))
class UOtukenModelLookup : public UInterface
{
	GENERATED_BODY()
};

class OTUKENWORLD_API IOtukenModelLookup
{
	GENERATED_BODY()

public:
	/**
	 * Static mesh for a prop key, authored in real size with its pivot on the ground (centre of the footprint), or
	 * null for a placeholder. Keys: Rock, Balbal, Larch, Birch, RuinedYurt, Yurt, KutTree, WallTall, WallLow, Fence,
	 * Cart, Wagon, Hut, Crates, Bush, Horse, Cow, KitSmall, KitBig, Stele, Forge.
	 */
	virtual UStaticMesh* FindPropMesh(FName Key) const = 0;
	/** Skeletal mesh for a hero key (HeroCatalog keys, e.g. "asena"), or null for a placeholder. */
	virtual USkeletalMesh* FindHeroMesh(FName HeroKey) const = 0;
};

/** Data asset filled at editor time from the imported GLBs. Soft references so a map loads only what it uses. */
UCLASS(BlueprintType)
class OTUKENWORLD_API UOtukenModelLibrary : public UPrimaryDataAsset, public IOtukenModelLookup
{
	GENERATED_BODY()

public:
	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Otuken|Models")
	TMap<FName, TSoftObjectPtr<UStaticMesh>> Props;

	UPROPERTY(EditAnywhere, BlueprintReadOnly, Category = "Otuken|Models")
	TMap<FName, TSoftObjectPtr<USkeletalMesh>> Heroes;

	virtual UStaticMesh* FindPropMesh(FName Key) const override;
	virtual USkeletalMesh* FindHeroMesh(FName HeroKey) const override;
};
