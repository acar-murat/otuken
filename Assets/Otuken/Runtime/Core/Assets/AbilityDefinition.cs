using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// Tunable numbers of one ability slot. Generated from <see cref="HeroCatalog"/> by the editor menu
    /// "Otuken/Data/Generate Hero Assets" as a sub-asset of its hero. Read-only at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "Otuken/Ability Definition", fileName = "Ability")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        public AbilityData Data = new AbilityData();

        public AbilitySlot Slot => Data.Slot;
        public float Cooldown => Data.Cooldown;

        public static AbilityDefinition Create(AbilityData data)
        {
            var a = CreateInstance<AbilityDefinition>();
            a.Data = data.Clone();
            return a;
        }
    }
}
