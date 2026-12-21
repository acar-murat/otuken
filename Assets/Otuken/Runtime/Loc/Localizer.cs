using System;
using Otuken.Core;
using UnityEngine;

namespace Otuken.Loc
{
    /// <summary>
    /// <see cref="ILocalizer"/> over the TR/EN table in <c>Resources/Loc/strings.csv</c> (generated from the Godot
    /// tables by <c>Loc/Tools~/extract_loc.py</c>). Turkish is the default. App registers it; it follows the
    /// language in <see cref="ISettingsService"/> when attached.
    /// </summary>
    public sealed class Localizer : ILocalizer
    {
        public const string ResourcePath = "Loc/strings";

        readonly LocTable _table;
        ISettingsService _settings;
        string _language = LocTable.Turkish;

        public Localizer(LocTable table, string language = LocTable.Turkish)
        {
            _table = table ?? new LocTable();
            _language = LocText.Normalize(language);
        }

        /// <summary>Loads the table from Resources. A missing file gives an empty table (keys pass through).</summary>
        public static Localizer FromResources(string language = LocTable.Turkish)
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) Debug.LogWarning("Otuken.Loc: Resources/" + ResourcePath + " not found; keys will show as text.");
            var table = LocTable.Parse(asset != null ? asset.text : null);
            if (asset != null) Resources.UnloadAsset(asset);
            return new Localizer(table, language);
        }

        public LocTable Table => _table;
        public string Language => _language;
        public event Action LanguageChanged;

        public void SetLanguage(string language)
        {
            language = LocText.Normalize(language);
            if (language == _language) return;
            _language = language;
            LanguageChanged?.Invoke();
        }

        public string T(string key) => _table.Get(key, _language);

        public string T(string key, params object[] args) => LocText.Format(_table.Get(key, _language), args, _language);

        public string Upper(string text) => LocText.Upper(text, _language);

        /// <summary>Takes a 0..1 fraction, like the UI's percentage helper.</summary>
        public string Percent(float value) => LocText.Percent(value, _language);

        /// <summary>Follow the settings' language now and whenever it changes. Pass null to detach.</summary>
        public void AttachSettings(ISettingsService settings)
        {
            if (_settings != null) _settings.Changed -= OnSettings;
            _settings = settings;
            if (_settings == null) return;
            _settings.Changed += OnSettings;
            if (_settings.Current != null) SetLanguage(_settings.Current.Language);
        }

        void OnSettings(GameSettings s)
        {
            if (s != null) SetLanguage(s.Language);
        }
    }
}
