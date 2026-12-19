using System;
using System.Collections.Generic;
using Otuken.Core;

// Engine-free: maps GameSettings to the settings file and back, keeping the original key names and sections
// (game, controls/keys, ui/lang) from docs/SPEC.md 9.1.2.
namespace Otuken.Settings
{
    public static class SettingsFile
    {
        public const string FileName = "settings.json";

        sealed class Field
        {
            public string Key;
            public Func<GameSettings, object> Get;
            public Action<GameSettings, object> Set;
        }

        static readonly Field[] Game =
        {
            S("player_name", s => s.PlayerName, (s, v) => s.PlayerName = v),
            I("avatar", s => s.Avatar, (s, v) => s.Avatar = v),
            S("player_id", s => s.PlayerId, (s, v) => s.PlayerId = v),
            B("third_person", s => s.ThirdPerson, (s, v) => s.ThirdPerson = v),
            B("damage_numbers", s => s.DamageNumbers, (s, v) => s.DamageNumbers = v),
            I("perf", s => s.Perf, (s, v) => s.Perf = v),
            B("tutorial_done", s => s.TutorialDone, (s, v) => s.TutorialDone = v),
            S("map", s => s.Map, (s, v) => s.Map = v),
            S("hero", s => s.Hero, (s, v) => s.Hero = v),
            I("difficulty", s => (int)s.Difficulty, (s, v) => s.Difficulty = (Difficulty)v),
            I("quality", s => s.Quality, (s, v) => s.Quality = v),
            F("render_scale", s => s.RenderScale, (s, v) => s.RenderScale = v),
            I("fps_cap", s => s.FpsCap, (s, v) => s.FpsCap = v),
            I("shadows", s => s.Shadows, (s, v) => s.Shadows = v),
            I("grass", s => s.Grass, (s, v) => s.Grass = v),
            I("window_mode_v2", s => s.WindowMode, (s, v) => s.WindowMode = v),
            S("resolution", s => s.Resolution, (s, v) => s.Resolution = v),
            B("vsync", s => s.VSync, (s, v) => s.VSync = v),
            F("volume", s => s.Volume, (s, v) => s.Volume = v),
            F("music_volume", s => s.MusicVolume, (s, v) => s.MusicVolume = v),
            F("sfx_volume", s => s.SfxVolume, (s, v) => s.SfxVolume = v),
            F("lines_volume", s => s.LinesVolume, (s, v) => s.LinesVolume = v),
            F("ambience_volume", s => s.AmbienceVolume, (s, v) => s.AmbienceVolume = v),
            B("bg_mute", s => s.BackgroundMute, (s, v) => s.BackgroundMute = v),
            B("subtitles_v2", s => s.Subtitles, (s, v) => s.Subtitles = v),
            new Field { Key = "voice_mode", Get = s => VoiceModeName(s.VoiceMode), Set = (s, v) => s.VoiceMode = VoiceModeOf(v, s.VoiceMode) },
            F("voice_volume", s => s.VoiceVolume, (s, v) => s.VoiceVolume = v),
            I("noise_sup", s => s.NoiseSuppression, (s, v) => s.NoiseSuppression = v),
            F("mic_sens", s => s.MicSensitivity, (s, v) => s.MicSensitivity = v),
            F("sensitivity", s => s.Sensitivity, (s, v) => s.Sensitivity = v),
            B("invert_y", s => s.InvertY, (s, v) => s.InvertY = v),
            F("hud_scale", s => s.HudScale, (s, v) => s.HudScale = v),
            F("button_opacity", s => s.ButtonOpacity, (s, v) => s.ButtonOpacity = v),
            B("gyro", s => s.Gyro, (s, v) => s.Gyro = v),
            F("gyro_sens", s => s.GyroSensitivity, (s, v) => s.GyroSensitivity = v),
            B("vibration", s => s.Vibration, (s, v) => s.Vibration = v),
            S("touch_layout", s => s.TouchLayoutJson, (s, v) => s.TouchLayoutJson = v),
        };

        /// <summary>Settings to the file text.</summary>
        public static string ToJson(GameSettings s)
        {
            var game = new Dictionary<string, object>();
            foreach (var f in Game) game[f.Key] = f.Get(s);
            var root = new Dictionary<string, object>
            {
                ["version"] = s.Version,
                ["game"] = game,
                ["controls"] = new Dictionary<string, object> { ["keys"] = s.KeyBindingsJson ?? "" },
                ["ui"] = new Dictionary<string, object> { ["lang"] = s.Language },
            };
            return MiniJson.Write(root);
        }

        /// <summary>
        /// File text to settings. Missing or mistyped keys keep their <see cref="GameSettings"/> defaults; a broken
        /// file gives plain defaults. Values are not clamped here: call <see cref="SettingsRules.Normalize"/>.
        /// </summary>
        public static GameSettings FromJson(string json)
        {
            var s = new GameSettings();
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) return s;
            if (root.TryGetValue("version", out var ver) && ver is double dv) s.Version = (int)dv;
            if (root.TryGetValue("game", out var g) && g is Dictionary<string, object> game)
                foreach (var f in Game)
                    if (game.TryGetValue(f.Key, out var v) && v != null) f.Set(s, v);
            if (root.TryGetValue("controls", out var c) && c is Dictionary<string, object> controls
                && controls.TryGetValue("keys", out var k) && k is string keys)
                s.KeyBindingsJson = keys;
            if (root.TryGetValue("ui", out var u) && u is Dictionary<string, object> ui
                && ui.TryGetValue("lang", out var l) && l is string lang)
                s.Language = lang;
            return s;
        }

        public static string VoiceModeName(int mode) => mode == 0 ? "off" : (mode == 2 ? "open" : "ptt");

        static int VoiceModeOf(object v, int fallback)
        {
            if (v is string str) return str == "off" ? 0 : (str == "open" ? 2 : (str == "ptt" ? 1 : fallback));
            if (v is double d) return (int)d;
            return fallback;
        }

        static Field S(string key, Func<GameSettings, string> get, Action<GameSettings, string> set) =>
            new Field { Key = key, Get = s => get(s) ?? "", Set = (s, v) => { if (v is string x) set(s, x); } };

        static Field I(string key, Func<GameSettings, int> get, Action<GameSettings, int> set) =>
            new Field { Key = key, Get = s => get(s), Set = (s, v) => { if (v is double x && !double.IsNaN(x)) set(s, (int)Math.Round(x)); } };

        static Field F(string key, Func<GameSettings, float> get, Action<GameSettings, float> set) =>
            new Field { Key = key, Get = s => get(s), Set = (s, v) => { if (v is double x) set(s, (float)x); } };

        static Field B(string key, Func<GameSettings, bool> get, Action<GameSettings, bool> set) =>
            new Field { Key = key, Get = s => get(s), Set = (s, v) => { if (v is bool x) set(s, x); } };
    }
}
