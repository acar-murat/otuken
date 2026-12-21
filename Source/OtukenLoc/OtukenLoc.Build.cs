// Localisation: String Tables from the exported CSV (spec 10).
using UnrealBuildTool;

public class OtukenLoc : ModuleRules
{
	public OtukenLoc(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
