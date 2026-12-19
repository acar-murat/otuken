using NUnit.Framework;
using Otuken.Core;

namespace Otuken.AI.Tests
{
    public class BotMathTests
    {
        const float Eps = 1e-3f;

        [Test]
        public void Profiles_MatchSpec51()
        {
            var e = BotProfile.For(Difficulty.Easy);
            Assert.AreEqual(0.55f, e.DamageMul, Eps); Assert.AreEqual(0.26f, e.AimJitter, Eps); Assert.AreEqual(0.7f, e.Reaction, Eps);
            var h = BotProfile.For(Difficulty.Hard);
            Assert.AreEqual(1f, h.DamageMul, Eps); Assert.AreEqual(0.06f, h.AimJitter, Eps); Assert.AreEqual(0.2f, h.Reaction, Eps);
            var a = BotProfile.For(Difficulty.Ally);
            Assert.AreEqual(0.13f, a.AimJitter, Eps); Assert.AreEqual(0.35f, a.Reaction, Eps);
        }

        [Test]
        public void ReplacementBot_UsesTheRoomDifficulty_Fix1951()
        {
            var r = BotProfile.For(Difficulty.Replacement, Difficulty.Easy);
            Assert.AreEqual(0.55f, r.DamageMul, Eps); Assert.AreEqual(0.26f, r.AimJitter, Eps); Assert.AreEqual(0.7f, r.Reaction, Eps);
            var h = BotProfile.For(Difficulty.Replacement, Difficulty.Hard);
            Assert.AreEqual(1f, h.DamageMul, Eps); Assert.AreEqual(0.06f, h.AimJitter, Eps); Assert.AreEqual(0.2f, h.Reaction, Eps);
            var n = BotProfile.For(Difficulty.Replacement);   // no room given: Normal, never jitter 0 / reaction 0
            Assert.AreEqual(0.80f, n.DamageMul, Eps); Assert.AreEqual(0.14f, n.AimJitter, Eps); Assert.AreEqual(0.4f, n.Reaction, Eps);
        }

        [Test]
        public void Sight_Is14m_Blind0_Nightmare6()
        {
            Assert.AreEqual(14.06f, BotMath.SightRange(false, false), 0.01f);
            Assert.AreEqual(0f, BotMath.SightRange(true, true), Eps);
            Assert.AreEqual(6f, BotMath.SightRange(false, true), Eps);
        }

        [Test]
        public void TargetScore_LowTargetsCount222Closer()
        {
            Assert.AreEqual(10f, BotMath.TargetScore(10f, 0.4f), Eps);
            Assert.AreEqual(7.78f, BotMath.TargetScore(10f, 0.39f), Eps);
            // a weak foe at 12 m beats a healthy one at 10 m only when the gap is under 2.22 m
            Assert.Less(BotMath.TargetScore(12f, 0.2f), BotMath.TargetScore(10f, 1f));
            Assert.Greater(BotMath.TargetScore(12.5f, 0.2f), BotMath.TargetScore(10f, 1f));
        }

        [Test]
        public void Ignored_UntouchableDisguisedAndNearOwnSpawn()
        {
            Assert.IsTrue(BotMath.Ignored(true, false, false, 99f));
            Assert.IsTrue(BotMath.Ignored(false, true, false, 99f));
            Assert.IsTrue(BotMath.Ignored(false, false, false, 3.6f));
            Assert.IsFalse(BotMath.Ignored(false, false, false, 3.8f));
            Assert.IsFalse(BotMath.Ignored(false, false, true, 1f), "FFA has no safe spawn");
        }

        [Test]
        public void Ready_NeedsSeenAboveReaction()
        {
            Assert.IsFalse(BotMath.Ready(true, 0.4f, 0.4f));
            Assert.IsTrue(BotMath.Ready(true, 0.41f, 0.4f));
            Assert.IsFalse(BotMath.Ready(false, 9f, 0.4f));
        }

        [Test]
        public void PreferredDistance_AndStrafe_PerKit()
        {
            Assert.AreEqual(0.481f, BotMath.PreferredDistance(Kit.Tank), Eps);
            Assert.AreEqual(0.37f, BotMath.PreferredDistance(Kit.Wolf), Eps);
            Assert.AreEqual(6.66f, BotMath.PreferredDistance(Kit.Archer), Eps);
            Assert.AreEqual(5.365f, BotMath.PreferredDistance(Kit.Healer), Eps);
            Assert.AreEqual(0.35f, BotMath.StrafeWeight(Kit.Wolf), Eps);
            Assert.AreEqual(0.8f, BotMath.StrafeWeight(Kit.Archer), Eps);
        }

        [Test]
        public void RangeIntent_ApproachBeyondPlus0925_BackOffBelowMinus1295()
        {
            float p = 6.66f;
            Assert.AreEqual(1, BotMath.RangeIntent(p + 0.93f, p));
            Assert.AreEqual(0, BotMath.RangeIntent(p + 0.9f, p));
            Assert.AreEqual(0, BotMath.RangeIntent(p - 1.29f, p));
            Assert.AreEqual(-1, BotMath.RangeIntent(p - 1.3f, p));
            Assert.AreEqual(0, BotMath.RangeIntent(0.1f, 0.37f), "melee never backs off below 0");
        }

        [Test]
        public void Retreat_FollowsSpec534()
        {
            // below 50%: kit within 9 m
            Assert.AreEqual(RetreatChoice.Kit, BotMath.Retreat(0.45f, true, 8f, 40f, false, false));
            Assert.AreEqual(RetreatChoice.None, BotMath.Retreat(0.45f, true, 10f, 40f, false, false));
            Assert.AreEqual(RetreatChoice.None, BotMath.Retreat(0.45f, false, 2f, 40f, false, false), "full total HP takes no kit");
            // below 28%: a farther kit if nearer than home, else home
            Assert.AreEqual(RetreatChoice.Kit, BotMath.Retreat(0.2f, true, 15f, 40f, false, false));
            Assert.AreEqual(RetreatChoice.Home, BotMath.Retreat(0.2f, true, 45f, 40f, false, false));
            Assert.AreEqual(RetreatChoice.Home, BotMath.Retreat(0.2f, true, -1f, 40f, false, false));
            // tanks, FFA and bots already home stay
            Assert.AreEqual(RetreatChoice.None, BotMath.Retreat(0.2f, true, -1f, 40f, true, false));
            Assert.AreEqual(RetreatChoice.None, BotMath.Retreat(0.2f, true, -1f, 40f, false, true));
            Assert.AreEqual(RetreatChoice.None, BotMath.Retreat(0.2f, true, -1f, 3f, false, false));
        }

        [Test]
        public void Ward_HumanCounts008Lower()
        {
            Assert.Less(BotMath.WardScore(0.6f, true), BotMath.WardScore(0.55f, false));
            Assert.Greater(BotMath.WardScore(0.6f, true), BotMath.WardScore(0.5f, false));
        }

        [Test]
        public void FireRange_MeleeReachOrNinetyTwoPercent()
        {
            Assert.AreEqual(0.925f + 0.4625f + 0.6f * 0.592f, BotMath.FireRange(AbilityShape.Melee, 0.925f, 0.4625f, 0.592f), Eps);
            Assert.AreEqual(26f * 0.92f, BotMath.FireRange(AbilityShape.Projectile, 26f, 0.4625f, 0.592f), Eps);
        }

        [Test]
        public void Lead_IsDistanceOverSpeedTimes085()
        {
            Assert.AreEqual(10f / 34f * 0.85f, BotMath.LeadTime(10f, 34f), Eps);
            Assert.AreEqual(0f, BotMath.LeadTime(10f, 0f), Eps);
        }

        [Test]
        public void Jitter_LowPassAtFourPerSecond()
        {
            Assert.AreEqual(0.02f, BotMath.JitterStep(0f, 0.1f, 0.05f), Eps);
            Assert.AreEqual(0.1f, BotMath.JitterStep(0f, 0.1f, 1f), Eps, "never overshoots");
        }

        [Test]
        public void Think_EveryThirdTick_StaggeredByIndex()
        {
            int thinks = 0;
            for (int t = 0; t < 60; t++) if (BotMath.IsThinkTick(t, 4)) thinks++;
            Assert.AreEqual(20, thinks, "20 Hz at 60 Hz");
            Assert.AreNotEqual(BotMath.IsThinkTick(0, 0), BotMath.IsThinkTick(0, 1));
        }

        [Test]
        public void MoveAxes_AreViewRelative()
        {
            BotMath.ToMoveAxes(1f, 0f, CombatMath.Pi * 0.5f, out float x, out float y);   // facing +X, walk +X
            Assert.AreEqual(0f, x, Eps); Assert.AreEqual(1f, y, Eps);
            BotMath.ToMoveAxes(1f, 0f, 0f, out x, out y);                                   // facing +Z, walk +X = right
            Assert.AreEqual(1f, x, Eps); Assert.AreEqual(0f, y, Eps);
            BotMath.ToMoveAxes(3f, 4f, 0f, out x, out y);
            Assert.AreEqual(1f, x * x + y * y, Eps);
        }

        [Test]
        public void Rng_IsDeterministicPerSeedAndStream()
        {
            var a = new BotRng(42, 3); var b = new BotRng(42, 3); var c = new BotRng(42, 4);
            float va = a.Value();
            Assert.AreEqual(va, b.Value());
            Assert.AreNotEqual(va, c.Value());
            for (int i = 0; i < 1000; i++)
            {
                float v = a.Range(-0.3f, 0.3f);
                Assert.That(v, Is.InRange(-0.3f, 0.3f));
            }
        }

        [Test]
        public void BotNames_41FromCore_SeatsGetDifferentNames()
        {
            Assert.AreEqual(41, NameRules.BotNames.Length);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int seat = 0; seat < 10; seat++) Assert.IsTrue(seen.Add(NameRules.BotName(seat, 12345)));
        }
    }
}
