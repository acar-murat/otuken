using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Otuken.AI;
using Otuken.Core;
using Otuken.Gameplay;
using Otuken.Net;
using Otuken.Online;
using Otuken.Settings;
using Otuken.UI;
using Otuken.World;

namespace Otuken.App
{
    /// <summary>
    /// The composition root (ARCHITECTURE 3): builds every module once, registers one implementation per contract in
    /// <see cref="Services"/>, and runs the screen and match flow of SPEC 8.2.1: home → play page (hero and mode) →
    /// offline match against bots, or a LAN room as host or guest → end screen → back. The UI only raises intents;
    /// this class decides. Global time is never touched: pause holds the match runner, nothing else.
    /// </summary>
    public sealed class AppRoot : MonoBehaviour
    {
        const string LoadingKey = "loading";
        const float WorldTimeout = 20f;          // SPEC 8.2.3: start anyway after 20 s without a nav mesh

        public LaunchOptions Options { get; private set; }
        public AppFlow Flow { get; } = new AppFlow();
        public UiRoot Ui { get; private set; }
        public NetService Net { get; private set; }
        public SettingsHost SettingsHost { get; private set; }
        public MatchRunner Runner { get; private set; }
        public WorldService World { get; private set; }
        public OptionalModules.Report Modules { get; private set; }

        MatchEventHub _events;
        BotController _bots;
        ModelLibrary _models;
        OnlineRunner _online;
        Camera _camera;
        Coroutine _loading;
        MenuDemo _demo;
        bool _composed, _quitAfterMatch;

        // ---- composition --------------------------------------------------------------------------------------

        void Awake()
        {
            if (Services.TryGet<AppRoot>(out var other) && other != null && other != this)
            {
                Destroy(gameObject);             // a Boot scene object and the start-up hook both made one
                return;
            }
            Services.Register(this);
            DontDestroyOnLoad(gameObject);
            Options = LaunchOptions.FromEnvironment();
            Compose();
        }

        void Compose()
        {
            // Settings first: Net, UI and Gameplay read it while waking up.
            SettingsHost = Child<SettingsHost>("Settings");
            _events = AppServices.RegisterEvents();
            _bots = new BotController();
            AppServices.RegisterBots(_bots);
            var shelf = new GameObject("Model Shelf").transform;
            shelf.SetParent(transform, false);
            _models = new ModelLibrary(shelf);
            Services.Register<IModelLibrary>(_models);
            Modules = OptionalModules.Install(transform);   // Loc before UI, so the first screen has its text

            Net = Child<NetService>("Net");
            AppServices.RegisterNet(Net, Net, Net.Voice);

            _online = OnlineRunner.Create(transform);
            AppServices.RegisterOnline(_online.Account, _online.Stats);

            _camera = CreateCamera();
            Ui = Child<UiRoot>("UI");             // registers IUiBridge and IInputSource itself
            _demo = new MenuDemo(transform, _camera, Environment.TickCount);

            Ui.PlayRequested += OnPlayRequested;
            Ui.HeroChangeRequested += OnHeroChangeRequested;
            Ui.LeaveMatchRequested += LeaveMatch;
            Ui.QuitRequested += Quit;
            Net.MatchStarting += OnNetMatchStarting;
            _events.MatchEnded += OnMatchEnded;

            var missing = AppServices.MissingAtBoot();
            if (missing.Count > 0) Debug.LogError("[OTUKEN] app: not registered: " + string.Join(", ", missing));
            Debug.Log("[OTUKEN] app: composed (" + Modules + ")");
            _composed = true;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();     // Awake runs here, so its registrations exist on return
        }

        Camera CreateCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.07f, 0.08f);   // NIGHT behind the menus until a world exists
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 18f, -60f), Quaternion.Euler(14f, 0f, 0f));
            if (Services.TryGet<IAudioService>(out var audio)) audio.SetListener(cam.transform);
            return cam;
        }

        void Start()
        {
            if (!_composed) return;
            Ui.ShowScreen(ScreenId.Home);
            Music("menu");
            if (SettingsHost.Service != null && SettingsHost.Service.FirstLaunch)
                Ui.Screen<SettingsScreen>(ScreenId.Settings)?.OpenTab(SettingsTab.Game);   // SPEC 8.2.2
            if (Options.Autoplay)
                OnPlayRequested(Options.AutoplayRequest(SettingsHost.Service?.Current, ModeMaps.ModeOf));
            _quitAfterMatch = Options.QuitAfterMatch;
        }

        void OnDestroy()
        {
            if (!_composed) return;
            Ui.PlayRequested -= OnPlayRequested;
            Ui.HeroChangeRequested -= OnHeroChangeRequested;
            Ui.LeaveMatchRequested -= LeaveMatch;
            Ui.QuitRequested -= Quit;
            Net.MatchStarting -= OnNetMatchStarting;
            _events.MatchEnded -= OnMatchEnded;
            _demo?.TearDown();
            TearDownMatch();
            _models?.Dispose();
            Services.Unregister(this);
        }

        // ---- intents ------------------------------------------------------------------------------------------

        void OnPlayRequested(MatchRequest request)
        {
            if (request == null) return;
            if (Net.InRoom) { Ui.ShowToast("net_in_room"); return; }   // LAN matches start from the room (host START)
            request.Online = false;
            StartMatch(request, null, NetRole.Offline);
        }

        void OnNetMatchStarting(MatchRequest request, IReadOnlyList<SeatInfo> roster)
        {
            if (request == null) return;
            request.Online = true;
            // Copy the roster: the session reuses its list.
            StartMatch(request, new List<SeatInfo>(roster ?? Array.Empty<SeatInfo>()), Net.Role);
        }

        void OnHeroChangeRequested(string heroKey)
        {
            if (string.IsNullOrEmpty(heroKey)) return;
            var sim = Runner != null ? Runner.Sim : null;
            var local = sim?.LocalUnit;
            if (sim != null && local != null && sim.IsAuthority)
            {
                if (!sim.RequestHeroChange(local.Index, heroKey)) Ui.ShowToast("hero_taken");
            }
            else if (sim != null && !sim.IsAuthority)
                Ui.ShowToast("hero_change_host_only");     // TODO(Net): forward hero changes of LAN guests to the host
            SettingsHost.Service?.Change(s => s.Hero = heroKey);
        }

        void LeaveMatch()
        {
            if (!Flow.InMatch) return;
            bool lan = Flow.Online;
            if (lan && Net.IsHost) Net.ReturnToLobby();
            else if (lan) Net.Leave();
            TearDownMatch();
            Ui.ShowScreen(ScreenId.Home);
            if (lan && Net.InRoom) Ui.ShowScreen(ScreenId.Lobby);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- match lifecycle ------------------------------------------------------------------------------------

        void StartMatch(MatchRequest request, IReadOnlyList<SeatInfo> roster, NetRole role)
        {
            _demo?.TearDown();                    // the menu demo is fully gone before a real match builds
            TearDownMatch();
            if (request.Seed == 0) request.Seed = (Environment.TickCount & 0x7fffffff) | 1;
            Flow.BeginLoading(role);
            _loading = StartCoroutine(LoadMatch(request, roster, role));
        }

        /// <summary>
        /// Loading screen while the world builds (SPEC 8.2.3), then the runner starts held; the host releases it
        /// once its peers loaded (SPEC 11.4.2), offline and clients at once.
        /// </summary>
        IEnumerator LoadMatch(MatchRequest request, IReadOnlyList<SeatInfo> roster, NetRole role)
        {
            Ui.SetLoading(0f, LoadingKey);
            World = WorldService.Create(request.MapKey, request.Seed, transform);
            AppServices.RegisterWorld(World, World);
            float started = Time.realtimeSinceStartup;
            while (!World.IsReady && Time.realtimeSinceStartup - started < WorldTimeout)
            {
                Ui.SetLoading(World.BuildProgress * 0.95f, LoadingKey);
                yield return null;
            }
            if (!World.IsReady) Debug.LogWarning("[OTUKEN] app: nav mesh not ready after " + WorldTimeout + " s, starting anyway");
            Ui.SetLoading(1f, LoadingKey);
            if (_camera != null) _camera.clearFlags = CameraClearFlags.Skybox;

            _bots.Reset();
            var go = new GameObject("Match");
            go.transform.SetParent(transform, false);
            Runner = go.AddComponent<MatchRunner>();
            Runner.Hold = true;
            Runner.Begin(request, roster, role);     // raises MatchStarted: the UI switches to the HUD
            Flow.WorldReady();
            Net.ReportLoaded();
            Music("match");
            var missing = AppServices.MissingInMatch();
            if (missing.Count > 0) Debug.LogError("[OTUKEN] app: match without: " + string.Join(", ", missing));
            _loading = null;
        }

        void Update()
        {
            if (!_composed) return;
            _demo.Update(MenuDemoConfig.ShouldRun(Ui.Flow.Page, Flow.InMatch), Time.unscaledDeltaTime);
            if (!Flow.InMatch) return;
            if (Flow.LostHost(Net.Role))
            {
                TearDownMatch();
                Ui.ShowScreen(ScreenId.Home);
                Ui.ShowToast(NetLoc.HostLeft);
                return;
            }
            if (Runner == null || Runner.Sim == null) return;
            if (Flow.Phase == AppPhase.WaitingForPeers && Net.ReadyToSimulate) Flow.PeersReady();
            Runner.Hold = Flow.ShouldHold(Ui.SimulationPaused);
            if (Flow.ShouldTearDown(Ui.Flow.Page)) FinishEndedMatch();
        }

        void OnMatchEnded(IMatchView match, int winner)
        {
            if (Runner == null || !ReferenceEquals(match, Runner.Sim)) return;
            Flow.MatchEnded();
            Music(winner < 0 ? "match" : match.Units.LocalUnit != null && match.Units.LocalUnit.State.Team == winner ? "victory" : "defeat");
            var local = match.Units.LocalUnit;
            if (local != null && MatchStats.Counts(match.Request) && Services.TryGet<IStatsStore>(out var stats))
                stats.Record(MatchStats.For(match, local, winner));
            if (_quitAfterMatch) { Debug.Log("[OTUKEN] app: match over (winner " + winner + "), quitting"); Quit(); }
        }

        /// <summary>The player left the end screen: drop the match; a LAN host reopens its room for everyone.</summary>
        void FinishEndedMatch()
        {
            bool lan = Flow.Online;
            if (Flow.ReturnToLobbyAfterMatch) Net.ReturnToLobby();
            TearDownMatch();
            if (lan && Net.InRoom) Ui.ShowScreen(ScreenId.Lobby);
        }

        void TearDownMatch()
        {
            if (_loading != null) { StopCoroutine(_loading); _loading = null; }
            if (Runner != null)
            {
                Runner.End();
                Destroy(Runner.gameObject);
                Runner = null;
            }
            if (World != null)
            {
                AppServices.UnregisterWorld(World, World);
                Destroy(World.gameObject);
                World = null;
            }
            _bots?.Reset();
            if (Flow.InMatch)
            {
                Flow.BackToMenu();
                Music("menu");
            }
            if (_camera != null)   // the rig is unbound by Runner.End; park the camera for the menus
                _camera.clearFlags = CameraClearFlags.SolidColor;
            if (_camera != null)
                _camera.transform.SetPositionAndRotation(new Vector3(0f, 18f, -60f), Quaternion.Euler(14f, 0f, 0f));
        }

        static void Music(string state)
        {
            if (Services.TryGet<IAudioService>(out var audio)) audio.SetMusic(state);
        }
    }
}
