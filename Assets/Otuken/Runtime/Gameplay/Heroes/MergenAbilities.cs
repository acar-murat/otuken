using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Mergen, ranged damage (SPEC 2.6.3). Seventh Floor lives in Core's DamagePipeline.</summary>
    internal sealed class MergenAbilities : HeroAbilities
    {
        float _lastFire = -999f;

        public override string HeroKey => "mergen";

        // Bow: damage lerps 30 -> 60 over 1 s after a 0.4 s delay without firing; aiming down (pitch < -0.05) x1.25 speed.
        protected override bool Fire(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            float since = ctx.Time - _lastFire;
            _lastFire = ctx.Time;
            float k = Mathf.Clamp01((since - a.Get(AbilityKeys.ChargeDelay, 0.4f)) / a.Get(AbilityKeys.ChargeTime, 1f));
            float dmg = Mathf.Lerp(a.Damage, a.Get(AbilityKeys.ChargeMax, 60f), k);
            float speed = ctx.Caster.Pitch < a.Get(AbilityKeys.DownAimPitch, -0.05f) ? a.Get(AbilityKeys.DownAimSpeedMul, 1.25f) : 1f;
            return Moves.Shoot(ctx, 0f, dmg, speed);
        }

        // Hunter's Snare: lobbed; lands as a snare zone (max 2, oldest expires: enforced by the sim from MaxActive).
        protected override bool Alt(IAbilityContext ctx) => Moves.Shoot(ctx);

        // Judgment: mark the picked foe; no target = fail.
        protected override bool Skill1(IAbilityContext ctx)
        {
            var t = Moves.Pick(ctx, true);
            if (t == null) return false;
            Moves.GiveStatuses(ctx, t);
            ctx.Fx(new FxCue(FxIds.Beam, ctx.Caster.Eye, new Color(0.6f, 1f, 0.5f), 0.1f, 0.3f) { Target = t.Chest, UnitIndex = ctx.Caster.Index });
            return true;
        }

        // White Horse: kit speed x 2.9 for 0.8 s along velocity (if > 0.5 m/s) or facing, steerable.
        protected override bool Skill2(IAbilityContext ctx)
        {
            var a = ctx.Ability;
            var c = ctx.Caster;
            var v = SimMath.Flat(c.Velocity);
            var dir = v.magnitude > a.Get(AbilityKeys.MinVelocity, 0.5f) ? v.normalized : Moves.Facing(c);
            float speed = c.Hero != null ? c.Hero.Stats.MoveSpeed * a.Get(AbilityKeys.SpeedMul, 2.9f) : a.Speed;
            ctx.StartDash(Moves.Dash(ctx, dir, speed));
            return true;
        }

        // Arrow of Tengri: piercing ghost arrow; homing and trench come from its data, run by the sim.
        protected override void Ult(IAbilityContext ctx) => Moves.Shoot(ctx);

        public override void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target)
        {
            if (spec.Slot != AbilitySlot.Alt) return;
            var a = ctx.Ability;
            ctx.AddZone(new ZoneSpec
            {
                Kind = ZoneKind.Snare, X = at.x, Z = at.z, Radius = a.Get(AbilityKeys.ZoneRadius, 1.3f),
                Life = a.Get(AbilityKeys.ZoneLife, 20f), Slot = AbilitySlot.Alt,
            });
        }
    }
}
