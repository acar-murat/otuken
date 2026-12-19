using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Otuken.Core;

namespace Otuken.Settings
{
    /// <summary>Where <see cref="SettingsService"/> sends engine-level values. A seam so tests run without the engine.</summary>
    public interface ISettingsEngine
    {
        void Apply(GameSettings s, bool mobile, bool backgroundMuted);
        void SetMasterVolume(float volume);
    }

    /// <summary>
    /// The game's engine seam: frame rate, VSync, URP render scale and shadows (on a runtime copy of the active
    /// pipeline asset), window mode and the master volume. Never touches the global time scale.
    /// </summary>
    public sealed class UnitySettingsEngine : ISettingsEngine
    {
        UniversalRenderPipelineAsset _pipelineCopy;

        public void Apply(GameSettings s, bool mobile, bool backgroundMuted)
        {
            Application.targetFrameRate = SettingsRules.TargetFrameRate(s);
            QualitySettings.vSyncCount = !mobile && s.VSync ? 1 : 0;
            ApplyPipeline(s);
            if (!mobile) ApplyWindow(s);
            SetMasterVolume(backgroundMuted ? 0f : s.Volume);
        }

        public void SetMasterVolume(float volume) => AudioListener.volume = volume;

        void ApplyPipeline(GameSettings s)
        {
            // Work on a runtime copy so play mode never writes the project's URP assets. The copy starts from the
            // asset the platform's quality level picked (PC or Mobile, see ProjectSetup).
            var active = QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                         ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (active == null) return;
            if (active != _pipelineCopy)
            {
                if (_pipelineCopy != null) Object.Destroy(_pipelineCopy);
                _pipelineCopy = Object.Instantiate(active);
                _pipelineCopy.name = active.name + " (runtime)";
                QualitySettings.renderPipeline = _pipelineCopy;
            }
            _pipelineCopy.renderScale = SettingsRules.EffectiveRenderScale(s.RenderScale, Screen.height);
            int sh = SettingsRules.Clamp(s.Shadows, 0, 2);
            _pipelineCopy.shadowDistance = QualityPreset.ShadowDistance[sh];
            _pipelineCopy.shadowCascadeCount = QualityPreset.ShadowCascades[sh];
            _pipelineCopy.mainLightShadowmapResolution = QualityPreset.ShadowAtlas[sh];
            if (sh == 2) _pipelineCopy.cascade2Split = 0.33f;
        }

        static void ApplyWindow(GameSettings s)
        {
            var mode = s.WindowMode == 0 ? FullScreenMode.Windowed
                     : s.WindowMode == 2 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;
            if (mode == FullScreenMode.Windowed && SettingsRules.TryParseResolution(s.Resolution, out int w, out int h))
            {
                if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode) Screen.SetResolution(w, h, mode);
            }
            else if (Screen.fullScreenMode != mode)
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, mode);
            }
        }
    }
}
