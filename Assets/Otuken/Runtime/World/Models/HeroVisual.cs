using System.Collections.Generic;
using Otuken.Core;
using UnityEngine;

namespace Otuken.World
{
    /// <summary>
    /// A hero's visible body. Shows a primitive capsule rig at once and swaps to the imported model when it is
    /// ready. Drives an Animator (parameters Speed, Grounded, Attack, Slot, Dead when present), legacy glTF clips
    /// (idle / walk / run / attack / death by name), or the rig's own procedural swing. Purely cosmetic.
    /// </summary>
    public sealed class HeroVisual : MonoBehaviour, IHeroVisual
    {
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded"),
            AttackId = Animator.StringToHash("Attack"), SlotId = Animator.StringToHash("Slot"), DeadId = Animator.StringToHash("Dead");

        ModelLibrary _library;
        HeroDefinition _hero, _shape;
        Transform _body, _rig, _head, _armL, _armR, _legL, _legR, _model;
        Renderer _ring;
        Animator _animator;
        Animation _legacy;
        readonly HashSet<int> _params = new HashSet<int>();
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        float _phase, _speed, _attackT, _deathT = -1f, _pitch;
        bool _grounded = true, _hidden, _sunk;
        int _loadToken;

        public GameObject Root => gameObject;
        public HeroDefinition Shape => _shape;
        internal int LoadToken => _loadToken;

        internal void Init(ModelLibrary library, HeroDefinition hero, Color team)
        {
            _library = library;
            _hero = hero;
            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            var ring = library.Part(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.02f, 0f), new Vector3(1.3f, 0.01f, 1.3f), Color.white);
            _ring = ring.GetComponent<Renderer>();
            SetTeamColor(team);
            ApplyShape(hero, hero != null ? hero.Color : Color.gray);
        }

        void ApplyShape(HeroDefinition shape, Color color)
        {
            _shape = shape;
            if (_rig != null) Destroy(_rig.gameObject);
            if (_model != null) Destroy(_model.gameObject);
            _model = null; _animator = null; _legacy = null; _params.Clear();
            BuildRig(shape != null ? shape.Stats.CapsuleRadius : 0.4f, color);
            _loadToken++;
            if (shape != null) _library.RequestModel(this, shape, _loadToken);
        }

        void BuildRig(float radius, Color c)
        {
            float w = Mathf.Clamp(radius, 0.3f, 0.9f) * 2f;
            _rig = new GameObject("Rig").transform;
            _rig.SetParent(_body, false);
            var dark = c * 0.6f; dark.a = 1f;
            _library.Part(PrimitiveType.Capsule, _rig, new Vector3(0f, 1.15f, 0f), new Vector3(w, 0.5f, w * 0.75f), c);
            _head = _library.Part(PrimitiveType.Sphere, _rig, new Vector3(0f, 1.72f, 0f), Vector3.one * 0.36f, new Color(0.86f, 0.70f, 0.56f)).transform;
            _library.Part(PrimitiveType.Cube, _head, new Vector3(0f, 0.05f, 0.45f), new Vector3(0.5f, 0.12f, 0.1f), dark);   // brow band shows facing
            _armL = Limb(new Vector3(-w * 0.62f, 1.5f, 0f), 0.62f, c);
            _armR = Limb(new Vector3(w * 0.62f, 1.5f, 0f), 0.62f, c);
            _legL = Limb(new Vector3(-w * 0.22f, 0.8f, 0f), 0.8f, dark);
            _legR = Limb(new Vector3(w * 0.22f, 0.8f, 0f), 0.8f, dark);
        }

        // A limb pivots at its top: the visible box hangs below the pivot.
        Transform Limb(Vector3 pivot, float length, Color c)
        {
            var p = new GameObject("Limb").transform;
            p.SetParent(_rig, false);
            p.localPosition = pivot;
            _library.Part(PrimitiveType.Cube, p, new Vector3(0f, -length * 0.5f, 0f), new Vector3(0.18f, length, 0.18f), c);
            return p;
        }

        internal void OnModelReady(Transform model, int token)
        {
            if (token != _loadToken || this == null) { if (model != null) Destroy(model.gameObject); return; }
            _model = model;
            _model.SetParent(_body, false);
            if (_rig != null) _rig.gameObject.SetActive(false);
            _animator = _model.GetComponentInChildren<Animator>();
            _legacy = _model.GetComponentInChildren<Animation>();
            if (_animator != null)
                foreach (var p in _animator.parameters) _params.Add(p.nameHash);
            ApplyVisibility();
            if (_deathT >= 0f) PlayDeath();
        }

        public void SetLocomotion(float speed, bool grounded, float yaw, float pitch)
        {
            _speed = speed; _grounded = grounded; _pitch = pitch;
            transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
            if (_animator != null)
            {
                if (_params.Contains(SpeedId)) _animator.SetFloat(SpeedId, speed);
                if (_params.Contains(GroundedId)) _animator.SetBool(GroundedId, grounded);
            }
            else if (_legacy != null && _deathT < 0f && _attackT <= 0f)
                Play(speed > 3.2f ? "run" : speed > 0.3f ? "walk" : "idle", 0.15f);
        }

        public void PlayAttack(AbilitySlot slot)
        {
            _attackT = 0.25f;
            if (_animator != null)
            {
                if (_params.Contains(SlotId)) _animator.SetInteger(SlotId, (int)slot);
                if (_params.Contains(AttackId)) _animator.SetTrigger(AttackId);
            }
            else if (_legacy != null) Play("attack", 0.05f);
        }

        public void SetGhost(bool hidden, bool sunk)
        {
            _hidden = hidden; _sunk = sunk;
            ApplyVisibility();
        }

        void ApplyVisibility()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !_hidden;
            _body.localPosition = new Vector3(0f, _sunk ? -1.7f : 0f, 0f);
        }

        public void SetDisguise(HeroDefinition shape, Color color)
        {
            var target = shape != null ? shape : _hero;
            if (target == _shape) return;
            ApplyShape(target, shape != null ? color : (_hero != null ? _hero.Color : Color.gray));
            if (_deathT >= 0f) PlayDeath();
        }

        public void SetTeamColor(Color color)
        {
            _ring.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            _ring.SetPropertyBlock(_block);
        }

        public void PlayDeath()
        {
            if (_deathT < 0f) _deathT = 0f;
            if (_animator != null && _params.Contains(DeadId)) _animator.SetBool(DeadId, true);
            else if (_legacy != null) Play("death", 0.1f);
        }

        public void Revive()
        {
            _deathT = -1f;
            _body.localRotation = Quaternion.identity;
            if (_animator != null && _params.Contains(DeadId)) _animator.SetBool(DeadId, false);
        }

        void Play(string token, float fade)
        {
            foreach (AnimationState s in _legacy)
                if (s.name.ToLowerInvariant().Contains(token))
                {
                    if (!_legacy.IsPlaying(s.name)) _legacy.CrossFade(s.name, fade);
                    return;
                }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (_attackT > 0f) _attackT -= dt;
            if (_deathT >= 0f && _animator == null && _legacy == null)
            {
                // Rig and model without clips: tip over sideways in 0.35 s.
                _deathT += dt;
                _body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 85f, Mathf.Clamp01(_deathT / 0.35f)));
            }
            if (_rig == null || !_rig.gameObject.activeSelf) return;
            _phase += dt * Mathf.Clamp(_speed, 0f, 8f) * 2.6f;
            float swing = _grounded ? Mathf.Sin(_phase) * Mathf.Clamp01(_speed / 3f) * 0.7f : 0.5f;
            _legL.localRotation = Quaternion.Euler(swing * Mathf.Rad2Deg, 0f, 0f);
            _legR.localRotation = Quaternion.Euler((_grounded ? -swing : 0.2f) * Mathf.Rad2Deg, 0f, 0f);
            _armL.localRotation = Quaternion.Euler(-swing * 0.8f * Mathf.Rad2Deg, 0f, 0f);
            float punch = _attackT > 0f ? -90f - _pitch * Mathf.Rad2Deg : swing * 0.8f * Mathf.Rad2Deg;
            _armR.localRotation = Quaternion.Euler(punch, 0f, 0f);
            _head.localRotation = Quaternion.Euler(-_pitch * 0.5f * Mathf.Rad2Deg, 0f, 0f);
        }
    }
}
