using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// One hero in the match: CharacterController body, rules state (Combatant), cooldowns, dash, input buffer.
    /// Driven by <see cref="MatchSim"/> at 60 Hz; the visual is interpolated between fixed ticks in LateUpdate.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class Unit : MonoBehaviour, IUnit
    {
        internal MatchSim Sim;
        internal readonly Combatant C = new Combatant();
        internal HeroDefinition HeroDef;
        internal IHeroAbilities Kit;
        internal AbilityContext Ctx;
        internal CharacterController Cc;
        internal IHeroVisual Visual;

        internal readonly float[] Cd = new float[5];
        internal readonly InputBuffer Buffer = new InputBuffer();
        internal PlayerCommand Cmd;
        internal Vector3 Vel, ExtraVel;
        internal float YawRad, PitchRad;
        internal bool Grounded;
        internal ushort AttackCounter;
        internal int Seat;
        internal string Name = "";
        internal bool Human, Local, Bot;
        internal string PendingHero;

        // who gave each status (unit index) and from which ability slot, for pulses and carry rules
        internal readonly int[] StatusSrc = new int[(int)StatusId.Count];
        internal readonly AbilitySlot[] StatusSlot = new AbilitySlot[(int)StatusId.Count];
        internal PulseClock Pulse = new PulseClock(WorldConst.PulseInterval, false);

        // dash
        internal bool Dashing;
        internal DashSpec Dash;
        internal float DashT, DashTrailT;
        internal readonly List<int> DashHit = new List<int>(8);
        internal Vector3 DashDir;

        // escape hop (SPEC 4.2.5)
        float _stuckT, _hopRest;

        // ghost collision bookkeeping and render interpolation
        internal bool GhostApplied;
        Vector3 _prevPos, _curPos;
        internal Vector3 NetTarget, NetVel;     // client replica
        internal float NetTime;

        public int Index => C.Index;
        public Combatant State => C;
        public HeroDefinition Hero => HeroDef;
        public string DisplayName => Name;
        public bool IsHuman => Human;
        public bool IsLocal => Local;
        public bool IsBot => Bot;
        public Transform Transform => transform;
        public Vector3 Position => transform.position;
        public Vector3 Velocity => Vel;
        public float Yaw => YawRad;
        public float Pitch => PitchRad;
        public float Radius => HeroDef != null ? HeroDef.Stats.CapsuleRadius : 0.45f;
        public Vector3 Eye => transform.position + Vector3.up * WorldConst.EyeHeight;
        public Vector3 Chest => transform.position + Vector3.up * WorldConst.ChestHeight;
        public Vector3 AimDirection => SimMath.Aim(YawRad, PitchRad);
        public bool IsDashing => Dashing;
        public float Cooldown(AbilitySlot slot) => slot == AbilitySlot.Passive ? 0f : Mathf.Max(0f, Cd[(int)slot]);

        /// <summary>Interpolated feet position for cameras and visuals (between the last two ticks).</summary>
        public Vector3 RenderPosition
        {
            get
            {
                float a = Time.fixedDeltaTime > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime) : 1f;
                return Vector3.Lerp(_prevPos, _curPos, a);
            }
        }

        internal AbilityData Data(AbilitySlot s)
        {
            var a = HeroDef != null ? HeroDef.Get(s) : null;
            return a != null ? a.Data : Empty;
        }

        static readonly AbilityData Empty = new AbilityData();

        internal void Init(MatchSim sim)
        {
            Sim = sim;
            Cc = GetComponent<CharacterController>();
            Cc.height = WorldConst.CapsuleHeight;
            Cc.center = new Vector3(0f, WorldConst.CapsuleHeight * 0.5f, 0f);
            Cc.slopeLimit = WorldConst.FloorMaxAngleDeg;
            Cc.stepOffset = 0.3f;
            Cc.skinWidth = 0.03f;
            Cc.minMoveDistance = 0f;
            for (int i = 0; i < StatusSrc.Length; i++) StatusSrc[i] = -1;
        }

        internal void SetRadius(float r) { if (Cc != null) Cc.radius = r; }

        /// <summary>Move without the controller sweeping (spawn, carry, clamp, corrections).</summary>
        internal void Teleport(Vector3 p)
        {
            Place(p);
            _prevPos = _curPos = p;
        }

        /// <summary>
        /// Set the position directly. The controller is not toggled (that would drop the IgnoreCollision pairs used
        /// for ghosts); the physics scene is synced instead.
        /// </summary>
        internal void Place(Vector3 p, bool sync = true)
        {
            transform.position = p;
            if (sync && Cc.enabled) Physics.SyncTransforms();
        }

        internal void EndTick()
        {
            _prevPos = _curPos;
            _curPos = transform.position;
            C.X = _curPos.x; C.Y = _curPos.y; C.Z = _curPos.z; C.Yaw = YawRad;
        }

        internal void SyncCombatant()
        {
            var p = transform.position;
            C.X = p.x; C.Y = p.y; C.Z = p.z; C.Yaw = YawRad;
        }

        /// <summary>One movement tick (SPEC 4.1-4.3). Carried units are positioned by the sim instead.</summary>
        internal void StepMove(float dt, float now, float modeMul, IWorldQuery world)
        {
            var s = C.Status;
            YawRad = Cmd.Yaw;
            PitchRad = SimMath.ClampPitch(Cmd.Pitch);
            Buffer.SetGrounded(Grounded, now);

            float speed = MovementRules.Speed(HeroDef.Stats.MoveSpeed, modeMul, s);
            float mx = Cmd.MoveX, my = Cmd.MoveY;
            float ml = Mathf.Sqrt(mx * mx + my * my);
            if (ml > 1f) { mx /= ml; my /= ml; ml = 1f; }
            Vector3 wish;
            if (s.Has(StatusId.Astray) && Bot)
            {
                // bots wander on (cos 1.7t, sin 1.3t) in world space
                wish = new Vector3(Mathf.Cos(1.7f * now), 0f, Mathf.Sin(1.3f * now));
                if (wish.sqrMagnitude > 1f) wish.Normalize();
            }
            else
            {
                if (s.Has(StatusId.Astray)) { mx = -mx; my = -my; }
                var fwd = SimMath.Forward(YawRad);
                var right = new Vector3(fwd.z, 0f, -fwd.x);
                wish = right * mx + fwd * my;
            }
            if (!s.CanMove || s.Has(StatusId.Swallowed) || s.Has(StatusId.Riding)) wish = Vector3.zero;

            Vector3 target;
            if (Dashing)
            {
                if (Dash.Steerable && ml > 0.1f) DashDir = SimMath.Flat(wish).normalized;
                target = DashDir * Dash.Speed;
                Vel.x = target.x; Vel.z = target.z;
            }
            else
            {
                target = wish * speed + ExtraVel;
                Vel.x = MovementRules.Ease(Vel.x, target.x, dt);
                Vel.z = MovementRules.Ease(Vel.z, target.z, dt);
            }

            if (Buffer.JumpWanted(now) && Buffer.MayJump(Grounded, now) && s.CanMove && !Dashing && Vel.y <= 0.01f)
            {
                Vel.y = WorldConst.JumpSpeed;
                Buffer.ConsumeJump();
                Grounded = false;
            }

            float y = 0f, vy = Vel.y;
            MovementRules.StepVertical(ref y, ref vy, dt);
            Vel.y = vy;
            float dy = y;
            if (Grounded && Vel.y <= 0f) dy = -0.05f;   // small push keeps the controller in floor contact

            var before = transform.position;
            var flags = Cc.Move(new Vector3(Vel.x * dt, dy, Vel.z * dt));
            Grounded = Cc.isGrounded;
            if (Grounded && Vel.y < 0f) Vel.y = 0f;
            if ((flags & CollisionFlags.Above) != 0 && Vel.y > 0f) Vel.y = 0f;

            // floor snap: walked off a small ledge -> stick to ground within 0.6 m
            if (world != null && _wasGroundedLast && !Grounded && Vel.y <= 0f && !Dashing)
            {
                var p = transform.position;
                float drop = p.y - world.GroundHeight(p.x, p.z);
                if (drop > 0f && drop <= WorldConst.FloorSnap)
                {
                    Cc.Move(new Vector3(0f, -drop - 0.02f, 0f));
                    Grounded = Cc.isGrounded;
                }
            }
            _wasGroundedLast = Grounded;

            ClampAndUnsink(world);
            EscapeHop(dt, speed, ml, before, world);
        }

        bool _wasGroundedLast;

        internal void ClampAndUnsink(IWorldQuery world)
        {
            var p = transform.position;
            float r = Radius;
            var q = new Vector3(
                Mathf.Clamp(p.x, -WorldConst.FieldHalfX + r, WorldConst.FieldHalfX - r), p.y,
                Mathf.Clamp(p.z, -WorldConst.FieldHalfZ + r, WorldConst.FieldHalfZ - r));
            if (world != null)
            {
                float g = world.GroundHeight(q.x, q.z);
                if (q.y < g - WorldConst.AntiSinkDepth) { q.y = g; Vel.y = 0f; }
            }
            if (q != p) Place(q);
        }

        void EscapeHop(float dt, float wanted, float input, Vector3 before, IWorldQuery world)
        {
            if (_hopRest > 0f) { _hopRest -= dt; return; }
            if (world == null || input < 0.1f || Dashing) { _stuckT = 0f; return; }
            var p = transform.position;
            float moved = SimMath.Dist2D(p, before) / Mathf.Max(dt, 1e-4f);
            bool low = world.BaseHeight(p.x, p.z) - p.y >= WorldConst.HopBelowGround;
            if (low && moved < wanted * input * WorldConst.HopSlowFraction && (Grounded || (Cc.collisionFlags & CollisionFlags.Sides) != 0))
            {
                _stuckT += dt;
                if (_stuckT >= WorldConst.HopAfter)
                {
                    var push = SimMath.Flat(new Vector3(Vel.x, 0f, Vel.z));
                    if (push.sqrMagnitude < 1e-4f) push = SimMath.Forward(YawRad);
                    push.Normalize();
                    Vel = push * wanted + Vector3.up * WorldConst.JumpSpeed * WorldConst.HopSpeedFactor;
                    Grounded = false;
                    _stuckT = 0f;
                    _hopRest = WorldConst.HopRest;
                }
            }
            else _stuckT = 0f;
        }

        internal void ResetMotion()
        {
            Vel = Vector3.zero;
            ExtraVel = Vector3.zero;
            Dashing = false;
            DashHit.Clear();
            _stuckT = 0f;
            _hopRest = 0f;
            Buffer.Reset();
        }

        void LateUpdate()
        {
            if (Visual == null || Visual.Root == null) return;
            var p = RenderPosition;
            if (C.Status.IsSunk) p.y -= 1.6f;
            Visual.Root.transform.position = p;
            Visual.Root.transform.rotation = Quaternion.Euler(0f, YawRad * Mathf.Rad2Deg, 0f);
        }
    }
}
