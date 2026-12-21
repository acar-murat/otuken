// Primary game module: boot, game instance, flow between screens and matches.
using UnrealBuildTool;

public class OtukenApp : ModuleRules
{
	public OtukenApp(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore", "OtukenGameplay", "OtukenUI" });
		PrivateDependencyModuleNames.AddRange(new string[] { "OtukenAI", "OtukenWorld", "OtukenNet", "OtukenOnline", "OtukenAudio", "OtukenVfx", "OtukenLoc", "OtukenSettings" });
	}
}
