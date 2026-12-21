using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>Map and mode pairs of the play page (each map fixes its mode, SPEC 6.1).</summary>
    public static class ModeMaps
    {
        public static readonly GameMode[] Modes = { GameMode.Control, GameMode.Ctf, GameMode.Escort, GameMode.Deathmatch, GameMode.Ffa };
        public static readonly string[] Maps = { "otuken", "orhun", "ergenekon", "olum", "herkes" };

        public static int IndexOfMap(string map) { int i = Array.IndexOf(Maps, map); return i < 0 ? 0 : i; }
        public static GameMode ModeOf(string map) => Modes[IndexOfMap(map)];
    }

    /// <summary>
    /// The UI module's root: one Screen Space Overlay canvas at 1280×720 matched by height (SPEC 8.1.1), every
    /// screen built in code, the local <see cref="IInputSource"/>, touch controls and haptics. Implements
    /// <see cref="IUiBridge"/>: the UI raises intents (play, change hero, pause, leave, quit) and App decides.
    /// The pause menu never changes global time: offline, App stops the match runner through its own flag when
    /// <see cref="PauseToggled"/> fires with <see cref="SimulationPaused"/> true; online the match keeps running.
    /// </summary>
    public sealed class UiRoot : MonoBehaviour, IUiBridge
    {
        public const float RefW = 1280f, RefH = 720f;

        public RectTransform CanvasRect { get; private set; }
        public RectTransform ScreenLayer { get; private set; }
        public Canvas Canvas { get; private set; }
        public PlayerInputSource Input { get; private set; }
        public UiFlow Flow { get; } = new UiFlow();
        public bool TouchMode { get; private set; }
        public Vector2 CanvasSize { get; private set; } = new Vector2(RefW, RefH);
        /// <summary>Screen.safeArea in canvas units, origin top-left, y down.</summary>
        public Rect SafeRect { get; private set; } = new Rect(0, 0, RefW, RefH);
        public GameSettings Settings => Services.TryGet<ISettingsService>(out var s) ? s.Current : _fallbackSettings;
        public bool IsPhone => TouchMode;
        /// <summary>True while an offline match is paused: App holds the match runner (never the global time scale).</summary>
        public bool SimulationPaused => Flow.Paused && UiFlow.PauseFreezesSimulation(Online);
        public bool Online => Services.TryGet<IMatchView>(out var m) ? m.Role != NetRole.Offline : Flow.Online;

        /// <summary>Last finished match for the end screen.</summary>
        public IMatchView LastMatch { get; private set; }
        public int LastWinner { get; private set; } = -1;

        public event Action<MatchRequest> PlayRequested;
        public event Action<string> HeroChangeRequested;
        public event Action PauseToggled;
        public event Action LeaveMatchRequested;
        public event Action QuitRequested;

        readonly GameSettings _fallbackSettings = new GameSettings();
        readonly Dictionary<ScreenId, UiScreen> _screens = new Dictionary<ScreenId, UiScreen>();
        readonly List<RaycastResult> _hits = new List<RaycastResult>();
        LoadingScreen _loading;
        SplashOverlay _splash;
        Text _toast;
        float _toastLeft;
        Haptics _haptics;
        ISettingsService _settings;
        ILocalizer _loc;
        IMatchEvents _events;
        Vector2Int _screenSize;
        Rect _safePx;
        bool _lastVibration;

        void Awake()
        {
            TouchMode = Application.isMobilePlatform || Environment.GetEnvironmentVariable("OTUKEN_TOUCH") == "1";
            BuildCanvas();
            Input = new PlayerInputSource(TouchMode);
            Input.PausePressed += OnPauseKey;
            Input.HeroPressed += OnHeroKey;
            _haptics = new Haptics();
            _haptics.Configure(FeelConstants.Current);
            Services.Register<IUiBridge>(this);
            Services.Register<IInputSource>(Input);

            _loading = new LoadingScreen(this);
            Add(ScreenId.Home, new HomeScreen(this));
            Add(ScreenId.Play, new PlayScreen(this));
            Add(ScreenId.Heroes, new HeroesScreen(this));
            Add(ScreenId.Match, new MatchHud(this));
            Add(ScreenId.End, new EndScreen(this));
            Add(ScreenId.Lobby, new LobbyScreen(this));
            Add(ScreenId.Pause, new PauseScreen(this));
            Add(ScreenId.Settings, new SettingsScreen(this));
            _loading.Build();
            foreach (var s in _screens.Values) s.Build();

            _toast = UiKit.ShadowLabel(CanvasRect, "", 16, UiPalette.Bone, TextAnchor.MiddleCenter);
            UiKit.PlaceAt(_toast.rectTransform, new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(900f, 40f));
            _toast.gameObject.SetActive(false);
            _splash = new SplashOverlay(CanvasRect);
            UpdateMetrics(force: true);
        }

        void Add(ScreenId id, UiScreen s) => _screens[id] = s;

        public T Screen<T>(ScreenId id) where T : UiScreen => _screens.TryGetValue(id, out var s) ? s as T : null;

        void BuildCanvas()
        {
            var go = new GameObject("Otuken UI", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            CanvasRect = (RectTransform)go.transform;
            ScreenLayer = UiKit.Stretch(UiKit.Node("Screens", CanvasRect));

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                var module = es.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
        }

        // ---- IUiBridge ----

        public void ShowScreen(ScreenId screen) => Show(screen);

        /// <summary>Show a page or panel. <paramref name="focusHeroRow"/> opens Play with the hero row focused.</summary>
        public void Show(ScreenId screen, bool focusHeroRow = false)
        {
            if (screen == ScreenId.Loading) { _loading.Show(); return; }
            if (screen != ScreenId.Loading && _loading.Visible && !UiFlow.IsPanel(screen)) _loading.Hide();
            Flow.Show(screen, focusHeroRow);
            SyncScreens();
        }

        public void ShowToast(string locKey, params object[] args)
        {
            _toast.text = UiText.T(locKey, args);
            _toast.gameObject.SetActive(true);
            _toast.transform.SetAsLastSibling();
            _toastLeft = 3f;
        }

        public void SetLoading(float progress01, string locKey)
        {
            if (!_loading.Visible) _loading.Show();
            _loading.Set(progress01, locKey);
        }

        // ---- intents raised by screens ----

        public void RequestPlay(MatchRequest r) => PlayRequested?.Invoke(r);
        public void RequestHeroChange(string hero) => HeroChangeRequested?.Invoke(hero);
        public void RequestLeave() { ClosePause(); LeaveMatchRequested?.Invoke(); }
        public void RequestQuit() => QuitRequested?.Invoke();

        public void ClosePanel()
        {
            bool wasPaused = Flow.Paused;
            Flow.ClosePanel();
            if (wasPaused && !Flow.Paused) PauseToggled?.Invoke();
            SyncScreens();
        }

        public void TogglePause()
        {
            if (Flow.Page != ScreenId.Match) return;
            if (Flow.Paused) ClosePause();
            else { Flow.Show(ScreenId.Pause); PauseToggled?.Invoke(); SyncScreens(); }
        }

        void ClosePause()
        {
            if (!Flow.Paused) return;
            while (Flow.PanelCount > 0) Flow.ClosePanel();
            PauseToggled?.Invoke();
            SyncScreens();
        }

        /// <summary>End screen CHANGE HERO: the Play page with the hero row focused [FIX 19.4.8].</summary>
        public void ChangeHeroFromEnd()
        {
            Flow.ChangeHeroFromEnd();
            SyncScreens();
        }

        public void ChangeSettings(Action<GameSettings> edit)
        {
            if (Services.TryGet<ISettingsService>(out var s)) s.Change(edit);
            else { edit(_fallbackSettings); OnSettingsChanged(_fallbackSettings); }
        }

        void OnPauseKey()
        {
            if (_loading.Visible) return;
            if (Flow.Page == ScreenId.Match && Flow.PanelCount == 0) { TogglePause(); return; }
            if (Flow.Page == ScreenId.Match && Flow.Visible == ScreenId.Pause) { TogglePause(); return; }
            bool wasPaused = Flow.Paused;
            if (Flow.Back())
            {
                if (wasPaused != Flow.Paused) PauseToggled?.Invoke();
                SyncScreens();
            }
        }

        void OnHeroKey()
        {
            if (Flow.Visible == ScreenId.Match) Screen<MatchHud>(ScreenId.Match)?.ToggleHeroPicker();
        }

        void SyncScreens()
        {
            var visible = Flow.Visible;
            foreach (var kv in _screens)
            {
                bool on = kv.Key == Flow.Page || Flow.PanelOpen(kv.Key);
                if (on && !kv.Value.Visible) kv.Value.Show();
                else if (!on && kv.Value.Visible) kv.Value.Hide();
            }
            // Panels draw above the page in stack order.
            if (_screens.TryGetValue(visible, out var top) && top.Visible) top.Root.SetAsLastSibling();
            if (_screens.TryGetValue(ScreenId.Play, out var play) && play.Visible) play.Refresh();
            bool inGame = Flow.Page == ScreenId.Match && Flow.PanelCount == 0;
            Input.Enabled = inGame;
            if (!inGame && Cursor.lockState == CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        // ---- frame ----

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Bind();
            UpdateMetrics(false);
            if (!TouchMode && UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches.Count > 0)
                SetTouchMode(true);
            Input.FrameUpdate(dt, OverUi);
            CaptureMouse();
            _haptics.Tick();
            _loading.Tick(dt);
            foreach (var s in _screens.Values) if (s.Visible) s.Tick(dt);
            if (_toastLeft > 0f && (_toastLeft -= dt) <= 0f) _toast.gameObject.SetActive(false);
            if (!_splash.Done) { _splash.Layout(CanvasSize); _splash.Tick(dt); }
        }

        void SetTouchMode(bool on)
        {
            TouchMode = on;
            Input.TouchMode = on;
            foreach (var s in _screens.Values) if (s.Visible) s.Refresh();
        }

        /// <summary>PC: a click on the game while no panel is open captures the mouse (9.3.3).</summary>
        void CaptureMouse()
        {
            if (TouchMode || Flow.Page != ScreenId.Match || Flow.PanelCount > 0) return;
            if (Cursor.lockState != CursorLockMode.Locked && Input.Actions.Fire.WasPressedThisFrame() && UnityEngine.InputSystem.Mouse.current != null)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        /// <summary>Is a screen point on a uGUI control (pause, hero, mic buttons)?</summary>
        public bool OverUi(Vector2 screenPoint)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screenPoint };
            _hits.Clear();
            es.RaycastAll(data, _hits);
            foreach (var h in _hits) if (h.gameObject.GetComponentInParent<Selectable>() != null) return true;
            return false;
        }

        void UpdateMetrics(bool force)
        {
            var size = new Vector2Int(UnityEngine.Screen.width, UnityEngine.Screen.height);
            var safe = UnityEngine.Screen.safeArea;
            if (!force && size == _screenSize && safe == _safePx) return;
            _screenSize = size;
            _safePx = safe;
            float h = Mathf.Max(1, size.y);
            CanvasSize = new Vector2(RefH * size.x / h, RefH);
            SafeRect = HudLayout.SafeToCanvas(safe, size.x, size.y, RefH);
            foreach (var s in _screens.Values) if (s.Visible) s.Refresh();
        }

        /// <summary>Hook up services that App may register after this component woke up.</summary>
        void Bind()
        {
            if (_settings == null && Services.TryGet(out _settings))
            {
                _settings.Changed += OnSettingsChanged;
                OnSettingsChanged(_settings.Current);
            }
            if (_loc == null && Services.TryGet(out _loc)) { _loc.LanguageChanged += RefreshAll; RefreshAll(); }
            if (_events == null && Services.TryGet(out _events))
            {
                _events.MatchStarted += OnMatchStarted;
                _events.MatchEnded += OnMatchEnded;
                _events.Hit += OnHit;
                _events.Killed += OnKilled;
                _events.Damaged += OnDamaged;
                _events.Announcement += OnAnnouncement;
            }
        }

        void OnSettingsChanged(GameSettings s)
        {
            Input.ApplySettings(s);
            if (s.Vibration && !_lastVibration && _settings != null) _haptics.SettingSwitchedOn();
            _lastVibration = s.Vibration;
            if (_loc != null && _loc.Language != s.Language) _loc.SetLanguage(s.Language);
            RefreshAll();
        }

        void RefreshAll()
        {
            foreach (var s in _screens.Values) if (s.Visible) s.Refresh();
        }

        void OnMatchStarted(IMatchView m)
        {
            if (m.Request != null && m.Request.MenuDemo) return;
            Flow.Online = m.Role != NetRole.Offline;
            Screen<MatchHud>(ScreenId.Match)?.OnMatchStarted(m);
            Show(ScreenId.Match);
        }

        void OnMatchEnded(IMatchView m, int winner)
        {
            if (m.Request != null && (m.Request.MenuDemo || m.Request.Practice)) return;
            LastMatch = m;
            LastWinner = winner;
            Show(ScreenId.End);
        }

        void OnHit(HitEvent e)
        {
            var local = Services.TryGet<IUnitQuery>(out var q) ? q.LocalUnit : null;
            int li = local != null ? local.Index : -1;
            Screen<MatchHud>(ScreenId.Match)?.OnHit(e, li);
            _haptics.OnHit(e, li, Settings.Vibration);
        }

        void OnKilled(KillReport r) => Screen<MatchHud>(ScreenId.Match)?.OnKilled(r);
        void OnDamaged(DamageReport r) => Screen<MatchHud>(ScreenId.Match)?.OnDamaged(r);
        void OnAnnouncement(string key, int team) => ShowToast(key);

        void OnDestroy()
        {
            Services.Unregister<IUiBridge>(this);
            Services.Unregister<IInputSource>(Input);
            if (_settings != null) _settings.Changed -= OnSettingsChanged;
            if (_loc != null) _loc.LanguageChanged -= RefreshAll;
            if (_events != null)
            {
                _events.MatchStarted -= OnMatchStarted;
                _events.MatchEnded -= OnMatchEnded;
                _events.Hit -= OnHit;
                _events.Killed -= OnKilled;
                _events.Damaged -= OnDamaged;
                _events.Announcement -= OnAnnouncement;
            }
            Input?.Dispose();
        }
    }
}
