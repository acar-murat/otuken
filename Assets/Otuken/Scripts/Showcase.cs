using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken
{
    /// <summary>
    /// The home-screen Sun Dais hero stand: stepped stone platform, inlaid turquoise-and-gold sun top,
    /// six flickering fire braziers, four swaying wolf and Kut tree banners, stone back wall,
    /// hero intro flash, breathing/gesture idle life, and per-hero ambient motes.
    /// Ported from scripts/showcase.gd and scripts/showcase_pose.gd.
    /// </summary>
    public sealed class Showcase
    {
        struct BrazierFlame
        {
            public Transform Fire;
            public Light Light;
            public float Phase;
        }

        struct BannerCloth
        {
            public Transform Cloth;
            public float Phase;
        }

        struct Mote
        {
            public Transform T;
            public Vector3 Vel;
            public float Phase;
        }

        public Transform Root { get; private set; }
        public Transform HeroPivot { get; private set; }
        public Hero CurrentHero { get; private set; }

        Transform heroHolder;
        GlbAnimator heroAnim;
        Transform moteRoot;
        readonly List<BrazierFlame> flames = new List<BrazierFlame>();
        readonly List<BannerCloth> banners = new List<BannerCloth>();
        readonly List<Mote> motes = new List<Mote>();

        public float UserYaw;
        public float Zoom = 1.0f; // 0.72 .. 1.35
        float lastDragT = -10f, introT, gestureNext = 4f;

        public Showcase(Transform parent, Vector3 worldPos)
        {
            Root = new GameObject("SunDais").transform;
            if (parent != null) Root.SetParent(parent, false);
            Root.position = worldPos;
            BuildDais();
            HeroPivot = new GameObject("HeroPivot").transform;
            HeroPivot.SetParent(Root, false);
            HeroPivot.localPosition = new Vector3(0f, 0.065f, 0f);
        }

        void BuildDais()
        {
            var rockTex = Resources.Load<Texture2D>("Textures/rock_col");
            Material StoneMat(Color tint)
            {
                var m = new Material(Prim.Lit(tint));
                if (rockTex != null)
                {
                    m.mainTexture = rockTex;
                    m.mainTextureScale = new Vector2(2f, 2f);
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", rockTex);
                }
                return m;
            }

            Material TexMat(string resPath, Color fallback)
            {
                var tex = Resources.Load<Texture2D>(resPath);
                var m = new Material(Prim.Lit(tex != null ? Color.white : fallback));
                if (tex != null)
                {
                    m.mainTexture = tex;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                }
                if (m.HasProperty("_Cull")) m.SetInt("_Cull", (int)CullMode.Off);
                return m;
            }

            var stone = StoneMat(new Color(0.55f, 0.53f, 0.50f));
            var stoneDark = StoneMat(new Color(0.42f, 0.40f, 0.38f));
            var gold = Prim.Lit(new Color(0.78f, 0.60f, 0.27f));
            var bronze = Prim.Lit(new Color(0.42f, 0.26f, 0.14f));
            var poleMat = Prim.Lit(new Color(0.30f, 0.20f, 0.12f));

            // Three stepped stone rounds
            MakeRound(Root, 2.55f, 0.70f, -0.18f, stoneDark);
            MakeRound(Root, 2.10f, 0.12f, -0.06f, stone);
            MakeRound(Root, 1.70f, 0.12f, 0.06f, stone);

            // Turquoise & gold rhombus band around top step
            var band = Prim.Make(PrimitiveType.Cylinder, Root, new Vector3(0f, 0.005f, 0f), new Vector3(3.42f, 0.052f, 3.42f), new Color(0.16f, 0.58f, 0.56f));
            var bandMat = TexMat("Podium/band", new Color(0.16f, 0.58f, 0.56f));
            bandMat.mainTextureScale = new Vector2(4f, 1f);
            band.GetComponent<Renderer>().sharedMaterial = bandMat;

            // Inlaid Sun Dais top
            var top = Prim.Make(PrimitiveType.Quad, Root, new Vector3(0f, 0.064f, 0f), new Vector3(3.36f, 3.36f, 1f), Color.white, new Vector3(90f, 0f, 0f), shadows: false);
            var topMat = TexMat("Podium/dais_top", new Color(0.15f, 0.48f, 0.48f));
            if (topMat.HasProperty("_Cutoff")) topMat.SetFloat("_Cutoff", 0.35f);
            if (topMat.HasProperty("_AlphaClip")) topMat.SetFloat("_AlphaClip", 1f);
            topMat.EnableKeyword("_ALPHATEST_ON");
            topMat.renderQueue = (int)RenderQueue.AlphaTest;
            top.GetComponent<Renderer>().sharedMaterial = topMat;

            // Six braziers with flickering fire
            var pillarMat = TexMat("Podium/pillar", new Color(0.50f, 0.48f, 0.44f));
            float[] brazierAngles = { 62f, -62f, 112f, -112f, 158f, -158f };
            for (int i = 0; i < brazierAngles.Length; i++)
            {
                float a = brazierAngles[i] * Mathf.Deg2Rad;
                var p = new GameObject("Brazier_" + i).transform;
                p.SetParent(Root, false);
                p.localPosition = new Vector3(Mathf.Sin(a) * 3.05f, -0.3f, Mathf.Cos(a) * 3.05f);
                p.localRotation = Quaternion.Euler(0f, brazierAngles[i], 0f);

                Prim.Make(PrimitiveType.Cube, p, new Vector3(0f, 0.10f, 0f), new Vector3(0.56f, 0.20f, 0.56f), Color.white).GetComponent<Renderer>().sharedMaterial = stone;
                Prim.Make(PrimitiveType.Cube, p, new Vector3(0f, 0.70f, 0f), new Vector3(0.40f, 1.00f, 0.40f), Color.white).GetComponent<Renderer>().sharedMaterial = pillarMat;
                Prim.Make(PrimitiveType.Cube, p, new Vector3(0f, 1.24f, 0f), new Vector3(0.50f, 0.08f, 0.50f), Color.white).GetComponent<Renderer>().sharedMaterial = gold;
                Prim.Make(PrimitiveType.Cylinder, p, new Vector3(0f, 1.39f, 0f), new Vector3(0.64f, 0.11f, 0.64f), Color.white).GetComponent<Renderer>().sharedMaterial = bronze;

                var fire = new GameObject("Flame").transform;
                fire.SetParent(p, false);
                fire.localPosition = new Vector3(0f, 1.56f, 0f);
                Prim.Make(PrimitiveType.Sphere, fire, Vector3.zero, new Vector3(0.32f, 0.42f, 0.32f), new Color(1.0f, 0.55f, 0.12f), shadows: false);
                Prim.Make(PrimitiveType.Sphere, fire, new Vector3(0f, 0.14f, 0f), new Vector3(0.18f, 0.28f, 0.18f), new Color(1.0f, 0.88f, 0.45f), shadows: false);

                var lgo = new GameObject("FlameLight");
                lgo.transform.SetParent(p, false);
                lgo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
                var light = lgo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1.0f, 0.62f, 0.22f);
                light.range = 6.5f;
                light.intensity = 1.6f;
                light.shadows = LightShadows.None;

                flames.Add(new BrazierFlame { Fire = fire, Light = light, Phase = i * 1.37f });
            }

            // Four banners on spears (wolf & Kut tree)
            var wolfBannerMat = TexMat("Podium/banner_wolf", new Color(0.12f, 0.48f, 0.48f));
            var treeBannerMat = TexMat("Podium/banner_tree", new Color(0.48f, 0.15f, 0.12f));
            foreach (var bm in new[] { wolfBannerMat, treeBannerMat })
            {
                if (bm.HasProperty("_Cutoff")) bm.SetFloat("_Cutoff", 0.35f);
                if (bm.HasProperty("_AlphaClip")) bm.SetFloat("_AlphaClip", 1f);
                bm.EnableKeyword("_ALPHATEST_ON");
                bm.renderQueue = (int)RenderQueue.AlphaTest;
            }

            float[] bannerAngles = { 88f, -88f, 136f, -136f };
            for (int i = 0; i < bannerAngles.Length; i++)
            {
                float a = bannerAngles[i] * Mathf.Deg2Rad;
                var b = new GameObject("Banner_" + i).transform;
                b.SetParent(Root, false);
                b.localPosition = new Vector3(Mathf.Sin(a) * 3.75f, -0.3f, Mathf.Cos(a) * 3.75f);
                b.localRotation = Quaternion.Euler(0f, bannerAngles[i] + 180f, 0f);

                Prim.Make(PrimitiveType.Cylinder, b, new Vector3(0f, 1.6f, 0f), new Vector3(0.08f, 1.6f, 0.08f), Color.white).GetComponent<Renderer>().sharedMaterial = poleMat;
                Prim.Make(PrimitiveType.Sphere, b, new Vector3(0f, 3.28f, 0f), new Vector3(0.12f, 0.24f, 0.12f), Color.white).GetComponent<Renderer>().sharedMaterial = gold;
                Prim.Make(PrimitiveType.Cube, b, new Vector3(0f, 2.95f, 0f), new Vector3(0.82f, 0.04f, 0.04f), Color.white).GetComponent<Renderer>().sharedMaterial = gold;

                var cloth = Prim.Make(PrimitiveType.Quad, b, new Vector3(0f, 2.03f, 0.06f), new Vector3(0.72f, 1.80f, 1f), Color.white, shadows: false);
                cloth.GetComponent<Renderer>().sharedMaterial = (i % 2 == 0) ? wolfBannerMat : treeBannerMat;
                banners.Add(new BannerCloth { Cloth = cloth.transform, Phase = i * 1.3f });
            }

            // Curved low stone wall behind the dais
            var wallMat = StoneMat(new Color(0.62f, 0.60f, 0.56f));
            for (int k = 0; k < 13; k++)
            {
                float deg = 124f + k * 9.33f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 at = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 4.7f;
                Prim.Make(PrimitiveType.Cube, Root, at + new Vector3(0f, -0.05f, 0f), new Vector3(0.82f, 0.75f, 0.34f), Color.white, new Vector3(0f, deg, 0f)).GetComponent<Renderer>().sharedMaterial = wallMat;
                Prim.Make(PrimitiveType.Cube, Root, at + new Vector3(0f, 0.36f, 0f), new Vector3(0.88f, 0.10f, 0.42f), Color.white, new Vector3(0f, deg, 0f)).GetComponent<Renderer>().sharedMaterial = stone;
            }
        }

        static void MakeRound(Transform parent, float r, float h, float topY, Material mat)
        {
            var g = Prim.Make(PrimitiveType.Cylinder, parent, new Vector3(0f, topY - h * 0.5f, 0f), new Vector3(r * 2f, h * 0.5f, r * 2f), Color.white);
            g.GetComponent<Renderer>().sharedMaterial = mat;
        }

        public void SetHero(Hero h, bool playIntro = true)
        {
            if (h == null || h == CurrentHero) return;
            CurrentHero = h;
            if (heroHolder != null) Object.Destroy(heroHolder.gameObject);
            if (moteRoot != null) Object.Destroy(moteRoot.gameObject);
            motes.Clear();

            Kit k = HeroDb.KitFor(h);
            heroHolder = Unit.BuildHeroVisual(h, h.Side, k.Radius / HeroDb.M, HeroPivot, out heroAnim);
            // Face the camera (-Z in local Dais space)
            heroHolder.localRotation = Quaternion.Euler(0f, 180f, 0f);
            UserYaw = 0f;
            introT = playIntro ? 0.55f : 0f;
            gestureNext = 2.5f;
            if (playIntro) heroAnim?.PlayAttack();

            BuildHeroAmbience(h.Key);
        }

        void BuildHeroAmbience(string key)
        {
            Color col;
            int count = 12;
            float size = 0.06f;
            Vector3 vel = new Vector3(0f, 0.35f, 0f);
            switch (key)
            {
                case "erlik": col = new Color(0.08f, 0.06f, 0.10f); size = 0.18f; count = 14; break;
                case "umay": col = new Color(1.0f, 0.85f, 0.40f); size = 0.05f; vel = new Vector3(0f, 0.18f, 0f); break;
                case "albasti": col = new Color(1.0f, 0.28f, 0.18f); size = 0.05f; break;
                case "asena": col = new Color(0.95f, 0.97f, 1.0f); size = 0.045f; count = 16; vel = new Vector3(0.45f, -0.35f, 0f); break;
                case "tepegoz": col = new Color(0.55f, 0.45f, 0.32f); size = 0.12f; count = 8; break;
                case "sulmus": col = new Color(0.65f, 0.35f, 1.0f); size = 0.055f; break;
                default: return;
            }
            moteRoot = new GameObject("Ambience").transform;
            moteRoot.SetParent(HeroPivot, false);
            for (int i = 0; i < count; i++)
            {
                var g = Prim.Make(PrimitiveType.Sphere, moteRoot, Random.insideUnitSphere * 0.85f + new Vector3(0f, 0.9f, 0f), Vector3.one * size, col, shadows: false);
                motes.Add(new Mote { T = g.transform, Vel = vel, Phase = i * 0.7f });
            }
        }

        public void DragRotate(float deltaDeg)
        {
            UserYaw += deltaDeg;
            lastDragT = Time.unscaledTime;
        }

        public void AdjustZoom(float delta)
        {
            Zoom = Mathf.Clamp(Zoom - delta, 0.68f, 1.35f);
        }

        public void Tick(float dt, float time)
        {
            // Ease hero back toward the viewer a few seconds after dragging stops
            if (Time.unscaledTime - lastDragT > 3.2f)
                UserYaw = Mathf.LerpAngle(UserYaw, 0f, 1f - Mathf.Exp(-dt * 3.5f));

            if (introT > 0f)
            {
                introT = Mathf.Max(0f, introT - dt);
                float k = 1f - introT / 0.55f;
                HeroPivot.localPosition = new Vector3(0f, Mathf.Lerp(-0.35f, 0.065f, k * (2f - k)), 0f);
            }
            else
            {
                HeroPivot.localPosition = new Vector3(0f, 0.065f, 0f);
            }
            HeroPivot.localRotation = Quaternion.Euler(0f, UserYaw, 0f);

            // Periodic signature gesture on the stand
            gestureNext -= dt;
            if (gestureNext <= 0f)
            {
                gestureNext = Random.Range(5.5f, 9.0f);
                heroAnim?.PlayAttack();
            }

            if (heroAnim != null)
            {
                heroAnim.MoveBlend = 0f;
                heroAnim.Step(dt);
            }
            else if (heroHolder != null)
            {
                float breathe = 1f + Mathf.Sin(time * 2.1f) * 0.012f;
                heroHolder.localScale = new Vector3(HeroDb.M, HeroDb.M * breathe, HeroDb.M);
            }

            // Flicker brazier flames and lights (flare brighter during hero intro)
            float flare = introT > 0f ? 1.6f : 1.0f;
            for (int i = 0; i < flames.Count; i++)
            {
                var f = flames[i];
                float n = Mathf.Sin(time * 13f + f.Phase) * 0.14f + Mathf.Sin(time * 23f + f.Phase * 2f) * 0.08f;
                if (f.Fire != null) f.Fire.localScale = Vector3.one * ((1f + n) * flare);
                if (f.Light != null) f.Light.intensity = (1.55f + n * 1.4f) * flare;
            }

            // Wind sway on dais banners
            for (int i = 0; i < banners.Count; i++)
            {
                var b = banners[i];
                if (b.Cloth == null) continue;
                float sway = Mathf.Sin(time * 2.4f + b.Phase) * 5.5f;
                b.Cloth.localRotation = Quaternion.Euler(sway, sway * 0.4f, sway * 0.3f);
            }

            // Ambient motes around the hero
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                if (m.T == null) continue;
                Vector3 p = m.T.localPosition + m.Vel * dt;
                p.x += Mathf.Sin(time * 1.8f + m.Phase) * 0.12f * dt;
                if (p.y > 2.2f || p.y < 0.05f || Mathf.Abs(p.x) > 1.2f)
                    p = new Vector3(Mathf.Sin(m.Phase * 3.1f) * 0.55f, m.Vel.y >= 0f ? 0.12f : 1.85f, Mathf.Cos(m.Phase * 2.7f) * 0.55f);
                m.T.localPosition = p;
            }
        }
    }
}
