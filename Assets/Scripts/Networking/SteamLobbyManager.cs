#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || UNITY_ANDROID || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace ChristmasTree.Networking
{
    public class SteamLobbyManager : MonoBehaviour
    {
        private const string HostAddressKey = "HostAddress";

        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private Multipass multipass;
        [SerializeField] private SteamFishNetTransport steamTransport;
        [SerializeField] private Tugboat tugboatTransport;
        [SerializeField] private int maxPlayers = 8;

        public static SteamLobbyManager Instance { get; private set; }
        public static bool IsSteamInitialized { get; private set; }

        public string LocalSteamName { get; private set; } = "Elf";
        public ulong CurrentLobbyId { get; private set; }
        public bool IsInLobby => CurrentLobbyId != 0;
        public string LastStatus { get; private set; } = "Idle";

        public event Action<string> OnStatusChanged;

#if !DISABLESTEAMWORKS
        private Callback<LobbyCreated_t> _lobbyCreatedCallback;
        private Callback<GameLobbyJoinRequested_t> _lobbyJoinRequestedCallback;
        private Callback<LobbyEnter_t> _lobbyEnteredCallback;
        private bool _isHostingSteamLobby;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (networkManager == null)
                networkManager = GetComponent<NetworkManager>();
            if (multipass == null)
                multipass = GetComponent<Multipass>();
            if (steamTransport == null)
                steamTransport = GetComponent<SteamFishNetTransport>();
            if (tugboatTransport == null)
                tugboatTransport = GetComponent<Tugboat>();

            InitializeSteam();
        }

        private void Update()
        {
#if !DISABLESTEAMWORKS
            if (IsSteamInitialized)
                SteamAPI.RunCallbacks();
#endif
        }

        private void OnApplicationQuit()
        {
            LeaveSteamLobbyIfAny();
#if !DISABLESTEAMWORKS
            if (IsSteamInitialized)
            {
                SteamAPI.Shutdown();
                IsSteamInitialized = false;
            }
#endif
        }

        private void InitializeSteam()
        {
#if !DISABLESTEAMWORKS
            if (IsSteamInitialized)
            {
                LocalSteamName = SteamFriends.GetPersonaName();
                SetStatus($"Steam ready: {LocalSteamName} (AppID 480)");
                return;
            }

            try
            {
                if (SteamAPI.Init())
                {
                    IsSteamInitialized = true;
                    SteamNetworkingUtils.InitRelayNetworkAccess();
                    LocalSteamName = SteamFriends.GetPersonaName();

                    _lobbyCreatedCallback = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
                    _lobbyJoinRequestedCallback = Callback<GameLobbyJoinRequested_t>.Create(OnGameLobbyJoinRequested);
                    _lobbyEnteredCallback = Callback<LobbyEnter_t>.Create(OnLobbyEntered);

                    SetStatus($"Steam ready: {LocalSteamName} (AppID 480)");
                }
                else
                {
                    IsSteamInitialized = false;
                    LocalSteamName = $"Elf_{UnityEngine.Random.Range(100, 999)}";
                    SetStatus("Steam not running — Local mode available");
                }
            }
            catch (Exception ex)
            {
                IsSteamInitialized = false;
                LocalSteamName = $"Elf_{UnityEngine.Random.Range(100, 999)}";
                SetStatus($"Steam init skipped ({ex.GetType().Name}) — Local mode available");
            }
#else
            IsSteamInitialized = false;
            LocalSteamName = $"Elf_{UnityEngine.Random.Range(100, 999)}";
            SetStatus("Steamworks disabled on this platform — Local mode available");
#endif
        }

        public void HostSteamLobby()
        {
#if !DISABLESTEAMWORKS
            if (!IsSteamInitialized)
            {
                SetStatus("Cannot host Steam lobby: Steam is not running.");
                return;
            }

            Disconnect();
            _isHostingSteamLobby = true;
            SetStatus("Creating Steam lobby (AppID 480)...");
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, maxPlayers);
#else
            SetStatus("Steamworks not available on this platform.");
#endif
        }

        public void JoinSteamByCode(string code)
        {
#if !DISABLESTEAMWORKS
            if (!IsSteamInitialized)
            {
                SetStatus("Cannot join via Steam: Steam is not running.");
                return;
            }

            string trimmed = code?.Trim() ?? string.Empty;
            if (!ulong.TryParse(trimmed, out ulong id) || id == 0)
            {
                SetStatus("Enter a valid Steam Lobby ID or Host SteamID64.");
                return;
            }

            Disconnect();
            _isHostingSteamLobby = false;

            CSteamID steamId = new CSteamID(id);
            if (steamId.IsLobby())
            {
                SetStatus($"Joining Steam lobby {id}...");
                SteamMatchmaking.JoinLobby(steamId);
            }
            else
            {
                ConnectViaSteamHostId(trimmed);
            }
#else
            SetStatus("Steamworks not available on this platform.");
#endif
        }

        public void InviteFriends()
        {
#if !DISABLESTEAMWORKS
            if (!IsSteamInitialized || CurrentLobbyId == 0)
            {
                SetStatus("Host a Steam lobby first to invite friends.");
                return;
            }

            SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(CurrentLobbyId));
#endif
        }

        public void HostLocal()
        {
            if (multipass == null || tugboatTransport == null)
            {
                SetStatus("NetworkManager is missing Multipass/Tugboat.");
                return;
            }

            Disconnect();

            int tugIndex = tugboatTransport.Index;
            multipass.SetClientTransport(tugboatTransport);
            multipass.StartConnection(true, tugIndex);
            tugboatTransport.SetClientAddress("localhost");
            multipass.StartConnection(false, tugIndex);
            SetStatus("Hosting local game (localhost:7770)");
        }

        public void JoinLocal(string address = "127.0.0.1")
        {
            if (multipass == null || tugboatTransport == null)
            {
                SetStatus("NetworkManager is missing Multipass/Tugboat.");
                return;
            }

            Disconnect();

            string target = string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();
            int tugIndex = tugboatTransport.Index;
            multipass.SetClientTransport(tugboatTransport);
            tugboatTransport.SetClientAddress(target);
            multipass.StartConnection(false, tugIndex);
            SetStatus($"Connecting locally to {target}...");
        }

        public void Disconnect()
        {
            if (networkManager != null)
            {
                if (networkManager.IsClientStarted)
                    networkManager.ClientManager.StopConnection();
                if (networkManager.IsServerStarted)
                    networkManager.ServerManager.StopConnection(true);
            }

            LeaveSteamLobbyIfAny();
            SetStatus("Disconnected");
        }

        private void LeaveSteamLobbyIfAny()
        {
#if !DISABLESTEAMWORKS
            if (IsSteamInitialized && CurrentLobbyId != 0)
                SteamMatchmaking.LeaveLobby(new CSteamID(CurrentLobbyId));
            _isHostingSteamLobby = false;
#endif
            CurrentLobbyId = 0;
        }

#if !DISABLESTEAMWORKS
        private void OnLobbyCreated(LobbyCreated_t callback)
        {
            if (callback.m_eResult != EResult.k_EResultOK)
            {
                _isHostingSteamLobby = false;
                SetStatus($"Failed to create Steam lobby: {callback.m_eResult}");
                return;
            }

            CurrentLobbyId = callback.m_ulSteamIDLobby;
            CSteamID lobbyId = new CSteamID(CurrentLobbyId);
            string hostSteamId = SteamUser.GetSteamID().m_SteamID.ToString();
            SteamMatchmaking.SetLobbyData(lobbyId, HostAddressKey, hostSteamId);

            if (multipass != null && steamTransport != null)
            {
                int steamIndex = steamTransport.Index;
                multipass.SetClientTransport(steamTransport);
                multipass.StartConnection(true, steamIndex);
                steamTransport.SetClientAddress(hostSteamId);
                multipass.StartConnection(false, steamIndex);
            }

            SetStatus($"Hosting Steam Lobby {CurrentLobbyId}");
        }

        private void OnGameLobbyJoinRequested(GameLobbyJoinRequested_t callback)
        {
            Disconnect();
            _isHostingSteamLobby = false;
            SetStatus($"Accepting Steam invite to lobby {callback.m_steamIDLobby.m_SteamID}...");
            SteamMatchmaking.JoinLobby(callback.m_steamIDLobby);
        }

        private void OnLobbyEntered(LobbyEnter_t callback)
        {
            CurrentLobbyId = callback.m_ulSteamIDLobby;
            if (_isHostingSteamLobby)
                return;

            string hostAddress = SteamMatchmaking.GetLobbyData(new CSteamID(CurrentLobbyId), HostAddressKey);
            if (string.IsNullOrEmpty(hostAddress))
            {
                SetStatus("Steam lobby has no HostAddress.");
                return;
            }

            ConnectViaSteamHostId(hostAddress);
        }

        private void ConnectViaSteamHostId(string hostSteamId)
        {
            if (multipass == null || steamTransport == null)
                return;

            int steamIndex = steamTransport.Index;
            multipass.SetClientTransport(steamTransport);
            steamTransport.SetClientAddress(hostSteamId);
            multipass.StartConnection(false, steamIndex);
            SetStatus($"Connecting via Steam P2P to {hostSteamId}...");
        }
#endif

        private void SetStatus(string status)
        {
            LastStatus = status;
            OnStatusChanged?.Invoke(status);
        }
    }
}
