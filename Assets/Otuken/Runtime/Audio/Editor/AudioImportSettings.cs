using System.IO;
using UnityEditor;
using UnityEngine;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Import settings for the sound files under Resources/Audio, applied on every import. The repository keeps no
    /// .meta files, so a fresh checkout (CI) gets these settings without anyone running a menu: loops (music, wind)
    /// stream from disk; short effects decompress on load (zero-latency hits) and are mono.
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        public const string Folder = "Assets/Otuken/Resources/Audio/";

        public static bool IsLoop(string name) => name == "menu_music" || name == "wind";

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder)) return;
            if (!(assetImporter is AudioImporter imp)) return;
            Apply(imp, Path.GetFileNameWithoutExtension(assetPath));
        }

        /// <summary>Sets the settings; true when something changed (so a caller knows to reimport).</summary>
        public static bool Apply(AudioImporter imp, string name)
        {
            bool loop = IsLoop(name);
            var s = imp.defaultSampleSettings;
            var load = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            bool changed = s.loadType != load || s.compressionFormat != AudioCompressionFormat.Vorbis
                           || !Mathf.Approximately(s.quality, 0.7f) || imp.forceToMono != !loop;
            if (!changed) return false;
            s.loadType = load;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            imp.defaultSampleSettings = s;
            imp.forceToMono = !loop;
            return true;
        }
    }
}
