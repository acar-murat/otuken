using System;
using System.Net;
using System.Net.Sockets;

namespace Otuken.Net
{
    /// <summary>
    /// UDP sockets for room discovery (SPEC 11.2; NGO has no LAN discovery, so a plain socket). The broadcaster
    /// sends a beacon to 255.255.255.255:27616 once a second; the listener polls without blocking on the main
    /// thread and hands datagrams to a <see cref="RoomBrowser"/>. Socket errors (no network, iOS without the
    /// multicast entitlement) disable discovery quietly; joining by address still works.
    /// </summary>
    public sealed class LanBeacon : IDisposable
    {
        UdpClient _send, _listen;
        float _nextSend;
        readonly IPEndPoint _broadcast = new IPEndPoint(IPAddress.Broadcast, NetConst.DiscoveryPort);

        public bool Listening => _listen != null;

        public void StartBroadcast()
        {
            if (_send != null) return;
            try
            {
                _send = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
                _nextSend = 0f;
            }
            catch (SocketException) { _send = null; }
        }

        public void StopBroadcast()
        {
            _send?.Close();
            _send = null;
        }

        /// <summary>Sends the beacon when a second has passed.</summary>
        public void Tick(float now, Func<byte[]> beacon)
        {
            if (_send == null || now < _nextSend) return;
            _nextSend = now + NetConst.BeaconInterval;
            try
            {
                var data = beacon();
                _send.Send(data, data.Length, _broadcast);
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
        }

        public bool StartListen()
        {
            if (_listen != null) return true;
            try
            {
                var s = new UdpClient();
                s.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                s.Client.Bind(new IPEndPoint(IPAddress.Any, NetConst.DiscoveryPort));
                s.EnableBroadcast = true;
                _listen = s;
                return true;
            }
            catch (SocketException) { _listen = null; return false; }
        }

        public void StopListen()
        {
            _listen?.Close();
            _listen = null;
        }

        /// <summary>Feeds every waiting datagram to the browser (at most 64 per call).</summary>
        public void Poll(RoomBrowser browser, float now)
        {
            if (_listen == null) return;
            try
            {
                for (int i = 0; i < 64 && _listen.Available > 0; i++)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var data = _listen.Receive(ref from);
                    if (BeaconCodec.TryParse(data, data.Length, out var b)) browser.Observe(from.Address.ToString(), b, now);
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { _listen = null; }
            browser.Prune(now);
        }

        public void Dispose()
        {
            StopBroadcast();
            StopListen();
        }
    }
}
