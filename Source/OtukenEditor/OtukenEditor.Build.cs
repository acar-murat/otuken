// Editor-only tools: data converters, validators.
using UnrealBuildTool;

public class OtukenEditor : ModuleRules
{
	public OtukenEditor(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { "UnrealEd" });
	}
}
