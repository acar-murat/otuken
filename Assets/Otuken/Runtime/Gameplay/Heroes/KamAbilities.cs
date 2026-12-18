using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Kara Kam, support (SPEC 2.6.12). Spirit Drum aura is run by the sim; his bolts never heal allies.</summary>
    internal sealed class KamAbilities : HeroAbilities
    {
        public override string HeroKey => "kam";

        // Drumbeat: Kam and every ally within 6 m heal 30 and get haste 0.25 for 3 s.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var u in Moves.AlliesIn(ctx, ctx.Caster.Position, a.Radius).ToArray())
            {
                ctx.Heal(u, a.Heal);
                Moves.GiveStatuses(ctx, u);
            }
            Moves.Burst(ctx, ctx.Caster.Position, a.Radius, FxIds.Ring);
            ctx.Sound(new SoundCue(SoundIds.Heal, ctx.Caster.Position));
            return true;
        }

        // Spirit Call: the picked ally if hurt (< 98%) or with overhealth below 30; else the most hurt other ally
        // (< 98%) within 15 m with sight; else fail. Heal 80, overhealth at least 30.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            float frac = a.Get(AbilityKeys.FallbackHpFraction, 0.98f);
            var t = Moves.Pick(ctx, false);
            if (t != null && !(t.State.HealthFraction < frac || t.State.Overhealth < a.Get(AbilityKeys.NeedOverhealthBelow, 30f))) t = null;
            t = t ?? Moves.MostHurtAlly(ctx, a.Get(AbilityKeys.FallbackRange, 15f), frac);
            if (t == null) return false;
            ctx.Heal(t, a.Heal);
            ctx.GrantOverhealth(t, a.Get(AbilityKeys.Overhealth, 30f));
            ctx.Fx(new FxCue(FxIds.Beam, ctx.Caster.Chest, new Color(0.85f, 0.64f, 0.25f), 0.08f, 0.4f) { Target = t.Chest, UnitIndex = ctx.Caster.Index });
            return true;
        }

        // Trance: foes within 10 m touching him or within 60 degrees of his facing, with sight: blind 1.5 s, slow 0.3.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var e in Moves.Cone(ctx, a.Range, a.Arc, a.LineOfSight)) Moves.GiveStatuses(ctx, e);
            Moves.Burst(ctx, ctx.Caster.Position, a.Range * 0.5f, FxIds.Smoke);
            return true;
        }

        // Spirit Shield: allies within 10 m, Kam included: invulnerable at least 2.5 s and heal 50% of max health.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var u in Moves.AlliesIn(ctx, ctx.Caster.Position, a.Radius).ToArray())
            {
                ctx.Give(u, a.Status, a.StatusTime);
                ctx.Heal(u, u.State.MaxHealth * a.Get(AbilityKeys.HealFraction, 0.5f));
            }
            Moves.Burst(ctx, ctx.Caster.Position, a.Radius, FxIds.Pillar);
        }
    }
}
