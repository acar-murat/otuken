// Effect primitives and Gameplay Cue views (spec 15). Cosmetic only.
using UnrealBuildTool;

public class OtukenVfx : ModuleRules
{
	public OtukenVfx(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore", "OtukenGameplay" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
