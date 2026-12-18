using System.Collections.Generic;
using Otuken.Core;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Otuken.World
{
    /// <summary>
    /// Runtime nav mesh (SPEC 5.5). The NavMeshSurface owns the NavMeshData and its registration; the sources are
    /// given explicitly (ground sampled every 0.75 m with craters, every obstacle and wall from 1 m under the ground
    /// to 4 m tall, padded 0.15 m) and the agent numbers are the spec's, not the project's agent type. Bakes run
    /// asynchronously, one at a time; a dig asks for a rebake 0.6 s after the last one.
    /// </summary>
    public sealed class WorldNav
    {
        const float Step = 0.75f, Pad = 0.15f, MinX = -56.5f, MinZ = -36.5f;

        readonly NavMeshSurface _surface;
        readonly HeightField _ground;
        readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>();
        readonly Mesh _mesh;
        readonly int _nx, _nz;
        readonly NavMeshPath _path = new NavMeshPath();
        readonly Vector3[] _corners = new Vector3[256];
        AsyncOperation _bake;
        float _rebakeAt = -1f;
        int _bakedRevision = -1;

        public int Version { get; private set; }
        public bool Baking => _bake != null && !_bake.isDone;

        public WorldNav(NavMeshSurface surface, HeightField ground)
        {
            _surface = surface;
            _ground = ground;
            _surface.agentTypeID = 0;
            _nx = Mathf.CeilToInt(-2f * MinX / Step) + 1;
            _nz = Mathf.CeilToInt(-2f * MinZ / Step) + 1;
            _mesh = new Mesh { name = "NavGround", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var tri = new int[(_nx - 1) * (_nz - 1) * 6];
            int t = 0;
            for (int b = 0; b < _nz - 1; b++)
                for (int a = 0; a < _nx - 1; a++)
                {
                    int q = b * _nx + a;
                    tri[t++] = q; tri[t++] = q + _nx; tri[t++] = q + 1; tri[t++] = q + 1; tri[t++] = q + _nx; tri[t++] = q + _nx + 1;
                }
            SampleGround();
            _mesh.triangles = tri;
            _sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Mesh, sourceObject = _mesh, transform = Matrix4x4.identity, area = 0,
            });
        }

        void SampleGround()
        {
            var v = new Vector3[_nx * _nz];
            for (int b = 0; b < _nz; b++)
                for (int a = 0; a < _nx; a++)
                {
                    float x = Mathf.Min(MinX + a * Step, -MinX), z = Mathf.Min(MinZ + b * Step, -MinZ);
                    v[b * _nx + a] = new Vector3(x, _ground.Height(x, z), z);
                }
            _mesh.vertices = v;
            _mesh.RecalculateBounds();
        }

        public void AddWall(WallDef w, float footY)
        {
            float top = footY + 4f, bottom = footY - 1f;
            AddBox(new Vector3(w.X, (top + bottom) * 0.5f, w.Z), Quaternion.Euler(0f, -w.DirDeg, 0f),
                new Vector3(w.Length + 2f * Pad, top - bottom, w.Thick + 2f * Pad));
        }

        public void AddCylinder(float x, float z, float radius, float groundY)
        {
            // An octagon of radius r + 0.15 is close to a box rotated 22.5 degrees twice; two boxes cover it.
            float r = radius + Pad, side = r * 2f * Mathf.Cos(Mathf.PI / 8f);
            var size = new Vector3(side, 5f, side);
            var c = new Vector3(x, groundY + 1.5f, z);
            AddBox(c, Quaternion.identity, size);
            AddBox(c, Quaternion.Euler(0f, 45f, 0f), size);
        }

        void AddBox(Vector3 centre, Quaternion rot, Vector3 size) =>
            _sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = size, transform = Matrix4x4.TRS(centre, rot, Vector3.one), area = 0,
            });

        static NavMeshBuildSettings Settings()
        {
            var s = NavMesh.GetSettingsByID(0);
            s.agentRadius = 0.5f; s.agentHeight = 1.75f; s.agentClimb = 0.5f; s.agentSlope = 42f;
            s.overrideVoxelSize = true; s.voxelSize = 0.25f; s.minRegionArea = 4f;
            return s;
        }

        /// <summary>Start a bake now (first build). Later bakes go through <see cref="RequestRebake"/>.</summary>
        public void BakeNow()
        {
            if (Baking) return;
            if (_surface.navMeshData == null)
            {
                _surface.navMeshData = new NavMeshData(0) { name = "OtukenNav" };
                _surface.AddData();
            }
            SampleGround();
            _bakedRevision = _ground.Revision;
            var bounds = new Bounds(Vector3.zero, new Vector3(-2f * MinX + 2f, 60f, -2f * MinZ + 2f));
            _bake = NavMeshBuilder.UpdateNavMeshDataAsync(_surface.navMeshData, Settings(), _sources, bounds);
        }

        public void RequestRebake(float now) => _rebakeAt = now + WorldConst.NavRebakeDelay;

        /// <summary>Call every frame. Returns true on the frame a bake finished.</summary>
        public bool Tick(float now)
        {
            bool finished = false;
            if (_bake != null && _bake.isDone)
            {
                _bake = null;
                Version++;
                finished = true;
            }
            if (_rebakeAt >= 0f && now >= _rebakeAt && !Baking && _ground.Revision != _bakedRevision)
            {
                _rebakeAt = -1f;
                BakeNow();
            }
            return finished;
        }

        public bool FindPath(Vector3 from, Vector3 to, List<Vector3> corners)
        {
            corners.Clear();
            if (Version == 0) return false;
            if (!Snap(from, 2f, out var a) || !Snap(to, 4f, out var b)) return false;
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, _path) || _path.status == NavMeshPathStatus.PathInvalid) return false;
            int n = _path.GetCornersNonAlloc(_corners);
            for (int i = 0; i < n; i++) corners.Add(_corners[i]);
            return n > 0;
        }

        public bool Snap(Vector3 p, float maxDistance, out Vector3 snapped)
        {
            if (Version > 0 && NavMesh.SamplePosition(p, out var hit, maxDistance, NavMesh.AllAreas))
            {
                snapped = hit.position;
                return true;
            }
            snapped = p;
            return false;
        }

        /// <summary>Finish or cancel the running bake before the world goes away (SPEC 5.5.3, crash #16).</summary>
        public void Dispose()
        {
            if (_surface != null && _surface.navMeshData != null)
            {
                if (Baking) NavMeshBuilder.Cancel(_surface.navMeshData);
                _surface.RemoveData();
                Object.Destroy(_surface.navMeshData);
                _surface.navMeshData = null;
            }
            Object.Destroy(_mesh);
        }
    }
}
