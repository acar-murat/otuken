// Bots: utility brain at 20 Hz (spec 5).
using UnrealBuildTool;

public class OtukenAI : ModuleRules
{
	public OtukenAI(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "AIModule", "NavigationSystem", "OtukenCore", "OtukenGameplay" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
