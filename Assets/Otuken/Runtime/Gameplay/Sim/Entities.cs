using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Optional hook: the caster's dash ended (landed true when it ended early on the floor).</summary>
    internal interface IDashEndHandler
    {
        void OnDashEnd(IAbilityContext ctx, DashSpec spec, bool landed);
    }

    internal sealed class Projectile
    {
        public int Id;
        public Unit Owner;
        public string HeroKey;
        public ProjectileSpec Spec;
        public Vector3 Pos, Vel;
        public float Travelled, TrenchAcc;
        public readonly List<int> Hit = new List<int>(4);
        public bool Dead;
    }

    internal sealed class Zone
    {
        public int Id;
        public Unit Owner;
        public ZoneSpec Spec;
        public AbilityData Data;
        public float Age;
        public PulseClock Clock;
        public bool Dead;
    }

    internal sealed class Summon
    {
        public int Id;
        public Unit Owner;
        public SummonSpec Spec;
        public Vector3 Pos;
        public float Yaw, Age, BiteT;
        public Unit Target;
        public IHeroVisual Visual;
        public bool Dead;
    }
}
