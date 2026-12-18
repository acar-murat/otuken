using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Bozkurt, melee damage (SPEC 2.6.9). Pack Sense lives in Core's DamagePipeline.</summary>
    internal sealed class BozkurtAbilities : HeroAbilities
    {
        public override string HeroKey => "bozkurt";

        // Howl: picked foe within 25 m: reveal 5 s, mark 4 s. No target = fail.
        protected override bool Alt(IAbilityContext ctx)
        {
            var t = Moves.Pick(ctx, true);
            if (t == null) return false;
            Moves.GiveStatuses(ctx, t);
            ctx.Fx(new FxCue(FxIds.Ring, t.Position, new Color(0.56f, 0.66f, 0.74f), 1f, 0.6f) { UnitIndex = t.Index });
            return true;
        }

        // Ergenekon Path: a trail zone (r 2.2, 4 s) at the start, then the wolf dash (40 per foe; the sim drops the
        // shared 1.4 m / 5 s trails every 0.07 s). No invulnerability.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var p = ctx.Caster.Position;
            ctx.AddZone(new ZoneSpec { Kind = ZoneKind.Trail, X = p.x, Z = p.z, Radius = a.Get(AbilityKeys.TrailRadius, 2.2f), Life = a.Get(AbilityKeys.TrailLife, 4f), Slot = a.Slot });
            var d = Moves.Dash(ctx, Moves.Facing(ctx.Caster), a.Speed);
            d.ContactDamage = a.Damage;
            ctx.StartDash(d);
            return true;
        }

        // Keen Nose: every foe within 20 m revealed 4 s; he gets haste 0.3 for 3 s. Never fails.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            foreach (var e in Moves.FoesIn(ctx, ctx.Caster.Position, a.Radius)) ctx.Give(e, a.Status, a.StatusTime);
            ctx.Give(ctx.Caster, a.Status2, a.Status2Time, a.Status2Value);
            Moves.Burst(ctx, ctx.Caster.Position, a.Radius, FxIds.Ring);
            return true;
        }

        // Grey Wolf's Road: allies within 14 m haste 0.35 / 6 s and overhealth >= 50; foes within 30 m revealed 6 s.
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var u in Moves.AlliesIn(ctx, c.Position, a.Get(AbilityKeys.AllyRadius, a.Radius)))
            {
                ctx.Give(u, a.Status, a.StatusTime, a.StatusValue);
                ctx.GrantOverhealth(u, a.Get(AbilityKeys.Overhealth, 50f));
            }
            foreach (var e in Moves.FoesIn(ctx, c.Position, a.Get(AbilityKeys.FoeRadius, 30f))) ctx.Give(e, a.Status2, a.Status2Time);
            Moves.Burst(ctx, c.Position, a.Radius, FxIds.Ring);
        }
    }
}
