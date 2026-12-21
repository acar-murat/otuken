using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Audio
{
    /// <summary>Mixer-free volume groups (14.1.1). Effective gain = master × group, 0 when either is muted.</summary>
    public sealed class VolumeGroups
    {
        readonly float[] _slider = { 1f, 1f, 1f, 1f, 1f, 1f };

        public void Set(VolumeGroup g, float slider) => _slider[(int)g] = slider < 0f ? 0f : slider;
        public float Slider(VolumeGroup g) => _slider[(int)g];

        public float Gain(VolumeGroup g)
        {
            float m = SoundTable.SliderGain(_slider[(int)VolumeGroup.Master]);
            return g == VolumeGroup.Master ? m : m * SoundTable.SliderGain(_slider[(int)g]);
        }

        /// <summary>
        /// Copies the settings' group sliders. Master stays 1 here: Settings already drives the engine's master
        /// volume (and background mute), so applying it twice would square it.
        /// </summary>
        public void FromSettings(GameSettings s)
        {
            if (s == null) return;
            Set(VolumeGroup.Music, s.MusicVolume);
            Set(VolumeGroup.Sfx, s.SfxVolume);
            Set(VolumeGroup.Lines, s.LinesVolume);
            Set(VolumeGroup.Ambience, s.AmbienceVolume);
            Set(VolumeGroup.Voice, s.VoiceVolume);
        }
    }

    /// <summary>Per-clip minimum spacing (hit tick 50 ms, hurt, heal 1.5 s). Times are caller-supplied seconds.</summary>
    public sealed class ClipThrottle
    {
        readonly Dictionary<string, float> _last = new Dictionary<string, float>(StringComparer.Ordinal);

        public bool TryPass(string clipId, float minInterval, float now)
        {
            if (minInterval <= 0f) return true;
            if (_last.TryGetValue(clipId, out var t) && now - t < minInterval) return false;
            _last[clipId] = now;
            return true;
        }

        public void Clear() => _last.Clear();
    }

    /// <summary>A clip to play as feedback, 2D on this device.</summary>
    public struct FeedbackClip
    {
        public string Clip;
        public float VolumeDb;   // extra gain on top of the clip's own dB
    }

    /// <summary>
    /// Which sounds a host-confirmed <see cref="HitEvent"/> plays on this device (SPEC 4.6 confirmation split,
    /// 14.2): your hits tick (throttled by <see cref="ClipThrottle"/>), headshots layer the headshot sound, your
    /// takedowns play "kill", melee/ranged landings play "hit"/"arrowhit"; hits you take play "hurt".
    /// Over-time pulses are quiet. Never fires from a local guess: only call it from IMatchEvents.Hit.
    /// </summary>
    public static class HitSounds
    {
        public static int Select(in HitEvent e, int localIndex, List<FeedbackClip> into)
        {
            into.Clear();
            if (localIndex < 0 || e.Kind == HitKind.OverTime) return 0;
            if (e.SourceIndex == localIndex && e.TargetIndex != localIndex)
            {
                into.Add(new FeedbackClip { Clip = "tick" });
                if (e.Kind == HitKind.Headshot) into.Add(new FeedbackClip { Clip = "headshot" });
                into.Add(new FeedbackClip { Clip = e.Melee ? "hit" : "arrowhit", VolumeDb = -4f });
                if (e.Killed || e.Kind == HitKind.Kill) into.Add(new FeedbackClip { Clip = "kill" });
            }
            else if (e.TargetIndex == localIndex && e.SourceIndex != localIndex)
            {
                into.Add(new FeedbackClip { Clip = "hurt" });
            }
            return into.Count;
        }

        /// <summary>You got at least 15 HP in one heal (the clip's own 1.5 s throttle spaces them).</summary>
        public static bool HealAudible(in HealReport r, int localIndex) => localIndex >= 0 && r.TargetIndex == localIndex && r.Amount >= 15f;
    }
}
