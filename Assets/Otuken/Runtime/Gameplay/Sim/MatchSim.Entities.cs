using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    public sealed partial class MatchSim
    {
        const float CullX = WorldConst.FieldHalfX + WorldConst.ProjectileCullMargin;   // 62
        const float CullZ = WorldConst.FieldHalfZ + WorldConst.ProjectileCullMargin;   // 42
        const int MaxPierceHitsPerTick = 4;

        readonly List<Projectile> _projectiles = new List<Projectile>(64);
        readonly Stack<Projectile> _projectilePool = new Stack<Projectile>(64);
        readonly List<Zone> _zones = new List<Zone>(32);
        readonly List<Summon> _summons = new List<Summon>(8);
        readonly List<float> _hitT = new List<float>(8);
        readonly List<Unit> _hitU = new List<Unit>(8);
        int _nextId;

        public int ProjectileCount => _projectiles.Count;

        void ClearEntities()
        {
            foreach (var p in _projectiles) _projectilePool.Push(p);
            _projectiles.Clear();
            _zones.Clear();
            foreach (var s in _summons) if (s.Visual?.Root != null) DestroyObject(s.Visual.Root);
            _summons.Clear();
        }

        // ---- projectiles (SPEC 3.1) -----------------------------------------------------------------------------

        internal int Shoot(Unit owner, ProjectileSpec s)
        {
            if (owner == null) return -1;
            var p = _projectilePool.Count > 0 ? _projectilePool.Pop() : new Projectile();
            p.Id = ++_nextId;
            p.Owner = owner;
            p.HeroKey = owner.C.HeroKey;
            p.Spec = s;
            var dir = s.Direction.sqrMagnitude > 1e-8f ? s.Direction.normalized : owner.AimDirection;
            p.Spec.Direction = dir;
            p.Pos = s.Origin;
            p.Vel = dir * s.Speed;
            p.Travelled = 0f;
            p.TrenchAcc = 0f;
            p.Hit.Clear();
            p.Dead = false;
            _projectiles.Add(p);
            // The travel effect shows the shot at once; clients also get it in snapshots (IEntityReplicaSource).
            Events.RaiseFx(new FxCue(FxIds.Trail, s.Origin, KindColor(s.Kind), s.Radius, s.Speed > 0f ? s.MaxRange / s.Speed : 0.5f)
            {
                Target = s.Origin + dir * s.MaxRange, UnitIndex = owner.C.Index,
            });
            return p.Id;
        }

        /// <summary>Shot colours, including the four new kinds [FIX 19.9.4].</summary>
        public static Color KindColor(ProjectileKind k)
        {
            switch (k)
            {
                case ProjectileKind.Arrow: case ProjectileKind.Tengri: return new Color(0.9f, 0.95f, 0.7f);
                case ProjectileKind.Axe: case ProjectileKind.Stone: return new Color(0.75f, 0.7f, 0.6f);
                case ProjectileKind.Snare: return new Color(0.6f, 0.9f, 0.4f);
                case ProjectileKind.Ember: case ProjectileKind.Tamu: return new Color(1f, 0.45f, 0.15f);
                case ProjectileKind.Curse: case ProjectileKind.Astray: return new Color(0.7f, 0.4f, 1f);
                case ProjectileKind.Light: return new Color(1f, 0.95f, 0.7f);
                case ProjectileKind.SkyBolt: return new Color(0.70f, 0.85f, 1f);
                case ProjectileKind.VenomDart: case ProjectileKind.VenomSpit: return new Color(0.35f, 0.85f, 0.30f);
                case ProjectileKind.SpiritBolt: return new Color(0.55f, 0.85f, 0.95f);
                default: return Color.white;
            }
        }

        void StepProjectiles(float dt)
        {
            for (int i = 0; i < _projectiles.Count; i++)
            {
                var p = _projectiles[i];
                if (!p.Dead) StepProjectile(p, dt);
            }
            for (int i = _projectiles.Count - 1; i >= 0; i--)
                if (_projectiles[i].Dead) { _projectilePool.Push(_projectiles[i]); _projectiles.RemoveAt(i); }
        }

        void StepProjectile(Projectile p, float dt)
        {
            var from = p.Pos;
            p.Vel.y -= p.Spec.Gravity * dt;
            Home(p, dt);
            var to = from + p.Vel * dt;
            var seg = to - from;
            float len = seg.magnitude;

            float tWall = 2f;
            var wallPt = to;
            if (!p.Spec.Ghost && World != null && len > 1e-5f && World.Raycast(from, seg / len, len + p.Spec.Radius, out var hit, out _))
            {
                tWall = Mathf.Clamp01(((hit - from).magnitude - p.Spec.Radius) / len);
                wallPt = hit;
            }

            // Sphere sweep of the stored radius against unit capsules [FIX 19.4.5].
            _hitT.Clear();
            _hitU.Clear();
            foreach (var u in _units)
            {
                if (u == p.Owner || !u.C.Alive || p.Hit.Contains(u.C.Index)) continue;
                bool foe = u.C.Team != p.Owner.C.Team;
                if (!foe && p.Spec.Kind != ProjectileKind.Light) continue;   // only Umay's light touches allies
                var s = u.C.Status;
                if (s.Has(StatusId.Swallowed) || s.IsSunk) continue;          // a riding Albasti stays hittable [FIX 19.4.6]
                if (!SimMath.SweepCapsule(from, to, p.Spec.Radius, u.Position, u.Radius, WorldConst.CapsuleHeight, out float t) || t > tWall) continue;
                int k = 0;
                while (k < _hitT.Count && _hitT[k] <= t) k++;
                _hitT.Insert(k, t);
                _hitU.Insert(k, u);
            }

            int n = p.Spec.Pierce ? Mathf.Min(_hitU.Count, MaxPierceHitsPerTick) : Mathf.Min(_hitU.Count, 1);
            for (int k = 0; k < n; k++)
            {
                var u = _hitU[k];
                p.Hit.Add(u.C.Index);
                ProjectileHit(p, u, Vector3.Lerp(from, to, _hitT[k]), from);
                if (!p.Spec.Pierce) { p.Dead = true; return; }
            }

            if (tWall <= 1f)
            {
                Events.RaiseFx(new FxCue(FxIds.Sparks, wallPt, KindColor(p.Spec.Kind), 0.4f, 0.3f) { Target = wallPt + Vector3.Reflect(seg, Vector3.up) });
                Impact(p, wallPt, null);
                p.Dead = true;
                return;
            }

            p.Pos = to;
            p.Travelled += len;
            Trench(p, len);
            if (p.Travelled >= p.Spec.MaxRange) { Impact(p, p.Pos, null); p.Dead = true; return; }
            if (Mathf.Abs(p.Pos.x) > CullX || Mathf.Abs(p.Pos.z) > CullZ || p.Pos.y < WorldConst.ProjectileCullY) p.Dead = true;
        }

        void ProjectileHit(Projectile p, Unit u, Vector3 at, Vector3 from)
        {
            // Headshot above feet + 1.5 m; piercing shots never headshot (SPEC 3.1.6).
            bool head = !p.Spec.Pierce && at.y > u.Position.y + WorldConst.HeadLine;
            if (p.Spec.Damage > 0f && u.C.Team != p.Owner.C.Team)
            {
                var flags = DamageFlags.Projectile | (head ? DamageFlags.Headshot : 0) | (p.Spec.Slot != AbilitySlot.Fire ? DamageFlags.Ability : 0);
                Damage(p.Owner, u, p.Spec.Damage, from, flags, p.Spec.Slot);
            }
            Impact(p, at, u);
        }

        void Impact(Projectile p, Vector3 at, Unit target)
        {
            var o = p.Owner;
            if (o?.Kit != null && o.Kit.HeroKey == p.HeroKey) o.Kit.OnImpact(o.Ctx.Begin(p.Spec.Slot), p.Spec, at, target);
        }

        /// <summary>Arrow of Tengri homing: steer toward the foe within range and cone of the velocity (SPEC 2.6.3.6).</summary>
        void Home(Projectile p, float dt)
        {
            var a = p.Owner.Data(p.Spec.Slot);
            float range = a.Get(AbilityKeys.HomingRange);
            if (range <= 0f) return;
            float cone = a.Get(AbilityKeys.HomingCone, 0.6f), rate = a.Get(AbilityKeys.HomingRate, 3f);
            float speed = p.Vel.magnitude;
            if (speed < 1e-4f) return;
            Unit best = null;
            float bestD = float.MaxValue;
            foreach (var u in _units)
            {
                if (!u.C.Alive || u.C.Team == p.Owner.C.Team || p.Hit.Contains(u.C.Index)) continue;
                var to = u.Chest - p.Pos;
                float d = to.magnitude;
                if (d > range || Vector3.Angle(p.Vel, to) * Mathf.Deg2Rad > cone) continue;
                if (d < bestD) { bestD = d; best = u; }
            }
            if (best == null) return;
            var want = (best.Chest - p.Pos).normalized * speed;
            p.Vel = Vector3.Lerp(p.Vel, want, Mathf.Min(1f, dt * rate)).normalized * speed;
        }

        /// <summary>Arrow of Tengri trench: a 1.1 m crater every 2.2 m while within 3 m of the ground, inside the field - 1 m.</summary>
        void Trench(Projectile p, float len)
        {
            var a = p.Owner.Data(p.Spec.Slot);
            float h = a.Get(AbilityKeys.TrenchHeight);
            if (h <= 0f || World == null) return;
            var q = p.Pos;
            if (q.y - World.GroundHeight(q.x, q.z) > h || Mathf.Abs(q.x) > WorldConst.FieldHalfX - 1f || Mathf.Abs(q.z) > WorldConst.FieldHalfZ - 1f) return;
            float step = a.Get(AbilityKeys.TrenchStep, 2.2f);
            p.TrenchAcc += len;
            while (p.TrenchAcc >= step)
            {
                p.TrenchAcc -= step;
                Dig(q.x, q.z, a.Get(AbilityKeys.TrenchRadius, 1.1f));
            }
        }

        // ---- zones (SPEC 3.9) ------------------------------------------------------------------------------------

        internal int AddZone(Unit owner, ZoneSpec spec)
        {
            if (owner == null) return -1;
            var data = owner.Data(spec.Slot);
            int max = (int)data.Get(AbilityKeys.MaxActive);
            if (max > 0)
            {
                int count = 0;
                foreach (var z in _zones) if (!z.Dead && z.Owner == owner && z.Spec.Slot == spec.Slot && z.Spec.Kind == spec.Kind) count++;
                for (int i = 0; i < _zones.Count && count >= max; i++)
                {
                    var z = _zones[i];
                    if (z.Dead || z.Owner != owner || z.Spec.Slot != spec.Slot || z.Spec.Kind != spec.Kind) continue;
                    z.Dead = true;   // oldest first
                    count--;
                }
            }
            var zone = new Zone
            {
                Id = ++_nextId, Owner = owner, Spec = spec, Data = data,
                Clock = new PulseClock(WorldConst.PulseInterval, true),
            };
            _zones.Add(zone);
            if (spec.Kind != ZoneKind.Trail)
                Events.RaiseFx(new FxCue(FxIds.Zone, new Vector3(spec.X, GroundY(spec.X, spec.Z), spec.Z), TeamColor(owner.C.Team), spec.Radius, spec.Life));
            return zone.Id;
        }

        void StepZones(float dt)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                var z = _zones[i];
                if (z.Dead) continue;
                z.Age += dt;
                if (z.Age >= z.Spec.Life) { z.Dead = true; continue; }
                var center = new Vector3(z.Spec.X, GroundY(z.Spec.X, z.Spec.Z), z.Spec.Z);
                var a = z.Data;
                int pulses = z.Clock.Step(dt);
                var o = z.Owner;
                switch (z.Spec.Kind)
                {
                    case ZoneKind.Trail:
                        foreach (var u in _units)
                            if (u.C.Alive && u.C.Team == o.C.Team && SimMath.Dist2D(u.Position, center) <= z.Spec.Radius)
                                Give(o, z.Spec.Slot, u, StatusId.Haste, a.Get(AbilityKeys.TrailHasteTime, 1.2f), true, a.Get(AbilityKeys.TrailHaste, 0.35f));
                        break;
                    case ZoneKind.Snare:
                        foreach (var u in _units)
                        {
                            if (!u.C.Alive || u.C.Team == o.C.Team || !u.Grounded || SimMath.Dist2D(u.Position, center) > z.Spec.Radius) continue;
                            if (u.C.Status.IsGhost) continue;
                            Give(o, z.Spec.Slot, u, StatusId.Root, a.StatusTime > 0f ? a.StatusTime : 1.5f, false, 0f);
                            EndDash(u, false);
                            Events.RaiseFx(new FxCue(FxIds.Ring, u.Position, KindColor(ProjectileKind.Snare), 1f, 0.5f) { UnitIndex = u.C.Index });
                            z.Dead = true;
                            break;
                        }
                        break;
                    case ZoneKind.Ember:
                    case ZoneKind.Dome:
                        bool dome = z.Spec.Kind == ZoneKind.Dome;
                        foreach (var u in _units)
                        {
                            if (!u.C.Alive || SimMath.Dist2D(u.Position, center) > z.Spec.Radius) continue;
                            bool foe = u.C.Team != o.C.Team;
                            if (foe)
                            {
                                if (dome) Give(o, z.Spec.Slot, u, StatusId.Slow, a.Get(AbilityKeys.SlowRefresh, 0.3f), true, a.StatusValue > 0f ? a.StatusValue : 0.45f);
                                else Give(o, z.Spec.Slot, u, StatusId.NoHeal, a.Get(AbilityKeys.NoHealRefresh, 0.6f), false, 0f);
                                for (int k = 0; k < pulses && u.C.Alive; k++)
                                    Damage(o, u, a.Get(AbilityKeys.DamagePerPulse, dome ? 5f : 6f), center, DamageFlags.Quiet | DamageFlags.OverTime, z.Spec.Slot);
                            }
                            else if (dome)
                                for (int k = 0; k < pulses; k++) Heal(o, u, a.Get(AbilityKeys.HealPerPulse, 15f));
                        }
                        break;
                }
            }
            for (int i = _zones.Count - 1; i >= 0; i--) if (_zones[i].Dead) _zones.RemoveAt(i);
        }

        // ---- summons (SPEC 3.10) ---------------------------------------------------------------------------------

        internal int AddSummon(Unit owner, SummonSpec spec)
        {
            if (owner == null) return -1;
            var s = new Summon { Id = ++_nextId, Owner = owner, Spec = spec, Pos = spec.Position, Yaw = spec.Yaw };
            s.Pos.y = GroundY(s.Pos.x, s.Pos.z);
            if (_models != null)
            {
                var def = _roster.Find(string.IsNullOrEmpty(spec.ShapeHeroKey) ? "asena" : spec.ShapeHeroKey);
                if (def != null)
                {
                    s.Visual = _models.SpawnHero(def, _root, TeamColor(owner.C.Team));
                    s.Visual?.SetGhost(false, false);
                }
            }
            _summons.Add(s);
            Events.RaiseFx(new FxCue(FxIds.Spawn, s.Pos, TeamColor(owner.C.Team), 0.8f, 0.6f));
            return s.Id;
        }

        void StepSummons(float dt)
        {
            for (int i = 0; i < _summons.Count; i++)
            {
                var s = _summons[i];
                s.Age += dt;
                if (s.Age >= s.Spec.Life) { s.Dead = true; continue; }
                var sp = s.Spec;
                float hunt = sp.HuntRange > 0f ? sp.HuntRange : 16.65f;
                Unit best = null;
                float bestD = float.MaxValue;
                foreach (var u in _units)
                {
                    var st = u.C.Status;
                    if (!u.C.Alive || u.C.Team == s.Owner.C.Team || st.Untouchable || st.Has(StatusId.Disguise)) continue;
                    float d = SimMath.Dist2D(u.Position, s.Pos);
                    if (d <= hunt && d < bestD) { bestD = d; best = u; }
                }
                s.Target = best;
                s.BiteT -= dt;
                if (best != null)
                {
                    float want = CombatMath.YawTo(s.Pos.x, s.Pos.z, best.Position.x, best.Position.z);
                    float diff = Mathf.DeltaAngle(s.Yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    float turn = (sp.TurnRate > 0f ? sp.TurnRate : 10f) * dt;
                    s.Yaw += Mathf.Clamp(diff, -turn, turn);
                    float reach = best.Radius + (sp.BitePad > 0f ? sp.BitePad : 0.2f);
                    if (bestD > reach) s.Pos += SimMath.Forward(s.Yaw) * Mathf.Min(sp.Speed * dt, bestD - reach * 0.9f);
                    else if (s.BiteT <= 0f)
                    {
                        s.BiteT = sp.BiteInterval > 0f ? sp.BiteInterval : 0.5f;
                        var slot = sp.Kind == SummonKind.SpiritWolf ? AbilitySlot.Ult : AbilitySlot.Skill1;
                        Damage(s.Owner, best, sp.Bite, s.Pos, DamageFlags.Ability, slot);
                    }
                }
                s.Pos.x = Mathf.Clamp(s.Pos.x, -WorldConst.FieldHalfX, WorldConst.FieldHalfX);
                s.Pos.z = Mathf.Clamp(s.Pos.z, -WorldConst.FieldHalfZ, WorldConst.FieldHalfZ);
                s.Pos.y = GroundY(s.Pos.x, s.Pos.z);
                if (s.Visual?.Root != null)
                {
                    s.Visual.Root.transform.SetPositionAndRotation(s.Pos, Quaternion.Euler(0f, s.Yaw * Mathf.Rad2Deg, 0f));
                    s.Visual.SetLocomotion(best != null ? sp.Speed : 0f, true, s.Yaw, 0f);
                }
            }
            for (int i = _summons.Count - 1; i >= 0; i--)
            {
                if (!_summons[i].Dead) continue;
                if (_summons[i].Visual?.Root != null) DestroyObject(_summons[i].Visual.Root);
                _summons.RemoveAt(i);
            }
        }

        // ---- healing sources: kits, spawn area, auras ---------------------------------------------------------------

        void StepHealing(float dt)
        {
            _kitPicks.Clear();
            _kits.Step(dt, _combatants, _kitPicks);
            for (int i = 0; i + 1 < _kitPicks.Count; i += 2)
            {
                int k = _kitPicks[i];
                var u = UnitAt(_kitPicks[i + 1]);
                Events.RaiseHealed(new HealReport { SourceIndex = -1, TargetIndex = u.C.Index, Amount = _kits.Big[k] ? MatchRules.HealthKits.BigHeal : MatchRules.HealthKits.SmallHeal });
                Events.RaiseSound(new SoundCue(SoundIds.Heal, u.Position, true, -1, 0.8f));
            }

            bool spawnHeal = MatchRules.HasSpawnHealing(Request.Mode);
            foreach (var u in _units)
            {
                if (!u.C.Alive) continue;
                if (spawnHeal && u.C.Team >= 0 && u.C.Team <= 1)
                {
                    var home = new Vector3(MatchRules.SpawnX[u.C.Team], 0f, MatchRules.SpawnZ);
                    if (SimMath.Dist2D(u.Position, home) <= MatchRules.SpawnRadius) HealRules.Apply(null, u.C, MatchRules.SpawnHealPerSecond * dt);
                }
                var pk = u.C.Passive;
                if (pk == PassiveKind.SheIsNear || pk == PassiveKind.SpiritDrum)
                {
                    // Healer aura: Heal HP/s to allies within the shared aura radius, half on self (SPEC 2.6.4.7, 2.6.12.7).
                    var a = u.Data(AbilitySlot.Passive);
                    foreach (var o in _units)
                    {
                        if (!o.C.Alive || o.C.Team != u.C.Team || SimMath.Dist2D(o.Position, u.Position) > a.Radius) continue;
                        float rate = o == u ? a.Heal * a.Get(AbilityKeys.SelfFactor, 0.5f) : a.Heal;
                        HealRules.Apply(u.C, o.C, rate * dt);   // tiny per-tick amounts: no Healed event spam
                    }
                }
            }
        }
    }
}
