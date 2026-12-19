using System;
using System.Collections.Generic;

namespace Otuken.Net
{
    public enum VoiceRoute : byte { None = 0, Flat = 1, Spatial = 2 }

    /// <summary>
    /// SPEC 12.2: in the lobby everyone hears everyone (flat); in a match a listener hears a talker of the same
    /// group (flat, "beside you") or any talker within 30 m of their hero, enemies included (positional).
    /// The relay range equals the audible range (SPEC 12.3), so the host never sends what could not be heard.
    /// </summary>
    public static class VoiceRouting
    {
        public static VoiceRoute Route(bool inMatch, bool sameGroup, float talkerX, float talkerZ, float listenerX, float listenerZ,
            float range = NetConst.VoiceRange)
        {
            if (!inMatch || sameGroup) return VoiceRoute.Flat;
            float dx = talkerX - listenerX, dz = talkerZ - listenerZ;
            return dx * dx + dz * dz <= range * range ? VoiceRoute.Spatial : VoiceRoute.None;
        }

        /// <summary>Inverse-distance gain with reference 6 m and silence past 30 m (SPEC 12.3).</summary>
        public static float Gain(float distance, float reference = 6f, float max = NetConst.VoiceRange)
        {
            if (distance > max) return 0f;
            if (distance <= reference) return 1f;
            return reference / distance;
        }
    }

    /// <summary>
    /// Noise gate (SPEC 12.6): the floor follows quieter levels at dt x 4 and louder ones at dt x 0.05, clamped
    /// 0.002-0.2; threshold max(0.025 / sensitivity, floor x 2 (Normal) or x 3.2 (Strong)); open gain 1, closing
    /// 0.25 / 0 slewed at 12/s; hang 0.35 s. Off mode (0) only tracks the level.
    /// </summary>
    public sealed class VoiceGate
    {
        public float Floor { get; private set; } = 0.01f;
        public float Gain { get; private set; }
        public bool Open { get; private set; }
        public float Level { get; private set; }
        float _hang;

        public int Suppression = 1;     // 0 off, 1 normal, 2 strong
        public float Sensitivity = 1f;  // 0.5..2.5

        public float Threshold => MathF.Max(0.025f / MathF.Max(0.1f, Sensitivity), Floor * (Suppression >= 2 ? 3.2f : 2f));

        /// <summary>Feeds one frame's peak level; returns whether the frame should be sent (open mic).</summary>
        public bool Step(float peak, float dt)
        {
            Level = peak;
            float k = peak < Floor ? MathF.Min(1f, dt * 4f) : MathF.Min(1f, dt * 0.05f);
            Floor = Math.Clamp(Floor + (peak - Floor) * k, 0.002f, 0.2f);
            if (Suppression == 0) { Open = true; Gain = 1f; return true; }
            if (peak >= Threshold) { Open = true; _hang = 0.35f; }
            else if (_hang > 0f) _hang -= dt;
            else Open = false;
            float target = Open ? 1f : (Suppression >= 2 ? 0f : 0.25f);
            float slew = 12f * dt;
            Gain += Math.Clamp(target - Gain, -slew, slew);
            return Open;
        }
    }

    /// <summary>Linear resampler plus mono downmix for the microphone (devices run at 44.1/48 kHz).</summary>
    public sealed class VoiceResampler
    {
        double _pos;
        float _last;

        /// <summary>
        /// Converts interleaved input at <paramref name="inRate"/> to mono <see cref="NetConst.VoiceSampleRate"/>
        /// appended to <paramref name="output"/>.
        /// </summary>
        public void Process(float[] input, int frames, int channels, int inRate, List<float> output)
        {
            if (frames <= 0 || inRate <= 0) return;
            double step = (double)inRate / NetConst.VoiceSampleRate;
            // _pos is in input frames of this buffer; -1 means the last frame of the previous buffer.
            while (_pos < frames - 1)
            {
                int i0 = (int)Math.Floor(_pos);
                float frac = (float)(_pos - i0);
                float s0 = i0 < 0 ? _last : Mono(input, i0, channels);
                float s1 = Mono(input, i0 + 1, channels);
                output.Add(s0 + (s1 - s0) * frac);
                _pos += step;
            }
            _pos -= frames;
            _last = Mono(input, frames - 1, channels);
        }

        static float Mono(float[] x, int frame, int channels)
        {
            if (channels <= 1) return x[frame];
            float s = 0f;
            for (int c = 0; c < channels; c++) s += x[frame * channels + c];
            return s / channels;
        }

        public void Reset() { _pos = 0; _last = 0f; }
    }

    /// <summary>
    /// Small jitter buffer per talker (SPEC 12.5): frames are held by sequence until <see cref="Depth"/> frames
    /// are queued, then played in order; late or duplicate frames are dropped and a missing frame plays silence.
    /// </summary>
    public sealed class VoiceJitterBuffer<T> where T : class
    {
        readonly SortedDictionary<int, T> _frames = new SortedDictionary<int, T>();
        int _next = -1;
        bool _playing;

        public int Depth = 3;               // 60 ms
        public int Count => _frames.Count;

        int _lastPush = -1;
        int _floor = -1;                    // frames below this already played or were given up

        /// <summary>Sequence numbers wrap at 65536; this unwraps them near the play head (or the last frame).</summary>
        int Unwrap(ushort seq)
        {
            int reference = _next >= 0 ? _next : _lastPush;
            if (reference < 0) return seq + 65536;      // headroom so an early wrap never goes negative
            int s = (reference & ~0xFFFF) | seq;
            if (s < reference - 32768) s += 65536;
            else if (s > reference + 32768) s -= 65536;
            return s;
        }

        public void Push(ushort seq, T frame)
        {
            if (_frames.Count > 50) { _frames.Clear(); _playing = false; _next = -1; _lastPush = -1; _floor = -1; }
            int s = Unwrap(seq);
            if (s < (_next >= 0 ? _next : _floor)) return;   // too late
            _frames[s] = frame;
            _lastPush = s;
        }

        /// <summary>The next frame to play, or null for silence (buffering or a lost frame).</summary>
        public T Pop()
        {
            if (!_playing)
            {
                if (_frames.Count < Depth) return null;
                _playing = true;
                foreach (var k in _frames.Keys) { _next = k; break; }
            }
            if (_frames.Count == 0) { _playing = false; _lastPush = _floor = _next; _next = -1; return null; }   // talker stopped: rebuffer
            if (_frames.TryGetValue(_next, out var f)) { _frames.Remove(_next); _next++; return f; }
            _next++;
            return null;
        }
    }

    /// <summary>
    /// Per-talker indicator state (SPEC 12.8): level from packet peak decaying at 2.5/s, "speaking" for 0.4 s after
    /// the last packet.
    /// </summary>
    public sealed class TalkerState
    {
        public float Level;
        public float LastPacket = -10f;
        public bool Muted;

        public void OnPacket(float peak, float now)
        {
            if (peak > Level) Level = peak;
            LastPacket = now;
        }

        public void Tick(float dt) => Level = MathF.Max(0f, Level - 2.5f * dt);
        public bool Speaking(float now) => now - LastPacket < 0.4f;
    }
}
