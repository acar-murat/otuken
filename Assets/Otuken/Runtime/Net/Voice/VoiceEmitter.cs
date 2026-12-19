using System.Collections.Generic;
using UnityEngine;

namespace Otuken.Net
{
    /// <summary>
    /// Plays one talker (SPEC 12.3): a streaming 16 kHz AudioClip fed from a jitter buffer, positioned at the
    /// talker's hero + 1.6 m by <see cref="VoiceChat"/>. Inverse-distance falloff, reference 6 m, silent past 30 m
    /// (the same range the host routes with). Flat frames (lobby, same group) play 2D.
    /// </summary>
    public sealed class VoiceEmitter : MonoBehaviour
    {
        const int Rate = NetConst.VoiceSampleRate;
        const int MaxQueued = Rate / 5;                 // 200 ms: drop older audio rather than drift behind
        const float FrameSeconds = NetConst.VoiceFrameSamples / (float)Rate;

        readonly VoiceJitterBuffer<float[]> _jitter = new VoiceJitterBuffer<float[]>();
        readonly Dictionary<byte, IVoiceCodec> _codecs = new Dictionary<byte, IVoiceCodec>();
        readonly float[] _ring = new float[Rate];
        readonly object _lock = new object();
        readonly Stack<float[]> _pool = new Stack<float[]>();
        int _read, _write, _count;
        float _popAcc;
        float _volume = 1f;
        AudioSource _src;

        public float Volume
        {
            get => _volume;
            set { _volume = Mathf.Clamp(value, 0f, 1.5f); if (_src != null) _src.volume = Mathf.Min(1f, _volume); }
        }

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.clip = AudioClip.Create("voice", Rate, 1, Rate, true, OnRead);
            _src.loop = true;
            _src.playOnAwake = false;
            _src.spatialBlend = 1f;
            _src.spread = 36f;                          // about Godot's panning strength 0.8
            _src.dopplerLevel = 0f;
            _src.maxDistance = NetConst.VoiceRange;
            _src.rolloffMode = AudioRolloffMode.Custom;
            _src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, RolloffCurve());
            _src.volume = Mathf.Min(1f, _volume);
            _src.Play();
        }

        static AnimationCurve RolloffCurve()
        {
            // x = distance / max distance
            float[] d = { 0f, 6f, 7.5f, 9f, 12f, 15f, 20f, 25f, 29.9f };
            var keys = new Keyframe[d.Length + 1];
            for (int i = 0; i < d.Length; i++) keys[i] = new Keyframe(d[i] / NetConst.VoiceRange, VoiceRouting.Gain(d[i]));
            keys[d.Length] = new Keyframe(1f, 0f);
            return new AnimationCurve(keys);
        }

        /// <summary>Decodes a frame into the jitter buffer; returns its peak for the speaking indicator.</summary>
        public float Push(ushort seq, byte codecId, byte[] data, bool flat)
        {
            if (!_codecs.TryGetValue(codecId, out var codec))
            {
                codec = VoiceCodecs.Create(codecId);
                _codecs[codecId] = codec;
            }
            if (codec == null) return 0f;                // unknown codec from a newer build: skip quietly
            var pcm = _pool.Count > 0 ? _pool.Pop() : new float[NetConst.VoiceFrameSamples];
            int n = codec.Decode(data, 0, data.Length, pcm);
            float peak = 0f;
            for (int i = 0; i < n; i++) { float a = Mathf.Abs(pcm[i]); if (a > peak) peak = a; }
            for (int i = n; i < pcm.Length; i++) pcm[i] = 0f;
            _jitter.Push(seq, pcm);
            _src.spatialBlend = flat ? 0f : 1f;
            return peak;
        }

        void Update()
        {
            _popAcc += Time.unscaledDeltaTime;
            if (_popAcc > 0.2f) _popAcc = 0.2f;
            while (_popAcc >= FrameSeconds)
            {
                _popAcc -= FrameSeconds;
                var f = _jitter.Pop();
                if (f == null) continue;
                Write(f);
                _pool.Push(f);
            }
        }

        void Write(float[] pcm)
        {
            lock (_lock)
            {
                foreach (var s in pcm)
                {
                    _ring[_write] = s;
                    _write = (_write + 1) % _ring.Length;
                    if (_count < _ring.Length) _count++;
                    else _read = (_read + 1) % _ring.Length;
                }
                while (_count > MaxQueued) { _read = (_read + 1) % _ring.Length; _count--; }
            }
        }

        // Audio thread.
        void OnRead(float[] data)
        {
            lock (_lock)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (_count > 0) { data[i] = _ring[_read]; _read = (_read + 1) % _ring.Length; _count--; }
                    else data[i] = 0f;
                }
            }
        }
    }
}
