using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken.Vfx
{
    /// <summary>How a pooled mesh effect animates over its life.</summary>
    public enum MeshAnim
    {
        Expand,     // ring/shockwave: radius r0 → r1 ease-out-expo, alpha × (1 − k²)
        Hold,       // zone fill, held ring, decal: constant, fades over the last 25 %
        Beam,       // thickness eases in (ease-out-back, 0.16 s), alpha falls with k²
        Pop,        // dome: ease-out-back pop-in over 0.25 s, holds, fades over the last 0.4 s
        Swing,      // melee arc: sweeps across in the first 35 % (ease-out-expo), then fades
    }

    /// <summary>
    /// A pool of mesh effects (rings, shockwaves, beams, pillars, domes, arcs, decals). Each instance is one
    /// GameObject reused forever; colour goes through a MaterialPropertyBlock. At most <see cref="Max"/> live
    /// at once; the oldest is recycled first.
    /// </summary>
    public sealed class MeshFxPool
    {
        public const int Max = 160;

        public sealed class Item
        {
            public GameObject Go;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MeshAnim Anim;
            public float Start, Life, R0, R1, Width, Length;
            public Color Color;
            public Transform Follow;
            public Vector3 Offset, Dir;
            public bool Active;
        }

        readonly List<Item> _items = new List<Item>();
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        readonly Transform _parent;

        public MeshFxPool(Transform parent) { _parent = parent; }

        public int ActiveCount
        {
            get { int n = 0; foreach (var i in _items) if (i.Active) n++; return n; }
        }

        public Item Spawn(Mesh mesh, Material mat, MeshAnim anim, Vector3 pos, Color color, float life, float now)
        {
            Item it = null;
            foreach (var i in _items) if (!i.Active) { it = i; break; }
            if (it == null && _items.Count < Max) it = Create();
            if (it == null)
            {
                it = _items[0];
                foreach (var i in _items) if (i.Start < it.Start) it = i;
            }
            it.Filter.sharedMesh = mesh;
            it.Renderer.sharedMaterial = mat;
            it.Anim = anim;
            it.Start = now;
            it.Life = Mathf.Max(0.05f, life);
            it.Color = color;
            it.Follow = null;
            it.Offset = Vector3.zero;
            it.Dir = Vector3.forward;
            it.R0 = it.R1 = 1f;
            it.Width = it.Length = 1f;
            it.Active = true;
            it.Go.transform.SetPositionAndRotation(pos, Quaternion.identity);
            it.Go.transform.localScale = Vector3.one;
            it.Go.SetActive(true);
            return it;
        }

        Item Create()
        {
            var go = new GameObject("Fx Mesh");
            go.transform.SetParent(_parent, false);
            var it = new Item { Go = go, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>() };
            it.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            it.Renderer.receiveShadows = false;
            it.Renderer.lightProbeUsage = LightProbeUsage.Off;
            it.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            _items.Add(it);
            return it;
        }

        public void Stop(Item it)
        {
            if (it == null || !it.Active) return;
            it.Active = false;
            it.Go.SetActive(false);
        }

        public void StopAll() { foreach (var i in _items) Stop(i); }

        public void Tick(float now)
        {
            foreach (var it in _items)
            {
                if (!it.Active) continue;
                float k = (now - it.Start) / it.Life;
                if (k >= 1f) { Stop(it); continue; }
                var t = it.Go.transform;
                if (it.Follow != null)
                {
                    if (!it.Follow.gameObject.activeInHierarchy) { Stop(it); continue; }
                    t.position = it.Follow.position + it.Offset;
                }
                float a = 1f;
                switch (it.Anim)
                {
                    case MeshAnim.Expand:
                    {
                        float r = Mathf.Lerp(it.R0, it.R1, FxMath.EaseOutExpo(k));
                        t.localScale = new Vector3(r, 1f, r);
                        a = FxMath.RingAlpha(k);
                        break;
                    }
                    case MeshAnim.Hold:
                        t.localScale = new Vector3(it.R1, 1f, it.R1);
                        a = k < 0.75f ? 1f : 1f - (k - 0.75f) / 0.25f;
                        break;
                    case MeshAnim.Beam:
                    {
                        float age = (now - it.Start);
                        float w = it.Width * FxMath.EaseOutBack(Mathf.Clamp01(age / 0.16f));
                        t.rotation = Quaternion.LookRotation(it.Dir.sqrMagnitude > 1e-6f ? it.Dir : Vector3.forward);
                        t.localScale = new Vector3(w, w, it.Length);
                        a = FxMath.BeamAlpha(k);
                        break;
                    }
                    case MeshAnim.Pop:
                    {
                        float age = now - it.Start;
                        float s = it.R1 * FxMath.EaseOutBack(Mathf.Clamp01(age / 0.25f));
                        t.localScale = new Vector3(s, s, s);
                        float left = it.Life - age;
                        a = left < 0.4f ? Mathf.Clamp01(left / 0.4f) : 1f;
                        break;
                    }
                    case MeshAnim.Swing:
                    {
                        float sweep = FxMath.EaseOutExpo(Mathf.Clamp01(k / 0.35f));
                        float yaw = Mathf.Atan2(it.Dir.x, it.Dir.z) * Mathf.Rad2Deg;
                        t.rotation = Quaternion.Euler(0f, yaw + Mathf.Lerp(-70f, 0f, sweep), 0f);
                        t.localScale = new Vector3(it.R1, 1f, it.R1);
                        a = k < 0.35f ? 1f : 1f - (k - 0.35f) / 0.65f;
                        break;
                    }
                }
                var c = it.Color;
                c.a *= a;
                FxAssets.Tint(it.Renderer, _mpb, c);
            }
        }
    }
}
