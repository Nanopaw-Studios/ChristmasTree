#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_ANDROID || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace ChristmasTree.Networking
{
    public class SteamFishNetTransport : Transport
    {
        private const int LoopbackConnectionId = 0;
        private const int MaxMessagesPerPoll = 64;
        private const int UnreliableMtu = 1200;
        private const int ReliableMtu = 65536;

        [SerializeField] private int maximumClients = 16;
        [SerializeField] private string clientAddress = string.Empty;

        private LocalConnectionState _serverState = LocalConnectionState.Stopped;
        private LocalConnectionState _clientState = LocalConnectionState.Stopped;
        private bool _isClientLoopback;

        private struct LoopbackPacket
        {
            public byte ChannelId;
            public byte[] Data;
        }

        private readonly Queue<LoopbackPacket> _loopbackC2S = new Queue<LoopbackPacket>();
        private readonly Queue<LoopbackPacket> _loopbackS2C = new Queue<LoopbackPacket>();

        private byte[] _receiveBuffer = new byte[ReliableMtu];
        private readonly IntPtr[] _messagePointers = new IntPtr[MaxMessagesPerPoll];

#if !DISABLESTEAMWORKS
        private HSteamListenSocket _listenSocket = HSteamListenSocket.Invalid;
        private HSteamNetPollGroup _pollGroup = HSteamNetPollGroup.Invalid;
        private HSteamNetConnection _clientConnection = HSteamNetConnection.Invalid;

        private readonly Dictionary<int, HSteamNetConnection> _connIdToSteam = new Dictionary<int, HSteamNetConnection>();
        private readonly Dictionary<uint, int> _steamHandleToConnId = new Dictionary<uint, int>();
        private readonly Dictionary<int, string> _connIdToSteamIdString = new Dictionary<int, string>();
        private int _nextConnectionId = 1;

        private Callback<SteamNetConnectionStatusChangedCallback_t> _statusChangedCallback;
        private bool _callbacksRegistered;
#endif

        public override event Action<ClientConnectionStateArgs> OnClientConnectionState;
        public override event Action<ServerConnectionStateArgs> OnServerConnectionState;
        public override event Action<RemoteConnectionStateArgs> OnRemoteConnectionState;
        public override event Action<ClientReceivedDataArgs> OnClientReceivedData;
        public override event Action<ServerReceivedDataArgs> OnServerReceivedData;

        public override void Initialize(NetworkManager networkManager, int transportIndex)
        {
            base.Initialize(networkManager, transportIndex);
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        public override string GetConnectionAddress(int connectionId)
        {
            if (connectionId == LoopbackConnectionId)
                return "loopback";
#if !DISABLESTEAMWORKS
            if (_connIdToSteamIdString.TryGetValue(connectionId, out string addr))
                return addr;
#endif
            return string.Empty;
        }

        public override LocalConnectionState GetConnectionState(bool server)
        {
            return server ? _serverState : _clientState;
        }

        public override RemoteConnectionState GetConnectionState(int connectionId)
        {
            if (connectionId == LoopbackConnectionId)
                return _isClientLoopback && _clientState == LocalConnectionState.Started
                    ? RemoteConnectionState.Started
                    : RemoteConnectionState.Stopped;

#if !DISABLESTEAMWORKS
            if (_connIdToSteam.ContainsKey(connectionId))
                return RemoteConnectionState.Started;
#endif
            return RemoteConnectionState.Stopped;
        }

        public override int GetMaximumClients() => maximumClients;

        public override void SetMaximumClients(int value)
        {
            maximumClients = Mathf.Max(1, value);
        }

        public override void SetClientAddress(string address)
        {
            clientAddress = address ?? string.Empty;
        }

        public override string GetClientAddress() => clientAddress;

        public override int GetMTU(byte channel)
        {
            return channel == (byte)Channel.Unreliable ? UnreliableMtu : ReliableMtu;
        }

        public override bool IsLocalTransport(int connectionid)
        {
            return connectionid == LoopbackConnectionId;
        }

        public override void HandleClientConnectionState(ClientConnectionStateArgs connectionStateArgs)
        {
            OnClientConnectionState?.Invoke(connectionStateArgs);
        }

        public override void HandleServerConnectionState(ServerConnectionStateArgs connectionStateArgs)
        {
            OnServerConnectionState?.Invoke(connectionStateArgs);
        }

        public override void HandleRemoteConnectionState(RemoteConnectionStateArgs connectionStateArgs)
        {
            OnRemoteConnectionState?.Invoke(connectionStateArgs);
        }

        public override void HandleClientReceivedDataArgs(ClientReceivedDataArgs receivedDataArgs)
        {
            OnClientReceivedData?.Invoke(receivedDataArgs);
        }

        public override void HandleServerReceivedDataArgs(ServerReceivedDataArgs receivedDataArgs)
        {
            OnServerReceivedData?.Invoke(receivedDataArgs);
        }

        public override bool StartConnection(bool server)
        {
            return server ? StartServer() : StartClient();
        }

        public override bool StopConnection(bool server)
        {
            return server ? StopServer() : StopClient();
        }

        public override bool StopConnection(int connectionId, bool immediately)
        {
            if (connectionId == LoopbackConnectionId)
                return StopClient();

#if !DISABLESTEAMWORKS
            if (_connIdToSteam.TryGetValue(connectionId, out HSteamNetConnection hConn))
            {
                CloseSteamConnection(hConn, connectionId, immediately);
                return true;
            }
#endif
            return false;
        }

        public override void Shutdown()
        {
            StopClient();
            StopServer();
        }

        private bool StartServer()
        {
            if (_serverState != LocalConnectionState.Stopped)
                return false;

            SetServerState(LocalConnectionState.Starting);

#if !DISABLESTEAMWORKS
            if (!SteamLobbyManager.IsSteamInitialized)
            {
                NetworkManager?.LogError("SteamFishNetTransport: Cannot start Steam server because SteamAPI is not initialized.");
                SetServerState(LocalConnectionState.Stopped);
                return false;
            }

            EnsureCallbacksRegistered();

            _listenSocket = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            if (_listenSocket == HSteamListenSocket.Invalid)
            {
                NetworkManager?.LogError("SteamFishNetTransport: Failed to create Steam P2P listen socket.");
                SetServerState(LocalConnectionState.Stopped);
                return false;
            }

            _pollGroup = SteamNetworkingSockets.CreatePollGroup();
            if (_pollGroup == HSteamNetPollGroup.Invalid)
            {
                SteamNetworkingSockets.CloseListenSocket(_listenSocket);
                _listenSocket = HSteamListenSocket.Invalid;
                NetworkManager?.LogError("SteamFishNetTransport: Failed to create Steam poll group.");
                SetServerState(LocalConnectionState.Stopped);
                return false;
            }

            SetServerState(LocalConnectionState.Started);
            return true;
#else
            SetServerState(LocalConnectionState.Stopped);
            return false;
#endif
        }

        private bool StopServer()
        {
            if (_serverState == LocalConnectionState.Stopped)
                return false;

            SetServerState(LocalConnectionState.Stopping);

            if (_isClientLoopback)
                StopClient();

            _loopbackC2S.Clear();
            _loopbackS2C.Clear();

#if !DISABLESTEAMWORKS
            if (SteamLobbyManager.IsSteamInitialized)
            {
                var ids = new List<int>(_connIdToSteam.Keys);
                for (int i = 0; i < ids.Count; i++)
                {
                    if (_connIdToSteam.TryGetValue(ids[i], out HSteamNetConnection conn))
                        CloseSteamConnection(conn, ids[i], true);
                }

                if (_pollGroup != HSteamNetPollGroup.Invalid)
                {
                    SteamNetworkingSockets.DestroyPollGroup(_pollGroup);
                    _pollGroup = HSteamNetPollGroup.Invalid;
                }

                if (_listenSocket != HSteamListenSocket.Invalid)
                {
                    SteamNetworkingSockets.CloseListenSocket(_listenSocket);
                    _listenSocket = HSteamListenSocket.Invalid;
                }
            }
            _connIdToSteam.Clear();
            _steamHandleToConnId.Clear();
            _connIdToSteamIdString.Clear();
#endif

            SetServerState(LocalConnectionState.Stopped);
            return true;
        }

        private bool StartClient()
        {
            if (_clientState != LocalConnectionState.Stopped)
                return false;

            SetClientState(LocalConnectionState.Starting);

            if (ShouldUseLoopback())
            {
                _isClientLoopback = true;
                _loopbackC2S.Clear();
                _loopbackS2C.Clear();
                SetClientState(LocalConnectionState.Started);
                HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Started, LoopbackConnectionId, Index));
                return true;
            }

#if !DISABLESTEAMWORKS
            if (!SteamLobbyManager.IsSteamInitialized)
            {
                NetworkManager?.LogError("SteamFishNetTransport: Cannot connect because SteamAPI is not initialized.");
                SetClientState(LocalConnectionState.Stopped);
                return false;
            }

            if (!ulong.TryParse(clientAddress?.Trim(), out ulong hostSteamId) || hostSteamId == 0)
            {
                NetworkManager?.LogError($"SteamFishNetTransport: Invalid SteamID64 client address '{clientAddress}'.");
                SetClientState(LocalConnectionState.Stopped);
                return false;
            }

            EnsureCallbacksRegistered();

            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(hostSteamId);

            _isClientLoopback = false;
            _clientConnection = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
            if (_clientConnection == HSteamNetConnection.Invalid)
            {
                NetworkManager?.LogError($"SteamFishNetTransport: ConnectP2P failed for SteamID {hostSteamId}.");
                SetClientState(LocalConnectionState.Stopped);
                return false;
            }

            return true;
#else
            SetClientState(LocalConnectionState.Stopped);
            return false;
#endif
        }

        private bool StopClient()
        {
            if (_clientState == LocalConnectionState.Stopped)
                return false;

            SetClientState(LocalConnectionState.Stopping);

            if (_isClientLoopback)
            {
                _isClientLoopback = false;
                _loopbackC2S.Clear();
                _loopbackS2C.Clear();
                if (_serverState == LocalConnectionState.Started)
                    HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Stopped, LoopbackConnectionId, Index));
                SetClientState(LocalConnectionState.Stopped);
                return true;
            }

#if !DISABLESTEAMWORKS
            if (_clientConnection != HSteamNetConnection.Invalid)
            {
                if (SteamLobbyManager.IsSteamInitialized)
                    SteamNetworkingSockets.CloseConnection(_clientConnection, 0, "Client disconnected", false);
                _clientConnection = HSteamNetConnection.Invalid;
            }
#endif

            SetClientState(LocalConnectionState.Stopped);
            return true;
        }

        private bool ShouldUseLoopback()
        {
            if (_serverState != LocalConnectionState.Started)
                return false;

            string trimmed = clientAddress?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(trimmed) || trimmed == "localhost" || trimmed == "127.0.0.1")
                return true;

#if !DISABLESTEAMWORKS
            if (SteamLobbyManager.IsSteamInitialized && trimmed == SteamUser.GetSteamID().m_SteamID.ToString())
                return true;
#endif
            return false;
        }

        public override void SendToServer(byte channelId, ArraySegment<byte> segment)
        {
            if (_clientState != LocalConnectionState.Started || segment.Count == 0)
                return;

            if (_isClientLoopback)
            {
                byte[] copy = new byte[segment.Count];
                Buffer.BlockCopy(segment.Array, segment.Offset, copy, 0, segment.Count);
                _loopbackC2S.Enqueue(new LoopbackPacket { ChannelId = channelId, Data = copy });
                return;
            }

#if !DISABLESTEAMWORKS
            if (_clientConnection != HSteamNetConnection.Invalid)
                SendOverSteam(_clientConnection, channelId, segment);
#endif
        }

        public override void SendToClient(byte channelId, ArraySegment<byte> segment, int connectionId)
        {
            if (_serverState != LocalConnectionState.Started || segment.Count == 0)
                return;

            if (connectionId == LoopbackConnectionId)
            {
                if (_isClientLoopback)
                {
                    byte[] copy = new byte[segment.Count];
                    Buffer.BlockCopy(segment.Array, segment.Offset, copy, 0, segment.Count);
                    _loopbackS2C.Enqueue(new LoopbackPacket { ChannelId = channelId, Data = copy });
                }
                return;
            }

#if !DISABLESTEAMWORKS
            if (_connIdToSteam.TryGetValue(connectionId, out HSteamNetConnection hConn))
                SendOverSteam(hConn, channelId, segment);
#endif
        }

        public override void IterateIncoming(bool asServer)
        {
            if (asServer)
            {
                if (_serverState != LocalConnectionState.Started)
                    return;

                while (_loopbackC2S.Count > 0)
                {
                    LoopbackPacket pkt = _loopbackC2S.Dequeue();
                    HandleServerReceivedDataArgs(new ServerReceivedDataArgs(
                        new ArraySegment<byte>(pkt.Data, 0, pkt.Data.Length),
                        (Channel)pkt.ChannelId,
                        LoopbackConnectionId,
                        Index));
                }

#if !DISABLESTEAMWORKS
                if (_pollGroup != HSteamNetPollGroup.Invalid && SteamLobbyManager.IsSteamInitialized)
                {
                    int msgCount = SteamNetworkingSockets.ReceiveMessagesOnPollGroup(_pollGroup, _messagePointers, MaxMessagesPerPoll);
                    for (int i = 0; i < msgCount; i++)
                    {
                        IntPtr ptr = _messagePointers[i];
                        SteamNetworkingMessage_t msg = SteamNetworkingMessage_t.FromIntPtr(ptr);
                        try
                        {
                            if (_steamHandleToConnId.TryGetValue(msg.m_conn.m_HSteamNetConnection, out int connId))
                            {
                                ArraySegment<byte> seg = CopyToReceiveBuffer(msg.m_pData, msg.m_cbSize);
                                Channel ch = (msg.m_nFlags & Constants.k_nSteamNetworkingSend_Reliable) != 0
                                    ? Channel.Reliable
                                    : Channel.Unreliable;
                                HandleServerReceivedDataArgs(new ServerReceivedDataArgs(seg, ch, connId, Index));
                            }
                        }
                        finally
                        {
                            SteamNetworkingMessage_t.Release(ptr);
                        }
                    }
                }
#endif
            }
            else
            {
                if (_clientState != LocalConnectionState.Started)
                    return;

                while (_loopbackS2C.Count > 0)
                {
                    LoopbackPacket pkt = _loopbackS2C.Dequeue();
                    HandleClientReceivedDataArgs(new ClientReceivedDataArgs(
                        new ArraySegment<byte>(pkt.Data, 0, pkt.Data.Length),
                        (Channel)pkt.ChannelId,
                        Index));
                }

#if !DISABLESTEAMWORKS
                if (!_isClientLoopback && _clientConnection != HSteamNetConnection.Invalid && SteamLobbyManager.IsSteamInitialized)
                {
                    int msgCount = SteamNetworkingSockets.ReceiveMessagesOnConnection(_clientConnection, _messagePointers, MaxMessagesPerPoll);
                    for (int i = 0; i < msgCount; i++)
                    {
                        IntPtr ptr = _messagePointers[i];
                        SteamNetworkingMessage_t msg = SteamNetworkingMessage_t.FromIntPtr(ptr);
                        try
                        {
                            ArraySegment<byte> seg = CopyToReceiveBuffer(msg.m_pData, msg.m_cbSize);
                            Channel ch = (msg.m_nFlags & Constants.k_nSteamNetworkingSend_Reliable) != 0
                                ? Channel.Reliable
                                : Channel.Unreliable;
                            HandleClientReceivedDataArgs(new ClientReceivedDataArgs(seg, ch, Index));
                        }
                        finally
                        {
                            SteamNetworkingMessage_t.Release(ptr);
                        }
                    }
                }
#endif
            }
        }

        public override void IterateOutgoing(bool asServer)
        {
#if !DISABLESTEAMWORKS
            if (!SteamLobbyManager.IsSteamInitialized)
                return;

            if (asServer)
            {
                if (_serverState != LocalConnectionState.Started)
                    return;

                foreach (var kvp in _connIdToSteam)
                    SteamNetworkingSockets.FlushMessagesOnConnection(kvp.Value);
            }
            else
            {
                if (_clientState != LocalConnectionState.Started || _isClientLoopback)
                    return;

                if (_clientConnection != HSteamNetConnection.Invalid)
                    SteamNetworkingSockets.FlushMessagesOnConnection(_clientConnection);
            }
#endif
        }

        private ArraySegment<byte> CopyToReceiveBuffer(IntPtr source, int length)
        {
            if (length > _receiveBuffer.Length)
                _receiveBuffer = new byte[Mathf.NextPowerOfTwo(length)];

            Marshal.Copy(source, _receiveBuffer, 0, length);
            return new ArraySegment<byte>(_receiveBuffer, 0, length);
        }

        private void SetServerState(LocalConnectionState state)
        {
            if (_serverState == state)
                return;
            _serverState = state;
            HandleServerConnectionState(new ServerConnectionStateArgs(state, Index));
        }

        private void SetClientState(LocalConnectionState state)
        {
            if (_clientState == state)
                return;
            _clientState = state;
            HandleClientConnectionState(new ClientConnectionStateArgs(state, Index));
        }

#if !DISABLESTEAMWORKS
        private void EnsureCallbacksRegistered()
        {
            if (_callbacksRegistered)
                return;
            _statusChangedCallback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnSteamConnectionStatusChanged);
            _callbacksRegistered = true;
        }

        private void SendOverSteam(HSteamNetConnection hConn, byte channelId, ArraySegment<byte> segment)
        {
            int sendFlags = channelId == (byte)Channel.Unreliable
                ? Constants.k_nSteamNetworkingSend_UnreliableNoDelay
                : Constants.k_nSteamNetworkingSend_Reliable;

            GCHandle handle = GCHandle.Alloc(segment.Array, GCHandleType.Pinned);
            try
            {
                IntPtr ptr = IntPtr.Add(handle.AddrOfPinnedObject(), segment.Offset);
                SteamNetworkingSockets.SendMessageToConnection(hConn, ptr, (uint)segment.Count, sendFlags, out _);
            }
            finally
            {
                handle.Free();
            }
        }

        private void CloseSteamConnection(HSteamNetConnection hConn, int connId, bool immediately)
        {
            _connIdToSteam.Remove(connId);
            _steamHandleToConnId.Remove(hConn.m_HSteamNetConnection);
            _connIdToSteamIdString.Remove(connId);

            if (SteamLobbyManager.IsSteamInitialized)
                SteamNetworkingSockets.CloseConnection(hConn, 0, "Closed", !immediately);

            HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Stopped, connId, Index));
        }

        private void OnSteamConnectionStatusChanged(SteamNetConnectionStatusChangedCallback_t callback)
        {
            HSteamNetConnection conn = callback.m_hConn;
            SteamNetConnectionInfo_t info = callback.m_info;

            if (info.m_hListenSocket != HSteamListenSocket.Invalid && info.m_hListenSocket == _listenSocket)
            {
                HandleServerConnectionStatus(conn, info);
            }
            else if (_clientConnection != HSteamNetConnection.Invalid && conn == _clientConnection)
            {
                HandleClientConnectionStatus(conn, info);
            }
        }

        private void HandleServerConnectionStatus(HSteamNetConnection conn, SteamNetConnectionInfo_t info)
        {
            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting:
                    if (_connIdToSteam.Count >= maximumClients)
                    {
                        SteamNetworkingSockets.CloseConnection(conn, 0, "Server full", false);
                        return;
                    }

                    EResult res = SteamNetworkingSockets.AcceptConnection(conn);
                    if (res != EResult.k_EResultOK)
                    {
                        SteamNetworkingSockets.CloseConnection(conn, 0, "Accept failed", false);
                        return;
                    }

                    SteamNetworkingSockets.SetConnectionPollGroup(conn, _pollGroup);
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    if (!_steamHandleToConnId.ContainsKey(conn.m_HSteamNetConnection))
                    {
                        int newId = _nextConnectionId++;
                        _connIdToSteam[newId] = conn;
                        _steamHandleToConnId[conn.m_HSteamNetConnection] = newId;
                        _connIdToSteamIdString[newId] = info.m_identityRemote.GetSteamID64().ToString();
                        HandleRemoteConnectionState(new RemoteConnectionStateArgs(RemoteConnectionState.Started, newId, Index));
                    }
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    if (_steamHandleToConnId.TryGetValue(conn.m_HSteamNetConnection, out int existingId))
                        CloseSteamConnection(conn, existingId, true);
                    else
                        SteamNetworkingSockets.CloseConnection(conn, 0, "Cleanup", false);
                    break;
            }
        }

        private void HandleClientConnectionStatus(HSteamNetConnection conn, SteamNetConnectionInfo_t info)
        {
            switch (info.m_eState)
            {
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected:
                    SetClientState(LocalConnectionState.Started);
                    break;

                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer:
                case ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally:
                    SteamNetworkingSockets.CloseConnection(conn, 0, "Disconnected", false);
                    _clientConnection = HSteamNetConnection.Invalid;
                    SetClientState(LocalConnectionState.Stopped);
                    break;
            }
        }
#endif
    }
}
