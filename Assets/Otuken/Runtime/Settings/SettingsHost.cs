using UnityEngine;
using Otuken.Core;

namespace Otuken.Settings
{
    /// <summary>
    /// Scene side of Settings: creates the service, registers it as <see cref="ISettingsService"/>, applies it once
    /// and forwards focus changes (mute in background). App adds this component at boot.
    /// </summary>
    public sealed class SettingsHost : MonoBehaviour
    {
        public SettingsService Service { get; private set; }

        void Awake()
        {
            Service = SettingsService.CreateDefault();
            Services.Register<ISettingsService>(Service);
            Service.Apply();
        }

        void OnApplicationFocus(bool focus) => Service?.OnFocusChanged(focus);

        void OnDestroy()
        {
            if (Service != null) Services.Unregister<ISettingsService>(Service);
        }
    }
}
