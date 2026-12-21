using System;
using System.Collections.Generic;
using System.Globalization;
using Otuken.Core;

namespace Otuken.UI
{
    public enum SettingsTab { Account = 0, Game, Graphics, Sound, Voice, Controls }

    public enum RowKind { Choice, Stepper, Button, Name, Note }

    [Flags]
    public enum RowPlatform { Pc = 1, Phone = 2, All = 3 }

    /// <summary>One row of the settings panel. Two control types only: choice rows and steppers (SPEC 9.1.1).</summary>
    public sealed class SettingsRow
    {
        public SettingsTab Tab;
        public string LabelKey;
        public RowKind Kind;
        public RowPlatform Platform = RowPlatform.All;
        public string[] Options = new string[0];      // loc keys, or literal text when LiteralOptions
        public bool LiteralOptions;
        public int ReadOnlyOption = -1;                // a choice that shows but cannot be picked (quality Custom)
        public Func<GameSettings, int> Get;            // choice index
        public Action<GameSettings, int> Set;          // choice index
        public Action<GameSettings, int> Step;         // stepper: -1 or +1
        public Func<GameSettings, string> Value;       // stepper text
        public string Action;                          // button id

        public bool VisibleOn(bool phone) => (Platform & (phone ? RowPlatform.Phone : RowPlatform.Pc)) != 0;

        public bool Pick(GameSettings s, int option)
        {
            if (Kind != RowKind.Choice || option < 0 || option >= Options.Length || option == ReadOnlyOption) return false;
            Set(s, option);
            return true;
        }
    }

    /// <summary>The settings table of SPEC 9.1 as data. Steps and ranges follow the table; Settings clamps again.</summary>
    public static class SettingsRows
    {
        public static readonly string[] TabKeys = { "tab_account", "tab_game", "tab_video", "tab_audio", "tab_voice", "tab_controls" };
        public static readonly int[] FpsCaps = { 30, 60, 90, 120, 0 };
        public static readonly string[] Resolutions = { "1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3200x1800", "3840x2160" };

        static List<SettingsRow> _all;

        public static IReadOnlyList<SettingsRow> All => _all ?? (_all = Build());

        public static void For(SettingsTab tab, bool phone, List<SettingsRow> into)
        {
            into.Clear();
            foreach (var r in All) if (r.Tab == tab && r.VisibleOn(phone)) into.Add(r);
        }

        public static float StepValue(float v, int dir, float step, float min, float max)
        {
            float n = MathF.Round((v + dir * step) / step) * step;
            return n < min ? min : (n > max ? max : (float)Math.Round(n, 4));
        }

        static string Pct(float v) => UiText.Percent(v);
        static string Times(float v) => v.ToString("0.0#", CultureInfo.InvariantCulture) + "×";
        static int B(bool b) => b ? 1 : 0;

        static SettingsRow OnOff(SettingsTab tab, string label, Func<GameSettings, bool> get, Action<GameSettings, bool> set, RowPlatform p = RowPlatform.All) =>
            new SettingsRow { Tab = tab, LabelKey = label, Kind = RowKind.Choice, Platform = p, Options = new[] { "off", "on" },
                              Get = s => B(get(s)), Set = (s, i) => set(s, i == 1) };

        static SettingsRow Choice(SettingsTab tab, string label, string[] options, Func<GameSettings, int> get, Action<GameSettings, int> set, RowPlatform p = RowPlatform.All) =>
            new SettingsRow { Tab = tab, LabelKey = label, Kind = RowKind.Choice, Platform = p, Options = options, Get = get, Set = set };

        static SettingsRow Stepper(SettingsTab tab, string label, Func<GameSettings, string> value, Action<GameSettings, int> step, RowPlatform p = RowPlatform.All) =>
            new SettingsRow { Tab = tab, LabelKey = label, Kind = RowKind.Stepper, Platform = p, Value = value, Step = step };

        static SettingsRow Button(SettingsTab tab, string label, string action, RowPlatform p = RowPlatform.All) =>
            new SettingsRow { Tab = tab, LabelKey = label, Kind = RowKind.Button, Platform = p, Action = action };

        static List<SettingsRow> Build()
        {
            const SettingsTab A = SettingsTab.Account, G = SettingsTab.Game, V = SettingsTab.Graphics, S = SettingsTab.Sound,
                              VC = SettingsTab.Voice, C = SettingsTab.Controls;
            return new List<SettingsRow>
            {
                new SettingsRow { Tab = A, LabelKey = "set_name", Kind = RowKind.Name },
                Stepper(A, "set_avatar", s => (s.Avatar + 1).ToString(CultureInfo.InvariantCulture),
                        (s, d) => s.Avatar = ((s.Avatar + d) % 52 + 52) % 52),
                Button(A, "acc_out", AccountRow.SignOutAction),
                Button(A, "acc_delete", AccountRow.DeleteAction),

                Choice(G, "set_view", new[] { "view_tps", "view_fps" }, s => s.ThirdPerson ? 0 : 1, (s, i) => s.ThirdPerson = i == 0),
                OnOff(G, "set_dmg", s => s.DamageNumbers, (s, v) => s.DamageNumbers = v),
                Choice(G, "set_fps", new[] { "off", "fps", "perf_full" }, s => s.Perf, (s, i) => s.Perf = i),
                new SettingsRow { Tab = G, LabelKey = "set_lang", Kind = RowKind.Choice, Options = new[] { "Türkçe", "English" }, LiteralOptions = true,
                                  Get = s => s.Language == "en" ? 1 : 0, Set = (s, i) => s.Language = i == 1 ? "en" : "tr" },
                Button(G, "tut_again", "tutorial:again"),
                Button(G, "set_logs", "logs:open", RowPlatform.Pc),

                new SettingsRow { Tab = V, LabelKey = "set_preset", Kind = RowKind.Choice, Options = new[] { "q_low", "q_med", "q_high", "q_custom" },
                                  ReadOnlyOption = 3, Get = s => s.Quality < 0 ? 2 : s.Quality, Set = (s, i) => s.Quality = i },
                Stepper(V, "set_scale", s => Pct(s.RenderScale), (s, d) => s.RenderScale = StepValue(s.RenderScale, d, 0.05f, 0.5f, 1f)),
                new SettingsRow { Tab = V, LabelKey = "set_cap", Kind = RowKind.Choice, Options = new[] { "30", "60", "90", "120", "cap_none" },
                                  Get = s => Math.Max(0, Array.IndexOf(FpsCaps, s.FpsCap)), Set = (s, i) => s.FpsCap = FpsCaps[i] },
                Choice(V, "set_shadows", new[] { "off", "sh_low", "sh_high" }, s => s.Shadows, (s, i) => s.Shadows = i),
                Choice(V, "set_grass", new[] { "off", "grass_some", "grass_full" }, s => s.Grass, (s, i) => s.Grass = i),
                Choice(V, "set_window", new[] { "win_window", "win_borderless", "win_full" }, s => s.WindowMode, (s, i) => s.WindowMode = i, RowPlatform.Pc),
                Stepper(V, "set_res", s => string.IsNullOrEmpty(s.Resolution) ? "—" : s.Resolution, (s, d) =>
                {
                    int i = Array.IndexOf(Resolutions, s.Resolution);
                    i = i < 0 ? (d > 0 ? 0 : Resolutions.Length - 1) : Math.Clamp(i + d, 0, Resolutions.Length - 1);
                    s.Resolution = Resolutions[i];
                    s.WindowMode = 0;   // picking a size makes the game windowed
                }, RowPlatform.Pc),
                OnOff(V, "set_vsync", s => s.VSync, (s, v) => s.VSync = v, RowPlatform.Pc),
                new SettingsRow { Tab = V, LabelKey = "perf_note", Kind = RowKind.Note, Platform = RowPlatform.Phone },

                Stepper(S, "set_volume", s => Pct(s.Volume), (s, d) => s.Volume = StepValue(s.Volume, d, 0.1f, 0f, 1f)),
                Stepper(S, "set_music", s => Pct(s.MusicVolume), (s, d) => s.MusicVolume = StepValue(s.MusicVolume, d, 0.1f, 0f, 1f)),
                Stepper(S, "set_sfx", s => Pct(s.SfxVolume), (s, d) => s.SfxVolume = StepValue(s.SfxVolume, d, 0.1f, 0f, 1f)),
                Stepper(S, "set_lines", s => Pct(s.LinesVolume), (s, d) => s.LinesVolume = StepValue(s.LinesVolume, d, 0.1f, 0f, 1f)),
                Stepper(S, "set_amb", s => Pct(s.AmbienceVolume), (s, d) => s.AmbienceVolume = StepValue(s.AmbienceVolume, d, 0.1f, 0f, 1f)),
                OnOff(S, "set_bgmute", s => s.BackgroundMute, (s, v) => s.BackgroundMute = v),
                OnOff(S, "set_subs", s => s.Subtitles, (s, v) => s.Subtitles = v),

                Choice(VC, "set_voice", new[] { "off", "voice_ptt", "voice_open" }, s => s.VoiceMode, (s, i) => s.VoiceMode = i),
                Stepper(VC, "set_voice_vol", s => Pct(s.VoiceVolume), (s, d) => s.VoiceVolume = StepValue(s.VoiceVolume, d, 0.1f, 0f, 1.5f)),
                Choice(VC, "set_noise", new[] { "off", "noise_normal", "noise_strong" }, s => s.NoiseSuppression, (s, i) => s.NoiseSuppression = i),
                Stepper(VC, "set_mic", s => Pct(s.MicSensitivity), (s, d) => s.MicSensitivity = StepValue(s.MicSensitivity, d, 0.25f, 0.5f, 2.5f)),

                Stepper(C, "set_sens", s => Times(s.Sensitivity), (s, d) => s.Sensitivity = StepValue(s.Sensitivity, d, 0.1f, 0.4f, 2f)),
                OnOff(C, "set_invert", s => s.InvertY, (s, v) => s.InvertY = v),
                Stepper(C, "set_hud", s => Pct(s.HudScale), (s, d) => s.HudScale = StepValue(s.HudScale, d, 0.05f, 0.7f, 1.4f)),
                Button(C, "keys_edit", "keys:edit", RowPlatform.Pc),
                Stepper(C, "set_bop", s => Pct(s.ButtonOpacity), (s, d) => s.ButtonOpacity = StepValue(s.ButtonOpacity, d, 0.1f, 0.3f, 1f), RowPlatform.Phone),
                OnOff(C, "set_gyro", s => s.Gyro, (s, v) => s.Gyro = v, RowPlatform.Phone),
                Stepper(C, "set_gsens", s => Times(s.GyroSensitivity), (s, d) => s.GyroSensitivity = StepValue(s.GyroSensitivity, d, 0.25f, 0.25f, 3f), RowPlatform.Phone),
                OnOff(C, "set_vib", s => s.Vibration, (s, v) => s.Vibration = v, RowPlatform.Phone),
                Button(C, "lay_edit", "layout:edit", RowPlatform.Phone),
            };
        }
    }
}
