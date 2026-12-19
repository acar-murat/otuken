using System;
using System.Collections.Generic;
using Otuken.Core;

namespace Otuken.Net
{
    /// <summary>
    /// <see cref="INetBridge"/> for local matches (Role = Offline): this device is the authority, no remote
    /// seats, no traffic. Register it when no LAN session is running so Gameplay never needs a null check.
    /// </summary>
    public sealed class OfflineNetBridge : INetBridge
    {
        static readonly SeatInfo[] NoSeats = new SeatInfo[0];

        public NetRole Role => NetRole.Offline;
        public bool IsAuthority => true;
        public int LocalSeat => 0;
        public IReadOnlyList<SeatInfo> Roster => NoSeats;
        public void SubmitLocalCommand(PlayerCommand cmd) { }
        public bool TryGetRemoteCommand(int seat, out PlayerCommand cmd) { cmd = default; return false; }
        public void ReportLoaded() { }

        public event Action<int> SeatLeft { add { } remove { } }
        public event Action<int> SeatJoined { add { } remove { } }
        public event Action<MatchRequest, IReadOnlyList<SeatInfo>> MatchStarting { add { } remove { } }
    }
}
