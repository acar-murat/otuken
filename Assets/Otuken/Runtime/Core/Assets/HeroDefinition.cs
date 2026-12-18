using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// One hero: stats plus six abilities. Read-only at runtime: copy what you need into a
    /// <see cref="Combatant"/> or the unit's components, never write back.
    /// </summary>
    [CreateAssetMenu(menuName = "Otuken/Hero Definition", fileName = "Hero")]
    public sealed class HeroDefinition : ScriptableObject
    {
        public HeroStats Stats = new HeroStats();
        public AbilityDefinition Fire, Alt, Skill1, Skill2, Ult, Passive;

        [Tooltip("Optional prefab with the imported model. Empty: World resolves Stats.ModelKey.")]
        public GameObject ModelPrefab;

        public string Key => Stats.Key;

        public AbilityDefinition Get(AbilitySlot slot)
        {
            switch (slot)
            {
                case AbilitySlot.Fire: return Fire;
                case AbilitySlot.Alt: return Alt;
                case AbilitySlot.Skill1: return Skill1;
                case AbilitySlot.Skill2: return Skill2;
                case AbilitySlot.Ult: return Ult;
                default: return Passive;
            }
        }

        public void Set(AbilitySlot slot, AbilityDefinition a)
        {
            switch (slot)
            {
                case AbilitySlot.Fire: Fire = a; break;
                case AbilitySlot.Alt: Alt = a; break;
                case AbilitySlot.Skill1: Skill1 = a; break;
                case AbilitySlot.Skill2: Skill2 = a; break;
                case AbilitySlot.Ult: Ult = a; break;
                default: Passive = a; break;
            }
        }

        public Color Color => ColorUtility.TryParseHtmlString("#" + Stats.ColorHex, out var c) ? c : Color.white;

        /// <summary>Build an in-memory definition (no asset) from the catalog: used when no asset exists.</summary>
        public static HeroDefinition FromSpec(HeroSpec spec)
        {
            var h = CreateInstance<HeroDefinition>();
            h.name = spec.Stats.Key;
            h.Stats = spec.Stats;
            for (int i = 0; i < 6; i++)
            {
                var a = AbilityDefinition.Create(spec.Abilities[i]);
                a.name = spec.Stats.Key + "." + LocKeys.SlotName((AbilitySlot)i);
                h.Set((AbilitySlot)i, a);
            }
            return h;
        }

        /// <summary>Back to the plain form the rules use.</summary>
        public HeroSpec ToSpec()
        {
            var s = new HeroSpec { Stats = Stats };
            for (int i = 0; i < 6; i++)
            {
                var a = Get((AbilitySlot)i);
                s.Abilities[i] = a != null ? a.Data : new AbilityData { Slot = (AbilitySlot)i };
            }
            return s;
        }
    }
}
