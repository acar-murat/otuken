using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Alp Er Tunga, tank (SPEC 2.6.1).</summary>
    internal sealed class AlpAbilities : HeroAbilities, IDashEndHandler
    {
        public override string HeroKey => "alp";

        // Short Axe: along normalize(aim + (0, 0.1, 0)).
        protected override bool Alt(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Felt Shield: frontal x0.15 and own speed x0.6 come from the FeltShield status in Core.
        protected override bool Skill1(IAbilityContext ctx)
        {
            Moves.GiveStatuses(ctx, ctx.Caster);
            ctx.Sound(new SoundCue(SoundIds.Shield, ctx.Caster.Position));
            return true;
        }

        // Tiger's Leap: no damage in flight; the landing hits (OnDashEnd).
        protected override bool Skill2(IAbilityContext ctx)
        {
            ctx.StartDash(Moves.Dash(ctx, Moves.Facing(ctx.Caster), ctx.Ability.Speed));
            return true;
        }

        public void OnDashEnd(IAbilityContext ctx, DashSpec spec, bool landed)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var e in Moves.FoesIn(ctx, c.Position, a.Get(AbilityKeys.LandRadius, a.Radius)).ToArray())
            {
                ctx.Damage(e, a.Damage, c.Position, DamageFlags.Ability | DamageFlags.Melee);
                ctx.Give(e, a.Status, a.StatusTime);   // stun: max with any existing stun
            }
            Moves.Burst(ctx, c.Position, a.Radius, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, c.Position));
        }

        // Lament of the Brave: Alp gets the source status; allies within 12 m get Lament and overhealth >= 75.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            ctx.Give(c, a.Status2, a.Status2Time);
            foreach (var u in Moves.AlliesIn(ctx, c.Position, a.Radius))
            {
                ctx.Give(u, a.Status, a.StatusTime);
                ctx.GrantOverhealth(u, a.Get(AbilityKeys.Overhealth, 75f));
            }
            Moves.Burst(ctx, c.Position, a.Radius, FxIds.Ring);
        }
    }
}
