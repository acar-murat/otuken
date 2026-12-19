using System;
using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Settings
{
    /// <summary>
    /// The one <see cref="ISettingsService"/>: loads settings.json from persistentDataPath (clamped), saves on every
    /// change, and pushes the engine-level values (URP render scale and shadows, frame rate, VSync, window mode,
    /// master volume). Everything module-specific (bus volumes, grass, camera, voice, language, bindings) is read by
    /// the owning module from <see cref="Current"/> and the <see cref="Changed"/> event; Settings references no module.
    /// </summary>
    public sealed class SettingsService : ISettingsService
    {
        readonly string _path;
        readonly ISettingsEngine _engine;
        GameSettings _current;
        bool _backgroundMuted;

        public GameSettings Current => _current;
        public bool IsMobile { get; }
        /// <summary>True when this launch had no saved name: the flow opens Settings → Game (8.2.2).</summary>
        public bool FirstLaunch { get; }
        public string FilePath => _path;
        public event Action<GameSettings> Changed;

        /// <param name="folder">Where settings.json lives (Application.persistentDataPath in the game).</param>
        /// <param name="mobile">Phone defaults (Medium, 30 FPS) and phone-only rows.</param>
        /// <param name="engine">Where engine-level values go; null in tests (no engine calls at all).</param>
        public SettingsService(string folder, bool mobile, ISettingsEngine engine, int seed = 0)
        {
            IsMobile = mobile;
            _engine = engine;
            _path = Path.Combine(folder ?? "", SettingsFile.FileName);
            _current = Load(_path);
            var rng = seed != 0 ? new System.Random(seed) : new System.Random();
            FirstLaunch = SettingsRules.FillFirstLaunch(_current, rng);
            SettingsRules.Normalize(_current, mobile);
            if (FirstLaunch) Save();
        }

        /// <summary>The game's instance: persistentDataPath, mobile from the platform or the OTUKEN_TOUCH=1 switch.</summary>
        public static SettingsService CreateDefault()
        {
            bool mobile = Application.isMobilePlatform || Environment.GetEnvironmentVariable("OTUKEN_TOUCH") == "1";
            return new SettingsService(Application.persistentDataPath, mobile, new UnitySettingsEngine());
        }

        public void Change(Action<GameSettings> edit)
        {
            if (edit == null) return;
            var before = _current.Clone();
            var next = _current.Clone();
            edit(next);
            SettingsRules.SettleQuality(before, next);
            SettingsRules.Normalize(next, IsMobile);
            _current = next;
            Save();
            Apply();
            Changed?.Invoke(_current);
        }

        /// <summary>Back to defaults, keeping identity (name, id, avatar) and the tutorial flag.</summary>
        public void ResetToDefaults()
        {
            var s = _current;
            var d = new GameSettings
            {
                PlayerName = s.PlayerName, PlayerId = s.PlayerId, Avatar = s.Avatar, TutorialDone = s.TutorialDone,
                Language = s.Language, Hero = s.Hero, Map = s.Map, Difficulty = s.Difficulty,
            };
            SettingsRules.Normalize(d, IsMobile);
            _current = d;
            Save();
            Apply();
            Changed?.Invoke(_current);
        }

        /// <summary>Push the engine-level values through the engine seam (none in tests).</summary>
        public void Apply() => _engine?.Apply(_current, IsMobile, _backgroundMuted);

        /// <summary>Called by <see cref="SettingsHost"/> when the app gains or loses focus (mute in background).</summary>
        public void OnFocusChanged(bool focused)
        {
            _backgroundMuted = !focused && _current.BackgroundMute;
            _engine?.SetMasterVolume(_backgroundMuted ? 0f : _current.Volume);
        }

        static GameSettings Load(string path)
        {
            try
            {
                if (File.Exists(path)) return SettingsFile.FromJson(File.ReadAllText(path));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new GameSettings();
        }

        void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                // Write then swap so a crash mid-write never leaves a half file.
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, SettingsFile.ToJson(_current));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
            }
            catch (IOException e) { if (_engine != null) Debug.LogWarning("Settings not saved: " + e.Message); }
            catch (UnauthorizedAccessException e) { if (_engine != null) Debug.LogWarning("Settings not saved: " + e.Message); }
        }
    }
}
