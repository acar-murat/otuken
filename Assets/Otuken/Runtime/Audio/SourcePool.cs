using System.Collections.Generic;
using UnityEngine;

namespace Otuken.Audio
{
    /// <summary>
    /// A fixed set of AudioSources played round robin (SPEC 14.1.3: 12 voices 2D, 14 voices 3D). When all are
    /// busy the oldest is stolen, so a burst of sounds never allocates.
    /// </summary>
    public sealed class SourcePool
    {
        readonly List<AudioSource> _sources = new List<AudioSource>();
        readonly List<float> _started = new List<float>();
        int _next;

        public SourcePool(Transform parent, string name, int count, bool spatial, float minDistance, float maxDistance)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject(name + " " + i);
                go.transform.SetParent(parent, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = spatial ? 1f : 0f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;   // inverse distance, like Godot's default
                s.minDistance = minDistance;
                s.maxDistance = maxDistance;
                s.dopplerLevel = 0f;
                s.spread = spatial ? 40f : 0f;
                _sources.Add(s);
                _started.Add(-1f);
            }
        }

        public int Count => _sources.Count;
        public AudioSource this[int i] => _sources[i];

        /// <summary>The next free source, else the one that started longest ago.</summary>
        public AudioSource Take(float now)
        {
            for (int k = 0; k < _sources.Count; k++)
            {
                int i = (_next + k) % _sources.Count;
                if (!_sources[i].isPlaying) { _next = (i + 1) % _sources.Count; _started[i] = now; return _sources[i]; }
            }
            int oldest = 0;
            for (int i = 1; i < _sources.Count; i++) if (_started[i] < _started[oldest]) oldest = i;
            _sources[oldest].Stop();
            _started[oldest] = now;
            _next = (oldest + 1) % _sources.Count;
            return _sources[oldest];
        }

        public AudioSource Play(AudioClip clip, Vector3 position, float volume, float pitch, float now, float maxDistance = -1f)
        {
            if (clip == null || volume <= 0f) return null;
            var s = Take(now);
            s.transform.position = position;
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume);
            s.pitch = pitch;
            if (maxDistance > 0f) s.maxDistance = maxDistance;
            s.Play();
            return s;
        }

        public void StopAll()
        {
            foreach (var s in _sources) if (s != null) s.Stop();
        }
    }
}
