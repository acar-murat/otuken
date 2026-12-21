// Ötüken editor target (Win64).
using UnrealBuildTool;
using System.Collections.Generic;

public class OtukenEditorTarget : TargetRules
{
	public OtukenEditorTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.V8;
		IncludeOrderVersion = EngineIncludeOrderVersion.Unreal5_9;
		ExtraModuleNames.AddRange(new string[] { "OtukenApp", "OtukenEditor", "OtukenTests" });
	}
}
