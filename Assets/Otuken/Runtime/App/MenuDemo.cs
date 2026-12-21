using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;
using Otuken.Gameplay;
using Otuken.World;

namespace Otuken.App
{
    /// <summary>
    /// Runs the 2 v 2 bot match behind the menus (SPEC 7.1.3) on a dusk-lit map with a slow cinematic camera.
    /// Cheaper than a real match: four bots, the sim at 30 Hz (bots think at 10 Hz), and its events on a private hub,
    /// so no HUD, sounds, effects, voice, stats or network traffic. Nothing of it survives <see cref="TearDown"/>:
    /// units, world, nav mesh and camera are released before a real match or the hero preview starts.
    /// Driven from AppRoot.Update; global time is never touched.
    /// </summary>
    public sealed class MenuDemo
    {
        enum State { Idle, Waiting, Building, Running }

        readonly Transform _parent;
        readonly Camera _camera;
        readonly List<DemoSubject> _subjects = new List<DemoSubject>(8);
        readonly MatchEventHub _privateEvents = new MatchEventHub();
        State _state;
        float _wait, _roundT;
        int _round, _seed;
        WorldService _world;
        MatchRunner _runner;
        DemoCamera _cam;

        public bool Active => _state != State.Idle;
        public bool Running => _state == State.Running;
        public MatchSim Sim => _runner != null ? _runner.Sim : null;

        public MenuDemo(Transform parent, Camera camera, int seed)
        {
            _parent = parent;
            _camera = camera;
            _seed = seed;
        }

        /// <param name="wanted">MenuDemoConfig.ShouldRun for the current page.</param>
        public void Update(bool wanted, float dt)
        {
            if (!wanted) { if (Active) TearDown(); return; }
            switch (_state)
            {
                case State.Idle:
                    _state = State.Waiting;
                    _wait = MenuDemoConfig.StartDelay;
                    break;
                case State.Waiting:
                    if ((_wait -= dt) <= 0f) BuildWorld();
                    break;
                case State.Building:
                    if (_world != null && _world.IsReady) StartMatch();
                    break;
                case State.Running:
                    _roundT += dt;
                    if (Sim == null || Sim.IsOver || _roundT >= MenuDemoConfig.RoundSeconds) { NextRound(); break; }
                    StepCamera(dt);
                    break;
            }
        }

        void BuildWorld()
        {
            var request = MenuDemoConfig.Request(_round, _seed + _round * 7919, key => MapCatalog.Get(key).Mode);
            _world = WorldService.Create(request.MapKey, request.Seed, _parent);
            _world.gameObject.name = "Menu Demo World";
            _world.SetDusk(1f);
            _state = State.Building;
        }

        void StartMatch()
        {
            var request = MenuDemoConfig.Request(_round, _seed + _round * 7919, key => MapCatalog.Get(key).Mode);
            // Gameplay reads the world from the registry while it builds the match; the registration is the
            // demo's own and is removed in TearDown.
            AppServices.RegisterWorld(_world, _world);
            var go = new GameObject("Menu Demo Match");
            go.transform.SetParent(_parent, false);
            _runner = go.AddComponent<MatchRunner>();
            _runner.AttachCamera = false;
            _runner.TickDivider = MenuDemoConfig.TickDivider;
            _runner.Begin(request, null, NetRole.Offline, _privateEvents);
            _world.SetDusk(1f);                      // MatchSim puts matches in daylight; the menus are at dusk (6.6.4)
            _cam = new DemoCamera(request.Seed);
            if (_camera != null) _camera.clearFlags = CameraClearFlags.Skybox;
            _roundT = 0f;
            _state = State.Running;
        }

        void StepCamera(float dt)
        {
            if (_camera == null || _cam == null) return;
            _subjects.Clear();
            foreach (var u in Sim.AllUnits)
                _subjects.Add(new DemoSubject { Position = u.RenderPosition, Yaw = u.Yaw, Alive = u.State.Alive });
            var world = _world;
            _cam.Step(dt, _subjects, world != null ? world.GroundHeight : (System.Func<float, float, float>)null);
            var t = _camera.transform;
            t.position = _cam.Position;
            var dir = _cam.LookAt - _cam.Position;
            if (dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        void NextRound()
        {
            TearDown();
            _round++;
            _state = State.Waiting;
            _wait = 0f;
        }

        /// <summary>Free everything at once: units, summons, world (terrain, props, nav mesh) and the demo camera look.</summary>
        public void TearDown()
        {
            if (_runner != null)
            {
                _runner.End();                       // detaches the bots, destroys unit bodies and summon visuals
                Object.Destroy(_runner.gameObject);
                _runner = null;
            }
            if (_world != null)
            {
                AppServices.UnregisterWorld(_world, _world);
                // Disable first so the nav mesh data is removed now, before a real match bakes its own.
                _world.gameObject.SetActive(false);
                Object.Destroy(_world.gameObject);
                _world = null;
            }
            if (Services.TryGet<IBotController>(out var bots)) bots.Reset();
            _cam = null;
            _subjects.Clear();
            if (_camera != null) _camera.clearFlags = CameraClearFlags.SolidColor;
            _state = State.Idle;
        }
    }
}
