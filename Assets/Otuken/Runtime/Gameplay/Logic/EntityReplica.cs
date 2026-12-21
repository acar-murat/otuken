using System.Collections.Generic;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Client copy of the host's live projectiles (SPEC 11.5.2). Every snapshot carries the whole live set: ids not in
    /// it are gone. Between snapshots each projectile is dead-reckoned along its last velocity; a new snapshot snaps it
    /// to the host position moved on by the time since that snapshot was taken. Engine-free (tested in EditMode).
    /// </summary>
    public sealed class ReplicaProjectiles
    {
        public struct Entry
        {
            public int Id;
            public int Source;
            public ProjectileKind Kind;
            public Vector3 Position;
            public Vector3 Velocity;
        }

        readonly List<Entry> _live = new List<Entry>(32);

        public IReadOnlyList<Entry> Live => _live;
        public int Count => _live.Count;

        /// <param name="snapshotTime">Match time the host captured the set at.</param>
        /// <param name="now">The client's match time (never behind the snapshot by design, clamped anyway).</param>
        public void Apply(IReadOnlyList<ProjectileSnapshot> live, float snapshotTime, float now)
        {
            _live.Clear();
            if (live == null) return;
            float lead = Mathf.Max(0f, now - snapshotTime);
            for (int i = 0; i < live.Count; i++)
            {
                var s = live[i];
                var vel = new Vector3(s.VelX, s.VelY, s.VelZ);
                _live.Add(new Entry
                {
                    Id = s.Id, Source = s.Source, Kind = s.Kind,
                    Position = new Vector3(s.X, s.Y, s.Z) + vel * lead, Velocity = vel,
                });
            }
        }

        public void Step(float dt)
        {
            for (int i = 0; i < _live.Count; i++)
            {
                var e = _live[i];
                e.Position += e.Velocity * dt;
                _live[i] = e;
            }
        }

        public bool TryGet(int id, out Entry entry)
        {
            foreach (var e in _live) if (e.Id == id) { entry = e; return true; }
            entry = default;
            return false;
        }

        public void Clear() => _live.Clear();
    }

    /// <summary>
    /// Client copy of the host's live summons (spirit wolves, shades). Apply reports which ids appeared and which went
    /// away so the sim can create and destroy their bodies; positions ease toward the newest snapshot. Engine-free.
    /// </summary>
    public sealed class ReplicaSummons
    {
        public sealed class Entry
        {
            public int Id;
            public int Owner;
            public SummonKind Kind;
            public float X, Z, Yaw;          // newest host values
            public float ShownX, ShownZ;     // eased values for the body
            public bool Seen;
        }

        readonly Dictionary<int, Entry> _byId = new Dictionary<int, Entry>(8);
        readonly List<int> _scratch = new List<int>(8);

        public readonly List<Entry> Added = new List<Entry>(4);
        public readonly List<Entry> Removed = new List<Entry>(4);
        public int Count => _byId.Count;
        public IEnumerable<Entry> All => _byId.Values;

        public void Apply(IReadOnlyList<SummonSnapshot> live)
        {
            Added.Clear();
            Removed.Clear();
            foreach (var e in _byId.Values) e.Seen = false;
            if (live != null)
                for (int i = 0; i < live.Count; i++)
                {
                    var s = live[i];
                    if (!_byId.TryGetValue(s.Id, out var e))
                    {
                        e = new Entry { Id = s.Id, Owner = s.Owner, Kind = s.Kind, ShownX = s.X, ShownZ = s.Z };
                        _byId[s.Id] = e;
                        Added.Add(e);
                    }
                    e.X = s.X; e.Z = s.Z; e.Yaw = s.Yaw; e.Seen = true;
                }
            _scratch.Clear();
            foreach (var kv in _byId) if (!kv.Value.Seen) _scratch.Add(kv.Key);
            foreach (var id in _scratch) { Removed.Add(_byId[id]); _byId.Remove(id); }
        }

        /// <summary>Ease shown positions toward the host values at min(1, dt × 14), like remote units.</summary>
        public void Step(float dt)
        {
            float a = Mathf.Min(1f, dt * 14f);
            foreach (var e in _byId.Values)
            {
                e.ShownX += (e.X - e.ShownX) * a;
                e.ShownZ += (e.Z - e.ShownZ) * a;
            }
        }

        public bool TryGet(int id, out Entry entry) => _byId.TryGetValue(id, out entry);

        /// <summary>Forget everything; the caller destroys the bodies in <see cref="Removed"/>.</summary>
        public void Clear()
        {
            Added.Clear();
            Removed.Clear();
            Removed.AddRange(_byId.Values);
            _byId.Clear();
        }
    }

    /// <summary>Join in progress (SPEC 11.4.3): a newcomer takes over a bot seat.</summary>
    public static class SeatTakeover
    {
        /// <summary>Turns the seat's rules state human: no bot damage multiplier from now on.</summary>
        public static void MakeHuman(Combatant c)
        {
            c.IsHuman = true;
            c.DamageMul = 1f;
        }

        /// <summary>The roster name of a seat, or the fallback when the roster does not list it.</summary>
        public static string NameFor(IReadOnlyList<SeatInfo> roster, int seat, string fallback)
        {
            if (roster != null)
                foreach (var s in roster)
                    if (s.Seat == seat && !string.IsNullOrEmpty(s.Name)) return s.Name;
            return fallback;
        }
    }
}
