using System;
using System.Collections.Generic;

namespace Otuken.Net
{
    /// <summary>
    /// In-memory transport: hosts register on a shared <see cref="LoopbackNetwork"/> by port, clients connect to
    /// them by port. Unreliable packets can be dropped on purpose (<see cref="LoopbackNetwork.DropUnreliable"/>)
    /// to test loss handling. Pure C#; used by the EditMode tests.
    /// </summary>
    public sealed class LoopbackNetwork
    {
        internal readonly Dictionary<ushort, LoopbackTransport> Hosts = new Dictionary<ushort, LoopbackTransport>();
        /// <summary>Return true to drop an unreliable packet (snapshots, commands, voice).</summary>
        public Func<bool> DropUnreliable;
    }

    public sealed class LoopbackTransport : INetTransport
    {
        sealed class Link
        {
            public LoopbackTransport Peer;
            public int PeerConnection;      // our id as seen by the peer
        }

        readonly LoopbackNetwork _net;
        readonly Dictionary<int, Link> _links = new Dictionary<int, Link>();
        readonly List<NetEvent> _inbox = new List<NetEvent>();
        ushort _port;
        int _nextId = 1;

        public LoopbackTransport(LoopbackNetwork net) { _net = net; }

        public bool IsRunning { get; private set; }
        public int ConnectionCount => _links.Count;

        public bool StartHost(ushort port)
        {
            if (_net.Hosts.ContainsKey(port)) return false;
            _net.Hosts[port] = this;
            _port = port;
            IsRunning = true;
            return true;
        }

        public bool Connect(string address, ushort port)
        {
            IsRunning = true;
            if (!_net.Hosts.TryGetValue(port, out var host))
            {
                _inbox.Add(new NetEvent { Type = NetEventType.Disconnected, Connection = 0 });
                return true;
            }
            int mine = _nextId++, theirs = host._nextId++;
            _links[mine] = new Link { Peer = host, PeerConnection = theirs };
            host._links[theirs] = new Link { Peer = this, PeerConnection = mine };
            _inbox.Add(new NetEvent { Type = NetEventType.Connected, Connection = mine });
            host._inbox.Add(new NetEvent { Type = NetEventType.Connected, Connection = theirs });
            return true;
        }

        public void Poll(List<NetEvent> into)
        {
            into.AddRange(_inbox);
            _inbox.Clear();
        }

        public void Send(int connection, NetChannel channel, byte[] data, int length)
        {
            if (!_links.TryGetValue(connection, out var l)) return;
            if (channel != NetChannel.Reliable && _net.DropUnreliable != null && _net.DropUnreliable()) return;
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            l.Peer._inbox.Add(new NetEvent { Type = NetEventType.Data, Connection = l.PeerConnection, Data = copy, Length = length });
        }

        public void Disconnect(int connection)
        {
            if (!_links.TryGetValue(connection, out var l)) return;
            _links.Remove(connection);
            l.Peer._links.Remove(l.PeerConnection);
            l.Peer._inbox.Add(new NetEvent { Type = NetEventType.Disconnected, Connection = l.PeerConnection });
        }

        public void Stop()
        {
            foreach (var id in new List<int>(_links.Keys)) Disconnect(id);
            if (_port != 0 && _net.Hosts.TryGetValue(_port, out var h) && h == this) _net.Hosts.Remove(_port);
            _port = 0;
            IsRunning = false;
        }

        public void Dispose() => Stop();
    }
}
