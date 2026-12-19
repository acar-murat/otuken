using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Networking.Transport;

namespace Otuken.Net
{
    /// <summary>
    /// <see cref="INetTransport"/> on raw Unity Transport 2.x over UDP. Three pipelines: reliable sequenced (with
    /// fragmentation) for lobby, events and stats; unreliable sequenced (with fragmentation) for snapshots and
    /// commands; plain unreliable for voice. Reliable sends that hit the in-flight window are queued and retried.
    /// Main thread only (the driver is updated synchronously in <see cref="Poll"/>).
    /// </summary>
    public sealed class UtpTransport : INetTransport
    {
        struct Pending { public int Connection; public byte[] Data; }

        NetworkDriver _driver;
        NetworkPipeline _reliable, _unreliable, _voice;
        readonly List<NetworkConnection> _connections = new List<NetworkConnection>();   // index + 1 = id
        readonly Queue<Pending> _retry = new Queue<Pending>();
        bool _isServer;

        public bool IsRunning => _driver.IsCreated;

        void Create()
        {
            Stop();
            _driver = NetworkDriver.Create();
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            _unreliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(UnreliableSequencedPipelineStage));
            _voice = NetworkPipeline.Null;
        }

        public bool StartHost(ushort port)
        {
            Create();
            _isServer = true;
            var ep = NetworkEndpoint.AnyIpv4.WithPort(port);
            if (_driver.Bind(ep) != 0 || _driver.Listen() != 0)
            {
                Stop();
                return false;
            }
            return true;
        }

        public bool Connect(string address, ushort port)
        {
            Create();
            _isServer = false;
            if (!NetworkEndpoint.TryParse(address, port, out var ep)) { Stop(); return false; }
            var c = _driver.Connect(ep);
            if (!c.IsCreated) { Stop(); return false; }
            _connections.Add(c);
            return true;
        }

        int IdOf(NetworkConnection c)
        {
            for (int i = 0; i < _connections.Count; i++) if (_connections[i] == c) return i + 1;
            return 0;
        }

        int Add(NetworkConnection c)
        {
            for (int i = 0; i < _connections.Count; i++)
                if (!_connections[i].IsCreated) { _connections[i] = c; return i + 1; }
            _connections.Add(c);
            return _connections.Count;
        }

        public void Poll(List<NetEvent> into)
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (_isServer)
            {
                NetworkConnection c;
                while ((c = _driver.Accept()).IsCreated)
                    into.Add(new NetEvent { Type = NetEventType.Connected, Connection = Add(c) });
            }

            for (int i = 0; i < _connections.Count; i++)
            {
                var conn = _connections[i];
                if (!conn.IsCreated) continue;
                NetworkEvent.Type type;
                while ((type = _driver.PopEventForConnection(conn, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
                {
                    if (type == NetworkEvent.Type.Connect)
                    {
                        // Servers learn of connections through Accept; only the client reports Connect.
                        if (!_isServer)
                            into.Add(new NetEvent { Type = NetEventType.Connected, Connection = i + 1 });
                    }
                    else if (type == NetworkEvent.Type.Data)
                    {
                        int n = reader.Length;
                        var data = new byte[n];
                        using (var tmp = new NativeArray<byte>(n, Allocator.Temp))
                        {
                            reader.ReadBytes(tmp);
                            tmp.CopyTo(data);
                        }
                        into.Add(new NetEvent { Type = NetEventType.Data, Connection = i + 1, Data = data, Length = n });
                    }
                    else if (type == NetworkEvent.Type.Disconnect)
                    {
                        into.Add(new NetEvent { Type = NetEventType.Disconnected, Connection = i + 1 });
                        _connections[i] = default;
                        break;
                    }
                }
            }

            int retries = _retry.Count;
            for (int i = 0; i < retries; i++)
            {
                var p = _retry.Dequeue();
                Send(p.Connection, NetChannel.Reliable, p.Data, p.Data.Length);
            }
        }

        public void Send(int connection, NetChannel channel, byte[] data, int length)
        {
            if (!_driver.IsCreated || connection <= 0 || connection > _connections.Count) return;
            var conn = _connections[connection - 1];
            if (!conn.IsCreated) return;
            var pipe = channel == NetChannel.Reliable ? _reliable : channel == NetChannel.Unreliable ? _unreliable : _voice;
            int status = _driver.BeginSend(pipe, conn, out var writer);
            if (status == 0)
            {
                using (var tmp = new NativeArray<byte>(length, Allocator.Temp))
                {
                    NativeArray<byte>.Copy(data, 0, tmp, 0, length);
                    writer.WriteBytes(tmp);
                }
                status = _driver.EndSend(writer);
            }
            // Only reliable traffic is worth retrying; a late snapshot or voice frame is useless.
            if (status < 0 && channel == NetChannel.Reliable && _retry.Count < 512)
            {
                var copy = new byte[length];
                Buffer.BlockCopy(data, 0, copy, 0, length);
                _retry.Enqueue(new Pending { Connection = connection, Data = copy });
            }
        }

        public void Disconnect(int connection)
        {
            if (!_driver.IsCreated || connection <= 0 || connection > _connections.Count) return;
            var conn = _connections[connection - 1];
            if (!conn.IsCreated) return;
            _driver.Disconnect(conn);
            _connections[connection - 1] = default;
        }

        public void Stop()
        {
            if (_driver.IsCreated)
            {
                foreach (var c in _connections) if (c.IsCreated) _driver.Disconnect(c);
                _driver.ScheduleUpdate().Complete();     // flush the disconnect messages
                _driver.Dispose();
            }
            _driver = default;
            _connections.Clear();
            _retry.Clear();
        }

        public void Dispose() => Stop();
    }
}
