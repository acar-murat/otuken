using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Otuken
{
    public enum QualityPreset { Low = 0, Medium = 1, High = 2, Custom = 3 }

    /// <summary>
    /// Player settings, PC key bindings (#60), touch layout, graphics presets (with 1080p 3D row cap),
    /// career statistics (#21), and the 48 built-in avatars (#49).
    /// Ported from scripts/settings.gd, scripts/stats.gd, and scripts/avatars.gd.
    /// </summary>
    public static class Settings
    {
        public static bool ThirdPerson = true;
        public static float Sensitivity = 1.0f;
        public static bool InvertY;
        public static float Volume = 0.8f, MusicVolume = 0.6f, SfxVolume = 1.0f, LinesVolume = 1.0f, AmbienceVolume = 0.6f;
        public static bool BgMute = true;
        public static bool Subtitles; // off by default (commit 03e7abd)
        public static bool TutorialDone;
        public static readonly HashSet<string> ModesSeen = new HashSet<string>();

        public static QualityPreset Quality = QualityPreset.High;
        public static float RenderScale = 1.0f;
        public static int FpsCap = 60;
        public static int Shadows = 2; // 0 off, 1 low, 2 high
        public static int Grass = 2;   // 0 off, 1 sparse, 2 full
        public static int WindowMode = 1; // PC opens borderless fullscreen by default (commit c9d85ab)
        public static string Resolution = "";
        public static bool VSync = true;

        public static float HudScale = 1.0f;
        public static float ButtonOpacity = 0.8f;
        public static bool Gyro;
        public static float GyroSens = 1.0f;
        public static int Perf; // 0 off, 1 FPS, 2 full
        public static bool DamageNumbers = true;
        public static bool Vibration = true;

        public static string Map = "otuken";
        public static string PlayerName = "";
        public static int Avatar;
        public static string LastHero = "bozkurt";   // the home screen opens on Bozkurt
        public static string PlayerId = "";
        public static string GroupLeader = "";
        public static readonly Dictionary<string, string> Friends = new Dictionary<string, string>();

        public static string VoiceMode = "ptt"; // "off", "ptt", "open"
        public static int NoiseSup = 1;
        public static float MicSens = 1.0f;
        public static float VoiceVolume = 1.0f;

        // Touch layout overrides: button id -> Vector3(offsetX, offsetY from bottom-right, scaleMul)
        public static readonly Dictionary<string, Vector3> TouchLayout = new Dictionary<string, Vector3>();

        // Key bindings (#60): action -> KeyCode (arrows always move too)
        public static readonly string[] KeyActions = { "fwd", "back", "left", "right", "jump", "skill", "skill2", "ult", "hero", "talk" };
        public static readonly Dictionary<string, KeyCode> KeyDefaults = new Dictionary<string, KeyCode>
        {
            ["fwd"] = KeyCode.W, ["back"] = KeyCode.S, ["left"] = KeyCode.A, ["right"] = KeyCode.D,
            ["jump"] = KeyCode.Space, ["skill"] = KeyCode.E, ["skill2"] = KeyCode.LeftShift,
            ["ult"] = KeyCode.Q, ["hero"] = KeyCode.H, ["talk"] = KeyCode.V,
        };
        public static readonly Dictionary<string, KeyCode> Keys = new Dictionary<string, KeyCode>(KeyDefaults);

        public static readonly int[] FpsCaps = { 30, 60, 90, 120, 0 };
        public static readonly string[] Resolutions = { "1280x720", "1600x900", "1920x1080", "2560x1440", "3840x2160" };
        static readonly float[] GrassFractions = { 0f, 0.5f, 1.0f };
        public static float GrassFraction => GrassFractions[Mathf.Clamp(Grass, 0, 2)];

        static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

        public static KeyCode Key(string action)
            => Keys.TryGetValue(action, out var k) ? k : (KeyDefaults.TryGetValue(action, out var d) ? d : KeyCode.None);

        public static void ResetKeys()
        {
            Keys.Clear();
            foreach (var kv in KeyDefaults) Keys[kv.Key] = kv.Value;
        }

        public static void SetPreset(QualityPreset q)
        {
            Quality = q;
            switch (q)
            {
                case QualityPreset.Low: RenderScale = 0.67f; Shadows = 0; Grass = 1; break;
                case QualityPreset.Medium: RenderScale = 0.85f; Shadows = 1; Grass = 1; break;
                case QualityPreset.High: RenderScale = 1.00f; Shadows = 2; Grass = 2; break;
            }
        }

        public static void MatchPreset()
        {
            if (Mathf.Approximately(RenderScale, 0.67f) && Shadows == 0 && Grass == 1) Quality = QualityPreset.Low;
            else if (Mathf.Approximately(RenderScale, 0.85f) && Shadows == 1 && Grass == 1) Quality = QualityPreset.Medium;
            else if (Mathf.Approximately(RenderScale, 1.00f) && Shadows == 2 && Grass == 2) Quality = QualityPreset.High;
            else Quality = QualityPreset.Custom;
        }

        public static string MyId()
        {
            string env = Environment.GetEnvironmentVariable("OTUKEN_PID");
            if (!string.IsNullOrEmpty(env)) return env;
            if (string.IsNullOrEmpty(PlayerId))
            {
                PlayerId = Guid.NewGuid().ToString("N").Substring(0, 16);
                Save();
            }
            return PlayerId;
        }

        public static void Load()
        {
            bool mobile = Application.isMobilePlatform;
            SetPreset(mobile ? QualityPreset.Medium : QualityPreset.High);
            FpsCap = mobile ? 30 : 0;
            ResetKeys();

            try
            {
                if (File.Exists(FilePath))
                {
                    var d = MiniJson.Parse(File.ReadAllText(FilePath)) as Dictionary<string, object>;
                    if (d != null)
                    {
                        ThirdPerson = GetB(d, "third_person", ThirdPerson);
                        Sensitivity = Mathf.Clamp(GetF(d, "sensitivity", Sensitivity), 0.4f, 2.0f);
                        InvertY = GetB(d, "invert_y", InvertY);
                        Volume = Mathf.Clamp01(GetF(d, "volume", Volume));
                        MusicVolume = Mathf.Clamp01(GetF(d, "music_volume", MusicVolume));
                        SfxVolume = Mathf.Clamp01(GetF(d, "sfx_volume", SfxVolume));
                        LinesVolume = Mathf.Clamp01(GetF(d, "lines_volume", LinesVolume));
                        AmbienceVolume = Mathf.Clamp01(GetF(d, "ambience_volume", AmbienceVolume));
                        BgMute = GetB(d, "bg_mute", BgMute);
                        Subtitles = GetB(d, "subtitles_v2", Subtitles);
                        TutorialDone = GetB(d, "tutorial_done", TutorialDone);
                        RenderScale = Mathf.Clamp(GetF(d, "render_scale", RenderScale), 0.5f, 1.0f);
                        Shadows = Mathf.Clamp(GetI(d, "shadows", Shadows), 0, 2);
                        Grass = Mathf.Clamp(GetI(d, "grass", Grass), 0, 2);
                        FpsCap = GetI(d, "fps_cap", FpsCap);
                        WindowMode = Mathf.Clamp(GetI(d, "window_mode_v2", WindowMode), 0, 2);
                        Resolution = GetS(d, "resolution", Resolution);
                        VSync = GetB(d, "vsync", VSync);
                        HudScale = Mathf.Clamp(GetF(d, "hud_scale", HudScale), 0.7f, 1.4f);
                        ButtonOpacity = Mathf.Clamp(GetF(d, "button_opacity", ButtonOpacity), 0.3f, 1.0f);
                        Gyro = GetB(d, "gyro", Gyro);
                        GyroSens = Mathf.Clamp(GetF(d, "gyro_sens", GyroSens), 0.25f, 3.0f);
                        Perf = Mathf.Clamp(GetI(d, "perf", Perf), 0, 2);
                        DamageNumbers = GetB(d, "damage_numbers", DamageNumbers);
                        Vibration = GetB(d, "vibration", Vibration);
                        Map = GetS(d, "map", Map);
                        PlayerName = GetS(d, "player_name", PlayerName);
                        Avatar = Mathf.Clamp(GetI(d, "avatar", Avatar), 0, Avatars.Count - 1);
                        LastHero = GetS(d, "last_hero2", LastHero);
                        PlayerId = GetS(d, "player_id", PlayerId);
                        GroupLeader = GetS(d, "group_leader", GroupLeader);
                        VoiceMode = GetS(d, "voice_mode", VoiceMode);
                        NoiseSup = Mathf.Clamp(GetI(d, "noise_sup", NoiseSup), 0, 2);
                        MicSens = Mathf.Clamp(GetF(d, "mic_sens", MicSens), 0.5f, 2.5f);
                        VoiceVolume = Mathf.Clamp(GetF(d, "voice_volume", VoiceVolume), 0f, 1.5f);

                        if (d.TryGetValue("modes_seen", out var ms) && ms is List<object> msl)
                            foreach (var x in msl) if (x != null) ModesSeen.Add(x.ToString());

                        if (d.TryGetValue("keys", out var kv) && kv is Dictionary<string, object> kd)
                            foreach (var pair in kd)
                                if (Enum.TryParse(pair.Value?.ToString(), out KeyCode kc)) Keys[pair.Key] = kc;

                        if (d.TryGetValue("friends", out var fv) && fv is Dictionary<string, object> fd)
                            foreach (var pair in fd) Friends[pair.Key] = pair.Value?.ToString() ?? "";

                        if (d.TryGetValue("touch_layout", out var tv) && tv is Dictionary<string, object> td)
                            foreach (var pair in td)
                                if (pair.Value is List<object> tl && tl.Count >= 3)
                                    TouchLayout[pair.Key] = new Vector3(Convert.ToSingle(tl[0]), Convert.ToSingle(tl[1]), Convert.ToSingle(tl[2]));

                        MatchPreset();
                    }
                }
            }
            catch (Exception ex) { Debug.LogWarning("[OTUKEN] Settings load warning: " + ex.Message); }

            string envPerf = Environment.GetEnvironmentVariable("OTUKEN_PERFHUD");
            if (int.TryParse(envPerf, out int ep)) Perf = Mathf.Clamp(ep, 0, 2);
            if (Gyro && SystemInfo.supportsGyroscope) Input.gyro.enabled = true;
        }

        public static void Save()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OTUKEN_PID"))) return;
            try
            {
                var keysObj = new Dictionary<string, object>();
                foreach (var kv in Keys) keysObj[kv.Key] = kv.Value.ToString();
                var friendsObj = new Dictionary<string, object>();
                foreach (var kv in Friends) friendsObj[kv.Key] = kv.Value;
                var modesList = new List<object>();
                foreach (var m in ModesSeen) modesList.Add(m);
                var tlObj = new Dictionary<string, object>();
                foreach (var kv in TouchLayout) tlObj[kv.Key] = new List<object> { kv.Value.x, kv.Value.y, kv.Value.z };

                var d = new Dictionary<string, object>
                {
                    ["third_person"] = ThirdPerson, ["sensitivity"] = Sensitivity, ["invert_y"] = InvertY,
                    ["volume"] = Volume, ["music_volume"] = MusicVolume, ["sfx_volume"] = SfxVolume,
                    ["lines_volume"] = LinesVolume, ["ambience_volume"] = AmbienceVolume, ["bg_mute"] = BgMute,
                    ["subtitles_v2"] = Subtitles, ["tutorial_done"] = TutorialDone, ["modes_seen"] = modesList,
                    ["render_scale"] = RenderScale, ["shadows"] = Shadows, ["grass"] = Grass, ["fps_cap"] = FpsCap,
                    ["window_mode_v2"] = WindowMode, ["resolution"] = Resolution, ["vsync"] = VSync,
                    ["hud_scale"] = HudScale, ["button_opacity"] = ButtonOpacity, ["gyro"] = Gyro, ["gyro_sens"] = GyroSens,
                    ["perf"] = Perf, ["damage_numbers"] = DamageNumbers, ["vibration"] = Vibration,
                    ["map"] = Map, ["player_name"] = PlayerName, ["avatar"] = Avatar, ["last_hero2"] = LastHero,
                    ["player_id"] = PlayerId, ["group_leader"] = GroupLeader, ["voice_mode"] = VoiceMode,
                    ["noise_sup"] = NoiseSup, ["mic_sens"] = MicSens, ["voice_volume"] = VoiceVolume,
                    ["keys"] = keysObj, ["friends"] = friendsObj, ["touch_layout"] = tlObj,
                };
                File.WriteAllText(FilePath, MiniJson.Stringify(d));
            }
            catch (Exception ex) { Debug.LogWarning("[OTUKEN] Settings save warning: " + ex.Message); }
        }

        public static void Apply(Light sun, World world, Sfx sfx)
        {
            sfx?.ApplyVolumes();
            QualitySettings.vSyncCount = (!Application.isMobilePlatform && VSync) ? 1 : 0;
            Application.targetFrameRate = FpsCap > 0 ? FpsCap : -1;

            // Cap 3D resolution at 1080 rows on high-DPI screens so integrated GPUs stay fast, while OnGUI HUD stays crisp
            float maxCap = Mathf.Min(1f, 1080f / Mathf.Max(1f, Screen.height));
            float scale3d = Mathf.Clamp(RenderScale * maxCap, 0.35f, 1.0f);
            int sh = Environment.GetEnvironmentVariable("OTUKEN_NO_SHADOW") == "1" ? 0 : Shadows;
            if (Look.Urp) Look.Apply(Camera.main, scale3d, sh); // URP: render scale, shadows, MSAA, post-processing
            else ScalableBufferManager.ResizeBuffers(scale3d, scale3d);

            if (sun != null)
            {
                sun.shadows = sh == 0 ? LightShadows.None : (sh == 1 ? LightShadows.Hard : LightShadows.Soft);
                QualitySettings.shadowDistance = sh == 1 ? 35f : 65f;
            }
            world?.SetGrassDensity(GrassFraction);

            if (!Application.isMobilePlatform && !Application.isEditor && !Application.isBatchMode)
            {
                bool autotest = Environment.GetEnvironmentVariable("OTUKEN_AUTOTEST") == "1";
                var mode = autotest || WindowMode == 0 ? FullScreenMode.Windowed
                         : WindowMode == 1 ? FullScreenMode.FullScreenWindow
                         : FullScreenMode.ExclusiveFullScreen;
                if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
                if (mode == FullScreenMode.Windowed && !string.IsNullOrEmpty(Resolution))
                {
                    var parts = Resolution.Split('x');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int rw) && int.TryParse(parts[1], out int rh))
                        Screen.SetResolution(rw, rh, FullScreenMode.Windowed);
                }
            }
            if (SystemInfo.supportsGyroscope) Input.gyro.enabled = Gyro;
        }

        public static void Buzz()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Vibration && Application.isMobilePlatform) Handheld.Vibrate();
#endif
        }

        static bool GetB(Dictionary<string, object> d, string k, bool def) => d.TryGetValue(k, out var v) && v is bool b ? b : def;
        static int GetI(Dictionary<string, object> d, string k, int def) => d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : def;
        static float GetF(Dictionary<string, object> d, string k, float def) => d.TryGetValue(k, out var v) && v != null ? Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture) : def;
        static string GetS(Dictionary<string, object> d, string k, string def) => d.TryGetValue(k, out var v) && v != null ? v.ToString() : def;
    }

    /// <summary>Career, per-hero, and per-mode statistics saved on the device (#21).</summary>
    public static class Stats
    {
        public struct HeroRec { public int Matches, Wins, Kills, Deaths, TimeSec; }
        public struct ModeRec { public int Matches, Wins; }

        public static int Matches, Wins, Losses, Draws, Kills, Deaths, Assists, Dealt, Healed, BestStreak, TimeSec;
        public static readonly Dictionary<string, HeroRec> Heroes = new Dictionary<string, HeroRec>();
        public static readonly Dictionary<string, ModeRec> Modes = new Dictionary<string, ModeRec>();
        static bool loaded;

        static string FilePath => Path.Combine(Application.persistentDataPath, "stats.json");

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                var d = MiniJson.Parse(File.ReadAllText(FilePath)) as Dictionary<string, object>;
                if (d == null) return;
                Matches = GetI(d, "matches"); Wins = GetI(d, "wins"); Losses = GetI(d, "losses"); Draws = GetI(d, "draws");
                Kills = GetI(d, "kills"); Deaths = GetI(d, "deaths"); Assists = GetI(d, "assists");
                Dealt = GetI(d, "dealt"); Healed = GetI(d, "healed"); BestStreak = GetI(d, "best_streak"); TimeSec = GetI(d, "time");

                if (d.TryGetValue("heroes", out var hv) && hv is Dictionary<string, object> hd)
                    foreach (var kv in hd)
                        if (kv.Value is Dictionary<string, object> r)
                            Heroes[kv.Key] = new HeroRec { Matches = GetI(r, "m"), Wins = GetI(r, "w"), Kills = GetI(r, "k"), Deaths = GetI(r, "d"), TimeSec = GetI(r, "t") };

                if (d.TryGetValue("modes", out var mv) && mv is Dictionary<string, object> md)
                    foreach (var kv in md)
                        if (kv.Value is Dictionary<string, object> r)
                            Modes[kv.Key] = new ModeRec { Matches = GetI(r, "m"), Wins = GetI(r, "w") };
            }
            catch { }
        }

        public static void Record(string heroKey, string mode, int result, int kills, int deaths, int assists, float dealt, float healed, int bestStreak, float seconds)
        {
            Load();
            Matches++;
            if (result > 0) Wins++; else if (result < 0) Losses++; else Draws++;
            Kills += kills; Deaths += deaths; Assists += assists;
            Dealt += Mathf.RoundToInt(dealt); Healed += Mathf.RoundToInt(healed);
            BestStreak = Mathf.Max(BestStreak, bestStreak);
            TimeSec += Mathf.RoundToInt(seconds);

            Heroes.TryGetValue(heroKey, out var hr);
            hr.Matches++; if (result > 0) hr.Wins++; hr.Kills += kills; hr.Deaths += deaths; hr.TimeSec += Mathf.RoundToInt(seconds);
            Heroes[heroKey] = hr;

            Modes.TryGetValue(mode, out var mr);
            mr.Matches++; if (result > 0) mr.Wins++;
            Modes[mode] = mr;
            Save();
        }

        static void Save()
        {
            try
            {
                var hd = new Dictionary<string, object>();
                foreach (var kv in Heroes)
                    hd[kv.Key] = new Dictionary<string, object> { ["m"] = kv.Value.Matches, ["w"] = kv.Value.Wins, ["k"] = kv.Value.Kills, ["d"] = kv.Value.Deaths, ["t"] = kv.Value.TimeSec };
                var md = new Dictionary<string, object>();
                foreach (var kv in Modes)
                    md[kv.Key] = new Dictionary<string, object> { ["m"] = kv.Value.Matches, ["w"] = kv.Value.Wins };
                var root = new Dictionary<string, object>
                {
                    ["matches"] = Matches, ["wins"] = Wins, ["losses"] = Losses, ["draws"] = Draws,
                    ["kills"] = Kills, ["deaths"] = Deaths, ["assists"] = Assists,
                    ["dealt"] = Dealt, ["healed"] = Healed, ["best_streak"] = BestStreak, ["time"] = TimeSec,
                    ["heroes"] = hd, ["modes"] = md
                };
                File.WriteAllText(FilePath, MiniJson.Stringify(root));
            }
            catch { }
        }

        public static int WinRate(int w, int m) => m > 0 ? Mathf.RoundToInt(100f * w / m) : 0;
        public static string Kd(int k, int d) => (k / Mathf.Max(1f, (float)d)).ToString("0.00");
        public static string Duration(int sec) { int m = sec / 60; return m >= 60 ? $"{m / 60} h {m % 60:00} m" : $"{m} m"; }
        static int GetI(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : 0;
    }

    /// <summary>48 built-in avatars: 8 hero portraits (Resources/Tokens/) + 40 Orkhon rune tamga seals (#49).</summary>
    public static class Avatars
    {
        public static readonly string[] Heroes = { "alp", "asena", "mergen", "umay", "tepegoz", "albasti", "sulmus", "erlik" };
        public const int Runes = 40;
        public const int Count = 48;

        static readonly Color[,] Palettes =
        {
            { new Color(0.075f, 0.300f, 0.310f), new Color(0.957f, 0.780f, 0.353f) },
            { new Color(0.420f, 0.110f, 0.090f), new Color(0.960f, 0.900f, 0.780f) },
            { new Color(0.090f, 0.130f, 0.220f), new Color(0.400f, 0.850f, 0.830f) },
            { new Color(0.520f, 0.360f, 0.120f), new Color(0.110f, 0.090f, 0.070f) },
            { new Color(0.150f, 0.250f, 0.130f), new Color(0.930f, 0.840f, 0.560f) },
            { new Color(0.300f, 0.150f, 0.330f), new Color(0.957f, 0.780f, 0.353f) },
            { new Color(0.880f, 0.830f, 0.700f), new Color(0.420f, 0.110f, 0.090f) },
            { new Color(0.100f, 0.100f, 0.110f), new Color(0.900f, 0.400f, 0.200f) },
        };

        static readonly Dictionary<string, Texture2D> TokenTex = new Dictionary<string, Texture2D>();

        public static Texture2D HeroToken(string key)
        {
            if (TokenTex.TryGetValue(key, out var t)) return t;
            t = Resources.Load<Texture2D>("Tokens/" + key);
            TokenTex[key] = t;
            return t;
        }

        public static string RuneText(int id)
        {
            int i = Mathf.Max(0, id - Heroes.Length);
            int codepoint = 0x10C00 + (i * 7) % 73;
            return char.ConvertFromUtf32(codepoint);
        }

        /// <summary>A hero's portrait, or their initials in their colour when they have no portrait yet.
        /// Avatar ids stay the original 8 heroes + 40 runes, so saved avatars keep meaning the same.</summary>
        public static void DrawHero(Rect r, Hero h, Color ringCol)
        {
            int id = System.Array.IndexOf(Heroes, h.Key);
            if (id >= 0) { Draw(r, id, ringCol); return; }
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.5f;
            Ui.Disc(c, rad + 2f, ringCol);
            Ui.Disc(c, rad, new Color(0.10f, 0.14f, 0.15f));
            Ui.Disc(c, rad * 0.86f, Color.Lerp(h.Color, new Color(0.06f, 0.08f, 0.09f), 0.55f));
            Ui.Text(r, h.Name.Substring(0, 2).ToUpperInvariant(), Mathf.RoundToInt(rad * 0.85f), h.Color, TextAnchor.MiddleCenter, true);
        }

        public static void Draw(Rect r, int id, Color ringCol)
        {
            id = Mathf.Clamp(id, 0, Count - 1);
            Vector2 c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.5f;
            Ui.Disc(c, rad + 2f, ringCol);

            if (id < Heroes.Length)
            {
                Ui.Disc(c, rad, new Color(0.10f, 0.14f, 0.15f));
                var tex = HeroToken(Heroes[id]);
                if (tex != null) GUI.DrawTexture(new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f), tex, ScaleMode.ScaleToFit);
                else Ui.Text(r, Heroes[id].Substring(0, 2).ToUpperInvariant(), Mathf.RoundToInt(rad * 0.85f), HeroDb.Find(Heroes[id]).Color, TextAnchor.MiddleCenter, true);
                return;
            }

            int idx = id - Heroes.Length;
            int p = idx % 8;
            Color bg = Palettes[p, 0], fg = Palettes[p, 1];
            Ui.Disc(c, rad, bg * 0.75f);
            Ui.Disc(c, rad * 0.90f, bg);
            int notches = 6 + 2 * (idx / 8);
            for (int n = 0; n < notches; n++)
            {
                float a = Util.Tau * n / notches - Mathf.PI * 0.5f;
                Ui.Disc(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (rad * 0.80f), Mathf.Max(1.2f, rad * 0.06f), new Color(fg.r, fg.g, fg.b, 0.55f));
            }
            Ui.RuneText(r, RuneText(id), Mathf.RoundToInt(rad * 0.95f), fg);
        }
    }
}
