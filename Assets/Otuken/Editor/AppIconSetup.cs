using System;
using System.IO;
using Otuken.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Player icons from Resources/AppIcon (see <see cref="AppIcons"/>): Default (PC) and every iOS slot from
    /// icon_1024, Android adaptive from fg_432/bg_432 plus legacy and round from icon_1024. Uses only the generic
    /// PlatformIconKind API, so it compiles and runs headless without the Android or iOS module (their kinds are then
    /// simply not offered). Idempotent: ProjectSetup calls it before every CI build.
    /// </summary>
    public static class AppIconSetup
    {
        static string PathOf(string name) => AppIcons.AssetDir + "/" + name + ".png";

        public static void Run()
        {
            foreach (var name in AppIcons.All) EnsureImport(PathOf(name));

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(AppIcons.Icon));
            if (icon == null) { Debug.LogWarning("Ötüken: " + PathOf(AppIcons.Icon) + " missing; app icons not set."); return; }
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(AppIcons.AdaptiveForeground));
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(PathOf(AppIcons.AdaptiveBackground));

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            int android = SetPlatform(NamedBuildTarget.Android, (kind, slot) =>
            {
                if (IsKind(kind, "Adaptive"))
                {
                    if (fg == null || bg == null) return;
                    int fgLayer = Layer(kind, "fore", 1), bgLayer = Layer(kind, "back", 0);
                    slot.SetTexture(bg, bgLayer);
                    slot.SetTexture(fg, fgLayer);
                }
                else slot.SetTexture(icon, 0);   // Legacy and Round
            });
            int ios = SetPlatform(NamedBuildTarget.iOS, (kind, slot) => slot.SetTexture(icon, 0));
            Debug.Log($"Ötüken: app icons set (Android {android} slots, iOS {ios} slots).");
        }

        /// <summary>Fills every slot of every icon kind the target offers. Returns the number of slots set.</summary>
        static int SetPlatform(NamedBuildTarget target, Action<PlatformIconKind, PlatformIcon> fill)
        {
            PlatformIconKind[] kinds;
            try { kinds = PlayerSettings.GetSupportedIconKinds(target); }
            catch (Exception) { return 0; }   // platform module not installed
            if (kinds == null) return 0;
            int n = 0;
            foreach (var kind in kinds)
            {
                var slots = PlayerSettings.GetPlatformIcons(target, kind);
                if (slots == null || slots.Length == 0) continue;
                foreach (var slot in slots) { fill(kind, slot); n++; }
                PlayerSettings.SetPlatformIcons(target, kind, slots);
            }
            return n;
        }

        static bool IsKind(PlatformIconKind kind, string name) =>
            kind.ToString().IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// Layer index by its label (Android adaptive: Background = 0, Foreground = 1). The labels are not public API,
        /// so they are read by reflection; the documented order is the fallback.
        /// </summary>
        static int Layer(PlatformIconKind kind, string label, int fallback)
        {
            string[] labels = null;
            try
            {
                var prop = typeof(PlatformIconKind).GetProperty("customLayerLabels",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                labels = prop?.GetValue(kind) as string[];
            }
            catch (Exception) { }
            if (labels != null)
                for (int i = 0; i < labels.Length; i++)
                    if (labels[i] != null && labels[i].IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            return fallback;
        }

        /// <summary>Re-imports a texture whose import settings differ from <see cref="AppIconImport.Apply"/>.</summary>
        static void EnsureImport(string path)
        {
            if (!File.Exists(path)) return;
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && AppIconImport.Apply(ti)) ti.SaveAndReimport();
        }
    }

    /// <summary>
    /// Import settings for Resources/AppIcon (.meta files are not committed, so they are made here on every import):
    /// player icons readable, uncompressed, no mipmaps; logos clamped with mipmaps for clean scaling in the UI.
    /// </summary>
    public sealed class AppIconImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (assetImporter is TextureImporter ti) Apply(ti);
        }

        /// <summary>Applies the settings when the importer is in the AppIcon folder. Returns true when something changed.</summary>
        public static bool Apply(TextureImporter ti)
        {
            string path = ti.assetPath.Replace('\\', '/');
            if (!path.StartsWith(AppIcons.AssetDir + "/", StringComparison.OrdinalIgnoreCase)) return false;
            bool icon = AppIcons.IsPlayerIcon(Path.GetFileNameWithoutExtension(path));
            bool changed = false;
            void Set<T>(T now, T want, Action<T> assign) { if (!Equals(now, want)) { assign(want); changed = true; } }

            Set(ti.textureType, TextureImporterType.Default, v => ti.textureType = v);
            Set(ti.npotScale, TextureImporterNPOTScale.None, v => ti.npotScale = v);
            Set(ti.wrapMode, TextureWrapMode.Clamp, v => ti.wrapMode = v);
            Set(ti.alphaIsTransparency, true, v => ti.alphaIsTransparency = v);
            Set(ti.sRGBTexture, true, v => ti.sRGBTexture = v);
            Set(ti.isReadable, icon, v => ti.isReadable = v);
            Set(ti.mipmapEnabled, !icon, v => ti.mipmapEnabled = v);
            Set(ti.textureCompression, icon ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ,
                v => ti.textureCompression = v);
            Set(ti.maxTextureSize, 2048, v => ti.maxTextureSize = v);
            return changed;
        }
    }
}
