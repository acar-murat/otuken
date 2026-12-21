// Accounts and backend over HTTPS (spec 13). No keys in the repo.
using UnrealBuildTool;

public class OtukenOnline : ModuleRules
{
	public OtukenOnline(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { "HTTP", "Json" });
	}
}
