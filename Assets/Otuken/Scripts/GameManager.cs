using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Otuken
{
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (UnityEngine.Object.FindAnyObjectByType<GameManager>() != null) return;
            new GameObject("Otuken").AddComponent<GameManager>();
        }
    }

    public sealed class GameManager : MonoBehaviour
    {
        enum GameState { Menu, Playing, Paused, Ended }
        enum MenuTab { Home, Heroes, Play, Stats }
        enum ModalPanel { None, Settings, KeyBindings, TouchEditor, AvatarPicker, Story, Feedback, Lobby, HeroSwap, ModeHelp, Admin }
        enum AuthGateView { Main, EmailIn, EmailUp, EmailConfirm, EmailForgot, EmailResetCode }

        sealed class Stick { public int Id = -1; public Vector2 Origin, Cur; }
        struct FeedEntry { public string Text; public Color Col; public float Born; }
        struct HitArc { public Vector2 FromWorld; public float Frac, Left; }

        static readonly Vector3 DaisWorldPos = new Vector3(0f, 0f, -38f);

        GameState state = GameState.Menu;
        MenuTab menuTab = MenuTab.Home;
        ModalPanel panel = ModalPanel.None;
        AuthGateView gateView = AuthGateView.Main;
        int settingsTab; // 0 Game, 1 Video, 2 Audio, 3 Voice, 4 Controls, 5 Account

        World world;
        Match match;
        Fx fx;
        Showcase showcase;
        Camera cam;
        Light sun;
        Sfx sfx;
        VoiceLines voiceLines;
        NetManager net;
        VoiceChat voice;
        Accounts accounts;
        Tutorial tutorial;

        Hero chosenHero;
        string chosenMap = "otuken";
        int difficulty = 1;
        bool hideUi, offlineBypass, touchMode;
        string appVersion = "0.5.0";

        // Camera & look
        float lookYaw, lookPitch, shake, gameSpeed = 1f;
        bool cursorLocked;
        bool draggingHero;
        Vector2 lastMousePos;

        // Touch sticks & queued presses
        readonly Stick moveStick = new Stick();
        int lookTouchId = -1;
        Vector2 lookTouchPrev;
        bool fireTouchHeld, qJump, qAlt, qSkill, qSkill2, qUlt;
        string draggingLayoutBtn = "";

        // Match HUD feedback
        readonly List<FeedEntry> feed = new List<FeedEntry>();
        readonly List<HitArc> hitArcs = new List<HitArc>();
        readonly List<WorldMark> worldMarks = new List<WorldMark>();
        string bannerTitle = "", bannerSub = "", lastKiller = "", streakTitle = "";
        float bannerT = -10f, hitConfirmT = -10f, streakT = -10f;
        bool hitConfirmHead, hitConfirmKill;
        int curStreak, bestStreak;
        bool matchRecorded;

        // Form fields
        string emAddr = "", emPw = "", emPw2 = "", emCode = "", emLocalErr = "";
        string signupName = "";
        string fbText = "", fbStatus = "";
        int fbKind, fbRating = 5;
        string joinAddr = "127.0.0.1", roomPwd = "";
        string rebindingAction = "";

        // Autotest & perf
        bool autotest, autoEndLogged;
        float autoClock, autoQuitAfter, autoNextReport, fpsTimer, currentFps = 60f;
        int fpsFrames, errorCount;
        string lastError;

        static bool EnvFlag(string k) => Environment.GetEnvironmentVariable(k) == "1";
        static string EnvStr(string k) => Environment.GetEnvironmentVariable(k) ?? "";

        static bool AutotestRequested()
        {
            if (EnvFlag("OTUKEN_AUTOTEST")) return true;
            foreach (var a in Environment.GetCommandLineArgs())
                if (a == "-otukenAutotest" || a == "--autotest") return true;
            return false;
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errorCount++;
            lastError = message;
        }

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += OnLog;

            if (File.Exists("VERSION")) appVersion = File.ReadAllText("VERSION").Trim();
            Loc.Load();
            Settings.Load();
            Stats.Load();

            touchMode = Application.isMobilePlatform || EnvFlag("OTUKEN_TOUCH");
            autotest = AutotestRequested();
            if (float.TryParse(EnvStr("OTUKEN_QUIT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float q))
                autoQuitAfter = q;

            chosenMap = !string.IsNullOrEmpty(EnvStr("OTUKEN_MAP")) ? EnvStr("OTUKEN_MAP") : Settings.Map;
            Maps.Current = chosenMap;
            chosenHero = HeroDb.Find(!string.IsNullOrEmpty(EnvStr("OTUKEN_HERO")) ? EnvStr("OTUKEN_HERO") : Settings.LastHero);

            SetupCameraAndLight();
            sfx = new Sfx(gameObject);
            voiceLines = new VoiceLines();
            accounts = gameObject.AddComponent<Accounts>();
            signupName = Settings.PlayerName;

            net = new NetManager();
            net.OnStartMatch += (roster, mapKey) =>
            {
                chosenMap = mapKey;
                StartMatch(false, false, roster);
            };
            net.OnDisconnected += reason =>
            {
                if (state != GameState.Menu) LeaveToMenu();
                panel = ModalPanel.Lobby;
            };
            voice = new VoiceChat(gameObject, net);

            ApplyEnvUiSwitches();
            EnterMenu(true);
            Settings.Apply(sun, world, sfx);
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            net?.Leave();
            net?.Browse(false);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            sfx?.SetFocus(hasFocus);
        }

        void ApplyEnvUiSwitches()
        {
            string tab = EnvStr("OTUKEN_MENU_TAB");
            if (tab == "heroes") menuTab = MenuTab.Heroes;
            else if (tab == "play") menuTab = MenuTab.Play;
            else if (tab == "stats") menuTab = MenuTab.Stats;

            string pnl = EnvStr("OTUKEN_PANEL");
            if (pnl == "settings") panel = ModalPanel.Settings;
            else if (pnl == "story") panel = ModalPanel.Story;
            else if (pnl == "feedback") panel = ModalPanel.Feedback;
            else if (pnl == "lobby") panel = ModalPanel.Lobby;

            string stab = EnvStr("OTUKEN_SET_TAB");
            if (stab == "video") settingsTab = 1;
            else if (stab == "audio") settingsTab = 2;
            else if (stab == "voice") settingsTab = 3;
            else if (stab == "controls") settingsTab = 4;
            else if (stab == "account") settingsTab = 5;
        }

        void SetupCameraAndLight()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var cgo = new GameObject("MainCamera") { tag = "MainCamera" };
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
            }
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 380f;
            cam.fieldOfView = 68f;

            var existingLight = FindAnyObjectByType<Light>();
            if (existingLight != null && existingLight.type == LightType.Directional)
                sun = existingLight;
            else
            {
                var lgo = new GameObject("DirectionalLight");
                sun = lgo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        }

        void ApplyEnvironment(bool menuDusk)
        {
            if (menuDusk)
            {
                // Commit bbcb899: home screen has one flat night colour behind the scene, no lighter sky strip
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Ui.Night;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.16f, 0.20f, 0.24f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Ui.Night;
                RenderSettings.fogStartDistance = 28f;
                RenderSettings.fogEndDistance = 120f;
                if (sun != null)
                {
                    sun.color = new Color(0.52f, 0.62f, 0.78f);
                    sun.intensity = 0.55f;
                }
                Look.SetMood(true, sun != null ? sun.color : Color.white);
            }
            else
            {
                var map = Maps.GetMap();
                Color sky = Color.Lerp(map.Sun, new Color(0.45f, 0.68f, 0.88f), 0.55f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = sky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.48f, 0.50f, 0.54f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = sky;
                RenderSettings.fogStartDistance = 75f;
                RenderSettings.fogEndDistance = 230f;
                if (sun != null)
                {
                    sun.color = map.Sun;
                    sun.intensity = 1.25f;
                }
                Look.SetMood(false, map.Sun);
            }
        }

        void EnterMenu(bool firstLoad = false)
        {
            SetGameSpeed(1f);
            UnlockCursor();
            DestroyActiveMatch();

            state = GameState.Menu;
            Maps.Current = "otuken";
            world = World.Build(transform);
            fx = new Fx(world.Root);

            float daisY = Steppe.Height(DaisWorldPos.x, DaisWorldPos.z);
            showcase = new Showcase(world.Root, new Vector3(DaisWorldPos.x, daisY, DaisWorldPos.z));
            showcase.SetHero(chosenHero, !firstLoad);

            // Lighter 2v2 background demo match (#53)
            match = new Match();
            match.Setup(world.Root, world, fx, true, chosenHero, 1);

            ApplyEnvironment(true);
            sfx.SetMenuMusic(true);
        }

        void StartMatch(bool practice = false, bool fromAdminRestart = false, List<NetPlayerInfo> netRoster = null)
        {
            UnlockCursor();
            bool keepGod = fromAdminRestart && match != null && match.CheatGod;
            bool keepCd = fromAdminRestart && match != null && match.CheatCd;
            bool keepUlt = fromAdminRestart && match != null && match.CheatUlt;

            DestroyActiveMatch();
            panel = ModalPanel.None;
            state = GameState.Playing;
            Maps.Current = practice ? "otuken" : chosenMap;
            if (!practice) { Settings.Map = chosenMap; Settings.LastHero = chosenHero.Key; Settings.Save(); }

            world = World.Build(transform);
            fx = new Fx(world.Root);
            match = new Match
            {
                Practice = practice,
                Replica = net.Active && !net.IsHost,
                CheatGod = keepGod, CheatCd = keepCd, CheatUlt = keepUlt
            };
            match.Setup(world.Root, world, fx, false, chosenHero, difficulty, netRoster);
            WireMatchSignals(match);

            tutorial = null;
            if (practice)
            {
                tutorial = new Tutorial();
                lookYaw = match.Player != null ? match.Player.Ang : 0f;
                lookPitch = 0f;
                tutorial.Begin(match, lookYaw);
            }
            else if (match.Player != null)
            {
                lookYaw = match.Player.Ang;
                lookPitch = 0f;
                match.Player.SetFirstPerson(!Settings.ThirdPerson);
                if (!Settings.ModesSeen.Contains(match.Mode) && !autotest && !net.Active)
                {
                    Settings.ModesSeen.Add(match.Mode);
                    Settings.Save();
                    panel = ModalPanel.ModeHelp;
                }
            }

            feed.Clear();
            hitArcs.Clear();
            curStreak = bestStreak = 0;
            matchRecorded = false;
            bannerT = Time.time;
            bannerTitle = match.Mode == "ctf" ? Loc.T("start_ctf")
                        : match.Mode == "escort" ? Loc.T("start_escort_a")
                        : match.Mode == "deathmatch" ? Loc.T("start_dm")
                        : match.Mode == "ffa" ? Loc.T("start_ffa")
                        : Loc.T("start_title");
            bannerSub = match.Mode == "escort" ? Loc.T("start_escort_sub") : Loc.T("start_sub");

            ApplyEnvironment(false);
            Settings.Apply(sun, world, sfx);
            sfx.SetMenuMusic(false);
            sfx.Play("horn");
            if (!touchMode && panel == ModalPanel.None && !autotest) LockCursor();
        }

        void WireMatchSignals(Match m)
        {
            m.OnSound = clip => sfx.Play(clip);
            m.OnLine = (u, ev) => voiceLines.Say(u, ev, m.Player, m.Time);
            m.OnShake = amt => shake = Mathf.Max(shake, amt);
            m.OnBanner = (title, sub) => { bannerTitle = title; bannerSub = sub; bannerT = Time.time; };
            m.OnFeed = (txt, team) => PushFeed(txt, HeroDb.TeamColor[Mathf.Clamp(team, 0, HeroDb.TeamColor.Length - 1)]);
            m.OnHurtFrom = (from, frac) => hitArcs.Add(new HitArc { FromWorld = from, Frac = Mathf.Clamp(frac, 0.15f, 1f), Left = 1.1f });
            m.OnHitConfirm = (head, killed) =>
            {
                hitConfirmT = Time.time;
                hitConfirmHead = head;
                hitConfirmKill = killed;
                tutorial?.OnHit();
            };
            m.OnAssist = (victimHero, victimName) =>
            {
                streakTitle = Loc.T("tk_assist") + "  " + victimName;
                streakT = Time.time;
            };
            m.OnKillFeed = (kHero, kTeam, vHero, vTeam, byPl, ofPl, kName, vName) =>
            {
                Color c = HeroDb.TeamColor[Mathf.Clamp(kTeam, 0, HeroDb.TeamColor.Length - 1)];
                PushFeed(Loc.Tf("feed_kill", $"{kName} ({kHero})", $"{vName} ({vHero})"), c);
                if (byPl)
                {
                    curStreak++;
                    bestStreak = Mathf.Max(bestStreak, curStreak);
                    string[] multis = Loc.T("tk_multi").Split('|');
                    string tag = curStreak >= 2 ? multis[Mathf.Min(curStreak - 2, multis.Length - 1)] : Loc.T("tk_you");
                    streakTitle = $"{tag}  ·  {vName}";
                    streakT = Time.time;
                }
                if (ofPl)
                {
                    curStreak = 0;
                    lastKiller = $"{kName} ({kHero})";
                }
            };
            m.OnEnded = winTeam =>
            {
                state = GameState.Ended;
                SetGameSpeed(1f);
                UnlockCursor();
                bool won = m.Player != null && winTeam == m.Player.Team;
                sfx.Play(winTeam < 0 ? "gong" : (won ? "win" : "lose"));
                if (!matchRecorded && !m.Demo && !m.Practice && m.Player != null)
                {
                    matchRecorded = true;
                    int res = winTeam < 0 ? 0 : (won ? 1 : -1);
                    Stats.Record(m.Player.Hero.Key, m.Mode, res, m.Player.Kills, m.Player.Deaths, m.Player.Assists,
                        m.Player.Dealt, m.Player.Healed, bestStreak, m.Time);
                }
            };
        }

        void PushFeed(string text, Color col)
        {
            feed.Add(new FeedEntry { Text = text, Col = col, Born = Time.time });
            if (feed.Count > 6) feed.RemoveAt(0);
        }

        void LeaveToMenu()
        {
            if (net.Active) net.Leave();
            panel = ModalPanel.None;
            EnterMenu(false);
        }

        void DestroyActiveMatch()
        {
            match?.Destroy(); match = null;
            world?.Destroy(); world = null;
            showcase = null;
            fx = null;
        }

        void SetGameSpeed(float s)
        {
            gameSpeed = s;
            Time.timeScale = s;
        }

        static bool AdminAllowed() => Accounts.HasRole("developer");

        bool NeedsAuthGate()
        {
            if (autotest || offlineBypass || !Backend.Configured) return false;
            if (!Accounts.SignedIn) return true;
            if (accounts != null && accounts.NewPlayer) return true;
            return false;
        }

        void LockCursor()
        {
            if (touchMode || Application.isBatchMode) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            cursorLocked = true;
        }

        void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            cursorLocked = false;
        }

        // ------------------------------------------------------------------ Update Loop

        void Update()
        {
            float udt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            float dt = Mathf.Min(0.1f, Time.deltaTime);

            fpsTimer += udt; fpsFrames++;
            if (fpsTimer >= 0.5f) { currentFps = fpsFrames / fpsTimer; fpsFrames = 0; fpsTimer = 0f; }

            Controls.Poll();
            if (Controls.Touches.Count > 0) touchMode = true;

            net.Poll(udt, match);
            voice.PttDown = state == GameState.Playing && Controls.ActionHeld("talk");
            voice.Tick(udt, match);
            voiceLines.Tick(udt);

            if (autotest) AutoTick(udt);

            // Key rebinding capture (#60)
            if (panel == ModalPanel.KeyBindings && !string.IsNullOrEmpty(rebindingAction))
            {
                if (Controls.KeyDown(KeyCode.Escape)) rebindingAction = "";
                else
                {
                    KeyCode pressed = Controls.AnyKeyPressed();
                    if (pressed != KeyCode.None)
                    {
                        Settings.Keys[rebindingAction] = pressed;
                        Settings.Save();
                        rebindingAction = "";
                        sfx.Play("tap");
                    }
                }
                return;
            }

            // F9 Admin / Test menu toggle (#59, #60)
            if ((state == GameState.Playing || state == GameState.Paused) && AdminAllowed() && Controls.AdminPressed)
            {
                if (panel == ModalPanel.Admin)
                {
                    panel = ModalPanel.None;
                    state = GameState.Playing;
                    if (!touchMode) LockCursor();
                }
                else
                {
                    panel = ModalPanel.Admin;
                    state = GameState.Paused;
                    UnlockCursor();
                }
                sfx.Play("tap");
            }

            if (state == GameState.Menu)
            {
                UpdateMenu(dt, udt);
            }
            else if (state == GameState.Playing)
            {
                UpdatePlaying(dt, udt);
            }
            else if (state == GameState.Paused)
            {
                if (Controls.PausePressed)
                {
                    if (panel != ModalPanel.None) panel = ModalPanel.None;
                    else { state = GameState.Playing; if (!touchMode) LockCursor(); }
                }
                UpdateMatchCamera(0f);
            }
            else if (state == GameState.Ended)
            {
                match?.TickVisuals(dt, cam);
                UpdateMatchCamera(dt);
            }
        }

        void AutoTick(float udt)
        {
            autoClock += udt;
            if (autoQuitAfter > 0f && autoClock >= autoQuitAfter)
            {
                Debug.Log($"[OTUKEN] autotest quit at t={autoClock:0.0}s errors={errorCount}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }

            if (state == GameState.Menu && autoClock > 4.0f)
            {
                string switchMap = EnvStr("OTUKEN_SWITCH_MAP");
                if (!string.IsNullOrEmpty(switchMap)) chosenMap = switchMap;
                StartMatch(false);
                if (match?.Player != null)
                {
                    match.Player.Ai = new BotState { Strafe = 1f };
                    Debug.Log($"[OTUKEN] autotest: match started on {Maps.Current} ({match.Mode}) as {chosenHero.Name}");
                }
            }

            if (autoClock >= autoNextReport)
            {
                autoNextReport = autoClock + 5f;
                string info = "";
                if (match != null && !match.Demo)
                {
                    int alive = 0, kills = 0;
                    foreach (var u in match.Units) { if (u.Alive) alive++; kills += u.Kills; }
                    info = $" map={Maps.Current} mode={match.Mode} score={match.Score[0]:0}/{match.Score[1]:0} alive={alive}/{match.Units.Count} kills={kills}";
                    if (match.Player != null)
                        info += $" player={match.Player.Hero.Name} hp={match.Player.Total:0} pos=({match.Player.Pos2.x:0.0},{match.Player.Pos2.y:0.0})";
                }
                Debug.Log($"[OTUKEN] t={autoClock:0}s state={state} fps={currentFps:0} errors={errorCount}{info}" + (lastError != null ? " lastError=" + lastError : ""));
            }

            if (state == GameState.Ended && !autoEndLogged)
            {
                autoEndLogged = true;
                Debug.Log($"[OTUKEN] autotest: match ended, winner={match.Winner}");
            }
        }

        void UpdateMenu(float dt, float udt)
        {
            net.Browse(panel == ModalPanel.Lobby && !net.Active);

            if (match != null && match.Demo)
            {
                match.Step(dt, default, cam);
                if (match.Over)
                {
                    match.Destroy();
                    match = new Match();
                    match.Setup(world.Root, world, fx, true, chosenHero, 1);
                }
            }

            showcase?.Tick(udt, Time.unscaledTime);

            if (!NeedsAuthGate() && panel == ModalPanel.None)
            {
                if (Controls.ActionDown("hero") && menuTab == MenuTab.Home) hideUi = !hideUi;
                if (Controls.EnterPressed && (menuTab == MenuTab.Home || menuTab == MenuTab.Play))
                {
                    sfx.Play("tap");
                    StartMatch(false);
                    return;
                }

                // Drag hero to rotate & wheel/pinch to zoom on Home and Heroes tabs
                if (menuTab == MenuTab.Home || menuTab == MenuTab.Heroes)
                {
                    float scroll = Controls.ScrollDelta + Controls.PinchDelta;
                    if (Mathf.Abs(scroll) > 0.0001f) showcase?.AdjustZoom(scroll);

                    Vector2 mp = Controls.MousePos;
                    if (Controls.MouseClicked)
                    {
                        Vector2 vp = Ui.FromScreen(mp);
                        if (vp.y > 70f && vp.y < Ui.VH - 120f && vp.x > Ui.VW * 0.25f && vp.x < Ui.VW * 0.75f)
                        {
                            draggingHero = true;
                            lastMousePos = mp;
                        }
                    }
                    if (!Controls.MouseHeld) draggingHero = false;
                    if (draggingHero)
                    {
                        float dx = mp.x - lastMousePos.x;
                        lastMousePos = mp;
                        showcase?.DragRotate(-dx * 0.45f);
                    }
                }
            }

            // Eye-level camera facing the hero on the Sun Dais (closer on HEROES tab)
            if (showcase != null && cam != null)
            {
                float baseDist = (menuTab == MenuTab.Heroes ? 2.65f : 3.55f) * showcase.Zoom;
                float eyeY = menuTab == MenuTab.Heroes ? 1.48f : 1.42f;
                Vector3 dais = showcase.Root.position;
                Vector3 wantPos = dais + new Vector3(0f, eyeY, -baseDist);
                Vector3 lookAt = dais + new Vector3(menuTab == MenuTab.Heroes ? 0.35f : 0f, 1.28f, 0f);
                cam.transform.position = Vector3.Lerp(cam.transform.position, wantPos, 1f - Mathf.Exp(-udt * 10f));
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(lookAt - cam.transform.position, Vector3.up), 1f - Mathf.Exp(-udt * 10f));
            }
        }

        void UpdatePlaying(float dt, float udt)
        {
            if (match == null) return;

            for (int i = hitArcs.Count - 1; i >= 0; i--)
            {
                var a = hitArcs[i];
                a.Left -= udt;
                if (a.Left <= 0f) hitArcs.RemoveAt(i); else hitArcs[i] = a;
            }

            if (Controls.PausePressed)
            {
                if (panel != ModalPanel.None)
                {
                    panel = ModalPanel.None;
                    if (!touchMode) LockCursor();
                }
                else
                {
                    state = GameState.Paused;
                    UnlockCursor();
                    sfx.Play("tap");
                    return;
                }
            }

            // Instant in-spawn or dead hero swap with H (#20)
            if (panel == ModalPanel.None && !net.Active && Controls.ActionDown("hero") && match.Player != null && (!match.Player.Alive || match.InSpawn(match.Player)))
            {
                panel = ModalPanel.HeroSwap;
                UnlockCursor();
                sfx.Play("tap");
            }

            PlayerInput inp = GatherPlayerInput(udt);
            if (net.Active && net.Role == NetManager.RoleKind.Client)
                net.SendInput(inp);

            // Cap physics step subdivision so slow frames cannot spiral (#52)
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / (1f / 60f)), 1, 4);
            float subDt = dt / steps;
            for (int s = 0; s < steps; s++)
            {
                match.Step(subDt, inp, cam);
                inp.Jump = inp.Alt = inp.Skill = inp.Skill2 = inp.Ult = false;
            }

            if (match.HeroChanged && match.Player != null)
            {
                match.HeroChanged = false;
                match.Player.SetFirstPerson(!Settings.ThirdPerson);
            }

            tutorial?.Update(match, lookYaw, dt);
            UpdateMatchCamera(udt);
        }

        PlayerInput GatherPlayerInput(float udt)
        {
            var inp = new PlayerInput();
            if (panel != ModalPanel.None) return inp;

            if (touchMode)
            {
                PollTouchGameplay(udt, ref inp);
                Vector2 gyro = Controls.GyroDelta(udt);
                lookYaw -= gyro.x * udt;
                lookPitch = Mathf.Clamp(lookPitch + gyro.y * udt, -1.25f, 1.25f);
            }
            else
            {
                if (!cursorLocked && Controls.MouseClicked) LockCursor();
                if (cursorLocked)
                {
                    Vector2 md = Controls.MouseDelta * (0.014f * Settings.Sensitivity);
                    lookYaw -= md.x;
                    float dy = Settings.InvertY ? -md.y : md.y;
                    lookPitch = Mathf.Clamp(lookPitch + dy, -1.30f, 1.30f);
                }
                inp.Move = Controls.KeyMove();
                inp.Jump = Controls.ActionDown("jump");
                inp.Fire = cursorLocked && Controls.MouseHeld;
                inp.Alt = cursorLocked && Controls.RightMouseClicked;
                inp.Skill = Controls.ActionDown("skill");
                inp.Skill2 = Controls.ActionDown("skill2");
                inp.Ult = Controls.ActionDown("ult");
            }

            inp.Jump |= qJump; inp.Alt |= qAlt; inp.Skill |= qSkill; inp.Skill2 |= qSkill2; inp.Ult |= qUlt;
            qJump = qAlt = qSkill = qSkill2 = qUlt = false;
            inp.Yaw = lookYaw;
            inp.Pitch = lookPitch;
            inp.HasAngles = true;
            return inp;
        }

        void PollTouchGameplay(float udt, ref PlayerInput inp)
        {
            Ui.Layout();
            bool sawMove = false, sawLook = false;
            fireTouchHeld = false;

            var fireRect = TouchBtnRect("fire");
            for (int i = 0; i < Controls.Touches.Count; i++)
            {
                var t = Controls.Touches[i];
                Vector2 vp = Ui.FromScreen(t.Pos);

                if (fireRect.Contains(vp))
                {
                    fireTouchHeld = true;
                    lookYaw -= t.Delta.x * 0.005f * Settings.Sensitivity;
                    lookPitch = Mathf.Clamp(lookPitch + t.Delta.y * 0.005f * Settings.Sensitivity * (Settings.InvertY ? -1f : 1f), -1.25f, 1.25f);
                    continue;
                }

                if (t.Id == moveStick.Id || (moveStick.Id < 0 && vp.x < Ui.VW * 0.45f && vp.y > 110f))
                {
                    if (moveStick.Id < 0) { moveStick.Id = t.Id; moveStick.Origin = vp; }
                    moveStick.Cur = vp;
                    sawMove = true;
                }
                else if (t.Id == lookTouchId || (lookTouchId < 0 && vp.x >= Ui.VW * 0.45f && vp.y > 90f))
                {
                    if (lookTouchId < 0) { lookTouchId = t.Id; lookTouchPrev = t.Pos; }
                    Vector2 d = t.Pos - lookTouchPrev;
                    lookTouchPrev = t.Pos;
                    lookYaw -= d.x * 0.0055f * Settings.Sensitivity;
                    lookPitch = Mathf.Clamp(lookPitch + d.y * 0.0055f * Settings.Sensitivity * (Settings.InvertY ? -1f : 1f), -1.25f, 1.25f);
                    sawLook = true;
                }
            }

            if (!sawMove) moveStick.Id = -1;
            if (!sawLook) lookTouchId = -1;

            if (moveStick.Id >= 0)
            {
                Vector2 delta = (moveStick.Cur - moveStick.Origin) / 56f;
                inp.Move = new Vector2(delta.x, -delta.y);
                if (inp.Move.sqrMagnitude > 1f) inp.Move.Normalize();
            }
            inp.Fire = fireTouchHeld;
        }

        void UpdateMatchCamera(float udt)
        {
            if (cam == null || match == null) return;
            Unit target = match.Player;
            if (target == null && match.Units.Count > 0) target = match.Units[0];
            if (target == null) return;

            // If swallowed by Tepegöz, camera follows the giant from outside so you see who swallowed you
            Unit giant = target.ValUnit("swallowed");
            Unit viewUnit = (giant != null && giant.Alive) ? giant : target;

            shake = Mathf.MoveTowards(shake, 0f, udt * 2.2f);
            Vector3 shakeOff = shake > 0.001f ? UnityEngine.Random.insideUnitSphere * (shake * 0.25f) : Vector3.zero;

            float cy = Mathf.Cos(lookPitch);
            Vector3 aim = new Vector3(Mathf.Cos(lookYaw) * cy, Mathf.Sin(lookPitch), Mathf.Sin(lookYaw) * cy).normalized;
            Vector3 right = new Vector3(Mathf.Sin(lookYaw), 0f, -Mathf.Cos(lookYaw));

            if (!Settings.ThirdPerson && giant == null && viewUnit.Alive)
            {
                cam.transform.position = viewUnit.Eye + shakeOff;
                cam.transform.rotation = Quaternion.LookRotation(aim, Vector3.up);
            }
            else
            {
                float backDist = giant != null ? 5.2f : 3.85f;
                Vector3 pivot = viewUnit.transform.position + new Vector3(0f, 1.55f, 0f) + right * 0.55f;
                Vector3 desired = pivot - aim * backDist;
                if (world != null && world.RayWorld(pivot, desired, out var hit))
                    desired = pivot - aim * Mathf.Max(0.6f, hit.distance - 0.25f);
                float gy = Steppe.Height(desired.x, desired.z) + 0.35f;
                if (desired.y < gy) desired.y = gy;

                cam.transform.position = desired + shakeOff;
                cam.transform.rotation = Quaternion.LookRotation(aim, Vector3.up);
            }
        }

        // ------------------------------------------------------------------ Immediate-mode UI (OnGUI)

        void OnGUI()
        {
            Ui.Begin();

            if (state == GameState.Menu && NeedsAuthGate())
            {
                DrawAuthGate();
                DrawPerfOverlay();
                return;
            }

            if (state == GameState.Menu)
                DrawMenuScreens();
            else if (state == GameState.Playing || state == GameState.Paused)
                DrawMatchHud();
            else if (state == GameState.Ended)
                DrawEndScreen();

            if (state == GameState.Paused && panel == ModalPanel.None)
                DrawPauseMenu();

            DrawModalPanel();
            DrawPerfOverlay();
        }

        // ------------------------------------------------------------------ Auth Gate (Login / Sign-up / Email)

        void DrawAuthGate()
        {
            float cardW = 430f, cardH = 490f;
            float cardX = Mathf.Max(Ui.Safe.x + 36f, Ui.VW * 0.12f);
            float cardY = (Ui.VH - cardH) * 0.5f;
            Rect card = new Rect(cardX, cardY, cardW, cardH);

            Ui.DrawNightSteppeBackdrop(card.xMax);
            Ui.Panel(card, new Color(0.04f, 0.09f, 0.10f, 0.96f), Ui.Hairline);

            Ui.Title(new Rect(card.x + 28f, card.y + 20f, card.width - 56f, 40f), "ÖTÜKEN", 34, Ui.Gold);
            Ui.Text(new Rect(card.x + 28f, card.y + 58f, card.width - 56f, 22f), Loc.T("login_tag"), 13, Ui.Ash);

            // Language toggle top-right
            if (Ui.Button(new Rect(Ui.Safe.xMax - 120f, Ui.Safe.y + 14f, 106f, 34f), Loc.T("lang_button"), false, 15))
            {
                sfx.Play("tap");
                Loc.Toggle();
            }

            float x = card.x + 28f, w = card.width - 56f, y = card.y + 92f;

            // Choose username & avatar after first sign-in
            if (Accounts.SignedIn && accounts.NewPlayer)
            {
                Ui.Title(new Rect(x, y, w, 28f), Loc.T("signup_title"), 22, Ui.Bone);
                y += 32f;
                Ui.Text(new Rect(x, y, w, 36f), Loc.T("signup_intro"), 13, Ui.Ash, TextAnchor.UpperLeft, false, true);
                y += 42f;

                Avatars.Draw(new Rect(x, y, 56f, 56f), Settings.Avatar, Ui.Gold);
                if (Ui.Button(new Rect(x + 72f, y + 10f, 170f, 36f), Loc.T("avatar_pick"), false, 15))
                    panel = ModalPanel.AvatarPicker;
                y += 72f;

                signupName = Ui.Field(new Rect(x, y, w, 38f), signupName, false, 20);
                y += 50f;

                if (!string.IsNullOrEmpty(accounts.Status))
                {
                    Ui.Text(new Rect(x, y, w, 34f), accounts.Status, 13, Ui.Crimson, TextAnchor.UpperLeft, false, true);
                    y += 38f;
                }

                if (!accounts.Busy && Ui.Button(new Rect(x, y, w, 46f), Loc.T("signup_go"), true, 20))
                {
                    sfx.Play("tap");
                    accounts.ClaimName(signupName);
                }
                if (panel == ModalPanel.AvatarPicker) DrawAvatarPickerModal();
                return;
            }

            if (gateView == AuthGateView.Main)
            {
                Ui.Title(new Rect(x, y, w, 28f), Loc.T("login_title"), 22, Ui.Bone);
                y += 40f;

                if (accounts.Busy)
                {
                    Ui.Text(new Rect(x, y + 20f, w, 30f), Loc.T("login_wait"), 16, Ui.Turquoise, TextAnchor.MiddleCenter, true);
                    if (Ui.Button(new Rect(x, y + 70f, w, 40f), Loc.T("login_cancel"))) accounts.Cancel();
                }
                else
                {
                    if (Ui.Button(new Rect(x, y, w, 44f), Loc.T("login_google"), true, 18))
                    {
                        sfx.Play("tap");
                        accounts.SignInOAuth("google");
                    }
                    y += 54f;
                    Ui.Button(new Rect(x, y, w, 42f), Loc.T("login_apple") + "  (" + Loc.T("login_soon") + ")", false, 16);
                    y += 52f;
                    Ui.Text(new Rect(x, y, w, 20f), "—  " + Loc.T("login_or") + "  —", 13, Ui.Ash, TextAnchor.MiddleCenter);
                    y += 28f;
                    if (Ui.Button(new Rect(x, y, w, 42f), Loc.T("login_email"), false, 17))
                    {
                        sfx.Play("tap");
                        emLocalErr = "";
                        gateView = AuthGateView.EmailIn;
                    }
                    y += 52f;
                    if (Ui.Button(new Rect(x, y, w, 36f), Loc.T("login_offline"), false, 15))
                    {
                        sfx.Play("tap");
                        offlineBypass = true;
                    }
                }

                if (!string.IsNullOrEmpty(accounts.Status))
                    Ui.Text(new Rect(x, card.yMax - 84f, w, 36f), accounts.Status, 13, Ui.Turquoise, TextAnchor.MiddleCenter, false, true);
                Ui.Text(new Rect(x, card.yMax - 42f, w, 32f), Loc.T("login_legal"), 11, Ui.Ash, TextAnchor.MiddleCenter, false, true);
            }
            else if (gateView == AuthGateView.EmailIn || gateView == AuthGateView.EmailUp)
            {
                bool isUp = gateView == AuthGateView.EmailUp;
                if (Ui.Button(new Rect(x, y, 100f, 30f), Loc.T("em_back"), false, 14)) gateView = AuthGateView.Main;
                if (Ui.Button(new Rect(x + 114f, y, 120f, 30f), Loc.T("em_tab_in"), false, 14, !isUp)) gateView = AuthGateView.EmailIn;
                if (Ui.Button(new Rect(x + 242f, y, 120f, 30f), Loc.T("em_tab_up"), false, 14, isUp)) gateView = AuthGateView.EmailUp;
                y += 42f;

                Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_email"), 13, Ui.Ash); y += 20f;
                emAddr = Ui.Field(new Rect(x, y, w, 34f), emAddr); y += 42f;

                Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_pw"), 13, Ui.Ash); y += 20f;
                emPw = Ui.Field(new Rect(x, y, w, 34f), emPw, true); y += 42f;

                if (isUp)
                {
                    Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_pw2"), 13, Ui.Ash); y += 20f;
                    emPw2 = Ui.Field(new Rect(x, y, w, 34f), emPw2, true); y += 42f;
                }

                string err = !string.IsNullOrEmpty(emLocalErr) ? emLocalErr : accounts.Status;
                if (!string.IsNullOrEmpty(err))
                {
                    Ui.Text(new Rect(x, y, w, 32f), err, 12, Ui.Crimson, TextAnchor.UpperLeft, false, true);
                    y += 34f;
                }

                if (Ui.Button(new Rect(x, y, w, 42f), Loc.T(isUp ? "em_go_up" : "em_go_in"), true, 18))
                {
                    sfx.Play("tap");
                    emLocalErr = "";
                    if (emPw.Length < 8) emLocalErr = Loc.T("em_pw_short");
                    else if (isUp && emPw != emPw2) emLocalErr = Loc.T("em_pw_differ");
                    else if (isUp) { accounts.EmailSignUp(emAddr, emPw); gateView = AuthGateView.EmailConfirm; }
                    else accounts.EmailSignIn(emAddr, emPw);
                }
                if (!isUp && Ui.Button(new Rect(x, y + 50f, w, 30f), Loc.T("em_forgot"), false, 13))
                    gateView = AuthGateView.EmailForgot;
            }
            else if (gateView == AuthGateView.EmailConfirm)
            {
                if (Ui.Button(new Rect(x, y, 100f, 30f), Loc.T("em_back"), false, 14)) gateView = AuthGateView.EmailIn;
                y += 38f;
                Ui.Title(new Rect(x, y, w, 26f), Loc.T("em_check_title"), 20, Ui.Gold); y += 30f;
                Ui.Text(new Rect(x, y, w, 54f), Loc.T("em_check_how"), 13, Ui.Bone, TextAnchor.UpperLeft, false, true); y += 58f;

                if (Ui.Button(new Rect(x, y, w, 42f), Loc.T("em_confirmed"), true, 17))
                    accounts.ConfirmedSignIn();
                y += 52f;

                Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_code"), 13, Ui.Ash); y += 20f;
                emCode = Ui.Field(new Rect(x, y, w - 120f, 36f), emCode, false, 10);
                if (Ui.Button(new Rect(x + w - 110f, y, 110f, 36f), Loc.T("em_verify"), false, 15))
                    accounts.EmailVerify(emCode, "email");
                y += 46f;

                if (Ui.Button(new Rect(x, y, w, 32f), Loc.T("em_resend"), false, 14))
                    accounts.EmailResend();
                if (!string.IsNullOrEmpty(accounts.Status))
                    Ui.Text(new Rect(x, y + 38f, w, 32f), accounts.Status, 12, Ui.Crimson, TextAnchor.UpperLeft, false, true);
            }
            else if (gateView == AuthGateView.EmailForgot || gateView == AuthGateView.EmailResetCode)
            {
                if (Ui.Button(new Rect(x, y, 100f, 30f), Loc.T("em_back"), false, 14)) gateView = AuthGateView.EmailIn;
                y += 38f;
                Ui.Title(new Rect(x, y, w, 26f), Loc.T("em_reset_title"), 20, Ui.Gold); y += 32f;

                if (gateView == AuthGateView.EmailForgot)
                {
                    Ui.Text(new Rect(x, y, w, 36f), Loc.T("em_reset_how"), 13, Ui.Ash, TextAnchor.UpperLeft, false, true); y += 40f;
                    emAddr = Ui.Field(new Rect(x, y, w, 36f), emAddr); y += 46f;
                    if (Ui.Button(new Rect(x, y, w, 42f), Loc.T("em_send_code"), true, 17))
                    {
                        accounts.EmailForgot(emAddr);
                        gateView = AuthGateView.EmailResetCode;
                    }
                }
                else
                {
                    Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_code"), 13, Ui.Ash); y += 20f;
                    emCode = Ui.Field(new Rect(x, y, w, 34f), emCode, false, 10); y += 42f;
                    Ui.Text(new Rect(x, y, w, 18f), Loc.T("em_new_pw"), 13, Ui.Ash); y += 20f;
                    emPw = Ui.Field(new Rect(x, y, w, 34f), emPw, true); y += 46f;
                    if (Ui.Button(new Rect(x, y, w, 42f), Loc.T("em_set_pw"), true, 17))
                        accounts.EmailVerify(emCode, "recovery", emPw);
                }
                if (!string.IsNullOrEmpty(accounts.Status))
                    Ui.Text(new Rect(x, y + 50f, w, 34f), accounts.Status, 12, Ui.Crimson, TextAnchor.UpperLeft, false, true);
            }
        }

        // ------------------------------------------------------------------ Top Bar & Menu Tabs

        void DrawMenuScreens()
        {
            if (hideUi)
            {
                Ui.Text(new Rect(Ui.Safe.x + 16f, Ui.Safe.yMax - 28f, 240f, 22f), Loc.T("show_hint"), 13, Ui.Ash);
                return;
            }

            // Opaque painted night-steppe backdrop on Play and Statistics tabs
            if (menuTab == MenuTab.Play || menuTab == MenuTab.Stats)
                Ui.DrawNightSteppeBackdrop(Ui.VW);

            DrawTopBar();

            switch (menuTab)
            {
                case MenuTab.Home: DrawHomeTab(); break;
                case MenuTab.Heroes: DrawHeroesTab(); break;
                case MenuTab.Play: DrawPlayTab(); break;
                case MenuTab.Stats: DrawStatsTab(); break;
            }
        }

        void DrawTopBar()
        {
            float h = touchMode ? 58f : 50f;
            Rect bar = new Rect(0f, Ui.Safe.y, Ui.VW, h);
            Ui.Fill(bar, new Color(0.03f, 0.07f, 0.08f, 0.88f));
            Ui.Fill(new Rect(0f, bar.yMax - 1f, Ui.VW, 1f), Ui.Hairline);

            float x = Ui.Safe.x + 16f;
            if (Ui.Logo != null)
            {
                GUI.DrawTexture(new Rect(x, bar.y + 6f, h - 12f, h - 12f), Ui.Logo, ScaleMode.ScaleToFit);
                x += h - 4f;
            }
            Ui.Title(new Rect(x, bar.y, 130f, h), "ÖTÜKEN", 24, Ui.Gold);
            x += 136f;

            float tw = touchMode ? 132f : 116f;
            if (Ui.Button(new Rect(x, bar.y + 7f, tw, h - 14f), Loc.T("tab_home"), false, 16, menuTab == MenuTab.Home))
            { sfx.Play("tap"); menuTab = MenuTab.Home; }
            x += tw + 8f;
            if (Ui.Button(new Rect(x, bar.y + 7f, tw, h - 14f), Loc.T("tab_heroes"), false, 16, menuTab == MenuTab.Heroes))
            { sfx.Play("tap"); menuTab = MenuTab.Heroes; }
            x += tw + 8f;
            if (Ui.Button(new Rect(x, bar.y + 7f, tw + 14f, h - 14f), Loc.T("tab_stats"), false, 16, menuTab == MenuTab.Stats))
            { sfx.Play("tap"); menuTab = MenuTab.Stats; }

            // Right side controls: Feedback, Settings, Language, Account avatar
            float rx = Ui.Safe.xMax - 14f;
            Avatars.Draw(new Rect(rx - 36f, bar.y + (h - 34f) * 0.5f, 34f, 34f), Settings.Avatar, Ui.Turquoise);
            if (GUI.Button(new Rect(rx - 38f, bar.y + 4f, 38f, h - 8f), GUIContent.none, GUIStyle.none))
            { sfx.Play("tap"); settingsTab = 5; panel = ModalPanel.Settings; }
            rx -= 48f;

            if (Ui.Button(new Rect(rx - 94f, bar.y + 8f, 94f, h - 16f), Loc.T("lang_button"), false, 14))
            { sfx.Play("tap"); Loc.Toggle(); }
            rx -= 102f;

            if (Ui.Button(new Rect(rx - 104f, bar.y + 8f, 104f, h - 16f), Loc.T("settings"), false, 14))
            { sfx.Play("tap"); panel = ModalPanel.Settings; }
            rx -= 112f;

            if (Ui.Button(new Rect(rx - 118f, bar.y + 8f, 118f, h - 16f), Loc.T("feedback"), false, 14))
            { sfx.Play("tap"); fbStatus = ""; panel = ModalPanel.Feedback; }
        }

        void DrawHomeTab()
        {
            float leftX = Ui.Safe.x + 24f;
            float topY = Ui.Safe.y + 72f;

            // Selected hero title block on left
            Ui.Text(new Rect(leftX, topY, 340f, 20f), Loc.Upper(chosenHero.GetTitle()), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            Ui.Title(new Rect(leftX, topY + 20f, 400f, 44f), Loc.Upper(chosenHero.Name), 36, Ui.Bone);

            // News card bottom-left
            Rect news = new Rect(leftX, Ui.Safe.yMax - 168f, 330f, 128f);
            Ui.Panel(news);
            Ui.Fill(new Rect(news.x + 14f, news.y + 12f, 52f, 20f), Ui.Turquoise);
            Ui.Text(new Rect(news.x + 14f, news.y + 12f, 52f, 20f), Loc.T("news_tag"), 12, Ui.Ink, TextAnchor.MiddleCenter, true);
            Ui.Text(new Rect(news.x + 14f, news.y + 38f, news.width - 28f, 24f), Loc.T("news_title"), 17, Ui.Gold, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(news.x + 14f, news.y + 62f, news.width - 28f, 58f), Loc.T("news_body"), 13, Ui.Ash, TextAnchor.UpperLeft, false, true);

            if (!touchMode)
                Ui.Text(new Rect(leftX, Ui.Safe.yMax - 30f, 220f, 20f), Loc.T("hide_hint") + "   ·   v" + appVersion, 12, Ui.Ash);

            // Tutorial offer card for new players (#37)
            float rightW = 290f;
            float rightX = Ui.Safe.xMax - rightW - 24f;
            if (!Settings.TutorialDone)
            {
                Rect tut = new Rect(rightX, topY, rightW, 108f);
                Ui.Panel(tut);
                Ui.Text(new Rect(tut.x + 14f, tut.y + 10f, rightW - 28f, 22f), Loc.T("tut_new"), 16, Ui.Turquoise, TextAnchor.UpperLeft, true);
                Ui.Text(new Rect(tut.x + 14f, tut.y + 32f, rightW - 28f, 22f), Loc.T("tut_new_sub"), 12, Ui.Ash);
                if (Ui.Button(new Rect(tut.x + 14f, tut.y + 62f, rightW - 28f, 34f), Loc.Upper(Loc.T("tut_start")), false, 15))
                {
                    sfx.Play("tap");
                    StartMatch(true);
                    return;
                }
            }

            // Mode line + large Gold OYNA / PLAY button bottom-right (#33)
            var mapDef = Maps.GetMap(chosenMap);
            Ui.Text(new Rect(rightX, Ui.Safe.yMax - 120f, rightW, 22f), $"{Loc.Upper(mapDef.GetModeName())}  ·  {mapDef.GetName()}", 14, Ui.Bone, TextAnchor.MiddleRight, true, false, UiFont.Button, true);
            if (Ui.Button(new Rect(rightX, Ui.Safe.yMax - 92f, rightW, 68f), Loc.T("play_big"), true, 34, false, UiFont.Display))
            {
                sfx.Play("tap");
                menuTab = MenuTab.Play;
            }
        }

        void DrawHeroesTab()
        {
            float leftX = Ui.Safe.x + 22f, topY = Ui.Safe.y + 68f;
            float rosterW = 340f;

            // Roster list on left (Tengri's Host & Erlik's Horde)
            for (int side = 0; side < 2; side++)
            {
                Ui.Text(new Rect(leftX, topY, rosterW, 22f), Loc.Upper(HeroDb.GetTeamName(side)), 14, HeroDb.TeamColor[side], TextAnchor.UpperLeft, true);
                topY += 26f;
                var list = HeroDb.Side(side);
                for (int i = 0; i < list.Count; i++)
                {
                    var h = list[i];
                    Kit k = HeroDb.KitFor(h);
                    float rowH = list.Count > 4 ? 40f : 48f;   // 6 a side since 12 heroes
                    Rect hr = new Rect(leftX, topY, rosterW, rowH);
                    bool sel = h == chosenHero;
                    if (Ui.Button(hr, "", false, 16, sel))
                    {
                        sfx.Play("tap");
                        chosenHero = h;
                        showcase?.SetHero(h, true);
                    }
                    Avatars.DrawHero(new Rect(hr.x + 8f, hr.y + 4f, rowH - 8f, rowH - 8f), h, sel ? Ui.Gold : Ui.Hairline);
                    Ui.Text(new Rect(hr.x + rowH + 6f, hr.y + 2f, 190f, 22f), h.Name, list.Count > 4 ? 15 : 17, sel ? Ui.Gold : Ui.Bone, TextAnchor.UpperLeft, true);
                    Ui.Text(new Rect(hr.x + rowH + 6f, hr.y + rowH - 19f, 190f, 18f), $"{k.GetRole()}  ·  {k.Hp:0} HP", 12, Ui.Ash);
                    topY += rowH + 4f;
                }
                topY += 10f;
            }

            // Right panel: Hero abilities (all 6 slots) + STORY button
            float rightW = 390f;
            Rect card = new Rect(Ui.Safe.xMax - rightW - 22f, Ui.Safe.y + 68f, rightW, Ui.Safe.height - 86f);
            Ui.Panel(card);

            float x = card.x + 16f, y = card.y + 14f, w = card.width - 32f;
            Ui.Title(new Rect(x, y, w - 110f, 32f), Loc.Upper(chosenHero.Name), 26, Ui.Gold);
            if (Ui.Button(new Rect(card.xMax - 122f, y, 106f, 32f), Loc.T("story"), false, 15))
            {
                sfx.Play("tap");
                panel = ModalPanel.Story;
            }
            y += 34f;
            Ui.Text(new Rect(x, y, w, 18f), chosenHero.GetTitle(), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            y += 24f;

            string[] slotLabels = { "slot_fire", "slot_alt", "slot_skill", "slot_skill2", "slot_ult", "slot_passive" };
            for (int i = 0; i < AbilityData.Slots.Length; i++)
            {
                string slot = AbilityData.Slots[i];
                float cd = AbilityData.Cooldown(chosenHero.Key, slot);
                string cdTxt = cd > 0f ? $" ({cd:0.#}s)" : "";
                Ui.Text(new Rect(x, y, w, 18f), $"{Loc.T(slotLabels[i])}  ·  {AbilityData.NameOf(chosenHero.Key, slot)}{cdTxt}", 14, Ui.Gold, TextAnchor.UpperLeft, true);
                y += 18f;
                string desc = AbilityData.TextOf(chosenHero.Key, slot);
                float dh = Mathf.Max(22f, Ui.TextHeight(desc, w, 12));
                Ui.Text(new Rect(x, y, w, dh + 4f), desc, 12, Ui.Bone, TextAnchor.UpperLeft, false, true);
                y += dh + 8f;
            }
        }

        void DrawPlayTab()
        {
            float x = Ui.Safe.x + 28f, y = Ui.Safe.y + 68f;
            Ui.Title(new Rect(x, y, 600f, 34f), Loc.T("how_play"), 26, Ui.Gold);
            y += 44f;

            // Five Mode cards
            Ui.Text(new Rect(x, y, 300f, 20f), Loc.T("game_mode"), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            y += 24f;
            float mw = (Ui.Safe.width - 56f - 4f * 10f) / 5f;
            for (int i = 0; i < Maps.List.Length; i++)
            {
                var m = Maps.List[i];
                Rect mr = new Rect(x + i * (mw + 10f), y, mw, 150f);
                bool sel = m.Key == chosenMap;
                Ui.Panel(mr, sel ? Ui.TealDark : Ui.Felt, sel ? Ui.Gold : Ui.Hairline);
                Ui.Title(new Rect(mr.x + 12f, mr.y + 10f, mr.width - 24f, 26f), m.GetModeName(), 18, sel ? Ui.Gold : Ui.Bone);
                Ui.Text(new Rect(mr.x + 12f, mr.y + 36f, mr.width - 24f, 18f), m.GetName(), 12, Ui.Turquoise, TextAnchor.UpperLeft, true);
                Ui.Text(new Rect(mr.x + 12f, mr.y + 58f, mr.width - 24f, 82f), m.GetDesc(), 12, Ui.Ash, TextAnchor.UpperLeft, false, true);
                if (GUI.Button(mr, GUIContent.none, GUIStyle.none))
                {
                    sfx.Play("tap");
                    chosenMap = m.Key;
                }
            }
            y += 168f;

            // Hero quick-pick strip (#18)
            Ui.Text(new Rect(x, y, 300f, 20f), Loc.T("choose"), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            y += 24f;
            int perRow = Mathf.CeilToInt(HeroDb.Heroes.Length / 2f);   // two rows
            float hw = (Ui.Safe.width - 56f - (perRow - 1) * 8f) / perRow;
            for (int i = 0; i < HeroDb.Heroes.Length; i++)
            {
                var h = HeroDb.Heroes[i];
                Rect hr = new Rect(x + (i % perRow) * (hw + 8f), y + (i / perRow) * 62f, hw, 56f);
                bool sel = h == chosenHero;
                if (Ui.Button(hr, "", false, 14, sel))
                {
                    sfx.Play("tap");
                    chosenHero = h;
                    showcase?.SetHero(h, false);
                }
                Avatars.DrawHero(new Rect(hr.x + 6f, hr.y + 8f, 40f, 40f), h, sel ? Ui.Gold : Ui.Hairline);
                Ui.Text(new Rect(hr.x + 50f, hr.y + 8f, hr.width - 54f, 40f), h.Name, 14, sel ? Ui.Gold : Ui.Bone, TextAnchor.MiddleLeft, true);
            }
            y += 74f + 62f;   // two rows of heroes

            // Rival strength + launch buttons
            Ui.Text(new Rect(x, y, 220f, 20f), Loc.T("rival"), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            for (int d = 0; d < 3; d++)
            {
                if (Ui.Button(new Rect(x + d * 116f, y + 24f, 108f, 40f), HeroDb.GetDifficultyName(d), false, 16, difficulty == d))
                { sfx.Play("tap"); difficulty = d; }
            }

            float bx = Ui.Safe.xMax - 28f;
            if (Ui.Button(new Rect(bx - 230f, y + 14f, 230f, 56f), Loc.T("vs_bots"), true, 24))
            {
                sfx.Play("tap");
                StartMatch(false);
            }
            if (Ui.Button(new Rect(bx - 460f, y + 14f, 218f, 56f), Loc.T("vs_players"), false, 20))
            {
                sfx.Play("tap");
                panel = ModalPanel.Lobby;
            }
            if (Ui.Button(new Rect(bx - 630f, y + 14f, 158f, 56f), Loc.T("tut_title"), false, 18))
            {
                sfx.Play("tap");
                StartMatch(true);
            }
        }

        void DrawStatsTab()
        {
            float x = Ui.Safe.x + 28f, y = Ui.Safe.y + 70f, w = Ui.Safe.width - 56f;
            Ui.Title(new Rect(x, y, 360f, 34f), Loc.T("tab_stats"), 26, Ui.Gold);
            y += 44f;

            if (Stats.Matches == 0)
            {
                Ui.Panel(new Rect(x, y, w, 100f));
                Ui.Text(new Rect(x, y, w, 100f), Loc.T("st_none"), 16, Ui.Ash, TextAnchor.MiddleCenter);
                return;
            }

            // Career summary cards
            string[,] cards =
            {
                { Loc.T("st_matches"), Stats.Matches.ToString() },
                { Loc.T("st_wins"), $"{Stats.Wins} ({Loc.Pct(Stats.WinRate(Stats.Wins, Stats.Matches))})" },
                { Loc.T("st_kills"), Stats.Kills.ToString() },
                { Loc.T("st_kd"), Stats.Kd(Stats.Kills, Stats.Deaths) },
                { Loc.T("st_streak"), Stats.BestStreak.ToString() },
                { Loc.T("st_time"), Stats.Duration(Stats.TimeSec) },
            };
            float cw = (w - 5f * 10f) / 6f;
            for (int i = 0; i < 6; i++)
            {
                Rect cr = new Rect(x + i * (cw + 10f), y, cw, 74f);
                Ui.Panel(cr);
                Ui.Text(new Rect(cr.x + 10f, cr.y + 10f, cr.width - 20f, 18f), cards[i, 0], 12, Ui.Ash);
                Ui.Title(new Rect(cr.x + 10f, cr.y + 32f, cr.width - 20f, 32f), cards[i, 1], 22, Ui.Turquoise);
            }
            y += 92f;

            // Per-hero table
            Ui.Text(new Rect(x, y, 250f, 22f), Loc.T("st_heroes"), 14, Ui.Gold, TextAnchor.UpperLeft, true);
            y += 26f;
            float hw = (w - 20f) * 0.62f;
            for (int i = 0; i < HeroDb.Heroes.Length; i++)
            {
                var h = HeroDb.Heroes[i];
                Stats.Heroes.TryGetValue(h.Key, out var r);
                Rect row = new Rect(x, y + i * 38f, hw, 34f);
                Ui.Panel(row);
                Ui.Text(new Rect(row.x + 12f, row.y, 160f, 34f), h.Name, 15, h.Color, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(row.x + 180f, row.y, hw - 192f, 34f),
                    $"{Loc.T("st_matches")}: {r.Matches}   ·   {Loc.T("st_winrate")}: {Loc.Pct(Stats.WinRate(r.Wins, r.Matches))}   ·   {Loc.T("st_kd")}: {Stats.Kd(r.Kills, r.Deaths)}",
                    13, Ui.Bone, TextAnchor.MiddleLeft);
            }

            // Per-mode table on right
            float mx = x + hw + 20f, mw = w - hw - 20f;
            Ui.Text(new Rect(mx, y - 26f, mw, 22f), Loc.T("st_modes"), 14, Ui.Gold, TextAnchor.UpperLeft, true);
            string[] modes = { "control", "ctf", "escort", "deathmatch", "ffa" };
            for (int i = 0; i < modes.Length; i++)
            {
                Stats.Modes.TryGetValue(modes[i], out var mr);
                Rect row = new Rect(mx, y + i * 44f, mw, 38f);
                Ui.Panel(row);
                Ui.Text(new Rect(row.x + 12f, row.y, 150f, 38f), Loc.T("mode_" + modes[i]), 15, Ui.Bone, TextAnchor.MiddleLeft, true);
                Ui.Text(new Rect(row.x + 165f, row.y, mw - 177f, 38f), $"{mr.Wins} / {mr.Matches} ({Loc.Pct(Stats.WinRate(mr.Wins, mr.Matches))})", 14, Ui.Turquoise, TextAnchor.MiddleRight);
            }
        }

        // ------------------------------------------------------------------ Match HUD (PC & Phone)

        void DrawMatchHud()
        {
            if (match == null) return;
            var p = match.Player;

            DrawWorldProjections();
            DrawScoreHeader();

            if (p != null)
            {
                if (p.HasStatus("swallowed"))
                    DrawSwallowedOverlay(p);
                else if (p.Alive)
                {
                    DrawCrosshairAndMarkers();
                    DrawHitArcs(p);
                    if (touchMode) DrawPhoneHud(p);
                    else DrawPcHud(p);
                }
                else
                {
                    DrawDeathOverlay(p);
                }
            }

            DrawKillFeedAndBanners();
            DrawVoiceCaptions();
            if (tutorial != null && !tutorial.Finished) DrawTutorialPrompt();
        }

        void DrawScoreHeader()
        {
            int viewer = match.Player != null ? match.Player.Team : 0;
            var hud = match.Hud(viewer);
            float cx = Ui.VW * 0.5f, y = Ui.Safe.y + 8f;

            // Clean floating score header with no dark backing plate (#21)
            int m = Mathf.FloorToInt(hud.TimeLeft / 60f), s = Mathf.FloorToInt(hud.TimeLeft % 60f);
            Ui.Title(new Rect(cx - 50f, y, 100f, 28f), $"{m}:{s:00}", 22, Ui.Bone, TextAnchor.MiddleCenter);
            Ui.Title(new Rect(cx - 190f, y - 2f, 130f, 32f), hud.Big0, 26, HeroDb.TeamColor[0], TextAnchor.MiddleRight);
            Ui.Title(new Rect(cx + 60f, y - 2f, 130f, 32f), hud.Big1, 26, HeroDb.TeamColor[1], TextAnchor.MiddleLeft);

            Ui.Bar(new Rect(cx - 210f, y + 30f, 150f, 6f), hud.Frac0, HeroDb.TeamColor[0], true);
            Ui.Bar(new Rect(cx + 60f, y + 30f, 150f, 6f), hud.Frac1, HeroDb.TeamColor[1], false);
            Ui.Text(new Rect(cx - 200f, y + 38f, 400f, 20f), hud.Status, 13, hud.StatusCol, TextAnchor.MiddleCenter, true, false, UiFont.Button, true);

            if (hud.HasRoute)
            {
                Rect rr = new Rect(cx - 150f, y + 60f, 300f, 6f);
                Ui.Bar(rr, hud.RouteFrac, HeroDb.TeamColor[0]);
                if (hud.RouteCheckpoints != null)
                    foreach (float cp in hud.RouteCheckpoints)
                        Ui.Fill(new Rect(rr.x + rr.width * cp - 1.5f, rr.y - 3f, 3f, 12f), Ui.Gold);
            }
        }

        void DrawPcHud(Unit p)
        {
            // Top-leftspawn hero-change hint if inside camp (#20)
            if (!net.Active && match.InSpawn(p))
            {
                string hk = Controls.KeyLabel(Settings.Key("hero"));
                if (Ui.Button(new Rect(Ui.Safe.x + 16f, Ui.Safe.y + 12f, 200f, 34f), $"[{hk}]  {Loc.T("change_hero")}", false, 15))
                {
                    panel = ModalPanel.HeroSwap;
                    UnlockCursor();
                }
            }

            // Bottom-left Overwatch-style segmented health block (#19)
            float hx = Ui.Safe.x + 26f, hy = Ui.Safe.yMax - 92f;
            Avatars.DrawHero(new Rect(hx, hy + 8f, 58f, 58f), p.Hero, HeroDb.TeamColor[0]);
            Ui.Title(new Rect(hx + 70f, hy, 140f, 38f), Mathf.CeilToInt(p.Total).ToString(), 34, Ui.Bone);
            Ui.Text(new Rect(hx + 148f, hy + 12f, 150f, 22f), $"/ {Mathf.RoundToInt(p.TotalMax)}   {Loc.Upper(p.Hero.Name)}", 13, Ui.Ash, TextAnchor.MiddleLeft, true, false, UiFont.Button, true);
            Ui.SegmentedHealth(new Rect(hx + 70f, hy + 42f, 250f, 18f), p);

            // Active status tags above health
            DrawStatusPills(p, hx + 70f, hy - 24f);

            // Center ultimate gauge
            float ux = Ui.VW * 0.5f, uy = Ui.Safe.yMax - 64f;
            bool ultReady = p.Ult >= 100f;
            Ui.Disc(new Vector2(ux, uy), 36f, ultReady ? new Color(0.92f, 0.73f, 0.31f, 0.92f) : Felt2Color(0.88f));
            Ui.RingAt(new Vector2(ux, uy), 38f, ultReady ? Ui.Turquoise : Ui.Gold);
            Ui.Title(new Rect(ux - 36f, uy - 18f, 72f, 36f), ultReady ? Controls.KeyLabel(Settings.Key("ult")) : Loc.Pct(Mathf.FloorToInt(p.Ult)), ultReady ? 24 : 18, ultReady ? Ui.Ink : Ui.Bone, TextAnchor.MiddleCenter);

            // Bottom-right ability cards with cooldown sweeps and custom keybind labels
            float ax = Ui.Safe.xMax - 24f, ay = Ui.Safe.yMax - 82f;
            DrawAbilityCard(new Rect(ax - 74f, ay, 74f, 62f), AbilityData.NameOf(p.Hero.Key, "skill2"), Controls.KeyLabel(Settings.Key("skill2")), p.Skill2T, AbilityData.Cooldown(p.Hero.Key, "skill2"));
            DrawAbilityCard(new Rect(ax - 156f, ay, 74f, 62f), AbilityData.NameOf(p.Hero.Key, "skill"), Controls.KeyLabel(Settings.Key("skill")), p.SkillT, AbilityData.Cooldown(p.Hero.Key, "skill"));
            DrawAbilityCard(new Rect(ax - 238f, ay, 74f, 62f), AbilityData.NameOf(p.Hero.Key, "alt"), Loc.T("rmb"), p.AltT, AbilityData.Cooldown(p.Hero.Key, "alt"));
        }

        void DrawPhoneHud(Unit p)
        {
            float op = Settings.ButtonOpacity;
            float topX = Ui.Safe.x + 14f, topY = Ui.Safe.y + 10f;

            // Top-left utility buttons: Pause, Mic, Hero Swap (when in spawn)
            if (Ui.Button(new Rect(topX, topY, 44f, 40f), "| |", false, 16))
            { state = GameState.Paused; sfx.Play("tap"); }

            if (net.Active && Settings.VoiceMode == "ptt")
            {
                if (Ui.Button(new Rect(topX + 52f, topY, 62f, 40f), "MIC", voice.PttDown, 14))
                    voice.PttDown = !voice.PttDown;
            }
            if (!net.Active && match.InSpawn(p))
            {
                if (Ui.Button(new Rect(topX + 52f, topY, 130f, 40f), Loc.T("change_hero"), false, 14))
                    panel = ModalPanel.HeroSwap;
            }

            // Commit 4c11fde: Phone health block sits TOP LEFT under pause/mic/hero buttons where thumbs don't cover it!
            float hx = topX, hy = topY + 48f;
            Avatars.DrawHero(new Rect(hx, hy + 4f, 44f, 44f), p.Hero, HeroDb.TeamColor[0]);
            Ui.Title(new Rect(hx + 52f, hy - 2f, 110f, 30f), Mathf.CeilToInt(p.Total).ToString(), 26, Ui.Bone);
            Ui.Text(new Rect(hx + 114f, hy + 6f, 140f, 20f), Loc.Upper(p.Hero.Name), 12, Ui.Ash, TextAnchor.MiddleLeft, true, false, UiFont.Button, true);
            Ui.SegmentedHealth(new Rect(hx + 52f, hy + 28f, 195f, 14f), p);
            DrawStatusPills(p, hx + 52f, hy + 46f);

            // Virtual move stick visual on left when active
            if (moveStick.Id >= 0)
            {
                Ui.RingAt(moveStick.Origin, 56f, new Color(1f, 1f, 1f, 0.25f * op));
                Vector2 knob = moveStick.Origin + Vector2.ClampMagnitude(moveStick.Cur - moveStick.Origin, 56f);
                Ui.Disc(knob, 22f, new Color(0.25f, 0.85f, 0.80f, 0.65f * op));
            }

            // Bottom-right compact touch cluster
            DrawTouchCircle("fire", Loc.T("fire"), 0f, 0f, true, op);
            if (DrawTouchCircle("alt", "ALT", p.AltT, AbilityData.Cooldown(p.Hero.Key, "alt"), false, op)) qAlt = true;
            if (DrawTouchCircle("jump", Loc.T("jump"), 0f, 0f, false, op)) qJump = true;
            if (DrawTouchCircle("skill", "S1", p.SkillT, AbilityData.Cooldown(p.Hero.Key, "skill"), false, op)) qSkill = true;
            if (DrawTouchCircle("skill2", "S2", p.Skill2T, AbilityData.Cooldown(p.Hero.Key, "skill2"), false, op)) qSkill2 = true;
            if (DrawTouchCircle("ult", p.Ult >= 100f ? "ULT!" : Loc.Pct(Mathf.FloorToInt(p.Ult)), p.Ult >= 100f ? 0f : 1f, 1f, p.Ult >= 100f, op))
                if (p.Ult >= 100f) qUlt = true;
        }

        Rect TouchBtnRect(string id)
        {
            Vector3 def;
            switch (id)
            {
                case "fire": def = new Vector3(110f, 105f, 98f); break;
                case "alt": def = new Vector3(205f, 70f, 68f); break;
                case "jump": def = new Vector3(62f, 205f, 68f); break;
                case "skill": def = new Vector3(198f, 156f, 72f); break;
                case "skill2": def = new Vector3(135f, 218f, 72f); break;
                default: def = new Vector3(255f, 228f, 82f); break; // ult
            }
            if (Settings.TouchLayout.TryGetValue(id, out var custom)) def = custom;
            float cx = Ui.Safe.xMax - def.x;
            float cy = Ui.Safe.yMax - def.y;
            return new Rect(cx - def.z * 0.5f, cy - def.z * 0.5f, def.z, def.z);
        }

        bool DrawTouchCircle(string id, string text, float cdLeft, float cdMax, bool highlight, float opacity)
        {
            Rect r = TouchBtnRect(id);
            bool ready = cdLeft <= 0.01f;
            Color bg = highlight ? new Color(0.92f, 0.73f, 0.31f, 0.85f * opacity)
                     : ready ? new Color(0.08f, 0.22f, 0.24f, 0.82f * opacity)
                     : new Color(0.05f, 0.08f, 0.10f, 0.65f * opacity);
            Ui.Disc(r.center, r.width * 0.5f, bg);
            Ui.RingAt(r.center, r.width * 0.5f, new Color(0.25f, 0.85f, 0.80f, (ready ? 0.85f : 0.25f) * opacity));
            string lbl = (!ready && cdMax > 1.01f) ? Mathf.CeilToInt(cdLeft).ToString() : text;
            Ui.Text(r, lbl, 15, highlight ? Ui.Ink : new Color(1f, 1f, 1f, opacity), TextAnchor.MiddleCenter, true, false, UiFont.Button);
            return id != "fire" && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        static Color Felt2Color(float a) => new Color(Ui.Felt2.r, Ui.Felt2.g, Ui.Felt2.b, a);

        void DrawAbilityCard(Rect r, string name, string keyStr, float cdLeft, float cdMax)
        {
            bool ready = cdLeft <= 0.01f;
            Ui.Panel(r, ready ? Ui.Felt2 : new Color(0.04f, 0.06f, 0.07f, 0.82f), ready ? Ui.Turquoise : Ui.Hairline);
            if (!ready && cdMax > 0f)
            {
                float sweepH = r.height * Mathf.Clamp01(cdLeft / cdMax);
                Ui.Fill(new Rect(r.x, r.yMax - sweepH, r.width, sweepH), new Color(0f, 0f, 0f, 0.55f));
                Ui.Title(r, $"{cdLeft:0.0}", 20, Ui.Gold, TextAnchor.MiddleCenter);
            }
            else
            {
                Ui.Text(new Rect(r.x + 4f, r.y + 6f, r.width - 8f, 32f), name, 11, Ui.Bone, TextAnchor.UpperCenter, true, true, UiFont.Button);
            }
            Ui.Fill(new Rect(r.x + 6f, r.yMax - 19f, r.width - 12f, 15f), new Color(0f, 0f, 0f, 0.45f));
            Ui.Text(new Rect(r.x + 6f, r.yMax - 20f, r.width - 12f, 16f), keyStr, 11, ready ? Ui.Turquoise : Ui.Ash, TextAnchor.MiddleCenter, true);
        }

        void DrawStatusPills(Unit p, float x, float y)
        {
            string[] watch = { "ring", "lament", "haste", "sight", "disguise", "under", "hidden", "mark", "slow", "burn", "noheal", "blind", "astray", "nightmare", "root", "pinned" };
            if (p.Stun > 0f)
            {
                Ui.Fill(new Rect(x, y, 100f, 20f), Ui.Crimson);
                Ui.Text(new Rect(x, y, 100f, 20f), Loc.T("st_stun"), 11, Color.white, TextAnchor.MiddleCenter, true);
                x += 106f;
            }
            foreach (var st in watch)
            {
                if (!p.HasStatus(st)) continue;
                string txt = Loc.T("st_" + st);
                float w = Mathf.Max(78f, txt.Length * 7.5f + 16f);
                Ui.Fill(new Rect(x, y, w, 20f), Ui.TealDark);
                Ui.Frame(new Rect(x, y, w, 20f), Ui.Turquoise);
                Ui.Text(new Rect(x, y, w, 20f), txt, 11, Ui.Bone, TextAnchor.MiddleCenter, true);
                x += w + 6f;
            }
        }

        void DrawCrosshairAndMarkers()
        {
            float cx = Ui.VW * 0.5f, cy = Ui.VH * 0.5f;
            Color c = new Color(0.95f, 0.96f, 0.94f, 0.85f);
            Ui.Fill(new Rect(cx - 10f, cy - 1f, 6f, 2f), c);
            Ui.Fill(new Rect(cx + 4f, cy - 1f, 6f, 2f), c);
            Ui.Fill(new Rect(cx - 1f, cy - 10f, 2f, 6f), c);
            Ui.Fill(new Rect(cx - 1f, cy + 4f, 2f, 6f), c);

            // Hit confirmation marker
            float sinceHit = Time.time - hitConfirmT;
            if (sinceHit < 0.22f)
            {
                Color hc = hitConfirmKill ? Ui.Crimson : (hitConfirmHead ? Ui.Gold : Color.white);
                hc.a = 1f - sinceHit / 0.22f;
                Ui.RingAt(new Vector2(cx, cy), hitConfirmKill ? 15f : 10f, hc);
            }

            // Takedown / streak announcement under crosshair (#22)
            float sinceStreak = Time.time - streakT;
            if (sinceStreak < 2.6f && match.Player != null)
            {
                float a = Mathf.Clamp01((2.6f - sinceStreak) * 1.5f);
                Ui.Title(new Rect(cx - 200f, cy + 42f, 400f, 26f), streakTitle, 20, new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, a), TextAnchor.MiddleCenter);
                Ui.Text(new Rect(cx - 180f, cy + 66f, 360f, 18f), Loc.Tf("tk_count", match.Player.Kills), 12, new Color(Ui.Turquoise.r, Ui.Turquoise.g, Ui.Turquoise.b, a), TextAnchor.MiddleCenter, true);
            }
        }

        void DrawHitArcs(Unit p)
        {
            float cx = Ui.VW * 0.5f, cy = Ui.VH * 0.5f;
            for (int i = 0; i < hitArcs.Count; i++)
            {
                var h = hitArcs[i];
                Vector2 to = h.FromWorld - p.Pos2;
                float worldAng = Mathf.Atan2(to.y, to.x);
                float rel = worldAng - lookYaw;
                // Screen: forward (+rel=0) is up (0, -1), right (-rel) is (+1, 0)
                Vector2 dir = new Vector2(Mathf.Sin(-rel), -Mathf.Cos(rel));
                Vector2 pos = new Vector2(cx, cy) + dir * 115f;
                Ui.Disc(pos, 12f + h.Frac * 10f, new Color(0.95f, 0.22f, 0.18f, Mathf.Clamp01(h.Left) * 0.78f));
            }
        }

        void DrawWorldProjections()
        {
            if (cam == null || match == null) return;
            Unit me = match.Player;

            // Floating Overwatch-style health bars & names above heroes
            foreach (var u in match.Units)
            {
                if (!u.Alive || u == me || u.GhostCode != 0) continue;
                bool ally = me != null && (u.Team == me.Team || (u.HasStatus("disguise") && u.DisguiseKey != ""));
                float dist = me != null ? Vector3.Distance(me.transform.position, u.transform.position) : 15f;
                if (!ally && dist > 28f && !(me != null && me.HasStatus("sight")) && !u.HasStatus("reveal") && !u.HasStatus("mark"))
                    continue;
                if (!ally && dist > 10f && !world.LineOfSight(cam.transform.position, u.Eye) && !u.HasStatus("reveal") && !u.HasStatus("mark"))
                    continue;

                Vector3 sp = cam.WorldToScreenPoint(u.transform.position + new Vector3(0f, 2.25f, 0f));
                if (sp.z <= 0.2f) continue;
                Vector2 vp = Ui.FromScreen(new Vector2(sp.x, sp.y));
                float w = Mathf.Clamp(110f - dist * 1.4f, 56f, 108f);
                Color nameCol = ally ? HeroDb.TeamColor[0] : HeroDb.TeamColor[1];
                Ui.Text(new Rect(vp.x - 80f, vp.y - 22f, 160f, 18f), u.DisplayName, 12, nameCol, TextAnchor.MiddleCenter, true, false, UiFont.Button, true);
                Ui.SegmentedHealth(new Rect(vp.x - w * 0.5f, vp.y - 4f, w, 7f), u);
            }

            // Objective markers (Kut Tree, Tuğs, Kağnı cart)
            match.CollectMarks(worldMarks);
            for (int i = 0; i < worldMarks.Count; i++)
            {
                var mk = worldMarks[i];
                Vector3 sp = cam.WorldToScreenPoint(mk.Pos);
                if (sp.z <= 0.2f) continue;
                Vector2 vp = Ui.FromScreen(new Vector2(sp.x, sp.y));
                vp.x = Mathf.Clamp(vp.x, 50f, Ui.VW - 50f);
                vp.y = Mathf.Clamp(vp.y, 60f, Ui.VH - 60f);
                Ui.Disc(vp, 7f, mk.Col);
                Ui.Text(new Rect(vp.x - 70f, vp.y - 24f, 140f, 18f), mk.Label, 12, mk.Col, TextAnchor.MiddleCenter, true, false, UiFont.Button, true);
            }

            // Floating damage numbers
            if (fx != null)
            {
                for (int i = 0; i < fx.Texts.Count; i++)
                {
                    var ft = fx.Texts[i];
                    Vector3 sp = cam.WorldToScreenPoint(ft.Pos);
                    if (sp.z <= 0.2f) continue;
                    Vector2 vp = Ui.FromScreen(new Vector2(sp.x, sp.y));
                    Ui.Title(new Rect(vp.x - 40f, vp.y - 14f, 80f, 28f), ft.Text, ft.Big ? 22 : 17, ft.Col, TextAnchor.MiddleCenter);
                }
            }
        }

        void DrawSwallowedOverlay(Unit p)
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.28f, 0.05f, 0.04f, 0.45f));
            var giant = p.ValUnit("swallowed");
            string gName = giant != null ? Loc.Upper(giant.Hero.Name) : "TEPEGÖZ";
            float left = p.St.TryGetValue("swallowed", out float st) ? st : 0f;
            float cx = Ui.VW * 0.5f, cy = Ui.VH * 0.65f;
            Ui.Title(new Rect(cx - 260f, cy, 520f, 36f), Loc.Tf("swallowed_by", gName), 28, Ui.Crimson, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(cx - 260f, cy + 36f, 520f, 24f), Loc.Tf("swallowed_sub", left), 15, Ui.Bone, TextAnchor.MiddleCenter, true);
        }

        void DrawDeathOverlay(Unit p)
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.04f, 0.05f, 0.52f));
            float cx = Ui.VW * 0.5f, cy = Ui.VH * 0.42f;
            Ui.Title(new Rect(cx - 220f, cy, 440f, 44f), Loc.T("fallen"), 36, Ui.Crimson, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(lastKiller))
                Ui.Text(new Rect(cx - 220f, cy + 44f, 440f, 24f), Loc.Tf("killed_by", lastKiller), 15, Ui.Bone, TextAnchor.MiddleCenter, true);
            Ui.Title(new Rect(cx - 220f, cy + 72f, 440f, 30f), Loc.Tf("respawn", Mathf.CeilToInt(p.Respawn)), 22, Ui.Gold, TextAnchor.MiddleCenter);

            if (!net.Active)
            {
                if (match.NextHero != null)
                    Ui.Text(new Rect(cx - 160f, cy + 108f, 320f, 22f), Loc.Tf("next_hero", match.NextHero.Name), 14, Ui.Turquoise, TextAnchor.MiddleCenter, true);
                if (Ui.Button(new Rect(cx - 120f, cy + 136f, 240f, 42f), Loc.T("change_hero"), false, 18))
                {
                    UnlockCursor();
                    panel = ModalPanel.HeroSwap;
                }
            }
        }

        void DrawKillFeedAndBanners()
        {
            float fx = Ui.Safe.xMax - 330f, fy = Ui.Safe.y + 14f;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                float age = Time.time - feed[i].Born;
                if (age > 6f) continue;
                float a = Mathf.Clamp01(6f - age);
                Color c = feed[i].Col; c.a = a;
                Ui.Text(new Rect(fx, fy, 316f, 20f), feed[i].Text, 13, c, TextAnchor.MiddleRight, true, false, UiFont.Button, true);
                fy += 20f;
            }

            float bAge = Time.time - bannerT;
            if (bAge < 2.8f)
            {
                float a = Mathf.Clamp01((2.8f - bAge) * 1.4f);
                float cx = Ui.VW * 0.5f, by = Ui.Safe.y + 92f;
                Ui.Title(new Rect(cx - 280f, by, 560f, 34f), Loc.Upper(bannerTitle), 28, new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, a), TextAnchor.MiddleCenter);
                Ui.Text(new Rect(cx - 280f, by + 34f, 560f, 22f), bannerSub, 15, new Color(Ui.Bone.r, Ui.Bone.g, Ui.Bone.b, a), TextAnchor.MiddleCenter, true, false, UiFont.Body, true);
            }
        }

        void DrawVoiceCaptions()
        {
            if (!Settings.Subtitles || voiceLines.Captions.Count == 0) return;
            float cx = Ui.VW * 0.5f, y = Ui.Safe.yMax - 148f;
            for (int i = 0; i < voiceLines.Captions.Count; i++)
            {
                var c = voiceLines.Captions[i];
                Rect r = new Rect(cx - 240f, y - i * 26f, 480f, 24f);
                Ui.Fill(r, new Color(0f, 0f, 0f, 0.55f));
                Ui.Text(r, $"{c.Speaker}: {c.Words}", 13, c.Col, TextAnchor.MiddleCenter, c.Ult);
            }
        }

        void DrawTutorialPrompt()
        {
            float w = 500f, x = (Ui.VW - w) * 0.5f, y = Ui.Safe.y + 84f;
            Rect box = new Rect(x, y, w, 108f);
            Ui.Panel(box);
            string k = tutorial.Key;
            Ui.Text(new Rect(x + 16f, y + 10f, 220f, 18f), Loc.Tf("tut_step", tutorial.StepIndex + 1, 9), 12, Ui.Turquoise, TextAnchor.UpperLeft, true);
            if (Ui.Button(new Rect(box.xMax - 86f, y + 8f, 72f, 26f), Loc.T("tut_skip"), false, 13))
            {
                Settings.TutorialDone = true; Settings.Save();
                LeaveToMenu();
                return;
            }
            Ui.Title(new Rect(x + 16f, y + 30f, w - 32f, 26f), Loc.T("tut_" + k), 20, Ui.Gold);
            string hint = Loc.T("tut_" + k + (touchMode ? "_touch" : "_pc"));
            Ui.Text(new Rect(x + 16f, y + 56f, w - 32f, 28f), hint, 13, Ui.Bone, TextAnchor.UpperLeft, false, true);
            Ui.Bar(new Rect(x + 16f, y + 90f, w - 32f, 6f), tutorial.Progress, Ui.Turquoise);
        }

        // ------------------------------------------------------------------ Pause, Admin / Test, & End Screens

        void DrawPauseMenu()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.72f));
            bool showAdmin = AdminAllowed();
            float w = 320f, h = showAdmin ? 344f : 292f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);

            float x = box.x + 24f, y = box.y + 18f, bw = w - 48f;
            Ui.Title(new Rect(x, y, bw, 34f), Loc.T("paused"), 26, Ui.Gold, TextAnchor.MiddleCenter);
            y += 46f;

            if (Ui.Button(new Rect(x, y, bw, 42f), Loc.T("resume"), true, 19))
            {
                sfx.Play("tap");
                state = GameState.Playing;
                if (!touchMode) LockCursor();
            }
            y += 50f;

            if (!net.Active && Ui.Button(new Rect(x, y, bw, 40f), Loc.T("change_hero"), false, 17))
            { sfx.Play("tap"); panel = ModalPanel.HeroSwap; }
            if (!net.Active) y += 48f;

            if (Ui.Button(new Rect(x, y, bw, 40f), Loc.T("settings"), false, 17))
            { sfx.Play("tap"); panel = ModalPanel.Settings; }
            y += 48f;

            if (showAdmin)
            {
                if (Ui.Button(new Rect(x, y, bw, 40f), Loc.T("admin_btn"), false, 16, true))
                { sfx.Play("tap"); panel = ModalPanel.Admin; }
                y += 48f;
            }

            if (Ui.Button(new Rect(x, y, bw, 40f), Loc.T("leave"), false, 17))
            {
                sfx.Play("tap");
                if (tutorial != null) { Settings.TutorialDone = true; Settings.Save(); }
                LeaveToMenu();
            }
        }

        void DrawAdminModal()
        {
            if (!AdminAllowed()) { panel = ModalPanel.None; return; }
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.78f));
            float w = 480f, h = 460f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);

            float x = box.x + 22f, y = box.y + 16f, cw = w - 44f;
            Ui.Title(new Rect(x, y, cw - 90f, 32f), Loc.T("admin_title"), 22, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 102f, y, 80f, 32f), Loc.T("close"), false, 14))
            {
                panel = ModalPanel.None;
                state = GameState.Playing;
                if (!touchMode) LockCursor();
                return;
            }
            y += 44f;

            bool offline = !net.Active && match != null;
            if (offline)
            {
                DrawToggleRow(ref y, x, cw, Loc.T("admin_god"), ref match.CheatGod);
                DrawToggleRow(ref y, x, cw, Loc.T("admin_cd"), ref match.CheatCd);
                DrawToggleRow(ref y, x, cw, Loc.T("admin_ult"), ref match.CheatUlt);
            }

            // Perf overlay cycler (Off / FPS / Full)
            Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("admin_perf"), 15, Ui.Bone, TextAnchor.MiddleLeft);
            string[] perfLabels = { Loc.T("off"), "FPS", Loc.T("perf_full") };
            if (Ui.Button(new Rect(x + cw - 150f, y, 150f, 32f), perfLabels[Settings.Perf], false, 15))
            { Settings.Perf = (Settings.Perf + 1) % 3; Settings.Save(); }
            y += 38f;

            // Game speed 1x / 0.5x / 2x
            if (offline)
            {
                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("admin_speed"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                float[] speeds = { 0.5f, 1.0f, 2.0f };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 186f + i * 64f, y, 58f, 32f), speeds[i] + "x", false, 14, Mathf.Approximately(gameSpeed, speeds[i])))
                        SetGameSpeed(speeds[i]);
                y += 38f;

                // Map / Mode cycler (#59)
                var curMap = Maps.GetMap(chosenMap);
                Ui.Text(new Rect(x, y, 180f, 32f), Loc.T("admin_map"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                if (Ui.Button(new Rect(x + cw - 230f, y, 230f, 32f), $"{curMap.GetModeName()} ({curMap.GetName()})", false, 14))
                {
                    int next = (Maps.IndexOf(chosenMap) + 1) % Maps.List.Length;
                    chosenMap = Maps.List[next].Key;
                }
                y += 38f;

                // Ally (0..4) and Enemy (1..5) bot counts (#59)
                int curAllies = Match.AdminAllies < 0 ? 4 : Match.AdminAllies;
                int curFoes = Match.AdminFoes < 0 ? 5 : Match.AdminFoes;
                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("admin_allies"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                if (Ui.Button(new Rect(x + cw - 130f, y, 36f, 32f), "-", false, 18)) Match.AdminAllies = Mathf.Clamp(curAllies - 1, 0, 4);
                Ui.Text(new Rect(x + cw - 90f, y, 50f, 32f), curAllies.ToString(), 16, Ui.Turquoise, TextAnchor.MiddleCenter, true);
                if (Ui.Button(new Rect(x + cw - 36f, y, 36f, 32f), "+", false, 18)) Match.AdminAllies = Mathf.Clamp(curAllies + 1, 0, 4);
                y += 38f;

                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("admin_foes"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                if (Ui.Button(new Rect(x + cw - 130f, y, 36f, 32f), "-", false, 18)) Match.AdminFoes = Mathf.Clamp(curFoes - 1, 1, 5);
                Ui.Text(new Rect(x + cw - 90f, y, 50f, 32f), curFoes.ToString(), 16, Ui.Turquoise, TextAnchor.MiddleCenter, true);
                if (Ui.Button(new Rect(x + cw - 36f, y, 36f, 32f), "+", false, 18)) Match.AdminFoes = Mathf.Clamp(curFoes + 1, 1, 5);
                y += 46f;

                if (Ui.Button(new Rect(x, y, (cw - 12f) * 0.5f, 42f), Loc.T("admin_kill"), false, 15))
                { sfx.Play("boom"); match.AdminKillFoes(); }
                if (Ui.Button(new Rect(x + (cw + 12f) * 0.5f, y, (cw - 12f) * 0.5f, 42f), Loc.T("admin_restart"), true, 15))
                { sfx.Play("tap"); StartMatch(false, true); }
            }
        }

        void DrawEndScreen()
        {
            if (match == null) return;
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.84f));
            float w = Mathf.Min(880f, Ui.Safe.width - 36f), h = Mathf.Min(560f, Ui.Safe.height - 28f);
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);

            int pt = match.Player != null ? match.Player.Team : 0;
            bool won = match.Winner == pt;
            string title = match.Winner < 0 ? Loc.T("draw") : (won ? Loc.T("victory") : Loc.T("defeat"));
            Color tCol = match.Winner < 0 ? Ui.Gold : (won ? Ui.Turquoise : Ui.Crimson);

            Ui.Title(new Rect(box.x, box.y + 16f, w, 44f), title, 38, tCol, TextAnchor.MiddleCenter);
            var hud = match.Hud(pt);
            Ui.Text(new Rect(box.x, box.y + 60f, w, 22f), Loc.Tf("final_score", Maps.GetMap().GetModeName(), hud.Big0, hud.Big1), 14, Ui.Ash, TextAnchor.MiddleCenter);

            // Scoreboard table
            float tx = box.x + 24f, ty = box.y + 94f, tw = w - 48f;
            Ui.Text(new Rect(tx + 10f, ty, 240f, 22f), Loc.T("col_hero"), 12, Ui.Gold, TextAnchor.MiddleLeft, true);
            Ui.Text(new Rect(tx + tw - 290f, ty, 60f, 22f), Loc.T("col_k"), 12, Ui.Gold, TextAnchor.MiddleRight, true);
            Ui.Text(new Rect(tx + tw - 220f, ty, 60f, 22f), Loc.T("col_d"), 12, Ui.Gold, TextAnchor.MiddleRight, true);
            Ui.Text(new Rect(tx + tw - 150f, ty, 70f, 22f), Loc.T("col_dmg"), 12, Ui.Gold, TextAnchor.MiddleRight, true);
            Ui.Text(new Rect(tx + tw - 70f, ty, 65f, 22f), Loc.T("col_heal"), 12, Ui.Gold, TextAnchor.MiddleRight, true);
            ty += 26f;

            for (int i = 0; i < match.Units.Count && i < 10; i++)
            {
                var u = match.Units[i];
                Rect rr = new Rect(tx, ty + i * 34f, tw, 31f);
                Ui.Fill(rr, u.IsPlayer ? Ui.TealDark : new Color(1f, 1f, 1f, 0.04f));
                Color sideCol = HeroDb.TeamColor[Mathf.Clamp(u.Team, 0, HeroDb.TeamColor.Length - 1)];
                Ui.Fill(new Rect(rr.x, rr.y, 4f, rr.height), sideCol);
                string nm = $"{u.DisplayName}  ({u.Hero.Name})" + (u.IsPlayer ? Loc.T("you") : "");
                Ui.Text(new Rect(rr.x + 12f, rr.y, 340f, rr.height), nm, 14, u.IsPlayer ? Ui.Gold : Ui.Bone, TextAnchor.MiddleLeft, u.IsPlayer);
                Ui.Text(new Rect(tx + tw - 290f, rr.y, 60f, rr.height), u.Kills.ToString(), 14, Ui.Bone, TextAnchor.MiddleRight);
                Ui.Text(new Rect(tx + tw - 220f, rr.y, 60f, rr.height), u.Deaths.ToString(), 14, Ui.Ash, TextAnchor.MiddleRight);
                Ui.Text(new Rect(tx + tw - 150f, rr.y, 70f, rr.height), Mathf.RoundToInt(u.Dealt).ToString(), 14, Ui.Bone, TextAnchor.MiddleRight);
                Ui.Text(new Rect(tx + tw - 70f, rr.y, 65f, rr.height), Mathf.RoundToInt(u.Healed).ToString(), 14, Ui.Turquoise, TextAnchor.MiddleRight);
            }

            float by = box.yMax - 58f;
            if (!net.Active && Ui.Button(new Rect(box.center.x - 210f, by, 195f, 44f), Loc.T("rematch"), true, 20))
            { sfx.Play("tap"); StartMatch(false); }
            if (Ui.Button(new Rect(box.center.x + (net.Active ? -100f : 15f), by, 195f, 44f), Loc.T("leave"), false, 19))
            { sfx.Play("tap"); LeaveToMenu(); }
        }

        // ------------------------------------------------------------------ Modals (Settings, Keys, Touch, Story, Feedback, Lobby, Swap)

        void DrawModalPanel()
        {
            switch (panel)
            {
                case ModalPanel.Settings: DrawSettingsModal(); break;
                case ModalPanel.KeyBindings: DrawKeyBindingsModal(); break;
                case ModalPanel.TouchEditor: DrawTouchLayoutEditor(); break;
                case ModalPanel.AvatarPicker: DrawAvatarPickerModal(); break;
                case ModalPanel.Story: DrawStoryModal(); break;
                case ModalPanel.Feedback: DrawFeedbackModal(); break;
                case ModalPanel.Lobby: DrawLobbyModal(); break;
                case ModalPanel.HeroSwap: DrawHeroSwapModal(); break;
                case ModalPanel.ModeHelp: DrawModeHelpModal(); break;
                case ModalPanel.Admin: DrawAdminModal(); break;
            }
        }

        void DrawSettingsModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.85f));
            float w = Mathf.Min(760f, Ui.Safe.width - 32f), h = Mathf.Min(520f, Ui.Safe.height - 28f);
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);

            float x = box.x + 20f, y = box.y + 14f, cw = w - 40f;
            Ui.Title(new Rect(x, y, 260f, 32f), Loc.T("settings"), 24, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 104f, y, 84f, 32f), Loc.T("close"), false, 14))
            {
                voice.Testing = false; voice.Refresh();
                Settings.Save();
                Settings.Apply(sun, world, sfx);
                panel = ModalPanel.None;
                if (state == GameState.Playing && !touchMode) LockCursor();
                return;
            }
            y += 40f;

            string[] tabs = { "tab_game", "tab_video", "tab_audio", "tab_voice", "tab_controls", "tab_account" };
            float tw = (cw - 5f * 6f) / 6f;
            for (int i = 0; i < 6; i++)
                if (Ui.Button(new Rect(x + i * (tw + 6f), y, tw, 34f), Loc.T(tabs[i]), false, 14, settingsTab == i))
                { sfx.Play("tap"); settingsTab = i; }
            y += 48f;

            if (settingsTab == 0) // GAME
            {
                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("set_lang"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                if (Ui.Button(new Rect(x + cw - 180f, y, 180f, 32f), Loc.Lang == "tr" ? "Türkçe" : "English", false, 15))
                    Loc.Toggle();
                y += 40f;

                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("set_view"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                if (Ui.Button(new Rect(x + cw - 240f, y, 116f, 32f), Loc.T("view_tps"), false, 14, Settings.ThirdPerson))
                { Settings.ThirdPerson = true; match?.Player?.SetFirstPerson(false); Settings.Save(); }
                if (Ui.Button(new Rect(x + cw - 118f, y, 118f, 32f), Loc.T("view_fps"), false, 14, !Settings.ThirdPerson))
                { Settings.ThirdPerson = false; match?.Player?.SetFirstPerson(true); Settings.Save(); }
                y += 40f;

                DrawToggleRow(ref y, x, cw, Loc.T("set_dmg"), ref Settings.DamageNumbers);
                DrawSliderRow(ref y, x, cw, Loc.T("set_hud"), ref Settings.HudScale, 0.75f, 1.30f, "{0:0.00}x");

                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("set_fps"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] perfOpts = { Loc.T("off"), "FPS", Loc.T("perf_full") };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 228f + i * 78f, y, 72f, 32f), perfOpts[i], false, 14, Settings.Perf == i))
                    { Settings.Perf = i; Settings.Save(); }
                y += 46f;

                if (state == GameState.Menu && Ui.Button(new Rect(x, y, 250f, 38f), Loc.T("tut_again"), false, 15))
                { panel = ModalPanel.None; StartMatch(true); }
            }
            else if (settingsTab == 1) // GRAPHICS
            {
                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("set_preset"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] qNames = { "q_low", "q_med", "q_high", "q_custom" };
                for (int i = 0; i < 4; i++)
                    if (Ui.Button(new Rect(x + cw - 332f + i * 84f, y, 78f, 32f), Loc.T(qNames[i]), false, 13, (int)Settings.Quality == i))
                        if (i < 3) { Settings.SetPreset((QualityPreset)i); Settings.Apply(sun, world, sfx); Settings.Save(); }
                y += 40f;

                float prevScale = Settings.RenderScale;
                DrawSliderRow(ref y, x, cw, Loc.T("set_scale"), ref Settings.RenderScale, 0.50f, 1.00f, "{0:0%}");
                if (!Mathf.Approximately(prevScale, Settings.RenderScale)) { Settings.MatchPreset(); Settings.Apply(sun, world, sfx); }

                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("set_shadows"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] shNames = { Loc.T("off"), Loc.T("sh_low"), Loc.T("sh_high") };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 246f + i * 84f, y, 78f, 32f), shNames[i], false, 13, Settings.Shadows == i))
                    { Settings.Shadows = i; Settings.MatchPreset(); Settings.Apply(sun, world, sfx); Settings.Save(); }
                y += 38f;

                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("set_grass"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] grNames = { Loc.T("off"), Loc.T("grass_some"), Loc.T("grass_full") };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 246f + i * 84f, y, 78f, 32f), grNames[i], false, 13, Settings.Grass == i))
                    { Settings.Grass = i; Settings.MatchPreset(); Settings.Apply(sun, world, sfx); Settings.Save(); }
                y += 38f;

                Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("set_cap"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                for (int i = 0; i < Settings.FpsCaps.Length; i++)
                {
                    int cap = Settings.FpsCaps[i];
                    string lbl = cap == 0 ? Loc.T("cap_none") : cap.ToString();
                    if (Ui.Button(new Rect(x + cw - 320f + i * 65f, y, 60f, 32f), lbl, false, 13, Settings.FpsCap == cap))
                    { Settings.FpsCap = cap; Settings.Apply(sun, world, sfx); Settings.Save(); }
                }
                y += 38f;

                if (!Application.isMobilePlatform)
                {
                    Ui.Text(new Rect(x, y, 200f, 32f), Loc.T("set_window"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                    string[] wm = { "win_window", "win_borderless", "win_full" };
                    for (int i = 0; i < 3; i++)
                        if (Ui.Button(new Rect(x + cw - 312f + i * 106f, y, 100f, 32f), Loc.T(wm[i]), false, 13, Settings.WindowMode == i))
                        { Settings.WindowMode = i; Settings.Apply(sun, world, sfx); Settings.Save(); }
                    y += 38f;
                    DrawToggleRow(ref y, x, cw, Loc.T("set_vsync"), ref Settings.VSync);
                }
            }
            else if (settingsTab == 2) // SOUND
            {
                DrawSliderRow(ref y, x, cw, Loc.T("set_volume"), ref Settings.Volume, 0f, 1f, "{0:0%}");
                DrawSliderRow(ref y, x, cw, Loc.T("set_music"), ref Settings.MusicVolume, 0f, 1f, "{0:0%}");
                DrawSliderRow(ref y, x, cw, Loc.T("set_sfx"), ref Settings.SfxVolume, 0f, 1f, "{0:0%}");
                DrawSliderRow(ref y, x, cw, Loc.T("set_lines"), ref Settings.LinesVolume, 0f, 1f, "{0:0%}");
                DrawSliderRow(ref y, x, cw, Loc.T("set_amb"), ref Settings.AmbienceVolume, 0f, 1f, "{0:0%}");
                DrawToggleRow(ref y, x, cw, Loc.T("set_bgmute"), ref Settings.BgMute);
                DrawToggleRow(ref y, x, cw, Loc.T("set_subs"), ref Settings.Subtitles);
                sfx.ApplyVolumes();
            }
            else if (settingsTab == 3) // VOICE CHAT
            {
                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("set_voice"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] vm = { "off", "ptt", "open" };
                string[] vml = { Loc.T("off"), Loc.T("voice_ptt"), Loc.T("voice_open") };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 318f + i * 108f, y, 102f, 32f), vml[i], false, 13, Settings.VoiceMode == vm[i]))
                    { Settings.VoiceMode = vm[i]; voice.Refresh(); Settings.Save(); }
                y += 40f;

                DrawSliderRow(ref y, x, cw, Loc.T("set_voice_vol"), ref Settings.VoiceVolume, 0f, 1.5f, "{0:0%}");
                DrawSliderRow(ref y, x, cw, Loc.T("set_msens"), ref Settings.MicSens, 0.5f, 2.5f, "{0:0.0}x");

                Ui.Text(new Rect(x, y, 220f, 32f), Loc.T("set_noise"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                string[] ns = { Loc.T("off"), Loc.T("ns_normal"), Loc.T("ns_strong") };
                for (int i = 0; i < 3; i++)
                    if (Ui.Button(new Rect(x + cw - 264f + i * 90f, y, 84f, 32f), ns[i], false, 13, Settings.NoiseSup == i))
                    { Settings.NoiseSup = i; Settings.Save(); }
                y += 44f;

                if (Ui.Button(new Rect(x, y, 170f, 36f), Loc.T(voice.Testing ? "mic_stop" : "mic_test"), voice.Testing, 15))
                { voice.Testing = !voice.Testing; voice.Refresh(); }
                Ui.Bar(new Rect(x + 186f, y + 12f, cw - 186f, 12f), Mathf.Clamp01(voice.MicLevel * 5f), Ui.Turquoise);
            }
            else if (settingsTab == 4) // CONTROLS
            {
                DrawSliderRow(ref y, x, cw, Loc.T("set_sens"), ref Settings.Sensitivity, 0.4f, 2.0f, "{0:0.00}x");
                DrawToggleRow(ref y, x, cw, Loc.T("set_invert"), ref Settings.InvertY);

                if (touchMode)
                {
                    DrawSliderRow(ref y, x, cw, Loc.T("set_bop"), ref Settings.ButtonOpacity, 0.3f, 1.0f, "{0:0%}");
                    DrawToggleRow(ref y, x, cw, Loc.T("set_gyro"), ref Settings.Gyro);
                    if (Settings.Gyro) DrawSliderRow(ref y, x, cw, Loc.T("set_gsens"), ref Settings.GyroSens, 0.25f, 3.0f, "{0:0.00}x");
                    DrawToggleRow(ref y, x, cw, Loc.T("set_vib"), ref Settings.Vibration);
                    y += 8f;
                    if (Ui.Button(new Rect(x, y, 250f, 40f), Loc.T("lay_edit"), true, 16))
                        panel = ModalPanel.TouchEditor;
                }
                else
                {
                    y += 10f;
                    if (Ui.Button(new Rect(x, y, 240f, 42f), Loc.T("keys_edit"), true, 17))
                    { sfx.Play("tap"); rebindingAction = ""; panel = ModalPanel.KeyBindings; }
                }
            }
            else if (settingsTab == 5) // ACCOUNT
            {
                Avatars.Draw(new Rect(x, y, 64f, 64f), Settings.Avatar, Ui.Gold);
                if (Ui.Button(new Rect(x + 80f, y + 14f, 170f, 36f), Loc.T("avatar_pick"), false, 15))
                    panel = ModalPanel.AvatarPicker;
                y += 80f;

                Ui.Text(new Rect(x, y, 160f, 34f), Loc.T("set_name"), 15, Ui.Bone, TextAnchor.MiddleLeft);
                signupName = Ui.Field(new Rect(x + 170f, y, 220f, 34f), signupName, false, 20);
                if (Ui.Button(new Rect(x + 402f, y, 110f, 34f), Loc.T("select_hero"), false, 14))
                {
                    string clean = HeroDb.CleanName(signupName);
                    if (!string.IsNullOrEmpty(clean)) accounts.ClaimName(clean);
                }
                y += 48f;

                if (Accounts.SignedIn)
                {
                    Ui.Text(new Rect(x, y, cw, 24f), Loc.Tf("signup_as", !string.IsNullOrEmpty(accounts.Email) ? accounts.Email : accounts.Username), 14, Ui.Turquoise);
                    y += 26f;
                    Ui.Text(new Rect(x, y, cw, 24f), $"{Loc.T("acc_role")}: {Loc.T("role_" + accounts.Role)}", 14, Ui.Gold);
                    y += 38f;
                    if (Ui.Button(new Rect(x, y, 160f, 38f), Loc.T("acc_out"), false, 16))
                        accounts.SignOut();
                }
                else
                {
                    if (Ui.Button(new Rect(x, y, 250f, 40f), Loc.T("login_google"), true, 16))
                        accounts.SignInOAuth("google");
                }
                if (!string.IsNullOrEmpty(accounts.Status))
                    Ui.Text(new Rect(x, y + 48f, cw, 28f), accounts.Status, 13, Ui.Crimson);
            }
        }

        void DrawKeyBindingsModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.88f));
            float w = 560f, h = 500f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);

            float x = box.x + 24f, y = box.y + 16f, cw = w - 48f;
            Ui.Title(new Rect(x, y, 300f, 32f), Loc.T("keys_title"), 24, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 110f, y, 86f, 32f), Loc.T("back"), false, 14))
            { rebindingAction = ""; panel = ModalPanel.Settings; return; }
            y += 34f;
            Ui.Text(new Rect(x, y, cw, 20f), Loc.T("keys_hint"), 13, Ui.Ash);
            y += 28f;

            for (int i = 0; i < Settings.KeyActions.Length; i++)
            {
                string act = Settings.KeyActions[i];
                int col = i % 2, row = i / 2;
                float rx = x + col * (cw * 0.5f + 8f), ry = y + row * 62f, rw = cw * 0.5f - 8f;
                Ui.Panel(new Rect(rx, ry, rw, 52f));
                Ui.Text(new Rect(rx + 12f, ry, rw - 110f, 52f), Loc.T("key_" + act), 14, Ui.Bone, TextAnchor.MiddleLeft, true);
                bool waiting = rebindingAction == act;
                string lbl = waiting ? "..." : Controls.KeyLabel(Settings.Key(act));
                if (Ui.Button(new Rect(rx + rw - 98f, ry + 9f, 88f, 34f), lbl, waiting, 14, waiting))
                    rebindingAction = act;
            }

            if (Ui.Button(new Rect(x, box.yMax - 52f, 200f, 36f), Loc.T("keys_reset"), false, 14))
            { Settings.ResetKeys(); Settings.Save(); sfx.Play("tap"); }
        }

        void DrawTouchLayoutEditor()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.88f));
            Ui.Title(new Rect(24f, 18f, 400f, 32f), Loc.T("lay_edit"), 22, Ui.Gold);
            if (Ui.Button(new Rect(24f, 56f, 120f, 36f), Loc.T("lay_done"), true, 16))
            { Settings.Save(); panel = ModalPanel.Settings; return; }
            if (Ui.Button(new Rect(154f, 56f, 120f, 36f), Loc.T("lay_reset"), false, 16))
            { Settings.TouchLayout.Clear(); Settings.Save(); }

            string[] ids = { "fire", "alt", "jump", "skill", "skill2", "ult" };
            var e = Event.current;
            foreach (var id in ids)
            {
                Rect r = TouchBtnRect(id);
                Ui.Disc(r.center, r.width * 0.5f, Ui.TealDark);
                Ui.RingAt(r.center, r.width * 0.5f, draggingLayoutBtn == id ? Ui.Gold : Ui.Turquoise);
                Ui.Text(r, id.ToUpperInvariant(), 14, Ui.Bone, TextAnchor.MiddleCenter, true);

                if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                { draggingLayoutBtn = id; e.Use(); }
            }
            if (e.type == EventType.MouseDrag && !string.IsNullOrEmpty(draggingLayoutBtn))
            {
                Rect cur = TouchBtnRect(draggingLayoutBtn);
                Settings.TouchLayout[draggingLayoutBtn] = new Vector3(
                    Mathf.Clamp(Ui.Safe.xMax - e.mousePosition.x, 45f, Ui.VW * 0.55f),
                    Mathf.Clamp(Ui.Safe.yMax - e.mousePosition.y, 45f, Ui.VH * 0.75f),
                    cur.width);
                e.Use();
            }
            if (e.type == EventType.MouseUp) draggingLayoutBtn = "";
        }

        void DrawAvatarPickerModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.88f));
            float w = 600f, h = 440f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            Ui.Title(new Rect(box.x + 20f, box.y + 14f, 300f, 32f), Loc.T("avatar_pick"), 22, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 104f, box.y + 14f, 84f, 32f), Loc.T("close"), false, 14))
            { panel = NeedsAuthGate() ? ModalPanel.None : ModalPanel.Settings; return; }

            int cols = 8;
            float sz = 54f, gap = 14f, sx = box.x + 30f, sy = box.y + 62f;
            for (int i = 0; i < Avatars.Count; i++)
            {
                Rect ar = new Rect(sx + (i % cols) * (sz + gap), sy + (i / cols) * (sz + 8f), sz, sz);
                Avatars.Draw(ar, i, Settings.Avatar == i ? Ui.Gold : Ui.Hairline);
                if (GUI.Button(ar, GUIContent.none, GUIStyle.none))
                {
                    sfx.Play("tap");
                    Settings.Avatar = i;
                    Settings.Save();
                    accounts.SaveAvatar(i);
                    panel = NeedsAuthGate() ? ModalPanel.None : ModalPanel.Settings;
                }
            }
        }

        void DrawStoryModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.88f));
            float w = 680f, h = 480f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            float x = box.x + 24f, y = box.y + 16f, cw = w - 48f;

            var st = HeroStory.Get(chosenHero.Key);
            Ui.Title(new Rect(x, y, cw - 100f, 34f), $"{Loc.Upper(chosenHero.Name)}  ·  {chosenHero.GetTitle()}", 22, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 104f, y, 84f, 32f), Loc.T("close"), false, 14))
            { panel = ModalPanel.None; return; }
            y += 38f;

            Ui.Text(new Rect(x, y, cw, 20f), Loc.Tf("story_diff", new string('★', st.Difficulty)), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            y += 28f;

            Ui.Text(new Rect(x, y, cw, 20f), Loc.T("story_myth"), 14, Ui.Gold, TextAnchor.UpperLeft, true);
            y += 22f;
            string myth = Loc.Lang == "tr" ? st.StoryTr : st.StoryEn;
            float mh = Ui.TextHeight(myth, cw, 14);
            Ui.Text(new Rect(x, y, cw, mh + 6f), myth, 14, Ui.Bone, TextAnchor.UpperLeft, false, true);
            y += mh + 18f;

            Ui.Text(new Rect(x, y, cw, 20f), Loc.T("story_play"), 14, Ui.Gold, TextAnchor.UpperLeft, true);
            y += 22f;
            string[] tips = Loc.Lang == "tr" ? st.TipsTr : st.TipsEn;
            foreach (var tip in tips)
            {
                float th = Ui.TextHeight("• " + tip, cw, 13);
                Ui.Text(new Rect(x, y, cw, th + 4f), "• " + tip, 13, Ui.Bone, TextAnchor.UpperLeft, false, true);
                y += th + 6f;
            }
            y += 12f;

            Ui.Text(new Rect(x, y, cw * 0.5f, 22f), $"{Loc.T("vs_strong")}: {HeroDb.Find(st.StrongAgainst[0]).Name}, {HeroDb.Find(st.StrongAgainst[1]).Name}", 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(x + cw * 0.5f, y, cw * 0.5f, 22f), $"{Loc.T("vs_weak")}: {HeroDb.Find(st.WeakAgainst[0]).Name}, {HeroDb.Find(st.WeakAgainst[1]).Name}", 13, Ui.Crimson, TextAnchor.UpperLeft, true);
        }

        void DrawFeedbackModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.88f));
            float w = 520f, h = 420f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            float x = box.x + 22f, y = box.y + 16f, cw = w - 44f;

            Ui.Title(new Rect(x, y, 260f, 32f), Loc.T("feedback"), 24, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 104f, y, 84f, 32f), Loc.T("close"), false, 14))
            { panel = ModalPanel.None; return; }
            y += 38f;
            Ui.Text(new Rect(x, y, cw, 34f), Loc.T("fb_intro"), 13, Ui.Ash, TextAnchor.UpperLeft, false, true);
            y += 40f;

            string[] kinds = { "fb_bug", "fb_idea", "fb_other" };
            for (int i = 0; i < 3; i++)
                if (Ui.Button(new Rect(x + i * 116f, y, 108f, 32f), Loc.T(kinds[i]), false, 14, fbKind == i))
                    fbKind = i;
            y += 42f;

            Ui.Text(new Rect(x, y, 120f, 30f), Loc.T("fb_rating"), 14, Ui.Bone, TextAnchor.MiddleLeft);
            for (int s = 1; s <= 5; s++)
                if (Ui.Button(new Rect(x + 124f + (s - 1) * 44f, y, 38f, 30f), s + "★", false, 14, fbRating == s))
                    fbRating = s;
            y += 40f;

            fbText = GUI.TextArea(new Rect(x, y, cw, 120f), fbText ?? "", 800);
            y += 132f;

            if (!string.IsNullOrEmpty(fbStatus))
                Ui.Text(new Rect(x, y, cw - 150f, 36f), fbStatus, 13, Ui.Turquoise, TextAnchor.MiddleLeft, false, true);

            if (Ui.Button(new Rect(box.xMax - 152f, y, 130f, 40f), Loc.T("fb_send"), true, 17))
            {
                if (string.IsNullOrWhiteSpace(fbText)) fbStatus = Loc.T("fb_empty");
                else
                {
                    fbStatus = Loc.T("fb_sending");
                    string kStr = fbKind == 0 ? "bug" : (fbKind == 1 ? "idea" : "other");
                    accounts.SendFeedback(kStr, fbRating, fbText.Trim(), appVersion, (ok, openedBrowser) =>
                    {
                        fbStatus = openedBrowser ? Loc.T("fb_browser") : (ok ? Loc.T("fb_sent") : Loc.T("acc_offline_now"));
                        if (ok) fbText = "";
                    });
                }
            }
        }

        void DrawLobbyModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.90f));
            float w = 740f, h = 480f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            float x = box.x + 22f, y = box.y + 16f, cw = w - 44f;

            Ui.Title(new Rect(x, y, 360f, 32f), Loc.T("vs_players") + "  ·  " + Loc.T(NetManager.Platform == "mobile" ? "net_pf_mobile" : "net_pf_pc"), 22, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 110f, y, 88f, 32f), net.Active ? Loc.T("net_leave") : Loc.T("close"), false, 14))
            {
                if (net.Active) net.Leave();
                else panel = ModalPanel.None;
                return;
            }
            y += 44f;

            if (!net.Active)
            {
                Ui.Text(new Rect(x, y, 240f, 18f), Loc.T("net_pass"), 12, Ui.Ash);
                roomPwd = Ui.Field(new Rect(x, y + 20f, 200f, 34f), roomPwd, false, 24);
                if (Ui.Button(new Rect(x + 212f, y + 18f, 210f, 38f), Loc.T(string.IsNullOrEmpty(roomPwd) ? "net_host" : "net_host_locked"), true, 16))
                { sfx.Play("tap"); net.HostRoom(chosenHero.Key, roomPwd, chosenMap); }
                y += 70f;

                Ui.Text(new Rect(x, y, 360f, 18f), Loc.T("net_by_address"), 12, Ui.Ash);
                joinAddr = Ui.Field(new Rect(x, y + 20f, 200f, 34f), joinAddr, false, 64);
                if (Ui.Button(new Rect(x + 212f, y + 18f, 120f, 38f), Loc.T("net_join"), false, 16))
                { sfx.Play("tap"); net.JoinRoom(joinAddr, roomPwd); }
                y += 70f;

                Ui.Text(new Rect(x, y, cw, 20f), Loc.T("net_rooms"), 13, Ui.Turquoise, TextAnchor.UpperLeft, true);
                y += 24f;
                if (net.Rooms.Count == 0)
                    Ui.Text(new Rect(x, y, cw, 40f), Loc.T("net_searching"), 13, Ui.Ash);
                else
                {
                    foreach (var rm in net.Rooms.Values)
                    {
                        Rect rr = new Rect(x, y, cw, 40f);
                        Ui.Panel(rr);
                        string lockTag = rm.Locked ? $" [{Loc.T("net_locked")}]" : "";
                        Ui.Text(new Rect(rr.x + 12f, rr.y, 440f, 40f), $"{rm.Name}  ·  {Maps.GetMap(rm.MapKey).GetModeName()}  ({rm.PlayerCount}/10){lockTag}", 14, Ui.Bone, TextAnchor.MiddleLeft);
                        if (Ui.Button(new Rect(rr.xMax - 110f, rr.y + 4f, 100f, 32f), Loc.T("net_join"), true, 15))
                            net.JoinRoom(rm.Ip, roomPwd);
                        y += 46f;
                    }
                }
                if (!string.IsNullOrEmpty(net.StatusMsg))
                    Ui.Text(new Rect(x, box.yMax - 36f, cw, 24f), net.StatusMsg, 13, Ui.Crimson);
            }
            else
            {
                Ui.Title(new Rect(x, y, 420f, 28f), $"{net.RoomName}  ·  {Maps.GetMap(net.MapKey).GetModeName()}", 20, Ui.Turquoise);
                y += 36f;

                foreach (var p in net.Players.Values)
                {
                    Rect pr = new Rect(x, y, cw, 38f);
                    Ui.Panel(pr);
                    Ui.Fill(new Rect(pr.x, pr.y, 5f, pr.height), HeroDb.TeamColor[p.Team]);
                    Ui.Text(new Rect(pr.x + 14f, pr.y, 260f, 38f), $"{p.Name}  ({HeroDb.Find(p.HeroKey).Name})", 15, Ui.Bone, TextAnchor.MiddleLeft, p.IsLocal);
                    Ui.Text(new Rect(pr.x + 290f, pr.y, 120f, 38f), p.Ready ? Loc.T("net_ready") : Loc.T("net_not_ready"), 13, p.Ready ? Ui.Turquoise : Ui.Ash, TextAnchor.MiddleLeft, true);

                    if (!p.IsLocal && !string.IsNullOrEmpty(p.Uid))
                    {
                        bool isFriend = Settings.Friends.ContainsKey(p.Uid);
                        if (Ui.Button(new Rect(pr.xMax - 106f, pr.y + 5f, 96f, 28f), isFriend ? "✓ " + Loc.T("net_b_friend") : Loc.T("net_b_friend"), false, 12, isFriend))
                        {
                            Settings.Friends[p.Uid] = p.Name;
                            Settings.Save();
                        }
                    }
                    y += 42f;
                }

                float by = box.yMax - 54f;
                if (net.Players.TryGetValue(net.MyId, out var me))
                {
                    if (Ui.Button(new Rect(x, by, 150f, 40f), Loc.T("net_team"), false, 15))
                        net.SetMe(me.HeroKey, 1 - me.Team, me.Ready);
                    if (!net.IsHost && Ui.Button(new Rect(x + 160f, by, 150f, 40f), Loc.T(me.Ready ? "net_ready" : "net_not_ready"), me.Ready, 15))
                        net.SetMe(me.HeroKey, me.Team, !me.Ready);
                }
                if (net.IsHost && Ui.Button(new Rect(box.xMax - 182f, by, 160f, 40f), Loc.T("net_start"), true, 18))
                { sfx.Play("tap"); net.HostStartMatch(); }
            }
        }

        void DrawHeroSwapModal()
        {
            if (match?.Player == null) { panel = ModalPanel.None; return; }
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.85f));
            float w = 640f, h = 340f + Mathf.Max(0, Mathf.CeilToInt(HeroDb.Heroes.Length / 4f) - 2) * 104f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            float x = box.x + 22f, y = box.y + 16f, cw = w - 44f;

            bool instant = match.Player.Alive && match.InSpawn(match.Player);
            Ui.Title(new Rect(x, y, 360f, 32f), Loc.T("change_hero"), 24, Ui.Gold);
            if (Ui.Button(new Rect(box.xMax - 104f, y, 84f, 32f), Loc.T("close"), false, 14))
            {
                panel = ModalPanel.None;
                if (state == GameState.Playing && !touchMode) LockCursor();
                return;
            }
            y += 36f;
            Ui.Text(new Rect(x, y, cw, 22f), Loc.T(instant ? "pick_now" : (match.Player.Alive ? "pick_next" : "pick_dead")), 13, Ui.Turquoise);
            y += 32f;

            float hw = (cw - 3f * 10f) / 4f;
            for (int i = 0; i < HeroDb.Heroes.Length; i++)
            {
                var hero = HeroDb.Heroes[i];
                Rect hr = new Rect(x + (i % 4) * (hw + 10f), y + (i / 4) * 104f, hw, 94f);
                bool cur = hero.Key == match.Player.Hero.Key;
                if (Ui.Button(hr, "", false, 15, cur))
                {
                    sfx.Play("tap");
                    chosenHero = hero;
                    if (instant)
                    {
                        match.Player.ChangeHero(hero);
                        match.Player.SetFirstPerson(!Settings.ThirdPerson);
                    }
                    else match.NextHero = hero;
                    panel = ModalPanel.None;
                    if (state == GameState.Playing && !touchMode) LockCursor();
                }
                Avatars.DrawHero(new Rect(hr.center.x - 22f, hr.y + 10f, 44f, 44f), hero, cur ? Ui.Gold : Ui.Hairline);
                Ui.Text(new Rect(hr.x + 4f, hr.y + 58f, hr.width - 8f, 28f), hero.Name, 14, cur ? Ui.Gold : Ui.Bone, TextAnchor.MiddleCenter, true);
            }
        }

        void DrawModeHelpModal()
        {
            Ui.Fill(new Rect(0f, 0f, Ui.VW, Ui.VH), new Color(0.02f, 0.05f, 0.06f, 0.80f));
            float w = 480f, h = 230f;
            Rect box = new Rect((Ui.VW - w) * 0.5f, (Ui.VH - h) * 0.5f, w, h);
            Ui.Panel(box);
            var map = Maps.GetMap();
            Ui.Title(new Rect(box.x + 24f, box.y + 20f, w - 48f, 32f), Loc.Tf("mode_how", map.GetModeName()), 22, Ui.Gold);
            Ui.Text(new Rect(box.x + 24f, box.y + 62f, w - 48f, 88f), Loc.T("mhelp_" + map.Mode), 15, Ui.Bone, TextAnchor.UpperLeft, false, true);
            if (Ui.Button(new Rect(box.center.x - 90f, box.yMax - 58f, 180f, 42f), Loc.T("play_big"), true, 18))
            {
                sfx.Play("tap");
                panel = ModalPanel.None;
                if (!touchMode) LockCursor();
            }
        }

        void DrawToggleRow(ref float y, float x, float w, string labelText, ref bool val)
        {
            Ui.Text(new Rect(x, y, w - 120f, 32f), labelText, 15, Ui.Bone, TextAnchor.MiddleLeft);
            if (Ui.Button(new Rect(x + w - 110f, y, 110f, 32f), Loc.T(val ? "on" : "off"), false, 14, val))
            { sfx.Play("tap"); val = !val; Settings.Save(); }
            y += 38f;
        }

        void DrawSliderRow(ref float y, float x, float w, string labelText, ref float val, float min, float max, string fmt)
        {
            Ui.Text(new Rect(x, y, 210f, 30f), labelText, 15, Ui.Bone, TextAnchor.MiddleLeft);
            float nv = Ui.Slider(new Rect(x + 220f, y, w - 300f, 30f), val, min, max);
            if (!Mathf.Approximately(nv, val)) { val = nv; Settings.Save(); }
            Ui.Text(new Rect(x + w - 72f, y, 72f, 30f), string.Format(fmt, val), 14, Ui.Turquoise, TextAnchor.MiddleRight, true);
            y += 36f;
        }

        void DrawPerfOverlay()
        {
            if (Settings.Perf <= 0) return;
            float ms = 1000f / Mathf.Max(1f, currentFps);
            string line = $"FPS {currentFps:0} ({ms:0.1} ms)";
            if (Settings.Perf >= 2)
            {
                long memMb = GC.GetTotalMemory(false) / (1024 * 1024);
                line += $"  ·  Managed {memMb} MB  ·  VRAM {SystemInfo.graphicsMemorySize} MB";
                if (SystemInfo.batteryLevel >= 0f)
                    line += $"  ·  {Loc.T("bat_short")} {Mathf.RoundToInt(SystemInfo.batteryLevel * 100f)}%";
            }
            float w = Settings.Perf >= 2 ? 430f : 165f;
            Rect r = new Rect(Ui.Safe.xMax - w - 14f, Ui.Safe.y + 56f, w, 24f);
            Ui.Fill(r, new Color(0f, 0f, 0f, 0.48f));
            Ui.Text(new Rect(r.x + 8f, r.y, r.width - 16f, r.height), line, 12, Ui.Ash, TextAnchor.MiddleRight);
        }
    }
}
