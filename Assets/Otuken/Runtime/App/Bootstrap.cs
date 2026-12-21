using UnityEngine;
using Otuken.Core;

namespace Otuken.App
{
    /// <summary>
    /// Start-up without scene content: after the first scene loads, creates the app root unless one exists already
    /// (the Boot scene made by ProjectSetup carries one; pressing Play in any other scene works the same way).
    /// OTUKEN_NO_BOOT=1 (or -otuken_no_boot) leaves the scene alone for other test scenes.
    /// </summary>
    public static class Bootstrap
    {
        public const string RootName = "Otuken";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()
        {
            // With domain reload off in the editor, statics survive between play sessions: start clean.
            Services.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (LaunchOptions.FromEnvironment().NoBoot) return;
            Ensure();
        }

        /// <summary>The app root, created on first use.</summary>
        public static AppRoot Ensure()
        {
            if (Services.TryGet<AppRoot>(out var existing) && existing != null) return existing;
            var go = new GameObject(RootName);
            return go.AddComponent<AppRoot>();
        }
    }
}
