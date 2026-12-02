using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using IronFauna.Boxing;
using IronFauna.Pilots;

namespace IronFauna.Brawl
{
    public enum BrawlNetRole
    {
        Offline = 0,
        Host = 1,
        Client = 2,
    }

    /// <summary>
    /// Online play over Unity Relay (no port forwarding): the host opens a Relay room and gets a short join code
    /// (e.g. K7QX2M) that friends type in. Host-authoritative: the host simulates every robot, friends send their
    /// controller input, and the host streams the full ragdoll pose of every robot back ~20 times a second.
    /// This class only moves packets; MechBrawlMatch decides what goes in them.
    /// </summary>
    public class MechBrawlNet : MonoBehaviour
    {
        public const int MaxRemotePlayers = 7;
        public const ushort DirectPort = 7777;
        private const uint Magic = 0x49464239; // "IFB9"

        public const byte PHello = 1;       // client -> host (reliable): pilot JSON
        public const byte PWelcome = 2;     // host -> client (reliable): your client id
        public const byte PIntent = 3;      // client -> host (unreliable): controller input
        public const byte PSetup = 4;       // host -> clients (reliable): arena seed + roster for a new round
        public const byte PSnapshot = 5;    // host -> clients (unreliable): every robot's pose and status
        public const byte PBanner = 6;      // host -> clients (reliable): centre-screen callout
        public const byte PHit = 7;         // host -> clients (unreliable): hit sparks / sounds
        public const byte PResult = 8;      // host -> one client (reliable): round pay for their pilot
        public const byte PLobbyState = 9;  // host -> clients (reliable): waiting lobby roster, mode & notifications
        public const byte PLobbyReady = 10; // client -> host (reliable): ready toggle
        public const byte PReturnLobby = 11;// host -> clients (reliable): return from match to waiting lobby
        public const byte PUpdatePilot = 12;// client -> host (reliable): updated pilot/loadout from lobby garage
        public const byte PParty = 13;      // host -> clients: title-screen party hub, pit sparring, wagers (PartySession)
        public const byte PPartyUp = 14;    // client -> host (reliable): party requests (wagers, new room after a promote)
        public const byte PRoundAck = 15;   // client -> host (reliable): client finished building round N (ready for 3-2-1-FIGHT!)
        public const byte PRoundGo = 16;    // host -> clients (reliable): synchronized 3-2-1-FIGHT! countdown start for round N
        public const byte PResyncReq = 17;  // client -> host (reliable): client missed PSetup for round N, resend immediately!

        /// <summary>Most friends this room accepts (the title-screen party is a 4-player squad: 3).</summary>
        public int maxRemotePlayers = MaxRemotePlayers;
        public bool IsRunning => _driver.IsCreated;

        public BrawlNetRole role = BrawlNetRole.Offline;
        public string JoinCode { get; private set; } = "";
        public string Status { get; private set; } = "";
        public bool IsDirectFallback { get; private set; }
        public string DirectHint { get; private set; } = "";
        /// <summary>Host: room open and code ready. Client: connected and welcomed.</summary>
        public bool Ready { get; private set; }
        public bool Failed { get; private set; }
        public int MyClientId { get; private set; } = -1;
        /// <summary>Client: the robot this PC controls (its input is sent to the host).</summary>
        public MechBoxer LocalGhost;
        /// <summary>Client: smoothed round-trip ping to host in milliseconds.</summary>
        public int ClientPingMs { get; private set; }

        public static ushort NowMs16() => (ushort)(Mathf.RoundToInt(Time.unscaledTime * 1000f) & 0xFFFF);

        public void UpdateClientPing(int rawRttMs)
        {
            rawRttMs = Mathf.Clamp(rawRttMs, 0, 999);
            _clientPingSmoothed = _clientPingSmoothed <= 0f ? rawRttMs : Mathf.Lerp(_clientPingSmoothed, rawRttMs, 0.25f);
            ClientPingMs = Mathf.RoundToInt(_clientPingSmoothed);
        }

        public class RemotePlayer
        {
            public int id;
            public NetworkConnection conn;
            public PilotProfile pilot;
            public float lastSeen;
            public bool isReady;
            public uint lastIntentSeq;
            public ushort lastClientSendMs;
            public int pingMs;
            // latest input from this friend
            public Vector2 move;
            public bool guard, sprint, grab, crouch, sit;
            public PunchType lastPunch;
            public int lastSlip;
            public int punchSerial, slipSerial;
            public int appliedPunch = -1, appliedSlip = -1;
            public float camYaw;          // their camera's heading: movement is camera-relative
            public Transform camProxy;     // host-side stand-in for that camera
        }

        public readonly List<RemotePlayer> Players = new List<RemotePlayer>();

        public event Action RoomReady;
        public event Action<RemotePlayer> PlayerJoined;
        public event Action<RemotePlayer> PlayerReadyChanged;
        public event Action<RemotePlayer> PlayerUpdated;
        public event Action<RemotePlayer> PlayerLeft;
        /// <summary>Client: a host packet arrived (type, body).</summary>
        public event Action<byte, byte[]> HostPacket;
        /// <summary>Host: a friend sent a packet this class does not handle itself (type, body).</summary>
        public event Action<RemotePlayer, byte, byte[]> ClientPacket;
        public event Action Disconnected;

        private NetworkDriver _driver;
        private NetworkPipeline _reliable, _unreliable;
        private NetworkConnection _toHost;
        private readonly List<NetworkConnection> _pending = new List<NetworkConnection>();
        private int _nextId = 1;
        private float _intentAccum;
        private uint _txIntentSeq;
        private int _lastSentPunchSerial = -1, _lastSentSlipSerial = -1;
        private float _clientPingSmoothed;
        private bool _destroyed;

        // ------------------------------------------------------------------ start / stop
        public async void StartNetwork(BrawlNetRole netRole, string joinCode)
        {
            StopNetwork();
            role = netRole;
            if (role == BrawlNetRole.Offline) return;
            Failed = false;
            Ready = false;
            IsDirectFallback = false;
            DirectHint = "";

            if (role == BrawlNetRole.Client)
            {
                string raw = (joinCode ?? "").Trim();
                if (raw.Length == 0) { Fail(new Exception("no join code entered")); return; }
                if (raw.Contains(".") || raw.Contains(":") || string.Equals(raw, "localhost", StringComparison.OrdinalIgnoreCase))
                {
                    StartDirectClient(raw);
                    return;
                }
            }

            try
            {
                Status = "SIGNING IN TO UNITY SERVICES...";
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (_destroyed) return;
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (_destroyed) return;

                if (role == BrawlNetRole.Host)
                {
                    Status = "OPENING ONLINE ROOM...";
                    Allocation a = await RelayService.Instance.CreateAllocationAsync(MaxRemotePlayers);
                    if (_destroyed) return;
                    string code = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                    if (_destroyed) return;
                    var ep = PickEndpoint(a.ServerEndpoints);
                    var data = new Unity.Networking.Transport.Relay.RelayServerData(ep.Host, (ushort)ep.Port, a.AllocationIdBytes, a.ConnectionData, a.ConnectionData, a.Key, ep.Secure, false);
                    CreateDriver(ref data);
                    if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new Exception("could not bind to the Relay server");
                    if (_driver.Listen() != 0) throw new Exception("could not listen on the Relay server");
                    JoinCode = code.ToUpperInvariant();
                    Ready = true;
                    Status = $"JOIN CODE  {JoinCode}";
                    Debug.Log($"[IronFauna Net] Hosting online room. Join code: {JoinCode}");
                    RoomReady?.Invoke();
                }
                else
                {
                    string code = (joinCode ?? "").Trim().ToUpperInvariant();
                    Status = $"JOINING {code}...";
                    JoinAllocation j = await RelayService.Instance.JoinAllocationAsync(code);
                    if (_destroyed) return;
                    var ep = PickEndpoint(j.ServerEndpoints);
                    var data = new Unity.Networking.Transport.Relay.RelayServerData(ep.Host, (ushort)ep.Port, j.AllocationIdBytes, j.ConnectionData, j.HostConnectionData, j.Key, ep.Secure, false);
                    CreateDriver(ref data);
                    if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new Exception("could not bind to the Relay server");
                    _toHost = _driver.Connect(data.Endpoint);
                    JoinCode = code;
                    Status = $"CONNECTING TO {code}...";
                }
            }
            catch (Exception ex)
            {
                if (role == BrawlNetRole.Host) StartDirectHostFallback(ex);
                else Fail(ex);
            }
        }

        private void StartDirectHostFallback(Exception relayEx)
        {
            Debug.LogWarning($"[IronFauna Net] Unity Relay unavailable ({relayEx?.Message}); falling back to Direct UDP on port {DirectPort}.");
            StopDriverOnly();
            try
            {
                CreateDirectDriver();
                if (_driver.Bind(NetworkEndpoint.AnyIpv4.WithPort(DirectPort)) != 0)
                    throw new Exception($"could not bind UDP port {DirectPort}");
                if (_driver.Listen() != 0)
                    throw new Exception($"could not listen on UDP port {DirectPort}");

                string lanIp = GetLocalIPv4();
                IsDirectFallback = true;
                JoinCode = $"{lanIp}:{DirectPort}";
                Ready = true;
                Status = $"DIRECT IP  {JoinCode}";
                DirectHint = "UNITY RELAY NOT LINKED — FRIENDS CAN JOIN WITH THIS IP (LAN / RADMIN / TAILSCALE / PORT 7777), OR LINK UNITY SERVICES > RELAY FOR 6-LETTER CODES.";
                Debug.Log($"[IronFauna Net] Direct UDP host listening on {JoinCode}");
                RoomReady?.Invoke();
            }
            catch (Exception directEx)
            {
                Fail(directEx);
            }
        }

        private void StartDirectClient(string raw)
        {
            try
            {
                string hostPart = raw;
                ushort port = DirectPort;
                int colon = raw.LastIndexOf(':');
                if (colon > 0 && colon < raw.Length - 1 && ushort.TryParse(raw.Substring(colon + 1), out ushort parsedPort))
                {
                    hostPart = raw.Substring(0, colon);
                    port = parsedPort;
                }
                if (string.Equals(hostPart, "localhost", StringComparison.OrdinalIgnoreCase)) hostPart = "127.0.0.1";
                if (!NetworkEndpoint.TryParse(hostPart, port, out NetworkEndpoint ep, NetworkFamily.Ipv4))
                {
                    var ips = Dns.GetHostAddresses(hostPart);
                    IPAddress v4 = null;
                    foreach (var ip in ips) if (ip.AddressFamily == AddressFamily.InterNetwork) { v4 = ip; break; }
                    if (v4 == null || !NetworkEndpoint.TryParse(v4.ToString(), port, out ep, NetworkFamily.Ipv4))
                        throw new Exception($"invalid host address '{raw}'");
                }

                CreateDirectDriver();
                if (_driver.Bind(NetworkEndpoint.AnyIpv4) != 0) throw new Exception("could not bind local UDP socket");
                _toHost = _driver.Connect(ep);
                IsDirectFallback = true;
                JoinCode = $"{hostPart}:{port}";
                Status = $"CONNECTING TO {JoinCode}...";
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        private static string GetLocalIPv4()
        {
            try
            {
                using (var sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    sock.Connect("8.8.8.8", 65530);
                    if (sock.LocalEndPoint is IPEndPoint ep) return ep.Address.ToString();
                }
            }
            catch { }
            try
            {
                foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private void Fail(Exception ex)
        {
            Failed = true;
            Ready = false;
            string msg = ex.Message ?? "";
            Debug.LogWarning($"[IronFauna Net] Online failed: {ex}");
            if (msg.IndexOf("project", StringComparison.OrdinalIgnoreCase) >= 0 || msg.IndexOf("cloud", StringComparison.OrdinalIgnoreCase) >= 0)
                Status = "ONLINE FAILED: LINK THE PROJECT IN EDIT > PROJECT SETTINGS > SERVICES, THEN TURN ON RELAY";
            else if (role == BrawlNetRole.Client && (msg.IndexOf("join", StringComparison.OrdinalIgnoreCase) >= 0 || msg.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0))
                Status = "COULDN'T FIND THAT JOIN CODE. CHECK IT AND TRY AGAIN";
            else
                Status = "ONLINE FAILED: " + msg.ToUpperInvariant();
        }

        private static RelayServerEndpoint PickEndpoint(List<RelayServerEndpoint> eps)
        {
            if (eps == null || eps.Count == 0) throw new Exception("Relay returned no server endpoints");
            foreach (var e in eps) if (e.ConnectionType == "dtls") return e;
            foreach (var e in eps) if (e.ConnectionType == "udp") return e;
            return eps[0];
        }

        private void CreateDriver(ref Unity.Networking.Transport.Relay.RelayServerData data)
        {
            var settings = new NetworkSettings();
            settings.WithRelayParameters(ref data);
            settings.WithFragmentationStageParameters(payloadCapacity: 64 * 1024);
            settings.WithReliableStageParameters(windowSize: 128);
            _driver = NetworkDriver.Create(settings);
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            _unreliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage));
        }

        private void CreateDirectDriver()
        {
            var settings = new NetworkSettings();
            settings.WithFragmentationStageParameters(payloadCapacity: 64 * 1024);
            settings.WithReliableStageParameters(windowSize: 128);
            _driver = NetworkDriver.Create(settings);
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            _unreliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage));
        }

        private void StopDriverOnly()
        {
            if (_driver.IsCreated)
            {
                try { _driver.Dispose(); } catch { }
            }
            _driver = default;
            _toHost = default;
        }

        public void StopNetwork()
        {
            if (_driver.IsCreated)
            {
                try
                {
                    if (role == BrawlNetRole.Host) foreach (var p in Players) if (p.conn.IsCreated) _driver.Disconnect(p.conn);
                    if (_toHost.IsCreated) _driver.Disconnect(_toHost);
                    _driver.ScheduleUpdate().Complete();
                }
                catch { }
                _driver.Dispose();
            }
            _driver = default;
            _toHost = default;
            Players.Clear();
            _pending.Clear();
            Ready = false;
            _intentAccum = 0f;
            _txIntentSeq = 0;
            _lastSentPunchSerial = -1;
            _lastSentSlipSerial = -1;
            ClientPingMs = 0;
            _clientPingSmoothed = 0f;
        }

        private void OnDestroy()
        {
            _destroyed = true;
            StopNetwork();
        }

        // ------------------------------------------------------------------ pump
        private void Update()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (role == BrawlNetRole.Host)
            {
                NetworkConnection c;
                while ((c = _driver.Accept()) != default) _pending.Add(c);

                NetworkEvent.Type t;
                while ((t = _driver.PopEvent(out NetworkConnection conn, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
                {
                    if (t == NetworkEvent.Type.Data) HostReceive(conn, ReadAll(ref reader));
                    else if (t == NetworkEvent.Type.Disconnect) HostDrop(conn);
                }
            }
            else if (role == BrawlNetRole.Client)
            {
                NetworkEvent.Type t;
                while ((t = _toHost.PopEvent(_driver, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
                {
                    if (t == NetworkEvent.Type.Connect)
                    {
                        Status = "CONNECTED. WAITING FOR THE HOST...";
                        SendHello();
                    }
                    else if (t == NetworkEvent.Type.Data) ClientReceive(ReadAll(ref reader));
                    else if (t == NetworkEvent.Type.Disconnect)
                    {
                        Ready = false;
                        Status = "DISCONNECTED FROM THE HOST. PRESS ESC";
                        _toHost = default;
                        Disconnected?.Invoke();
                    }
                }

                _intentAccum += Time.unscaledDeltaTime;
                bool actionPressed = Ready && LocalGhost != null &&
                    (LocalGhost.netPunchSerial != _lastSentPunchSerial || LocalGhost.netSlipSerial != _lastSentSlipSerial);
                if (Ready && LocalGhost != null && (actionPressed || _intentAccum >= 1f / 60f))
                {
                    _intentAccum = 0f;
                    SendIntent(LocalGhost);
                }
            }
        }

        private static byte[] ReadAll(ref DataStreamReader reader)
        {
            int n = reader.Length;
            var arr = new NativeArray<byte>(n, Allocator.Temp);
            reader.ReadBytes(arr);
            byte[] b = arr.ToArray();
            arr.Dispose();
            return b;
        }

        // ------------------------------------------------------------------ host side
        private void HostReceive(NetworkConnection conn, byte[] data)
        {
            if (!Unwrap(data, out byte type, out BinaryReader br)) return;
            using (br)
            {
                if (type == PHello)
                {
                    if (FindPlayer(conn) != null) return;
                    if (Players.Count >= Mathf.Clamp(maxRemotePlayers, 1, MaxRemotePlayers)) { _driver.Disconnect(conn); return; }
                    PilotProfile pilot = null;
                    try { pilot = JsonUtility.FromJson<PilotProfile>(br.ReadString()); } catch { }
                    if (pilot == null) pilot = new PilotProfile { name = "FRIEND" };
                    if (pilot.loadout == null) pilot.loadout = IronFauna.Clamshell.MechLoadout.Default();
                    pilot.name = string.IsNullOrWhiteSpace(pilot.name) ? "FRIEND" : pilot.name.Trim().ToUpperInvariant();
                    if (pilot.name.Length > 16) pilot.name = pilot.name.Substring(0, 16);
                    var p = new RemotePlayer { id = _nextId++, conn = conn, pilot = pilot, lastSeen = Time.unscaledTime };
                    Players.Add(p);
                    _pending.Remove(conn);
                    SendTo(p, PWelcome, w => w.Write(p.id), true);
                    Debug.Log($"[IronFauna Net] {pilot.name} joined (id {p.id})");
                    PlayerJoined?.Invoke(p);
                }
                else if (type == PLobbyReady)
                {
                    var p = FindPlayer(conn);
                    if (p == null) return;
                    p.isReady = br.ReadBoolean();
                    PlayerReadyChanged?.Invoke(p);
                }
                else if (type == PUpdatePilot)
                {
                    var p = FindPlayer(conn);
                    if (p == null) return;
                    PilotProfile updated = null;
                    try { updated = JsonUtility.FromJson<PilotProfile>(br.ReadString()); } catch { }
                    if (updated != null)
                    {
                        if (updated.loadout == null) updated.loadout = IronFauna.Clamshell.MechLoadout.Default();
                        updated.name = string.IsNullOrWhiteSpace(updated.name) ? "FRIEND" : updated.name.Trim().ToUpperInvariant();
                        if (updated.name.Length > 16) updated.name = updated.name.Substring(0, 16);
                        p.pilot = updated;
                    }
                    PlayerUpdated?.Invoke(p);
                }
                else if (type == PIntent)
                {
                    var p = FindPlayer(conn);
                    if (p == null) return;
                    uint seq = br.ReadUInt32();
                    ushort clientMs = br.ReadUInt16();
                    if (seq <= p.lastIntentSeq) return; // drop out-of-order stale UDP input
                    p.lastIntentSeq = seq;
                    p.lastClientSendMs = clientMs;
                    p.lastSeen = Time.unscaledTime;
                    p.move = new Vector2(br.ReadSingle(), br.ReadSingle());
                    byte f = br.ReadByte();
                    p.guard = (f & 1) != 0; p.sprint = (f & 2) != 0; p.grab = (f & 4) != 0; p.crouch = (f & 8) != 0; p.sit = (f & 16) != 0;
                    p.lastPunch = (PunchType)br.ReadByte();
                    p.punchSerial = br.ReadInt32();
                    p.lastSlip = br.ReadSByte();
                    p.slipSerial = br.ReadInt32();
                    p.camYaw = br.ReadSingle();
                }
                else
                {
                    var p = FindPlayer(conn);
                    if (p == null) return;
                    p.lastSeen = Time.unscaledTime;
                    int pos = (int)br.BaseStream.Position;
                    byte[] body = new byte[data.Length - pos];
                    Array.Copy(data, pos, body, 0, body.Length);
                    ClientPacket?.Invoke(p, type, body);
                }
            }
        }

        /// <summary>Host: drops a friend from the room (party KICK).</summary>
        public void Kick(RemotePlayer p)
        {
            if (p == null || role != BrawlNetRole.Host || !_driver.IsCreated) return;
            try { if (p.conn.IsCreated) _driver.Disconnect(p.conn); } catch { }
            HostDrop(p.conn);
        }

        /// <summary>
        /// Forgets every event handler. A match that borrowed the party's connection calls this when it ends, so its
        /// handlers (on objects that are about to be destroyed) never run again; the party hooks itself back up.
        /// </summary>
        public void ClearSubscribers()
        {
            RoomReady = null;
            PlayerJoined = null;
            PlayerReadyChanged = null;
            PlayerUpdated = null;
            PlayerLeft = null;
            HostPacket = null;
            ClientPacket = null;
            Disconnected = null;
            LocalGhost = null;
        }

        private void HostDrop(NetworkConnection conn)
        {
            _pending.Remove(conn);
            var p = FindPlayer(conn);
            if (p == null) return;
            Players.Remove(p);
            if (p.camProxy != null) Destroy(p.camProxy.gameObject);
            Debug.Log($"[IronFauna Net] {p.pilot.name} left");
            PlayerLeft?.Invoke(p);
        }

        private RemotePlayer FindPlayer(NetworkConnection conn)
        {
            foreach (var p in Players) if (p.conn == conn) return p;
            return null;
        }

        /// <summary>Host: drives a friend's robot with the input they sent. Presses (punches, slips) are applied once each.</summary>
        public void ApplyIntent(RemotePlayer p, MechBoxer ghost)
        {
            if (p == null || ghost == null) return;
            if (p.camProxy == null)
            {
                p.camProxy = new GameObject($"NetCam_{p.id}").transform;
                p.camProxy.SetParent(transform, false);
            }
            p.camProxy.rotation = Quaternion.Euler(0f, p.camYaw, 0f);
            ghost.moveReference = p.camProxy;
            ghost.lockOn = false;
            var i = ghost.intent;
            i.move = p.move;
            i.guard = p.guard;
            i.sprint = p.sprint;
            i.grab = p.grab;
            i.crouch = p.crouch;
            i.sit = p.sit;
            if (p.appliedPunch < 0) p.appliedPunch = p.punchSerial;
            if (p.appliedSlip < 0) p.appliedSlip = p.slipSerial;
            if (p.punchSerial != p.appliedPunch)
            {
                ghost.mashCount += Mathf.Clamp(p.punchSerial - p.appliedPunch, 1, 10);
                p.appliedPunch = p.punchSerial;
                if (p.lastPunch != PunchType.None) i.punch = p.lastPunch;
            }
            if (p.slipSerial != p.appliedSlip)
            {
                ghost.mashCount += Mathf.Clamp(p.slipSerial - p.appliedSlip, 1, 10);
                p.appliedSlip = p.slipSerial;
                if (p.lastSlip != 0) i.slip = p.lastSlip;
            }
            ghost.intent = i;
        }

        /// <summary>Resets every remote player's ready checkmark at the start of a new between-rounds ready-up sequence.</summary>
        public void ResetAllReadyStates()
        {
            foreach (var p in Players) p.isReady = false;
        }

        /// <summary>Clears stale per-round input serials so old punches/slips never carry across rounds.</summary>
        public void ResetPerRoundInputState()
        {
            _lastSentPunchSerial = -1;
            _lastSentSlipSerial = -1;
            foreach (var p in Players)
            {
                p.move = Vector2.zero;
                p.guard = p.sprint = p.grab = p.crouch = p.sit = false;
                p.lastPunch = PunchType.None;
                p.lastSlip = 0;
                p.appliedPunch = p.punchSerial;
                p.appliedSlip = p.slipSerial;
            }
        }

        public void SendReady(bool ready)
        {
            if (role != BrawlNetRole.Client || !Ready) return;
            SendToHost(PLobbyReady, w => w.Write(ready), true);
        }

        public void SendRoundAck(int round)
        {
            if (role != BrawlNetRole.Client || !Ready) return;
            SendToHost(PRoundAck, w => w.Write(round), true);
        }

        public void SendResyncRequest(int hostRound)
        {
            if (role != BrawlNetRole.Client || !Ready) return;
            SendToHost(PResyncReq, w => w.Write(hostRound), true);
        }

        public void SendPilotUpdate()
        {
            if (role != BrawlNetRole.Client || !Ready) return;
            var pilot = PilotStore.ForSlot(0);
            string json = pilot != null ? JsonUtility.ToJson(pilot) : JsonUtility.ToJson(new PilotProfile { name = "FRIEND" });
            SendToHost(PUpdatePilot, w => w.Write(json), true);
        }

        // ------------------------------------------------------------------ client side
        private void SendHello()
        {
            var pilot = PilotStore.ForSlot(0);
            string json = pilot != null ? JsonUtility.ToJson(pilot) : JsonUtility.ToJson(new PilotProfile { name = "FRIEND" });
            SendToHost(PHello, w => w.Write(json), true);
        }

        private void SendIntent(MechBoxer g)
        {
            _txIntentSeq++;
            _lastSentPunchSerial = g.netPunchSerial;
            _lastSentSlipSerial = g.netSlipSerial;
            uint seq = _txIntentSeq;
            ushort clientMs = NowMs16();
            var i = g.intent;
            SendToHost(PIntent, w =>
            {
                w.Write(seq);
                w.Write(clientMs);
                w.Write(i.move.x);
                w.Write(i.move.y);
                byte f = 0;
                if (i.guard) f |= 1;
                if (i.sprint) f |= 2;
                if (i.grab) f |= 4;
                if (i.crouch) f |= 8;
                if (i.sit) f |= 16;
                w.Write(f);
                w.Write((byte)g.netLastPunch);
                w.Write(g.netPunchSerial);
                w.Write((sbyte)g.netLastSlip);
                w.Write(g.netSlipSerial);
                w.Write(g.moveReference != null ? g.moveReference.eulerAngles.y : g.transform.eulerAngles.y);
            }, false);
        }

        private void ClientReceive(byte[] data)
        {
            if (!Unwrap(data, out byte type, out BinaryReader br)) return;
            using (br)
            {
                if (type == PWelcome)
                {
                    MyClientId = br.ReadInt32();
                    Ready = true;
                    Status = $"ONLINE  //  ROOM {JoinCode}";
                    return;
                }
                int pos = (int)br.BaseStream.Position;
                byte[] body = new byte[data.Length - pos];
                Array.Copy(data, pos, body, 0, body.Length);
                HostPacket?.Invoke(type, body);
            }
        }

        // ------------------------------------------------------------------ sending
        private static byte[] Wrap(byte type, Action<BinaryWriter> write)
        {
            using (var ms = new MemoryStream(256))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(Magic);
                bw.Write(type);
                write?.Invoke(bw);
                bw.Flush();
                return ms.ToArray();
            }
        }

        private static bool Unwrap(byte[] data, out byte type, out BinaryReader br)
        {
            type = 0;
            br = null;
            if (data == null || data.Length < 5) return false;
            br = new BinaryReader(new MemoryStream(data));
            if (br.ReadUInt32() != Magic) { br.Dispose(); br = null; return false; }
            type = br.ReadByte();
            return true;
        }

        private bool SendRaw(NetworkConnection c, bool reliable, byte[] bytes)
        {
            if (!_driver.IsCreated || !c.IsCreated) return false;
            int status = _driver.BeginSend(reliable ? _reliable : _unreliable, c, out DataStreamWriter w, bytes.Length);
            if (status < 0) return false;
            var arr = new NativeArray<byte>(bytes, Allocator.Temp);
            w.WriteBytes(arr);
            arr.Dispose();
            if (w.HasFailedWrites)
            {
                _driver.AbortSend(w);
                return false;
            }
            return _driver.EndSend(w) >= 0;
        }

        public bool SendToHost(byte type, Action<BinaryWriter> write, bool reliable)
        {
            if (role != BrawlNetRole.Client) return false;
            return SendRaw(_toHost, reliable, Wrap(type, write));
        }

        public bool SendTo(RemotePlayer p, byte type, Action<BinaryWriter> write, bool reliable)
        {
            if (role != BrawlNetRole.Host || p == null) return false;
            return SendRaw(p.conn, reliable, Wrap(type, write));
        }

        public bool SendToAll(byte type, Action<BinaryWriter> write, bool reliable)
        {
            if (role != BrawlNetRole.Host || Players.Count == 0) return false;
            byte[] bytes = Wrap(type, write);
            bool ok = true;
            foreach (var p in Players) if (!SendRaw(p.conn, reliable, bytes)) ok = false;
            return ok;
        }

        public bool SendRawWrappedTo(RemotePlayer p, byte type, byte[] body, bool reliable)
        {
            if (role != BrawlNetRole.Host || p == null || body == null) return false;
            byte[] wrapped = Wrap(type, w => w.Write(body));
            return SendRaw(p.conn, reliable, wrapped);
        }
    }
}
