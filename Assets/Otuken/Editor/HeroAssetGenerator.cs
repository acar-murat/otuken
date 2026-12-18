using System.IO;
using Otuken.Core;
using UnityEditor;
using UnityEngine;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Writes HeroDefinition assets (abilities as sub-assets) and the HeroRoster from HeroCatalog.
    /// "Generate" only creates missing heroes; "Regenerate" overwrites tuned values with the catalog baseline.
    /// </summary>
    public static class HeroAssetGenerator
    {
        public const string HeroDir = "Assets/Otuken/Data/Heroes";
        public const string RosterPath = "Assets/Otuken/Resources/Otuken/HeroRoster.asset";

        [MenuItem("Otuken/Data/Generate Missing Hero Assets", priority = 40)]
        public static void GenerateMissing() => Generate(false);

        [MenuItem("Otuken/Data/Regenerate All Hero Assets (overwrite tuning)", priority = 41)]
        public static void RegenerateAll()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Regenerate hero assets",
                    "Overwrite every hero asset with the HeroCatalog baseline? Tuned values are lost.", "Overwrite", "Cancel"))
                return;
            Generate(true);
        }

        public static void Generate(bool overwrite)
        {
            Directory.CreateDirectory(HeroDir);
            Directory.CreateDirectory(Path.GetDirectoryName(RosterPath));
            AssetDatabase.Refresh();

            var all = HeroCatalog.All;
            var heroes = new HeroDefinition[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                var spec = all[i];
                string path = $"{HeroDir}/{spec.Stats.Key}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
                if (existing != null && !overwrite)
                {
                    heroes[i] = existing;
                    continue;
                }
                if (existing != null) AssetDatabase.DeleteAsset(path);

                var hero = ScriptableObject.CreateInstance<HeroDefinition>();
                hero.Stats = JsonUtility.FromJson<HeroStats>(JsonUtility.ToJson(spec.Stats)); // copy, never share the catalog object
                AssetDatabase.CreateAsset(hero, path);
                for (int s = 0; s < 6; s++)
                {
                    var a = AbilityDefinition.Create(spec.Abilities[s]);
                    a.name = $"{spec.Stats.Key}.{LocKeys.SlotName((AbilitySlot)s)}";
                    AssetDatabase.AddObjectToAsset(a, hero);
                    hero.Set((AbilitySlot)s, a);
                }
                EditorUtility.SetDirty(hero);
                heroes[i] = hero;
            }

            var roster = AssetDatabase.LoadAssetAtPath<HeroRoster>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<HeroRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }
            roster.Heroes = heroes;
            EditorUtility.SetDirty(roster);
            AssetDatabase.SaveAssets();
            Debug.Log($"Ötüken: {heroes.Length} hero assets in {HeroDir}, roster at {RosterPath}.");
        }
    }
}
