using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// One hero's own code, kept in its own file under Scripts/Heroes/ so heroes can be added without
    /// touching the big switch statements. Abilities, Brain, Match, Unit and HeroDb fall back to the
    /// hero's script when the hero has no entry of its own there.
    /// </summary>
    public abstract class HeroScript
    {
        public abstract string Key { get; }

        // [alt, skill, skill2] cooldowns in seconds
        public virtual float[] Cooldowns => new[] { 5f, 10f, 9f };

        // slot ("fire","alt","skill","skill2","ult","passive") -> [EnName, EnDesc, TrName, TrDesc]
        public virtual Dictionary<string, string[]> Texts => new Dictionary<string, string[]>();

        public virtual HeroStory.Entry Story => default;

        // walk style: pace (s per stride cycle), lean, footstep set ("light","medium","armored","heavy",""), hover
        public virtual float GaitPace => 2.4f;
        public virtual float GaitLean => 0.45f;
        public virtual string GaitSteps => "medium";
        public virtual bool GaitHover => false;

        /// <summary>Tweaks the base kit (hp, damage, speed...).</summary>
        public virtual void TuneKit(Kit k) { }

        /// <summary>Armour and shield pools (x = armour, y = shield).</summary>
        public virtual Vector2 Pools => Vector2.zero;

        /// <summary>Return false when the ability could not be used (no target...), so no cooldown starts.</summary>
        public virtual bool Alt(Match m, Unit u) => false;
        public virtual bool Skill(Match m, Unit u) => false;
        public virtual bool Skill2(Match m, Unit u) => false;
        public virtual void Ult(Match m, Unit u) { }

        /// <summary>Projectile impacts of kinds this hero owns (kinds passed to Match.Shoot).</summary>
        public virtual void Impact(Match m, Unit src, string kind, Vector3 at, Unit hit) { }

        /// <summary>Bots: set A.WantAlt / WantSkill / WantSkill2 / WantUlt.</summary>
        public virtual void Bot(Match m, Unit u, BotState A, Unit t, float dist, float hpR, bool ready) { }

        /// <summary>Passive hooks on every hit: damage this hero deals, and damage dealt to this hero.</summary>
        public virtual float DamageDealt(Match m, Unit src, Unit t, float amt) => amt;
        public virtual float DamageTaken(Match m, Unit src, Unit t, float amt) => amt;
    }

    public static class HeroScripts
    {
        static Dictionary<string, HeroScript> map;

        static Dictionary<string, HeroScript> Map
        {
            get
            {
                if (map != null) return map;
                map = new Dictionary<string, HeroScript>();
                // Listed by hand, not found by reflection: IL2CPP code stripping would drop classes
                // nothing references directly. Add new hero scripts here.
                foreach (var s in new HeroScript[] { new BozkurtScript(), new UlgenScript(), new SahmaranScript(), new KamScript() })
                    map[s.Key] = s;
                return map;
            }
        }

        public static HeroScript Get(string key) => key != null && Map.TryGetValue(key, out var s) ? s : null;
    }
}
