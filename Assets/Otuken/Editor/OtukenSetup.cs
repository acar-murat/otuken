using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Otuken.EditorTools
{
    /// <summary>One-click project configuration, mobile & Windows PC builds, and headless smoke verification under the "Otuken" menu.</summary>
    public static class OtukenSetup
    {
        const string ScenePath = "Assets/Otuken/Otuken.unity";
        const string BundleId = "com.otuken.arena";
        const string IconAssetPath = "Assets/Otuken/Resources/AppIcon/icon_1024.png";

        public static string ReadVersion(out int buildNumber)
        {
            string v = File.Exists("VERSION") ? File.ReadAllText("VERSION").Trim() : "0.5.0";
            var m = System.Text.RegularExpressions.Regex.Match(v, @"^(\d+)\.(\d+)\.(\d+)$");
            if (!m.Success) throw new System.Exception($"VERSION must look like 1.2.3, found '{v}'.");
            int major = int.Parse(m.Groups[1].Value), minor = int.Parse(m.Groups[2].Value), patch = int.Parse(m.Groups[3].Value);
            if (minor > 99 || patch > 99) throw new System.Exception("MINOR and PATCH must stay below 100 for the build number.");
            buildNumber = Mathf.Max(1, major * 10000 + minor * 100 + patch);
            return v;
        }

        [MenuItem("Otuken/Set Up Project", priority = 0)]
        public static void SetUp()
        {
            PlayerSettings.companyName = "Otuken";
            PlayerSettings.productName = "Ötüken";
            // No Unity splash at start-up (allowed on every Unity 6 plan); the game shows its own logo.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            string version = ReadVersion(out int build);
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = build;
            PlayerSettings.iOS.buildNumber = build.ToString();
            PlayerSettings.iOS.microphoneUsageDescription = "Proximity voice chat in player matches.";
            Debug.Log($"Ötüken: version {version} (build {build}).");

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, BundleId);

            // PC opens borderless fullscreen by default (commit c9d85ab)
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;

            // Configure app icon from Resources/AppIcon/icon_1024.png
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
            if (icon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.stripEngineCode = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.iOS, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Minimal);

            EnsureScene();
            SetUpUrp();
            AlwaysInclude("Sprites/Default");
            AlwaysInclude("Universal Render Pipeline/Lit");
            AlwaysInclude("Universal Render Pipeline/Unlit");
            AlwaysInclude("Hidden/Otuken/DenseGrass");
            AssetDatabase.SaveAssets();
            Debug.Log("Ötüken: project set up. Press Play to test, or use Otuken > Build Windows PC / Build Android APK.");
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        const string UrpDir = "Assets/Otuken/Settings";
        const string UrpAssetPath = UrpDir + "/OtukenURP.asset";
        const string UrpRendererPath = UrpDir + "/OtukenURP_Renderer.asset";

        /// <summary>
        /// Creates the URP pipeline asset and renderer (with the volumetric light feature) and makes it the
        /// project's render pipeline. Idempotent: CI runs it on a fresh project every build.
        /// Quality (render scale, shadows, MSAA, HDR) is set at runtime by Look.Apply from the player's preset.
        /// </summary>
        static void SetUpUrp()
        {
            if (!AssetDatabase.IsValidFolder(UrpDir)) AssetDatabase.CreateFolder("Assets/Otuken", "Settings");

            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, UrpRendererPath);
            }
            if (rd.postProcessData == null)
                rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");

            bool hasFog = false;
            foreach (var f in rd.rendererFeatures) if (f is VolumetricFogRendererFeature) hasFog = true;
            if (!hasFog)
            {
                var feature = ScriptableObject.CreateInstance<VolumetricFogRendererFeature>();
                feature.name = "VolumetricFog";
                AssetDatabase.AddObjectToAsset(feature, rd);
                rd.rendererFeatures.Add(feature);
                feature.Create(); // in the editor this finds and stores its shaders, so the build includes them
                EditorUtility.SetDirty(feature);
                var so = new SerializedObject(rd);
                var map = so.FindProperty("m_RendererFeatureMap");
                if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
                {
                    map.InsertArrayElementAtIndex(map.arraySize);
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            rd.SetDirty();
            EditorUtility.SetDirty(rd);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, UrpAssetPath);
            }
            asset.supportsHDR = true;
            asset.msaaSampleCount = 2;
            asset.shadowDistance = 65f;
            asset.shadowCascadeCount = 2;
            asset.supportsCameraDepthTexture = true; // the volumetric light reads depth
            var aso = new SerializedObject(asset);
            void SetProp(string name, int v) { var p = aso.FindProperty(name); if (p != null) p.intValue = v; }
            void SetBool(string name, bool v) { var p = aso.FindProperty(name); if (p != null) p.boolValue = v; }
            SetBool("m_SoftShadowsSupported", true);
            SetBool("m_MainLightShadowsSupported", true);
            SetProp("m_MainLightShadowmapResolution", 2048);
            SetBool("m_AdditionalLightShadowsSupported", false);
            aso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            GraphicsSettings.defaultRenderPipeline = asset;
            // Quality levels that name another pipeline would override the default one.
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void AlwaysInclude(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) return;
            var settings = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            if (settings == null) return;
            var so = new SerializedObject(settings);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedProperties();
        }

        [MenuItem("Otuken/Build Windows PC", priority = 19)]
        public static void BuildWindows()
        {
            SetUp();
            string v = ReadVersion(out _);
            Build(BuildTarget.StandaloneWindows64, $"Builds/Windows/Otuken-{v}/Otuken.exe");
        }

        [MenuItem("Otuken/Build Android APK (test on phone)", priority = 20)]
        public static void BuildApk()
        {
            SetUp();
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, "Builds/Android/Otuken.apk");
        }

        [MenuItem("Otuken/Build Android App Bundle (Google Play)", priority = 21)]
        public static void BuildAab()
        {
            SetUp();
            EditorUserBuildSettings.buildAppBundle = true;
            Build(BuildTarget.Android, "Builds/Android/Otuken.aab");
        }

        [MenuItem("Otuken/Build iOS Xcode Project (needs a Mac)", priority = 22)]
        public static void BuildIos()
        {
            SetUp();
            Build(BuildTarget.iOS, "Builds/iOS");
        }

        [MenuItem("Otuken/Run Headless Smoke Test", priority = 40)]
        public static void VerifyHeadlessSmoke()
        {
            SetUp();
            int failures = 0;
            Loc.Load();
            Settings.Load();
            Stats.Load();

            Debug.Log($"[OTUKEN-SMOKE] Backend configured={Backend.Configured} url={Backend.Url}");

            // 1. Verify all 8 hero GLBs and 3 prop GLBs parse cleanly
            foreach (var h in HeroDb.Heroes)
            {
                var tpl = GlbLoader.LoadTemplate("Heroes/" + h.Key);
                if (tpl == null || tpl.Nodes == null || tpl.Nodes.Length == 0 || tpl.Clips.Count < 3)
                {
                    Debug.LogError($"[OTUKEN-SMOKE] Hero GLB failed: {h.Key}");
                    failures++;
                }
                else
                {
                    Debug.Log($"[OTUKEN-SMOKE] Hero GLB ok: {h.Key} nodes={tpl.Nodes.Length} meshes={tpl.Meshes.Length} clips={tpl.Clips.Count}");
                }
            }
            foreach (var prop in new[] { "cow", "horse", "hut" })
            {
                var tpl = GlbLoader.LoadTemplate("Models/" + prop);
                if (tpl == null || tpl.Meshes == null || tpl.Meshes.Length == 0)
                {
                    Debug.LogError($"[OTUKEN-SMOKE] Prop GLB failed: {prop}");
                    failures++;
                }
                else
                {
                    Debug.Log($"[OTUKEN-SMOKE] Prop GLB ok: {prop} nodes={tpl.Nodes.Length} meshes={tpl.Meshes.Length}");
                }
            }

            // 2. Verify Sun Dais Showcase instantiation
            var daisRoot = new GameObject("SmokeDais");
            var sc = new Showcase(daisRoot.transform, Vector3.zero);
            foreach (var h in HeroDb.Heroes)
            {
                sc.SetHero(h, true);
                sc.Tick(0.05f, 1.0f);
            }
            Object.DestroyImmediate(daisRoot);

            // 3. Simulate all 5 maps & game modes (otuken, orhun, ergenekon, olum, herkes) + craters + abilities
            for (int mi = 0; mi < Maps.List.Length; mi++)
            {
                var mapDef = Maps.List[mi];
                Maps.Current = mapDef.Key;
                var hero = HeroDb.Heroes[mi % HeroDb.Heroes.Length];

                var simRoot = new GameObject("SmokeSim_" + mapDef.Key);
                var world = World.Build(simRoot.transform);
                var fx = new Fx(world.Root);
                var match = new Match();
                match.Setup(world.Root, world, fx, false, hero, 1);

                // Exercise combat, bot AI, crater digging, and abilities over 120 ticks (2 s simulated)
                if (match.Player != null) match.Player.Ult = 100f;
                for (int step = 0; step < 120; step++)
                {
                    var inp = new PlayerInput
                    {
                        Move = new Vector2(0f, 1f),
                        Yaw = step * 0.03f,
                        Pitch = 0f,
                        HasAngles = true,
                        Fire = step % 15 == 0,
                        Alt = step == 10,
                        Skill = step == 25,
                        Skill2 = step == 40,
                        Ult = step == 55,
                        Jump = step == 5
                    };
                    match.Step(1f / 60f, inp, null);
                }
                world.Dig(0f, 0f, 3.0f);
                var hud = match.Hud(0);
                Debug.Log($"[OTUKEN-SMOKE] Simulated {mapDef.Key} ({mapDef.Mode}): units={match.Units.Count} status='{hud.Status}' craters={Steppe.Craters.Count}");
                Object.DestroyImmediate(simRoot);
            }

            Debug.Log($"[OTUKEN-SMOKE] Completed with failures={failures}");
            if (Application.isBatchMode)
                EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        public static void BuildWindowsCi()
        {
            SetUp();
            string v = ReadVersion(out _);
            EditorApplication.Exit(Build(BuildTarget.StandaloneWindows64, $"Builds/Windows/Otuken-{v}/Otuken.exe") ? 0 : 1);
        }

        public static void BuildAndroidCi()
        {
            SetUp();
            EditorUserBuildSettings.buildAppBundle = false;
            EditorApplication.Exit(Build(BuildTarget.Android, "Builds/Android/Otuken.apk") ? 0 : 1);
        }

        public static void BuildIosCi()
        {
            SetUp();
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            EditorApplication.Exit(Build(BuildTarget.iOS, "Builds/iOS") ? 0 : 1);
        }

        public static void BuildIosSimCi()
        {
            SetUp();
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.SimulatorSDK;
            var prop = typeof(PlayerSettings.iOS).GetProperty("simulatorSdkArchitecture");
            if (prop != null && prop.CanWrite) prop.SetValue(null, System.Enum.Parse(prop.PropertyType, "ARM64"));
            bool ok = Build(BuildTarget.iOS, "Builds/iOS-Sim");
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void BuildAndroidTestCi()
        {
            SetUp();
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
            bool ok = Build(BuildTarget.Android, "Builds/Android/Otuken-test.apk");
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Build(BuildTarget target, string path)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            });
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Ötüken: built {path} ({report.summary.totalSize / (1024 * 1024)} MB).");
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(path);
                return true;
            }
            Debug.LogError($"Ötüken: build {report.summary.result}. The errors above in the Console say why.");
            return false;
        }
    }
}
