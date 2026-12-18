using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Otuken.World
{
    /// <summary>
    /// Daylight for a match (SPEC 6.6): procedural sky, trilight ambient at 0.8, exponential fog, the map's sun
    /// colour at energy 1.15, filmic (ACES) tonemapping through a global URP volume. <see cref="SetDusk"/> blends to
    /// the home-screen dusk. Per-map skies are still open (SPEC 6.6.5 [DECIDE]); the map only changes the sun.
    /// </summary>
    public sealed class WorldLighting
    {
        static readonly Color SkyTop = new Color(0.22f, 0.42f, 0.72f), Horizon = new Color(0.78f, 0.74f, 0.62f),
            GroundHorizon = new Color(0.5f, 0.45f, 0.35f), GroundBottom = new Color(0.2f, 0.18f, 0.15f),
            Fog = new Color(0.72f, 0.7f, 0.62f), DuskSky = new Color(0.07f, 0.1f, 0.13f), DuskSun = new Color(0.62f, 0.72f, 1.0f),
            DuskFog = new Color(0.13f, 0.18f, 0.25f);
        const float SunEnergy = 1.15f, Ambient = 0.8f, FogDensity = 0.0035f;

        readonly Light _sun;
        readonly Color _sunColor;
        readonly Material _sky;
        readonly VolumeProfile _profile;
        readonly GameObject _volume;

        public Light Sun => _sun;

        public WorldLighting(Transform root, MapDef map)
        {
            _sunColor = new Color(map.SunR, map.SunG, map.SunB);
            var go = new GameObject("Sun");
            go.transform.SetParent(root, false);
            // Godot's sun at rotation (-48, -35, 0) shines along (0.384, -0.743, -0.548) in the shared X/Z numbers.
            go.transform.rotation = Quaternion.LookRotation(new Vector3(0.384f, -0.743f, -0.548f));
            _sun = go.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            RenderSettings.sun = _sun;

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                _sky = new Material(skyShader) { name = "OtukenSky" };
                _sky.SetColor("_SkyTint", Color.Lerp(SkyTop, Horizon, 0.35f));
                _sky.SetColor("_GroundColor", GroundHorizon);
                _sky.SetFloat("_AtmosphereThickness", 0.8f);
                _sky.SetFloat("_SunSize", 0.03f);
                RenderSettings.skybox = _sky;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;

            _volume = new GameObject("PostVolume");
            _volume.transform.SetParent(root, false);
            var vol = _volume.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = _profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            vol.sharedProfile = _profile;
            SetDusk(0f);
        }

        /// <summary>0 = match daylight, 1 = home-screen dusk (SPEC 6.6.4). The caller animates it over 1 s.</summary>
        public void SetDusk(float t)
        {
            t = Mathf.Clamp01(t);
            float amb = Mathf.Lerp(Ambient, 0.45f, t);
            RenderSettings.ambientSkyColor = Color.Lerp(SkyTop, DuskSky, t) * amb;
            RenderSettings.ambientEquatorColor = Color.Lerp(Horizon, DuskSky, t) * amb;
            RenderSettings.ambientGroundColor = Color.Lerp(GroundBottom, DuskSky * 0.5f, t) * amb;
            RenderSettings.fogColor = Color.Lerp(Fog, DuskFog, t);
            RenderSettings.fogDensity = FogDensity;
            _sun.color = Color.Lerp(_sunColor, DuskSun, t);
            _sun.intensity = Mathf.Lerp(SunEnergy, 0.3f, t);
            if (_sky != null) _sky.SetFloat("_Exposure", Mathf.Lerp(1.2f, 0.25f, t));
        }

        public void Dispose()
        {
            if (RenderSettings.skybox == _sky) RenderSettings.skybox = null;
            if (_sky != null) Object.Destroy(_sky);
            if (_profile == null) return;
            foreach (var c in _profile.components) Object.Destroy(c);
            Object.Destroy(_profile);
        }
    }
}
