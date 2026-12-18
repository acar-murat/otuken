using System.Collections.Generic;
using UnityEngine;

namespace Otuken.World
{
    /// <summary>
    /// Flat-colour URP Lit materials, one per colour, owned by whoever builds with them (the world, or the model
    /// library) and destroyed with it. URP Lit must be in the build (any material using it, or Always Included).
    /// </summary>
    public sealed class MaterialCache
    {
        readonly Dictionary<Color32, Material> _mats = new Dictionary<Color32, Material>();
        readonly List<Material> _owned = new List<Material>();
        readonly Shader _lit;
        Shader _unlit;

        public MaterialCache()
        {
            _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        public Material Get(Color c, float smoothness = 0.1f, float metallic = 0f)
        {
            var key = (Color32)c;
            if (smoothness > 0.11f || metallic > 0f) key.a = (byte)(255 - (int)(smoothness * 50) - (int)(metallic * 50));
            if (_mats.TryGetValue(key, out var m)) return m;
            m = new Material(_lit) { name = "W_" + ColorUtility.ToHtmlStringRGB(c), enableInstancing = true };
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            _mats[key] = m;
            return m;
        }

        /// <summary>A glowing material (fire, molten rock): own instance so emission can differ.</summary>
        public Material Emissive(Color c, float intensity)
        {
            var m = new Material(_lit) { name = "W_Glow" };
            SetColor(m, c);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * intensity);
            _owned.Add(m);
            return m;
        }

        /// <summary>Unlit material, e.g. the sky dome fallback or ground markings that should not shade.</summary>
        public Material Unlit(Color c)
        {
            _unlit ??= Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var m = new Material(_unlit) { name = "W_Unlit" };
            SetColor(m, c);
            _owned.Add(m);
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public void Dispose()
        {
            foreach (var m in _mats.Values) if (m != null) Object.Destroy(m);
            foreach (var m in _owned) if (m != null) Object.Destroy(m);
            _mats.Clear();
            _owned.Clear();
        }
    }
}
