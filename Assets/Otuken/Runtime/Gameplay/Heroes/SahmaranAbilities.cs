using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Şahmaran, ranged control (SPEC 2.6.11). Venom (NoHeal on every hit) lives in Core's DamagePipeline.</summary>
    internal sealed class SahmaranAbilities : HeroAbilities
    {
        public override string HeroKey => "sahmaran";

        // Venom Spit: lobbed, no damage; leaves a poison pool with ember rules (OnImpact).
        protected override bool Alt(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Serpent's Gaze: picked foe within 14 m: root 1.5 s (cancels dashes in the sim), reveal 3 s. No target = fail.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var t = Moves.Pick(ctx, true);
            if (t == null) return false;
            Moves.GiveStatuses(ctx, t);
            ctx.Ex().CancelDash(t);
            ctx.Fx(new FxCue(FxIds.Beam, ctx.Caster.Eye, new Color(0.35f, 0.85f, 0.3f), 0.1f, 0.3f) { Target = t.Chest, UnitIndex = ctx.Caster.Index });
            return true;
        }

        // Shed Skin: remove slow, root, burn and noheal, then heal 60, haste 0.5 / 2 s, invulnerable at least 0.4 s.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            var ex = ctx.Ex();
            ex.RemoveStatus(c, StatusId.Slow);
            ex.RemoveStatus(c, StatusId.Root);
            ex.RemoveStatus(c, StatusId.Burn);
            ex.RemoveStatus(c, StatusId.NoHeal);
            ctx.Heal(c, a.Heal);
            Moves.GiveStatuses(ctx, c);
            Moves.SelfFx(ctx, FxIds.Smoke, 1f, 0.5f);
            return true;
        }

        // Queen of Serpents: dome zone (Copper Palace rules) of radius 6 for 6 s.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var p = ctx.Caster.Position;
            ctx.AddZone(new ZoneSpec { Kind = ZoneKind.Dome, X = p.x, Z = p.z, Radius = a.Radius, Life = a.Duration, Slot = AbilitySlot.Ult });
        }

        public override void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target)
        {
            if (spec.Slot != AbilitySlot.Alt) return;
            var a = ctx.Ability;
            ctx.AddZone(new ZoneSpec
            {
                Kind = ZoneKind.Ember, X = at.x, Z = at.z, Radius = a.Get(AbilityKeys.ZoneRadius, 3f),
                Life = a.Get(AbilityKeys.ZoneLife, 4f), Slot = AbilitySlot.Alt,
            });
        }
    }
}
