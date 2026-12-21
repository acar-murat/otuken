using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken.Vfx
{
    /// <summary>
    /// Textures, meshes and materials built in code (no asset files), on URP's Particles/Unlit and Unlit
    /// shaders. Those shaders must be in the build: they are when any URP particle material is, otherwise add
    /// them to Graphics settings → Always Included Shaders (see README).
    /// </summary>
    public sealed class FxAssets
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), LegacyColor = Shader.PropertyToID("_Color");

        public readonly Texture2D Soft, Band, Scorch;
        public readonly Material AddSoft, AddBand, AddPlain, AlphaSoft, AlphaPlain, Solid, FlashWhite, FlashGold;
        public readonly Mesh Annulus, Disc, Cylinder, Hemisphere, Arc, Quad, Cube;
        public readonly bool Ok;

        public FxAssets()
        {
            Soft = RadialTexture(64, false);
            Scorch = RadialTexture(64, true);
            Band = BandTexture(64);

            var particles = FindShader("Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit", "Sprites/Default");
            var unlit = FindShader("Universal Render Pipeline/Unlit", "Unlit/Color", "Sprites/Default");
            Ok = particles != null && unlit != null;
            if (!Ok)
            {
                Debug.LogWarning("Otuken.Vfx: URP particle/unlit shaders not found; effects are disabled.");
                return;
            }
            AddSoft = Transparent(particles, Soft, true, true, "Fx Add Soft");
            AddBand = Transparent(particles, Band, true, false, "Fx Add Band");
            AddPlain = Transparent(particles, Texture2D.whiteTexture, true, false, "Fx Add Plain");
            AlphaSoft = Transparent(particles, Soft, false, true, "Fx Alpha Soft");
            AlphaPlain = Transparent(particles, Texture2D.whiteTexture, false, false, "Fx Alpha Plain");
            Solid = new Material(particles) { name = "Fx Solid" };
            Solid.SetTexture("_BaseMap", Texture2D.whiteTexture);
            FlashWhite = Overlay(particles, Color.white, "Fx Flash White");
            FlashGold = Overlay(particles, new Color(1f, 0.78f, 0.35f), "Fx Flash Gold");

            Annulus = MakeAnnulus(40, 0.86f);
            Disc = MakeDisc(40);
            Cylinder = MakeCylinder(8);
            Hemisphere = MakeHemisphere(32, 12);
            Arc = MakeArc(24, 0.55f, 140f);
            Quad = MakeQuad();
            Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        }

        public static void Tint(Renderer r, MaterialPropertyBlock mpb, Color c)
        {
            mpb.SetColor(BaseColor, c);
            mpb.SetColor(LegacyColor, c);
            r.SetPropertyBlock(mpb);
        }

        static Shader FindShader(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        /// <summary>URP Particles/Unlit set up by hand the way its inspector would (transparent, alpha or additive).</summary>
        static Material Transparent(Shader shader, Texture tex, bool additive, bool cameraFade, string name)
        {
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor(BaseColor, Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (cameraFade)
            {
                // 15.5.1: effects fade within 0.8-3.2 m of the camera so fights stay readable
                m.SetFloat("_CameraFadingEnabled", 1f);
                m.SetFloat("_CameraNearFadeDistance", FxMath.FadeNear);
                m.SetFloat("_CameraFarFadeDistance", FxMath.FadeFar);
                m.SetVector("_CameraFadeParams", new Vector4(FxMath.FadeNear, 1f / (FxMath.FadeFar - FxMath.FadeNear), 0f, 0f));
                m.EnableKeyword("_FADING_ON");
            }
            return m;
        }

        static Material Overlay(Shader shader, Color c, string name)
        {
            var m = Transparent(shader, Texture2D.whiteTexture, true, false, name);
            c.a = 0.75f;
            m.SetColor(BaseColor, c);
            m.SetColor(LegacyColor, c);
            m.renderQueue = (int)RenderQueue.Transparent + 10;
            return m;
        }

        // ---- textures ------------------------------------------------------------------------------------------

        /// <summary>The 64×64 soft sprite: alpha 1 → 0.55 at r 0.35 → 0 at the edge (15.1). Scorch is dark.</summary>
        static Texture2D RadialTexture(int n, bool dark)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = dark ? "Fx Scorch" : "Fx Soft" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = r < 0.35f ? Mathf.Lerp(1f, 0.55f, r / 0.35f) : Mathf.Lerp(0.55f, 0f, (r - 0.35f) / 0.65f);
                a = Mathf.Clamp01(a);
                byte v = dark ? (byte)20 : (byte)255;
                px[y * n + x] = new Color32(v, v, v, (byte)(a * (dark ? 200 : 255)));
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>A soft band across U for rings and arcs: bright edge, faded both sides.</summary>
        static Texture2D BandTexture(int n)
        {
            var t = new Texture2D(n, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Fx Band" };
            var px = new Color32[n * 2];
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                float a = Mathf.Clamp01(1f - Mathf.Abs(u - 0.6f) / 0.45f);
                a = a * a;
                px[x] = px[n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        // ---- meshes (all unit sized) ---------------------------------------------------------------------------

        static Mesh Finish(Mesh m, string name, List<Vector3> v, List<Vector2> uv, List<int> tri)
        {
            m.name = name;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat ring in XZ, outer radius 1, U runs inner → outer.</summary>
        static Mesh MakeAnnulus(int seg, float inner)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * inner); uv.Add(new Vector2(0f, i / (float)seg));
                v.Add(d); uv.Add(new Vector2(1f, i / (float)seg));
                if (i < seg)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
                }
            }
            return Finish(new Mesh(), "Fx Annulus", v, uv, tri);
        }

        static Mesh MakeDisc(int seg)
        {
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)));
                uv.Add(new Vector2(0.5f + Mathf.Sin(a) * 0.5f, 0.5f + Mathf.Cos(a) * 0.5f));
                if (i < seg) tri.AddRange(new[] { 0, i + 1, i + 2 });
            }
            return Finish(new Mesh(), "Fx Disc", v, uv, tri);
        }

        /// <summary>8-sided tube along +Z from 0 to 1, radius 1 (beams, pillars after rotation).</summary>
        static Mesh MakeCylinder(int sides)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                v.Add(new Vector3(x, y, 0f)); uv.Add(new Vector2(i / (float)sides, 0f));
                v.Add(new Vector3(x, y, 1f)); uv.Add(new Vector2(i / (float)sides, 1f));
                if (i < sides)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
                }
            }
            return Finish(new Mesh(), "Fx Tube", v, uv, tri);
        }

        static Mesh MakeHemisphere(int lon, int lat)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float phi = j * Mathf.PI * 0.5f / lat;   // 0 at the ground, π/2 at the top
                for (int i = 0; i <= lon; i++)
                {
                    float a = i * Mathf.PI * 2f / lon;
                    v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(phi), Mathf.Sin(phi), Mathf.Cos(a) * Mathf.Cos(phi)));
                    uv.Add(new Vector2(i / (float)lon, j / (float)lat));
                    if (i < lon && j < lat)
                    {
                        int b = j * (lon + 1) + i, n = b + lon + 1;
                        tri.AddRange(new[] { b, n, n + 1, b, n + 1, b + 1 });
                    }
                }
            }
            return Finish(new Mesh(), "Fx Dome", v, uv, tri);
        }

        /// <summary>A flat arc in XZ centred on +Z, spanning <paramref name="degrees"/>; U runs inner → outer.</summary>
        static Mesh MakeArc(int seg, float inner, float degrees)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float half = degrees * Mathf.Deg2Rad * 0.5f;
            for (int i = 0; i <= seg; i++)
            {
                float a = -half + 2f * half * i / seg;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * inner); uv.Add(new Vector2(0f, i / (float)seg));
                v.Add(d); uv.Add(new Vector2(1f, i / (float)seg));
                if (i < seg)
                {
                    int b = i * 2;
                    tri.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 });
                }
            }
            return Finish(new Mesh(), "Fx Arc", v, uv, tri);
        }

        static Mesh MakeQuad()
        {
            var v = new List<Vector3> { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            return Finish(new Mesh(), "Fx Quad", v, uv, new List<int> { 0, 1, 2, 0, 2, 3 });
        }
    }
}
