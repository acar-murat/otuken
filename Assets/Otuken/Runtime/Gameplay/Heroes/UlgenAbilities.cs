using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Ülgen, ranged caster (SPEC 2.6.10). Seat of the Sky lives in Core's DamagePipeline.</summary>
    internal sealed class UlgenAbilities : HeroAbilities
    {
        public override string HeroKey => "ulgen";

        // Thunderclap: foes within 4 m take 30 and slow 0.4 for 1.5 s; shake within 6 m. Never fails.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var e in Moves.FoesIn(ctx, c.Position, a.Radius).ToArray())
            {
                ctx.Damage(e, a.Damage, c.Position);
                Moves.GiveStatuses(ctx, e);
            }
            Moves.Burst(ctx, c.Position, 6f, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, c.Position));
            return true;
        }

        // Sky Ward: player: picked ally; bot: most hurt other ally below 60% within 18 m with sight; else himself.
        // Overhealth at least 80. Never fails.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = ctx.CasterIsBot ? Moves.MostHurtAlly(ctx, a.Range, a.Get(AbilityKeys.HurtFraction, 0.6f)) : Moves.Pick(ctx, false);
            t = t ?? ctx.Caster;
            ctx.GrantOverhealth(t, a.Get(AbilityKeys.Overhealth, 80f));
            ctx.Fx(new FxCue(FxIds.Ring, t.Position, new Color(0.56f, 0.84f, 1f), 1f, 0.6f) { UnitIndex = t.Index });
            return true;
        }

        // Lightning: picked foe within 30 m: 60 damage and blind 1 s. No target = fail.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = Moves.Pick(ctx, true);
            if (t == null) return false;
            ctx.Damage(t, a.Damage, ctx.Caster.Position);
            ctx.Give(t, a.Status, a.StatusTime);
            ctx.Fx(new FxCue(FxIds.Beam, t.Position + Vector3.up * 12f, new Color(0.7f, 0.85f, 1f), 0.2f, 0.25f) { Target = t.Chest });
            return true;
        }

        // Wrath of the Sky: every foe within 9 m: 110 damage, rooted 1.2 s; shake within 14 m.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var e in Moves.FoesIn(ctx, c.Position, a.Radius).ToArray())
            {
                ctx.Damage(e, a.Damage, c.Position);
                ctx.Give(e, a.Status, a.StatusTime);
            }
            Moves.Burst(ctx, c.Position, 14f, FxIds.Shockwave);
            ctx.Sound(new SoundCue(SoundIds.Boom, c.Position, true, -1, 1.3f));
        }
    }
}
