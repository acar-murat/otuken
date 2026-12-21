using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

namespace Otuken.EditorTools
{
    /// <summary>
    /// One-click, idempotent project configuration. CI runs it before every build and before the tests on a fresh
    /// checkout (CiBuild.SetupCi / the Build*Ci methods), headless, so every setting the game depends on is made
    /// here, not by hand. Only ProjectSettings/ProjectVersion.txt and a minimal ProjectSettings.asset (Input System
    /// active) are committed; Unity creates the other settings files with defaults and this fills them in.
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

            // No Unity splash at start-up (allowed on every Unity 6 plan); the UI shows our own (AppIcons.Splash).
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
            AlwaysIncludeShaders();
            AppIconSetup.Run();
            AssetDatabase.SaveAssets();
            Debug.Log($"Ötüken: project set up, version {version} (code {code}).");
        }

        /// <summary>
        /// Active input handling = Input System package (new). There is no public API: the value lives in
        /// ProjectSettings.asset as activeInputHandler (0 old, 1 new, 2 both). The committed minimal
        /// ProjectSettings.asset already says 1; this repairs a project where it was changed. The editor needs a
        /// restart to pick a change up; player builds compile with it.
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

        /// <summary>
        /// The Boot scene holds one object, "Otuken", with the app root; everything else is built in code at start-up
        /// (Bootstrap also creates the root when Play is pressed in another scene). The scene is first in the build
        /// list and enabled. Existing content is kept; only a missing root is added.
        /// </summary>
        static void EnsureBootScene()
        {
            if (!File.Exists(BootScene))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BootScene));
                var created = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(created, BootScene);
            }

            var scene = EditorSceneManager.OpenScene(BootScene, OpenSceneMode.Additive);
            bool hasRoot = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponent<Otuken.App.AppRoot>() != null) hasRoot = true;
            if (!hasRoot)
            {
                var root = new GameObject(Otuken.App.Bootstrap.RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<Otuken.App.AppRoot>();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);

            var list = EditorBuildSettings.scenes;
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(BootScene, true) };
            foreach (var s in list) if (s.path != BootScene) scenes.Add(s);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>
        /// Shaders that code finds by name (Shader.Find in World and Vfx materials, the procedural sky) are stripped
        /// from player builds unless something references them: add them to Graphics settings' Always Included
        /// Shaders. There is no public API, so the list is edited in GraphicsSettings.asset.
        /// </summary>
        static readonly string[] AlwaysIncluded =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Unlit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Particles/Lit",
            "Universal Render Pipeline/Particles/Simple Lit",
            "Skybox/Procedural",
        };

        /// <summary>
        /// Hero models are .glb bytes loaded at run time by glTFast, whose materials find their shader graphs by name.
        /// glTFast ships a shader variant collection for URP; it goes into Preloaded Shaders, which keeps exactly
        /// those variants in the build. Only if the collection is missing are the graphs force-included whole.
        /// </summary>
        const string GltfVariants = "glTFShaderVariantsURP";
        static readonly string[] GltfShaders =
        {
            "Shader Graphs/glTF-pbrMetallicRoughness",
            "Shader Graphs/glTF-unlit",
        };

        static void AlwaysIncludeShaders()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null || !list.isArray) return;
            bool changed = PreloadGltfVariants(so, out bool preloaded);
            var names = new System.Collections.Generic.List<string>(AlwaysIncluded);
            if (!preloaded) names.AddRange(GltfShaders);
            foreach (var name in names)
            {
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning("Ötüken: shader not found, not force-included: " + name); continue; }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) { present = true; break; }
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                changed = true;
            }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds glTFast's URP variant collection to m_PreloadedShaders. Returns true when the list changed.</summary>
        static bool PreloadGltfVariants(SerializedObject graphics, out bool present)
        {
            present = false;
            ShaderVariantCollection svc = null;
            foreach (var guid in AssetDatabase.FindAssets(GltfVariants + " t:ShaderVariantCollection"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != GltfVariants) continue;
                svc = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
                if (svc != null) break;
            }
            var list = graphics.FindProperty("m_PreloadedShaders");
            if (svc == null || list == null || !list.isArray)
            {
                Debug.LogWarning("Ötüken: glTFast's " + GltfVariants + " not found; force-including its shader graphs instead.");
                return false;
            }
            present = true;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == svc) return false;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = svc;
            return true;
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
