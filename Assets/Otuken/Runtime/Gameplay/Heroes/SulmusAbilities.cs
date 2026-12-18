using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Şulmus, ranged damage (SPEC 2.6.7). Tempter lives in Core's DamagePipeline.</summary>
    internal sealed class SulmusAbilities : HeroAbilities
    {
        const float CometHeight = 24f, CometRadius = 0.3f;

        public override string HeroKey => "sulmus";

        // Hex Fan: 5 bolts at yaw offsets -2..+2 x 0.12 rad.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            int n = (int)a.Get(AbilityKeys.Count, 5f);
            float spread = a.Get(AbilityKeys.Spread, 0.12f);
            for (int i = 0; i < n; i++) Moves.Shoot(ctx, (i - (n - 1) * 0.5f) * spread);
            ctx.Sound(new SoundCue(SoundIds.Fire, ctx.Caster.Position));
            return true;
        }

        // Lead Astray: a unit hit gets astray 2.5 s (OnImpact).
        protected override bool Skill1(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Up From Below: under 1.5 s and a steerable dash at 2 x speed.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            ctx.Give(c, a.Status, a.StatusTime);
            float speed = c.Hero != null ? c.Hero.Stats.MoveSpeed * a.Get(AbilityKeys.SpeedMul, 2f) : a.Speed;
            ctx.StartDash(Moves.Dash(ctx, Moves.Facing(c), speed));
            return true;
        }

        // Black Comet: aim point (bot: the foe it aims at; player: first world hit of a 45 m ray; else 20 m ahead),
        // clamped to the field. The comet falls for 1.2 s as a projectile from above; the blast is in OnImpact.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            Vector3 point;
            IUnit target = ctx.CasterIsBot ? Moves.Pick(ctx, true, a.Get(AbilityKeys.AimRay, 45f), 0.6f, false) : null;
            if (target != null) point = target.Position;
            else if (ctx.World != null && ctx.World.Raycast(c.Eye, c.AimDirection, a.Get(AbilityKeys.AimRay, 45f), out var hit, out _)) point = hit;
            else point = c.Position + Moves.Facing(c) * a.Get(AbilityKeys.FallbackAhead, 20f);
            point = ctx.World != null ? ctx.World.ClampToField(point, 0f) : point;
            if (ctx.World != null) point.y = ctx.World.GroundHeight(point.x, point.z);
            float fall = a.Get(AbilityKeys.FallTime, a.Duration > 0f ? a.Duration : 1.2f);
            ctx.Shoot(new ProjectileSpec
            {
                Origin = point + Vector3.up * CometHeight, Direction = Vector3.down, Damage = 0f,
                Speed = CometHeight / fall, MaxRange = CometHeight + 4f, Radius = CometRadius,
                Kind = ProjectileKind.Curse, Pierce = true, Ghost = false, Slot = AbilitySlot.Ult,
            });
            ctx.Fx(new FxCue(FxIds.Comet, point + Vector3.up * CometHeight, new Color(0.5f, 0.2f, 0.9f), a.Radius, fall) { Target = point, UnitIndex = c.Index });
        }

        public override void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target)
        {
            var a = ctx.Ability;
            if (spec.Slot == AbilitySlot.Skill1)
            {
                if (target != null && target.State.Team != ctx.Caster.State.Team) ctx.Give(target, a.Status, a.StatusTime);
                return;
            }
            if (spec.Slot != AbilitySlot.Ult || target != null) return;
            // Blast: crater r 3; foes within 4.5 m take 130 x (1 - 0.6 d / 4.5) and 5 m/s up.
            ctx.Dig(at.x, at.z, a.Get(AbilityKeys.Crater, 3f));
            float falloff = a.Get(AbilityKeys.Falloff, 0.6f);
            foreach (var e in Moves.FoesIn(ctx, at, a.Radius).ToArray())
            {
                float d = SimMath.Dist2D(e.Position, at);
                ctx.Damage(e, a.Damage * (1f - falloff * d / a.Radius), at);
                ctx.Push(e, Vector3.up * a.Get(AbilityKeys.LaunchUp, 5f));
            }
            Moves.Burst(ctx, at, a.Radius, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, at, true, -1, 1.3f));
        }
    }
}
