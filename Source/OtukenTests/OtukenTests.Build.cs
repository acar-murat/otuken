// Automation tests for the core rules (spec 20.2). Run: Automation RunTests Otuken
using UnrealBuildTool;

public class OtukenTests : ModuleRules
{
	public OtukenTests(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		bUseUnity = false; // small module; keeps each rules file self-contained
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore", "OtukenGameplay", "OtukenAI", "OtukenSettings", "OtukenUI", "OtukenAudio", "OtukenVfx" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
