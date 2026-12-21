// Engine-light rules and data: enums, statuses, the damage pipeline, match rules, hero catalog, feel defaults. Depends on Core only.
using UnrealBuildTool;

public class OtukenCore : ModuleRules
{
	public OtukenCore(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		bUseUnity = false; // small module; keeps each rules file self-contained
		PublicDependencyModuleNames.AddRange(new string[] { "Core" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
