using System;
using System.Collections.Generic;
using Otuken.Core;
using UnityEngine;

namespace Otuken.AI
{
    /// <summary>
    /// One bot's utility brain (SPEC 5). Thinks at 20 Hz and leaves a <see cref="PlayerCommand"/> that Gameplay reads
    /// like human input. Sees the match only through IMatchView / IUnitQuery / IWorldQuery; never writes state.
    /// </summary>
    public sealed class BotBrain : IBotSituation
    {
        const CommandButtons Repeated = CommandButtons.Fire | CommandButtons.Alt;
        const float Far = 9999f;

        public readonly IUnit Unit;
        public BotProfile Profile;

        readonly NavPather _pather = new NavPather();
        readonly List<Vector3> _kits = new List<Vector3>(8);
        readonly List<bool> _kitBig = new List<bool>(8);
        readonly float[] _pressedAt = { -99f, -99f, -99f, -99f, -99f, -99f };

        PlayerCommand _cmd;
        BotRng _rng;
        bool _seeded;
        IMatchView _m;
        float _now, _lastThink = -1f;

        IUnit _target;
        float _seen, _retargetAt, _distance = Far;

        float _strafeDir = 1f, _strafeFlipAt;
        float _offX, _offZ, _offsetAt = -999f;
        float _jitter;
        Vector3 _stuckPos;
        float _stuckAt;
        bool _wantedMove;
        float _wanderUntil = -1f;
        Vector3 _wanderDir;

        public BotBrain(IUnit unit, BotProfile profile)
        {
            Unit = unit;
            Profile = profile;
            _cmd.Yaw = unit.Yaw;
        }

        public PlayerCommand Command => _cmd;
        public IUnit Target => _target;

        // ---- IBotSituation -------------------------------------------------------------------------------
        public bool HasTarget => _target != null;
        public float Seen => _seen;
        public float Reaction => Profile.Reaction;
        public float Distance => _distance;
        public float Hp => Unit.State.TotalFraction;
        public bool TargetMarked => _target != null && _target.State.Status.Has(StatusId.Mark);
        public bool TargetIsTank => _target != null && _target.Hero != null && _target.Hero.Stats.Kit == Kit.Tank;

        public bool CanUse(AbilitySlot slot)
        {
            if (Unit.Cooldown(slot) > 0f) return false;
            if (slot == AbilitySlot.Ult && Unit.State.Ult < CombatRules.UltMax) return false;
            return _now - _pressedAt[(int)slot] >= CombatRules.AbilityRetryDelay;
        }

        public int Foes(float radius)
        {
            int n = 0;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (u.State.Alive && u.State.Team != Unit.State.Team && Dist(u.Position) <= radius) n++;
            }
            return n;
        }

        public int Allies(float radius, float below = 2f)
        {
            int n = 0;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
                if (IsAlly(all[i], radius, below)) n++;
            return n;
        }

        public int FallenAllies(float radius)
        {
            int n = 0;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i].State;
                if (all[i] != Unit && !c.Alive && c.Team == Unit.State.Team
                    && CombatMath.Distance2D(c.DeathX, c.DeathZ, Unit.Position.x, Unit.Position.z) <= radius) n++;
            }
            return n;
        }

        public bool AllyInSight(float radius, float below) => LowestAlly(radius, below, true, false) != null;

        // ---- ticking -------------------------------------------------------------------------------------
        /// <summary>Between thinks: keep move, fire and alt; one-shot presses are not repeated (SPEC 5.2.1).</summary>
        public void Repeat()
        {
            _cmd.Sequence++;
            _cmd.Held &= Repeated;
            _cmd.Pressed = CommandButtons.None;
        }

        public void Think(IMatchView m)
        {
            _m = m;
            _now = m.Time;
            float dt = _lastThink < 0f ? WorldConst.SimulationDt * WorldConst.BotThinkEveryNTicks : Math.Min(0.5f, Math.Max(0f, _now - _lastThink));
            _lastThink = _now;
            if (!_seeded)
            {
                _rng = new BotRng(m.Request != null ? m.Request.Seed : 0, Unit.Index);
                _seeded = true;
            }

            var c = Unit.State;
            bool inert = m.IsOver || (m.Request != null && (m.Request.Practice || m.Request.Tutorial));
            if (!c.Alive || inert)
            {
                Idle();
                return;
            }

            bool ffa = m.Mode == GameMode.Ffa;
            UpdateTarget(dt, ffa);
            Vector3 pos = Unit.Position;

            // aim (SPEC 5.4)
            float yaw = _cmd.Yaw, pitch = 0f;
            _jitter = BotMath.JitterStep(_jitter, _rng.Range(-Profile.AimJitter, Profile.AimJitter), dt);
            var fire = Ability(AbilitySlot.Fire);
            if (_target != null)
            {
                Vector3 aim = _target.Chest;
                if (fire != null && fire.Shape == AbilityShape.Projectile)
                {
                    float lead = BotMath.LeadTime(_distance, fire.Speed);
                    aim.x += _target.Velocity.x * lead;
                    aim.z += _target.Velocity.z * lead;
                }
                LookAt(aim, out yaw, out pitch);
                yaw += _jitter;
                pitch += _jitter * BotTuning.JitterPitch;
            }

            Vector3 dir = Move(pos, ffa);
            if (_target == null && dir.sqrMagnitude > 0.0001f) yaw = MathF.Atan2(dir.x, dir.z);
            Unstick(pos, dir);

            // buttons (SPEC 5.4.3, 5.6)
            var buttons = CommandButtons.None;
            bool ready = BotMath.Ready(_target != null, _seen, Profile.Reaction);
            if (fire != null && c.Status.CanFire && ready
                && _distance <= BotMath.FireRange(fire.Shape, fire.Range, Unit.Radius, _target.Radius))
                buttons |= CommandButtons.Fire;
            if (c.Status.CanAct && Unit.Hero != null)
            {
                var b = AbilityRules.Decide(Unit.Hero.Key, this, out var oneShot);
                if (!c.Status.CanFire) b &= ~CommandButtons.Alt;
                if (oneShot != AbilitySlot.Passive)
                {
                    _pressedAt[(int)oneShot] = _now;
                    if (AbilityRules.AimsAtAlly(Unit.Hero.Key, oneShot, out var aimSpec))
                    {
                        var ally = LowestAlly(aimSpec.Radius, aimSpec.Below, aimSpec.Sight, aimSpec.IncludeSelf);
                        if (ally != null && ally != Unit)
                        {
                            LookAt(ally.Chest, out yaw, out pitch);
                            b &= ~CommandButtons.Alt;
                            buttons &= ~CommandButtons.Fire;   // do not keep shooting along the ally line
                        }
                    }
                }
                buttons |= b;
            }

            _cmd.Sequence++;
            _cmd.Yaw = yaw;
            _cmd.Pitch = Mathf.Clamp(pitch, -WorldConst.PitchLimit, WorldConst.PitchLimit);
            BotMath.ToMoveAxes(dir.x, dir.z, yaw, out _cmd.MoveX, out _cmd.MoveY);
            _cmd.Held = buttons;
            _cmd.Pressed = buttons;
        }

        void Idle()
        {
            _target = null;
            _seen = 0f;
            _distance = Far;
            _pather.Clear();
            _cmd.Sequence++;
            _cmd.MoveX = _cmd.MoveY = 0f;
            _cmd.Held = _cmd.Pressed = CommandButtons.None;
        }

        // ---- targeting (SPEC 5.2) ------------------------------------------------------------------------
        void UpdateTarget(float dt, bool ffa)
        {
            if (_target != null && !Valid(_target)) _target = null;
            var previous = _target;
            if (_now >= _retargetAt || _target == null)
            {
                if (_now >= _retargetAt) _retargetAt = _now + _rng.Range(BotTuning.RetargetMin, BotTuning.RetargetMax);
                _target = PickTarget(ffa);
            }
            if (_target != previous) _seen = 0f;
            else if (_target != null) _seen += dt;
            _distance = _target != null ? Dist(_target.Position) : Far;
        }

        IUnit PickTarget(bool ffa)
        {
            var s = Unit.State.Status;
            float sight = BotMath.SightRange(s.Has(StatusId.Blind), s.Has(StatusId.Nightmare));
            if (sight <= 0f) return null;
            IUnit best = null;
            float bestScore = float.MaxValue;
            var all = _m.Units.Units;
            var world = _m.World;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (!Valid(u)) continue;
                float d = Dist(u.Position);
                if (d > sight) continue;
                int team = u.State.Team;
                float spawnDist = !ffa && team >= 0 && team < 2
                    ? CombatMath.Distance2D(u.Position.x, u.Position.z, MatchRules.SpawnX[team], MatchRules.SpawnZ) : Far;
                if (BotMath.Ignored(false, false, ffa, spawnDist)) continue;
                float score = BotMath.TargetScore(d, u.State.TotalFraction);
                if (score >= bestScore) continue;
                if (world != null && !world.CanSee(Unit.Eye, Unit.State.Team, u.Chest, team)) continue;   // bushes hide foes > 4 m
                best = u;
                bestScore = score;
            }
            return best;
        }

        /// <summary>A living foe the brain may fight: not untouchable, not disguised.</summary>
        bool Valid(IUnit u)
        {
            var c = u.State;
            if (u == Unit || !c.Alive || c.Team == Unit.State.Team) return false;
            return !BotMath.Ignored(c.Status.Untouchable, c.Status.Has(StatusId.Disguise), true, Far);
        }

        // ---- movement (SPEC 5.3) -------------------------------------------------------------------------
        Vector3 Move(Vector3 pos, bool ffa)
        {
            var c = Unit.State;
            if (_now < _wanderUntil) return _wanderDir;
            if (c.Status.Has(StatusId.Astray)) { StartWander(); return _wanderDir; }

            // retreat
            var home = Home();
            float homeDist = ffa ? Far : Dist(home);
            _m.ReadyKits(_kits, _kitBig);
            int kit = -1;
            float kitDist = -1f;
            for (int i = 0; i < _kits.Count; i++)
            {
                float d = Dist(_kits[i]);
                if (kit < 0 || d < kitDist) { kit = i; kitDist = d; }
            }
            var kitDef = Unit.Hero != null ? Unit.Hero.Stats.Kit : Kit.Wolf;
            switch (BotMath.Retreat(c.TotalFraction, MatchRules.HealthKits.Wants(c), kitDist, homeDist, kitDef == Kit.Tank, ffa))
            {
                case RetreatChoice.Kit: return _pather.Steer(pos, _kits[kit], _now, _m.World);
                case RetreatChoice.Home: return _pather.Steer(pos, home, _now, _m.World);
            }

            // healer ward
            if (kitDef == Kit.Healer)
            {
                var ward = Ward();
                if (ward != null)
                {
                    float wd = Dist(ward.Position);
                    if (_target != null && wd > BotTuning.WardLeash)
                        return Clamp1(Combat(pos, kitDef) * BotTuning.WardCombatMix + _pather.Steer(pos, ward.Position, _now, _m.World));
                    if (_target == null && wd > BotTuning.WardIdleDistance && ward.State.TotalFraction < BotTuning.WardIdleBelow)
                        return _pather.Steer(pos, ward.Position, _now, _m.World);
                }
            }

            if (_target != null) return Combat(pos, kitDef);

            // idle goal: the mode objective plus a personal offset (FFA: hunt the nearest living hero)
            if (_now >= _offsetAt)
            {
                _offX = _rng.Range(-BotTuning.GoalOffset, BotTuning.GoalOffset);
                _offZ = _rng.Range(-BotTuning.GoalOffset, BotTuning.GoalOffset);
                _offsetAt = _now + _rng.Range(BotTuning.GoalRerollMin, BotTuning.GoalRerollMax);
            }
            Vector3 goal = ffa && NearestFoe(out var prey) ? prey : _m.GoalFor(Unit, new Vector2(_offX, _offZ));
            if (Dist(goal) <= BotTuning.WaypointReach) return Vector3.zero;
            return _pather.Steer(pos, goal, _now, _m.World);
        }

        Vector3 Combat(Vector3 pos, Kit kit)
        {
            Vector3 to = _target.Position - pos;
            to.y = 0f;
            Vector3 toward = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
            Vector3 dir = Vector3.zero;
            int intent = BotMath.RangeIntent(_distance, BotMath.PreferredDistance(kit));
            if (intent > 0) dir = _distance < BotTuning.StraightApproach ? toward : _pather.Steer(pos, _target.Position, _now, _m.World);
            else if (intent < 0) dir = -toward;

            if (_now >= _strafeFlipAt)
            {
                _strafeDir = _rng.Sign();
                _strafeFlipAt = _now + _rng.Range(BotTuning.StrafeFlipMin, BotTuning.StrafeFlipMax);
            }
            dir += new Vector3(toward.z, 0f, -toward.x) * (_strafeDir * BotMath.StrafeWeight(kit));
            return Clamp1(dir);
        }

        /// <summary>SPEC 5.3.7: stuck while wanting to move with no target, walk a random way for 0.7 s.</summary>
        void Unstick(Vector3 pos, Vector3 dir)
        {
            if (dir.sqrMagnitude > 0.01f) _wantedMove = true;
            if (_now < _stuckAt) return;
            if (_wantedMove && _target == null && _now >= _wanderUntil && Dist(_stuckPos) < BotTuning.StuckDistance)
                StartWander();
            _stuckPos = pos;
            _stuckAt = _now + BotTuning.StuckCheck;
            _wantedMove = false;
        }

        void StartWander()
        {
            float a = _rng.Range(0f, CombatMath.TwoPi);
            _wanderDir = new Vector3(MathF.Sin(a), 0f, MathF.Cos(a));
            _wanderUntil = _now + BotTuning.StuckWander;
            _pather.Clear();
        }

        // ---- helpers -------------------------------------------------------------------------------------
        IUnit Ward()
        {
            IUnit best = null;
            float bestScore = float.MaxValue;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (!IsAlly(u, BotTuning.WardRange, 2f)) continue;
                float s = BotMath.WardScore(u.State.TotalFraction, u.IsHuman);
                if (s < bestScore) { best = u; bestScore = s; }
            }
            return best;
        }

        IUnit LowestAlly(float radius, float below, bool sight, bool includeSelf)
        {
            IUnit best = includeSelf && Unit.State.TotalFraction < below ? Unit : null;
            float bestFrac = best != null ? Unit.State.TotalFraction : float.MaxValue;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (!IsAlly(u, radius, below) || u.State.TotalFraction >= bestFrac) continue;
                if (sight && _m.World != null && !_m.World.CanSee(Unit.Eye, Unit.State.Team, u.Chest, u.State.Team)) continue;
                best = u;
                bestFrac = u.State.TotalFraction;
            }
            return best;
        }

        bool IsAlly(IUnit u, float radius, float below)
            => u != Unit && u.State.Alive && u.State.Team == Unit.State.Team && u.State.TotalFraction < below && Dist(u.Position) <= radius;

        bool NearestFoe(out Vector3 at)
        {
            at = default;
            float best = float.MaxValue;
            var all = _m.Units.Units;
            for (int i = 0; i < all.Count; i++)
            {
                var u = all[i];
                if (!Valid(u)) continue;
                float d = Dist(u.Position);
                if (d < best) { best = d; at = u.Position; }
            }
            return best < float.MaxValue;
        }

        Vector3 Home()
        {
            int team = Unit.State.Team;
            return team >= 0 && team < 2 ? new Vector3(MatchRules.SpawnX[team], 0f, MatchRules.SpawnZ) : Unit.Position;
        }

        AbilityData Ability(AbilitySlot slot)
        {
            var def = Unit.Hero != null ? Unit.Hero.Get(slot) : null;
            return def != null ? def.Data : null;
        }

        void LookAt(Vector3 point, out float yaw, out float pitch)
        {
            Vector3 from = Unit.Eye, d = point - from;
            yaw = MathF.Atan2(d.x, d.z);
            pitch = MathF.Atan2(d.y, MathF.Sqrt(d.x * d.x + d.z * d.z));
        }

        float Dist(Vector3 p) => CombatMath.Distance2D(Unit.Position.x, Unit.Position.z, p.x, p.z);

        static Vector3 Clamp1(Vector3 v) => v.sqrMagnitude > 1f ? v.normalized : v;
    }
}
