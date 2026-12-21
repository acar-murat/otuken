using System.IO;
using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Network replication (SPEC 11.5). Host: Net reads state through IReplicaSource. Client: Net pushes state in
    /// through IReplicaTarget and the sim only interpolates remote units and predicts the local unit's movement.
    /// </summary>
    public sealed partial class MatchSim : IReplicaSource, IReplicaTarget, IEventReplicaTarget
    {
        const float ReconcileSnap = 2.5f;      // metres of error before the predicted local unit snaps
        const float ReconcileBlend = 0.1f;     // per tick share of a smaller error removed
        float _clientFireCd;

        // ---- host -------------------------------------------------------------------------------------------------

        public int SeatCount => _units.Count;

        public UnitSnapshot CaptureUnit(int seat)
        {
            var u = UnitAt(seat);
            if (u == null) return default;
            var c = u.C;
            var s = c.Status;
            var p = u.Position;
            byte ghost = s.Has(StatusId.Hidden) ? (byte)1 : s.Has(StatusId.Under) ? (byte)2 : s.Has(StatusId.Swallowed) ? (byte)3 : s.Has(StatusId.Riding) ? (byte)4 : (byte)0;
            return new UnitSnapshot
            {
                X = p.x, Y = p.y, Z = p.z, Yaw = u.YawRad, Pitch = u.PitchRad,
                Health = c.Health, Alive = c.Alive, VelX = u.Vel.x, VelZ = u.Vel.z,
                FeltShield = s.Time(StatusId.FeltShield), Stun = s.Time(StatusId.Stun), Invuln = s.Time(StatusId.Invuln),
                AttackCounter = u.AttackCounter, RespawnTimer = c.RespawnTimer, GhostCode = ghost,
                DisguiseHero = (byte)(s.Has(StatusId.Disguise) ? Mathf.Clamp((int)s.Value(StatusId.Disguise), 0, 255) : 0),
                Armour = c.Armour, Shield = c.Shield, Overhealth = c.Overhealth,
            };
        }

        public UnitStatsSnapshot CaptureStats(int seat)
        {
            var u = UnitAt(seat);
            if (u == null) return default;
            var c = u.C;
            return new UnitStatsSnapshot
            {
                Ult = c.Ult, Kills = c.Kills, Deaths = c.Deaths, Assists = c.Assists, Dealt = c.Dealt, Healed = c.Healed,
                AltCooldown = u.Cooldown(AbilitySlot.Alt), Skill1Cooldown = u.Cooldown(AbilitySlot.Skill1),
                Skill2Cooldown = u.Cooldown(AbilitySlot.Skill2), FireCooldown = u.Cooldown(AbilitySlot.Fire),
            };
        }

        /// <summary>Kit ready mask, match time, then the mode's own state.</summary>
        public byte[] CaptureObjective()
        {
            using (var ms = new MemoryStream(64))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(_kits.ReadyMask());
                w.Write(Time);
                _mode.Write(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        // ---- client -----------------------------------------------------------------------------------------------

        public void ApplyUnit(int seat, UnitSnapshot snap, float matchTime)
        {
            var u = UnitAt(seat);
            if (u == null) return;
            if (matchTime > Time) Time = matchTime;
            var c = u.C;
            bool wasAlive = c.Alive;
            c.Alive = snap.Alive;
            c.Health = snap.Health; c.Armour = snap.Armour; c.Shield = snap.Shield; c.Overhealth = snap.Overhealth;
            c.RespawnTimer = snap.RespawnTimer;
            var s = c.Status;
            s.Set(StatusId.FeltShield, snap.FeltShield);
            s.Set(StatusId.Stun, snap.Stun);
            s.Set(StatusId.Invuln, snap.Invuln);
            // Ghost code and disguise are refreshed for a short while by every snapshot.
            const float hold = 0.3f;
            s.Set(StatusId.Hidden, snap.GhostCode == 1 ? hold : 0f);
            s.Set(StatusId.Under, snap.GhostCode == 2 ? hold : 0f);
            s.Set(StatusId.Swallowed, snap.GhostCode == 3 ? hold : 0f);
            s.Set(StatusId.Riding, snap.GhostCode == 4 ? hold : 0f);
            if (snap.DisguiseHero > 0) s.Give(StatusId.Disguise, hold, snap.DisguiseHero); else s.Remove(StatusId.Disguise);

            if (snap.AttackCounter != u.AttackCounter)
            {
                if (!u.Local) u.Visual?.PlayAttack(AbilitySlot.Fire);
                u.AttackCounter = snap.AttackCounter;
            }
            u.NetTarget = new Vector3(snap.X, snap.Y, snap.Z);
            u.NetVel = new Vector3(snap.VelX, 0f, snap.VelZ);
            u.NetTime = Time;
            if (!u.Local) { u.YawRad = snap.Yaw; u.PitchRad = snap.Pitch; }
            if (wasAlive && !c.Alive) u.Visual?.PlayDeath();
            if (!wasAlive && c.Alive) { u.Teleport(u.NetTarget); u.Visual?.Revive(); Events.RaiseUnitSpawned(u); }
        }

        public void ApplyStats(int seat, UnitStatsSnapshot st)
        {
            var u = UnitAt(seat);
            if (u == null) return;
            var c = u.C;
            c.Ult = st.Ult; c.Kills = st.Kills; c.Deaths = st.Deaths; c.Assists = st.Assists; c.Dealt = st.Dealt; c.Healed = st.Healed;
            u.Cd[(int)AbilitySlot.Alt] = st.AltCooldown;
            u.Cd[(int)AbilitySlot.Skill1] = st.Skill1Cooldown;
            u.Cd[(int)AbilitySlot.Skill2] = st.Skill2Cooldown;
            u.Cd[(int)AbilitySlot.Fire] = st.FireCooldown;
        }

        public void ApplyObjective(byte[] modeState)
        {
            if (modeState == null || modeState.Length < 8) return;
            using (var r = new BinaryReader(new MemoryStream(modeState)))
            {
                _kits.ApplyMask(r.ReadInt32());
                float t = r.ReadSingle();
                if (t > Time) Time = t;
                _mode.Read(r);
            }
        }

        /// <summary>
        /// Client: the host reports an ability use. Raise it so per-hero effects and sounds play here too, and show
        /// the slot's attack on remote bodies (the snapshot's attack counter only knows "attacked"). The local unit's
        /// own fire is already felt on the press frame; its other slots get the local feel hook now.
        /// </summary>
        public void ApplyAbility(AbilityReport report)
        {
            if (IsAuthority) return;
            var u = UnitAt(report.UnitIndex);
            if (u == null) return;
            if (report.Slot != AbilitySlot.Fire)
            {
                if (!u.Local) u.Visual?.PlayAttack(report.Slot);
                else LocalAbility?.Invoke(report.Slot);
            }
            Events.RaiseAbilityUsed(report);
        }

        public void ApplyEvent(FxCue cue) => Events.RaiseFx(cue);
        public void ApplyEvent(SoundCue cue) => Events.RaiseSound(cue);

        public void ApplyCrater(CraterInfo crater)
        {
            World?.Dig(crater.X, crater.Z, crater.RadiusFlat);   // clients dig locally (SPEC 3.12.3)
            Events.RaiseCraterDug(crater);
        }

        public void ApplyKill(KillReport report)
        {
            var v = UnitAt(report.Result.VictimIndex);
            if (v != null) { v.C.Alive = false; v.Visual?.PlayDeath(); }
            Events.RaiseKilled(report);
        }

        public void ApplyMatchEnd(int winner)
        {
            if (_endRaised) return;
            _forcedWinner = winner;
            _endRaised = true;
            Events.RaiseMatchEnded(this, winner);
        }

        /// <summary>
        /// Client tick: remote units ease toward snapshot pos + vel x 0.05 s at min(1, dt x 14) (SPEC 11.5.2); the
        /// local unit predicts its own movement from local input and blends toward the host position.
        /// </summary>
        void ClientStep(float dt)
        {
            Time += dt;
            _tick++;
            bool remoteMoved = false;
            foreach (var u in _units)
            {
                u.C.Status.Tick(dt);
                for (int i = 0; i < 5; i++) if (u.Cd[i] > 0f) u.Cd[i] -= dt;
                if (!u.C.Alive) { u.Cc.enabled = false; u.EndTick(); continue; }

                if (u.Local)
                {
                    var cmd = _input != null && _input.Enabled ? _input.ReadCommand(u) : new PlayerCommand { Yaw = u.YawRad, Pitch = u.PitchRad };
                    _net?.SubmitLocalCommand(cmd);
                    u.Cmd = cmd;
                    u.Buffer.Record(cmd, Time);
                    bool carried = u.C.Status.Has(StatusId.Swallowed) || u.C.Status.Has(StatusId.Riding);
                    if (!carried)
                    {
                        u.Cc.enabled = true;
                        u.StepMove(dt, Time, _mode.SpeedMultiplier(u), World);
                    }
                    var err = u.NetTarget - u.Position;
                    if (u.NetTime > 0f)
                    {
                        if (carried || err.magnitude > ReconcileSnap) u.Teleport(u.NetTarget);
                        else u.Place(u.Position + err * ReconcileBlend);
                    }
                    // press-frame feel only: predicted shot for the viewmodel kick and muzzle flash
                    _clientFireCd -= dt;
                    if (cmd.IsHeld(CommandButtons.Fire) && _clientFireCd <= 0f && u.C.Status.CanFire)
                    {
                        _clientFireCd = u.Data(AbilitySlot.Fire).Cooldown;
                        LocalAbility?.Invoke(AbilitySlot.Fire);
                    }
                }
                else
                {
                    // Remote bodies keep their controller enabled so the predicted local unit still collides with them.
                    u.Cc.enabled = !u.C.Status.IsGhost;
                    var goal = u.NetTarget + u.NetVel * 0.05f;
                    if (World != null) goal.y = Mathf.Max(goal.y, World.GroundHeight(goal.x, goal.z));
                    u.Place(Vector3.Lerp(u.Position, goal, Mathf.Min(1f, dt * 14f)), false);
                    remoteMoved = true;
                    u.Vel = u.NetVel;
                }
                u.EndTick();
            }
            if (remoteMoved) Physics.SyncTransforms();
            StepReplicaEntities(dt);
            SyncViews();
        }
    }
}
