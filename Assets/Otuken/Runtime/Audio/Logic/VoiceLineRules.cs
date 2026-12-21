using System;
using System.Collections.Generic;

namespace Otuken.Audio
{
    /// <summary>The seven line events of SPEC 14.4.1.</summary>
    public static class LineEvents
    {
        public const string Skill = "skill", Skill2 = "skill2", Ult = "ult", UltEnemy = "ult_enemy", Kill = "kill", Death = "death", Spawn = "spawn";

        public static float Chance(string ev)
        {
            switch (ev)
            {
                case Skill: case Skill2: return 0.55f;
                case Ult: case UltEnemy: return 1f;
                case Kill: return 0.6f;
                case Death: return 0.8f;
                case Spawn: return 0.35f;
                default: return 0f;
            }
        }

        /// <summary>Loc key of the caption: <c>voice.&lt;hero&gt;.&lt;event&gt;</c>.</summary>
        public static string LocKey(string hero, string ev) => "voice." + hero + "." + ev;

        /// <summary>Recorded takes per event that the game looks for (1..MaxTakes).</summary>
        public const int MaxTakes = 4;

        /// <summary>Clip id of a take, as in tools/voice/lines.csv: <c>&lt;hero&gt;_&lt;event&gt;_&lt;take&gt;</c>.</summary>
        public static string ClipId(string hero, string ev, int take) => hero + "_" + ev + "_" + take;

        /// <summary>Resources path of a take: <c>Audio/Voice/&lt;lang&gt;/[vintage/]&lt;id&gt;</c>.</summary>
        public static string ClipPath(string lang, string hero, string ev, int take, bool vintage) =>
            "Audio/Voice/" + lang + "/" + (vintage ? "vintage/" : "") + ClipId(hero, ev, take);

        /// <summary>Caption of a take: take 1 is <see cref="LocKey"/>, later takes add <c>.&lt;take&gt;</c>.</summary>
        public static string TakeLocKey(string locKey, int take) => take > 1 ? locKey + "." + take : locKey;
    }

    /// <summary>Who says what and how it is heard.</summary>
    public struct LineDecision
    {
        public bool Play;
        public string Event;      // the event actually spoken ("ult_enemy" for the other side's ultimate)
        public bool Spatial;      // false = 2D
        public float GainDb;      // +3 dB for ultimates
        public float Pitch;
        public string LocKey;
    }

    /// <summary>
    /// Voice-line rules (SPEC 14.4.1-2), engine-free: chance per event, a 4 s cooldown per speaker (ultimates
    /// excepted), ultimates heard by everyone in 2D at +3 dB (enemies hear <c>ult_enemy</c>), other lines in 3D
    /// from the hero only within 22 m, your own lines in 2D. Randomness comes from a seeded generator.
    /// </summary>
    public sealed class VoiceLineRules
    {
        public const float Range = 22f, Cooldown = 4f, UltGainDb = 3f;

        static readonly Dictionary<string, float> HeroPitch = new Dictionary<string, float>(StringComparer.Ordinal)
        {
            ["alp"] = 0.97f, ["asena"] = 1.04f, ["mergen"] = 1f, ["umay"] = 1.05f, ["tepegoz"] = 0.78f, ["albasti"] = 1.1f,
            ["sulmus"] = 0.92f, ["erlik"] = 0.86f,
            // the four rebuild heroes have no Godot voice; pitches chosen to separate them [DECIDE 14.4.5]
            ["bozkurt"] = 0.9f, ["ulgen"] = 0.95f, ["sahmaran"] = 1.08f, ["kam"] = 0.84f,
        };

        readonly Dictionary<int, float> _last = new Dictionary<int, float>();
        readonly Random _rng;

        public VoiceLineRules(int seed = 2207) { _rng = new Random(seed); }

        public static float PitchOf(string hero) => hero != null && HeroPitch.TryGetValue(hero, out var p) ? p : 1f;

        /// <summary>Erlik's lines go through the echo (LinesEcho bus in Godot).</summary>
        public static bool Echo(string hero) => hero == "erlik";

        public void Reset() => _last.Clear();

        /// <param name="speaker">stable unit index (cooldown key)</param>
        /// <param name="distance">metres from the listener to the speaker</param>
        /// <param name="roll">0..1; pass a negative value to draw from the seeded generator</param>
        public LineDecision Decide(string hero, string ev, int speaker, bool own, bool sameTeam, float distance, float now, float roll = -1f)
        {
            var d = new LineDecision { Event = ev, Pitch = PitchOf(hero) };
            if (string.IsNullOrEmpty(hero) || string.IsNullOrEmpty(ev)) return d;
            bool ult = ev == LineEvents.Ult;
            if (!ult && _last.TryGetValue(speaker, out var t) && now - t < Cooldown) return d;
            if (roll < 0f) roll = (float)_rng.NextDouble();
            if (roll >= LineEvents.Chance(ev)) return d;
            if (ult)
            {
                d.Event = own || sameTeam ? LineEvents.Ult : LineEvents.UltEnemy;
                d.Spatial = false;
                d.GainDb = UltGainDb;
            }
            else if (own) d.Spatial = false;
            else
            {
                if (distance > Range) return d;
                d.Spatial = true;
            }
            d.Play = true;
            d.LocKey = LineEvents.LocKey(hero, d.Event);
            _last[speaker] = now;   // an ultimate also starts the cooldown so lines do not pile on it
            return d;
        }
    }
}
