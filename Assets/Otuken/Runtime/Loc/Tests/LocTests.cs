using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Otuken.Core;
using Otuken.Loc;

namespace Otuken.Loc.Tests
{
    public class LocTests
    {
        const string Csv = "key,en,tr\n# comment\nplay,PLAY,OYNA\nonly_en,English only,\nonly_tr,,Yalnız Türkçe\n" +
                           "respawn,Back at camp in {0},{0} sn sonra obaya dönüyorsun\n" +
                           "quoted,\"Hello, \"\"rider\"\"\",\"Merhaba, \"\"akıncı\"\"\"\n" +
                           "multi,\"line one\nline two\",\"satır bir\nsatır iki\"\n" +
                           "secs,{0:0.0} s,{0:0.0} sn\n";

        [Test]
        public void ParsesQuotedCommasNewlinesAndSkipsHeaderAndComments()
        {
            var t = LocTable.Parse(Csv);
            Assert.AreEqual(7, t.Count);
            Assert.AreEqual("Hello, \"rider\"", t.Get("quoted", "en"));
            Assert.AreEqual("Merhaba, \"akıncı\"", t.Get("quoted", "tr"));
            Assert.AreEqual("line one\nline two", t.Get("multi", "en"));
            Assert.IsFalse(t.Has("key"));
        }

        [Test]
        public void LookupFallsBackTurkishToEnglishToKey()   // SPEC 10.1
        {
            var t = LocTable.Parse(Csv);
            Assert.AreEqual("OYNA", t.Get("play", "tr"));
            Assert.AreEqual("PLAY", t.Get("play", "en"));
            Assert.AreEqual("English only", t.Get("only_en", "tr"));
            Assert.AreEqual("no.such.key", t.Get("no.such.key", "tr"));
            Assert.AreEqual("no.such.key", t.Get("no.such.key", "en"));
            Assert.AreEqual("Yalnız Türkçe", t.Get("only_tr", "en"));
        }

        [Test]
        public void LocalizerFormatsAndRaisesLanguageChangedOnce()
        {
            var loc = new Localizer(LocTable.Parse(Csv));
            Assert.AreEqual("tr", loc.Language);
            Assert.AreEqual("5 sn sonra obaya dönüyorsun", loc.T("respawn", 5));
            int changes = 0;
            loc.LanguageChanged += () => changes++;
            loc.SetLanguage("en");
            loc.SetLanguage("en");
            Assert.AreEqual(1, changes);
            Assert.AreEqual("Back at camp in 5", loc.T("respawn", 5));
            loc.SetLanguage("de");   // unknown → Turkish (the default)
            Assert.AreEqual("tr", loc.Language);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void NumbersUseDecimalCommaInTurkish()
        {
            var loc = new Localizer(LocTable.Parse(Csv));
            Assert.AreEqual("2,5 sn", loc.T("secs", 2.5f));
            loc.SetLanguage("en");
            Assert.AreEqual("2.5 s", loc.T("secs", 2.5f));
        }

        [Test]
        public void FormatNeverThrowsOnBadTemplates()
        {
            Assert.AreEqual("a {1} b", LocText.Format("a {1} b", new object[] { 1 }, "en"));
            Assert.AreEqual("{x} {", LocText.Format("{x} {", new object[] { 1 }, "en"));
            Assert.AreEqual("7 and {", LocText.Format("{0} and {", new object[] { 7 }, "en"));
            Assert.AreEqual("plain", LocText.Format("plain", null, "en"));
        }

        [Test]
        public void TurkishUpperCaseKeepsTheDots()   // SPEC 10.6
        {
            Assert.AreEqual("İSTANBUL", LocText.Upper("istanbul", "tr"));
            Assert.AreEqual("ISTANBUL", LocText.Upper("istanbul", "en"));
            Assert.AreEqual("KIRIM", LocText.Upper("kırım", "tr"));
            Assert.AreEqual("ılık", LocText.Lower("ILIK", "tr"));
        }

        [Test]
        public void PercentPutsTheSignWhereEachLanguageDoes()   // SPEC 10.7
        {
            Assert.AreEqual("%42", LocText.Percent(0.42f, "tr"));
            Assert.AreEqual("42%", LocText.Percent(0.42f, "en"));
        }

        [Test]
        public void MissingKeyPassesThroughWithoutArgsCrash()
        {
            var loc = new Localizer(new LocTable());
            Assert.AreEqual("net.host_left", loc.T("net.host_left"));
            Assert.AreEqual("respawn", loc.T("respawn", 3));
        }

        // ---- the shipped table ---------------------------------------------------------------------------------

        static LocTable Shipped()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "Assets", "Otuken", "Resources", "Loc", "strings.csv");
                if (File.Exists(p)) return LocTable.Parse(File.ReadAllText(p));
            }
            Assert.Fail("strings.csv not found from " + Directory.GetCurrentDirectory());
            return null;
        }

        static readonly string[] Heroes = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik", "bozkurt", "ulgen", "sahmaran", "kam" };

        [Test]
        public void ShippedTableHasTheSpecPairs()   // SPEC 10.10
        {
            var t = Shipped();
            Assert.Greater(t.Count, 700);
            Assert.AreEqual("OYNA", t.Get("play_big", "tr"));
            Assert.AreEqual("ATLAN!", t.Get("ride", "tr"));
            Assert.AreEqual("DÜŞTÜN", t.Get("fallen", "tr"));
            Assert.AreEqual("{0} sn sonra obaya dönüyorsun", t.Get("respawn", "tr"));
            Assert.AreEqual("Back at camp in {0}", t.Get("respawn", "en"));
            Assert.AreEqual("ZAFER", t.Get("victory", "tr"));
            Assert.AreEqual("YENİLGİ", t.Get("defeat", "tr"));
            Assert.AreEqual("BERABERE", t.Get("draw", "tr"));
            Assert.AreEqual("ÖLDÜRME", t.Get("col_k", "tr"));
            Assert.AreEqual("Tengri'nin Ordusu", t.Get("team_tengri", "tr"));
            Assert.AreEqual("Erlik's Horde", t.Get("team_erlik", "en"));
            Assert.AreEqual("DESTANSI", t.Get("tk_multi_5", "tr"));   // 10.5 split
        }

        [Test]
        public void ShippedTableCoversEveryHeroAndModuleKey()
        {
            var t = Shipped();
            var slots = new[] { AbilitySlot.Fire, AbilitySlot.Alt, AbilitySlot.Skill1, AbilitySlot.Skill2, AbilitySlot.Ult, AbilitySlot.Passive };
            foreach (var h in Heroes)
            {
                foreach (var key in new[] { LocKeys.HeroTitle(h), LocKeys.HeroLore(h), LocKeys.HeroStory(h), LocKeys.HeroTip(h, 0) })
                    Assert.IsTrue(t.HasIn(key, "en") && t.HasIn(key, "tr"), key);
                foreach (var s in slots)
                    Assert.IsTrue(t.HasIn(LocKeys.AbilityName(h, s), "tr") && t.HasIn(LocKeys.AbilityDesc(h, s), "en"), h + " " + s);
                foreach (var ev in new[] { "skill", "skill2", "ult", "ult_enemy", "kill", "death", "spawn" })
                    Assert.IsTrue(t.HasIn("voice." + h + "." + ev, "tr") && t.HasIn("voice." + h + "." + ev, "en"), h + " " + ev);
            }
            foreach (var m in new[] { GameMode.Control, GameMode.Ctf, GameMode.Escort, GameMode.Deathmatch, GameMode.Ffa })
                Assert.IsTrue(t.HasIn(LocKeys.Mode(m), "tr"), m.ToString());
            foreach (var map in new[] { "otuken", "orhun", "ergenekon", "olum", "herkes" }) Assert.IsTrue(t.HasIn(LocKeys.Map(map), "en"), map);
            foreach (var r in new[] { Role.Tank, Role.Damage, Role.Support }) Assert.IsTrue(t.HasIn(LocKeys.Role(r), "tr"), r.ToString());
            foreach (var k in new[] { "net.refused.protocol", "net.refused.platform", "net.refused.password", "net.refused.in_progress",
                                      "net.refused.full", "net.refused.team_full", "net.connect_failed", "net.host_left", "net.player_left", "net.bind_failed",
                                      "contested", "claiming", "overtime", "rolling_back", "sudden_death", "flag_taken", "round_break",
                                      "ann_point_captured", "ann_flag_taken", "diff_easy", "pause_online", "tk_you", "tk_count",
                                      "account.error.network", "account.error.invalid_credentials", "account.error.name_once_a_week" })
                Assert.IsTrue(t.HasIn(k, "tr") && t.HasIn(k, "en"), k);
        }

        [Test]
        public void ShippedPlaceholdersMatchBetweenLanguages()   // SPEC 10.4
        {
            string dir = Directory.GetCurrentDirectory(), text = null;
            for (int i = 0; i < 6 && dir != null && text == null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, "Assets", "Otuken", "Resources", "Loc", "strings.csv");
                if (File.Exists(p)) text = File.ReadAllText(p);
            }
            Assert.NotNull(text);
            Assert.IsFalse(Regex.IsMatch(text, @"%(\.\d)?[sdf]\b"), "Godot placeholders left in the table");
            var t = LocTable.Parse(text);
            var ph = new Regex(@"\{\d+(:[^}]*)?\}");
            foreach (var line in text.Split('\n'))
            {
                int comma = line.IndexOf(',');
                if (comma <= 0) continue;
                string key = line.Substring(0, comma);
                if (!t.HasIn(key, "en") || !t.HasIn(key, "tr")) continue;
                var a = ph.Matches(t.Get(key, "en"));
                var b = ph.Matches(t.Get(key, "tr"));
                Assert.AreEqual(a.Count > 0, b.Count > 0, key);
            }
        }
    }
}
