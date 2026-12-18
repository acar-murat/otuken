using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Albastı, melee damage (SPEC 2.6.6). Guilt lives in Core's DamagePipeline and KillRules.</summary>
    internal sealed class AlbastiAbilities : HeroAbilities
    {
        public override string HeroKey => "albasti";

        // Lung Thief: 17 m/s lunge for 0.2 s; 35 per foe touched and she heals 35 per foe hit.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var d = Moves.Dash(ctx, Moves.Facing(ctx.Caster), a.Speed);
            d.ContactDamage = a.Damage;
            d.ContactHeal = a.Heal;
            ctx.StartDash(d);
            return true;
        }

        // Ride the Chest: pick a foe within 9 m (0.5 rad, bots 0.8); fail if already pinned. Pulses, carry and the
        // throw at the end are run by the sim from this slot's data.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = Moves.Pick(ctx, true);
            if (t == null || t.State.Status.Has(StatusId.Pinned) || t.State.Status.Untouchable) return false;
            ctx.Give(t, a.Status, a.StatusTime);
            ctx.Give(ctx.Caster, a.Status2, a.Status2Time);
            return true;
        }

        // Shapeshift: a random enemy unit's hero (different from hers); fail if none. The disguise value is the
        // catalog index + 1 of the shape. Fire, alt, skill or ult breaks it (sim).
        protected override bool Skill2(IAbilityContext ctx)
        {
            var c = ctx.Caster;
            int count = 0;
            foreach (var u in ctx.Units.Units) if (Valid(c, u)) count++;
            if (count == 0) return false;
            int pick = Mathf.Min(count - 1, (int)(ctx.Ex().Random01() * count));
            foreach (var u in ctx.Units.Units)
            {
                if (!Valid(c, u) || pick-- > 0) continue;
                var a = ctx.Ability;
                ctx.Give(c, a.Status, a.StatusTime, HeroCatalog.IndexOf(u.State.HeroKey) + 1);
                ctx.Give(c, a.Status2, a.Status2Time, a.Status2Value);
                Moves.SelfFx(ctx, FxIds.Smoke, 1.2f, 0.6f);
                return true;
            }
            return false;
        }

        static bool Valid(IUnit me, IUnit u) => u.State.Team != me.State.Team && u.State.HeroKey != me.State.HeroKey;

        // Nightmare: every foe within 16 m, no sight needed.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var e in Moves.FoesIn(ctx, ctx.Caster.Position, a.Radius)) Moves.GiveStatuses(ctx, e);
            Moves.Burst(ctx, ctx.Caster.Position, a.Radius, FxIds.Smoke);
        }
    }
}
