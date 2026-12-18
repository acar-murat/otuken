using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    public sealed partial class MatchSim
    {
        // Wolf-dash trail rule shared by Asena and Bozkurt (SPEC 2.6.2.5, 2.6.9.4, 19.9.2).
        const float DashTrailInterval = 0.07f, DashTrailRadius = 1.4f, DashTrailLife = 5f;

        Unit UnitAt(int index) => index >= 0 && index < _units.Count ? _units[index] : null;

        // ---- damage, healing, statuses --------------------------------------------------------------------------

        /// <summary>The one entry point for damage: Core's DamagePipeline, then events, then kill rules.</summary>
        internal DamageResult Damage(Unit src, Unit tgt, float amount, Vector3 from, DamageFlags flags, AbilitySlot slot)
        {
            if (tgt == null || !IsAuthority) return new DamageResult { Outcome = DamageOutcome.TargetDead, SaverIndex = -1 };
            src?.SyncCombatant();
            tgt.SyncCombatant();
            var r = DamagePipeline.Apply(src?.C, tgt.C, new DamageEvent(amount, from.x, from.z, flags), Time, _saver);
            if (!r.Landed) return r;

            int si = src != null ? src.C.Index : -1;
            var at = tgt.Position + Vector3.up * ((flags & DamageFlags.Headshot) != 0 ? 1.7f : 1.1f);
            Events.RaiseDamaged(new DamageReport { SourceIndex = si, TargetIndex = tgt.C.Index, Result = r, Point = at, Flags = flags });

            bool overTime = (flags & (DamageFlags.Quiet | DamageFlags.OverTime)) != 0;
            bool melee = (flags & DamageFlags.Melee) != 0, ult = slot == AbilitySlot.Ult && !overTime;
            bool projectile = (flags & DamageFlags.Projectile) != 0;
            bool heavy = src != null && src.HeroDef != null && src.HeroDef.Stats.Kit == Otuken.Core.Kit.Tank;
            Events.RaiseHit(new HitEvent
            {
                SourceIndex = si, TargetIndex = tgt.C.Index,
                Kind = HitEvent.KindOf(r, (flags & DamageFlags.Headshot) != 0, overTime),
                Amount = r.Amount, Melee = melee, Ult = ult, Killed = r.Killed,
                X = at.x, Y = at.y, Z = at.z,
                Hitstop = overTime ? 0f : HitEvent.HitstopFor(melee, ult, heavy, projectile),
            });
            if (r.Saved) Events.RaiseFx(new FxCue(FxIds.Ring, tgt.Position, Color.white, 1.5f, 0.6f) { UnitIndex = tgt.C.Index });
            if (r.Killed) Kill(tgt, src);
            return r;
        }

        internal float Heal(Unit src, Unit tgt, float amount)
        {
            if (tgt == null || !IsAuthority) return 0f;
            float got = HealRules.Apply(src?.C, tgt.C, amount);
            if (got > 0f) Events.RaiseHealed(new HealReport { SourceIndex = src != null ? src.C.Index : -1, TargetIndex = tgt.C.Index, Amount = got });
            return got;
        }

        /// <summary>Give (max time, last value) or Set (overwrite); records who gave it for pulses and carries.</summary>
        internal void Give(Unit src, AbilitySlot slot, Unit tgt, StatusId id, float time, bool hasValue, float value, bool set = false)
        {
            if (tgt == null || !tgt.C.Alive || id == StatusId.None) return;
            var s = tgt.C.Status;
            bool was = s.Has(id);
            if (set) { s.Set(id, time); if (hasValue && s.Has(id)) s.Give(id, 0f, value); }
            else if (hasValue) s.Give(id, time, value);
            else s.Give(id, time);
            if (src != null) { tgt.StatusSrc[(int)id] = src.C.Index; tgt.StatusSlot[(int)id] = slot; }

            // Root, swallow and hidden cancel dashes (SPEC 4.3.1).
            if (id == StatusId.Root || id == StatusId.Swallowed || id == StatusId.Hidden) EndDash(tgt, false);
            if (id == StatusId.Swallowed || id == StatusId.Riding || id == StatusId.Hidden || id == StatusId.Under) _ghostDirty = true;
            if (!was || id == StatusId.Stun)
                Events.RaiseStatusChanged(new StatusReport { UnitIndex = tgt.C.Index, Status = id, Time = s.Time(id) });
        }

        internal void RemoveStatus(Unit u, StatusId id)
        {
            if (u == null || !u.C.Status.Has(id)) return;
            u.C.Status.Remove(id);
            OnStatusEnded(u, id);
        }

        internal void Push(Unit u, Vector3 v)
        {
            if (u == null || !u.C.Alive) return;
            if (u.C.Status.Has(StatusId.Swallowed) || u.C.Status.Has(StatusId.Riding) || u.C.Status.Has(StatusId.Hidden)) return;
            u.Vel += new Vector3(v.x, 0f, v.z);
            if (v.y > 0f) { u.Vel.y = Mathf.Max(u.Vel.y, v.y); u.Grounded = false; }
        }

        void OnStatusEnded(Unit u, StatusId id)
        {
            Events.RaiseStatusChanged(new StatusReport { UnitIndex = u.C.Index, Status = id, Time = 0f, Ended = true });
            switch (id)
            {
                case StatusId.Swallowed: SpitOut(u); break;
                case StatusId.Riding: ThrowOff(u); break;
                case StatusId.Tether: u.ExtraVel = Vector3.zero; break;
                case StatusId.Hidden: case StatusId.Under: _ghostDirty = true; break;
            }
        }

        /// <summary>Toll of Sheep ends: 2.2 m in front of the giant, 6 m/s forward, 4 up, stun 0.4 (SPEC 2.6.5.5).</summary>
        void SpitOut(Unit u)
        {
            _ghostDirty = true;
            u.C.Status.Remove(StatusId.Swallowed);
            var giant = UnitAt(u.StatusSrc[(int)StatusId.Swallowed]);
            u.Cc.enabled = u.C.Alive;
            if (giant == null || !u.C.Alive) return;
            var a = giant.Data(u.StatusSlot[(int)StatusId.Swallowed]);
            var f = SimMath.Forward(giant.YawRad);
            var p = giant.Position + f * a.Get(AbilityKeys.SpitAhead, 2.2f);
            p.y = Mathf.Max(p.y, GroundY(p.x, p.z));
            u.Place(p);
            u.Vel = f * a.Get(AbilityKeys.SpitSpeed, 6f) + Vector3.up * a.Get(AbilityKeys.SpitUp, 4f);
            u.Grounded = false;
            Give(giant, u.StatusSlot[(int)StatusId.Swallowed], u, StatusId.Stun, a.Get(AbilityKeys.SpitStun, 0.4f), false, 0f);
        }

        /// <summary>Ride the Chest ends: thrown back at 4 m/s with 5 up; the target is freed (SPEC 2.6.6.4).</summary>
        void ThrowOff(Unit rider)
        {
            _ghostDirty = true;
            rider.C.Status.Remove(StatusId.Riding);
            foreach (var t in _units)
                if (t.StatusSrc[(int)StatusId.Pinned] == rider.C.Index && t.C.Status.Has(StatusId.Pinned))
                {
                    t.C.Status.Remove(StatusId.Pinned);
                    Events.RaiseStatusChanged(new StatusReport { UnitIndex = t.C.Index, Status = StatusId.Pinned, Ended = true });
                }
            if (!rider.C.Alive) return;
            var a = rider.Data(rider.StatusSlot[(int)StatusId.Riding]);
            var p = rider.Position;
            p.y = Mathf.Max(p.y, GroundY(p.x, p.z) + 0.1f);
            rider.Cc.enabled = true;
            rider.Place(p);
            rider.Vel = -SimMath.Forward(rider.YawRad) * a.Get(AbilityKeys.ThrowBack, 4f) + Vector3.up * a.Get(AbilityKeys.ThrowUp, 5f);
            rider.Grounded = false;
        }

        void CarryPosition(Unit u)
        {
            var s = u.C.Status;
            if (s.Has(StatusId.Swallowed))
            {
                var g = UnitAt(u.StatusSrc[(int)StatusId.Swallowed]);
                if (g != null) u.Place(g.Position + Vector3.up * g.Data(u.StatusSlot[(int)StatusId.Swallowed]).Get(AbilityKeys.CarryUp, 0.6f));
            }
            else if (s.Has(StatusId.Riding))
            {
                var t = RideTarget(u);
                if (t != null) u.Place(t.Position + Vector3.up * 1.0f - SimMath.Forward(t.YawRad) * 0.3f);
            }
            u.Vel = Vector3.zero;
        }

        Unit RideTarget(Unit rider)
        {
            foreach (var t in _units)
                if (t.C.Alive && t.C.Status.Has(StatusId.Pinned) && t.StatusSrc[(int)StatusId.Pinned] == rider.C.Index) return t;
            return null;
        }

        /// <summary>Per-tick status links: tether pull and break, ride end on a dead or untouchable target.</summary>
        void StepLinks(Unit u)
        {
            var s = u.C.Status;
            if (s.Has(StatusId.Tether))
            {
                var src = UnitAt(u.StatusSrc[(int)StatusId.Tether]);
                var a = src != null ? src.Data(u.StatusSlot[(int)StatusId.Tether]) : null;
                float d = src != null ? SimMath.Dist2D(u.Position, src.Position) : 999f;
                if (src == null || !src.C.Alive || d > a.Get(AbilityKeys.BreakRange, 18f)) { RemoveStatus(u, StatusId.Tether); }
                else if (d > a.Get(AbilityKeys.PullBeyond, 5f))
                {
                    Give(src, AbilitySlot.Skill1, u, StatusId.Pulled, 0.1f, false, 0f);
                    u.ExtraVel = SimMath.FlatDir(u.Position, src.Position) * a.Get(AbilityKeys.PullSpeed, 6f);
                }
                else u.ExtraVel = Vector3.zero;
            }
            else u.ExtraVel = Vector3.zero;

            if (s.Has(StatusId.Riding))
            {
                var t = RideTarget(u);
                if (t == null || t.C.Status.Untouchable) RemoveStatus(u, StatusId.Riding);
            }
        }

        /// <summary>The shared 0.5 s unit pulse (SPEC 3.8.2): burn, swallow, ride, tether and hidden ticks.</summary>
        void UnitPulse(Unit u)
        {
            var s = u.C.Status;
            if (s.Has(StatusId.Burn)) PulseDamage(u, StatusId.Burn, 2.5f, DamageFlags.Quiet | DamageFlags.OverTime);
            if (s.Has(StatusId.Swallowed)) PulseDamage(u, StatusId.Swallowed, 15f, DamageFlags.Pure | DamageFlags.Quiet | DamageFlags.OverTime);
            if (s.Has(StatusId.Pinned)) PulseDamage(u, StatusId.Pinned, 12.5f, DamageFlags.OverTime);
            if (!u.C.Alive) return;
            if (s.Has(StatusId.Tether)) PulseHeal(u, StatusId.Tether, 12.5f);
            if (s.Has(StatusId.Hidden)) PulseHeal(u, StatusId.Hidden, 10f);
        }

        void PulseDamage(Unit u, StatusId id, float fallback, DamageFlags flags)
        {
            if (!u.C.Alive) return;
            var src = UnitAt(u.StatusSrc[(int)id]);
            var slot = u.StatusSlot[(int)id];
            float amt = src != null ? src.Data(slot).Get(AbilityKeys.DamagePerPulse, fallback) : fallback;
            Damage(src, u, amt, src != null ? src.Position : u.Position, flags, slot);
        }

        void PulseHeal(Unit u, StatusId id, float fallback)
        {
            var src = UnitAt(u.StatusSrc[(int)id]);
            float amt = src != null ? src.Data(u.StatusSlot[(int)id]).Get(AbilityKeys.HealPerPulse, fallback) : fallback;
            Heal(src, u, amt);
        }

        // ---- kills and revives --------------------------------------------------------------------------------

        void Kill(Unit victim, Unit killer)
        {
            victim.SyncCombatant();
            var kr = KillRules.Apply(victim.C, killer?.C, Time, _combatants);
            EndDash(victim, false);
            victim.Vel = Vector3.zero;
            victim.Cc.enabled = false;
            ClearLinks(victim);
            _ghostDirty = true;
            victim.Visual?.PlayDeath();

            // Copper Palace (and the serpent lair) stop when their owner dies.
            foreach (var z in _zones) if (z.Owner == victim && z.Spec.Kind == ZoneKind.Dome) z.Dead = true;

            _mode.OnKilled(victim, killer);
            var rep = new KillReport
            {
                Result = kr,
                KillerHero = killer != null ? killer.C.HeroKey : "", VictimHero = victim.C.HeroKey,
                KillerTeam = killer != null ? killer.C.Team : -1, VictimTeam = victim.C.Team,
                Position = victim.Position,
            };
            Events.RaiseKilled(rep);
            Events.RaiseFx(new FxCue(FxIds.Death, victim.Position, TeamColor(victim.C.Team), 1f, 1f) { UnitIndex = victim.C.Index });
            Events.RaiseSound(new SoundCue(SoundIds.Death, victim.Position));
        }

        /// <summary>Release everyone this unit swallowed, rode or tethered (death, respawn, hero change).</summary>
        void ClearLinks(Unit u)
        {
            foreach (var o in _units)
            {
                if (o == u) continue;
                if (o.C.Status.Has(StatusId.Swallowed) && o.StatusSrc[(int)StatusId.Swallowed] == u.C.Index) { o.C.Status.Remove(StatusId.Swallowed); SpitOut(o); }
                if (o.C.Status.Has(StatusId.Pinned) && o.StatusSrc[(int)StatusId.Pinned] == u.C.Index) o.C.Status.Remove(StatusId.Pinned);
                if (o.C.Status.Has(StatusId.Riding) && RideTarget(o) == null) RemoveStatus(o, StatusId.Riding);
            }
            for (int i = 0; i < u.StatusSrc.Length; i++) u.StatusSrc[i] = -1;
            u.ExtraVel = Vector3.zero;
        }

        internal void Revive(Unit by, Unit u, float healthFraction, float overhealth, float invuln)
        {
            if (u == null || u.C.Alive) return;
            KillRules.Revive(u.C, healthFraction, overhealth, invuln);
            var p = new Vector3(u.C.DeathX, 0f, u.C.DeathZ);
            p.y = GroundY(p.x, p.z);
            u.ResetMotion();
            u.Cc.enabled = true;
            u.Teleport(p);
            u.Visual?.Revive();
            _ghostDirty = true;
            Events.RaiseUnitSpawned(u);
            Events.RaiseFx(new FxCue(FxIds.Pillar, p, Color.white, 1f, 1.2f) { UnitIndex = u.C.Index });
        }

        // ---- dashes -------------------------------------------------------------------------------------------

        internal void StartDash(Unit u, DashSpec d)
        {
            if (u == null || !u.C.Alive) return;
            var s = u.C.Status;
            if (s.Has(StatusId.Root) || s.Has(StatusId.Swallowed) || s.Has(StatusId.Hidden)) return;
            u.Dashing = true;
            u.Dash = d;
            u.DashT = 0f;
            u.DashTrailT = 0f;
            u.DashHit.Clear();
            var dir = new Vector3(d.DirX, 0f, d.DirZ);
            u.DashDir = dir.sqrMagnitude > 1e-6f ? dir.normalized : SimMath.Forward(u.YawRad);
            if (d.JumpUp > 0f) { u.Vel.y = d.JumpUp; u.Grounded = false; }
        }

        internal void EndDash(Unit u, bool landed)
        {
            if (u == null || !u.Dashing) return;
            u.Dashing = false;
            var spec = u.Dash;
            u.Vel.x *= 0.3f;
            u.Vel.z *= 0.3f;
            if (u.C.Alive && u.Kit is IDashEndHandler h) h.OnDashEnd(u.Ctx.Begin(spec.Slot), spec, landed);
        }

        void StepDashes(float dt)
        {
            for (int i = 0; i < _units.Count; i++)
            {
                var u = _units[i];
                if (!u.Dashing) continue;
                var d = u.Dash;
                u.DashT += dt;

                if (d.ContactDamage > 0f || d.ContactHeal > 0f)
                {
                    foreach (var e in _units)
                    {
                        if (!e.C.Alive || e.C.Team == u.C.Team || u.DashHit.Contains(e.C.Index)) continue;
                        if (SimMath.Dist2D(e.Position, u.Position) >= u.Radius + e.Radius + d.ContactPad) continue;
                        u.DashHit.Add(e.C.Index);
                        if (d.ContactDamage > 0f) Damage(u, e, d.ContactDamage, u.Position, DamageFlags.Ability | DamageFlags.Melee, d.Slot);
                        if (d.ContactHeal > 0f) Heal(u, u, d.ContactHeal);
                    }
                }

                var data = u.Data(d.Slot);
                if (data.TryGet(AbilityKeys.TrailHaste, out _))
                {
                    u.DashTrailT -= dt;
                    if (u.DashTrailT <= 0f)
                    {
                        u.DashTrailT += data.Get(AbilityKeys.TrailInterval, DashTrailInterval);
                        AddZone(u, new ZoneSpec { Kind = ZoneKind.Trail, X = u.Position.x, Z = u.Position.z, Radius = DashTrailRadius, Life = DashTrailLife, Slot = d.Slot });
                    }
                }

                if (u.DashT >= d.Duration) EndDash(u, u.Grounded);
                else if (d.EndAfter > 0f && u.DashT >= d.EndAfter && u.Grounded) EndDash(u, true);
            }
        }

        internal void Dig(float x, float z, float radiusFlat)
        {
            if (World == null) return;
            World.Dig(x, z, radiusFlat);
            Events.RaiseCraterDug(new CraterInfo(x, z, radiusFlat));
        }
    }
}
