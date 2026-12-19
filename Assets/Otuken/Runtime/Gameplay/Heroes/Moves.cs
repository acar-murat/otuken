using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Shared ability building blocks used by the hero classes. Everything goes through IAbilityContext, so the
    /// same code runs for players and bots, offline and on the host. Damage numbers always come from AbilityData.
    /// </summary>
    internal static class Moves
    {
        // Reused scratch list (simulation is single-threaded; never held across calls).
        static readonly List<IUnit> Scratch = new List<IUnit>(16);
        static readonly List<IUnit> Scratch2 = new List<IUnit>(16);

        public static Vector3 Facing(IUnit u) => SimMath.Forward(u.Yaw);
        static Color Col(IAbilityContext ctx) => ctx.Caster.Hero != null ? ctx.Caster.Hero.Color : Color.white;

        /// <summary>Living foes within radius of a point (results reused: copy if you need them later).</summary>
        public static List<IUnit> FoesIn(IAbilityContext ctx, Vector3 center, float radius)
        {
            ctx.Units.FoesIn(ctx.Caster, center, radius, Scratch);
            return Scratch;
        }

        public static List<IUnit> AlliesIn(IAbilityContext ctx, Vector3 center, float radius)
        {
            ctx.Units.AlliesIn(ctx.Caster, center, radius, Scratch);
            return Scratch;
        }

        /// <summary>
        /// Melee sweep (SPEC 3.2): every living foe within reach + both radii and within half the full arc of the
        /// facing. Headshot when pitch &gt; 0.05 rad and the target is within reach + attacker radius. Always swings.
        /// </summary>
        public static bool Melee(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            ctx.Units.FoesIn(c, c.Position, a.Range + c.Radius + 1f, Scratch2);
            foreach (var e in Scratch2)
            {
                float d = SimMath.Dist2D(e.Position, c.Position);
                if (d > a.Range + c.Radius + e.Radius) continue;
                float bearing = CombatMath.YawTo(c.Position.x, c.Position.z, e.Position.x, e.Position.z);
                if (d > 1e-3f && CombatMath.AngleDiff(bearing, c.Yaw) > a.Arc * 0.5f) continue;
                var flags = DamageFlags.Melee;
                if (c.Pitch > 0.05f && d <= a.Range + c.Radius) flags |= DamageFlags.Headshot;
                ctx.Damage(e, a.Damage, c.Position, flags);
            }
            ctx.Fx(new FxCue(FxIds.Swing, c.Chest, Col(ctx), a.Range + c.Radius, 0.2f) { Target = c.Chest + Facing(c), UnitIndex = c.Index });
            ctx.Sound(new SoundCue(SoundIds.Strike, c.Position));
            return true;
        }

        /// <summary>
        /// Fire the slot's projectile along the aim, lifted by AimLift and turned by yawOffset (SPEC 3.1.1: spawn at
        /// eye + dir x (r + 0.15)). Damage and speed may be overridden (Mergen's charge and down-shot).
        /// </summary>
        public static bool Shoot(IAbilityContext ctx, float yawOffset = 0f, float damage = -1f, float speedMul = 1f)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            var dir = c.AimDirection;
            float lift = a.Get(AbilityKeys.AimLift);
            if (lift != 0f) dir = (dir + new Vector3(0f, lift, 0f)).normalized;
            if (yawOffset != 0f) dir = Quaternion.AngleAxis(yawOffset * Mathf.Rad2Deg, Vector3.up) * dir;
            ctx.Shoot(new ProjectileSpec
            {
                Origin = c.Eye + dir * (c.Radius + 0.15f), Direction = dir,
                Damage = damage >= 0f ? damage : a.Damage, Speed = a.Speed * speedMul, MaxRange = a.Range, Radius = a.Radius,
                Gravity = a.Gravity, Kind = a.Projectile, Pierce = a.Pierce, Ghost = a.Ghost, Slot = a.Slot,
            });
            if (yawOffset == 0f)
            {
                ctx.Fx(new FxCue(FxIds.Muzzle, c.Eye + dir * (c.Radius + 0.15f), MatchSim.KindColor(a.Projectile), 0.3f, 0.08f) { UnitIndex = c.Index });
                ctx.Sound(new SoundCue(SoundIds.Fire, c.Position));
            }
            return true;
        }

        /// <summary>Foes within range that are within the half-angle of the facing or touching, optionally with sight.</summary>
        public static List<IUnit> Cone(IAbilityContext ctx, float range, float halfAngle, bool lineOfSight)
        {
            var c = ctx.Caster;
            ctx.Units.FoesIn(c, c.Position, range, Scratch);
            for (int i = Scratch.Count - 1; i >= 0; i--)
            {
                var e = Scratch[i];
                float d = SimMath.Dist2D(e.Position, c.Position);
                bool touching = d <= c.Radius + e.Radius;
                float bearing = CombatMath.YawTo(c.Position.x, c.Position.z, e.Position.x, e.Position.z);
                bool inCone = CombatMath.AngleDiff(bearing, c.Yaw) <= halfAngle;
                if ((!inCone && !touching) || (lineOfSight && !Sees(ctx, e))) Scratch.RemoveAt(i);
            }
            return Scratch;
        }

        /// <summary>Sight with bush concealment: foes in a bush more than 4 m away are not seen; allies always are.</summary>
        public static bool Sees(IAbilityContext ctx, IUnit target) =>
            ctx.World == null || ctx.World.CanSee(ctx.Caster.Eye, ctx.Caster.State.Team, target.Chest, target.State.Team);

        /// <summary>The slot's pick (nearest the aim line) with its own range, arc (bot arc for bots) and sight rule.</summary>
        public static IUnit Pick(IAbilityContext ctx, bool foes)
        {
            var a = ctx.Ability;
            return ctx.Units.Pick(ctx.Caster, foes, a.Range, a.ArcFor(ctx.CasterIsBot), a.LineOfSight);
        }

        public static IUnit Pick(IAbilityContext ctx, bool foes, float range, float halfAngle, bool los)
            => ctx.Units.Pick(ctx.Caster, foes, range, halfAngle, los);

        /// <summary>The most hurt other living ally below a health fraction within range, with line of sight.</summary>
        public static IUnit MostHurtAlly(IAbilityContext ctx, float range, float belowFraction)
        {
            var c = ctx.Caster;
            IUnit best = null;
            float bf = belowFraction;
            ctx.Units.AlliesIn(c, c.Position, range, Scratch2);
            foreach (var u in Scratch2)
            {
                if (ReferenceEquals(u, c)) continue;
                float f = u.State.HealthFraction;
                if (f < bf && Sees(ctx, u)) { bf = f; best = u; }
            }
            return best;
        }

        /// <summary>Give the slot's main and second statuses (time, value) to a unit.</summary>
        public static void GiveStatuses(IAbilityContext ctx, IUnit target)
        {
            var a = ctx.Ability;
            if (a.Status != StatusId.None)
            {
                if (a.StatusValue != 0f) ctx.Give(target, a.Status, a.StatusTime, a.StatusValue);
                else ctx.Give(target, a.Status, a.StatusTime);
            }
            if (a.Status2 != StatusId.None)
            {
                if (a.Status2Value != 0f) ctx.Give(target, a.Status2, a.Status2Time, a.Status2Value);
                else ctx.Give(target, a.Status2, a.Status2Time);
            }
        }

        /// <summary>Knock-back so the eased horizontal velocity travels about <paramref name="metres"/> (v = d x 12).</summary>
        public static Vector3 Knock(Vector3 from, IUnit target, float metres, float up)
            => SimMath.FlatDir(from, target.Position) * (metres * WorldConst.Acceleration) + Vector3.up * up;

        public static DashSpec Dash(IAbilityContext ctx, Vector3 dir, float speed)
        {
            var a = ctx.Ability;
            return new DashSpec
            {
                DirX = dir.x, DirZ = dir.z, Speed = speed, Duration = a.Duration,
                JumpUp = a.Get(AbilityKeys.JumpUp), EndAfter = a.Get(AbilityKeys.EndAfter),
                ContactDamage = 0f, ContactPad = a.Get(AbilityKeys.ContactPad, 0.3f),
                Steerable = a.Get(AbilityKeys.Steerable) > 0f, Slot = a.Slot,
            };
        }

        public static void Burst(IAbilityContext ctx, Vector3 at, float radius, string fx = FxIds.Shockwave)
            => ctx.Fx(new FxCue(fx, at, Col(ctx), radius, 0.6f) { UnitIndex = ctx.Caster.Index });

        public static void SelfFx(IAbilityContext ctx, string fx, float size = 1f, float duration = 0.6f)
            => ctx.Fx(new FxCue(fx, ctx.Caster.Position, Col(ctx), size, duration) { UnitIndex = ctx.Caster.Index });

        public static void UltSound(IAbilityContext ctx) => ctx.Sound(new SoundCue(SoundIds.Ult, ctx.Caster.Position));
    }
}
