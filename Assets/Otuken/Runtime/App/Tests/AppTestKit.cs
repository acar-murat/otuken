using System;
using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;
using Otuken.World;

namespace Otuken.App.Tests
{
    /// <summary>
    /// The physical world of a real map without the engine: World's analytic height field and wall/obstacle/bush
    /// geometry (the same pure classes WorldService answers from), a straight-line "nav mesh" and the camp spawns.
    /// </summary>
    sealed class HeadlessWorld : IWorldQuery, IWorldFx
    {
        readonly MapDef _def;
        readonly HeightField _ground;
        readonly WorldGeometry _geo;
        public int Digs;

        public HeadlessWorld(string mapKey, int seed)
        {
            _def = MapCatalog.Get(mapKey);
            var layout = MapLayout.Parse(_def.Grid, _def.KutTree);
            _ground = new HeightField(_def);
            _geo = new WorldGeometry(_ground);
            foreach (var w in layout.Walls) _geo.AddWall(w, w.IsStone ? _geo.WallFoot(w) : _ground.BaseHeight(w.X, w.Z));
            foreach (var o in layout.Obstacles) _geo.AddObstacle(o, _ground.BaseHeight(o.X, o.Z));
            foreach (var b in layout.Bushes) _geo.AddBush(b);
            Map = new MapInfo
            {
                Key = _def.Key, Mode = _def.Mode, Seed = seed,
                KitX = layout.Kits.ConvertAll(k => k.X).ToArray(),
                KitZ = layout.Kits.ConvertAll(k => k.Z).ToArray(),
                KitBig = layout.Kits.ConvertAll(k => k.Big).ToArray(),
            };
        }

        public MapInfo Map { get; }
        public bool IsReady => true;
        public int NavVersion => 1;
        public event Action<CraterInfo> Dug;

        public float GroundHeight(float x, float z) => _ground.Height(x, z);
        public float BaseHeight(float x, float z) => _ground.BaseHeight(x, z);
        public bool LineOfSight(Vector3 a, Vector3 b) => !_geo.Blocked(a.x, a.y, a.z, b.x, b.y, b.z);
        public bool IsConcealedFrom(Vector3 target, int targetTeam, Vector3 viewer, int viewerTeam) =>
            _geo.ConcealedFrom(viewer.x, viewer.z, viewerTeam, target.x, target.z, targetTeam);
        public bool CanSee(Vector3 eye, int viewerTeam, Vector3 target, int targetTeam) =>
            !IsConcealedFrom(target, targetTeam, eye, viewerTeam) && LineOfSight(eye, target);

        public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out Vector3 point, out Vector3 normal)
        {
            var d = direction.normalized;
            bool hit = _geo.Raycast(origin.x, origin.y, origin.z, d.x, d.y, d.z, maxDistance, out float t, out float nx, out float ny, out float nz);
            point = origin + d * t;
            normal = new Vector3(nx, ny, nz);
            return hit;
        }

        public Vector3 ClampToField(Vector3 p, float radius)
        {
            float hx = HeightField.HX - radius, hz = HeightField.HZ - radius;
            return new Vector3(Mathf.Clamp(p.x, -hx, hx), p.y, Mathf.Clamp(p.z, -hz, hz));
        }

        public void Dig(float x, float z, float radiusFlat)
        {
            _ground.Dig(x, z, radiusFlat, out _, out _, out _, out _);
            Digs++;
            Dug?.Invoke(new CraterInfo(x, z, radiusFlat));
        }

        public bool FindPath(Vector3 from, Vector3 to, List<Vector3> corners)
        {
            corners.Clear();
            corners.Add(from);
            corners.Add(to);
            return true;
        }

        public bool SnapToNav(Vector3 p, float maxDistance, out Vector3 snapped) { snapped = p; return true; }

        public Vector3 SpawnPoint(int team, int slot)
        {
            P2 p = _def.Mode == GameMode.Ffa || team > 1 ? HeightField.FfaCandidate(team * 5 + slot) : HeightField.SpawnSlot(team, slot);
            return new Vector3(p.X, _ground.Height(p.X, p.Z), p.Z);
        }

        public void SetObjectiveColor(Color c) { }
        public void ClearObjectiveColor() { }
        public void SetDusk(float t) { }
    }

    sealed class FakeUi : IUiBridge
    {
        public readonly List<ScreenId> Shown = new List<ScreenId>();
        public void ShowScreen(ScreenId screen) => Shown.Add(screen);
        public void ShowToast(string locKey, params object[] args) { }
        public void SetLoading(float progress01, string locKey) { }
        public event Action<MatchRequest> PlayRequested { add { } remove { } }
        public event Action<string> HeroChangeRequested { add { } remove { } }
        public event Action PauseToggled { add { } remove { } }
        public event Action LeaveMatchRequested { add { } remove { } }
        public event Action QuitRequested { add { } remove { } }
    }

    sealed class FakeInput : IInputSource
    {
        public bool Enabled { get; set; }
        public PlayerCommand ReadCommand(IUnit localUnit) => new PlayerCommand { Yaw = localUnit.Yaw };
    }

    sealed class FakeLobby : ILobbyService
    {
        public bool InRoom => false;
        public bool IsHost => false;
        public string RoomName => "";
        public IReadOnlyList<SeatInfo> Seats => Array.Empty<SeatInfo>();
        public int LocalSeat => -1;
        public IReadOnlyList<RoomInfo> DiscoveredRooms => Array.Empty<RoomInfo>();
        public void Host(string heroKey, string password, string mapKey) { }
        public void Join(string address, string password) { }
        public void Leave() { }
        public void SetMe(string heroKey, int team, bool ready) { }
        public void StartMatch(Difficulty botDifficulty) { }
        public event Action Changed { add { } remove { } }
        public event Action<string> Refused { add { } remove { } }
    }

    /// <summary>A bridge whose host-side events tests can raise (join in progress, leavers).</summary>
    sealed class ScriptedNet : INetBridge
    {
        public NetRole Role { get; set; } = NetRole.Host;
        public bool IsAuthority => Role != NetRole.Client;
        public int LocalSeat => -1;
        public List<SeatInfo> Seats = new List<SeatInfo>();
        public IReadOnlyList<SeatInfo> Roster => Seats;
        public void SubmitLocalCommand(PlayerCommand cmd) { }
        public bool TryGetRemoteCommand(int seat, out PlayerCommand cmd) { cmd = default; return false; }
        public void ReportLoaded() { }
        public event Action<int> SeatLeft;
        public event Action<int> SeatJoined;
        public event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting { add { } remove { } }
        public void Join(int seat) => SeatJoined?.Invoke(seat);
        public void Leave(int seat) => SeatLeft?.Invoke(seat);
    }

    sealed class NoModels : IModelLibrary
    {
        public IHeroVisual SpawnHero(HeroDefinition hero, Transform parent, Color teamColor) => null;
    }

    /// <summary>A bot body without the engine: rules state plus a position the test moves by the brain's commands.</summary>
    sealed class FakeUnit : IUnit
    {
        public readonly Combatant C = new Combatant();
        public Vector3 Pos, Vel;
        public float YawRad, PitchRad;
        public string Name = "";

        public int Index => C.Index;
        public Combatant State => C;
        public HeroDefinition Hero => null;      // ScriptableObjects need the engine; brains then skip ability rules
        public string DisplayName => Name;
        public bool IsHuman => false;
        public bool IsLocal => false;
        public bool IsBot => true;
        public Transform Transform => null;
        public Vector3 Position => Pos;
        public Vector3 Velocity => Vel;
        public float Yaw => YawRad;
        public float Pitch => PitchRad;
        public float Radius => 0.45f;
        public Vector3 Eye => Pos + Vector3.up * WorldConst.EyeHeight;
        public Vector3 Chest => Pos + Vector3.up * WorldConst.ChestHeight;
        public Vector3 AimDirection => new Vector3(Mathf.Sin(YawRad) * Mathf.Cos(PitchRad), Mathf.Sin(PitchRad), Mathf.Cos(YawRad) * Mathf.Cos(PitchRad));
        public bool IsDashing => false;
        public float Cooldown(AbilitySlot slot) => 0f;
    }

    /// <summary>A minimal match view over fake units on a headless world (control point at the centre).</summary>
    sealed class FakeMatch : IMatchView, IUnitQuery
    {
        public readonly List<FakeUnit> Bodies = new List<FakeUnit>();
        readonly List<IUnit> _views = new List<IUnit>();

        public FakeMatch(MatchRequest request, IWorldQuery world) { Request = request; World = world; }

        public FakeUnit Add(int index, int team, string heroKey, Vector3 at)
        {
            var u = new FakeUnit { Pos = at, Name = "Bot " + index, YawRad = MatchRules.SpawnYaw(team) };
            var spec = HeroCatalog.Get(heroKey);
            u.C.ApplyHero(spec.Stats, spec.Passive);
            u.C.Index = index;
            u.C.Team = team;
            KillRules.Respawn(u.C);
            Bodies.Add(u);
            _views.Add(u);
            return u;
        }

        public MatchRequest Request { get; }
        public GameMode Mode => Request.Mode;
        public NetRole Role => NetRole.Offline;
        public float Time { get; set; }
        public float TimeLeft => 600f - Time;
        public bool IsOver => false;
        public int Winner => -2;
        public IUnitQuery Units => this;
        public IWorldQuery World { get; }
        public ObjectiveHud Hud(int team) => default;
        public Vector3 GoalFor(IUnit unit, Vector2 offset) => new Vector3(offset.x, World.GroundHeight(offset.x, offset.y), offset.y);
        public void ReadyKits(List<Vector3> positions, List<bool> big) { positions.Clear(); big.Clear(); }

        IReadOnlyList<IUnit> IUnitQuery.Units => _views;
        public IUnit LocalUnit => null;

        public void FoesIn(IUnit of, Vector3 center, float radius, List<IUnit> results)
        {
            results.Clear();
            foreach (var u in Bodies) if (u.C.Alive && u.C.Team != of.State.Team && Dist(u.Pos, center) <= radius) results.Add(u);
        }

        public void AlliesIn(IUnit of, Vector3 center, float radius, List<IUnit> results)
        {
            results.Clear();
            foreach (var u in Bodies) if (u.C.Alive && u.C.Team == of.State.Team && Dist(u.Pos, center) <= radius) results.Add(u);
        }

        public IUnit Pick(IUnit caster, bool foes, float range, float halfAngle, bool needLineOfSight) => null;

        public int CountNear(IUnit of, float radius, bool foes, float belowHealthFraction = 2f)
        {
            int n = 0;
            foreach (var u in Bodies)
                if (!ReferenceEquals(u, of) && u.C.Alive && (u.C.Team != of.State.Team) == foes && Dist(u.Pos, of.Position) <= radius && u.C.TotalFraction < belowHealthFraction) n++;
            return n;
        }

        static float Dist(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return Mathf.Sqrt(dx * dx + dz * dz); }
    }
}
