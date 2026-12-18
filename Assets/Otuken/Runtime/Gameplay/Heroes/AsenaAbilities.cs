using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Asena, melee damage (SPEC 2.6.2). Sole Survivor lives in Core's DamagePipeline.</summary>
    internal sealed class AsenaAbilities : HeroAbilities
    {
        public override string HeroKey => "asena";

        protected override bool Alt(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Sirius: foes in the 0.55 rad cone (or touching) within 12 m with sight: blind 2 s, reveal 4 s.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var e in Moves.Cone(ctx, a.Range, a.Arc, a.LineOfSight)) Moves.GiveStatuses(ctx, e);
            Moves.Burst(ctx, ctx.Caster.Eye, a.Range * 0.25f, FxIds.Beam);
            return true;
        }

        // The Way Out: 20 m/s for 0.26 s, 45 per foe touched, 0.2 s invulnerable; the sim drops the trail zones.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            ctx.Give(ctx.Caster, StatusId.Invuln, a.Get(AbilityKeys.Invuln, 0.2f));
            var d = Moves.Dash(ctx, Moves.Facing(ctx.Caster), a.Speed);
            d.ContactDamage = a.Damage;
            ctx.StartDash(d);
            return true;
        }

        // Leader of the Pack: 3 spirit wolves 0.6 m ahead at -0.7, 0, +0.7 rad; allies within 15 m get haste and sight.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            int n = (int)a.Get(AbilityKeys.SummonCount, 3f);
            float spread = a.Get(AbilityKeys.SummonSpread, 0.7f);
            for (int i = 0; i < n; i++)
            {
                float yaw = c.Yaw + (i - (n - 1) * 0.5f) * spread;
                ctx.Summon(new SummonSpec
                {
                    Kind = SummonKind.SpiritWolf, Position = c.Position + SimMath.Forward(yaw) * a.Get(AbilityKeys.SummonAhead, 0.6f), Yaw = yaw,
                    Life = a.Get(AbilityKeys.SummonLife, 7f), Speed = a.Get(AbilityKeys.SummonSpeed, 5.365f),
                    TurnRate = a.Get(AbilityKeys.SummonTurnRate, 10f), HuntRange = a.Get(AbilityKeys.SummonHuntRange, 16.65f),
                    Bite = a.Get(AbilityKeys.SummonBite, 14f), BiteInterval = a.Get(AbilityKeys.SummonBiteInterval, 0.45f),
                    BitePad = a.Get(AbilityKeys.SummonBitePad, 0.2f), ShapeHeroKey = "asena",
                });
            }
            foreach (var u in Moves.AlliesIn(ctx, c.Position, a.Radius)) Moves.GiveStatuses(ctx, u);
            Moves.Burst(ctx, c.Position, a.Radius, FxIds.Ring);
        }
    }
}
