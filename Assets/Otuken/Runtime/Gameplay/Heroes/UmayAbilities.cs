using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Umay, support (SPEC 2.6.4). Her aura (She Is Near) is run by the sim from the passive data.</summary>
    internal sealed class UmayAbilities : HeroAbilities
    {
        public override string HeroKey => "umay";

        // Mother's Blessing: 90 to every ally within 4.4 m, Umay included.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var u in Moves.AlliesIn(ctx, ctx.Caster.Position, a.Radius)) ctx.Heal(u, a.Heal);
            Moves.Burst(ctx, ctx.Caster.Position, a.Radius, FxIds.Ring);
            ctx.Sound(new SoundCue(SoundIds.Heal, ctx.Caster.Position));
            return true;
        }

        // Cradle String: picked ally, else the most hurt other ally (< 98%) within 15 m with sight, else fail.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = Moves.Pick(ctx, false) ?? Moves.MostHurtAlly(ctx, a.Get(AbilityKeys.FallbackRange, 15f), a.Get(AbilityKeys.FallbackHpFraction, 0.98f));
            if (t == null) return false;
            ctx.Give(t, a.Status, a.StatusTime);   // pulses, pull and break are run by the sim from this slot's data
            ctx.Fx(new FxCue(FxIds.Beam, ctx.Caster.Chest, new Color(1f, 0.92f, 0.7f), 0.08f, a.StatusTime) { Target = t.Chest, UnitIndex = ctx.Caster.Index });
            return true;
        }

        // Od Ana's Spark: lobbed ember that leaves an ember zone.
        protected override bool Skill2(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Return of the Soul: revive dead allies whose death spot is within 15 m; living allies within 6 m: health to
        // max (health pool only), invulnerability at least 2 s.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            var ex = ctx.Ex();
            float range = a.Get(AbilityKeys.ReviveRange, 15f);
            foreach (var u in ctx.Units.Units)
            {
                var s = u.State;
                if (s.Alive || s.Team != c.State.Team) continue;
                if (CombatMath.Distance2D(s.DeathX, s.DeathZ, c.Position.x, c.Position.z) > range) continue;
                ex.Revive(u, a.Get(AbilityKeys.ReviveHealthFraction, 0.5f), a.Get(AbilityKeys.ReviveOverhealth, 50f), a.Get(AbilityKeys.ReviveInvuln, 2f));
            }
            foreach (var u in Moves.AlliesIn(ctx, c.Position, a.Get(AbilityKeys.HealRadius, a.Radius)))
            {
                ex.SetHealth(u, u.State.MaxHealth);
                ctx.Give(u, StatusId.Invuln, a.StatusTime);
            }
            Moves.Burst(ctx, c.Position, range, FxIds.Pillar);
        }

        public override void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target)
        {
            var a = ctx.Ability;
            if (spec.Slot == AbilitySlot.Fire)
            {
                // An ally hit by Tresses of Light is healed 20 and the bolt stops (SPEC 2.6.4.2).
                if (target != null && target.State.Team == ctx.Caster.State.Team) ctx.Heal(target, a.Heal);
            }
            else if (spec.Slot == AbilitySlot.Skill2)
            {
                ctx.AddZone(new ZoneSpec
                {
                    Kind = ZoneKind.Ember, X = at.x, Z = at.z, Radius = a.Get(AbilityKeys.ZoneRadius, 3f),
                    Life = a.Get(AbilityKeys.ZoneLife, 4f), Slot = AbilitySlot.Skill2,
                });
            }
        }
    }
}
