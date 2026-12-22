// Submixes, synth clips, footsteps, voice lines, haptics (spec 14).
using UnrealBuildTool;

public class OtukenAudio : ModuleRules
{
	public OtukenAudio(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore", "OtukenGameplay" });
		PrivateDependencyModuleNames.AddRange(new string[] { });
	}
}
