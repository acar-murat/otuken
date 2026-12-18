using System.Collections.Generic;
using Otuken.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Otuken.AI
{
    /// <summary>
    /// Path following for one bot (SPEC 5.5.4). Paths come from the baked NavMesh (UnityEngine.AI) that World builds;
    /// if that query fails it asks IWorldQuery.FindPath, and with no mesh at all it walks straight at the goal.
    /// Re-paths when the goal moves more than 1.5 m, every 0.6 s, or when the nav version changes.
    /// </summary>
    public sealed class NavPather
    {
        const int MaxCorners = 64;
        const float SnapDistance = 2f;

        readonly NavMeshPath _path = new NavMeshPath();
        readonly Vector3[] _cornerBuf = new Vector3[MaxCorners];
        readonly List<Vector3> _corners = new List<Vector3>(MaxCorners);
        int _next;
        Vector3 _goal;
        float _pathTime = -999f;
        int _navVersion = -1;
        bool _has;

        public void Clear()
        {
            _has = false;
            _corners.Clear();
            _next = 0;
        }

        /// <summary>Ground direction (normalised, y = 0) to walk this think toward goal.</summary>
        public Vector3 Steer(Vector3 from, Vector3 goal, float now, IWorldQuery world)
        {
            int version = world != null ? world.NavVersion : 0;
            if (!_has || Flat(goal - _goal).sqrMagnitude > BotTuning.RepathMove * BotTuning.RepathMove
                || now - _pathTime >= BotTuning.RepathEvery || version != _navVersion)
            {
                _goal = goal;
                _pathTime = now;
                _navVersion = version;
                _has = Build(from, goal, world);
                _next = 0;
            }

            if (_has)
            {
                while (_next < _corners.Count && Flat(_corners[_next] - from).magnitude <= BotTuning.WaypointReach) _next++;
                if (_next < _corners.Count) return Flat(_corners[_next] - from).normalized;
            }
            return Flat(goal - from).normalized;
        }

        bool Build(Vector3 from, Vector3 to, IWorldQuery world)
        {
            _corners.Clear();
            if (world != null && !world.IsReady) return false;
            if (NavMesh.SamplePosition(from, out var a, SnapDistance, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var b, SnapDistance, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path) && _path.status != NavMeshPathStatus.PathInvalid)
            {
                int n = _path.GetCornersNonAlloc(_cornerBuf);
                for (int i = 0; i < n; i++) _corners.Add(_cornerBuf[i]);
                if (n > 0) return true;
            }
            return world != null && world.FindPath(from, to, _corners) && _corners.Count > 0;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
