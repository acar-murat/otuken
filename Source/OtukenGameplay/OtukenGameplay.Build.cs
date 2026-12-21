// Characters, abilities, modes, statuses component, fixed 60 Hz sim (spec 2-4, 7).
using UnrealBuildTool;

public class OtukenGameplay : ModuleRules
{
	public OtukenGameplay(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "InputCore", "EnhancedInput", "OtukenCore", "OtukenWorld" });
		PrivateDependencyModuleNames.AddRange(new string[] { "OtukenVfx", "OtukenAudio", "NavigationSystem" });
	}
}
