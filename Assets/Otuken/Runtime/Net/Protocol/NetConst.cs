namespace Otuken.Net
{
    /// <summary>Network constants (SPEC 11.1.2, 11.1.3, 11.2, 11.4, 12).</summary>
    public static class NetConst
    {
        public const string Game = "otuken";
        public const string Engine = "unity";
        /// <summary>Unity's protocol numbers start at 200 (Unreal 100, Godot 5) so engines never admit each other.</summary>
        public const int Protocol = 201;   // 201: ability-used events in the event batch

        public const ushort GamePort = 27615;
        public const ushort DiscoveryPort = 27616;
        public const int MaxPlayers = 10;

        public const float BeaconInterval = 1f;
        public const float RoomTimeout = 3.5f;

        public const int SnapshotHz = 15;                 // WorldConst.SnapshotHz
        public const int TicksPerSnapshot = 60 / SnapshotHz;
        public const int StatsEverySnapshots = 8;
        public const float LoadWaitSeconds = 25f;
        public const float ConnectTimeout = 6f;

        public const int NameMax = 16;
        public const int UidMax = 32;
        public const int GroupMax = 32;

        public const float VoiceRange = 30f;              // routing range == audible range (SPEC 12.3)
        public const int VoiceSampleRate = 16000;
        public const int VoiceFrameSamples = 320;         // 20 ms at 16 kHz (SPEC 12.5)

        /// <summary>Snapshot history kept on the host for delta baselines (about 2 s at 15 Hz).</summary>
        public const int SnapshotHistory = 32;
    }

    /// <summary>Loc keys raised through <c>ILobbyService.Refused</c> and announcements.</summary>
    public static class NetLoc
    {
        public const string RefusedProtocol = "net.refused.protocol";
        public const string RefusedPlatform = "net.refused.platform";
        public const string RefusedPassword = "net.refused.password";
        public const string RefusedInProgress = "net.refused.in_progress";
        public const string RefusedFull = "net.refused.full";
        public const string RefusedTeamFull = "net.refused.team_full";
        public const string ConnectFailed = "net.connect_failed";
        public const string HostLeft = "net.host_left";
        public const string PlayerLeft = "net.player_left";
        public const string BindFailed = "net.bind_failed";
    }

    public enum Platform : byte { Pc = 0, Mobile = 1 }
}
