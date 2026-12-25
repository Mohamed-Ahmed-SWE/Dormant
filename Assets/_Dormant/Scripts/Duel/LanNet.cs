using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Dormant.Duel
{
    /// <summary>
    /// Plain-socket LAN transport, no packages: a TCP relay (the host listens, every other player connects to it) plus UDP broadcast
    /// discovery, so players pick a room from a list instead of typing an IP address.
    /// A message is one text line "TYPE|field|field". The host relays every line to all other players, adding the sender's id.
    /// All callbacks run on the main thread (see <see cref="Update"/>).
    /// </summary>
    public sealed class LanNet : MonoBehaviour
    {
        public const int TcpPort = 47770;
        public const int UdpPort = 47771;

        public static LanNet Instance { get; private set; }

        public static LanNet Ensure()
        {
            if (Instance == null)
            {
                var go = new GameObject("LanNet");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<LanNet>();
            }
            return Instance;
        }

        public bool IsHost { get; private set; }
        public bool Online { get; private set; }
        public int MyId { get; private set; }

        /// <summary>(sender id, "TYPE|field|...")</summary>
        public event Action<int, string> Received;
        public event Action<int> PeerJoined;          // host only: a new connection with this id
        public event Action<int> PeerLeft;            // host only
        public event Action<bool> ConnectResult;      // client only
        public event Action HostLost;                 // client only

        public sealed class Room
        {
            public string address, name, mapId;
            public int port, players, capacity, seconds, kills;
            public float seen;
            public string Key => address + ":" + port;
        }

        sealed class Peer
        {
            public int id;
            public TcpClient tcp;
            public StreamWriter writer;
            public volatile bool dead;
        }

        readonly List<Peer> _peers = new List<Peer>();
        readonly ConcurrentQueue<Action> _main = new ConcurrentQueue<Action>();
        readonly Dictionary<string, Room> _rooms = new Dictionary<string, Room>();
        TcpListener _listener;
        TcpClient _client;
        StreamWriter _clientWriter;
        int _nextId = 1;
        volatile bool _stopping;

        UdpClient _beacon, _scan;
        List<IPEndPoint> _beaconTargets;
        Func<string> _beaconText;
        float _nextBeacon;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) { Stop(); Instance = null; }
        }

        void OnApplicationQuit() => Stop();

        // ---------------------------------------------------------------------
        // Host
        // ---------------------------------------------------------------------

        public bool StartHost(Func<string> beaconText)
        {
            Stop();
            try
            {
                _listener = new TcpListener(IPAddress.Any, TcpPort);
                _listener.Start();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LAN] Cannot listen on the LAN port: " + e.Message);
                _listener = null;
                return false;
            }
            _stopping = false;
            IsHost = true; Online = true; MyId = 0; _nextId = 1;
            var listener = _listener;
            new Thread(() => AcceptLoop(listener)) { IsBackground = true }.Start();

            _beaconText = beaconText;
            try
            {
                _beacon = new UdpClient { EnableBroadcast = true };
                _beaconTargets = BroadcastTargets();
            }
            catch (Exception e) { Debug.LogWarning("[LAN] Discovery beacon failed: " + e.Message); _beacon = null; }
            return true;
        }

        static List<IPEndPoint> BroadcastTargets()
        {
            var list = new List<IPEndPoint> { new IPEndPoint(IPAddress.Broadcast, UdpPort), new IPEndPoint(IPAddress.Loopback, UdpPort) };
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        var ip = ua.Address.GetAddressBytes(); var mask = ua.IPv4Mask.GetAddressBytes();
                        var b = new byte[4];
                        for (int i = 0; i < 4; i++) b[i] = (byte)(ip[i] | ~mask[i]);
                        list.Add(new IPEndPoint(new IPAddress(b), UdpPort));
                    }
                }
            }
            catch { /* the plain broadcast address is enough on most networks */ }
            return list;
        }

        void AcceptLoop(TcpListener listener)
        {
            while (!_stopping)
            {
                try
                {
                    var tcp = listener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    var peer = new Peer { tcp = tcp, writer = new StreamWriter(tcp.GetStream(), new UTF8Encoding(false)) { AutoFlush = true } };
                    lock (_peers) { peer.id = _nextId++; _peers.Add(peer); }
                    _main.Enqueue(() => PeerJoined?.Invoke(peer.id));
                    new Thread(() => PeerReadLoop(peer)) { IsBackground = true }.Start();
                }
                catch { if (_stopping) return; Thread.Sleep(50); }
            }
        }

        void PeerReadLoop(Peer p)
        {
            try
            {
                var reader = new StreamReader(p.tcp.GetStream(), Encoding.UTF8);
                string line;
                while (!p.dead && (line = reader.ReadLine()) != null)
                {
                    string payload = line;
                    _main.Enqueue(() => HostGot(p, payload));
                }
            }
            catch { /* dropped */ }
            _main.Enqueue(() => DropPeer(p));
        }

        void HostGot(Peer p, string payload)
        {
            if (p.dead) return;
            WriteToPeers(p.id + "|" + payload, p);          // relay to everybody else, tagged with the sender
            Received?.Invoke(p.id, payload);
        }

        void DropPeer(Peer p)
        {
            if (p.dead) return;
            p.dead = true;
            try { p.tcp.Close(); } catch { }
            lock (_peers) _peers.Remove(p);
            PeerLeft?.Invoke(p.id);
        }

        void WriteToPeers(string line, Peer except)
        {
            Peer[] copy;
            lock (_peers) copy = _peers.ToArray();
            foreach (var q in copy)
            {
                if (q == except || q.dead) continue;
                try { q.writer.WriteLine(line); } catch { var dropped = q; _main.Enqueue(() => DropPeer(dropped)); }
            }
        }

        /// <summary>Host only: a message for one connected player.</summary>
        public void SendTo(int peerId, string payload)
        {
            if (!IsHost) return;
            Peer target = null;
            lock (_peers) target = _peers.Find(x => x.id == peerId);
            if (target == null || target.dead) return;
            try { target.writer.WriteLine("0|" + payload); } catch { _main.Enqueue(() => DropPeer(target)); }
        }

        public void KickPeer(int peerId)
        {
            Peer target; lock (_peers) target = _peers.Find(x => x.id == peerId);
            if (target != null) DropPeer(target);
        }

        // ---------------------------------------------------------------------
        // Client
        // ---------------------------------------------------------------------

        public void Connect(string address, int port)
        {
            Stop();
            _stopping = false;
            var client = new TcpClient { NoDelay = true };
            _client = client;
            new Thread(() =>
            {
                try
                {
                    client.Connect(address, port);
                    var stream = client.GetStream();
                    _clientWriter = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    _main.Enqueue(() => { Online = true; IsHost = false; ConnectResult?.Invoke(true); });
                    var reader = new StreamReader(stream, Encoding.UTF8);
                    string line;
                    while (!_stopping && (line = reader.ReadLine()) != null)
                    {
                        string l = line;
                        _main.Enqueue(() => ClientGot(l));
                    }
                }
                catch (Exception)
                {
                    if (!Online) { _main.Enqueue(() => ConnectResult?.Invoke(false)); return; }
                }
                if (!_stopping) _main.Enqueue(() => { if (Online && !IsHost) { Online = false; HostLost?.Invoke(); } });
            }) { IsBackground = true }.Start();
        }

        void ClientGot(string line)
        {
            int bar = line.IndexOf('|');
            if (bar <= 0 || !int.TryParse(line.Substring(0, bar), out int from)) return;
            string payload = line.Substring(bar + 1);
            if (payload.StartsWith("W|") && int.TryParse(payload.Substring(2), out int id)) { MyId = id; return; }     // the host tells you your id
            Received?.Invoke(from, payload);
        }

        // ---------------------------------------------------------------------
        // Send to everyone else
        // ---------------------------------------------------------------------

        public void Send(string payload)
        {
            if (!Online) return;
            if (IsHost) WriteToPeers("0|" + payload, null);
            else
            {
                try { _clientWriter?.WriteLine(payload); }
                catch { Online = false; HostLost?.Invoke(); }
            }
        }

        // ---------------------------------------------------------------------
        // Discovery: rooms found on the LAN (no IP typing)
        // ---------------------------------------------------------------------

        public void StartScan()
        {
            if (_scan != null) return;
            try
            {
                _scan = new UdpClient(AddressFamily.InterNetwork);
                _scan.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _scan.Client.Bind(new IPEndPoint(IPAddress.Any, UdpPort));
            }
            catch (Exception e) { Debug.LogWarning("[LAN] Cannot listen for rooms: " + e.Message); _scan = null; }
        }

        public void StopScan()
        {
            if (_scan != null) { try { _scan.Close(); } catch { } _scan = null; }
            _rooms.Clear();
        }

        public List<Room> Rooms()
        {
            var list = new List<Room>();
            foreach (var r in _rooms.Values) if (Time.unscaledTime - r.seen < 3.5f) list.Add(r);
            list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return list;
        }

        // ---------------------------------------------------------------------

        void Update()
        {
            while (_main.TryDequeue(out var action))
            {
                try { action(); } catch (Exception e) { Debug.LogException(e); }
            }

            if (IsHost && _beacon != null && Time.unscaledTime >= _nextBeacon && _beaconText != null)
            {
                _nextBeacon = Time.unscaledTime + 1f;
                var bytes = Encoding.UTF8.GetBytes(_beaconText());
                foreach (var target in _beaconTargets)
                {
                    try { _beacon.Send(bytes, bytes.Length, target); } catch { }
                }
            }

            if (_scan != null)
            {
                try
                {
                    while (_scan.Available > 0)
                    {
                        IPEndPoint from = null;
                        var data = _scan.Receive(ref from);
                        ParseBeacon(Encoding.UTF8.GetString(data), from);
                    }
                }
                catch { /* socket closed while scanning */ }
            }
        }

        void ParseBeacon(string text, IPEndPoint from)
        {
            // DORMANT1|room name|map id|players|capacity|seconds|kill limit|tcp port
            var f = text.Split('|');
            if (f.Length < 8 || f[0] != "DORMANT1") return;
            var room = new Room
            {
                address = from.Address.ToString(), name = f[1], mapId = f[2],
                players = ToInt(f[3]), capacity = ToInt(f[4]), seconds = ToInt(f[5]), kills = ToInt(f[6]), port = ToInt(f[7]),
                seen = Time.unscaledTime,
            };
            _rooms[room.Key] = room;
        }

        static int ToInt(string s) => int.TryParse(s, out int v) ? v : 0;

        // ---------------------------------------------------------------------

        public void Stop()
        {
            _stopping = true;
            Online = false;
            IsHost = false;
            try { _listener?.Stop(); } catch { }
            _listener = null;
            Peer[] copy; lock (_peers) { copy = _peers.ToArray(); _peers.Clear(); }
            foreach (var p in copy) { p.dead = true; try { p.tcp.Close(); } catch { } }
            try { _client?.Close(); } catch { }
            _client = null; _clientWriter = null;
            try { _beacon?.Close(); } catch { }
            _beacon = null;
            _beaconText = null;
            MyId = 0;
        }
    }
}
