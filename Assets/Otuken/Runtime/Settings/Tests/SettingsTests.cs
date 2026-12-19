using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Settings.Tests
{
    public class SettingsTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Presets_MatchSpec921()
        {
            var s = new GameSettings();
            QualityPreset.ApplyTo(s, QualityPreset.Low);
            Assert.AreEqual(0.67f, s.RenderScale, Eps); Assert.AreEqual(0, s.Shadows); Assert.AreEqual(1, s.Grass);
            QualityPreset.ApplyTo(s, QualityPreset.Medium);
            Assert.AreEqual(0.85f, s.RenderScale, Eps); Assert.AreEqual(1, s.Shadows); Assert.AreEqual(1, s.Grass);
            QualityPreset.ApplyTo(s, QualityPreset.High);
            Assert.AreEqual(1f, s.RenderScale, Eps); Assert.AreEqual(2, s.Shadows); Assert.AreEqual(2, s.Grass);
            Assert.AreEqual(35f, QualityPreset.ShadowDistance[1]); Assert.AreEqual(60f, QualityPreset.ShadowDistance[2]);
            Assert.AreEqual(2, QualityPreset.ShadowCascades[2]); Assert.AreEqual(2048, QualityPreset.ShadowAtlas[2]);
            Assert.AreEqual(0.5f, QualityPreset.GrassDensity[1]);
        }

        [Test]
        public void PlatformDefaults_PcHighUncapped_PhoneMedium30()
        {
            var pc = new GameSettings();
            SettingsRules.Normalize(pc, mobile: false);
            Assert.AreEqual(QualityPreset.High, pc.Quality); Assert.AreEqual(0, pc.FpsCap);
            var phone = new GameSettings();
            SettingsRules.Normalize(phone, mobile: true);
            Assert.AreEqual(QualityPreset.Medium, phone.Quality); Assert.AreEqual(30, phone.FpsCap);
            Assert.AreEqual(0.85f, phone.RenderScale, Eps);
        }

        [Test]
        public void Defaults_MatchTheSettingsTable()
        {
            var s = new GameSettings();
            SettingsRules.Normalize(s, false);
            Assert.IsTrue(s.ThirdPerson); Assert.IsTrue(s.DamageNumbers); Assert.AreEqual(0, s.Perf); Assert.AreEqual("tr", s.Language);
            Assert.AreEqual(1, s.WindowMode); Assert.IsTrue(s.VSync); Assert.AreEqual("", s.Resolution);
            Assert.AreEqual(0.8f, s.Volume, Eps); Assert.AreEqual(0.6f, s.MusicVolume, Eps); Assert.AreEqual(1f, s.SfxVolume, Eps);
            Assert.AreEqual(1f, s.LinesVolume, Eps); Assert.AreEqual(0.6f, s.AmbienceVolume, Eps); Assert.IsTrue(s.BackgroundMute);
            Assert.IsFalse(s.Subtitles); Assert.AreEqual(1, s.VoiceMode); Assert.AreEqual(1f, s.VoiceVolume, Eps);
            Assert.AreEqual(1, s.NoiseSuppression); Assert.AreEqual(1f, s.MicSensitivity, Eps); Assert.AreEqual(1f, s.Sensitivity, Eps);
            Assert.IsFalse(s.InvertY); Assert.AreEqual(1f, s.HudScale, Eps); Assert.AreEqual(0.8f, s.ButtonOpacity, Eps);
            Assert.IsFalse(s.Gyro); Assert.AreEqual(1f, s.GyroSensitivity, Eps); Assert.IsTrue(s.Vibration);
            Assert.AreEqual("bozkurt", s.Hero);
        }

        [Test]
        public void Normalize_ClampsEveryRange()
        {
            var s = new GameSettings
            {
                Avatar = 99, Perf = 7, Language = "de", Hero = "nobody", Difficulty = (Difficulty)9, RenderScale = 0.1f,
                Shadows = 5, Grass = -1, FpsCap = 45, WindowMode = 9, Resolution = "123x4", Volume = 3f, MusicVolume = -1f,
                VoiceMode = 4, VoiceVolume = 9f, NoiseSuppression = -2, MicSensitivity = 0.1f, Sensitivity = 9f,
                HudScale = 0.1f, ButtonOpacity = 0f, GyroSensitivity = 7f, PlayerName = "  <b>Kaya_The-Great.Of.Steppe</b> ",
                KeyBindingsJson = null, Quality = 1,
            };
            SettingsRules.Normalize(s, false);
            Assert.AreEqual(51, s.Avatar); Assert.AreEqual(2, s.Perf); Assert.AreEqual("tr", s.Language); Assert.AreEqual("bozkurt", s.Hero);
            Assert.AreEqual(Difficulty.Normal, s.Difficulty); Assert.AreEqual(0.5f, s.RenderScale, Eps); Assert.AreEqual(2, s.Shadows);
            Assert.AreEqual(0, s.Grass); Assert.AreEqual(0, s.FpsCap); Assert.AreEqual(2, s.WindowMode); Assert.AreEqual("", s.Resolution);
            Assert.AreEqual(1f, s.Volume); Assert.AreEqual(0f, s.MusicVolume); Assert.AreEqual(2, s.VoiceMode); Assert.AreEqual(1.5f, s.VoiceVolume);
            Assert.AreEqual(0, s.NoiseSuppression); Assert.AreEqual(0.5f, s.MicSensitivity, Eps); Assert.AreEqual(2f, s.Sensitivity, Eps);
            Assert.AreEqual(0.7f, s.HudScale, Eps); Assert.AreEqual(0.3f, s.ButtonOpacity, Eps); Assert.AreEqual(3f, s.GyroSensitivity, Eps);
            Assert.AreEqual("bKaya_The-Great.", s.PlayerName, "markup characters dropped, 16 characters at most");
            Assert.AreEqual("", s.KeyBindingsJson);
            Assert.AreEqual(QualityPreset.Custom, s.Quality, "0.5 / 2 / 0 matches no preset");
        }

        [Test]
        public void RenderScale_SnapsToFivePercentSteps()
        {
            var s = new GameSettings { RenderScale = 0.8333f, Quality = 3 };
            SettingsRules.Normalize(s, false);
            Assert.AreEqual(0.85f, s.RenderScale, Eps);
        }

        [Test]
        public void HandChange_RematchesPresetOrGoesCustom_921()
        {
            var before = new GameSettings();
            QualityPreset.ApplyTo(before, QualityPreset.High);
            var after = before.Clone();
            after.Shadows = 1;
            SettingsRules.SettleQuality(before, after);
            Assert.AreEqual(QualityPreset.Custom, after.Quality);
            var back = after.Clone();
            back.RenderScale = 0.85f; back.Grass = 1;
            SettingsRules.SettleQuality(after, back);
            Assert.AreEqual(QualityPreset.Medium, back.Quality, "hand values equal to Medium re-match it");
            var pick = back.Clone();
            pick.Quality = QualityPreset.Low;
            SettingsRules.SettleQuality(back, pick);
            Assert.AreEqual(0.67f, pick.RenderScale, Eps); Assert.AreEqual(0, pick.Shadows); Assert.AreEqual(1, pick.Grass);
        }

        [Test]
        public void RenderRows_NeverExceed1080_922()
        {
            Assert.AreEqual(0.5f, SettingsRules.EffectiveRenderScale(1f, 2160), Eps);
            Assert.AreEqual(0.75f, SettingsRules.EffectiveRenderScale(1f, 1440), Eps);
            Assert.AreEqual(0.85f, SettingsRules.EffectiveRenderScale(0.85f, 1080), Eps);
            Assert.AreEqual(0.67f, SettingsRules.EffectiveRenderScale(0.67f, 720), Eps);
        }

        [Test]
        public void FirstLaunch_GeneratesNameAndId_822()
        {
            var s = new GameSettings();
            Assert.IsTrue(SettingsRules.FillFirstLaunch(s, new Random(5)));
            StringAssert.IsMatch(@"^(Alp|Bögü|Kaya|Tonga|Bilge|Ilteriş|Toygar|Ayaz)\d\d$", s.PlayerName);
            StringAssert.IsMatch("^[0-9a-f]{16}$", s.PlayerId);
            Assert.IsFalse(SettingsRules.FillFirstLaunch(s, new Random(6)), "a saved name is kept");
        }

        [Test]
        public void File_RoundTripsWithOriginalKeys_912()
        {
            var s = new GameSettings { PlayerName = "Ayaz17", Avatar = 13, VoiceMode = 2, Language = "en", RenderScale = 0.85f,
                                       KeyBindingsJson = "{\"bindings\":[{\"path\":\"<Keyboard>/f\"}]}", TouchLayoutJson = "{\"fire\":[-20,-18,1.2]}" };
            string json = SettingsFile.ToJson(s);
            StringAssert.Contains("\"player_name\": \"Ayaz17\"", json);
            StringAssert.Contains("\"window_mode_v2\"", json);
            StringAssert.Contains("\"subtitles_v2\"", json);
            StringAssert.Contains("\"voice_mode\": \"open\"", json);
            var root = (Dictionary<string, object>)MiniJson.Parse(json);
            Assert.AreEqual("en", ((Dictionary<string, object>)root["ui"])["lang"]);
            var back = SettingsFile.FromJson(json);
            Assert.AreEqual("Ayaz17", back.PlayerName); Assert.AreEqual(13, back.Avatar); Assert.AreEqual(2, back.VoiceMode);
            Assert.AreEqual("en", back.Language); Assert.AreEqual(0.85f, back.RenderScale, Eps);
            Assert.AreEqual(s.KeyBindingsJson, back.KeyBindingsJson); Assert.AreEqual(s.TouchLayoutJson, back.TouchLayoutJson);
        }

        [Test]
        public void File_BrokenOrMistyped_FallsBackToDefaults()
        {
            Assert.AreEqual(0.8f, SettingsFile.FromJson("{not json").Volume, Eps);
            var s = SettingsFile.FromJson("{\"game\":{\"volume\":\"loud\",\"vsync\":1,\"voice_mode\":\"off\"}}");
            Assert.AreEqual(0.8f, s.Volume, Eps); Assert.IsTrue(s.VSync); Assert.AreEqual(0, s.VoiceMode);
        }

        [Test]
        public void MiniJson_ParsesNestedValuesAndEscapes()
        {
            var o = (Dictionary<string, object>)MiniJson.Parse("{\"a\":[1,2.5,-3e2],\"b\":{\"c\":\"x\\\"y\\u00e7\"},\"d\":null,\"e\":false}");
            var a = (List<object>)o["a"];
            Assert.AreEqual(3, a.Count); Assert.AreEqual(-300.0, (double)a[2], 1e-9);
            Assert.AreEqual("x\"yç", ((Dictionary<string, object>)o["b"])["c"]);
            Assert.IsNull(o["d"]); Assert.AreEqual(false, o["e"]);
            Assert.IsNull(MiniJson.Parse("{\"a\":1} trailing"));
            Assert.AreEqual("{\"k\":\"a\\nb\"}", MiniJson.Write(new Dictionary<string, object> { ["k"] = "a\nb" }, pretty: false));
        }

        [Test]
        public void Service_ChangeClampsSavesAndRaises()
        {
            string dir = Path.Combine(Path.GetTempPath(), "otuken-settings-" + Guid.NewGuid().ToString("N"));
            try
            {
                var svc = new SettingsService(dir, mobile: true, engine: null, seed: 3);
                Assert.IsTrue(svc.FirstLaunch);
                Assert.IsTrue(File.Exists(svc.FilePath), "first launch writes the generated name");
                GameSettings seen = null;
                svc.Changed += s => seen = s;
                svc.Change(s => { s.Sensitivity = 5f; s.Quality = QualityPreset.High; });
                Assert.AreSame(svc.Current, seen);
                Assert.AreEqual(2f, svc.Current.Sensitivity, Eps);
                Assert.AreEqual(1f, svc.Current.RenderScale, Eps, "picking High applies its values");
                var again = new SettingsService(dir, mobile: true, engine: null, seed: 4);
                Assert.IsFalse(again.FirstLaunch);
                Assert.AreEqual(svc.Current.PlayerName, again.Current.PlayerName);
                Assert.AreEqual(QualityPreset.High, again.Current.Quality);
                Assert.AreEqual(30, again.Current.FpsCap);
                again.ResetToDefaults();
                Assert.AreEqual(svc.Current.PlayerName, again.Current.PlayerName, "reset keeps the name");
                Assert.AreEqual(QualityPreset.Medium, again.Current.Quality);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }
}
