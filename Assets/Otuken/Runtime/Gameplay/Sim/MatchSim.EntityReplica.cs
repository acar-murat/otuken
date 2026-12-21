using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Short-lived entities in snapshots (SPEC 11.5): the host captures live projectiles and summons, clients keep a
    /// dead-reckoned copy of the projectiles and a body per summon. Also join in progress: a newcomer takes a bot seat.
    /// </summary>
    public sealed partial class MatchSim : IEntityReplicaSource, IEntityReplicaTarget
    {
        readonly ReplicaProjectiles _replicaShots = new ReplicaProjectiles();
        readonly ReplicaSummons _replicaSummons = new ReplicaSummons();
        readonly Dictionary<int, IHeroVisual> _replicaBodies = new Dictionary<int, IHeroVisual>(8);

        /// <summary>Client: the host's projectiles, moved on locally between snapshots (for views and effects).</summary>
        public ReplicaProjectiles ReplicaShots => _replicaShots;
        public int ReplicaSummonCount => _replicaSummons.Count;

        // ---- host -------------------------------------------------------------------------------------------------

        public void CaptureProjectiles(List<ProjectileSnapshot> into)
        {
            into.Clear();
            for (int i = 0; i < _projectiles.Count; i++)
            {
                var p = _projectiles[i];
                if (p.Dead) continue;
                into.Add(new ProjectileSnapshot
                {
                    Id = p.Id, Source = p.Owner != null ? p.Owner.C.Index : -1, Kind = p.Spec.Kind,
                    X = p.Pos.x, Y = p.Pos.y, Z = p.Pos.z, VelX = p.Vel.x, VelY = p.Vel.y, VelZ = p.Vel.z,
                });
            }
        }

        public void CaptureSummons(List<SummonSnapshot> into)
        {
            into.Clear();
            for (int i = 0; i < _summons.Count; i++)
            {
                var s = _summons[i];
                if (s.Dead) continue;
                into.Add(new SummonSnapshot
                {
                    Id = s.Id, Owner = s.Owner != null ? s.Owner.C.Index : -1, Kind = s.Spec.Kind, X = s.Pos.x, Z = s.Pos.z, Yaw = s.Yaw,
                });
            }
        }

        // ---- client -----------------------------------------------------------------------------------------------

        public void ApplyProjectiles(IReadOnlyList<ProjectileSnapshot> live, float matchTime)
        {
            if (IsAuthority) return;
            _replicaShots.Apply(live, matchTime, Time);
        }

        public void ApplySummons(IReadOnlyList<SummonSnapshot> live, float matchTime)
        {
            if (IsAuthority) return;
            _replicaSummons.Apply(live);
            foreach (var e in _replicaSummons.Removed) DropReplicaBody(e.Id);
            foreach (var e in _replicaSummons.Added)
            {
                if (_models == null) continue;
                var owner = UnitAt(e.Owner);
                // Wolves are Asena's; a shade wears its owner's shape (the snapshot carries no shape key).
                string key = e.Kind == SummonKind.SpiritWolf || owner == null ? "asena" : owner.C.HeroKey;
                var def = _roster.Find(key);
                if (def == null) continue;
                var v = _models.SpawnHero(def, _root, TeamColor(owner != null ? owner.C.Team : 0));
                if (v == null) continue;
                v.SetGhost(false, false);
                _replicaBodies[e.Id] = v;
                Events.RaiseFx(new FxCue(FxIds.Spawn, new Vector3(e.X, GroundY(e.X, e.Z), e.Z), TeamColor(owner != null ? owner.C.Team : 0), 0.8f, 0.6f));
            }
        }

        /// <summary>Client tick: projectiles fly on, summon bodies ease toward the newest snapshot.</summary>
        void StepReplicaEntities(float dt)
        {
            _replicaShots.Step(dt);
            _replicaSummons.Step(dt);
            foreach (var e in _replicaSummons.All)
            {
                if (!_replicaBodies.TryGetValue(e.Id, out var v) || v?.Root == null) continue;
                var pos = new Vector3(e.ShownX, GroundY(e.ShownX, e.ShownZ), e.ShownZ);
                float speed = new Vector2(e.X - e.ShownX, e.Z - e.ShownZ).magnitude * 14f;
                v.Root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, e.Yaw * Mathf.Rad2Deg, 0f));
                v.SetLocomotion(speed, true, e.Yaw, 0f);
            }
        }

        void DropReplicaBody(int id)
        {
            if (_replicaBodies.TryGetValue(id, out var v))
            {
                if (v?.Root != null) DestroyObject(v.Root);
                _replicaBodies.Remove(id);
            }
        }

        void ClearReplicaEntities()
        {
            _replicaShots.Clear();
            _replicaSummons.Clear();
            foreach (var v in _replicaBodies.Values) if (v?.Root != null) DestroyObject(v.Root);
            _replicaBodies.Clear();
        }

        // ---- join in progress (host) ------------------------------------------------------------------------------

        /// <summary>
        /// A human joined the running match and took this bot seat: the brain lets go and the seat reads remote
        /// commands from now on (INetBridge.SeatJoined). Hero, team, stats and position stay as the bot left them.
        /// </summary>
        void OnSeatJoined(int seat)
        {
            if (!IsAuthority) return;
            foreach (var u in _units)
            {
                if (u.Seat != seat || u.Human) continue;
                _bots?.Detach(u);
                u.Bot = false;
                u.Human = true;
                u.Local = false;
                SeatTakeover.MakeHuman(u.C);
                u.Name = SeatTakeover.NameFor(_net?.Roster, seat, u.Name);
                // Keep looking where the bot looked; no buttons until the newcomer's first command arrives.
                u.Cmd = new PlayerCommand { Yaw = u.YawRad, Pitch = u.PitchRad };
            }
        }

        /// <summary>Destroy now in edit mode (EditMode tests, editor tools), at the end of the frame in play mode.</summary>
        internal static void DestroyObject(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
