using System;
using System.Collections.Generic;
using Otuken.Core;
using UnityEngine;

namespace Otuken.Audio
{
    /// <summary>
    /// The game's sound (SPEC 14): pooled 2D and 3D sources, mixer-free volume groups, effect clips with a
    /// synthesised fallback, procedural footsteps by gait and surface, confirmed-hit feedback, hero voice lines
    /// with captions, menu music and wind. Cosmetic only: it reads events and units, never writes rules state.
    /// App creates it with <see cref="Create"/>, registers it as <see cref="IAudioService"/> and calls
    /// <see cref="Bind"/> with the match event hub.
    /// </summary>
    public sealed class AudioService : MonoBehaviour, IAudioService
    {
        public const string ResourceFolder = "Audio/";
        const float Spatial3DMin = 4f, Spatial3DMax = 45f, LineRef = 6f, LineMax = 30f;

        public event Action<string, string> SubtitleShown;

        readonly VolumeGroups _volume = new VolumeGroups();
        readonly ClipThrottle _throttle = new ClipThrottle();
        readonly VoiceLineRules _lines = new VoiceLineRules();
        readonly StepTracker _steps = new StepTracker();
        readonly System.Random _rng = new System.Random(FootstepRules.Seed);
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        readonly Dictionary<string, AudioClip[]> _lineFiles = new Dictionary<string, AudioClip[]>(StringComparer.Ordinal);
        readonly AudioClip[,,] _stepClips = new AudioClip[4, 3, FootstepRules.Variants];
        readonly List<FeedbackClip> _feedback = new List<FeedbackClip>(4);

        SourcePool _pool2D, _pool3D, _steps3D, _lines3D;
        AudioSource _line2D, _music, _ambience;
        float _musicDb, _ambienceDb;
        string _musicState = "";
        Transform _listener;
        AudioListener _ownListener;
        IMatchEvents _events;
        IMatchView _match;
        ISettingsService _settings;
        bool _wasRising;

        /// <summary>Builds the service under <paramref name="parent"/>, or on its own DontDestroyOnLoad object.</summary>
        public static AudioService Create(Transform parent = null)
        {
            var go = new GameObject("Otuken Audio");
            if (parent != null) go.transform.SetParent(parent, false);
            else DontDestroyOnLoad(go);
            return go.AddComponent<AudioService>();
        }

        void Awake()
        {
            _pool2D = new SourcePool(transform, "2D", 12, false, 1f, 500f);
            _pool3D = new SourcePool(transform, "3D", 14, true, Spatial3DMin, Spatial3DMax);
            _steps3D = new SourcePool(transform, "Step", 14, true, FootstepRules.ReferenceDistance, 30f);
            _lines3D = new SourcePool(transform, "Line", 6, true, LineRef, LineMax);
            _line2D = new SourcePool(transform, "Line2D", 1, false, 1f, 500f)[0];
            _music = new SourcePool(transform, "Music", 1, false, 1f, 500f)[0];
            _ambience = new SourcePool(transform, "Ambience", 1, false, 1f, 500f)[0];
            _music.loop = _ambience.loop = true;
            AddEcho(_line2D);
            for (int i = 0; i < _lines3D.Count; i++) AddEcho(_lines3D[i]);
        }

        static void AddEcho(AudioSource s)
        {
            // Erlik's LinesEcho bus (14.1.1): taps at 180 ms, no feedback; enabled per line
            var e = s.gameObject.AddComponent<AudioEchoFilter>();
            e.delay = 180f; e.decayRatio = 0.4f; e.wetMix = 0.4f; e.dryMix = 1f;
            e.enabled = false;
        }

        void Start()
        {
            if (Services.TryGet<ISettingsService>(out var s)) AttachSettings(s);
        }

        void OnDestroy()
        {
            Bind(null);
            AttachSettings(null);
        }

        // ---- wiring --------------------------------------------------------------------------------------------

        /// <summary>Subscribe to the match hub (null to unsubscribe). Safe to call again with another hub.</summary>
        public void Bind(IMatchEvents events)
        {
            if (_events != null)
            {
                _events.MatchStarted -= OnMatchStarted;
                _events.MatchEnded -= OnMatchEnded;
                _events.UnitSpawned -= OnSpawned;
                _events.Hit -= OnHit;
                _events.Healed -= OnHealed;
                _events.Killed -= OnKilled;
                _events.AbilityUsed -= OnAbility;
                _events.SoundRequested -= Play;
            }
            _events = events;
            if (_events == null) return;
            _events.MatchStarted += OnMatchStarted;
            _events.MatchEnded += OnMatchEnded;
            _events.UnitSpawned += OnSpawned;
            _events.Hit += OnHit;
            _events.Healed += OnHealed;
            _events.Killed += OnKilled;
            _events.AbilityUsed += OnAbility;
            _events.SoundRequested += Play;
        }

        public void AttachSettings(ISettingsService settings)
        {
            if (_settings != null) _settings.Changed -= ApplySettings;
            _settings = settings;
            if (_settings == null) return;
            _settings.Changed += ApplySettings;
            ApplySettings(_settings.Current);
        }

        void ApplySettings(GameSettings s)
        {
            _volume.FromSettings(s);
            RefreshLoops();
        }

        /// <summary>Group sliders 0..1 (Master is extra to the engine master that Settings drives).</summary>
        public void SetVolume(VolumeGroup group, float slider)
        {
            _volume.Set(group, slider);
            RefreshLoops();
        }

        public float GetVolume(VolumeGroup group) => _volume.Slider(group);

        public void SetListener(Transform listener)
        {
            _listener = listener;
            if (listener == null) return;
            if (listener.GetComponent<AudioListener>() != null) return;
            if (_ownListener != null) Destroy(_ownListener);
            _ownListener = listener.gameObject.AddComponent<AudioListener>();
        }

        // ---- IAudioService -------------------------------------------------------------------------------------

        public void Play(SoundCue cue)
        {
            int local = LocalIndex;
            if (cue.OnlyForUnit >= 0 && cue.OnlyForUnit != local) return;
            var id = SoundTable.Resolve(cue.Id);
            if (id == null) return;
            PlayClip(id, cue.Position, cue.Spatial, cue.Volume <= 0f ? 1f : cue.Volume, 0f);
        }

        public void PlayLine(string heroKey, string lineId, Vector3 position)
        {
            // No speaker context: treat it as a nearby line from someone else (or a 2D ultimate).
            float dist = _listener != null ? Vector3.Distance(_listener.position, position) : 0f;
            var d = _lines.Decide(heroKey, lineId, -1 - (heroKey ?? "").GetHashCode() % 1000, false, true, dist, Now, 0f);
            Speak(heroKey, d, position);
        }

        public void SetMusic(string stateId)
        {
            stateId = stateId ?? "";
            if (stateId == _musicState) return;
            _musicState = stateId;
            switch (stateId)
            {
                case "menu":
                    StartLoop(_music, "menu_music", out _musicDb);
                    StartLoop(_ambience, "wind", out _ambienceDb);       // −14 dB on the home screen
                    break;
                case "match":
                    _music.Stop();
                    StartLoop(_ambience, "wind", out _ambienceDb);
                    _ambienceDb -= 6f;                                   // −20 dB in a match
                    break;
                case "victory":
                case "defeat":
                    _music.Stop();
                    PlayClip(stateId == "victory" ? "win" : "lose", Vector3.zero, false, 1f, 0f);
                    break;
                default:
                    _music.Stop();
                    _ambience.Stop();
                    break;
            }
            RefreshLoops();
        }

        void StartLoop(AudioSource src, string clipId, out float db)
        {
            db = SoundTable.TryGet(clipId, out var spec) ? spec.Db : 0f;
            var clip = Clip(clipId);
            if (clip == null) { src.Stop(); return; }
            if (src.clip == clip && src.isPlaying) return;
            src.clip = clip;
            src.Play();
        }

        void RefreshLoops()
        {
            if (_music == null) return;
            _music.volume = SoundTable.DbToLinear(_musicDb) * _volume.Gain(VolumeGroup.Music);
            _ambience.volume = SoundTable.DbToLinear(_ambienceDb) * _volume.Gain(VolumeGroup.Ambience);
        }

        // ---- event handlers ------------------------------------------------------------------------------------

        void OnMatchStarted(IMatchView m)
        {
            _match = m;
            _steps.Clear();
            _lines.Reset();
            _throttle.Clear();
            SetMusic("match");
            PlayClip("horn", Vector3.zero, false, 1f, 0f);
        }

        void OnMatchEnded(IMatchView m, int winner)
        {
            var me = m?.Units?.LocalUnit;
            if (me != null && winner >= 0) SetMusic(me.State.Team == winner ? "victory" : "defeat");
            else SetMusic("");
            _match = null;
        }

        void OnSpawned(IUnit u)
        {
            if (u == null) return;
            _steps.Forget(u.Index);
            if (u.IsLocal) PlayClip("respawn", u.Position, false, 1f, 0f);
            Say(u, LineEvents.Spawn);
        }

        void OnHit(HitEvent e)
        {
            HitSounds.Select(e, LocalIndex, _feedback);
            for (int i = 0; i < _feedback.Count; i++)
                PlayClip(_feedback[i].Clip, Vector3.zero, false, SoundTable.DbToLinear(_feedback[i].VolumeDb), 0f);
        }

        void OnHealed(HealReport r)
        {
            if (HitSounds.HealAudible(r, LocalIndex)) PlayClip("heal", Vector3.zero, false, 1f, 0f);
        }

        void OnKilled(KillReport r)
        {
            Say(Unit(r.Result.KillerIndex), LineEvents.Kill);
            Say(Unit(r.Result.VictimIndex), LineEvents.Death);
        }

        void OnAbility(AbilityReport r)
        {
            var u = Unit(r.UnitIndex);
            if (u == null) return;
            var spec = HeroCatalog.Get(u.State.HeroKey);
            var shape = spec != null ? spec[r.Slot].Shape : AbilityShape.None;
            bool own = u.IsLocal;
            if (shape == AbilityShape.Melee) PlayClip("swing", u.Chest, !own, 1f, 0f);
            else if (shape == AbilityShape.Dash) PlayClip("dash", u.Position, !own, 1f, 0f);
            else if (own && (r.Slot == AbilitySlot.Skill1 || r.Slot == AbilitySlot.Skill2)) PlayClip("skill", u.Position, false, 1f, 0f);
            string hero = u.State.HeroKey;
            if (r.Slot == AbilitySlot.Ult && (hero == "asena" || hero == "bozkurt")) PlayClip("howl", u.Position, !own, 1f, hero == "bozkurt" ? -2f : 0f);
            if (r.Slot == AbilitySlot.Skill2 && hero == "tepegoz") PlayClip("swallow", u.Position, !own, 1f, 0f);
            if (r.Slot == AbilitySlot.Skill1) Say(u, LineEvents.Skill);
            else if (r.Slot == AbilitySlot.Skill2) Say(u, LineEvents.Skill2);
            else if (r.Slot == AbilitySlot.Ult) Say(u, LineEvents.Ult);
        }

        // ---- voice lines ---------------------------------------------------------------------------------------

        void Say(IUnit u, string ev)
        {
            if (u == null) return;
            var me = LocalUnit;
            bool own = u.IsLocal;
            bool same = me != null && me.State.Team == u.State.Team;
            float dist = _listener != null ? Vector3.Distance(_listener.position, u.Position) : (me != null ? Vector3.Distance(me.Position, u.Position) : 0f);
            var d = _lines.Decide(u.State.HeroKey, ev, u.Index, own, same, dist, Now);
            Speak(u.State.HeroKey, d, u.Position + Vector3.up * 1.6f);
        }

        /// <summary>Prefer the vintage master (Voice/&lt;lang&gt;/vintage) where one exists: menus, hero select, lore.</summary>
        public bool VintageVoice { get; set; }

        void Speak(string hero, LineDecision d, Vector3 at)
        {
            if (!d.Play) return;
            var loc = Services.TryGet<ILocalizer>(out var l) ? l : null;
            var clip = LineClip(hero, d.Event, loc != null ? loc.Language : "tr", out int take);
            // the caption follows the take when the table has it (voice.<hero>.<event>.<take>)
            string caption = LineEvents.TakeLocKey(d.LocKey, take);
            if (take > 1 && (loc == null || loc.T(caption) == caption)) caption = d.LocKey;
            SubtitleShown?.Invoke(hero, caption);
            if (clip == null) return;   // no recording in this language: captions and the effect sounds only (14.4.3)
            float vol = SoundTable.DbToLinear(d.GainDb) * _volume.Gain(VolumeGroup.Lines);
            var src = d.Spatial ? _lines3D.Take(Now) : _line2D;
            src.transform.position = at;
            src.clip = clip;
            src.pitch = 1f;   // the Voice clips are rendered with the hero's pitch (tools/voice/voices.json)
            src.volume = Mathf.Clamp01(vol);
            var echo = src.GetComponent<AudioEchoFilter>();
            if (echo != null) echo.enabled = VoiceLineRules.Echo(hero);
            src.Play();
        }

        /// <summary>A random recorded take of the event in the current language (vintage first when asked), else null.</summary>
        AudioClip LineClip(string hero, string ev, string lang, out int take)
        {
            take = 1;
            string key = lang + "/" + (VintageVoice ? "v/" : "") + hero + "/" + ev;
            if (!_lineFiles.TryGetValue(key, out var takes))
            {
                takes = new AudioClip[LineEvents.MaxTakes];   // index = take - 1; gaps stay null
                for (int i = 1; i <= LineEvents.MaxTakes; i++)
                {
                    AudioClip c = null;
                    if (VintageVoice) c = Resources.Load<AudioClip>(LineEvents.ClipPath(lang, hero, ev, i, true));
                    if (c == null) c = Resources.Load<AudioClip>(LineEvents.ClipPath(lang, hero, ev, i, false));
                    takes[i - 1] = c;
                }
                _lineFiles[key] = takes;
            }
            int n = 0;
            for (int i = 0; i < takes.Length; i++) if (takes[i] != null) n++;
            if (n == 0) return null;
            int pick = _rng.Next(n);
            for (int i = 0; i < takes.Length; i++)
            {
                if (takes[i] == null) continue;
                if (pick-- == 0) { take = i + 1; return takes[i]; }
            }
            return null;
        }

        // ---- footsteps and local movement sounds ---------------------------------------------------------------

        void Update()
        {
            var units = _match?.Units?.Units;
            if (units == null) return;
            float dt = Time.unscaledDeltaTime;
            var world = _match.World;
            Vector3 ear = _listener != null ? _listener.position : (LocalUnit?.Position ?? Vector3.zero);
            var me = LocalUnit;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || !u.State.Alive) continue;
                var gait = u.Hero != null ? u.Hero.Stats.Gait : Gait.Default;
                var cls = FootstepRules.ClassOf(gait.Steps, gait.Hover);
                if (cls == StepClass.None) continue;
                var p = u.Position;
                bool grounded = Mathf.Abs(u.Velocity.y) < 1.5f && !u.IsDashing;
                if (!_steps.Step(u.Index, p.x, p.z, grounded, FootstepRules.StepLength(gait.Pace), dt)) continue;
                var spec = FootstepRules.Spec(cls);
                float dist = Vector3.Distance(ear, p);
                if (dist > spec.Audible) continue;
                var surface = world != null && world.IsReady ? FootstepRules.SurfaceAt(world.GroundHeight(p.x, p.z), world.BaseHeight(p.x, p.z)) : Surface.Grass;
                int v = FootstepRules.NextVariant(_steps.LastVariant[u.Index], _rng);
                _steps.LastVariant[u.Index] = v;
                bool ally = me != null && me.State.Team == u.State.Team;
                float db = spec.Db + FootstepRules.OffsetDb(u.IsLocal, ally);
                float pitch = 1f + ((float)_rng.NextDouble() * 2f - 1f) * FootstepRules.PitchJitter;
                _steps3D.Play(StepClip(cls, surface, v), p, SoundTable.DbToLinear(db) * _volume.Gain(VolumeGroup.Sfx), pitch, Now, spec.Audible);
            }

            if (me != null && me.State.Alive)
            {
                bool rising = me.Velocity.y > 3f;
                if (rising && !_wasRising && !me.IsDashing) PlayClip("jump", me.Position, false, 1f, 0f);
                _wasRising = rising;
            }
        }

        AudioClip StepClip(StepClass cls, Surface surface, int variant)
        {
            var c = _stepClips[(int)cls, (int)surface, variant];
            if (c != null) return c;
            var spec = FootstepRules.Tint(FootstepRules.Spec(cls), surface);
            var data = Synth.Footstep(spec, variant);
            c = AudioClip.Create("step_" + cls + "_" + surface + "_" + variant, data.Length, 1, Synth.Rate, false);
            c.SetData(data, 0);
            _stepClips[(int)cls, (int)surface, variant] = c;
            return c;
        }

        // ---- clips ---------------------------------------------------------------------------------------------

        /// <summary>Plays a 14.2 clip id with its dB, pitch jitter and throttle.</summary>
        public void PlayClip(string clipId, Vector3 position, bool spatial, float volume, float extraDb)
        {
            if (!SoundTable.TryGet(clipId, out var spec)) return;
            if (!_throttle.TryPass(clipId, spec.MinInterval, Now)) return;
            var clip = Clip(clipId);
            if (clip == null) return;
            float vol = spec.Gain * SoundTable.DbToLinear(extraDb) * volume * _volume.Gain(spec.Group);
            float pitch = 1f + ((float)_rng.NextDouble() * 2f - 1f) * spec.PitchJitter;
            (spatial ? _pool3D : _pool2D).Play(clip, position, vol, pitch, Now);
        }

        /// <summary>The file under Resources/Audio, else the synthesised fallback, else null (silent loops).</summary>
        public AudioClip Clip(string clipId)
        {
            if (_clips.TryGetValue(clipId, out var c)) return c;
            if (!SoundTable.TryGet(clipId, out var spec)) return null;
            if (spec.File != null) c = Resources.Load<AudioClip>(ResourceFolder + spec.File);
            if (c == null && spec.HasSynth)
            {
                var data = Synth.Sweep(spec.F0, spec.F1, spec.Length, spec.Wave);
                if (clipId == "headshot")
                {
                    // the headshot is layered with the tick (14.2)
                    var tick = Synth.Sweep(2300, 1900, 0.035f, Wave.Sine);
                    for (int i = 0; i < tick.Length && i < data.Length; i++) data[i] = Mathf.Clamp(data[i] + tick[i] * 0.5f, -1f, 1f);
                }
                c = AudioClip.Create("synth_" + clipId, data.Length, 1, Synth.Rate, false);
                c.SetData(data, 0);
            }
            _clips[clipId] = c;
            return c;
        }

        // ---- helpers -------------------------------------------------------------------------------------------

        static float Now => Time.unscaledTime;

        IUnit LocalUnit => _match?.Units?.LocalUnit;

        int LocalIndex => LocalUnit?.Index ?? -1;

        IUnit Unit(int index)
        {
            var list = _match?.Units?.Units;
            if (list == null || index < 0) return null;
            if (index < list.Count && list[index] != null && list[index].Index == index) return list[index];
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].Index == index) return list[i];
            return null;
        }
    }
}
