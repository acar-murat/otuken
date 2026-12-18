using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Shared part of the mode rules (SPEC 7.1.8): clock, winner, combatant list, network state. Modes read units
    /// through IMatchView; the few authority-only side effects (cart healing, announcements) go through the sim.
    /// </summary>
    public abstract class ModeBase : IModeRules
    {
        protected IMatchView Match;
        protected MatchSim Sim;
        protected readonly List<Combatant> Combatants = new List<Combatant>(16);
        protected float Clock;          // seconds left on the main clock
        protected int WinnerTeam = -2;
        bool _respawnAll;

        public abstract GameMode Mode { get; }
        public virtual float TimeLeft => Mathf.Max(0f, Clock);
        public bool IsOver => WinnerTeam != -2;
        public int Winner => WinnerTeam;

        public static ModeBase Create(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Ctf: return new CtfMode();
                case GameMode.Escort: return new EscortMode();
                case GameMode.Deathmatch: return new DeathmatchMode();
                case GameMode.Ffa: return new FfaMode();
                default: return new ControlMode();
            }
        }

        public virtual void Setup(IMatchView match)
        {
            Match = match;
            Sim = match as MatchSim;
            Clock = MatchRules.MatchTime(Mode);
            Combatants.Clear();
            foreach (var u in match.Units.Units) Combatants.Add(u.State);
        }

        public abstract void Step(float dt);
        public abstract ObjectiveHud Hud(int team);
        public abstract Vector3 GoalFor(IUnit unit, Vector2 offset);
        public virtual float SpeedMultiplier(IUnit unit) => 1f;
        public virtual void OnKilled(IUnit victim, IUnit killer) { }

        /// <summary>Mode-specific spawn (FFA). False: the team spawn ring is used.</summary>
        internal virtual bool SpawnFor(IUnit unit, out Vector3 position, out float yaw)
        {
            position = default;
            yaw = 0f;
            return false;
        }

        internal virtual void Write(BinaryWriter w) { w.Write(Clock); w.Write((sbyte)WinnerTeam); }
        internal virtual void Read(BinaryReader r) { Clock = r.ReadSingle(); WinnerTeam = r.ReadSByte(); }

        /// <summary>CTF between rounds: everyone respawns at camp. Read once by the sim.</summary>
        internal bool ConsumeRespawnAll()
        {
            bool b = _respawnAll;
            _respawnAll = false;
            return b;
        }

        protected void RequestRespawnAll() => _respawnAll = true;

        protected void Announce(string key, int team)
        {
            if (Sim == null) return;
            Sim.Events.RaiseAnnouncement(key, team);
        }

        protected int CountNear(int team, Vector3 center, float radius)
        {
            int n = 0;
            foreach (var u in Match.Units.Units)
            {
                var c = u.State;
                if (c.Team == team && c.Alive && c.Status.CountsOnObjective && SimMath.Dist2D(u.Position, center) <= radius) n++;
            }
            return n;
        }

        protected static Vector3 EnemySpawn(int team)
        {
            int e = team == 0 ? 1 : 0;
            return new Vector3(MatchRules.SpawnX[e], 0f, MatchRules.SpawnZ);
        }

        protected Vector3 OnGround(Vector3 p)
        {
            if (Match.World != null) p.y = Match.World.GroundHeight(p.x, p.z);
            return p;
        }
    }
}
