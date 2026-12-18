using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Otuken.EditorTools
{
    /// <summary>
    /// One-click, idempotent project configuration. CI runs it before every build on a fresh checkout, so every
    /// setting the game depends on is made here, not by hand.
    /// </summary>
    public static class ProjectSetup
    {
        public const string Company = "Ötüken";
        public const string Product = "Ötüken";
        public const string BundleId = "com.otuken.arena";
        public const string BootScene = "Assets/Otuken/Scenes/Boot.unity";

        const string SettingsDir = "Assets/Otuken/Settings";
        const string PcAsset = SettingsDir + "/URP_PC.asset";
        const string PcRenderer = SettingsDir + "/URP_PC_Renderer.asset";
        const string MobileAsset = SettingsDir + "/URP_Mobile.asset";
        const string MobileRenderer = SettingsDir + "/URP_Mobile_Renderer.asset";
        const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("Otuken/Set Up Project", priority = 0)]
        public static void Run()
        {
            PlayerSettings.companyName = Company;
            PlayerSettings.productName = Product;

            // No Unity splash at start-up (allowed on every Unity 6 plan).
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;

            string version = BuildVersion.SemVer();
            int build = BuildVersion.BuildInt();
            int code = BuildVersion.Code(build);
            PlayerSettings.bundleVersion = BuildVersion.Numeric();
            PlayerSettings.Android.bundleVersionCode = code;
            PlayerSettings.iOS.buildNumber = Math.Max(1, build).ToString();

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);

            // Android: IL2CPP, arm64 only.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);

            // iOS texts for the permission prompts (voice chat, LAN rooms).
            PlayerSettings.iOS.microphoneUsageDescription = "Proximity voice chat in player matches.";

            // Landscape only, either way round.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // PC: borderless fullscreen by default, resizable.
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;

            // Hero ability classes are found through lists, not reflection, but keep stripping gentle anyway.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Minimal);

            UseInputSystemOnly();
            EnsureBootScene();
            SetUpUrp();
            AssetDatabase.SaveAssets();
            Debug.Log($"Ötüken: project set up, version {version} (code {code}).");
        }

        /// <summary>
        /// Active input handling = Input System package (new). There is no public API: the value lives in
        /// ProjectSettings.asset as activeInputHandler (0 old, 1 new, 2 both). The editor needs a restart to pick it
        /// up interactively; player builds compile with it. Commit ProjectSettings/ after running this once.
        /// </summary>
        static void UseInputSystemOnly()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p == null || p.intValue == 1) return;
            p.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("Ötüken: active input handling set to the Input System package.");
        }

        static void EnsureBootScene()
        {
            if (!File.Exists(BootScene))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BootScene));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, BootScene);
            }
            var list = EditorBuildSettings.scenes;
            foreach (var s in list) if (s.path == BootScene) return;
            var scenes = new EditorBuildSettingsScene[list.Length + 1];
            scenes[0] = new EditorBuildSettingsScene(BootScene, true);
            for (int i = 0; i < list.Length; i++) scenes[i + 1] = list[i];
            EditorBuildSettings.scenes = scenes;
        }

        /// <summary>
        /// Two URP assets: PC (HDR, MSAA 2x, 60 m two-cascade shadows) and Mobile (no HDR, no MSAA, 0.85 render scale,
        /// 35 m single-cascade shadows). The default pipeline is PC; quality levels in the lower half use Mobile, and
        /// Android/iOS default to a Mobile level. Settings switches levels at run time from the player's preset.
        /// </summary>
        static void SetUpUrp()
        {
            if (!AssetDatabase.IsValidFolder(SettingsDir))
            {
                Directory.CreateDirectory(SettingsDir);
                AssetDatabase.Refresh();
            }

            var pc = EnsurePipeline(PcAsset, PcRenderer);
            pc.supportsHDR = true;
            pc.msaaSampleCount = 2;
            pc.renderScale = 1f;
            pc.shadowDistance = 60f;
            pc.shadowCascadeCount = 2;
            pc.supportsCameraDepthTexture = true;
            EditorUtility.SetDirty(pc);

            var mobile = EnsurePipeline(MobileAsset, MobileRenderer);
            mobile.supportsHDR = false;
            mobile.msaaSampleCount = 1;
            mobile.renderScale = 0.85f;
            mobile.shadowDistance = 35f;
            mobile.shadowCascadeCount = 1;
            mobile.supportsCameraDepthTexture = false;
            EditorUtility.SetDirty(mobile);

            GraphicsSettings.defaultRenderPipeline = pc;

            int count = QualitySettings.names.Length;
            int current = QualitySettings.GetQualityLevel();
            int mobileLevel = Mathf.Max(0, count / 2 - 1);
            for (int i = 0; i < count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = i < count / 2 ? mobile : pc;
            }
            QualitySettings.SetQualityLevel(current, false);
            SetPlatformDefaultQuality(new[] { "Android", "iPhone" }, mobileLevel);
            SetPlatformDefaultQuality(new[] { "Standalone" }, count - 1);
        }

        static UniversalRenderPipelineAsset EnsurePipeline(string assetPath, string rendererPath)
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rendererPath);
            }
            if (rd.postProcessData == null) rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            EditorUtility.SetDirty(rd);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            return asset;
        }

        /// <summary>QualitySettings.asset m_PerPlatformDefaultQuality (no public API); skipped if the layout differs.</summary>
        static void SetPlatformDefaultQuality(string[] platforms, int level)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map == null || !map.isArray) return;
            for (int i = 0; i < map.arraySize; i++)
            {
                var e = map.GetArrayElementAtIndex(i);
                var key = e.FindPropertyRelative("first");
                var val = e.FindPropertyRelative("second");
                if (key == null || val == null) continue;
                foreach (var p in platforms) if (key.stringValue == p) val.intValue = level;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
