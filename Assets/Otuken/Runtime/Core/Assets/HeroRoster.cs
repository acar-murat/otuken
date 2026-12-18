using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// The list of playable heroes in menu order. One asset at Resources/Otuken/HeroRoster. When it is missing
    /// (fresh clone, tests) <see cref="Load"/> builds the roster from <see cref="HeroCatalog"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Otuken/Hero Roster", fileName = "HeroRoster")]
    public sealed class HeroRoster : ScriptableObject
    {
        public const string ResourcePath = "Otuken/HeroRoster";

        public HeroDefinition[] Heroes = new HeroDefinition[0];

        static HeroRoster _loaded;

        public static HeroRoster Load()
        {
            if (_loaded != null) return _loaded;
            _loaded = Resources.Load<HeroRoster>(ResourcePath);
            if (_loaded == null)
            {
                _loaded = CreateInstance<HeroRoster>();
                var all = HeroCatalog.All;
                _loaded.Heroes = new HeroDefinition[all.Count];
                for (int i = 0; i < all.Count; i++) _loaded.Heroes[i] = HeroDefinition.FromSpec(all[i]);
            }
            return _loaded;
        }

        public HeroDefinition Find(string key)
        {
            foreach (var h in Heroes) if (h != null && h.Key == key) return h;
            return null;
        }

        public int IndexOf(string key)
        {
            for (int i = 0; i < Heroes.Length; i++) if (Heroes[i] != null && Heroes[i].Key == key) return i;
            return -1;
        }
    }
}
