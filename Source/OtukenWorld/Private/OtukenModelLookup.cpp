#include "OtukenModelLookup.h"

#include "Engine/SkeletalMesh.h"
#include "Engine/StaticMesh.h"

UStaticMesh* UOtukenModelLibrary::FindPropMesh(FName Key) const
{
	const TSoftObjectPtr<UStaticMesh>* Found = Props.Find(Key);
	return Found && !Found->IsNull() ? Found->LoadSynchronous() : nullptr;
}

USkeletalMesh* UOtukenModelLibrary::FindHeroMesh(FName HeroKey) const
{
	const TSoftObjectPtr<USkeletalMesh>* Found = Heroes.Find(HeroKey);
	return Found && !Found->IsNull() ? Found->LoadSynchronous() : nullptr;
}
