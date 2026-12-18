using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Erlik, support (SPEC 2.6.8). Tribute lives in Core's KillRules.</summary>
    internal sealed class ErlikAbilities : HeroAbilities
    {
        public override string HeroKey => "erlik";

        // Anvil Strike: foes in the 0.9 rad cone within 3 m: 40 damage, 5 m/s up, pushed 1.6 m outward.
        protected override bool Alt(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            foreach (var e in Moves.Cone(ctx, a.Range, a.Arc, a.LineOfSight).ToArray())
            {
                ctx.Damage(e, a.Damage, c.Position);
                ctx.Push(e, Moves.Knock(c.Position, e, a.Get(AbilityKeys.Push, 1.6f), a.Get(AbilityKeys.LaunchUp, 5f)));
            }
            Moves.Burst(ctx, c.Position + Moves.Facing(c) * 1.5f, a.Range * 0.5f, FxIds.Sparks);
            ctx.Sound(new SoundCue(SoundIds.Strike, c.Position));
            return true;
        }

        // Judge of the Dead: never fails. A shade at the nearest dead foe's death spot within 15 m in that hero's
        // shape; otherwise 1.2 m ahead in a random Erlik-side shape.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            IUnit best = null;
            float bd = a.Get(AbilityKeys.SearchRange, 15f);
            foreach (var u in ctx.Units.Units)
            {
                var s = u.State;
                if (s.Alive || s.Team == c.State.Team) continue;
                float d = CombatMath.Distance2D(s.DeathX, s.DeathZ, c.Position.x, c.Position.z);
                if (d <= bd) { bd = d; best = u; }
            }
            Vector3 pos;
            string shape;
            if (best != null)
            {
                pos = new Vector3(best.State.DeathX, c.Position.y, best.State.DeathZ);
                shape = best.State.HeroKey;
            }
            else
            {
                pos = c.Position + Moves.Facing(c) * a.Get(AbilityKeys.FallbackAhead, 1.2f);
                shape = RandomHordeHero(ctx);
            }
            ctx.Summon(new SummonSpec
            {
                Kind = SummonKind.Shade, Position = pos, Yaw = c.Yaw, Life = a.Get(AbilityKeys.SummonLife, 8f),
                Speed = a.Get(AbilityKeys.SummonSpeed, 4.44f), TurnRate = 10f, HuntRange = 16.65f,
                Bite = a.Get(AbilityKeys.SummonBite, 18f), BiteInterval = a.Get(AbilityKeys.SummonBiteInterval, 0.5f),
                BitePad = 0.2f, ShapeHeroKey = shape,
            });
            return true;
        }

        static string RandomHordeHero(IAbilityContext ctx)
        {
            var all = HeroCatalog.All;
            int n = 0;
            foreach (var h in all) if (h.Stats.Side == Side.ErlikHorde) n++;
            int pick = Mathf.Min(n - 1, (int)(ctx.Ex().Random01() * n));
            foreach (var h in all) if (h.Stats.Side == Side.ErlikHorde && pick-- == 0) return h.Stats.Key;
            return "erlik";
        }

        // Hidden Soil: the ally nearest his aim within 15 m / 0.4 rad, else himself. Heal pulses run in the sim.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var t = Moves.Pick(ctx, false) ?? ctx.Caster;
            ctx.Give(t, a.Status, a.StatusTime);
            ctx.Fx(new FxCue(FxIds.Smoke, t.Position, new Color(0.45f, 0.3f, 0.2f), 1f, 0.6f) { UnitIndex = t.Index });
            return true;
        }

        // Copper Palace: dome zone at his feet (stops early if he dies: sim).
        protected override void Ult(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var p = ctx.Caster.Position;
            ctx.AddZone(new ZoneSpec { Kind = ZoneKind.Dome, X = p.x, Z = p.z, Radius = a.Radius, Life = a.Duration, Slot = AbilitySlot.Ult });
        }

        // Tamu Fire: a unit hit burns 3 s; on any impact allies within 2.5 m of the point, Erlik included, heal 12.
        public override void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target)
        {
            if (spec.Slot != AbilitySlot.Fire) return;
            var a = ctx.Ability;
            if (target != null && target.State.Team != ctx.Caster.State.Team) ctx.Give(target, a.Status, a.StatusTime);
            foreach (var u in Moves.AlliesIn(ctx, at, a.Get(AbilityKeys.ImpactHealRadius, 2.5f)).ToArray()) ctx.Heal(u, a.Get(AbilityKeys.ImpactHeal, 12f));
        }
    }
}
