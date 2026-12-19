using System;
using System.Collections;
using System.Collections.Generic;
using Otuken.Core;
using Unity.AI.Navigation;
using UnityEngine;

namespace Otuken.World
{
    /// <summary>
    /// The physical world of one map: builds it behind the loading screen (SPEC 6.7.10) and answers
    /// <see cref="IWorldQuery"/>. App creates it with <see cref="Create"/> and registers it; destroy the game
    /// object to tear the map down (the running nav bake is cancelled first).
    /// </summary>
    public sealed class WorldService : MonoBehaviour, IWorldQuery, IWorldFx
    {
        public static readonly Color Team0 = new Color(0.25f, 0.85f, 0.80f), Team1 = new Color(1.0f, 0.36f, 0.28f),
            Neutral = new Color(0.91f, 0.71f, 0.29f);

        MapDef _def;
        MapLayout _layout;
        HeightField _ground;
        WorldGeometry _geo;
        MaterialCache _mats;
        TerrainBuilder _terrain;
        WorldNav _nav;
        WorldLighting _lighting;
        Mesh _backdrop;
        Light _objectiveLight;
        bool _built;

        public MapInfo Map { get; private set; }
        public MapDef Definition => _def;
        public MapLayout Layout => _layout;
        public WorldGeometry Geometry => _geo;
        public WorldLighting Lighting => _lighting;
        public bool IsReady => _built && _nav != null && _nav.Version > 0;
        /// <summary>0..1 while building, for the loading bar.</summary>
        public float BuildProgress { get; private set; }
        public int NavVersion => _nav?.Version ?? 0;
        public event Action<CraterInfo> Dug;

        /// <summary>Create the world for a map key (unknown keys fall back to Ötüken) and start building it.</summary>
        public static WorldService Create(string mapKey, int seed, Transform parent = null, bool backdrop = true)
        {
            var go = new GameObject("World");
            if (parent != null) go.transform.SetParent(parent, false);
            var w = go.AddComponent<WorldService>();
            w.Init(mapKey, seed);
            w.StartCoroutine(w.Build(backdrop));
            return w;
        }

        // The pure parts are ready at once, so height and sight queries work from the first frame.
        void Init(string mapKey, int seed)
        {
            _def = MapCatalog.Get(mapKey);
            _layout = MapLayout.Parse(_def.Grid, _def.KutTree);
            _ground = new HeightField(_def);
            _geo = new WorldGeometry(_ground);
            _mats = new MaterialCache();
            Map = new MapInfo
            {
                Key = _def.Key, Mode = _def.Mode, Seed = seed, SunR = _def.SunR, SunG = _def.SunG, SunB = _def.SunB,
                FlagHomeX = _def.Flags.Length == 2 ? new[] { _def.Flags[0].X, _def.Flags[1].X } : new[] { -43f, 43f },
                EscortPathX = Array.ConvertAll(_def.Path, p => p.X),
                EscortPathZ = Array.ConvertAll(_def.Path, p => p.Z),
                KitX = _layout.Kits.ConvertAll(k => k.X).ToArray(),
                KitZ = _layout.Kits.ConvertAll(k => k.Z).ToArray(),
                KitBig = _layout.Kits.ConvertAll(k => k.Big).ToArray(),
            };
        }

        IEnumerator Build(bool backdrop)
        {
            var ground = _mats.Get(new Color(0.47f, 0.52f, 0.30f), 0.08f);
            _terrain = new TerrainBuilder(transform, _ground, _def, ground);
            if (backdrop) _backdrop = TerrainBuilder.BuildBackdrop(transform, _mats.Get(new Color(0.36f, 0.40f, 0.26f), 0.05f));
            _lighting = new WorldLighting(transform, _def);
            BuildProgress = 0.3f;
            yield return null;

            var props = new GameObject("Props").transform;
            props.SetParent(transform, false);
            var pb = new PropBuilder(props, _mats, _geo);
            var navSurface = gameObject.AddComponent<NavMeshSurface>();
            _nav = new WorldNav(navSurface, _ground);
            int seed = 0;
            foreach (var w in _layout.Walls)
            {
                pb.Wall(w);
                _nav.AddWall(w, w.IsStone ? _geo.WallFoot(w) : _ground.BaseHeight(w.X, w.Z));
            }
            BuildProgress = 0.5f;
            yield return null;
            foreach (var o in _layout.Obstacles)
            {
                pb.Obstacle(o, seed++);
                _nav.AddCylinder(o.X, o.Z, o.Radius, _ground.BaseHeight(o.X, o.Z));
            }
            foreach (var b in _layout.Bushes) pb.BushAt(b, seed++);
            foreach (var a in _layout.Herd) pb.Animal(a, seed++);
            BuildProgress = 0.7f;
            yield return null;

            BuildLandmarks(pb);
            StaticBatchingUtility.Combine(props.gameObject);
            BuildProgress = 0.85f;
            yield return null;

            _nav.BakeNow();
            _built = true;
            while (_nav.Version == 0) yield return null;
            BuildProgress = 1f;
        }

        void BuildLandmarks(PropBuilder pb)
        {
            // Camps: two whole yurts each outside the clamp, facing the centre, felt band in team colour; emblem disc.
            for (int team = 0; team < 2; team++)
            {
                float s = team == 0 ? -1f : 1f;
                var col = team == 0 ? Team0 : Team1;
                pb.FlatDisc("Camp" + team, 50f * s, 0f, 3.8f, Color.Lerp(new Color(0.47f, 0.52f, 0.30f), col, 0.45f));
                for (int k = -1; k <= 1; k += 2)
                {
                    float x = 59.5f * s, z = 4.5f * k;
                    pb.Yurt(pb.Holder("CampYurt", x, _ground.BaseHeight(x, z), z, Mathf.Atan2(-x, -z) * Mathf.Rad2Deg), col);
                }
            }
            switch (_def.Mode)
            {
                case GameMode.Control:
                    pb.FlatDisc("SacredCircle", 0f, 0f, HeightField.PointR, Neutral * 0.8f, 0.02f);
                    pb.FlatDisc("SacredInner", 0f, 0f, HeightField.PointR - 0.25f, new Color(0.47f, 0.52f, 0.30f), 0.03f);
                    _objectiveLight = pb.Omni(transform, new Vector3(0f, _ground.BaseHeight(0f, 0f) + 3.4f, 0f), Neutral, 8f, 1.4f);
                    break;
                case GameMode.Ctf:
                    for (int team = 0; team < 2; team++)
                    {
                        float s = team == 0 ? -1f : 1f;
                        var col = team == 0 ? Team0 : Team1;
                        var f = _def.Flags[team];
                        pb.FlatDisc("Home" + team, f.X, f.Z, 2.1f, Color.Lerp(new Color(0.47f, 0.52f, 0.30f), col, 0.6f));
                        pb.SolidBox("Stele" + team, 54.5f * s, 0f, 90f, new Vector3(1.6f, 4.2f, 1.4f), 2.0f, new Color(0.50f, 0.50f, 0.48f));
                        var altar = pb.Holder("Altar" + team, 39f * s, _ground.BaseHeight(39f * s, 0f), 0f);
                        pb.Part(PrimitiveType.Cube, altar, new Vector3(0f, 0.4f, 0f), new Vector3(1.2f, 0.8f, 0.8f), new Color(0.50f, 0.48f, 0.44f));
                    }
                    foreach (var k in _def.Kurgans)
                        for (int i = 0; i < 12; i++)
                        {
                            float a = i * Mathf.PI / 6f, x = k.X + Mathf.Cos(a) * 0.75f * k.R, z = k.Z + Mathf.Sin(a) * 0.75f * k.R;
                            pb.Part(PrimitiveType.Sphere, pb.Holder("KurganStone", x, _ground.BaseHeight(x, z), z), Vector3.zero,
                                new Vector3(0.45f, 0.35f, 0.4f), new Color(0.52f, 0.50f, 0.46f), shadows: false);
                        }
                    var river = pb.Holder("Orkhon", 0f, 0.4f, -46.5f);
                    pb.Part(PrimitiveType.Cube, river, Vector3.zero, new Vector3(130f, 0.1f, 5f), Color.white, shadows: false,
                        mat: _mats.Get(new Color(0.3f, 0.5f, 0.62f), 0.92f, 0.3f));
                    break;
                case GameMode.Escort:
                    var path = _def.Path;
                    float len = HeightField.PathLength(path);
                    pb.Ribbon("Route", path, 2.3f, new Color(0.62f, 0.52f, 0.30f));
                    var p0 = HeightField.PathPoint(path, 0f, out var d0);
                    var p1 = HeightField.PathPoint(path, len, out var d1);
                    pb.Arch("StartArch", p0, d0, Team0);
                    pb.Arch("EndArch", p1, d1, Team1);
                    foreach (float frac in new[] { 0.3f, 0.62f })
                    {
                        var cp = HeightField.PathPoint(path, len * frac, out var cd);
                        float x = cp.X - cd.Z * 1.6f, z = cp.Z + cd.X * 1.6f;
                        var post = pb.Holder("Checkpoint", x, _ground.Height(x, z), z);
                        pb.Part(PrimitiveType.Cylinder, post, new Vector3(0f, 1.1f, 0f), new Vector3(0.25f, 1.1f, 0.25f), new Color(0.40f, 0.28f, 0.17f));
                    }
                    var forge = pb.Holder("Forge", -52f, _ground.BaseHeight(-52f, 9f), 9f);
                    pb.Part(PrimitiveType.Cube, forge, new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 1.2f), new Color(0.3f, 0.28f, 0.26f));
                    pb.Part(PrimitiveType.Sphere, forge, new Vector3(0f, 1.3f, 0f), new Vector3(0.7f, 0.5f, 0.7f), Color.white, mat: _mats.Emissive(new Color(1f, 0.5f, 0.15f), 3f));
                    pb.Omni(forge, new Vector3(0f, 1.8f, 0f), new Color(1f, 0.6f, 0.3f), 6f, 1.6f);
                    var rng = new System.Random(840);
                    var iron = _mats.Get(new Color(0.32f, 0.30f, 0.30f), 0.55f, 0.7f);
                    for (int i = 0; i < 20; i++)
                    {
                        float z = -40f + 4.2f * i;
                        if (Mathf.Abs(z) < 2.5f) continue;
                        float h = 12f + (float)rng.NextDouble() * 10f, x = 63f + (float)rng.NextDouble() * 5f;
                        var size = new Vector3(5f + (float)rng.NextDouble() * 3f, h, 4f + (float)rng.NextDouble() * 2f);
                        pb.Part(PrimitiveType.Cube, pb.Holder("IronMountain", x, _ground.BaseHeight(x, z), z), new Vector3(0f, h * 0.5f, 0f), size, Color.white, mat: iron);
                    }
                    var cleft = pb.Holder("MoltenCleft", 65f, 3f, 0f);
                    pb.Part(PrimitiveType.Cube, cleft, Vector3.zero, new Vector3(6f, 6f, 1.6f), Color.white, shadows: false, mat: _mats.Emissive(new Color(1f, 0.42f, 0.12f), 2f));
                    pb.Omni(transform, new Vector3(61f, 3f, 0f), new Color(1f, 0.42f, 0.12f), 12f, 2f);
                    var wolf = pb.Holder("WolfStone", 52f, _ground.BaseHeight(52f, -10f), -10f);
                    pb.Part(PrimitiveType.Sphere, wolf, new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.3f, 1.5f), new Color(0.5f, 0.49f, 0.46f));
                    pb.Part(PrimitiveType.Cube, wolf, new Vector3(0f, 1.6f, 0f), new Vector3(0.35f, 0.7f, 1.0f), new Color(0.45f, 0.44f, 0.42f));
                    break;
            }
        }

        void Update()
        {
            if (_nav != null) _nav.Tick(Time.unscaledTime);
        }

        void OnDestroy()
        {
            StopAllCoroutines();
            _nav?.Dispose();
            _terrain?.Dispose();
            _lighting?.Dispose();
            if (_backdrop != null) Destroy(_backdrop);
            _mats?.Dispose();
        }

        /// <summary>Kut Tree light: gold when neutral, the owner's colour after a capture (SPEC 6.4.5).</summary>
        public void SetObjectiveColor(Color c)
        {
            if (_objectiveLight != null) _objectiveLight.color = c;
        }

        /// <summary>Kut Tree light back to neutral gold.</summary>
        public void ClearObjectiveColor() => SetObjectiveColor(Neutral);

        /// <summary>0 = match daylight, 1 = home-screen dusk (SPEC 6.6.4).</summary>
        public void SetDusk(float t) => _lighting?.SetDusk(t);

        // ---- IWorldQuery ----

        public float GroundHeight(float x, float z) => _ground.Height(x, z);
        public float BaseHeight(float x, float z) => _ground.BaseHeight(x, z);

        /// <summary>Clear geometric sight: no ground, wall or obstacle between the points. Bushes and units are not tested.</summary>
        public bool LineOfSight(Vector3 from, Vector3 to) =>
            !_geo.Blocked(from.x, from.y, from.z, to.x, to.y, to.z);

        /// <summary>
        /// A target in a bush is hidden from an enemy viewer more than 4 m away (SPEC 19.4.13); allies always see
        /// each other.
        /// </summary>
        public bool IsConcealedFrom(Vector3 target, int targetTeam, Vector3 viewer, int viewerTeam) =>
            _geo.ConcealedFrom(viewer.x, viewer.z, viewerTeam, target.x, target.z, targetTeam);

        public bool CanSee(Vector3 eye, int viewerTeam, Vector3 target, int targetTeam) =>
            !IsConcealedFrom(target, targetTeam, eye, viewerTeam) && LineOfSight(eye, target);

        /// <summary>True when a target at <paramref name="target"/> is hidden in a bush from <paramref name="viewer"/> (teams ignored).</summary>
        public bool Concealed(Vector3 viewer, Vector3 target) => _geo.Concealed(viewer.x, viewer.z, target.x, target.z);

        public bool InBush(Vector3 p) => _geo.InBush(p.x, p.z);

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
            _ground.Dig(x, z, radiusFlat, out int ix0, out int iz0, out int ix1, out int iz1);
            _terrain?.Refresh(ix0, iz0, ix1, iz1);
            _nav?.RequestRebake(Time.unscaledTime);
            Dug?.Invoke(new CraterInfo(x, z, radiusFlat));
        }

        /// <summary>Fill every crater back in (between matches, SPEC 3.12.4).</summary>
        public void ResetCraters()
        {
            _ground.ResetCraters();
            _terrain?.Refresh(0, 0, HeightField.W - 1, HeightField.H - 1);
            _nav?.RequestRebake(Time.unscaledTime);
        }

        public bool FindPath(Vector3 from, Vector3 to, List<Vector3> corners)
        {
            if (_nav != null) return _nav.FindPath(from, to, corners);
            corners.Clear();
            return false;
        }

        public bool SnapToNav(Vector3 p, float maxDistance, out Vector3 snapped)
        {
            if (_nav != null) return _nav.Snap(p, maxDistance, out snapped);
            snapped = p;
            return false;
        }

        /// <summary>
        /// Teams 0 and 1: the five camp slots (SPEC 6.2.3). Free-for-all sides (team 2+, or any team in FFA): one of
        /// the 16 candidates (SPEC 7.6.2) snapped to the nav mesh within 8 m; Gameplay picks the farthest one.
        /// </summary>
        public Vector3 SpawnPoint(int team, int slot)
        {
            P2 p = _def.Mode == GameMode.Ffa || team > 1 ? HeightField.FfaCandidate(team * 5 + slot) : HeightField.SpawnSlot(team, slot);
            var v = new Vector3(p.X, _ground.Height(p.X, p.Z), p.Z);
            if ((_def.Mode == GameMode.Ffa || team > 1) && SnapToNav(v, 8f, out var s)) v = s;
            return v;
        }
    }
}
