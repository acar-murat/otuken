// Ötüken game target (Win64, Android, iOS).
using UnrealBuildTool;
using System.Collections.Generic;

public class OtukenTarget : TargetRules
{
	public OtukenTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.V8;
		IncludeOrderVersion = EngineIncludeOrderVersion.Unreal5_9;
		ExtraModuleNames.Add("OtukenApp");
	}
}
