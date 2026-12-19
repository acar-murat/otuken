using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// Proximity voice (SPEC 12): microphone capture at the device rate, downmix and resample to 16 kHz mono, noise
    /// gate, push-to-talk or open mic, 20 ms frames through <see cref="IVoiceCodec"/> to the host, which relays
    /// them to listeners within 30 m (or the same group, or everyone in the lobby). Playback is one
    /// <see cref="VoiceEmitter"/> per talker. Lives on the NetService object.
    /// </summary>
    public sealed class VoiceChat : MonoBehaviour, IVoiceChat
    {
        const float MicFailSeconds = 2.5f;
        const int MicClipSeconds = 1;

        NetService _net;
        IVoiceCodec _encoder;
        readonly Dictionary<ulong, VoiceEmitter> _emitters = new Dictionary<ulong, VoiceEmitter>();
        readonly Dictionary<ulong, TalkerState> _talkers = new Dictionary<ulong, TalkerState>();
        readonly HashSet<ulong> _muted = new HashSet<ulong>();
        readonly VoiceGate _gate = new VoiceGate();
        readonly VoiceResampler _resampler = new VoiceResampler();
        readonly List<float> _pcm16k = new List<float>(4096);
        readonly float[] _frame = new float[NetConst.VoiceFrameSamples];
        byte[] _encoded;
        float[] _chunk = new float[160];
        AudioClip _mic;
        string _device;
        int _micRate, _micChannels = 1, _micRead;
        float _lastMicData;
        ushort _seq;
        int _mode = 1;
        bool _ptt, _toneTest;
        double _tonePhase;
        byte _sharedMic = 255;

        public int Mode
        {
            get => _mode;
            set { _mode = Mathf.Clamp(value, 0, 2); if (_mode == 0) StopMic(); }
        }

        /// <summary>Held (PC, V key) or toggled (phones) by the UI.</summary>
        public bool PushToTalk { get => _ptt; set => _ptt = value; }
        public float MicLevel => _gate.Level;
        public bool MicAvailable { get; private set; }
        /// <summary>True while this device is sending (held 0.4 s past the last frame, like remote talkers).</summary>
        public bool Sending => Time.realtimeSinceStartup - _lastSent < 0.4f;
        float _lastSent = -10f;

        public bool IsTalking(int seat)
        {
            if (_net == null) return false;
            ulong id = _net.PlayerIdForSeat(seat);
            if (id == 0) return false;
            if (id == _net.MyPlayerId) return Sending;
            return _talkers.TryGetValue(id, out var t) && !t.Muted && t.Speaking(Time.realtimeSinceStartup);
        }

        public bool IsMuted(int seat)
        {
            ulong id = _net != null ? _net.PlayerIdForSeat(seat) : 0;
            return id != 0 && _muted.Contains(id);
        }

        public void SetMuted(int seat, bool muted)
        {
            ulong id = _net != null ? _net.PlayerIdForSeat(seat) : 0;
            if (id == 0) return;
            if (muted) _muted.Add(id); else _muted.Remove(id);
            if (_talkers.TryGetValue(id, out var t)) t.Muted = muted;
        }

        internal void Bind(NetService net)
        {
            _net = net;
            _encoder = VoiceCodecs.CreateDefault();
            _encoded = new byte[_encoder.MaxEncodedBytes(NetConst.VoiceFrameSamples)];
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "-voicetest") _toneTest = true;
            ApplySettings();
        }

        void ApplySettings()
        {
            if (!Services.TryGet<ISettingsService>(out var st) || st.Current == null) return;
            Mode = st.Current.VoiceMode;
            _gate.Suppression = st.Current.NoiseSuppression;
            _gate.Sensitivity = st.Current.MicSensitivity;
            foreach (var e in _emitters.Values) e.Volume = st.Current.VoiceVolume;
        }

        /// <summary>Room joined, left or changed: free emitters of players who are gone.</summary>
        internal void OnRoomChanged()
        {
            var lobby = _net != null ? _net.Lobby : null;
            List<ulong> gone = null;
            foreach (var id in _emitters.Keys) if (lobby == null || lobby.Find(id) == null) (gone ??= new List<ulong>()).Add(id);
            if (gone != null)
                foreach (var id in gone)
                {
                    if (_emitters[id] != null) Destroy(_emitters[id].gameObject);
                    _emitters.Remove(id);
                    _talkers.Remove(id);
                }
            if (lobby == null) { StopMic(); _sharedMic = 255; }
        }

        // ---- receive -------------------------------------------------------------------------------------------

        internal void Receive(Messages.VoiceFrame f)
        {
            if (f.Data == null || f.Data.Length == 0) return;
            if (!_talkers.TryGetValue(f.Talker, out var t)) { t = new TalkerState(); _talkers[f.Talker] = t; }
            t.Muted = _muted.Contains(f.Talker);
            if (t.Muted) return;                               // per-player mute drops before decoding
            if (!_emitters.TryGetValue(f.Talker, out var e) || e == null)
            {
                var go = new GameObject("Voice " + f.Talker);
                go.transform.SetParent(transform, false);
                e = go.AddComponent<VoiceEmitter>();
                e.Volume = Services.TryGet<ISettingsService>(out var st) && st.Current != null ? st.Current.VoiceVolume : 1f;
                _emitters[f.Talker] = e;
            }
            float peak = e.Push(f.Seq, f.Codec, f.Data, f.Flat);
            t.OnPacket(peak, Time.realtimeSinceStartup);
        }

        // ---- loop --------------------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var t in _talkers.Values) t.Tick(dt);
            PlaceEmitters();

            bool inRoom = _net != null && _net.InRoom;
            byte shared = (byte)(inRoom && MicAvailable ? _mode : 0);
            if (inRoom && shared != _sharedMic) { _sharedMic = shared; _net.SetMicState(shared); }

            if (!inRoom || _mode == 0) { StopMic(); return; }
            if (!_toneTest && _mic == null && !StartMic()) return;
            Capture(dt);
        }

        void PlaceEmitters()
        {
            if (_emitters.Count == 0) return;
            Services.TryGet<IUnitQuery>(out var units);
            foreach (var kv in _emitters)
            {
                var e = kv.Value;
                if (e == null) continue;
                int seat = _net != null && _net.InMatch ? _net.SeatForPlayer(kv.Key) : -1;
                IUnit u = null;
                if (units != null && seat >= 0)
                    foreach (var x in units.Units) if (x.Index == seat) { u = x; break; }
                if (u != null) e.transform.position = u.Position + Vector3.up * 1.6f;   // SPEC 12.3: hero + 1.6 m
            }
        }

        bool StartMic()
        {
#if UNITY_ANDROID
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                return false;
            }
#endif
#if UNITY_IOS
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                Application.RequestUserAuthorization(UserAuthorization.Microphone);
                return false;
            }
#endif
            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0) { MicAvailable = false; return false; }
            _device = devices[0];
            Microphone.GetDeviceCaps(_device, out int min, out int max);
            _micRate = max == 0 ? NetConst.VoiceSampleRate : Mathf.Clamp(NetConst.VoiceSampleRate, min, max);
            _mic = Microphone.Start(_device, true, MicClipSeconds, _micRate);
            if (_mic == null) { MicAvailable = false; return false; }
            _micRate = _mic.frequency;
            _micChannels = Mathf.Max(1, _mic.channels);
            _chunk = new float[Mathf.Max(1, _micRate / 100) * _micChannels];
            _micRead = 0;
            _lastMicData = Time.realtimeSinceStartup;
            _resampler.Reset();
            _pcm16k.Clear();
            MicAvailable = true;
            return true;
        }

        void StopMic()
        {
            if (_mic != null)
            {
                Microphone.End(_device);
                Destroy(_mic);
                _mic = null;
            }
            _lastSent = -10f;
        }

        void Capture(float dt)
        {
            if (_toneTest) GenerateTone(dt);
            else if (!ReadMic()) return;

            while (_pcm16k.Count >= NetConst.VoiceFrameSamples)
            {
                float peak = 0f;
                for (int i = 0; i < _frame.Length; i++)
                {
                    float s = _pcm16k[i];
                    _frame[i] = s;
                    float a = Mathf.Abs(s);
                    if (a > peak) peak = a;
                }
                _pcm16k.RemoveRange(0, _frame.Length);
                bool open = _gate.Step(peak, NetConst.VoiceFrameSamples / (float)NetConst.VoiceSampleRate);
                bool send = _mode == 1 ? _ptt : open;
                if (!send) continue;
                float gain = _mode == 2 ? _gate.Gain : 1f;
                if (gain < 0.999f) for (int i = 0; i < _frame.Length; i++) _frame[i] *= gain;
                int n = _encoder.Encode(_frame, 0, _frame.Length, _encoded);
                _net.SendLocalVoice(++_seq, _encoder.Id, _encoded, n);
                _lastSent = Time.realtimeSinceStartup;
            }
        }

        bool ReadMic()
        {
            int pos = Microphone.GetPosition(_device);
            int total = _mic.samples;
            int avail = pos - _micRead;
            if (avail < 0) avail += total;
            float now = Time.realtimeSinceStartup;
            if (avail == 0)
            {
                // SPEC 12.9: no frames for 2.5 s means the mic is off for everyone else.
                if (now - _lastMicData > MicFailSeconds && MicAvailable)
                {
                    MicAvailable = false;
                    Debug.LogWarning("Voice: no microphone data from " + _device);
                }
                return false;
            }
            _lastMicData = now;
            MicAvailable = true;
            // Fixed 10 ms chunks: GetData wraps around the looping clip, and one buffer is reused.
            int chunk = _chunk.Length / _micChannels;
            bool any = false;
            while (avail >= chunk)
            {
                _mic.GetData(_chunk, _micRead);
                _resampler.Process(_chunk, chunk, _micChannels, _micRate, _pcm16k);
                _micRead = (_micRead + chunk) % total;
                avail -= chunk;
                any = true;
            }
            return any;
        }

        void GenerateTone(float dt)
        {
            // -voicetest (SPEC 12.12): a 440 Hz tone in place of the microphone.
            MicAvailable = true;
            int n = Mathf.RoundToInt(dt * NetConst.VoiceSampleRate);
            double step = 2.0 * Math.PI * 440.0 / NetConst.VoiceSampleRate;
            for (int i = 0; i < n; i++) { _pcm16k.Add((float)(0.3 * Math.Sin(_tonePhase))); _tonePhase += step; }
            if (_tonePhase > 2.0 * Math.PI * 1000.0) _tonePhase %= 2.0 * Math.PI;
        }

        void OnDisable() => StopMic();
    }
}
