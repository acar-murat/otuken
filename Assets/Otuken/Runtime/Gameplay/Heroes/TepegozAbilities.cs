using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Tepegöz, tank (SPEC 2.6.5). Giant (headshots x3) is his HeadshotMul in Core.</summary>
    internal sealed class TepegozAbilities : HeroAbilities
    {
        public override string HeroKey => "tepegoz";

        // Stamp: foes in the 0.7 rad cone within 6 m with sight take 35 and slow 0.4 for 2 s.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var e in Moves.Cone(ctx, a.Range, a.Arc, a.LineOfSight).ToArray())
            {
                ctx.Damage(e, a.Damage, c.Position);
                Moves.GiveStatuses(ctx, e);
            }
            Moves.Burst(ctx, c.Position + Moves.Facing(c) * 2f, a.Range * 0.5f, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, c.Position));
            return true;
        }

        // The Peri's Ring: only headshots (or pure damage) hurt him for 5 s.
        protected override bool Skill1(IAbilityContext ctx)
        {
            Moves.GiveStatuses(ctx, ctx.Caster);
            Moves.SelfFx(ctx, FxIds.Ring, 1.5f, ctx.Ability.StatusTime);
            return true;
        }

        // Toll of Sheep: swallow the foe nearest the aim within 3.8 m / 0.9 rad. Carry, pure pulses and spit-out are
        // run by the sim from this slot's data. No target = fail.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = Moves.Pick(ctx, true, a.Range, a.Arc, false);
            if (t == null || t.State.Status.Has(StatusId.Swallowed)) return false;
            ctx.Give(t, a.Status, a.StatusTime);
            ctx.Sound(new SoundCue(SoundIds.Strike, ctx.Caster.Position));
            return true;
        }

        // Earthshaker: crater r 3 under him; foes within 4.625 m: stun 1.6 s SET, 6 m/s up, pushed 1.48 m, 70 damage.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            var ex = ctx.Ex();
            ctx.Dig(c.Position.x, c.Position.z, a.Get(AbilityKeys.Crater, 3f));
            foreach (var e in Moves.FoesIn(ctx, c.Position, a.Radius).ToArray())
            {
                ex.SetStatus(e, StatusId.Stun, a.StatusTime);
                ctx.Push(e, Moves.Knock(c.Position, e, a.Get(AbilityKeys.Push, 1.48f), a.Get(AbilityKeys.LaunchUp, 6f)));
                ctx.Damage(e, a.Damage, c.Position, DamageFlags.Ability | DamageFlags.Melee);
            }
            Moves.Burst(ctx, c.Position, a.Radius, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, c.Position, true, -1, 1.3f));
        }
    }
}
