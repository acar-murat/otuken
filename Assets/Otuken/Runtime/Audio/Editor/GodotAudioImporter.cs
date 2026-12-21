using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Copies the Godot game's CC0 sound files (assets/sounds/*.ogg, 27 files, about 2 MB) into
    /// Assets/Otuken/Resources/Audio so <c>AudioService</c> loads them instead of its synthesised beeps.
    /// The 27 files are committed there already; use this to refresh them after the Godot sounds change. Batch mode:
    /// <c>-executeMethod Otuken.EditorTools.GodotAudioImporter.ImportFromEnvironment</c> with OTUKEN_GODOT_AUDIO set.
    /// Their licence notes are in THIRD_PARTY.md (source: the Godot checkout's assets/sounds/README.md).
    /// </summary>
    public static class GodotAudioImporter
    {
        public const string Target = "Assets/Otuken/Resources/Audio";
        const string PrefKey = "Otuken.GodotAudioPath";

        [MenuItem("Otuken/Import Godot Audio", priority = 60)]
        static void Menu()
        {
            string start = EditorPrefs.GetString(PrefKey, DefaultSource());
            string from = EditorUtility.OpenFolderPanel("Godot sounds folder (otuken-godot/assets/sounds)", start, "");
            if (string.IsNullOrEmpty(from)) return;
            EditorPrefs.SetString(PrefKey, from);
            int n = Import(from);
            EditorUtility.DisplayDialog("Import Godot Audio", n + " sound files copied to " + Target + ".", "OK");
        }

        public static void ImportFromEnvironment()
        {
            string from = Environment.GetEnvironmentVariable("OTUKEN_GODOT_AUDIO");
            if (string.IsNullOrEmpty(from)) from = DefaultSource();
            Debug.Log("Import Godot Audio: " + Import(from) + " files from " + from);
        }

        /// <summary>Copies .ogg/.wav files (Godot .import sidecars skipped). Returns the count.</summary>
        public static int Import(string from)
        {
            if (!Directory.Exists(from)) { Debug.LogError("Import Godot Audio: folder not found: " + from); return 0; }
            Directory.CreateDirectory(Target);
            int n = 0;
            foreach (var f in Directory.GetFiles(from))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".ogg" && ext != ".wav") continue;
                File.Copy(f, Path.Combine(Target, Path.GetFileName(f)), true);
                n++;
            }
            AssetDatabase.Refresh();
            ConfigureImports();
            return n;
        }

        /// <summary>Re-applies <see cref="AudioImportSettings"/> to files imported before it existed.</summary>
        static void ConfigureImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Target }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter imp)) continue;
                if (AudioImportSettings.Apply(imp, Path.GetFileNameWithoutExtension(path))) imp.SaveAndReimport();
            }
        }

        static string DefaultSource()
        {
            // sibling checkout: <projects>/otuken-godot/assets/sounds next to <projects>/<this project>
            string project = Path.GetDirectoryName(Application.dataPath);
            string parent = Path.GetDirectoryName(project);
            return parent == null ? "" : Path.Combine(parent, "otuken-godot", "assets", "sounds");
        }
    }
}
