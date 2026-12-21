using System;
using System.Collections.Generic;

namespace Otuken.Core
{
    /// <summary>
    /// What Gameplay and App need from networking. Implemented by Net (Netcode for GameObjects + Unity Transport).
    /// Offline matches use Net's offline implementation (Role = Offline) so Gameplay never checks for null.
    /// Model: host-authoritative listen server, 10 players max, bots fill empty seats; LAN discovery on UDP.
    /// </summary>
    public interface INetBridge
    {
        NetRole Role { get; }
        bool IsAuthority { get; }                       // Offline or Host
        int LocalSeat { get; }
        IReadOnlyList<SeatInfo> Roster { get; }

        /// <summary>Client: queue the local command for the host. Host/offline: ignored.</summary>
        void SubmitLocalCommand(PlayerCommand cmd);

        /// <summary>Host: newest command of a remote human seat (edges merged since the last read).</summary>
        bool TryGetRemoteCommand(int seat, out PlayerCommand cmd);

        /// <summary>Host: a human left mid-match; Gameplay turns the seat into a Replacement bot.</summary>
        event Action<int> SeatLeft;

        /// <summary>
        /// Host: a human joined the running match and took over this bot seat (join in progress). Gameplay detaches
        /// the bot and reads the seat with <see cref="TryGetRemoteCommand"/> from now on. Until Gameplay handles it,
        /// the bot keeps playing the seat and the newcomer watches.
        /// </summary>
        event Action<int> SeatJoined;

        /// <summary>Everyone: the host started a match (roster and request are final).</summary>
        event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting;

        /// <summary>Report that this device finished loading the match scene.</summary>
        void ReportLoaded();
    }

    /// <summary>Client side: Net pushes replicated state into Gameplay through this. Implemented by Gameplay.</summary>
    public interface IReplicaTarget
    {
        void ApplyUnit(int seat, UnitSnapshot snap, float matchTime);
        void ApplyStats(int seat, UnitStatsSnapshot stats);
        void ApplyObjective(byte[] modeState);
        void ApplyEvent(FxCue cue);
        void ApplyEvent(SoundCue cue);
        void ApplyCrater(CraterInfo crater);
        void ApplyKill(KillReport report);
        void ApplyMatchEnd(int winner);
    }

    /// <summary>Host side: Net reads authoritative state from Gameplay through this. Implemented by Gameplay.</summary>
    public interface IReplicaSource
    {
        int SeatCount { get; }
        UnitSnapshot CaptureUnit(int seat);
        UnitStatsSnapshot CaptureStats(int seat);
        byte[] CaptureObjective();
    }

    /// <summary>Rooms before a match. Implemented by Net; used by UI and App.</summary>
    public interface ILobbyService
    {
        bool InRoom { get; }
        bool IsHost { get; }
        string RoomName { get; }
        IReadOnlyList<SeatInfo> Seats { get; }
        /// <summary>
        /// Index in <see cref="Seats"/> of the player on this device, -1 outside a room. Lobby screens use it to find
        /// "me" (names are not unique). Not the match seat: that is <see cref="INetBridge.LocalSeat"/>.
        /// </summary>
        int LocalSeat { get; }
        IReadOnlyList<RoomInfo> DiscoveredRooms { get; }
        void Host(string heroKey, string password, string mapKey);
        void Join(string address, string password);
        void Leave();
        void SetMe(string heroKey, int team, bool ready);
        void StartMatch(Difficulty botDifficulty);
        event Action Changed;
        event Action<string> Refused;                   // loc key of the reason
    }

    /// <summary>A room seen on the LAN beacon.</summary>
    public struct RoomInfo
    {
        public string Address;
        public string Name;
        public string MapKey;
        public int Players;
        public bool Locked;
        public bool Mobile;                             // phones only meet phones, PCs only PCs
        /// <summary>Engine tag of the beacon ("unity", "godot", "unreal"). Rooms of other engines or protocols are
        /// listed so players see them, but cannot be joined.</summary>
        public string Engine;
        /// <summary>False when the room runs another engine, protocol or platform (shown greyed out).</summary>
        public bool Compatible;
    }

    /// <summary>Proximity voice (30 m). Implemented by Net (Voice).</summary>
    public interface IVoiceChat
    {
        int Mode { get; set; }                          // 0 off, 1 push to talk, 2 open mic
        bool PushToTalk { get; set; }
        bool IsTalking(int seat);
        float MicLevel { get; }
        bool MicAvailable { get; }
        /// <summary>Per-player mute on this device (SPEC 12.8). Muted talkers are dropped before playback.</summary>
        bool IsMuted(int seat);
        void SetMuted(int seat, bool muted);
    }

    /// <summary>
    /// Optional client-side apply of replicated match events that have no snapshot field. Implemented by Gameplay
    /// next to <see cref="IReplicaTarget"/>; Net checks for it with a cast and otherwise raises the event on the hub.
    /// </summary>
    public interface IEventReplicaTarget
    {
        /// <summary>A unit used an ability on the host: raise <see cref="IMatchEvents.AbilityUsed"/> here and animate it.</summary>
        void ApplyAbility(AbilityReport report);
    }

    /// <summary>
    /// Optional host-side capture of short-lived entities (projectiles, spirit wolves, shades) for snapshots
    /// (SPEC 11.5). Implemented by Gameplay next to <see cref="IReplicaSource"/>; Net checks for it with a cast, so
    /// replication works without it (entities are then only seen through effects).
    /// </summary>
    public interface IEntityReplicaSource
    {
        /// <summary>Clears and fills the list with every live projectile.</summary>
        void CaptureProjectiles(List<ProjectileSnapshot> into);
        /// <summary>Clears and fills the list with every live summon.</summary>
        void CaptureSummons(List<SummonSnapshot> into);
    }

    /// <summary>
    /// Optional client-side apply of replicated entities. Each call carries the complete live set: ids missing from
    /// the list are gone. Projectiles are dead-reckoned between snapshots (SPEC 11.5.2).
    /// </summary>
    public interface IEntityReplicaTarget
    {
        void ApplyProjectiles(IReadOnlyList<ProjectileSnapshot> live, float matchTime);
        void ApplySummons(IReadOnlyList<SummonSnapshot> live, float matchTime);
    }
}
