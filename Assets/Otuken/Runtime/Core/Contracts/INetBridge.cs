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
    }

    /// <summary>Proximity voice (30 m). Implemented by Net (Voice).</summary>
    public interface IVoiceChat
    {
        int Mode { get; set; }                          // 0 off, 1 push to talk, 2 open mic
        bool PushToTalk { get; set; }
        bool IsTalking(int seat);
        float MicLevel { get; }
        bool MicAvailable { get; }
    }
}
