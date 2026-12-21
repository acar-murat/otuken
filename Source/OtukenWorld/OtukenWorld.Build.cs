// Terrain height grid, craters, layout, scenery (spec 6, 3.12).
using UnrealBuildTool;

public class OtukenWorld : ModuleRules
{
	public OtukenWorld(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
