using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

public struct PlayerNetState
{
    public int PlayerId;
    public Vector3 Position;
    public float Yaw;
    public float Pitch;
    public float MoveX;
    public float MoveZ;
    public float Speed;
    public float VerticalVel;
    public byte Flags; // bit0: grounded, bit1: crouching, bit2: aiming, bit3: weaponEquipped
}

public struct DiscoveredLanRoom
{
    public string HostName;
    public string IpAddress;
    public int PlayerCount;
    public float LastSeenTime;
}

/// <summary>
/// Yengil, nol-paketli UDP Multiplayer sessiyasi va LAN qidiruvi (Zero-GC hot path).
/// Bitta kompyuterda 2 ta oyna, Wi-Fi LAN va Radmin VPN orqali ishlaydi.
/// </summary>
public class ArenaNetSession : MonoBehaviour
{
    public const int GamePort = 7777;
    public const int DiscoveryPort = 7778;
    public const int MaxPlayers = 8;
    private const float TimeoutSeconds = 6.0f;
    private const float BeaconInterval = 1.0f;
    private const float HelloRetryInterval = 0.45f;

    public const byte PktHello = 1;
    public const byte PktWelcome = 2;
    public const byte PktPlayerJoined = 3;
    public const byte PktPlayerLeft = 4;
    public const byte PktState = 5;
    public const byte PktFire = 6;
    public const byte PktHitClaim = 7;
    public const byte PktHealthSync = 8;
    public const byte PktHitConfirm = 9;
    public const byte PktKillEvent = 10;
    public const byte PktRespawn = 11;
    public const byte PktMatchOver = 12;
    public const byte PktMatchReset = 13;
    public const byte PktLeave = 14;

    private const string BeaconPrefix = "ARENA_LAN|";

    public bool IsHost { get; private set; }
    public bool IsClient { get; private set; }
    public bool IsConnected { get; private set; }
    public bool IsConnecting { get; private set; }
    public int LocalPlayerId { get; private set; }
    public string StatusText { get; private set; } = string.Empty;

    public readonly List<DiscoveredLanRoom> DiscoveredRooms = new List<DiscoveredLanRoom>(8);

    public event Action<int, int, List<KeyValuePair<int, string>>> OnClientWelcome;
    public event Action<int, string> OnPlayerJoined;
    public event Action<int> OnPlayerLeft;
    public event Action<PlayerNetState> OnRemoteState;
    public event Action<int, Vector3, Vector3, Vector3, bool> OnRemoteFire;
    public event Action<int, int, float, bool> OnHostHitClaim;
    public event Action<int, float, float, bool> OnHealthSync;
    public event Action<bool, bool> OnHitConfirm;
    public event Action<int, int, bool, int, int> OnKillEvent;
    public event Action<int, Vector3, float> OnRespawn;
    public event Action<int> OnMatchOver;
    public event Action OnMatchReset;
    public event Action<string> OnDisconnected;

    private sealed class ClientPeer
    {
        public int PlayerId;
        public string Name;
        public IPEndPoint EndPoint;
        public float LastHeardTime;
    }

    private UdpClient gameUdp;
    private UdpClient discoveryUdp;
    private IPEndPoint hostEndPoint;
    private IPEndPoint broadcastEndPoint;
    private readonly List<ClientPeer> peers = new List<ClientPeer>(MaxPlayers);
    private readonly byte[] txBuf = new byte[1024];
    private string localPlayerName = "Askar";
    private int hostWinScore = 10;
    private float lastHostHeardTime;
    private float beaconTimer;
    private float helloTimer;
    private float connectStartTime;

    void Awake()
    {
        Application.runInBackground = true;
        broadcastEndPoint = new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
    }

    void Update()
    {
        DrainDiscoverySocket();
        DrainGameSocket();
        TickTimers();
    }

    void OnDestroy()
    {
        Disconnect(false);
        StopLanDiscovery();
    }

    void OnApplicationQuit()
    {
        Disconnect(false);
        StopLanDiscovery();
    }

    public void StartHost(string playerName, int winScore)
    {
        Disconnect(false);
        StopLanDiscovery();

        localPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Host_Askar" : playerName.Trim();
        hostWinScore = Mathf.Max(1, winScore);

        try
        {
            gameUdp = new UdpClient(AddressFamily.InterNetwork);
            gameUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            gameUdp.EnableBroadcast = true;
            gameUdp.Client.Bind(new IPEndPoint(IPAddress.Any, GamePort));

            IsHost = true;
            IsClient = false;
            IsConnected = true;
            IsConnecting = false;
            LocalPlayerId = 1;
            beaconTimer = 0f;
            StatusText = "Xona ochildi! Do'stlar ulanishini kutmoqda...";
        }
        catch (Exception ex)
        {
            StatusText = "Port 7777 band: " + ex.Message;
            Disconnect(false);
        }
    }

    public void StartClient(string hostIp, string playerName)
    {
        Disconnect(false);
        StopLanDiscovery();

        localPlayerName = string.IsNullOrWhiteSpace(playerName) ? "Askar" : playerName.Trim();
        string cleanIp = string.IsNullOrWhiteSpace(hostIp) ? "127.0.0.1" : hostIp.Trim();

        if (!IPAddress.TryParse(cleanIp, out IPAddress parsedIp))
        {
            StatusText = "IP manzil noto'g'ri!";
            return;
        }

        try
        {
            hostEndPoint = new IPEndPoint(parsedIp, GamePort);
            gameUdp = new UdpClient(AddressFamily.InterNetwork);
            gameUdp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));

            IsHost = false;
            IsClient = true;
            IsConnected = false;
            IsConnecting = true;
            LocalPlayerId = 0;
            connectStartTime = Time.unscaledTime;
            helloTimer = 0f;
            lastHostHeardTime = Time.unscaledTime;
            StatusText = "Ulanmoqda: " + cleanIp + "...";
            SendHello();
        }
        catch (Exception ex)
        {
            StatusText = "Ulanish xatosi: " + ex.Message;
            Disconnect(false);
        }
    }

    public void Disconnect(bool notify = true)
    {
        if (IsClient && gameUdp != null && hostEndPoint != null && LocalPlayerId > 0)
        {
            try
            {
                int len = 0;
                WriteByte(ref len, PktLeave);
                WriteInt(ref len, LocalPlayerId);
                gameUdp.Send(txBuf, len, hostEndPoint);
            }
            catch { }
        }

        if (gameUdp != null)
        {
            try { gameUdp.Close(); } catch { }
            gameUdp = null;
        }

        peers.Clear();
        bool wasActive = IsHost || IsClient || IsConnected || IsConnecting;
        IsHost = false;
        IsClient = false;
        IsConnected = false;
        IsConnecting = false;
        LocalPlayerId = 0;
        hostEndPoint = null;

        if (notify && wasActive)
        {
            OnDisconnected?.Invoke(StatusText);
        }
    }

    public void StartLanDiscovery()
    {
        if (discoveryUdp != null) return;

        try
        {
            discoveryUdp = new UdpClient(AddressFamily.InterNetwork);
            discoveryUdp.ExclusiveAddressUse = false;
            discoveryUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            discoveryUdp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
        }
        catch
        {
            if (discoveryUdp != null)
            {
                try { discoveryUdp.Close(); } catch { }
                discoveryUdp = null;
            }
        }
    }

    public void StopLanDiscovery()
    {
        if (discoveryUdp != null)
        {
            try { discoveryUdp.Close(); } catch { }
            discoveryUdp = null;
        }
        DiscoveredRooms.Clear();
    }

    public void SendLocalState(in PlayerNetState state)
    {
        if (!IsConnected || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktState);
        WriteInt(ref len, state.PlayerId);
        WriteFloat(ref len, state.Position.x);
        WriteFloat(ref len, state.Position.y);
        WriteFloat(ref len, state.Position.z);
        WriteFloat(ref len, state.Yaw);
        WriteFloat(ref len, state.Pitch);
        WriteFloat(ref len, state.MoveX);
        WriteFloat(ref len, state.MoveZ);
        WriteFloat(ref len, state.Speed);
        WriteFloat(ref len, state.VerticalVel);
        WriteByte(ref len, state.Flags);

        if (IsHost) BroadcastBytes(txBuf, len, 0);
        else SendToHost(txBuf, len);
    }

    public void SendFire(int shooterId, Vector3 muzzle, Vector3 target, Vector3 hitNormal, bool hasHit)
    {
        if (!IsConnected || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktFire);
        WriteInt(ref len, shooterId);
        WriteVec3(ref len, muzzle);
        WriteVec3(ref len, target);
        WriteVec3(ref len, hitNormal);
        WriteByte(ref len, hasHit ? (byte)1 : (byte)0);

        if (IsHost) BroadcastBytes(txBuf, len, 0);
        else SendToHost(txBuf, len);
    }

    public void SendHitClaim(int targetId, float damage, bool isHeadshot)
    {
        if (!IsConnected || !IsClient || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktHitClaim);
        WriteInt(ref len, targetId);
        WriteFloat(ref len, damage);
        WriteByte(ref len, isHeadshot ? (byte)1 : (byte)0);
        SendToHost(txBuf, len);
    }

    public void HostBroadcastHealth(int playerId, float health, float shield, bool isDead)
    {
        if (!IsHost || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktHealthSync);
        WriteInt(ref len, playerId);
        WriteFloat(ref len, health);
        WriteFloat(ref len, shield);
        WriteByte(ref len, isDead ? (byte)1 : (byte)0);
        BroadcastBytes(txBuf, len, 0);
    }

    public void HostSendHitConfirm(int shooterId, bool isHeadshot, bool isKill)
    {
        if (!IsHost || gameUdp == null) return;
        ClientPeer peer = FindPeerById(shooterId);
        if (peer == null) return;

        int len = 0;
        WriteByte(ref len, PktHitConfirm);
        WriteByte(ref len, isHeadshot ? (byte)1 : (byte)0);
        WriteByte(ref len, isKill ? (byte)1 : (byte)0);
        SafeSend(txBuf, len, peer.EndPoint);
    }

    public void HostBroadcastKill(int killerId, int victimId, bool isHeadshot, int killerKills, int victimDeaths)
    {
        if (!IsHost || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktKillEvent);
        WriteInt(ref len, killerId);
        WriteInt(ref len, victimId);
        WriteByte(ref len, isHeadshot ? (byte)1 : (byte)0);
        WriteInt(ref len, killerKills);
        WriteInt(ref len, victimDeaths);
        BroadcastBytes(txBuf, len, 0);
    }

    public void HostBroadcastRespawn(int playerId, Vector3 pos, float yaw)
    {
        if (!IsHost || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktRespawn);
        WriteInt(ref len, playerId);
        WriteVec3(ref len, pos);
        WriteFloat(ref len, yaw);
        BroadcastBytes(txBuf, len, 0);
    }

    public void HostBroadcastMatchOver(int winnerId)
    {
        if (!IsHost || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktMatchOver);
        WriteInt(ref len, winnerId);
        BroadcastBytes(txBuf, len, 0);
    }

    public void HostBroadcastMatchReset()
    {
        if (!IsHost || gameUdp == null) return;

        int len = 0;
        WriteByte(ref len, PktMatchReset);
        BroadcastBytes(txBuf, len, 0);
    }

    public static string GetLocalIPv4Summary()
    {
        StringBuilder sb = new StringBuilder(64);
        try
        {
            NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < nics.Length; i++)
            {
                NetworkInterface nic = nics[i];
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties props = nic.GetIPProperties();
                for (int a = 0; a < props.UnicastAddresses.Count; a++)
                {
                    UnicastIPAddressInformation ua = props.UnicastAddresses[a];
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(ip);
                }
            }
        }
        catch { }

        return sb.Length > 0 ? sb.ToString() : "127.0.0.1";
    }

    private void TickTimers()
    {
        float now = Time.unscaledTime;

        for (int i = DiscoveredRooms.Count - 1; i >= 0; i--)
        {
            if (now - DiscoveredRooms[i].LastSeenTime > 3.5f)
            {
                DiscoveredRooms.RemoveAt(i);
            }
        }

        if (IsHost && gameUdp != null)
        {
            beaconTimer -= Time.unscaledDeltaTime;
            if (beaconTimer <= 0f)
            {
                beaconTimer = BeaconInterval;
                SendLanBeacon();
            }

            for (int i = peers.Count - 1; i >= 0; i--)
            {
                if (now - peers[i].LastHeardTime > TimeoutSeconds)
                {
                    int leftId = peers[i].PlayerId;
                    peers.RemoveAt(i);
                    BroadcastPlayerLeft(leftId);
                    OnPlayerLeft?.Invoke(leftId);
                }
            }
        }
        else if (IsClient && gameUdp != null)
        {
            if (IsConnecting)
            {
                if (now - connectStartTime > 5.0f)
                {
                    StatusText = "Host topilmadi (IP yoki Firewallni tekshiring)!";
                    Disconnect(true);
                    return;
                }

                helloTimer -= Time.unscaledDeltaTime;
                if (helloTimer <= 0f)
                {
                    helloTimer = HelloRetryInterval;
                    SendHello();
                }
            }
            else if (IsConnected && now - lastHostHeardTime > TimeoutSeconds)
            {
                StatusText = "Host bilan aloqa uzildi.";
                Disconnect(true);
            }
        }
    }

    private void SendLanBeacon()
    {
        string msg = BeaconPrefix + localPlayerName.Replace("|", " ") + "|" + (peers.Count + 1) + "|" + GamePort;
        byte[] data = Encoding.UTF8.GetBytes(msg);
        SafeSend(data, data.Length, broadcastEndPoint);
    }

    private void SendHello()
    {
        int len = 0;
        WriteByte(ref len, PktHello);
        WriteString(ref len, localPlayerName);
        SendToHost(txBuf, len);
    }

    private void DrainDiscoverySocket()
    {
        if (discoveryUdp == null) return;

        while (discoveryUdp.Available > 0)
        {
            try
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = discoveryUdp.Receive(ref remote);
                string text = Encoding.UTF8.GetString(data);
                if (!text.StartsWith(BeaconPrefix, StringComparison.Ordinal)) continue;

                string[] parts = text.Split('|');
                if (parts.Length < 4) continue;

                string hostName = parts[1];
                int.TryParse(parts[2], out int count);
                string ip = remote.Address.ToString();

                bool updated = false;
                for (int i = 0; i < DiscoveredRooms.Count; i++)
                {
                    if (string.Equals(DiscoveredRooms[i].IpAddress, ip, StringComparison.Ordinal))
                    {
                        DiscoveredRooms[i] = new DiscoveredLanRoom
                        {
                            HostName = hostName,
                            IpAddress = ip,
                            PlayerCount = Mathf.Max(1, count),
                            LastSeenTime = Time.unscaledTime
                        };
                        updated = true;
                        break;
                    }
                }

                if (!updated)
                {
                    DiscoveredRooms.Add(new DiscoveredLanRoom
                    {
                        HostName = hostName,
                        IpAddress = ip,
                        PlayerCount = Mathf.Max(1, count),
                        LastSeenTime = Time.unscaledTime
                    });
                }
            }
            catch { break; }
        }
    }

    private void DrainGameSocket()
    {
        if (gameUdp == null) return;

        while (gameUdp != null && gameUdp.Available > 0)
        {
            try
            {
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                byte[] pkt = gameUdp.Receive(ref remote);
                if (pkt == null || pkt.Length == 0) continue;

                if (IsHost) HandleHostPacket(pkt, remote);
                else if (IsClient) HandleClientPacket(pkt);
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
        }
    }

    private void HandleHostPacket(byte[] pkt, IPEndPoint remote)
    {
        int offset = 0;
        byte type = ReadByte(pkt, ref offset);

        if (type == PktHello)
        {
            string name = ReadString(pkt, ref offset);
            ClientPeer existing = FindPeerByEndPoint(remote);
            if (existing != null)
            {
                existing.LastHeardTime = Time.unscaledTime;
                SendWelcomeToPeer(existing);
                return;
            }

            int assignedId = AllocatePlayerId();
            if (assignedId <= 0) return;

            ClientPeer peer = new ClientPeer
            {
                PlayerId = assignedId,
                Name = string.IsNullOrWhiteSpace(name) ? ("Askar_" + assignedId) : name.Trim(),
                EndPoint = remote,
                LastHeardTime = Time.unscaledTime
            };
            peers.Add(peer);

            SendWelcomeToPeer(peer);
            BroadcastPlayerJoined(peer.PlayerId, peer.Name, peer.PlayerId);
            OnPlayerJoined?.Invoke(peer.PlayerId, peer.Name);
            return;
        }

        ClientPeer sender = FindPeerByEndPoint(remote);
        if (sender == null) return;
        sender.LastHeardTime = Time.unscaledTime;

        switch (type)
        {
            case PktLeave:
                peers.Remove(sender);
                BroadcastPlayerLeft(sender.PlayerId);
                OnPlayerLeft?.Invoke(sender.PlayerId);
                break;

            case PktState:
                if (TryReadState(pkt, ref offset, out PlayerNetState state))
                {
                    state.PlayerId = sender.PlayerId;
                    OnRemoteState?.Invoke(state);
                    BroadcastBytes(pkt, pkt.Length, sender.PlayerId);
                }
                break;

            case PktFire:
                ReadInt(pkt, ref offset); // overwrite with verified sender id
                Vector3 muzzle = ReadVec3(pkt, ref offset);
                Vector3 target = ReadVec3(pkt, ref offset);
                Vector3 normal = ReadVec3(pkt, ref offset);
                bool hasHit = ReadByte(pkt, ref offset) != 0;

                OnRemoteFire?.Invoke(sender.PlayerId, muzzle, target, normal, hasHit);

                int outLen = 0;
                WriteByte(ref outLen, PktFire);
                WriteInt(ref outLen, sender.PlayerId);
                WriteVec3(ref outLen, muzzle);
                WriteVec3(ref outLen, target);
                WriteVec3(ref outLen, normal);
                WriteByte(ref outLen, hasHit ? (byte)1 : (byte)0);
                BroadcastBytes(txBuf, outLen, sender.PlayerId);
                break;

            case PktHitClaim:
                int targetId = ReadInt(pkt, ref offset);
                float dmg = ReadFloat(pkt, ref offset);
                bool headshot = ReadByte(pkt, ref offset) != 0;
                OnHostHitClaim?.Invoke(sender.PlayerId, targetId, dmg, headshot);
                break;
        }
    }

    private void HandleClientPacket(byte[] pkt)
    {
        lastHostHeardTime = Time.unscaledTime;
        int offset = 0;
        byte type = ReadByte(pkt, ref offset);

        switch (type)
        {
            case PktWelcome:
                LocalPlayerId = ReadInt(pkt, ref offset);
                int winScore = ReadInt(pkt, ref offset);
                int count = ReadByte(pkt, ref offset);
                List<KeyValuePair<int, string>> roster = new List<KeyValuePair<int, string>>(count);
                for (int i = 0; i < count; i++)
                {
                    int pid = ReadInt(pkt, ref offset);
                    string pname = ReadString(pkt, ref offset);
                    roster.Add(new KeyValuePair<int, string>(pid, pname));
                }
                IsConnecting = false;
                IsConnected = true;
                StatusText = "Ulandi!";
                OnClientWelcome?.Invoke(LocalPlayerId, winScore, roster);
                break;

            case PktPlayerJoined:
            {
                int pid = ReadInt(pkt, ref offset);
                string pname = ReadString(pkt, ref offset);
                OnPlayerJoined?.Invoke(pid, pname);
                break;
            }

            case PktPlayerLeft:
                OnPlayerLeft?.Invoke(ReadInt(pkt, ref offset));
                break;

            case PktState:
                if (TryReadState(pkt, ref offset, out PlayerNetState state) && state.PlayerId != LocalPlayerId)
                {
                    OnRemoteState?.Invoke(state);
                }
                break;

            case PktFire:
            {
                int shooterId = ReadInt(pkt, ref offset);
                Vector3 muzzle = ReadVec3(pkt, ref offset);
                Vector3 target = ReadVec3(pkt, ref offset);
                Vector3 normal = ReadVec3(pkt, ref offset);
                bool hasHit = ReadByte(pkt, ref offset) != 0;
                if (shooterId != LocalPlayerId)
                {
                    OnRemoteFire?.Invoke(shooterId, muzzle, target, normal, hasHit);
                }
                break;
            }

            case PktHealthSync:
            {
                int pid = ReadInt(pkt, ref offset);
                float hp = ReadFloat(pkt, ref offset);
                float sh = ReadFloat(pkt, ref offset);
                bool dead = ReadByte(pkt, ref offset) != 0;
                OnHealthSync?.Invoke(pid, hp, sh, dead);
                break;
            }

            case PktHitConfirm:
            {
                bool hs = ReadByte(pkt, ref offset) != 0;
                bool kill = ReadByte(pkt, ref offset) != 0;
                OnHitConfirm?.Invoke(hs, kill);
                break;
            }

            case PktKillEvent:
            {
                int killerId = ReadInt(pkt, ref offset);
                int victimId = ReadInt(pkt, ref offset);
                bool hs = ReadByte(pkt, ref offset) != 0;
                int kKills = ReadInt(pkt, ref offset);
                int vDeaths = ReadInt(pkt, ref offset);
                OnKillEvent?.Invoke(killerId, victimId, hs, kKills, vDeaths);
                break;
            }

            case PktRespawn:
            {
                int pid = ReadInt(pkt, ref offset);
                Vector3 pos = ReadVec3(pkt, ref offset);
                float yaw = ReadFloat(pkt, ref offset);
                OnRespawn?.Invoke(pid, pos, yaw);
                break;
            }

            case PktMatchOver:
                OnMatchOver?.Invoke(ReadInt(pkt, ref offset));
                break;

            case PktMatchReset:
                OnMatchReset?.Invoke();
                break;
        }
    }

    private void SendWelcomeToPeer(ClientPeer targetPeer)
    {
        int len = 0;
        WriteByte(ref len, PktWelcome);
        WriteInt(ref len, targetPeer.PlayerId);
        WriteInt(ref len, hostWinScore);
        WriteByte(ref len, (byte)(peers.Count + 1));

        WriteInt(ref len, 1);
        WriteString(ref len, localPlayerName);
        for (int i = 0; i < peers.Count; i++)
        {
            WriteInt(ref len, peers[i].PlayerId);
            WriteString(ref len, peers[i].Name);
        }

        SafeSend(txBuf, len, targetPeer.EndPoint);
    }

    private void BroadcastPlayerJoined(int playerId, string name, int excludeId)
    {
        int len = 0;
        WriteByte(ref len, PktPlayerJoined);
        WriteInt(ref len, playerId);
        WriteString(ref len, name);
        BroadcastBytes(txBuf, len, excludeId);
    }

    private void BroadcastPlayerLeft(int playerId)
    {
        int len = 0;
        WriteByte(ref len, PktPlayerLeft);
        WriteInt(ref len, playerId);
        BroadcastBytes(txBuf, len, playerId);
    }

    private int AllocatePlayerId()
    {
        for (int id = 2; id <= MaxPlayers; id++)
        {
            if (FindPeerById(id) == null) return id;
        }
        return -1;
    }

    private ClientPeer FindPeerById(int playerId)
    {
        for (int i = 0; i < peers.Count; i++)
        {
            if (peers[i].PlayerId == playerId) return peers[i];
        }
        return null;
    }

    private ClientPeer FindPeerByEndPoint(IPEndPoint ep)
    {
        for (int i = 0; i < peers.Count; i++)
        {
            if (peers[i].EndPoint.Equals(ep)) return peers[i];
        }
        return null;
    }

    private void BroadcastBytes(byte[] buf, int len, int excludeId)
    {
        for (int i = 0; i < peers.Count; i++)
        {
            if (peers[i].PlayerId == excludeId) continue;
            SafeSend(buf, len, peers[i].EndPoint);
        }
    }

    private void SendToHost(byte[] buf, int len)
    {
        if (hostEndPoint != null) SafeSend(buf, len, hostEndPoint);
    }

    private void SafeSend(byte[] buf, int len, IPEndPoint ep)
    {
        if (gameUdp == null || ep == null) return;
        try { gameUdp.Send(buf, len, ep); } catch { }
    }

    private bool TryReadState(byte[] buf, ref int offset, out PlayerNetState state)
    {
        state = default;
        if (offset + 41 > buf.Length) return false;
        state.PlayerId = ReadInt(buf, ref offset);
        state.Position = ReadVec3(buf, ref offset);
        state.Yaw = ReadFloat(buf, ref offset);
        state.Pitch = ReadFloat(buf, ref offset);
        state.MoveX = ReadFloat(buf, ref offset);
        state.MoveZ = ReadFloat(buf, ref offset);
        state.Speed = ReadFloat(buf, ref offset);
        state.VerticalVel = ReadFloat(buf, ref offset);
        state.Flags = ReadByte(buf, ref offset);
        return true;
    }

    private void WriteByte(ref int offset, byte v) => txBuf[offset++] = v;

    private void WriteInt(ref int offset, int v)
    {
        txBuf[offset++] = (byte)v;
        txBuf[offset++] = (byte)(v >> 8);
        txBuf[offset++] = (byte)(v >> 16);
        txBuf[offset++] = (byte)(v >> 24);
    }

    private void WriteFloat(ref int offset, float v)
    {
        byte[] b = BitConverter.GetBytes(v);
        Buffer.BlockCopy(b, 0, txBuf, offset, 4);
        offset += 4;
    }

    private void WriteVec3(ref int offset, Vector3 v)
    {
        WriteFloat(ref offset, v.x);
        WriteFloat(ref offset, v.y);
        WriteFloat(ref offset, v.z);
    }

    private void WriteString(ref int offset, string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            WriteByte(ref offset, 0);
            return;
        }
        int maxBytes = Mathf.Min(48, Encoding.UTF8.GetByteCount(s));
        int written = Encoding.UTF8.GetBytes(s, 0, Mathf.Min(s.Length, 32), txBuf, offset + 1);
        txBuf[offset] = (byte)Mathf.Min(written, maxBytes);
        offset += 1 + txBuf[offset];
    }

    private static byte ReadByte(byte[] buf, ref int offset)
    {
        return offset < buf.Length ? buf[offset++] : (byte)0;
    }

    private static int ReadInt(byte[] buf, ref int offset)
    {
        if (offset + 4 > buf.Length) return 0;
        int v = buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24);
        offset += 4;
        return v;
    }

    private static float ReadFloat(byte[] buf, ref int offset)
    {
        if (offset + 4 > buf.Length) return 0f;
        float v = BitConverter.ToSingle(buf, offset);
        offset += 4;
        return v;
    }

    private static Vector3 ReadVec3(byte[] buf, ref int offset)
    {
        return new Vector3(ReadFloat(buf, ref offset), ReadFloat(buf, ref offset), ReadFloat(buf, ref offset));
    }

    private static string ReadString(byte[] buf, ref int offset)
    {
        int len = ReadByte(buf, ref offset);
        if (len <= 0 || offset + len > buf.Length) return string.Empty;
        string s = Encoding.UTF8.GetString(buf, offset, len);
        offset += len;
        return s;
    }
}
