// Listen server, LAN beacon, lobby, voice relay (spec 11, 12).
using UnrealBuildTool;

public class OtukenNet : ModuleRules
{
	public OtukenNet(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] { "Core", "CoreUObject", "Engine", "NetCore", "OtukenCore" });
		PrivateDependencyModuleNames.AddRange(new string[] { "Sockets", "Networking" });
	}
}
