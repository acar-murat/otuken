using UnityEngine;
using Otuken.Audio;
using Otuken.Core;
using Otuken.Loc;
using Otuken.Vfx;

namespace Otuken.App
{
    /// <summary>
    /// The Audio, Vfx and Loc installers (see <see cref="OptionalModules"/>). They run after Settings and the match
    /// event hub are registered, so each service binds to them at once.
    /// </summary>
    public static partial class OptionalModules
    {
        static partial void InstallLoc(Transform root, ref bool installed)
        {
            var loc = Localizer.FromResources();
            if (Services.TryGet<ISettingsService>(out var settings)) loc.AttachSettings(settings);
            Services.Register<ILocalizer>(loc);
            installed = true;
        }

        static partial void InstallAudio(Transform root, ref bool installed)
        {
            var audio = AudioService.Create(root);
            if (Services.TryGet<IMatchEvents>(out var events)) audio.Bind(events);
            if (Services.TryGet<ISettingsService>(out var settings)) audio.AttachSettings(settings);
            Services.Register<IAudioService>(audio);
            installed = true;
        }

        static partial void InstallVfx(Transform root, ref bool installed)
        {
            var vfx = VfxService.Create(root);
            if (Services.TryGet<IMatchEvents>(out var events)) vfx.Bind(events);
            Services.Register<IVfxService>(vfx);
            installed = true;
        }
    }
}
