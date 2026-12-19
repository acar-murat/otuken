using System;
using System.Collections.Generic;

namespace Otuken.Net
{
    public enum NetChannel : byte
    {
        Reliable = 0,      // lobby, start, stats, events: reliable and ordered
        Unreliable = 1,    // commands, snapshots: newest wins, older packets dropped
        Voice = 2,         // voice frames: own unreliable lane so they never wait behind snapshots
    }

    public enum NetEventType : byte { Connected, Data, Disconnected }

    /// <summary>One transport event. <see cref="Data"/> is owned by the receiver.</summary>
    public struct NetEvent
    {
        public NetEventType Type;
        public int Connection;
        public byte[] Data;
        public int Length;
    }

    /// <summary>
    /// The seam between the session logic and the wire. <see cref="UtpTransport"/> runs on Unity Transport;
    /// <see cref="LoopbackTransport"/> connects sessions in memory for tests and single-device checks.
    /// Connection ids are small positive integers, unique while connected.
    /// </summary>
    public interface INetTransport : IDisposable
    {
        bool IsRunning { get; }
        /// <summary>Listen for clients. False when the port is taken.</summary>
        bool StartHost(ushort port);
        /// <summary>Start connecting; a Connected or Disconnected event follows.</summary>
        bool Connect(string address, ushort port);
        /// <summary>Pumps the transport and appends every event since the last poll.</summary>
        void Poll(List<NetEvent> into);
        void Send(int connection, NetChannel channel, byte[] data, int length);
        void Disconnect(int connection);
        void Stop();
    }
}
