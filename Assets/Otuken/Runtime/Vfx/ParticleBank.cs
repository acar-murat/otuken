using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken.Vfx
{
    /// <summary>
    /// A handful of shared world-space ParticleSystems built in code, one per particle look (sparks, glow,
    /// motes, smoke, flames, cubes). Effects emit into them with EmitParams, so a burst costs no GameObject and
    /// the particle buffers are the pool. Gravity per look follows SPEC 15.1.
    /// </summary>
    public sealed class ParticleBank
    {
        public enum Look { Sparks, Glow, Motes, Smoke, Flames, Cubes }

        readonly ParticleSystem[] _systems = new ParticleSystem[6];
        ParticleSystem.EmitParams _p;

        public ParticleBank(Transform parent, FxAssets a)
        {
            _systems[(int)Look.Sparks] = Make(parent, "Sparks", a.AddSoft, 1f, 3000, ParticleSystemRenderMode.Stretch, null, Shrink(), RampGradient(), 0f);
            _systems[(int)Look.Glow] = Make(parent, "Glow", a.AddSoft, 0f, 600, ParticleSystemRenderMode.Billboard, null, Grow(1.15f), RampGradient(), 0f);
            _systems[(int)Look.Motes] = Make(parent, "Motes", a.AddSoft, -0.04f, 3000, ParticleSystemRenderMode.Billboard, null, Shrink(), FadeInOut(), 0f);
            _systems[(int)Look.Smoke] = Make(parent, "Smoke", a.AlphaSoft, -0.03f, 1500, ParticleSystemRenderMode.Billboard, null, Grow(2.2f), FadeInOut(), 1.2f);
            _systems[(int)Look.Flames] = Make(parent, "Flames", a.AddSoft, -0.15f, 2000, ParticleSystemRenderMode.Billboard, null, Shrink(), RampGradient(), 0f);
            _systems[(int)Look.Cubes] = Make(parent, "Cubes", a.Solid, 1.22f, 1500, ParticleSystemRenderMode.Mesh, a.Cube, Shrink(), FadeOutLate(), 0f);
        }

        static ParticleSystem Make(Transform parent, string name, Material mat, float gravity, int max, ParticleSystemRenderMode mode,
            Mesh mesh, AnimationCurve size, Gradient colour, float drag)
        {
            var go = new GameObject("Fx " + name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, size);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = new ParticleSystem.MinMaxGradient(colour);
            if (drag > 0f)
            {
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.drag = drag;
                lv.limit = 50f;
            }
            if (mode == ParticleSystemRenderMode.Mesh)
            {
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;   // 15.5.3: effects cast no shadows
            r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.View;
            if (mode == ParticleSystemRenderMode.Stretch) { r.velocityScale = 0.04f; r.lengthScale = 1.5f; }
            if (mesh != null) r.mesh = mesh;
            ps.Play();
            return ps;
        }

        static AnimationCurve Shrink() => new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f));
        static AnimationCurve Grow(float to) => new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, to));

        /// <summary>15.1 colour ramp as a multiplier: full at birth to 18 %, darker by 55 %, gone at the end.</summary>
        static Gradient RampGradient()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.18f), new GradientColorKey(new Color(0.55f, 0.55f, 0.55f), 0.55f), new GradientColorKey(new Color(0.5f, 0.5f, 0.5f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static Gradient FadeInOut()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static Gradient FadeOutLate()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        public void Emit(Look look, Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            var ps = _systems[(int)look];
            if (ps == null) return;
            _p.position = position;
            _p.velocity = velocity;
            _p.startSize = size;
            _p.startLifetime = life;
            _p.startColor = color;
            _p.applyShapeToPosition = false;
            ps.Emit(_p, 1);
        }

        public void ClearAll()
        {
            foreach (var ps in _systems) if (ps != null) ps.Clear(false);
        }
    }
}
