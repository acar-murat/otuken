using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// The IAbilityContext of one unit; <see cref="Begin"/> points it at the slot being used (or whose projectile,
    /// zone or dash is resolving). Everything is forwarded to the authoritative <see cref="MatchSim"/>.
    /// </summary>
    internal sealed class AbilityContext : IAbilityContextEx
    {
        readonly MatchSim _sim;
        readonly Unit _u;
        AbilitySlot _slot;

        public AbilityContext(MatchSim sim, Unit u) { _sim = sim; _u = u; }

        public AbilityContext Begin(AbilitySlot slot) { _slot = slot; return this; }
        public AbilitySlot Slot => _slot;

        public IUnit Caster => _u;
        public AbilityData Ability => _u.Data(_slot);
        public float Time => _sim.Time;
        public bool CasterIsBot => _u.Bot;
        public IWorldQuery World => _sim.World;
        public IUnitQuery Units => _sim;

        public DamageResult Damage(IUnit target, float amount, Vector3 from, DamageFlags flags = DamageFlags.Ability)
            => _sim.Damage(_u, target as Unit, amount, from, flags, _slot);

        public float Heal(IUnit target, float amount) => _sim.Heal(_u, target as Unit, amount);
        public void Give(IUnit target, StatusId status, float time) => _sim.Give(_u, _slot, target as Unit, status, time, false, 0f);
        public void Give(IUnit target, StatusId status, float time, float value) => _sim.Give(_u, _slot, target as Unit, status, time, true, value);
        public void GrantOverhealth(IUnit target, float atLeast) { if (target is Unit t && t.C.Alive) HealRules.GrantOverhealth(t.C, atLeast); }
        public void Push(IUnit target, Vector3 velocity) => _sim.Push(target as Unit, velocity);

        public int Shoot(ProjectileSpec spec) => _sim.Shoot(_u, spec);
        public int AddZone(ZoneSpec spec) => _sim.AddZone(_u, spec);
        public void StartDash(DashSpec spec) => _sim.StartDash(_u, spec);
        public int Summon(SummonSpec spec) => _sim.AddSummon(_u, spec);
        public void Dig(float x, float z, float radiusFlat) => _sim.Dig(x, z, radiusFlat);
        public void Fx(FxCue cue) => _sim.Events.RaiseFx(cue);
        public void Sound(SoundCue cue) => _sim.Events.RaiseSound(cue);

        public void Revive(IUnit target, float healthFraction, float overhealth, float invuln) => _sim.Revive(_u, target as Unit, healthFraction, overhealth, invuln);
        public void SetStatus(IUnit target, StatusId status, float time) => _sim.Give(_u, _slot, target as Unit, status, time, false, 0f, true);
        public void RemoveStatus(IUnit target, StatusId status) => _sim.RemoveStatus(target as Unit, status);
        public void SetHealth(IUnit target, float health) { if (target is Unit t && t.C.Alive) t.C.Health = Mathf.Clamp(health, 1f, t.C.MaxHealth); }
        public void CancelDash(IUnit target) { if (target is Unit t) _sim.EndDash(t, false); }
        public float Random01() => _sim.Random01();
    }
}
