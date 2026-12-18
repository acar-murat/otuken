using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>Slot dispatch shared by the twelve hero classes. One instance per unit, so a hero may keep state.</summary>
    internal abstract class HeroAbilities : IHeroAbilities
    {
        public abstract string HeroKey { get; }

        public bool TryUse(AbilitySlot slot, IAbilityContext ctx)
        {
            switch (slot)
            {
                case AbilitySlot.Fire: return Fire(ctx);
                case AbilitySlot.Alt: return Alt(ctx);
                case AbilitySlot.Skill1: return Skill1(ctx);
                case AbilitySlot.Skill2: return Skill2(ctx);
                case AbilitySlot.Ult: Ult(ctx); Moves.UltSound(ctx); return true;   // ults always succeed
                default: return false;
            }
        }

        protected virtual bool Fire(IAbilityContext ctx) => ctx.Ability.Shape == AbilityShape.Melee ? Moves.Melee(ctx) : Moves.Shoot(ctx);
        protected abstract bool Alt(IAbilityContext ctx);
        protected abstract bool Skill1(IAbilityContext ctx);
        protected abstract bool Skill2(IAbilityContext ctx);
        protected abstract void Ult(IAbilityContext ctx);

        public virtual void OnImpact(IAbilityContext ctx, ProjectileSpec spec, Vector3 at, IUnit target) { }
    }

    /// <summary>The hand-written hero list (no reflection: IL2CPP stripping).</summary>
    public static class HeroRegistry
    {
        public static IHeroAbilities Create(string key)
        {
            switch (key)
            {
                case "alp": return new AlpAbilities();
                case "asena": return new AsenaAbilities();
                case "mergen": return new MergenAbilities();
                case "umay": return new UmayAbilities();
                case "tepegoz": return new TepegozAbilities();
                case "albasti": return new AlbastiAbilities();
                case "sulmus": return new SulmusAbilities();
                case "erlik": return new ErlikAbilities();
                case "bozkurt": return new BozkurtAbilities();
                case "ulgen": return new UlgenAbilities();
                case "sahmaran": return new SahmaranAbilities();
                case "kam": return new KamAbilities();
                default: return new AlpAbilities();
            }
        }

        public static readonly string[] Keys = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik", "bozkurt", "ulgen", "sahmaran", "kam" };
    }
}
