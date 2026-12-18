using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using Otuken.Core;
using UnityEngine;

namespace Otuken.World
{
    /// <summary>
    /// Hero models (<see cref="IModelLibrary"/>). Lookup order for a hero's ModelKey: the definition's ModelPrefab;
    /// a prefab at Resources/Otuken/Models/&lt;key&gt; (a .glb imported by glTFast in the editor); raw .glb bytes as a
    /// TextAsset at the same path (&lt;key&gt;.glb.bytes), loaded at run time with glTFast. With none of them the
    /// capsule rig stays. One glTF import per key is kept and instantiated for every hero that needs it.
    /// </summary>
    public sealed class ModelLibrary : IModelLibrary, IDisposable
    {
        public const string Folder = "Otuken/Models/";

        readonly MaterialCache _mats = new MaterialCache();
        readonly Dictionary<string, Task<GltfImport>> _imports = new Dictionary<string, Task<GltfImport>>();
        readonly Transform _shelf;   // parent of nothing visible; keeps loaded prefabs out of the scene root

        public ModelLibrary(Transform shelf = null) { _shelf = shelf; }

        public IHeroVisual SpawnHero(HeroDefinition hero, Transform parent, Color teamColor)
        {
            var go = new GameObject((hero != null ? hero.Key : "hero") + "_visual");
            go.transform.SetParent(parent != null ? parent : _shelf, false);
            var v = go.AddComponent<HeroVisual>();
            v.Init(this, hero, teamColor);
            return v;
        }

        internal GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(type);
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());   // visuals never collide; units own their capsules
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = _mats.Get(c);
            return go;
        }

        internal void RequestModel(HeroVisual v, HeroDefinition hero, int token)
        {
            string key = string.IsNullOrEmpty(hero.Stats.ModelKey) ? hero.Key : hero.Stats.ModelKey;
            var prefab = hero.ModelPrefab != null ? hero.ModelPrefab : Resources.Load<GameObject>(Folder + key);
            if (prefab != null)
            {
                v.OnModelReady(UnityEngine.Object.Instantiate(prefab).transform, token);
                return;
            }
            if (!_imports.TryGetValue(key, out var import))
            {
                var bytes = Resources.Load<TextAsset>(Folder + key + ".glb");
                if (bytes == null) return;   // no model: the rig stays
                import = LoadGlb(bytes.bytes, key);
                _imports[key] = import;
            }
            Instantiate(import, v, token);
        }

        static async Task<GltfImport> LoadGlb(byte[] bytes, string key)
        {
            var gltf = new GltfImport();
            var settings = new ImportSettings { AnimationMethod = AnimationMethod.Legacy };
            if (await gltf.LoadGltfBinary(bytes, new Uri("otuken://models/" + key + ".glb"), settings)) return gltf;
            Debug.LogWarning("Model " + key + " failed to load; using the placeholder rig.");
            gltf.Dispose();
            return null;
        }

        static async void Instantiate(Task<GltfImport> import, HeroVisual v, int token)
        {
            var gltf = await import;
            if (gltf == null || v == null || v.LoadToken != token) return;
            var holder = new GameObject("Model").transform;
            holder.SetParent(v.transform, false);
            if (await gltf.InstantiateMainSceneAsync(holder) && v != null) v.OnModelReady(holder, token);
            else if (holder != null) UnityEngine.Object.Destroy(holder.gameObject);
        }

        public void Dispose()
        {
            foreach (var t in _imports.Values)
                if (t.IsCompleted && t.Result != null) t.Result.Dispose();
            _imports.Clear();
            _mats.Dispose();
        }
    }
}
