using NUnit.Framework;
using Otuken.Core;

namespace Otuken.AI.Tests
{
    public class AbilityRulesTests
    {
        /// <summary>Scripted surroundings: foes and allies as (distance, hp) lists.</summary>
        sealed class Fake : IBotSituation
        {
            public bool HasTarget { get; set; }
            public float Seen { get; set; }
            public float Reaction { get; set; } = 0.4f;
            public float Distance { get; set; } = 9999f;
            public float Hp { get; set; } = 1f;
            public bool TargetMarked { get; set; }
            public bool TargetIsTank { get; set; }
            public bool Ready = true;
            public float[] FoeDist = new float[0];
            public float[] AllyDist = new float[0], AllyHp = new float[0];
            public float[] FallenDist = new float[0];
            public bool AllySight = true;

            public bool CanUse(AbilitySlot slot) => Ready;
            public int Foes(float r) { int n = 0; foreach (var d in FoeDist) if (d <= r) n++; return n; }
            public int Allies(float r, float below = 2f)
            {
                int n = 0;
                for (int i = 0; i < AllyDist.Length; i++) if (AllyDist[i] <= r && AllyHp[i] < below) n++;
                return n;
            }
            public int FallenAllies(float r) { int n = 0; foreach (var d in FallenDist) if (d <= r) n++; return n; }
            public bool AllyInSight(float r, float below) => AllySight && Allies(r, below) > 0;

            public Fake Target(float d, float seen = 1f) { HasTarget = true; Distance = d; Seen = seen; return this; }
        }

        static bool W(string hero, AbilitySlot slot, Fake s) => AbilityRules.Wants(hero, slot, s);

        [Test]
        public void EveryHero_HasRulesForAllFourSlots()
        {
            string[] heroes = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik", "bozkurt", "ulgen", "sahmaran", "kam" };
            Assert.AreEqual(HeroCatalog.All.Count, heroes.Length);
            AbilitySlot[] slots = { AbilitySlot.Alt, AbilitySlot.Skill1, AbilitySlot.Skill2, AbilitySlot.Ult };
            foreach (var h in heroes)
            {
                Assert.IsNotNull(HeroCatalog.Get(h), h);
                foreach (var slot in slots)
                {
                    bool any = false;
                    foreach (var s in Scenarios()) any |= W(h, slot, s);
                    Assert.IsTrue(any, h + " " + slot + " never fires");
                }
            }
            Assert.IsFalse(W("nobody", AbilitySlot.Ult, new Fake().Target(1f)));
        }

        static Fake[] Scenarios()
        {
            var list = new System.Collections.Generic.List<Fake>();
            foreach (var d in new[] { 1f, 2f, 3.5f, 4.5f, 7f, 9.5f, 11f, 13f, 20f, 25f, 34f })
                foreach (var hp in new[] { 1f, 0.2f })
                {
                    list.Add(new Fake { Hp = hp }.Target(d));
                    list.Add(new Fake { Hp = hp, FoeDist = new[] { 2f, 3f, 3.5f }, AllyDist = new[] { 3f, 4f }, AllyHp = new[] { 0.2f, 0.3f }, FallenDist = new[] { 5f } }.Target(d));
                }
            list.Add(new Fake());
            return list.ToArray();
        }

        [Test]
        public void Alp()
        {
            Assert.IsTrue(W("alp", AbilitySlot.Alt, new Fake().Target(10f)));
            Assert.IsFalse(W("alp", AbilitySlot.Alt, new Fake().Target(10f, 0.3f)), "not ready before the reaction time");
            Assert.IsTrue(W("alp", AbilitySlot.Skill1, new Fake { Hp = 0.8f }.Target(5f, 0f)));
            Assert.IsFalse(W("alp", AbilitySlot.Skill1, new Fake { Hp = 0.9f }.Target(5f)));
            Assert.IsTrue(W("alp", AbilitySlot.Ult, new Fake { FoeDist = new[] { 5f }, AllyDist = new[] { 10f, 11f }, AllyHp = new[] { 1f, 1f } }));
            Assert.IsFalse(W("alp", AbilitySlot.Ult, new Fake { FoeDist = new[] { 5f }, AllyDist = new[] { 10f, 13f }, AllyHp = new[] { 1f, 1f } }));
        }

        [Test]
        public void Mergen_UltWaitsReactionPlus03_SkillSkipsMarked()
        {
            Assert.IsFalse(W("mergen", AbilitySlot.Ult, new Fake().Target(20f, 0.6f)));
            Assert.IsTrue(W("mergen", AbilitySlot.Ult, new Fake().Target(20f, 0.71f)));
            Assert.IsFalse(W("mergen", AbilitySlot.Skill1, new Fake { TargetMarked = true }.Target(20f)));
            Assert.IsTrue(W("mergen", AbilitySlot.Skill2, new Fake { Hp = 0.3f }.Target(20f, 0f)));
        }

        [Test]
        public void Umay_HealsAndRevives()
        {
            Assert.IsTrue(W("umay", AbilitySlot.Alt, new Fake { AllyDist = new[] { 4f }, AllyHp = new[] { 0.55f } }));
            Assert.IsFalse(W("umay", AbilitySlot.Alt, new Fake { AllyDist = new[] { 5f }, AllyHp = new[] { 0.55f } }));
            Assert.IsTrue(W("umay", AbilitySlot.Skill1, new Fake { AllyDist = new[] { 14f }, AllyHp = new[] { 0.45f } }));
            Assert.IsTrue(W("umay", AbilitySlot.Ult, new Fake { FallenDist = new[] { 14f } }));
            Assert.IsTrue(W("umay", AbilitySlot.Ult, new Fake { Hp = 0.29f }));
            Assert.IsTrue(AbilityRules.AimsAtAlly("umay", AbilitySlot.Skill1, out var aim));
            Assert.AreEqual(15f, aim.Radius, 1e-4f);
        }

        [Test]
        public void Tepegoz_Ult_TwoFoesOrOneWhenHurt()
        {
            Assert.IsTrue(W("tepegoz", AbilitySlot.Ult, new Fake { FoeDist = new[] { 4f, 4.2f } }));
            Assert.IsFalse(W("tepegoz", AbilitySlot.Ult, new Fake { FoeDist = new[] { 4f, 4.3f } }));
            Assert.IsTrue(W("tepegoz", AbilitySlot.Ult, new Fake { Hp = 0.4f, FoeDist = new[] { 4f } }));
        }

        [Test]
        public void Albasti_SkipsTanks_MovesWhenFar()
        {
            Assert.IsFalse(W("albasti", AbilitySlot.Skill1, new Fake { TargetIsTank = true }.Target(5f)));
            Assert.IsTrue(W("albasti", AbilitySlot.Skill1, new Fake().Target(5f)));
            Assert.IsTrue(W("albasti", AbilitySlot.Skill2, new Fake()));
            Assert.IsFalse(W("albasti", AbilitySlot.Skill2, new Fake().Target(8f)));
        }

        [Test]
        public void Erlik_SavesLowAllies()
        {
            Assert.IsTrue(W("erlik", AbilitySlot.Skill2, new Fake { AllyDist = new[] { 14f }, AllyHp = new[] { 0.25f } }));
            Assert.IsTrue(W("erlik", AbilitySlot.Skill2, new Fake { Hp = 0.2f }));
            Assert.IsFalse(W("erlik", AbilitySlot.Skill2, new Fake { AllyDist = new[] { 14f }, AllyHp = new[] { 0.35f } }));
        }

        [Test]
        public void Ulgen_SkyWardNeedsSight()
        {
            var s = new Fake { AllyDist = new[] { 10f }, AllyHp = new[] { 0.5f }, AllySight = false };
            Assert.IsFalse(W("ulgen", AbilitySlot.Skill1, s));
            s.AllySight = true;
            Assert.IsTrue(W("ulgen", AbilitySlot.Skill1, s));
        }

        [Test]
        public void Kam_UltOnThreeFoes()
        {
            Assert.IsTrue(W("kam", AbilitySlot.Ult, new Fake { FoeDist = new[] { 5f, 8f, 11f } }));
            Assert.IsFalse(W("kam", AbilitySlot.Ult, new Fake { FoeDist = new[] { 5f, 8f, 13f } }));
        }

        [Test]
        public void Decide_OneOneShotPerThink_UltFirst_AltHeld()
        {
            var s = new Fake { Hp = 0.2f, FoeDist = new[] { 3f }, AllyDist = new[] { 3f }, AllyHp = new[] { 0.2f } }.Target(3f);
            var b = AbilityRules.Decide("tepegoz", s, out var oneShot);
            Assert.AreEqual(AbilitySlot.Ult, oneShot);
            Assert.AreEqual(CommandButtons.Ult | CommandButtons.Alt, b);
            s.Ready = false;
            Assert.AreEqual(CommandButtons.None, AbilityRules.Decide("tepegoz", s, out oneShot));
            Assert.AreEqual(AbilitySlot.Passive, oneShot);
        }
    }
}
