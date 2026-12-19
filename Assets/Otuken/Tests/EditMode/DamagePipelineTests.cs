using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Tests
{
    public class DamagePipelineTests
    {
        const float Eps = 1e-3f;
        const float Now = 100f;

        static int _next;

        /// <summary>A unit of this hero at (x, 0, z). Team 0 faces +X, team 1 faces -X.</summary>
        static Combatant Make(string hero, int team, float x = 0f, float z = 0f, float y = 0f)
        {
            var spec = HeroCatalog.Get(hero);
            Assert.IsNotNull(spec, hero);
            var c = new Combatant { Index = _next++ % Combatant.MaxUnits, Team = team, X = x, Y = y, Z = z, Yaw = MatchRules.SpawnYaw(team) };
            c.ApplyHero(spec.Stats, spec.Passive);
            return c;
        }

        [SetUp]
        public void ResetIndices() => _next = 0;

        // Attacker at the origin, target 5 m along +X facing +X (its back to the attacker): no frontal effects.
        static DamageEvent FromBehind(float amount, DamageFlags flags = DamageFlags.None) => new DamageEvent(amount, 0f, 0f, flags);

        // ---- pools from the catalog ---------------------------------------------------------------------

        [Test]
        public void Pools_AreCarvedOutOfTheKitTotal()
        {
            var expect = new Dictionary<string, (float health, float armour, float shield)>
            {
                ["alp"] = (375, 150, 0), ["asena"] = (262, 0, 0), ["mergen"] = (225, 0, 0), ["umay"] = (175, 0, 75),
                ["tepegoz"] = (500, 200, 0), ["albasti"] = (212, 0, 50), ["sulmus"] = (150, 0, 75), ["erlik"] = (175, 75, 0),
                ["bozkurt"] = (262, 0, 0), ["ulgen"] = (225, 0, 0), ["sahmaran"] = (240, 0, 0), ["kam"] = (260, 0, 0),
            };
            Assert.AreEqual(12, HeroCatalog.All.Count);
            foreach (var kv in expect)
            {
                var c = Make(kv.Key, 0);
                Assert.AreEqual(kv.Value.health, c.MaxHealth, Eps, kv.Key);
                Assert.AreEqual(kv.Value.armour, c.MaxArmour, Eps, kv.Key);
                Assert.AreEqual(kv.Value.shield, c.MaxShield, Eps, kv.Key);
            }
        }

        // ---- gates ---------------------------------------------------------------------------------------

        [Test]
        public void NoFriendlyFire_NoSelfDamage_NoDamageToDead()
        {
            var a = Make("asena", 0);
            var b = Make("mergen", 0, 5f);
            Assert.AreEqual(DamageOutcome.SameTeam, DamagePipeline.Apply(a, b, FromBehind(50), Now).Outcome);
            Assert.AreEqual(DamageOutcome.SameTeam, DamagePipeline.Apply(a, a, FromBehind(50), Now).Outcome);
            var foe = Make("mergen", 1, 5f);
            foe.Alive = false;
            Assert.AreEqual(DamageOutcome.TargetDead, DamagePipeline.Apply(a, foe, FromBehind(50), Now).Outcome);
            Assert.AreEqual(225f, b.Health, Eps);
        }

        [Test]
        public void Untouchable_BlocksAllButPure_ButStillStampsTheHitTime()
        {
            var a = Make("tepegoz", 0);
            var t = Make("mergen", 1, 5f);
            t.Status.Give(StatusId.Swallowed, 2f);
            var r = DamagePipeline.Apply(a, t, FromBehind(30), Now);
            Assert.AreEqual(DamageOutcome.Untouchable, r.Outcome);
            Assert.AreEqual(Now, t.LastHitBy[a.Index], Eps);
            r = DamagePipeline.Apply(a, t, FromBehind(15, DamageFlags.Pure), Now);
            Assert.AreEqual(DamageOutcome.Applied, r.Outcome);
            Assert.AreEqual(210f, t.Health, Eps);
        }

        [Test]
        public void PerisRing_OnlyHeadshotsHurt_AndTheyCountTriple()
        {
            var a = Make("mergen", 0);
            var t = Make("tepegoz", 1, 5f);
            t.Status.Give(StatusId.Ring, 5f);
            Assert.AreEqual(DamageOutcome.RingBlocked, DamagePipeline.Apply(a, t, FromBehind(30), Now).Outcome);
            var r = DamagePipeline.Apply(a, t, FromBehind(30, DamageFlags.Headshot), Now);
            Assert.AreEqual(DamageOutcome.Applied, r.Outcome);
            Assert.AreEqual(90f, r.Amount, Eps);
            Assert.AreEqual(63f, r.FromArmour, Eps, "armour takes 70% of 90");
            Assert.AreEqual(137f, t.Armour, Eps);
            Assert.AreEqual(500f, t.Health, Eps);
        }

        // ---- multipliers ---------------------------------------------------------------------------------

        [Test]
        public void Headshot_Is1Point5_AndBotDifficultyScales()
        {
            var a = Make("mergen", 0);
            a.DamageMul = BotProfile.For(Difficulty.Easy).DamageMul;
            var t = Make("asena", 1, 5f);
            var r = DamagePipeline.Apply(a, t, FromBehind(30, DamageFlags.Headshot), Now);
            Assert.AreEqual(30f * 0.55f * 1.5f, r.Amount, Eps);
        }

        [Test]
        public void Lament_Lament2_Nightmare_Mark_InOrder()
        {
            var a = Make("asena", 0);
            var t = Make("mergen", 1, 5f);
            a.Status.Give(StatusId.Lament, 8f);
            a.Status.Give(StatusId.Nightmare, 6f);
            t.Status.Give(StatusId.Mark, 6f);
            Assert.AreEqual(20f * 1.25f * 0.7f * 1.25f, DamagePipeline.Apply(a, t, FromBehind(20), Now).Amount, Eps);
            a.Status.Give(StatusId.Lament2, 8f);
            Assert.AreEqual(20f * 1.5f * 0.7f * 1.25f, DamagePipeline.Apply(a, t, FromBehind(20), Now).Amount, Eps, "Lament2 replaces Lament");
        }

        [Test]
        public void SeventhFloor_OnlyMoreThanOneMetreAbove()
        {
            var a = Make("mergen", 0, 0f, 0f, 1f);
            var t = Make("asena", 1, 5f);
            Assert.AreEqual(30f, DamagePipeline.Apply(a, t, FromBehind(30), Now).Amount, Eps, "exactly 1 m is not enough");
            a.Y = 1.01f;
            Assert.AreEqual(36f, DamagePipeline.Apply(a, t, FromBehind(30), Now).Amount, Eps);
        }

        [Test]
        public void Guilt_AgainstUnitsThatKilledHerTeam()
        {
            var a = Make("albasti", 1);
            var t = Make("mergen", 0, 5f);
            Assert.AreEqual(24f, DamagePipeline.Apply(a, t, FromBehind(24), Now).Amount, Eps);
            t.GuiltyUntil[1] = Now + 12f;
            Assert.AreEqual(24f * 1.3f, DamagePipeline.Apply(a, t, FromBehind(24), Now).Amount, Eps);
            Assert.AreEqual(24f, DamagePipeline.Apply(a, t, FromBehind(24), Now + 12f).Amount, Eps, "guilt has run out");
        }

        [Test]
        public void BraveMan_AndFeltShield_OnlyFromTheFront()
        {
            var a = Make("asena", 1, 0f);
            var alp = Make("alp", 0, 5f);
            alp.Yaw = MatchRules.SpawnYaw(1);   // facing -X, toward the attacker
            Assert.AreEqual(100f * 0.75f, DamagePipeline.Apply(a, alp, FromBehind(100), Now).Amount, Eps);
            alp.Status.Give(StatusId.FeltShield, 3f);
            Assert.AreEqual(100f * 0.75f * 0.15f, DamagePipeline.Apply(a, alp, FromBehind(100), Now).Amount, Eps);
            alp.Yaw = MatchRules.SpawnYaw(0);   // back to the attacker
            Assert.AreEqual(100f, DamagePipeline.Apply(a, alp, FromBehind(100), Now).Amount, Eps);
            // 1.2 rad off his facing still counts as front, 1.3 does not
            alp.Yaw = MatchRules.SpawnYaw(1) + 1.2f;
            Assert.AreEqual(100f * 0.75f * 0.15f, DamagePipeline.Apply(a, alp, FromBehind(100), Now).Amount, Eps);
            alp.Yaw = MatchRules.SpawnYaw(1) + 1.3f;
            Assert.AreEqual(100f, DamagePipeline.Apply(a, alp, FromBehind(100), Now).Amount, Eps);
        }

        [Test]
        public void NewHeroPassives_PackSense_SeatOfTheSky_Venom()
        {
            var boz = Make("bozkurt", 0);
            var t = Make("mergen", 1, 5f);
            t.Yaw = MatchRules.SpawnYaw(0);
            Assert.AreEqual(21f, DamagePipeline.Apply(boz, t, FromBehind(21), Now).Amount, Eps);
            t.Status.Give(StatusId.Reveal, 5f);
            Assert.AreEqual(21f * 1.15f, DamagePipeline.Apply(boz, t, FromBehind(21), Now).Amount, Eps);

            var ulgen = Make("ulgen", 0, 5f, 0f, 1.5f);
            var low = Make("sulmus", 1, 0f);
            Assert.AreEqual(30f * 0.85f, DamagePipeline.Apply(low, ulgen, FromBehind(30), Now).Amount, Eps);
            ulgen.Y = 1f;
            Assert.AreEqual(30f, DamagePipeline.Apply(low, ulgen, FromBehind(30), Now).Amount, Eps);

            var sah = Make("sahmaran", 1);
            var v = Make("asena", 0, 5f);
            DamagePipeline.Apply(sah, v, FromBehind(24), Now);
            Assert.AreEqual(1f, v.Status.Time(StatusId.NoHeal), Eps);
        }

        // ---- pools -----------------------------------------------------------------------------------------

        [Test]
        public void Pools_OverhealthThenShieldThenHealth()
        {
            var a = Make("asena", 0);
            var umay = Make("umay", 1, 5f);
            umay.Yaw = MatchRules.SpawnYaw(0);
            umay.Overhealth = 20f;
            var r = DamagePipeline.Apply(a, umay, FromBehind(100), Now);
            Assert.AreEqual(20f, r.FromOverhealth, Eps);
            Assert.AreEqual(75f, r.FromShield, Eps);
            Assert.AreEqual(5f, r.HealthLost, Eps);
            Assert.AreEqual(170f, umay.Health, Eps);
        }

        [Test]
        public void Armour_Takes70Percent_SpillIsConvertedBackToFullValue()
        {
            var a = Make("mergen", 1);
            var alp = Make("alp", 0, 5f);  // facing +X: back to the attacker
            var r = DamagePipeline.Apply(a, alp, FromBehind(100), Now);
            Assert.AreEqual(70f, r.FromArmour, Eps);
            Assert.AreEqual(0f, r.HealthLost, Eps);
            Assert.AreEqual(80f, alp.Armour, Eps);

            r = DamagePipeline.Apply(a, alp, FromBehind(300), Now);
            Assert.AreEqual(80f, r.FromArmour, Eps);
            Assert.AreEqual((300f * 0.7f - 80f) / 0.7f, r.HealthLost, Eps);
            Assert.AreEqual(0f, alp.Armour, Eps);
        }

        [Test]
        public void EveryAbsorb_ResetsTheShieldRegenDelay()
        {
            var a = Make("asena", 0);
            var t = Make("albasti", 1, 5f);
            t.Yaw = MatchRules.SpawnYaw(0);
            DamagePipeline.Apply(a, t, FromBehind(30), Now);
            Assert.AreEqual(20f, t.Shield, Eps);
            PoolRules.Tick(t, 2.9f);
            Assert.AreEqual(20f, t.Shield, Eps, "no regen before 3 s");
            DamagePipeline.Apply(a, t, FromBehind(5), Now);   // fully absorbed, still resets
            PoolRules.Tick(t, 2.9f);
            Assert.AreEqual(15f, t.Shield, Eps);
            PoolRules.Tick(t, 0.2f);
            Assert.AreEqual(15f + 35f * 0.2f, t.Shield, Eps);
            PoolRules.Tick(t, 10f);
            Assert.AreEqual(50f, t.Shield, Eps);
        }

        [Test]
        public void Overhealth_DecaysThreePerSecond()
        {
            var c = Make("alp", 0);
            HealRules.GrantOverhealth(c, 75f);
            PoolRules.Tick(c, 2f);
            Assert.AreEqual(69f, c.Overhealth, Eps);
            HealRules.GrantOverhealth(c, 50f);
            Assert.AreEqual(69f, c.Overhealth, Eps, "raised to at least, never lowered");
        }

        // ---- Sole Survivor -----------------------------------------------------------------------------

        [Test]
        public void SoleSurvivor_SavesAnAllyWithin12m_OncePerLife()
        {
            var foe = Make("tepegoz", 1, 0f);
            var asena = Make("asena", 0, 15f);
            var ally = Make("mergen", 0, 5f);
            ally.Yaw = MatchRules.SpawnYaw(0);
            var all = new List<Combatant> { foe, asena, ally };
            var saver = new RosterSaveLocator(all);

            var r = DamagePipeline.Apply(foe, ally, FromBehind(500), Now, saver);
            Assert.IsTrue(r.Saved);
            Assert.IsFalse(r.Killed);
            Assert.AreEqual(1f, ally.Health, Eps);
            Assert.AreEqual(0.5f, ally.Status.Time(StatusId.Invuln), Eps);
            Assert.IsTrue(asena.SaveUsed);

            ally.Status.Remove(StatusId.Invuln);
            r = DamagePipeline.Apply(foe, ally, FromBehind(500), Now, saver);
            Assert.IsTrue(r.Killed, "the save is used up");

            KillRules.Respawn(asena);
            Assert.IsFalse(asena.SaveUsed, "resets when Asena respawns");
        }

        [Test]
        public void SoleSurvivor_NotBeyond12m_NotAsenaHerself()
        {
            var foe = Make("tepegoz", 1, 0f);
            var asena = Make("asena", 0, 18f);
            var ally = Make("mergen", 0, 5f);
            var all = new List<Combatant> { foe, asena, ally };
            var r = DamagePipeline.Apply(foe, ally, FromBehind(500), Now, new RosterSaveLocator(all));
            Assert.IsTrue(r.Killed, "13 m away");

            var asena2 = Make("asena", 0, 5f);
            asena2.Yaw = MatchRules.SpawnYaw(0);
            r = DamagePipeline.Apply(foe, asena2, FromBehind(500), Now, new RosterSaveLocator(new List<Combatant> { foe, asena2 }));
            Assert.IsTrue(r.Killed, "she cannot save herself");
        }

        // ---- ult charge --------------------------------------------------------------------------------

        [Test]
        public void UltCharge_DamageOver6_IncludesAbsorbed_TempterDrains3()
        {
            var sul = Make("sulmus", 1);
            var alp = Make("alp", 0, 5f);
            alp.Ult = 2f;
            var r = DamagePipeline.Apply(sul, alp, FromBehind(30), Now);
            Assert.AreEqual(0f, r.HealthLost, Eps);
            Assert.AreEqual(30f / 6f, sul.Ult, Eps, "pool-absorbed damage still charges");
            Assert.AreEqual(30f, sul.Dealt, Eps);
            Assert.AreEqual(0f, alp.Ult, Eps, "drained 3, floored at 0");
        }

        [Test]
        public void UltCharge_PassiveAndCap()
        {
            var c = Make("umay", 0);
            PoolRules.Tick(c, 10f);
            Assert.AreEqual(9f, c.Ult, Eps);
            c.AddUlt(500f);
            Assert.AreEqual(100f, c.Ult, Eps);
            c.Alive = false;
            c.Ult = 50f;
            PoolRules.Tick(c, 10f);
            Assert.AreEqual(50f, c.Ult, Eps, "only builds while alive");
        }

        // ---- healing -----------------------------------------------------------------------------------

        [Test]
        public void Heal_HealthThenArmourThenShield_NoOverhealth_UltOver5()
        {
            var erlik = Make("erlik", 1);
            erlik.Health = 100f;
            erlik.Armour = 50f;
            var healer = Make("kam", 1);
            float got = HealRules.Apply(healer, erlik, 200f);
            Assert.AreEqual(75f + 25f, got, Eps);
            Assert.AreEqual(175f, erlik.Health, Eps);
            Assert.AreEqual(75f, erlik.Armour, Eps);
            Assert.AreEqual(0f, erlik.Overhealth, Eps);
            Assert.AreEqual(100f / 5f, healer.Ult, Eps);
            Assert.AreEqual(100f, healer.Healed, Eps);
        }

        [Test]
        public void Heal_BlockedByNoHeal_AndOnTheDead_KitsGiveNoUlt()
        {
            var t = Make("mergen", 0);
            t.Health = 100f;
            t.Status.Give(StatusId.NoHeal, 0.6f);
            Assert.AreEqual(0f, HealRules.Apply(null, t, 75f));
            t.Status.ClearAll();
            Assert.AreEqual(75f, HealRules.Apply(null, t, 75f), Eps);
            t.Alive = false;
            Assert.AreEqual(0f, HealRules.Apply(null, t, 75f));
        }

        // ---- kills -------------------------------------------------------------------------------------

        [Test]
        public void Kill_CreditGuiltTributeRespawnAndAssists()
        {
            var killer = Make("albasti", 1, 0f);
            var erlik = Make("erlik", 1, 10f);
            var victim = Make("mergen", 0, 5f);
            var human = Make("ulgen", 1, -20f);
            human.IsHuman = true;
            victim.LastHitBy[human.Index] = Now - 7f;
            var all = new List<Combatant> { killer, erlik, victim, human };

            var r = KillRules.Apply(victim, killer, Now, all);
            Assert.IsFalse(victim.Alive);
            Assert.AreEqual(1, victim.Deaths);
            Assert.AreEqual(MatchRules.RespawnBot, victim.RespawnTimer, Eps);
            Assert.AreEqual(1, killer.Kills);
            Assert.AreEqual(10f, killer.Ult, Eps);
            Assert.AreEqual(Now + 12f, killer.GuiltyUntil[0], Eps);
            Assert.AreEqual(8f, erlik.Ult, Eps, "Tribute within 15 m");
            Assert.AreEqual(1, r.AssistCount);
            Assert.AreEqual(human.Index, r.Assists[0]);
        }

        [Test]
        public void Kill_AlpFallsDuringLament_AlliesGetLament2()
        {
            var alp = Make("alp", 0, 0f);
            var ally = Make("asena", 0, 3f);
            var foe = Make("tepegoz", 1, 2f);
            alp.Status.Give(StatusId.LamentSource, 8f);
            alp.Status.Give(StatusId.Lament, 8f);
            ally.Status.Give(StatusId.Lament, 8f);
            ally.Status.Tick(3f);
            var r = KillRules.Apply(alp, foe, Now, new List<Combatant> { alp, ally, foe });
            Assert.IsTrue(r.LamentFallen);
            Assert.AreEqual(5f, ally.Status.Time(StatusId.Lament2), Eps);
            Assert.AreEqual(1.5f, ally.Status.OutgoingMultiplier, Eps);
            Assert.IsFalse(alp.Status.Has(StatusId.Lament), "the victim's statuses are cleared");
        }

        [Test]
        public void Respawn_RefillsAndProtects_HeroChangeResetsUlt()
        {
            var c = Make("umay", 0);
            c.IsHuman = true;
            KillRules.Apply(c, null, Now, new List<Combatant> { c });
            Assert.AreEqual(MatchRules.RespawnHuman, c.RespawnTimer, Eps);
            c.Ult = 60f;
            KillRules.Respawn(c);
            Assert.IsTrue(c.Alive);
            Assert.AreEqual(175f, c.Health, Eps);
            Assert.AreEqual(75f, c.Shield, Eps);
            Assert.AreEqual(1.5f, c.Status.Time(StatusId.Invuln), Eps);
            Assert.AreEqual(60f, c.Ult, Eps, "charge survives death");
            var tep = HeroCatalog.Get("tepegoz");
            KillRules.ChangeHero(c, tep.Stats, tep.Passive);
            Assert.AreEqual(0f, c.Ult, Eps);
            Assert.AreEqual(3f, c.HeadshotMul, Eps);
        }

        // ---- control point ------------------------------------------------------------------------------

        [Test]
        public void ControlPoint_CaptureContestAndCap()
        {
            var p = new ControlPoint();
            for (int i = 0; i < 300; i++) p.Step(1f / 60f, 1, 0);           // 5 s at 22/s
            Assert.AreEqual(0, p.Owner);
            p.Step(1f, 1, 1);
            Assert.IsTrue(p.Contested);
            p.Score[0] = 98.9f;
            p.Step(1f, 1, 1);
            Assert.AreEqual(99f, p.Score[0], Eps, "capped at 99 while an enemy stands on the point");
            Assert.AreEqual(-2, p.Winner);
            p.Step(1f, 1, 0);
            Assert.AreEqual(0, p.Winner);
        }

        // ---- data and movement checks (SPEC 20.2.7, 20.2.8) -------------------------------------------

        [Test]
        public void Cooldowns_MatchTheSpecTable_ForAll12()
        {
            var expect = new Dictionary<string, float[]>
            {
                ["alp"] = new[] { 4f, 9f, 8f }, ["asena"] = new[] { 1.2f, 10f, 7f }, ["mergen"] = new[] { 10f, 9f, 8f },
                ["umay"] = new[] { 8f, 10f, 9f }, ["tepegoz"] = new[] { 5f, 12f, 11f }, ["albasti"] = new[] { 5f, 10f, 12f },
                ["sulmus"] = new[] { 7f, 9f, 9f }, ["erlik"] = new[] { 4f, 14f, 12f }, ["bozkurt"] = new[] { 8f, 9f, 12f },
                ["ulgen"] = new[] { 6f, 12f, 9f }, ["sahmaran"] = new[] { 8f, 12f, 14f }, ["kam"] = new[] { 9f, 10f, 12f },
            };
            Assert.Greater(HeroCatalog.All.Count, 0);
            Assert.AreEqual(expect.Count, HeroCatalog.All.Count);
            foreach (var h in HeroCatalog.All)
            {
                var cd = expect[h.Stats.Key];
                Assert.AreEqual(cd[0], h[AbilitySlot.Alt].Cooldown, Eps, h.Stats.Key + " alt");
                Assert.AreEqual(cd[1], h[AbilitySlot.Skill1].Cooldown, Eps, h.Stats.Key + " skill");
                Assert.AreEqual(cd[2], h[AbilitySlot.Skill2].Cooldown, Eps, h.Stats.Key + " skill2");
                Assert.AreEqual(0f, h[AbilitySlot.Ult].Cooldown, Eps, h.Stats.Key + " ult has no cooldown");
            }
        }

        [Test]
        public void Jump_ApexAndAirtime_At60Hz()
        {
            float y = 0f, vy = WorldConst.JumpSpeed, apex = 0f, t = 0f;
            while (true)
            {
                MovementRules.StepVertical(ref y, ref vy, WorldConst.SimulationDt);
                t += WorldConst.SimulationDt;
                if (y > apex) apex = y;
                if (y <= 0f) break;
            }
            Assert.AreEqual(1.17f, apex, 0.02f);
            Assert.AreEqual(0.63f, t, 0.02f);
        }

        [Test]
        public void Hitstop_MeleeAndUltOnly_Capped()
        {
            Assert.AreEqual(0f, HitEvent.HitstopFor(false, false, false, true));
            Assert.AreEqual(0f, HitEvent.HitstopFor(true, false, false, true), "never on projectiles");
            Assert.AreEqual(0.05f, HitEvent.HitstopFor(true, false, false, false), Eps);
            Assert.AreEqual(0.09f, HitEvent.HitstopFor(true, false, true, false), Eps);
            Assert.LessOrEqual(HitEvent.HitstopFor(false, true, true, false), FeelDefaults.HitstopCap);
        }

        [Test]
        public void VenomNoHeal_IsGivenEvenWhenPoolsAbsorbTheHit()
        {
            var sah = Make("sahmaran", 1);
            var alp = Make("alp", 0, 5f);
            var r = DamagePipeline.Apply(sah, alp, FromBehind(24), Now);
            Assert.AreEqual(0f, r.HealthLost, Eps);
            Assert.IsTrue(alp.Status.Has(StatusId.NoHeal));
        }

        [Test]
        public void VenomSpit_IsItsOwnKindWithGravity6_Fix1993()
        {
            Assert.AreEqual(6f, CombatRules.GravityFor(ProjectileKind.VenomSpit), Eps);
            Assert.AreEqual(3f, CombatRules.GravityFor(ProjectileKind.Stone), Eps);   // stone unchanged
            var spit = HeroCatalog.Get("sahmaran")[AbilitySlot.Alt];
            Assert.AreEqual(ProjectileKind.VenomSpit, spit.Projectile);
            Assert.AreEqual(6f, spit.Gravity, Eps);
        }
    }
}
