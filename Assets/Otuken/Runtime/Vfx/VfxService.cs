using System;
using System.Collections.Generic;
using Otuken.Core;
using UnityEngine;

namespace Otuken.Vfx
{
    /// <summary>
    /// Visual effects (SPEC 15) and confirmed-hit visuals (4.6): Gameplay's FxCues drawn with pooled primitives,
    /// per-hero ability recipes on the press (AbilityUsed), and on host-confirmed HitEvents the 80 ms hit flash on
    /// the hit unit's renderers, hit sparks and local hitstop (Animator.speed = 0, never the global time scale).
    /// Camera shake stays in Gameplay's CameraRig and the hurt vignette in UI: <see cref="Shake"/> and
    /// <see cref="HurtFlash"/> only forward through events for App to wire. Cosmetic only.
    /// </summary>
    public sealed class VfxService : MonoBehaviour, IVfxService
    {
        const float GroundLift = 0.12f;

        /// <summary>Raised by <see cref="Shake"/>: position, amount (trauma), radius. App forwards it to the CameraRig.</summary>
        public event Action<Vector3, float, float> ShakeRequested;
        /// <summary>Raised by <see cref="HurtFlash"/>; the HUD draws the vignette.</summary>
        public event Action<float> HurtFlashRequested;

        FxAssets _a;
        ParticleBank _bank;
        MeshFxPool _meshes;
        IMatchEvents _events;
        IMatchView _match;
        readonly System.Random _rng = new System.Random(1515);
        readonly List<Emitter> _emitters = new List<Emitter>();
        readonly List<Mover> _movers = new List<Mover>();
        readonly List<IUnit> _query = new List<IUnit>(16);
        readonly List<Renderer> _renderers = new List<Renderer>(16);
        readonly List<Animator> _animators = new List<Animator>(4);
        readonly Dictionary<int, Flash> _flashes = new Dictionary<int, Flash>();
        readonly Dictionary<Animator, Freeze> _frozen = new Dictionary<Animator, Freeze>();
        readonly List<int> _done = new List<int>();
        readonly List<Animator> _thawed = new List<Animator>();
        // same-frame cues per caster, so a hero recipe replaces Gameplay's generic burst instead of doubling it
        readonly List<(int unit, Primitive kind, MeshFxPool.Item item)> _frameCues = new List<(int, Primitive, MeshFxPool.Item)>();
        int _cueFrame = -1;

        sealed class Emitter
        {
            public Primitive Kind;
            public Transform Follow;
            public Vector3 Pos;
            public float Start, Life, Rate, Acc, Size, Radius;
            public Color Color;
        }

        sealed class Mover
        {
            public Vector3 From, To;
            public float Start, Life, Size, Core;
            public Color Color;
            public bool Comet;
            public MeshFxPool.Item Marker;
        }

        sealed class Flash { public List<Renderer> Renderers = new List<Renderer>(); public Material Overlay; public float Until; }
        struct Freeze { public float Until, Speed; }

        /// <summary>Builds the service under <paramref name="parent"/>, or on its own DontDestroyOnLoad object.</summary>
        public static VfxService Create(Transform parent = null)
        {
            var go = new GameObject("Otuken Vfx");
            if (parent != null) go.transform.SetParent(parent, false);
            else DontDestroyOnLoad(go);
            return go.AddComponent<VfxService>();
        }

        void Awake()
        {
            _a = new FxAssets();
            if (!_a.Ok) return;
            _bank = new ParticleBank(transform, _a);
            _meshes = new MeshFxPool(transform);
        }

        void OnDestroy()
        {
            Bind(null);
            ThawAll();
        }

        bool Ready => _a != null && _a.Ok;

        // ---- wiring --------------------------------------------------------------------------------------------

        public void Bind(IMatchEvents events)
        {
            if (_events != null)
            {
                _events.MatchStarted -= OnMatchStarted;
                _events.MatchEnded -= OnMatchEnded;
                _events.FxRequested -= Play;
                _events.Hit -= OnHit;
                _events.AbilityUsed -= OnAbility;
                _events.Healed -= OnHealed;
                _events.CraterDug -= OnCrater;
            }
            _events = events;
            if (_events == null) return;
            _events.MatchStarted += OnMatchStarted;
            _events.MatchEnded += OnMatchEnded;
            _events.FxRequested += Play;
            _events.Hit += OnHit;
            _events.AbilityUsed += OnAbility;
            _events.Healed += OnHealed;
            _events.CraterDug += OnCrater;
        }

        void OnMatchStarted(IMatchView m) { _match = m; ClearAll(); }
        void OnMatchEnded(IMatchView m, int winner) { ThawAll(); }

        public void ClearAll()
        {
            ThawAll();
            _emitters.Clear();
            _movers.Clear();
            _frameCues.Clear();
            _meshes?.StopAll();
            _bank?.ClearAll();
        }

        // ---- IVfxService ---------------------------------------------------------------------------------------

        public void Shake(Vector3 at, float amount, float radius) => ShakeRequested?.Invoke(at, amount, radius);

        public void HurtFlash(float amount) => HurtFlashRequested?.Invoke(amount);

        /// <summary>Draws one Gameplay cue (SPEC 15.3). Muzzle, swing and wall sparks arrive on the press frame.</summary>
        public void Play(FxCue cue)
        {
            if (!Ready || string.IsNullOrEmpty(cue.Id)) return;
            var c = cue.Color;
            if (c.a <= 0f) c.a = 1f;
            var caster = Unit(cue.UnitIndex);
            MeshFxPool.Item item = null;
            switch (cue.Id)
            {
                case FxIds.Muzzle: Glow(cue.Position, c, CueRecipes.MuzzleSize, CueRecipes.MuzzleLife, true); break;
                case FxIds.Swing:
                    Swing(cue.Position, Flat(cue.Target - cue.Position, caster), Mathf.Max(1f, cue.Size), c, CueRecipes.SwingLife);
                    break;
                case FxIds.Trail: Trail(cue, c, false); break;
                case FxIds.Comet: Trail(cue, c, true); break;
                case FxIds.Sparks:
                    Sparks(cue.Position, (cue.Target - cue.Position).normalized, c, CueRecipes.WallSparks, 4f);
                    Decal(cue.Position, 0.25f, 4f);
                    break;
                case FxIds.Hit:
                    Sparks(cue.Position, Vector3.up, c, 7, 4f);
                    Glow(cue.Position, c, 0.6f, 0.35f, false);
                    break;
                case FxIds.Death: Explosion(cue.Position + Vector3.up, c, CueRecipes.DeathShockwave, CueRecipes.DeathSparks, true); break;
                case FxIds.Spawn:
                    item = Pillar(cue.Position, c, Mathf.Max(0.3f, cue.Size * 0.3f), 2.5f, Mathf.Max(0.5f, cue.Duration), 16);
                    Ring(cue.Position, 0.2f, Mathf.Max(0.8f, cue.Size), c, 0.6f);
                    break;
                case FxIds.Capture: item = Ring(cue.Position, 0.5f, Mathf.Max(1f, cue.Size), c, Mathf.Max(0.6f, cue.Duration)); break;
                case FxIds.Ring:
                    if (cue.Duration > CueRecipes.HeldRingLife && caster != null) item = HeldRing(caster.Transform, Mathf.Max(0.6f, cue.Size), c, cue.Duration);
                    else item = Ring(cue.Position, cue.Size * 0.2f, Mathf.Max(0.5f, cue.Size), c, Mathf.Max(0.3f, cue.Duration));
                    break;
                case FxIds.Zone: FireZone(cue.Position, Mathf.Max(0.5f, cue.Size), c, Mathf.Max(0.5f, cue.Duration)); break;
                case FxIds.Shockwave: item = Shockwave(cue.Position, Mathf.Max(0.5f, cue.Size), c, 0.5f); break;
                case FxIds.Pillar: item = Pillar(cue.Position, c, Mathf.Clamp(cue.Size * 0.25f, 0.3f, 1.2f), 4f, Mathf.Max(0.6f, cue.Duration), 24); break;
                case FxIds.Smoke: Smoke(cue.Position, Mathf.Max(0.4f, cue.Size), Color.Lerp(c, new Color(0.35f, 0.35f, 0.35f, c.a), 0.5f), 14); break;
                case FxIds.Beam:
                {
                    var to = cue.Target;
                    if ((to - cue.Position).sqrMagnitude < 0.01f && caster != null) to = cue.Position + caster.AimDirection * Mathf.Max(2f, cue.Size * 4f);
                    item = Beam(cue.Position, to, Mathf.Clamp(cue.Size, 0.04f, 0.4f), c, Mathf.Max(0.2f, cue.Duration));
                    break;
                }
                case FxIds.Crater: Dirt(cue.Position, Mathf.Max(0.5f, cue.Size)); break;
                default: Glow(cue.Position, c, Mathf.Max(0.5f, cue.Size), 0.35f, false); break;
            }
            if (item != null && cue.UnitIndex >= 0)
            {
                if (_cueFrame != Time.frameCount) { _frameCues.Clear(); _cueFrame = Time.frameCount; }
                _frameCues.Add((cue.UnitIndex, CueRecipes.PrimitiveOf(cue.Id), item));
            }
        }

        // ---- per-hero recipes on the press ---------------------------------------------------------------------

        void OnAbility(AbilityReport r)
        {
            if (!Ready) return;
            var u = Unit(r.UnitIndex);
            if (u == null) return;
            PlayRecipe(u, r.Slot);
        }

        /// <summary>Plays a hero's recipe for a slot from <paramref name="caster"/> (SPEC 15.4).</summary>
        public void PlayRecipe(IUnit caster, AbilitySlot slot)
        {
            if (!Ready || caster == null) return;
            var layers = HeroRecipes.For(caster.State.HeroKey, slot);
            if (layers.Count == 0) return;
            if (_cueFrame == Time.frameCount)
            {
                for (int i = 0; i < layers.Count; i++)
                {
                    if (!CueRecipes.Mergeable(layers[i].Kind)) continue;
                    for (int j = _frameCues.Count - 1; j >= 0; j--)
                        if (_frameCues[j].unit == caster.Index && _frameCues[j].kind == layers[i].Kind)
                        {
                            _meshes.Stop(_frameCues[j].item);
                            _frameCues.RemoveAt(j);
                        }
                }
            }
            var hero = ToColor(HitFeedback.HeroColor(caster.State.HeroKey));
            for (int i = 0; i < layers.Count; i++) PlayLayer(layers[i], caster, hero);
        }

        void PlayLayer(FxLayer l, IUnit caster, Color heroColor)
        {
            var color = l.From == ColorFrom.Hero ? heroColor : ToColor(l.Color);
            switch (l.At)
            {
                case Anchor.Foes:
                case Anchor.Allies:
                {
                    var q = _match?.Units;
                    if (q == null) return;
                    if (l.At == Anchor.Foes) q.FoesIn(caster, caster.Position, l.Range, _query);
                    else q.AlliesIn(caster, caster.Position, l.Range, _query);
                    if (l.Kind == Primitive.Glow && l.At == Anchor.Foes && l.Range > 0f && caster.State.HeroKey == "asena")
                        FilterAhead(caster, 0.6f);   // Sirius blinds those in front
                    for (int i = 0; i < _query.Count; i++) Draw(l, _query[i], _query[i].Position, color, caster);
                    return;
                }
                case Anchor.TargetFoe:
                case Anchor.TargetAlly:
                {
                    var t = _match?.Units?.Pick(caster, l.At == Anchor.TargetFoe, l.Range, 0.35f, false);
                    if (t != null) Draw(l, t, t.Position, color, caster);
                    return;
                }
                default:
                    Draw(l, caster, AnchorPos(l.At, caster), color, caster);
                    return;
            }
        }

        void FilterAhead(IUnit caster, float minDot)
        {
            var f = Flat(caster.AimDirection, caster);
            for (int i = _query.Count - 1; i >= 0; i--)
            {
                var d = _query[i].Position - caster.Position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f && Vector3.Dot(d.normalized, f) < minDot) _query.RemoveAt(i);
            }
        }

        static Vector3 AnchorPos(Anchor a, IUnit u)
        {
            switch (a)
            {
                case Anchor.CasterChest: return u.Chest;
                case Anchor.CasterEye: return u.Eye;
                case Anchor.CasterFront: return u.Chest + Flat(u.AimDirection, u) * 1.2f;
                case Anchor.AboveHead: return u.Position + Vector3.up * 2.4f;
                default: return u.Position;
            }
        }

        void Draw(FxLayer l, IUnit on, Vector3 pos, Color c, IUnit caster)
        {
            bool unitAnchor = l.At == Anchor.Foes || l.At == Anchor.Allies || l.At == Anchor.TargetFoe || l.At == Anchor.TargetAlly;
            Transform follow = l.Attach ? on.Transform : null;
            Vector3 aim = caster.AimDirection;
            switch (l.Kind)
            {
                case Primitive.Glow:
                    if (unitAnchor) pos = on.Position + Vector3.up * 2.2f;
                    if (follow != null) Attached(Primitive.Glow, follow, pos - on.Position, l.Size, 0f, l.Life, 8f, c);
                    else Glow(pos, c, l.Size, l.Life, false);
                    break;
                case Primitive.Muzzle: Glow(pos, c, l.Size, l.Life, true); break;
                case Primitive.Sparks: Sparks(unitAnchor ? on.Chest : pos, l.Range > 0f ? aim : Vector3.up, c, Math.Max(1, l.Count), l.Range > 0f ? 7f : 4f); break;
                case Primitive.Smoke: Smoke(unitAnchor ? on.Chest : pos, l.Size, c, Math.Max(4, l.Count)); break;
                case Primitive.Shockwave: Shockwave(pos, l.Size, c, l.Life); break;
                case Primitive.Ring: Ring(pos, l.Size * 0.1f, l.Size, c, l.Life); break;
                case Primitive.Beam: Beam(pos, pos + aim * l.Range, l.Size, c, l.Life); break;
                case Primitive.Pillar: Pillar(pos, c, l.Size, 4f, l.Life, l.Count); break;
                case Primitive.Dome: Dome(pos, l.Size, c, l.Life, follow); break;
                case Primitive.FireZone: FireZone(pos, l.Size, c, l.Life); break;
                case Primitive.Motes: Attached(Primitive.Motes, follow, pos, l.Size, l.Size, l.Life, 10f, c); break;
                case Primitive.Cone: Cone(pos, aim, l.Range, c, Math.Max(8, l.Count), l.Life, l.Size); break;
                case Primitive.Aura: Attached(Primitive.Aura, on.Transform, Vector3.zero, 0.12f, l.Size, l.Life, Math.Max(6, l.Count), c); break;
                case Primitive.Trail: Attached(Primitive.Trail, on.Transform, Vector3.zero, 0.18f, l.Size, l.Life, Math.Max(6, l.Count), c); break;
                case Primitive.Swing: Swing(pos, Flat(aim, caster), l.Size, c, l.Life); break;
                case Primitive.Burst: Burst(pos, c, Math.Max(4, l.Count)); break;
                case Primitive.Dirt: Dirt(pos, l.Size); break;
                case Primitive.Decal: Decal(pos, l.Size, l.Life); break;
                case Primitive.Explosion: Explosion(pos, c, l.Size, Math.Max(10, l.Count), false); break;
            }
        }

        // ---- confirmed hits ------------------------------------------------------------------------------------

        void OnHit(HitEvent e)
        {
            if (!Ready) return;
            var v = HitFeedback.For(e);
            var target = Unit(e.TargetIndex);
            var at = new Vector3(e.X, e.Y, e.Z);
            if (v.Flash && target != null) StartFlash(target, v.FlashColor.Equals(FxPalette.Gold), v.FlashTime);
            if (v.Sparks > 0)
            {
                var src = Unit(e.SourceIndex);
                var col = v.SparksInAttackerColor && src != null ? ToColor(HitFeedback.HeroColor(src.State.HeroKey)) : ToColor(v.SparkColor);
                Sparks(at, Vector3.up, col, v.Sparks, 4f);
                if (v.SparksInAttackerColor) Glow(at, col, 0.5f, 0.3f, false);
                if (v.ShieldRing && target != null && src != null)
                {
                    var toward = src.Position - target.Position; toward.y = 0f;
                    var front = target.Chest + (toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward) * 0.7f;
                    var ring = Ring(front, 0.1f, 0.5f, ToColor(FxPalette.Bone), 0.3f);
                    if (ring != null) ring.Go.transform.rotation = Quaternion.LookRotation(Vector3.up, toward.sqrMagnitude > 0.01f ? toward : Vector3.forward);
                }
            }
            if (v.Hitstop > 0f)
            {
                FreezeUnit(target, v.Hitstop);
                FreezeUnit(Unit(e.SourceIndex), v.Hitstop);
            }
        }

        void OnHealed(HealReport r)
        {
            if (!Ready || r.Amount < 15f) return;
            var u = Unit(r.TargetIndex);
            if (u == null) return;
            var life = ToColor(FxPalette.Life);
            Attached(Primitive.Aura, u.Transform, Vector3.zero, 0.12f, 0.6f, 0.8f, 14f, life);   // heal glow
        }

        void OnCrater(CraterInfo c)
        {
            if (!Ready) return;
            float y = _match?.World != null ? _match.World.GroundHeight(c.X, c.Z) : 0f;
            Dirt(new Vector3(c.X, y, c.Z), c.RadiusFlat);
        }

        /// <summary>One additive overlay per character for <paramref name="seconds"/> (white body, gold headshot).</summary>
        void StartFlash(IUnit u, bool gold, float seconds)
        {
            if (u.Transform == null) return;
            var overlay = gold ? _a.FlashGold : _a.FlashWhite;
            float until = Time.unscaledTime + seconds;
            if (_flashes.TryGetValue(u.Index, out var f) && f.Renderers.Count > 0)
            {
                f.Until = until;   // restart, never stack
                if (f.Overlay != overlay) { SwapOverlay(f, overlay); }
                return;
            }
            if (f == null) { f = new Flash(); _flashes[u.Index] = f; }
            f.Renderers.Clear();
            f.Overlay = overlay;
            f.Until = until;
            u.Transform.GetComponentsInChildren(false, _renderers);
            foreach (var r in _renderers)
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled) continue;
                var mats = r.sharedMaterials;
                var next = new Material[mats.Length + 1];
                Array.Copy(mats, next, mats.Length);
                next[mats.Length] = overlay;
                r.sharedMaterials = next;
                f.Renderers.Add(r);
            }
        }

        static void SwapOverlay(Flash f, Material overlay)
        {
            foreach (var r in f.Renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] == f.Overlay) mats[i] = overlay;
                r.sharedMaterials = mats;
            }
            f.Overlay = overlay;
        }

        /// <summary>Removes only the overlay, so material changes made meanwhile (ghost, disguise) survive.</summary>
        static void EndFlash(Flash f)
        {
            foreach (var r in f.Renderers)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                int keep = 0;
                foreach (var m in mats) if (m != f.Overlay) keep++;
                if (keep == mats.Length) continue;
                var next = new Material[keep];
                int j = 0;
                foreach (var m in mats) if (m != f.Overlay) next[j++] = m;
                r.sharedMaterials = next;
            }
            f.Renderers.Clear();
        }

        /// <summary>Local hitstop: the unit's Animators pause; the simulation and global time never do.</summary>
        void FreezeUnit(IUnit u, float seconds)
        {
            if (u == null || u.Transform == null) return;
            u.Transform.GetComponentsInChildren(false, _animators);
            float until = Time.unscaledTime + seconds;
            foreach (var an in _animators)
            {
                if (_frozen.TryGetValue(an, out var fz)) { fz.Until = Mathf.Max(fz.Until, until); _frozen[an] = fz; continue; }
                _frozen[an] = new Freeze { Until = until, Speed = an.speed };
                an.speed = 0f;
            }
        }

        void ThawAll()
        {
            foreach (var kv in _frozen) if (kv.Key != null) kv.Key.speed = kv.Value.Speed;
            _frozen.Clear();
            foreach (var kv in _flashes) EndFlash(kv.Value);
        }

        // ---- primitives ----------------------------------------------------------------------------------------

        void Glow(Vector3 pos, Color c, float size, float life, bool muzzle)
        {
            // 15.5.1 glows are capped: size min(s × 0.6, 1.6), alpha × 0.3 (a small muzzle flash stays bright)
            float s = muzzle ? size : FxMath.GlowSize(size) * 2f;
            var col = c; col.a *= muzzle ? 0.9f : FxMath.GlowAlpha * 2f;
            _bank.Emit(ParticleBank.Look.Glow, pos, Vector3.zero, s, Mathf.Max(0.05f, life), col);
        }

        void Sparks(Vector3 pos, Vector3 dir, Color c, int n, float speed)
        {
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
            var hot = Color.Lerp(c, Color.white, 0.25f);
            hot.a = FxMath.RampAlpha;
            for (int i = 0; i < n; i++)
            {
                var v = Spread(dir.normalized, 35f) * speed * (0.6f + 0.8f * R());
                _bank.Emit(ParticleBank.Look.Sparks, pos, v, 0.09f * (0.8f + 0.5f * R()), 0.6f * (0.7f + 0.6f * R()), hot);
            }
        }

        void Smoke(Vector3 pos, float radius, Color c, int n)
        {
            var col = c; col.a = FxMath.SmokeAlpha;
            for (int i = 0; i < n; i++)
            {
                var p = pos + UnityEngine.Random.insideUnitSphere * radius * 0.6f;
                var v = new Vector3(R() - 0.5f, 0.4f + 0.6f * R(), R() - 0.5f) * 0.8f;
                _bank.Emit(ParticleBank.Look.Smoke, p, v, radius * (0.7f + 0.6f * R()), 1.4f * (0.8f + 0.4f * R()), col);
            }
        }

        void Burst(Vector3 pos, Color c, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var v = new Vector3((R() - 0.5f) * 5f, 3f + 4f * R(), (R() - 0.5f) * 5f);
                _bank.Emit(ParticleBank.Look.Cubes, pos + Vector3.up * 0.1f, v, 0.12f, 0.55f, c);
            }
        }

        void Cone(Vector3 pos, Vector3 dir, float range, Color c, int n, float life, float size)
        {
            for (int i = 0; i < n; i++)
            {
                var v = Spread(dir.normalized, 25f) * (range / Mathf.Max(0.2f, life)) * (0.5f + 0.5f * R());
                var col = c; col.a = 0.8f;
                _bank.Emit(ParticleBank.Look.Motes, pos, v, size * (0.6f + 0.6f * R()), life, col);
            }
        }

        MeshFxPool.Item Ring(Vector3 pos, float r0, float r1, Color c, float life)
        {
            var it = _meshes.Spawn(_a.Annulus, _a.AddBand, MeshAnim.Expand, Ground(pos), Color.Lerp(c, Color.white, 0.25f), life, Time.time);
            it.R0 = Mathf.Max(0.05f, r0); it.R1 = r1;
            return it;
        }

        MeshFxPool.Item HeldRing(Transform follow, float r, Color c, float life)
        {
            var it = _meshes.Spawn(_a.Annulus, _a.AddBand, MeshAnim.Hold, follow.position + Vector3.up * GroundLift, c, life, Time.time);
            it.R1 = r; it.Follow = follow; it.Offset = Vector3.up * GroundLift;
            return it;
        }

        MeshFxPool.Item Shockwave(Vector3 pos, float r, Color c, float life)
        {
            var ring = Ring(pos, 0.1f, r, c, life);
            var fill = _meshes.Spawn(_a.Disc, _a.AddSoft, MeshAnim.Expand, Ground(pos), new Color(c.r, c.g, c.b, 0.15f), life * 0.8f, Time.time);
            fill.R0 = 0.1f; fill.R1 = r;
            return ring;
        }

        MeshFxPool.Item Beam(Vector3 a, Vector3 b, float width, Color c, float life)
        {
            var it = _meshes.Spawn(_a.Cylinder, _a.AddPlain, MeshAnim.Beam, a, new Color(c.r, c.g, c.b, 0.85f), life, Time.time);
            it.Dir = b - a; it.Length = Mathf.Max(0.05f, it.Dir.magnitude); it.Width = Mathf.Max(0.03f, width);
            return it;
        }

        MeshFxPool.Item Pillar(Vector3 pos, Color c, float radius, float height, float life, int motes)
        {
            var it = Beam(Ground(pos), Ground(pos) + Vector3.up * height, radius, c, life);
            if (motes > 0) Attached(Primitive.Motes, null, pos, 0.12f, radius * 1.4f, life, motes / Mathf.Max(0.3f, life), c);
            return it;
        }

        void Dome(Vector3 pos, float r, Color c, float life, Transform follow)
        {
            var it = _meshes.Spawn(_a.Hemisphere, _a.AlphaPlain, MeshAnim.Pop, pos, new Color(c.r, c.g, c.b, 0.22f), life, Time.time);
            it.R1 = r;
            if (follow != null) { it.Follow = follow; it.Offset = Vector3.zero; }
            Shockwave(pos, r, c, 0.5f);
        }

        void FireZone(Vector3 pos, float r, Color c, float life)
        {
            Shockwave(pos, r, c, 0.5f);
            var fill = _meshes.Spawn(_a.Disc, _a.AddSoft, MeshAnim.Hold, Ground(pos), new Color(c.r, c.g, c.b, 0.12f), life, Time.time);
            fill.R1 = r;
            var edge = _meshes.Spawn(_a.Annulus, _a.AddBand, MeshAnim.Hold, Ground(pos), new Color(c.r, c.g, c.b, 0.5f), life, Time.time);
            edge.R1 = r;
            const float flameLife = 0.8f;
            Attached(Primitive.FireZone, null, pos, 0.5f, r, life, FxMath.FlameCount(r) / flameLife, c);
        }

        void Swing(Vector3 pos, Vector3 dir, float range, Color c, float life)
        {
            var it = _meshes.Spawn(_a.Arc, _a.AddBand, MeshAnim.Swing, pos, Color.Lerp(c, Color.white, 0.3f), Mathf.Max(0.1f, life), Time.time);
            it.Dir = dir; it.R1 = range;
        }

        void Decal(Vector3 pos, float r, float life)
        {
            float y = _match?.World != null ? _match.World.GroundHeight(pos.x, pos.z) + 0.03f : pos.y;
            var it = _meshes.Spawn(_a.Quad, _a.AlphaSoft, MeshAnim.Hold, new Vector3(pos.x, y, pos.z), new Color(0.05f, 0.04f, 0.03f, 0.55f), life, Time.time);
            it.R1 = r;
        }

        void Dirt(Vector3 pos, float r)
        {
            Burst(pos, ToColor(FxPalette.Dirt), FxMath.DirtCount(r));
            Ring(pos, r * 0.3f, r * 1.3f, ToColor(FxPalette.DirtRing), 0.6f);
            Decal(pos, r, 8f);
        }

        void Explosion(Vector3 pos, Color c, float r, int sparks, bool greySmoke)
        {
            Glow(pos, c, greySmoke ? CueRecipes.DeathGlow : r, 0.45f, false);
            Sparks(pos, Vector3.up, c, sparks, 6f);
            Smoke(pos, Mathf.Max(0.8f, r * 0.5f), greySmoke ? ToColor(FxPalette.GreySmoke) : ToColor(FxPalette.DarkSmoke), 14);
            Shockwave(pos - Vector3.up, r, c, 0.5f);
        }

        void Trail(FxCue cue, Color c, bool comet)
        {
            var from = cue.Position;
            var to = cue.Target;
            var world = _match?.World;
            if (!comet && world != null)
            {
                // the shot stops at the first wall or hill, so does its trail
                var d = to - from;
                if (d.sqrMagnitude > 0.01f && world.Raycast(from, d.normalized, d.magnitude, out var hit, out _))
                    to = hit;
            }
            var m = new Mover
            {
                From = from, To = to, Start = Time.time, Life = Mathf.Max(0.05f, cue.Duration * (comet ? 1f : Mathf.Clamp01((to - from).magnitude / Mathf.Max(0.01f, (cue.Target - from).magnitude)))),
                Size = Mathf.Max(0.08f, cue.Size), Color = c, Comet = comet, Core = comet ? CueRecipes.CometCore : Mathf.Max(0.2f, cue.Size * 2f),
            };
            if (comet) m.Marker = HoldMarker(to, Mathf.Max(1f, cue.Size), c, m.Life);
            _movers.Add(m);
        }

        MeshFxPool.Item HoldMarker(Vector3 pos, float r, Color c, float life)
        {
            var it = _meshes.Spawn(_a.Annulus, _a.AddBand, MeshAnim.Hold, Ground(pos), new Color(c.r, c.g, c.b, 0.8f), life, Time.time);
            it.R1 = r;
            return it;
        }

        void Attached(Primitive kind, Transform follow, Vector3 pos, float size, float radius, float life, float rate, Color c)
        {
            _emitters.Add(new Emitter
            {
                Kind = kind, Follow = follow, Pos = pos, Start = Time.time, Life = Mathf.Max(0.05f, life),
                Rate = rate, Size = size, Radius = radius, Color = c,
            });
        }

        // ---- per frame -----------------------------------------------------------------------------------------

        void Update()
        {
            float uNow = Time.unscaledTime;
            if (_flashes.Count > 0)
            {
                _done.Clear();
                foreach (var kv in _flashes) if (kv.Value.Renderers.Count > 0 && uNow >= kv.Value.Until) _done.Add(kv.Key);
                foreach (var k in _done) EndFlash(_flashes[k]);
            }
            if (_frozen.Count > 0)
            {
                _thawed.Clear();
                foreach (var kv in _frozen) if (kv.Key == null || uNow >= kv.Value.Until) _thawed.Add(kv.Key);
                foreach (var an in _thawed)
                {
                    if (an != null) an.speed = _frozen[an].Speed;
                    _frozen.Remove(an);
                }
            }
            if (!Ready) return;

            float now = Time.time, dt = Time.deltaTime;
            _meshes.Tick(now);

            for (int i = _emitters.Count - 1; i >= 0; i--)
            {
                var e = _emitters[i];
                bool followGone = e.Follow == null && e.Kind == Primitive.Aura;
                if (now - e.Start >= e.Life || followGone) { _emitters.RemoveAt(i); continue; }
                Vector3 basePos = e.Follow != null ? e.Follow.position + e.Pos : e.Pos;
                e.Acc += e.Rate * dt;
                while (e.Acc >= 1f)
                {
                    e.Acc -= 1f;
                    EmitOne(e, basePos);
                }
            }

            for (int i = _movers.Count - 1; i >= 0; i--)
            {
                var m = _movers[i];
                float k = (now - m.Start) / m.Life;
                var p = Vector3.Lerp(m.From, m.To, Mathf.Clamp01(k));
                var col = m.Color; col.a = 0.7f;
                _bank.Emit(ParticleBank.Look.Motes, p, Vector3.zero, m.Size, m.Comet ? 0.6f : 0.25f, col);
                _bank.Emit(ParticleBank.Look.Glow, p, Vector3.zero, m.Core, Mathf.Max(dt * 1.5f, 0.03f), new Color(col.r, col.g, col.b, 0.5f));
                if (k < 1f) continue;
                _movers.RemoveAt(i);
                if (m.Comet)
                {
                    _meshes.Stop(m.Marker);
                    Dirt(m.To, CueRecipes.CometDirt);
                    Glow(m.To + Vector3.up, m.Color, CueRecipes.CometGlow, 0.5f, false);
                    Sparks(m.To, Vector3.up, m.Color, CueRecipes.CometSparks, 7f);
                    Smoke(m.To + Vector3.up, 2f, ToColor(FxPalette.DarkSmoke), 18);
                }
            }
        }

        void EmitOne(Emitter e, Vector3 at)
        {
            var c = e.Color;
            switch (e.Kind)
            {
                case Primitive.Aura:
                {
                    // ring around the hero, rising motes
                    float a = R() * Mathf.PI * 2f;
                    var p = at + new Vector3(Mathf.Sin(a) * e.Radius, 0.1f, Mathf.Cos(a) * e.Radius);
                    c.a = 0.8f;
                    _bank.Emit(ParticleBank.Look.Motes, p, Vector3.up * (0.8f + 0.6f * R()), e.Size, 0.9f, c);
                    break;
                }
                case Primitive.Trail:
                case Primitive.Motes:
                {
                    var p = at + new Vector3((R() - 0.5f) * e.Radius, 0.1f + R() * 0.4f, (R() - 0.5f) * e.Radius);
                    c.a = 0.75f;
                    _bank.Emit(ParticleBank.Look.Motes, p, Vector3.up * (0.3f + 0.5f * R()), e.Size, e.Kind == Primitive.Trail ? 1.4f : 1.1f, c);
                    break;
                }
                case Primitive.FireZone:
                {
                    float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R()) * e.Radius;
                    var p = at + new Vector3(Mathf.Sin(a) * d, 0.05f, Mathf.Cos(a) * d);
                    var hot = Color.Lerp(c, Color.white, 0.25f); hot.a = 0.8f;
                    _bank.Emit(ParticleBank.Look.Flames, p, Vector3.up * (0.6f + 0.8f * R()), e.Size * (0.7f + 0.6f * R()), 0.8f, hot);
                    break;
                }
                case Primitive.Glow:
                    c.a *= FxMath.GlowAlpha * 2f;
                    _bank.Emit(ParticleBank.Look.Glow, at, Vector3.zero, FxMath.GlowSize(e.Size) * 2f, 0.2f, c);
                    break;
            }
        }

        // ---- helpers -------------------------------------------------------------------------------------------

        float R() => (float)_rng.NextDouble();

        Vector3 Spread(Vector3 dir, float degrees)
        {
            var q = Quaternion.AngleAxis((R() * 2f - 1f) * degrees, Vector3.up) * Quaternion.AngleAxis((R() * 2f - 1f) * degrees, Vector3.Cross(dir, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(dir, Vector3.up) : Vector3.right);
            return q * dir;
        }

        Vector3 Ground(Vector3 p)
        {
            var w = _match?.World;
            float y = w != null && w.IsReady ? w.GroundHeight(p.x, p.z) : p.y;
            return new Vector3(p.x, Mathf.Max(y, p.y - 3f) + GroundLift, p.z);
        }

        static Vector3 Flat(Vector3 d, IUnit fallback)
        {
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f && fallback != null) d = new Vector3(Mathf.Sin(fallback.Yaw), 0f, Mathf.Cos(fallback.Yaw));
            return d.sqrMagnitude < 1e-4f ? Vector3.forward : d.normalized;
        }

        static Color ToColor(Rgb c) => new Color(c.R, c.G, c.B, c.A);

        IUnit Unit(int index)
        {
            var list = _match?.Units?.Units;
            if (list == null || index < 0) return null;
            if (index < list.Count && list[index] != null && list[index].Index == index) return list[index];
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].Index == index) return list[i];
            return null;
        }
    }
}
