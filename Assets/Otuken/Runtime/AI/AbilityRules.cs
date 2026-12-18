using Otuken.Core;

// Engine-free: per-hero bot ability rules (SPEC 5.6). The brain answers the questions through IBotSituation;
// tests answer them with a fake.
namespace Otuken.AI
{
    /// <summary>What the ability rules may ask about the bot's surroundings. Counts exclude the bot itself.</summary>
    public interface IBotSituation
    {
        bool HasTarget { get; }
        /// <summary>Seconds the current target has been seen (resets on a target change).</summary>
        float Seen { get; }
        float Reaction { get; }
        /// <summary>2D distance to the target (large when none).</summary>
        float Distance { get; }
        /// <summary>Own total HP fraction.</summary>
        float Hp { get; }
        bool TargetMarked { get; }
        bool TargetIsTank { get; }
        /// <summary>The slot is off cooldown (ult: charge 100) and not inside the 0.4 s retry window.</summary>
        bool CanUse(AbilitySlot slot);
        int Foes(float radius);
        /// <summary>Living allies (not self) within radius below the total HP fraction; pass 2 for "any".</summary>
        int Allies(float radius, float below = 2f);
        int FallenAllies(float radius);
        /// <summary>An ally (not self) within radius below the fraction that the bot can see.</summary>
        bool AllyInSight(float radius, float below);
    }

    /// <summary>The ally a support skill should be aimed at: lowest total HP fraction within Radius below Below.</summary>
    public struct AllyAim
    {
        public float Radius, Below;
        public bool Sight;
        public bool IncludeSelf;
        public AllyAim(float radius, float below, bool sight = false, bool includeSelf = false)
        {
            Radius = radius; Below = below; Sight = sight; IncludeSelf = includeSelf;
        }
    }

    public static class AbilityRules
    {
        /// <summary>
        /// Buttons for this think: Alt (held, repeated between thinks) plus at most one one-shot press, checked in
        /// the order ult, skill2, skill1. <paramref name="oneShot"/> is that slot, or Passive when none.
        /// </summary>
        public static CommandButtons Decide(string hero, IBotSituation s, out AbilitySlot oneShot)
        {
            oneShot = AbilitySlot.Passive;
            var b = CommandButtons.None;
            if (s.CanUse(AbilitySlot.Alt) && Wants(hero, AbilitySlot.Alt, s)) b |= CommandButtons.Alt;
            if (s.CanUse(AbilitySlot.Ult) && Wants(hero, AbilitySlot.Ult, s)) oneShot = AbilitySlot.Ult;
            else if (s.CanUse(AbilitySlot.Skill2) && Wants(hero, AbilitySlot.Skill2, s)) oneShot = AbilitySlot.Skill2;
            else if (s.CanUse(AbilitySlot.Skill1) && Wants(hero, AbilitySlot.Skill1, s)) oneShot = AbilitySlot.Skill1;
            return b | Button(oneShot);
        }

        public static CommandButtons Button(AbilitySlot slot)
        {
            switch (slot)
            {
                case AbilitySlot.Fire: return CommandButtons.Fire;
                case AbilitySlot.Alt: return CommandButtons.Alt;
                case AbilitySlot.Skill1: return CommandButtons.Skill1;
                case AbilitySlot.Skill2: return CommandButtons.Skill2;
                case AbilitySlot.Ult: return CommandButtons.Ult;
                default: return CommandButtons.None;
            }
        }

        /// <summary>Support skills that pick an ally from the aim line: the brain turns to that ally for the press.</summary>
        public static bool AimsAtAlly(string hero, AbilitySlot slot, out AllyAim aim)
        {
            aim = default;
            switch (hero)
            {
                case "umay" when slot == AbilitySlot.Skill1: aim = new AllyAim(BotTuning.HurtAllyRange, BotTuning.HurtAllyFraction); return true;
                case "erlik" when slot == AbilitySlot.Skill2: aim = new AllyAim(15f, 0.3f, false, true); return true;
                case "ulgen" when slot == AbilitySlot.Skill1: aim = new AllyAim(18f, 0.6f, true, true); return true;
                case "kam" when slot == AbilitySlot.Skill1: aim = new AllyAim(15f, 0.9f); return true;
                default: return false;
            }
        }

        /// <summary>One cell of the SPEC 5.6 table. Unknown heroes never use abilities.</summary>
        public static bool Wants(string hero, AbilitySlot slot, IBotSituation s)
        {
            bool t = s.HasTarget, r = BotMath.Ready(t, s.Seen, s.Reaction);
            float d = s.Distance, hp = s.Hp;
            switch (hero)
            {
                case "alp":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d > 4f && d < 16f;
                        case AbilitySlot.Skill1: return t && d < 5.92f && hp < 0.85f;
                        case AbilitySlot.Skill2: return r && d > 5f && d < 10f;
                        case AbilitySlot.Ult: return s.Foes(6f) >= 1 && s.Allies(12f) >= 2;
                    }
                    break;
                case "asena":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d > 3f && d < 22f;
                        case AbilitySlot.Skill1: return r && d < 10f;
                        case AbilitySlot.Skill2: return r && d > 1.7f && d < 4.8f;
                        case AbilitySlot.Ult: return t && d < 7.77f;
                    }
                    break;
                case "mergen":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return t && d < 6f;
                        case AbilitySlot.Skill1: return r && d < 30f && !s.TargetMarked;
                        case AbilitySlot.Skill2: return t && (hp < 0.4f || d < 2.5f);
                        case AbilitySlot.Ult: return r && s.Seen > s.Reaction + 0.3f;
                    }
                    break;
                case "umay":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return hp < 0.55f || s.Allies(4.4f, 0.6f) >= 1;
                        case AbilitySlot.Skill1: return s.Allies(BotTuning.HurtAllyRange, BotTuning.HurtAllyFraction) >= 1;
                        case AbilitySlot.Skill2: return r && d < 12f;
                        case AbilitySlot.Ult: return s.FallenAllies(15f) >= 1 || s.Allies(6f, 0.5f) >= 2 || hp < 0.3f;
                    }
                    break;
                case "tepegoz":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d < 5.5f;
                        case AbilitySlot.Skill1: return t && hp < 0.75f && d < 8f;
                        case AbilitySlot.Skill2: return t && d < 3.6f;
                        case AbilitySlot.Ult: { int n = s.Foes(4.255f); return n >= 2 || (n >= 1 && hp < 0.45f); }
                    }
                    break;
                case "albasti":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d > 1.5f && d < 4f;
                        case AbilitySlot.Skill1: return r && d < 8f && !s.TargetIsTank;
                        case AbilitySlot.Skill2: return !t || d > 9f;
                        case AbilitySlot.Ult: return s.Foes(16f) >= 2;
                    }
                    break;
                case "sulmus":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d < 9f;
                        case AbilitySlot.Skill1: return r && d < 15f;
                        case AbilitySlot.Skill2: return t && hp < 0.45f;
                        case AbilitySlot.Ult: return r && d < 35f;
                    }
                    break;
                case "erlik":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d < 2.8f;
                        case AbilitySlot.Skill1: return t;
                        case AbilitySlot.Skill2: return hp < 0.3f || s.Allies(15f, 0.3f) >= 1;
                        case AbilitySlot.Ult: return s.Foes(6f) >= 2 || s.Allies(BotTuning.HurtAllyRange, BotTuning.HurtAllyFraction) >= 2;
                    }
                    break;
                case "bozkurt":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d < 22f && !s.TargetMarked;
                        case AbilitySlot.Skill1: return r && d > 3f && d < 10f;
                        case AbilitySlot.Skill2: return !t || d > 12f;
                        case AbilitySlot.Ult: return s.Allies(14f) >= 2 && s.Foes(15f) >= 1;
                    }
                    break;
                case "ulgen":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return t && d < 4f;
                        case AbilitySlot.Skill1: return s.AllyInSight(18f, 0.6f) || hp < 0.5f;
                        case AbilitySlot.Skill2: return r && d < 30f;
                        case AbilitySlot.Ult: { int n = s.Foes(9f); return n >= 2 || (n >= 1 && hp < 0.4f); }
                    }
                    break;
                case "sahmaran":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return r && d < 18f;
                        case AbilitySlot.Skill1: return r && d < 14f;
                        case AbilitySlot.Skill2: return hp < 0.45f;
                        case AbilitySlot.Ult: return s.Foes(7f) >= 2 || s.Allies(6f, 0.6f) >= 2;
                    }
                    break;
                case "kam":
                    switch (slot)
                    {
                        case AbilitySlot.Alt: return hp < 0.6f || s.Allies(6f, 0.9f) >= 2;
                        case AbilitySlot.Skill1: return s.Allies(15f, 0.9f) >= 1;
                        case AbilitySlot.Skill2: return s.Foes(10f) >= 2 || s.Foes(4f) >= 1;
                        case AbilitySlot.Ult: return s.Allies(10f, 0.4f) >= 2 || s.Foes(12f) >= 3;
                    }
                    break;
            }
            return false;
        }
    }
}
