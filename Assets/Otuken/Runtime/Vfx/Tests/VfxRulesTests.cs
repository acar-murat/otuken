using NUnit.Framework;
using Otuken.Core;
using Otuken.Vfx;

namespace Otuken.Vfx.Tests
{
    public class VfxRulesTests
    {
        static readonly string[] Heroes = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik", "bozkurt", "ulgen", "sahmaran", "kam" };
        static readonly AbilitySlot[] Slots = { AbilitySlot.Alt, AbilitySlot.Skill1, AbilitySlot.Skill2, AbilitySlot.Ult };

        [Test]
        public void EveryHeroHasARecipeForEveryActiveSlot()   // SPEC 15.4, all 12 heroes
        {
            foreach (var h in Heroes)
            foreach (var s in Slots)
            {
                Assert.IsTrue(HeroRecipes.Has(h, s), h + " " + s);
                var layers = HeroRecipes.For(h, s);
                Assert.Greater(layers.Count, 0, h + " " + s);
                foreach (var l in layers)
                {
                    Assert.Greater(l.Life, 0f, h + " " + s + " " + l);
                    Assert.Greater(l.Size, 0f, h + " " + s + " " + l);
                    bool needsRange = l.At == Anchor.Foes || l.At == Anchor.Allies || l.At == Anchor.TargetFoe || l.At == Anchor.TargetAlly
                                      || l.Kind == Primitive.Beam || l.Kind == Primitive.Cone;
                    if (needsRange) Assert.Greater(l.Range, 0f, h + " " + s + " " + l);
                }
            }
            Assert.AreEqual(0, HeroRecipes.For("nobody", AbilitySlot.Ult).Count);
            Assert.AreEqual(0, HeroRecipes.For("alp", AbilitySlot.Fire).Count, "weapon fire uses Gameplay's muzzle/swing cues");
        }

        static FxLayer Find(string hero, AbilitySlot slot, Primitive kind)
        {
            foreach (var l in HeroRecipes.For(hero, slot)) if (l.Kind == kind) return l;
            Assert.Fail(hero + " " + slot + " has no " + kind);
            return default;
        }

        [Test]
        public void RecipesKeepTheSpecNumbersAndColours()
        {
            var lament = Find("alp", AbilitySlot.Ult, Primitive.Shockwave);
            Assert.AreEqual(12f, lament.Size);
            Assert.AreEqual(FxPalette.Gold, lament.Color);
            Assert.AreEqual(8f, Find("alp", AbilitySlot.Ult, Primitive.Aura).Life);
            Assert.AreEqual(12f, Find("asena", AbilitySlot.Skill1, Primitive.Beam).Range);
            Assert.AreEqual(30, Find("asena", AbilitySlot.Skill1, Primitive.Sparks).Count);
            Assert.AreEqual(4.81f, Find("tepegoz", AbilitySlot.Ult, Primitive.Shockwave).Size);
            Assert.AreEqual(16f, Find("albasti", AbilitySlot.Ult, Primitive.Shockwave).Size);
            Assert.AreEqual(22, Find("erlik", AbilitySlot.Alt, Primitive.Sparks).Count);
            var palace = Find("erlik", AbilitySlot.Ult, Primitive.Dome);
            Assert.AreEqual(6.5f, palace.Size);
            Assert.AreEqual(8f, palace.Life);
            Assert.IsTrue(palace.Attach);
            // the four rebuild heroes
            Assert.AreEqual(FxPalette.Grey, Find("bozkurt", AbilitySlot.Ult, Primitive.Shockwave).Color);
            Assert.AreEqual(14f, Find("bozkurt", AbilitySlot.Ult, Primitive.Shockwave).Size);
            Assert.AreEqual(25f, Find("bozkurt", AbilitySlot.Alt, Primitive.Cone).Range);
            Assert.AreEqual(9f, Find("ulgen", AbilitySlot.Ult, Primitive.Shockwave).Size);
            Assert.AreEqual(FxPalette.Sky, Find("ulgen", AbilitySlot.Alt, Primitive.Shockwave).Color);
            Assert.AreEqual(6f, Find("sahmaran", AbilitySlot.Ult, Primitive.Dome).Size);
            Assert.AreEqual(FxPalette.Venom, Find("sahmaran", AbilitySlot.Ult, Primitive.Dome).Color);
            Assert.AreEqual(6f, Find("kam", AbilitySlot.Alt, Primitive.Shockwave).Size);
            Assert.AreEqual(FxPalette.Spirit, Find("kam", AbilitySlot.Ult, Primitive.Pillar).Color);
        }

        [Test]
        public void PaletteMatchesSpec152()
        {
            Assert.AreEqual(new Rgb(1f, 0.78f, 0.35f), FxPalette.Gold);
            Assert.AreEqual(new Rgb(0.62f, 0.38f, 1f), FxPalette.Curse);
            Assert.AreEqual(new Rgb(0.55f, 0.85f, 0.95f), FxPalette.Spirit);
            Assert.AreEqual(new Rgb(0.85f, 0.64f, 0.25f), FxPalette.Drum);
        }

        [Test]
        public void HexColoursParseLikeGodot()
        {
            var c = Rgb.FromHex("e8b54a", FxPalette.White);
            Assert.AreEqual(0xe8 / 255f, c.R, 1e-6);
            Assert.AreEqual(0x4a / 255f, c.B, 1e-6);
            Assert.AreEqual(1f, c.A);
            Assert.AreEqual(0x80 / 255f, Rgb.FromHex("#FFFFFF80", FxPalette.White).A, 1e-6);
            Assert.AreEqual(FxPalette.Gold, Rgb.FromHex("zz", FxPalette.Gold));
            // every catalog hero has a valid colour for its hit sparks
            foreach (var h in HeroCatalog.All)
                Assert.AreNotEqual(new Rgb(-1, -1, -1), Rgb.FromHex(h.Stats.ColorHex, new Rgb(-1, -1, -1)), h.Stats.Key);
        }

        [Test]
        public void CueIdsMapToPrimitives()
        {
            Assert.AreEqual(Primitive.Shockwave, CueRecipes.PrimitiveOf(FxIds.Shockwave));
            Assert.AreEqual(Primitive.Ring, CueRecipes.PrimitiveOf(FxIds.Capture));
            Assert.AreEqual(Primitive.FireZone, CueRecipes.PrimitiveOf(FxIds.Zone));
            Assert.AreEqual(Primitive.Dirt, CueRecipes.PrimitiveOf(FxIds.Crater));
            Assert.AreEqual(Primitive.Explosion, CueRecipes.PrimitiveOf(FxIds.Death));
            Assert.AreEqual(Primitive.Glow, CueRecipes.PrimitiveOf("unknown"));
            Assert.IsTrue(CueRecipes.Mergeable(Primitive.Shockwave));
            Assert.IsFalse(CueRecipes.Mergeable(Primitive.Sparks), "particles cannot be taken back");
            Assert.AreEqual(0.45f, CueRecipes.MuzzleSize);
            Assert.AreEqual(0.14f, CueRecipes.MuzzleLife);
        }

        // ---- confirmed hits (4.6, 15.3.1) ----------------------------------------------------------------------

        [Test]
        public void HitFlashIsEightyMillisecondsWhiteOrGold()
        {
            var body = HitFeedback.For(new HitEvent { SourceIndex = 1, TargetIndex = 2, Kind = HitKind.Body });
            Assert.IsTrue(body.Flash);
            Assert.AreEqual(0.08f, body.FlashTime);
            Assert.AreEqual(FxPalette.White, body.FlashColor);
            Assert.AreEqual(7, body.Sparks);
            Assert.IsTrue(body.SparksInAttackerColor);
            var head = HitFeedback.For(new HitEvent { SourceIndex = 1, TargetIndex = 2, Kind = HitKind.Headshot });
            Assert.AreEqual(FxPalette.Gold, head.FlashColor);
        }

        [Test]
        public void AbsorbedHitsShowGoldSparksAndAShieldRing()
        {
            var v = HitFeedback.For(new HitEvent { SourceIndex = 1, TargetIndex = 2, Kind = HitKind.Absorbed });
            Assert.AreEqual(6, v.Sparks);
            Assert.AreEqual(FxPalette.Gold, v.SparkColor);
            Assert.IsFalse(v.SparksInAttackerColor);
            Assert.IsTrue(v.ShieldRing);
        }

        [Test]
        public void OverTimePulsesShowNothing()
        {
            var v = HitFeedback.For(new HitEvent { SourceIndex = 1, TargetIndex = 2, Kind = HitKind.OverTime, Hitstop = 0.05f });
            Assert.IsFalse(v.Flash);
            Assert.AreEqual(0, v.Sparks);
            Assert.AreEqual(0f, v.Hitstop);
        }

        [Test]
        public void HitstopIsCappedAtOneHundredTwentyMilliseconds()
        {
            Assert.AreEqual(FeelDefaults.HitstopHeavy, HitFeedback.For(new HitEvent { TargetIndex = 2, Kind = HitKind.Body, Hitstop = FeelDefaults.HitstopHeavy }).Hitstop, 1e-6);
            Assert.AreEqual(FeelDefaults.HitstopCap, HitFeedback.For(new HitEvent { TargetIndex = 2, Kind = HitKind.Body, Hitstop = FeelDefaults.HitstopEarthshaker }).Hitstop, 1e-6);
            Assert.AreEqual(0f, HitFeedback.For(new HitEvent { TargetIndex = 2, Kind = HitKind.Body }).Hitstop);
        }

        [Test]
        public void HeroColourComesFromTheCatalog()
        {
            Assert.AreEqual(Rgb.FromHex(HeroCatalog.Get("bozkurt").Stats.ColorHex, FxPalette.White), HitFeedback.HeroColor("bozkurt"));
            Assert.AreEqual(FxPalette.White, HitFeedback.HeroColor(null));
        }

        // ---- primitive maths (15.1, 15.5) ----------------------------------------------------------------------

        [Test]
        public void GlowsAreCapped()
        {
            Assert.AreEqual(0.6f, FxMath.GlowSize(1f), 1e-6);
            Assert.AreEqual(1.6f, FxMath.GlowSize(7f), 1e-6);
            Assert.AreEqual(0.3f, FxMath.GlowAlpha);
        }

        [Test]
        public void EasingEndsWhereItShould()
        {
            Assert.AreEqual(0f, FxMath.EaseOutExpo(0f), 1e-6);
            Assert.AreEqual(1f, FxMath.EaseOutExpo(1f), 1e-6);
            Assert.Greater(FxMath.EaseOutExpo(0.3f), 0.85f);
            Assert.AreEqual(0f, FxMath.EaseOutBack(0f), 1e-5);
            Assert.AreEqual(1f, FxMath.EaseOutBack(1f), 1e-5);
            Assert.Greater(FxMath.EaseOutBack(0.6f), 1f, "overshoots before settling");
            Assert.AreEqual(1f, FxMath.RingAlpha(0f));
            Assert.AreEqual(0.75f, FxMath.RingAlpha(0.5f), 1e-6);
            Assert.AreEqual(0f, FxMath.RingAlpha(1f));
        }

        [Test]
        public void RampStartsWhiteHotAndFades()
        {
            var c = FxPalette.Curse;
            var birth = FxMath.Ramp(c, 0f);
            Assert.Greater(birth.R, c.R);
            Assert.AreEqual(FxMath.RampAlpha, birth.A, 1e-5);
            var at18 = FxMath.Ramp(c, 0.18f);
            Assert.AreEqual(c.R, at18.R, 1e-4);
            Assert.Less(FxMath.Ramp(c, 0.55f).Max, c.Max);
            Assert.AreEqual(0f, FxMath.Ramp(c, 1f).A, 1e-5);
        }

        [Test]
        public void CountsScaleWithRadius()
        {
            Assert.AreEqual(16, FxMath.FlameCount(0f));
            Assert.AreEqual(70, FxMath.FlameCount(10f));
            Assert.That(FxMath.FlameCount(3f), Is.InRange(16, 70));
            Assert.AreEqual(14, FxMath.DirtCount(1f));
            Assert.AreEqual(0f, FxMath.CameraFade(0.8f));
            Assert.AreEqual(1f, FxMath.CameraFade(3.2f));
        }
    }
}
