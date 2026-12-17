using System.Collections.Generic;
using MeshFracture;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Earth and stone chunks thrown out of a fresh crater, using the vendored MIT mesh-fracture library
    /// (Voronoi-fractured once at first use, then reused; cheap CPU ballistics, no physics bodies).
    /// Purely visual: chunks never touch gameplay, bots or collisions.
    /// </summary>
    public static class Debris
    {
        const int MaxBursts = 4;
        static FragmentResult[] baked;
        static Material outer, inner;
        static readonly List<GameObject> live = new List<GameObject>();

        public static void Burst(Vector3 at, float radius, Material stone)
        {
            if (Application.isBatchMode || radius < 0.6f) return;
            live.RemoveAll(g => g == null);
            if (live.Count >= MaxBursts) return;
            if (baked == null && !Bake()) return;
            if (outer == null)
            {
                outer = stone != null ? new Material(stone) : new Material(Prim.Lit(new Color(0.56f, 0.54f, 0.50f)));
                inner = new Material(Prim.Lit(new Color(0.33f, 0.27f, 0.20f))); // raw earth inside the chunks
            }

            int count = Mathf.Min(baked.Length, Mathf.Max(4, Mathf.RoundToInt(radius * 3f)));
            var frags = new FragmentResult[count];
            for (int i = 0; i < count; i++)
            {
                frags[i] = baked[i];
                frags[i].Centroid = baked[i].Centroid + at + Vector3.up * 0.3f;
            }

            var go = new GameObject("CraterDebris");
            var burst = go.AddComponent<FractureBurst>();
            burst.EnableTrails = false;
            burst.Lifetime = 2.6f;
            burst.DissolveDuration = 0.5f;
            burst.FloorY = at.y - 0.4f;
            burst.GravityVector = new Vector3(0f, -22f, 0f);
            burst.Initialize(frags, outer, inner, 5f + radius * 2f, 0f, null, Quaternion.identity);
            live.Add(go);
        }

        static bool Bake()
        {
            var probe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var src = probe.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(probe);
            if (src == null) return false;
            var rock = Object.Instantiate(src);
            var v = rock.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                var p = v[i];
                // Squash and roughen the ball so the chunks read as stone, not a cut sphere.
                float n = 1f + 0.18f * Mathf.Sin(p.x * 13f + p.z * 7f) * Mathf.Cos(p.y * 11f);
                v[i] = new Vector3(p.x * 0.8f, p.y * 0.55f, p.z * 0.8f) * n;
            }
            rock.vertices = v;
            rock.RecalculateNormals();
            rock.RecalculateBounds();
            baked = MeshFragmenter.Fragment(rock, 10, Vector3.zero);
            return baked != null && baked.Length > 0;
        }
    }
}
