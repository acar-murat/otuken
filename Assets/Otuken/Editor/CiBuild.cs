using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Build entry points. The *Ci methods are called by game-ci (buildMethod) and exit the editor with 0 or 1.
    /// Outputs (under Builds/):
    ///   otuken-&lt;v&gt;-android-arm64.apk        release-style APK, arm64, debug-signed
    ///   otuken-&lt;v&gt;-android-x86_64.apk       emulator APK (CI smoke test)
    ///   otuken-&lt;v&gt;-windows-x64/Otuken.exe   the workflow zips the folder to otuken-&lt;v&gt;-windows-x64.zip
    ///   ios/                                   Xcode project; the workflow builds otuken-&lt;v&gt;-ios-unsigned.ipa
    ///   ios-sim/                               Xcode project for the Simulator SDK
    ///   version.txt                            &lt;v&gt; = 0.6.0 or 0.6.0+42 (see BuildVersion)
    /// </summary>
    public static class CiBuild
    {
        public static string AndroidApkPath => $"{BuildVersion.BuildsDir}/{BuildVersion.ArtifactName("android", "arm64")}.apk";
        public static string AndroidTestApkPath => $"{BuildVersion.BuildsDir}/{BuildVersion.ArtifactName("android", "x86_64")}.apk";
        public static string WindowsDir => $"{BuildVersion.BuildsDir}/{BuildVersion.ArtifactName("windows", "x64")}";
        public const string IosDir = "Builds/ios";
        public const string IosSimDir = "Builds/ios-sim";

        // ---- editor menu ------------------------------------------------------------------------------------

        [MenuItem("Otuken/Build/Windows PC", priority = 20)]
        public static void BuildWindows() => Windows();

        [MenuItem("Otuken/Build/Android APK", priority = 21)]
        public static void BuildAndroid() => Android(false);

        [MenuItem("Otuken/Build/iOS Xcode Project", priority = 22)]
        public static void BuildIos() => Ios(false);

        // ---- CI ---------------------------------------------------------------------------------------------

        // Every build method runs ProjectSetup first, in the same headless editor session, so a fresh checkout with
        // no Boot scene, URP assets or graphics settings builds correctly. SetupCi runs only the setup (the tests
        // workflow calls it before the test runner, so the test editor starts on the configured project).

        public static void SetupCi() => Exit(Run(() => { ProjectSetup.Run(); return true; }));
        public static void BuildAndroidCi() => Exit(Run(() => Android(false)));
        public static void BuildAndroidTestCi() => Exit(Run(() => Android(true)));
        public static void BuildWindowsCi() => Exit(Run(Windows));
        public static void BuildIosCi() => Exit(Run(() => Ios(false)));
        public static void BuildIosSimCi() => Exit(Run(() => Ios(true)));

        /// <summary>An exception counts as a failure (exit 1) instead of leaving the batch editor to decide.</summary>
        static bool Run(System.Func<bool> step)
        {
            try { return step(); }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        // ---- builds -----------------------------------------------------------------------------------------

        static bool Android(bool test)
        {
            ProjectSetup.Run();
            BuildVersion.WriteVersionFile();
            EditorUserBuildSettings.buildAppBundle = false;
            var archs = PlayerSettings.Android.targetArchitectures;
            if (test) PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64;
            bool ok = Build(BuildTarget.Android, test ? AndroidTestApkPath : AndroidApkPath);
            PlayerSettings.Android.targetArchitectures = archs;
            return ok;
        }

        static bool Windows()
        {
            ProjectSetup.Run();
            BuildVersion.WriteVersionFile();
            // CI builds Windows on a Linux runner, which can only use Mono for Windows players.
            if (Application.isBatchMode) PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            return Build(BuildTarget.StandaloneWindows64, WindowsDir + "/Otuken.exe");
        }

        static bool Ios(bool simulator)
        {
            ProjectSetup.Run();
            BuildVersion.WriteVersionFile();
            PlayerSettings.iOS.sdkVersion = simulator ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
            if (simulator)
            {
                // Apple-silicon simulators; the property name has changed between versions, so set it if present.
                var prop = typeof(PlayerSettings.iOS).GetProperty("simulatorSdkArchitecture");
                if (prop != null && prop.CanWrite) prop.SetValue(null, System.Enum.Parse(prop.PropertyType, "ARM64"));
            }
            bool ok = Build(BuildTarget.iOS, simulator ? IosSimDir : IosDir);
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            return ok;
        }

        static string[] Scenes()
        {
            var list = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled && File.Exists(s.path)) list.Add(s.path);
            if (list.Count == 0) list.Add(ProjectSetup.BootScene);
            return list.ToArray();
        }

        static bool Build(BuildTarget target, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            });
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Ötüken: built {path} ({report.summary.totalSize / (1024 * 1024)} MB).");
                return true;
            }
            Debug.LogError($"Ötüken: build {report.summary.result} for {target}. The errors above say why.");
            return false;
        }

        static void Exit(bool ok)
        {
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
