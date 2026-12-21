using UnityEngine;
using Otuken.Core;

namespace Otuken.App
{
    /// <summary>
    /// Hooks for modules that may not have shipped yet (Audio, Vfx, Loc). Each hook is a partial method: until a
    /// module adds its installer the call compiles to nothing, so App builds against modules that only hold
    /// ModuleInfo, with no reflection. App never touches those modules' types anywhere else; it only looks their
    /// contracts up with <see cref="Services.TryGet{T}"/>.
    ///
    /// To install a module, add one file next to this one, for example <c>App/Installers/AudioInstaller.cs</c>:
    /// <code>
    /// namespace Otuken.App
    /// {
    ///     static partial class OptionalModules
    ///     {
    ///         static partial void InstallAudio(Transform root, ref bool installed)
    ///         {
    ///             Services.Register&lt;IAudioService&gt;(Otuken.Audio.AudioService.Create(root));
    ///             installed = true;
    ///         }
    ///     }
    /// }
    /// </code>
    /// </summary>
    public static partial class OptionalModules
    {
        // Implemented in App/Installers/ModuleInstallers.cs.
        static partial void InstallAudio(Transform root, ref bool installed);
        static partial void InstallVfx(Transform root, ref bool installed);
        static partial void InstallLoc(Transform root, ref bool installed);

        /// <summary>Which optional modules registered themselves.</summary>
        public struct Report
        {
            public bool Audio, Vfx, Loc;
            public override string ToString() => "audio " + On(Audio) + ", vfx " + On(Vfx) + ", loc " + On(Loc);
            static string On(bool b) => b ? "on" : "missing";
        }

        /// <summary>
        /// Loc first: the UI reads text as soon as it wakes. A module counts as present when its contract is in
        /// <see cref="Services"/> afterwards, whoever registered it.
        /// </summary>
        public static Report Install(Transform root)
        {
            bool loc = false, audio = false, vfx = false;
            InstallLoc(root, ref loc);
            InstallAudio(root, ref audio);
            InstallVfx(root, ref vfx);
            return new Report
            {
                Loc = loc || Services.TryGet<ILocalizer>(out _),
                Audio = audio || Services.TryGet<IAudioService>(out _),
                Vfx = vfx || Services.TryGet<IVfxService>(out _),
            };
        }
    }
}
