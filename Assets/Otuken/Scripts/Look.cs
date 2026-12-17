using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Otuken
{
    /// <summary>
    /// URP look: one global post-processing volume (volumetric light, tonemapping, bloom, grading) and the
    /// per-preset pipeline settings. Volumetric light only runs on High: no free package publishes phone
    /// timings, so Low and Medium (the phone default) keep the plain distance fog.
    /// </summary>
    public static class Look
    {
        static Volume volume;
        static VolumeProfile profile;
        static VolumetricFogVolumeComponent fog;
        static Tonemapping tone;
        static Bloom bloom;
        static ColorAdjustments grade;
        static Vignette vignette;
        static int level = 1;

        public static UniversalRenderPipelineAsset Asset => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        public static bool Urp => Asset != null;

        /// <summary>0 = Low, 1 = Medium, 2 = High (Custom follows the shadow setting).</summary>
        public static int Level => Settings.Quality == QualityPreset.Custom ? Mathf.Clamp(Settings.Shadows, 0, 2) : (int)Settings.Quality;

        static void EnsureVolume()
        {
            if (volume != null) return;
            var go = new GameObject("PostVolume");
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            fog = profile.Add<VolumetricFogVolumeComponent>(true);
            tone = profile.Add<Tonemapping>(true);
            bloom = profile.Add<Bloom>(true);
            grade = profile.Add<ColorAdjustments>(true);
            vignette = profile.Add<Vignette>(true);
            volume.sharedProfile = profile;

            tone.mode.value = TonemappingMode.Neutral;
            bloom.threshold.value = 1.05f;
            bloom.intensity.value = 0.35f;
            bloom.scatter.value = 0.6f;
            grade.postExposure.value = 0.15f;
            grade.contrast.value = 8f;
            grade.saturation.value = 6f;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.value = 0.4f;

            fog.distance.value = 90f;
            fog.baseHeight.value = -3f;
            fog.maximumHeight.value = 22f;
            fog.density.value = 0.08f;
            fog.attenuationDistance.value = 160f;
            fog.enableMainLightContribution.value = true;
            fog.anisotropy.value = 0.6f;
            fog.scattering.value = 0.2f;
            fog.enableAdditionalLightsContribution.value = false;
        }

        /// <summary>Called after the camera exists and whenever settings change.</summary>
        public static void Apply(Camera cam, float renderScale, int shadows)
        {
            var a = Asset;
            if (a == null) return;
            EnsureVolume();
            level = Level;
            bool mobile = Application.isMobilePlatform;
            bool noVolumetric = System.Environment.GetEnvironmentVariable("OTUKEN_NO_VOLUMETRIC") == "1";

            a.renderScale = Mathf.Clamp(renderScale, 0.35f, 1f);
            a.shadowDistance = shadows == 0 ? 0f : (shadows == 1 ? 35f : 65f);
            a.shadowCascadeCount = (shadows == 2 && !mobile) ? 2 : 1;
            a.msaaSampleCount = level == 0 ? 1 : (level == 2 && !mobile ? 4 : 2);
            a.supportsHDR = level == 2;

            if (cam != null)
            {
                var cd = cam.GetUniversalAdditionalCameraData();
                cd.renderPostProcessing = level > 0;
                cd.renderShadows = shadows > 0;
            }

            bool vol = level == 2 && !noVolumetric;
            fog.enabled.value = vol;
            fog.maxSteps.value = mobile ? 24 : 48;
            fog.blurIterations.value = mobile ? 1 : 2;
            bloom.active = level == 2;
            vignette.active = level > 0;
        }

        /// <summary>Tints the light haze to the scene: blue night on the home screen, the map's sun in a match.</summary>
        public static void SetMood(bool menu, Color sun)
        {
            if (!Urp) return;
            EnsureVolume();
            if (menu)
            {
                fog.tint.value = new Color(0.55f, 0.65f, 0.85f);
                fog.density.value = 0.05f;
            }
            else
            {
                fog.tint.value = Color.Lerp(Color.white, sun, 0.5f);
                fog.density.value = 0.08f;
            }
        }
    }
}
