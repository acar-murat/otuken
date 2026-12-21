using System;
using System.Collections.Generic;

namespace Otuken.Audio
{
    public enum Wave { Sine, Square, Saw, Triangle }

    /// <summary>Volume groups without an AudioMixer: each source's volume is clip gain × group × master.</summary>
    public enum VolumeGroup { Master, Music, Sfx, Lines, Voice, Ambience }

    /// <summary>One effect clip of SPEC 14.2: loudness, pitch jitter, file and synthesised fallback.</summary>
    public readonly struct ClipSpec
    {
        public readonly string Id;
        public readonly float Db;
        public readonly float PitchJitter;   // ± fraction
        public readonly string File;         // Resources/Audio/<File> (no extension); null = synth only
        public readonly float F0, F1, Length;
        public readonly Wave Wave;
        public readonly VolumeGroup Group;
        public readonly float MinInterval;   // throttle between two plays of this clip (0 = none)

        public ClipSpec(string id, float db, float pitch, string file, float f0, float f1, float length, Wave wave,
            VolumeGroup group = VolumeGroup.Sfx, float minInterval = 0f)
        {
            Id = id; Db = db; PitchJitter = pitch; File = file; F0 = f0; F1 = f1; Length = length; Wave = wave;
            Group = group; MinInterval = minInterval;
        }

        public bool HasSynth => Length > 0f && F0 > 0f;
        public float Gain => SoundTable.DbToLinear(Db);
    }

    /// <summary>
    /// Every effect clip (SPEC 14.2) plus the Core <c>SoundIds</c> → clip mapping. Clips without a synth recipe
    /// borrow the nearest one (marked "borrow") so a missing file is never silent.
    /// </summary>
    public static class SoundTable
    {
        public const int SynthRate = 22050;

        static readonly Dictionary<string, ClipSpec> Clips = new Dictionary<string, ClipSpec>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> CueToClip = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Core SoundIds → clip ids. "fire" is a weapon shot in Core (orb), not the ember clip of 14.2.
            ["fire"] = "orb", ["strike"] = "strike", ["boom"] = "boom", ["shield"] = "shield", ["hit"] = "hit",
            ["headshot"] = "headshot", ["hurt"] = "hurt", ["kill"] = "kill", ["death"] = "death", ["gong"] = "cap",
            ["click"] = "tap", ["ult"] = "ult", ["heal"] = "heal",
        };

        static void Add(ClipSpec c) => Clips[c.Id] = c;

        static SoundTable()
        {
            Add(new ClipSpec("swing", -4, 0.08f, "swing", 180, 90, 0.08f, Wave.Saw));
            Add(new ClipSpec("hit", -5, 0.07f, "hit", 140, 60, 0.1f, Wave.Square));
            Add(new ClipSpec("arrowhit", -5, 0.07f, "arrowhit", 140, 60, 0.1f, Wave.Square));        // borrow hit
            Add(new ClipSpec("bow", -3, 0.06f, "bow", 520, 240, 0.07f, Wave.Triangle));
            Add(new ClipSpec("orb", -6, 0.05f, "orb", 700, 900, 0.08f, Wave.Sine));
            Add(new ClipSpec("strike", -6, 0.05f, "strike", 600, 300, 0.1f, Wave.Triangle));          // borrow
            Add(new ClipSpec("skill", -5, 0.04f, "skill", 300, 600, 0.2f, Wave.Triangle));
            Add(new ClipSpec("ult", -2, 0f, "ult", 110, 440, 0.6f, Wave.Saw));
            Add(new ClipSpec("kill", -7, 0f, "kill", 660, 990, 0.18f, Wave.Triangle));
            Add(new ClipSpec("hurt", -4, 0.08f, "hurt", 90, 50, 0.15f, Wave.Saw, VolumeGroup.Sfx, 0.12f));
            Add(new ClipSpec("boom", -1, 0.06f, "boom", 70, 30, 0.45f, Wave.Saw));
            Add(new ClipSpec("howl", -6, 0.05f, "howl", 380, 520, 0.7f, Wave.Sine));                  // borrow
            Add(new ClipSpec("fire", -6, 0.05f, "fire", 120, 80, 0.3f, Wave.Saw));                    // borrow
            Add(new ClipSpec("sparkle", -6, 0f, "sparkle", 1200, 1800, 0.3f, Wave.Sine));             // borrow
            Add(new ClipSpec("tick", -9, 0f, null, 2300, 1900, 0.035f, Wave.Sine, VolumeGroup.Sfx, 0.05f));
            Add(new ClipSpec("headshot", -3, 0f, null, 1760, 1660, 0.16f, Wave.Sine));
            Add(new ClipSpec("tap", -8, 0.03f, "ui_click", 900, 700, 0.04f, Wave.Sine));
            Add(new ClipSpec("win", -4, 0f, "win", 330, 660, 0.9f, Wave.Triangle));
            Add(new ClipSpec("lose", -5, 0f, "lose", 330, 110, 0.9f, Wave.Triangle));
            Add(new ClipSpec("cap", -6, 0f, "gong", 440, 880, 0.4f, Wave.Sine));
            Add(new ClipSpec("horn", -5, 0f, "horn", 220, 330, 0.8f, Wave.Saw));                      // borrow
            Add(new ClipSpec("death", -4, 0.05f, "death", 200, 60, 0.5f, Wave.Saw));                  // borrow
            Add(new ClipSpec("respawn", -7, 0f, "respawn", 440, 880, 0.3f, Wave.Sine));               // borrow
            Add(new ClipSpec("shield", -5, 0.05f, "shield", 300, 200, 0.2f, Wave.Square));            // borrow
            Add(new ClipSpec("dash", -5, 0.06f, "dash", 400, 150, 0.15f, Wave.Saw));                  // borrow
            Add(new ClipSpec("heal", -9, 0.03f, "heal", 600, 900, 0.25f, Wave.Sine, VolumeGroup.Sfx, 1.5f)); // borrow
            Add(new ClipSpec("jump", -9, 0.08f, "jump", 250, 400, 0.08f, Wave.Triangle));             // borrow
            Add(new ClipSpec("swallow", 0, 0f, null, 240, 55, 0.38f, Wave.Sine));
            Add(new ClipSpec("spit", 0, 0f, null, 80, 320, 0.22f, Wave.Saw));
            // music and ambience loops (14.1.2): files only; the synth would be noise, so silence when missing
            Add(new ClipSpec("menu_music", -8, 0f, "menu_music", 0, 0, 0f, Wave.Sine, VolumeGroup.Music));
            Add(new ClipSpec("wind", -14, 0f, "wind", 0, 0, 0f, Wave.Sine, VolumeGroup.Ambience));
        }

        public static IEnumerable<ClipSpec> All => Clips.Values;

        public static bool TryGet(string clipId, out ClipSpec spec) => Clips.TryGetValue(clipId ?? "", out spec);

        /// <summary>A request id (Core <c>SoundIds</c> or a 14.2 clip id) → the clip to play; null when unknown.</summary>
        public static string Resolve(string requestId)
        {
            if (string.IsNullOrEmpty(requestId)) return null;
            if (CueToClip.TryGetValue(requestId, out var clip)) return clip;
            return Clips.ContainsKey(requestId) ? requestId : null;
        }

        public static float DbToLinear(float db) => MathF.Pow(10f, db / 20f);

        /// <summary>Linear slider → gain; at or below 0.001 the group is muted (14.1.1).</summary>
        public static float SliderGain(float slider) => slider <= 0.001f ? 0f : MathF.Min(slider, 2f);
    }
}
