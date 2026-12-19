using UnityEngine;
using UnityEngine.InputSystem;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Confirmed-hit vibration for the local attacker: kill 45 ms at 0.8, headshot 18 ms at 0.4, body hits none,
    /// throttled to one per 80 ms (SPEC 14.5, FeelDefaults). Phones vibrate when the setting is on; a gamepad rumbles.
    /// Cosmetic only.
    /// </summary>
    public sealed class Haptics
    {
        readonly HapticsGate _gate = new HapticsGate();
        float _rumbleUntil = -1f;

        public void Configure(FeelConstants feel)
        {
            if (feel == null) return;
            _gate.Throttle = feel.HapticThrottle;
            _gate.Kill = feel.HapticKill;
            _gate.Head = feel.HapticHead;
        }

        /// <summary>Handle a confirmed hit. <paramref name="localIndex"/> is the local unit's index.</summary>
        public void OnHit(HitEvent e, int localIndex, bool vibrationSetting)
        {
            if (e.SourceIndex < 0 || e.SourceIndex != localIndex) return;
            float now = Time.unscaledTime;
            float seconds = _gate.Request(e.Kind, now, out float strength);
            if (seconds <= 0f) return;
            var pad = Gamepad.current;
            if (pad != null)
            {
                pad.SetMotorSpeeds(strength * 0.6f, strength);
                _rumbleUntil = now + seconds;
            }
            if (vibrationSetting && Application.isMobilePlatform) Vibrate(seconds, strength);
        }

        /// <summary>The 40 ms buzz when the vibration setting is switched on (14.5.1).</summary>
        public void SettingSwitchedOn() => Vibrate(0.04f, 0.6f);

        public void Tick()
        {
            if (_rumbleUntil > 0f && Time.unscaledTime >= _rumbleUntil)
            {
                _rumbleUntil = -1f;
                Gamepad.current?.ResetHaptics();
            }
        }

        static void Vibrate(float seconds, float strength)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    if (vibrator == null) return;
                    long ms = (long)(seconds * 1000f);
                    int amp = Mathf.Clamp((int)(strength * 255f), 1, 255);
                    using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                    using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amp))
                        vibrator.Call("vibrate", effect);
                }
            }
            catch (System.Exception) { }
#elif UNITY_IOS && !UNITY_EDITOR
            // iOS offers no short public buzz without a native plugin; only kills use the system vibration.
            if (seconds >= 0.04f) Handheld.Vibrate();
#endif
        }
    }
}
