using System;
using System.Collections.Generic;
using NUnit.Framework;
using Otuken.Audio;
using Otuken.Core;

namespace Otuken.Audio.Tests
{
    public class AudioRulesTests
    {
        // ---- clip table (SPEC 14.2) ----------------------------------------------------------------------------

        [Test]
        public void CoreSoundIdsAllResolveToClips()
        {
            foreach (var id in new[] { SoundIds.Fire, SoundIds.Strike, SoundIds.Boom, SoundIds.Shield, SoundIds.Hit, SoundIds.Headshot,
                                       SoundIds.Hurt, SoundIds.Kill, SoundIds.Death, SoundIds.Gong, SoundIds.Click, SoundIds.Ult, SoundIds.Heal })
            {
                var clip = SoundTable.Resolve(id);
                Assert.NotNull(clip, id);
                Assert.IsTrue(SoundTable.TryGet(clip, out _), clip);
            }
            Assert.AreEqual("cap", SoundTable.Resolve(SoundIds.Gong));
            Assert.AreEqual("tap", SoundTable.Resolve(SoundIds.Click));
            Assert.AreEqual("howl", SoundTable.Resolve("howl"));
            Assert.IsNull(SoundTable.Resolve("nope"));
        }

        [Test]
        public void TableKeepsSpecLoudnessAndSynthRecipes()
        {
            Assert.IsTrue(SoundTable.TryGet("tick", out var tick));
            Assert.AreEqual(FeelDefaults.HitTickDb, tick.Db, 1e-4);
            Assert.AreEqual(FeelDefaults.HitTickLength, tick.Length, 1e-4);
            Assert.AreEqual(FeelDefaults.HitTickMinInterval, tick.MinInterval, 1e-4);
            Assert.IsTrue(SoundTable.TryGet("headshot", out var head));
            Assert.AreEqual(FeelDefaults.HeadshotDb, head.Db, 1e-4);
            Assert.AreEqual(FeelDefaults.HeadshotLength, head.Length, 1e-4);
            Assert.IsTrue(SoundTable.TryGet("boom", out var boom));
            Assert.AreEqual(-1f, boom.Db);
            Assert.AreEqual(70f, boom.F0);
            Assert.AreEqual(Wave.Saw, boom.Wave);
            Assert.IsTrue(SoundTable.TryGet("heal", out var heal));
            Assert.AreEqual(1.5f, heal.MinInterval);
            // every one-shot effect has a fallback so a missing file is never silent
            foreach (var c in SoundTable.All)
                if (c.Group == VolumeGroup.Sfx) Assert.IsTrue(c.HasSynth, c.Id);
        }

        [Test]
        public void DbAndSliderMapping()
        {
            Assert.AreEqual(1f, SoundTable.DbToLinear(0f), 1e-5);
            Assert.AreEqual(0.5012f, SoundTable.DbToLinear(-6f), 1e-3);
            Assert.AreEqual(0f, SoundTable.SliderGain(0.001f));
            Assert.AreEqual(0.5f, SoundTable.SliderGain(0.5f), 1e-6);
        }

        [Test]
        public void VolumeGroupsMultiplyMasterAndMute()
        {
            var v = new VolumeGroups();
            v.Set(VolumeGroup.Sfx, 0.5f);
            v.Set(VolumeGroup.Master, 0.5f);
            Assert.AreEqual(0.25f, v.Gain(VolumeGroup.Sfx), 1e-6);
            v.Set(VolumeGroup.Music, 0.0005f);
            Assert.AreEqual(0f, v.Gain(VolumeGroup.Music));
            v.FromSettings(new GameSettings { MusicVolume = 0.6f, SfxVolume = 1f, LinesVolume = 0.3f, Volume = 0.1f });
            Assert.AreEqual(0.5f, v.Slider(VolumeGroup.Master), 1e-6, "settings master is applied by Settings, not here");
            Assert.AreEqual(0.3f, v.Slider(VolumeGroup.Lines), 1e-6);
        }

        [Test]
        public void ThrottleSpacesTicksFiftyMilliseconds()   // FeelDefaults.HitTickMinInterval
        {
            var t = new ClipThrottle();
            Assert.IsTrue(t.TryPass("tick", 0.05f, 1.00f));
            Assert.IsFalse(t.TryPass("tick", 0.05f, 1.03f));
            Assert.IsTrue(t.TryPass("tick", 0.05f, 1.051f));
            Assert.IsTrue(t.TryPass("boom", 0f, 1.051f));
            Assert.IsTrue(t.TryPass("boom", 0f, 1.051f));
        }

        // ---- confirmed-hit feedback (4.6) ----------------------------------------------------------------------

        static List<string> Clips(HitEvent e, int local)
        {
            var into = new List<FeedbackClip>();
            HitSounds.Select(e, local, into);
            return into.ConvertAll(c => c.Clip);
        }

        [Test]
        public void YourHitsTickAndHeadshotsLayer()
        {
            var body = new HitEvent { SourceIndex = 2, TargetIndex = 7, Kind = HitKind.Body };
            CollectionAssert.AreEqual(new[] { "tick", "arrowhit" }, Clips(body, 2));
            var head = new HitEvent { SourceIndex = 2, TargetIndex = 7, Kind = HitKind.Headshot };
            CollectionAssert.AreEqual(new[] { "tick", "headshot", "arrowhit" }, Clips(head, 2));
            var melee = new HitEvent { SourceIndex = 2, TargetIndex = 7, Kind = HitKind.Kill, Killed = true, Melee = true };
            CollectionAssert.AreEqual(new[] { "tick", "hit", "kill" }, Clips(melee, 2));
        }

        [Test]
        public void OthersHitsAreSilentAndOverTimeIsQuiet()
        {
            Assert.IsEmpty(Clips(new HitEvent { SourceIndex = 3, TargetIndex = 7, Kind = HitKind.Body }, 2));
            Assert.IsEmpty(Clips(new HitEvent { SourceIndex = 2, TargetIndex = 7, Kind = HitKind.OverTime }, 2));
            Assert.IsEmpty(Clips(new HitEvent { SourceIndex = 2, TargetIndex = 7, Kind = HitKind.Body }, -1));
            CollectionAssert.AreEqual(new[] { "hurt" }, Clips(new HitEvent { SourceIndex = 3, TargetIndex = 2, Kind = HitKind.Body }, 2));
        }

        [Test]
        public void HealSoundNeedsFifteenHealthOnYou()
        {
            Assert.IsTrue(HitSounds.HealAudible(new HealReport { TargetIndex = 1, Amount = 15f }, 1));
            Assert.IsFalse(HitSounds.HealAudible(new HealReport { TargetIndex = 1, Amount = 14.9f }, 1));
            Assert.IsFalse(HitSounds.HealAudible(new HealReport { TargetIndex = 2, Amount = 90f }, 1));
        }

        // ---- voice lines (14.4) --------------------------------------------------------------------------------

        [Test]
        public void LineChancesFollowTheSpec()
        {
            Assert.AreEqual(0.55f, LineEvents.Chance("skill"));
            Assert.AreEqual(0.55f, LineEvents.Chance("skill2"));
            Assert.AreEqual(1f, LineEvents.Chance("ult"));
            Assert.AreEqual(0.6f, LineEvents.Chance("kill"));
            Assert.AreEqual(0.8f, LineEvents.Chance("death"));
            Assert.AreEqual(0.35f, LineEvents.Chance("spawn"));
            var r = new VoiceLineRules();
            Assert.IsFalse(r.Decide("alp", "spawn", 0, false, true, 5f, 0f, 0.36f).Play);
            Assert.IsTrue(r.Decide("alp", "spawn", 0, false, true, 5f, 0f, 0.34f).Play);
        }

        [Test]
        public void FourSecondCooldownPerSpeakerExceptUltimates()
        {
            var r = new VoiceLineRules();
            Assert.IsTrue(r.Decide("asena", "skill", 4, false, true, 5f, 10f, 0f).Play);
            Assert.IsFalse(r.Decide("asena", "kill", 4, false, true, 5f, 13.9f, 0f).Play);
            Assert.IsTrue(r.Decide("mergen", "kill", 5, false, true, 5f, 13.9f, 0f).Play, "cooldown is per speaker");
            Assert.IsTrue(r.Decide("asena", "ult", 4, false, true, 5f, 11f, 0f).Play, "ultimates ignore the cooldown");
            Assert.IsTrue(r.Decide("asena", "kill", 4, false, true, 5f, 15.01f, 0f).Play);
        }

        [Test]
        public void UltimatesAreTwoDimensionalLouderAndEnemiesHearTheirVersion()
        {
            var r = new VoiceLineRules();
            var ally = r.Decide("erlik", "ult", 1, false, true, 80f, 0f, 0f);
            Assert.IsTrue(ally.Play);
            Assert.IsFalse(ally.Spatial);
            Assert.AreEqual(3f, ally.GainDb);
            Assert.AreEqual("voice.erlik.ult", ally.LocKey);
            var foe = r.Decide("erlik", "ult", 2, false, false, 80f, 0f, 0f);
            Assert.AreEqual("ult_enemy", foe.Event);
            Assert.AreEqual("voice.erlik.ult_enemy", foe.LocKey);
            Assert.AreEqual(0.86f, foe.Pitch);
            Assert.IsTrue(VoiceLineRules.Echo("erlik"));
        }

        [Test]
        public void OtherLinesAre3DWithinTwentyTwoMetresAndYoursAre2D()
        {
            var r = new VoiceLineRules();
            Assert.IsFalse(r.Decide("umay", "kill", 1, false, true, 22.5f, 0f, 0f).Play);
            var near = r.Decide("umay", "kill", 2, false, false, 21f, 0f, 0f);
            Assert.IsTrue(near.Play && near.Spatial);
            var own = r.Decide("umay", "kill", 3, true, true, 200f, 0f, 0f);
            Assert.IsTrue(own.Play);
            Assert.IsFalse(own.Spatial);
            Assert.AreEqual(1.05f, own.Pitch);
            Assert.AreEqual(0.78f, VoiceLineRules.PitchOf("tepegoz"));
        }

        [Test]
        public void VoiceClipsAreKeyedByLanguageAndTake()
        {
            // the ids of tools/voice/lines.csv and the folders process.py writes
            Assert.AreEqual("alp_ult_enemy_2", LineEvents.ClipId("alp", LineEvents.UltEnemy, 2));
            Assert.AreEqual("Audio/Voice/tr/kam_kill_1", LineEvents.ClipPath("tr", "kam", "kill", 1, false));
            Assert.AreEqual("Audio/Voice/en/vintage/umay_spawn_3", LineEvents.ClipPath("en", "umay", "spawn", 3, true));
            Assert.AreEqual("voice.alp.kill", LineEvents.TakeLocKey("voice.alp.kill", 1));
            Assert.AreEqual("voice.alp.kill.3", LineEvents.TakeLocKey("voice.alp.kill", 3));
        }

        // ---- footsteps (14.3) ----------------------------------------------------------------------------------

        [Test]
        public void GaitMapsToStepClassAndHoverIsSilent()
        {
            Assert.AreEqual(StepClass.Heavy, FootstepRules.ClassOf("heavy", false));
            Assert.AreEqual(StepClass.Armored, FootstepRules.ClassOf("armored", false));
            Assert.AreEqual(StepClass.None, FootstepRules.ClassOf("light", true));
            Assert.AreEqual(StepClass.None, FootstepRules.ClassOf("", false));
            // the catalog's heroes: Albastı and Şahmaran hover (2.6.6.8, 2.6.11.8), Bozkurt is light (2.6.9.8)
            Assert.AreEqual(StepClass.None, Of("albasti"));
            Assert.AreEqual(StepClass.None, Of("sahmaran"));
            Assert.AreEqual(StepClass.Light, Of("bozkurt"));
            foreach (var h in HeroCatalog.All)
                if (!h.Stats.Gait.Hover) Assert.AreNotEqual(StepClass.None, Of(h.Stats.Key), h.Stats.Key);
        }

        static StepClass Of(string hero)
        {
            var g = HeroCatalog.Get(hero).Stats.Gait;
            return FootstepRules.ClassOf(g.Steps, g.Hover);
        }

        [Test]
        public void StepTableAndOffsetsMatchTheSpec()
        {
            var heavy = FootstepRules.Spec(StepClass.Heavy);
            Assert.AreEqual(52f, heavy.ThumpHz);
            Assert.AreEqual(-4f, heavy.Db);
            Assert.AreEqual(30f, heavy.Audible);
            Assert.AreEqual(18f, FootstepRules.Spec(StepClass.Light).Audible);
            Assert.AreEqual(0.09f, FootstepRules.Spec(StepClass.Armored).Jingle);
            Assert.AreEqual(-10f, FootstepRules.OffsetDb(true, true));
            Assert.AreEqual(-7f, FootstepRules.OffsetDb(false, true));
            Assert.AreEqual(0f, FootstepRules.OffsetDb(false, false));
        }

        [Test]
        public void SurfaceIsDirtInsideCraters()
        {
            Assert.AreEqual(Surface.Grass, FootstepRules.SurfaceAt(1.0f, 1.0f));
            Assert.AreEqual(Surface.Grass, FootstepRules.SurfaceAt(0.95f, 1.0f));
            Assert.AreEqual(Surface.Dirt, FootstepRules.SurfaceAt(0.5f, 1.0f));
            var g = FootstepRules.Spec(StepClass.Medium);
            var d = FootstepRules.Tint(g, Surface.Dirt);
            Assert.Greater(d.Grit, g.Grit);
            Assert.Less(d.Bright, g.Bright);
            Assert.AreEqual(g.Db, d.Db);
        }

        [Test]
        public void VariantsNeverRepeatBackToBack()
        {
            var rng = new Random(FootstepRules.Seed);
            int last = -1;
            var seen = new HashSet<int>();
            for (int i = 0; i < 500; i++)
            {
                int v = FootstepRules.NextVariant(last, rng);
                Assert.AreNotEqual(last, v);
                Assert.That(v, Is.InRange(0, FootstepRules.Variants - 1));
                seen.Add(v);
                last = v;
            }
            Assert.AreEqual(FootstepRules.Variants, seen.Count);
        }

        [Test]
        public void StepTrackerStepsByDistanceAndIgnoresTeleports()
        {
            var t = new StepTracker();
            float step = FootstepRules.StepLength(2.4f);   // 1.2 m
            Assert.AreEqual(1.2f, step, 1e-6);
            int steps = 0;
            float x = 0f;
            t.Step(0, x, 0f, true, step, 0.1f);
            for (int i = 0; i < 40; i++) { x += 0.3f; if (t.Step(0, x, 0f, true, step, 0.1f)) steps++; }   // 12 m at 3 m/s
            Assert.AreEqual(10, steps);
            Assert.IsFalse(t.Step(0, x + 30f, 0f, true, step, 0.1f), "teleport");
            Assert.IsFalse(t.Step(0, x + 30.01f, 0f, true, step, 0.1f), "too slow");
            Assert.IsFalse(t.Step(0, x + 31f, 0f, false, step, 0.1f), "airborne");
        }

        // ---- synth (14.2.1, 14.3.1) ----------------------------------------------------------------------------

        [Test]
        public void SweepHasAttackAndDecaysToSilence()
        {
            var s = Synth.Sweep(2300, 1900, 0.035f, Wave.Sine);
            Assert.AreEqual((int)(0.035f * Synth.Rate), s.Length);
            Assert.AreEqual(0f, s[0]);
            float peak = 0f;
            foreach (var v in s) peak = Math.Max(peak, Math.Abs(v));
            Assert.Greater(peak, 0.3f);
            Assert.LessOrEqual(peak, 1f);
            Assert.Less(Math.Abs(s[s.Length - 1]), 0.01f);
        }

        [Test]
        public void FootstepsAreBoundedAndVariantsDiffer()
        {
            foreach (StepClass c in new[] { StepClass.Light, StepClass.Medium, StepClass.Armored, StepClass.Heavy })
            {
                var a = Synth.Footstep(FootstepRules.Spec(c), 0);
                var b = Synth.Footstep(FootstepRules.Spec(c), 1);
                Assert.Greater(a.Length, 100);
                foreach (var v in a) Assert.LessOrEqual(Math.Abs(v), 0.951f);
                bool differ = a.Length != b.Length;
                for (int i = 0; !differ && i < a.Length; i++) differ = a[i] != b[i];
                Assert.IsTrue(differ, c.ToString());
            }
            var again = Synth.Footstep(FootstepRules.Spec(StepClass.Heavy), 3);
            CollectionAssert.AreEqual(again, Synth.Footstep(FootstepRules.Spec(StepClass.Heavy), 3), "seeded");
        }
    }
}
