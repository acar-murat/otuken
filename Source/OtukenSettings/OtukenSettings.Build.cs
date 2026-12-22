// Settings panel, graphics presets, feel tuning (spec 9, 4.6).
using UnrealBuildTool;

public class OtukenSettings : ModuleRules
{
	public OtukenSettings(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "DeveloperSettings", "Json", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
