// Menus and HUD (spec 8).
using UnrealBuildTool;

public class OtukenUI : ModuleRules
{
	public OtukenUI(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "UMG", "Slate", "SlateCore", "InputCore", "EnhancedInput", "OtukenCore", "OtukenGameplay", "OtukenSettings" });
		PrivateDependencyModuleNames.AddRange(new string[] { "OtukenLoc" });
	}
}
