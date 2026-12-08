using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChristmasTree.Networking
{
    [RequireComponent(typeof(LaymsDiscordRPC))]
    public class DiscordPresenceController : MonoBehaviour
    {
        private const string JoinSecretPrefix = "ct1:";
        private const float PresenceDebounceSeconds = 0.5f;
        private const float JoinRequestTimeoutSeconds = 30f;

        [SerializeField] private LaymsDiscordRPC discordRpc;
        [SerializeField] private bool showJoinRequestOverlay = true;

        public static DiscordPresenceController Instance { get; private set; }

        private struct PendingJoinRequest
        {
            public DiscordJoinRequest Request;
            public float ExpiresAtUnscaled;
        }

        private readonly List<PendingJoinRequest> _pendingJoinRequests = new List<PendingJoinRequest>();

        private TreeProgressTracker _progressTracker;
        private TreeStateTracker _treeState;
        private SteamLobbyManager _lobbyManager;
        private PrototypeHUD _hud;

        private long _sessionStartUnix;
        private bool _wasInSession;
        private bool _dirty = true;
        private float _lastSendTime = -10f;

        private string _lastDetails;
        private string _lastState;
        private string _lastPartyId;
        private int _lastPartySize = -1;
        private int _lastPartyMax = -1;
        private string _lastJoinSecret;

        private Canvas _overlayCanvas;
        private GameObject _requestPanel;
        private Text _requestTitleText;
        private Text _requestHintText;
        private Button _acceptButton;
        private Button _declineButton;

        public int PendingJoinRequestCount => _pendingJoinRequests.Count;
        public string LastRejectedJoinSecret { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (discordRpc == null)
                discordRpc = GetComponent<LaymsDiscordRPC>();

            _sessionStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SubscribeDiscord();
            BindSceneReferences();
            _dirty = true;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeDiscord();
            UnbindSceneReferences();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            UpdateJoinRequestQueue();

            if (_progressTracker == null || _treeState == null || _lobbyManager == null)
                BindSceneReferences();

            if (_dirty && Time.unscaledTime - _lastSendTime >= PresenceDebounceSeconds)
                PushPresenceIfChanged(force: false);
        }

        public void ForcePresenceRefresh()
        {
            _dirty = true;
            PushPresenceIfChanged(force: true);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindSceneReferences();
            _dirty = true;
        }

        private void SubscribeDiscord()
        {
            if (discordRpc == null)
                return;

            discordRpc.OnConnected -= HandleDiscordConnected;
            discordRpc.OnConnected += HandleDiscordConnected;
            discordRpc.OnActivityJoin -= HandleActivityJoin;
            discordRpc.OnActivityJoin += HandleActivityJoin;
            discordRpc.OnActivityJoinRequest -= HandleActivityJoinRequest;
            discordRpc.OnActivityJoinRequest += HandleActivityJoinRequest;
        }

        private void UnsubscribeDiscord()
        {
            if (discordRpc == null)
                return;

            discordRpc.OnConnected -= HandleDiscordConnected;
            discordRpc.OnActivityJoin -= HandleActivityJoin;
            discordRpc.OnActivityJoinRequest -= HandleActivityJoinRequest;
        }

        private void BindSceneReferences()
        {
            if (_progressTracker == null)
            {
                _progressTracker = FindAnyObjectByType<TreeProgressTracker>();
                if (_progressTracker != null)
                    _progressTracker.OnProgressChanged += HandleTreeProgressChanged;
            }

            if (_treeState == null)
            {
                _treeState = FindAnyObjectByType<TreeStateTracker>();
                if (_treeState != null)
                    _treeState.OnStateChanged += HandleTreeStateChanged;
            }

            if (_lobbyManager == null)
            {
                _lobbyManager = SteamLobbyManager.Instance != null
                    ? SteamLobbyManager.Instance
                    : FindAnyObjectByType<SteamLobbyManager>();
                if (_lobbyManager != null)
                    _lobbyManager.OnSessionChanged += HandleSessionChanged;
            }

            if (_hud == null)
                _hud = FindAnyObjectByType<PrototypeHUD>();
        }

        private void UnbindSceneReferences()
        {
            if (_progressTracker != null)
            {
                _progressTracker.OnProgressChanged -= HandleTreeProgressChanged;
                _progressTracker = null;
            }
            if (_treeState != null)
            {
                _treeState.OnStateChanged -= HandleTreeStateChanged;
                _treeState = null;
            }
            if (_lobbyManager != null)
            {
                _lobbyManager.OnSessionChanged -= HandleSessionChanged;
                _lobbyManager = null;
            }
        }

        private void HandleDiscordConnected()
        {
            _lastDetails = null;
            _dirty = true;
            PushPresenceIfChanged(force: true);
        }

        private void HandleTreeProgressChanged(TreeProgressData _)
        {
            _dirty = true;
        }

        private void HandleTreeStateChanged()
        {
            _dirty = true;
        }

        private void HandleSessionChanged()
        {
            bool inSession = IsInActiveSession();
            if (inSession && !_wasInSession)
                _sessionStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            else if (!inSession && _wasInSession)
            {
                _sessionStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                ClearPendingJoinRequests();
            }

            _wasInSession = inSession;
            _dirty = true;
            PushPresenceIfChanged(force: true);
        }

        private bool IsInActiveSession()
        {
            return _lobbyManager != null && (_lobbyManager.IsConnectedToSession || _lobbyManager.IsInLobby);
        }

        private void PushPresenceIfChanged(bool force)
        {
            _dirty = false;
            if (discordRpc == null)
                return;

            bool inSession = IsInActiveSession();
            if (inSession && !_wasInSession)
            {
                _wasInSession = true;
                _sessionStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }
            else if (!inSession && _wasInSession)
            {
                _wasInSession = false;
                _sessionStartUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            }

            string details;
            string state;

            if (!inSession)
            {
                details = "In Main Menu";
                state = "Waiting in Lobby";
            }
            else
            {
                TreeProgressData progress = _progressTracker != null ? _progressTracker.CurrentProgress : default;
                details = $"Tree Completion: {progress.CompletionPercent}%";

                if (_treeState != null && (_treeState.HasFinaleCompleted || _treeState.IsFinaleActive))
                    state = "Celebrating Christmas!";
                else if (progress.IsStarPlaced)
                    state = "Ready to light the tree";
                else if (!progress.IsTrunkUpright)
                    state = "Preparing the tree";
                else if (progress.TotalBranchSockets > 0 && progress.AttachedBranches >= progress.TotalBranchSockets)
                    state = "Working on the Christmas star";
                else
                    state = "Decorating the tree";
            }

            string partyId = "";
            int partySize = 0;
            int partyMax = 0;
            string joinSecret = "";

            if (_lobbyManager != null && _lobbyManager.IsInLobby)
            {
                partyMax = Mathf.Max(1, _lobbyManager.MaxPlayers);
                partySize = Mathf.Clamp(_lobbyManager.CurrentPlayerCount, 1, partyMax);
                partyId = $"steam_{_lobbyManager.CurrentLobbyId}";

                if (partySize < partyMax && !string.IsNullOrEmpty(_lobbyManager.CurrentDiscordJoinToken))
                    joinSecret = $"{JoinSecretPrefix}{_lobbyManager.CurrentLobbyId}:{_lobbyManager.CurrentDiscordJoinToken}";
            }

            bool changed = force
                || !string.Equals(details, _lastDetails, StringComparison.Ordinal)
                || !string.Equals(state, _lastState, StringComparison.Ordinal)
                || !string.Equals(partyId, _lastPartyId, StringComparison.Ordinal)
                || partySize != _lastPartySize
                || partyMax != _lastPartyMax
                || !string.Equals(joinSecret, _lastJoinSecret, StringComparison.Ordinal);

            if (!changed)
                return;

            _lastDetails = details;
            _lastState = state;
            _lastPartyId = partyId;
            _lastPartySize = partySize;
            _lastPartyMax = partyMax;
            _lastJoinSecret = joinSecret;
            _lastSendTime = Time.unscaledTime;

            discordRpc.SetPresence(
                state: state,
                details: details,
                partySize: partySize,
                partyMax: partyMax,
                partyId: partyId,
                joinSecret: joinSecret,
                startTimestamp: _sessionStartUnix,
                instance: partyMax > 0
            );
        }

        private void HandleActivityJoinRequest(DiscordJoinRequest req)
        {
            if (string.IsNullOrEmpty(req.UserId) || discordRpc == null)
                return;

            bool canAccept = _lobbyManager != null
                && _lobbyManager.IsInLobby
                && _lobbyManager.CurrentPlayerCount < _lobbyManager.MaxPlayers
                && !string.IsNullOrEmpty(_lobbyManager.CurrentDiscordJoinToken);

            if (!canAccept)
            {
                discordRpc.CloseActivityRequest(req.UserId);
                return;
            }

            for (int i = 0; i < _pendingJoinRequests.Count; i++)
            {
                if (string.Equals(_pendingJoinRequests[i].Request.UserId, req.UserId, StringComparison.Ordinal))
                {
                    _pendingJoinRequests[i] = new PendingJoinRequest
                    {
                        Request = req,
                        ExpiresAtUnscaled = Time.unscaledTime + JoinRequestTimeoutSeconds
                    };
                    RefreshJoinRequestUI();
                    return;
                }
            }

            _pendingJoinRequests.Add(new PendingJoinRequest
            {
                Request = req,
                ExpiresAtUnscaled = Time.unscaledTime + JoinRequestTimeoutSeconds
            });

            ShowToast($"{req.DisplayName} wants to join (F7 Accept / F8 Decline)", 4f);
            RefreshJoinRequestUI();
        }

        private void HandleActivityJoin(string secret)
        {
            if (!TryParseJoinSecret(secret, out ulong lobbyId, out string token))
            {
                LastRejectedJoinSecret = secret;
                ShowToast("Invalid or expired Discord invite.", 3.5f);
                return;
            }

            if (_lobbyManager == null)
                BindSceneReferences();

            if (_lobbyManager == null)
            {
                LastRejectedJoinSecret = secret;
                ShowToast("Multiplayer manager unavailable.", 3.5f);
                return;
            }

            if (!_lobbyManager.JoinSteamByDiscordSecret(lobbyId, token))
            {
                LastRejectedJoinSecret = secret;
                ShowToast(_lobbyManager.LastStatus, 3.5f);
            }
        }

        public static bool TryParseJoinSecret(string secret, out ulong lobbyId, out string token)
        {
            lobbyId = 0;
            token = null;

            if (string.IsNullOrWhiteSpace(secret))
                return false;

            string trimmed = secret.Trim();
            if (!trimmed.StartsWith(JoinSecretPrefix, StringComparison.Ordinal))
                return false;

            string rest = trimmed.Substring(JoinSecretPrefix.Length);
            int sep = rest.IndexOf(':');
            if (sep <= 0 || sep >= rest.Length - 1)
                return false;

            string idPart = rest.Substring(0, sep);
            string tokenPart = rest.Substring(sep + 1);

            if (!ulong.TryParse(idPart, out lobbyId) || lobbyId == 0)
                return false;

            if (tokenPart.Length != 32)
                return false;

            for (int i = 0; i < tokenPart.Length; i++)
            {
                char c = tokenPart[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex)
                    return false;
            }

            token = tokenPart;
            return true;
        }

        public void AcceptCurrentJoinRequest()
        {
            if (_pendingJoinRequests.Count == 0 || discordRpc == null)
                return;

            PendingJoinRequest current = _pendingJoinRequests[0];
            _pendingJoinRequests.RemoveAt(0);
            discordRpc.SendActivityJoinInvite(current.Request.UserId);
            ShowToast($"Invited {current.Request.DisplayName} via Discord.", 2.5f);
            RefreshJoinRequestUI();
        }

        public void DeclineCurrentJoinRequest()
        {
            if (_pendingJoinRequests.Count == 0 || discordRpc == null)
                return;

            PendingJoinRequest current = _pendingJoinRequests[0];
            _pendingJoinRequests.RemoveAt(0);
            discordRpc.CloseActivityRequest(current.Request.UserId);
            RefreshJoinRequestUI();
        }

        private void ClearPendingJoinRequests()
        {
            if (discordRpc != null)
            {
                for (int i = 0; i < _pendingJoinRequests.Count; i++)
                    discordRpc.CloseActivityRequest(_pendingJoinRequests[i].Request.UserId);
            }
            _pendingJoinRequests.Clear();
            RefreshJoinRequestUI();
        }

        private void UpdateJoinRequestQueue()
        {
            if (_pendingJoinRequests.Count == 0)
                return;

            bool changed = false;
            float now = Time.unscaledTime;
            for (int i = _pendingJoinRequests.Count - 1; i >= 0; i--)
            {
                if (now >= _pendingJoinRequests[i].ExpiresAtUnscaled)
                {
                    discordRpc?.CloseActivityRequest(_pendingJoinRequests[i].Request.UserId);
                    _pendingJoinRequests.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
                RefreshJoinRequestUI();

            Keyboard kb = Keyboard.current;
            if (kb != null && _pendingJoinRequests.Count > 0)
            {
                if (kb.f7Key.wasPressedThisFrame)
                    AcceptCurrentJoinRequest();
                else if (kb.f8Key.wasPressedThisFrame)
                    DeclineCurrentJoinRequest();
            }
        }

        private void RefreshJoinRequestUI()
        {
            if (!showJoinRequestOverlay || _pendingJoinRequests.Count == 0)
            {
                if (_requestPanel != null)
                    _requestPanel.SetActive(false);
                return;
            }

            EnsureOverlayUI();
            if (_requestPanel == null)
                return;

            _requestPanel.SetActive(true);
            PendingJoinRequest top = _pendingJoinRequests[0];
            _requestTitleText.text = $"{top.Request.DisplayName} asks to join";
            _requestHintText.text = _pendingJoinRequests.Count > 1
                ? $"[F7] Accept   [F8] Decline   (+{_pendingJoinRequests.Count - 1} more)"
                : "[F7] Accept   [F8] Decline";
        }

        private void EnsureOverlayUI()
        {
            if (_requestPanel != null)
                return;

            var canvasGo = new GameObject("DiscordJoinRequestCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _overlayCanvas = canvasGo.GetComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = 150;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _requestPanel = new GameObject("JoinRequestPanel", typeof(RectTransform), typeof(Image));
            _requestPanel.transform.SetParent(canvasGo.transform, false);
            var rt = _requestPanel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(360f, 88f);
            _requestPanel.GetComponent<Image>().color = new Color(0.10f, 0.12f, 0.18f, 0.94f);

            _requestTitleText = CreateText(_requestPanel.transform, font, "", 15, FontStyle.Bold, new Vector2(12f, -8f), new Vector2(336f, 24f), Color.white);
            _requestHintText = CreateText(_requestPanel.transform, font, "", 12, FontStyle.Normal, new Vector2(12f, -32f), new Vector2(336f, 18f), new Color(0.78f, 0.86f, 1f, 1f));

            _acceptButton = CreateButton(_requestPanel.transform, font, "Accept (F7)", new Vector2(12f, -54f), new Vector2(162f, 26f), new Color(0.20f, 0.56f, 0.30f, 1f), AcceptCurrentJoinRequest);
            _declineButton = CreateButton(_requestPanel.transform, font, "Decline (F8)", new Vector2(186f, -54f), new Vector2(162f, 26f), new Color(0.62f, 0.22f, 0.24f, 1f), DeclineCurrentJoinRequest);
        }

        private static Text CreateText(Transform parent, Font font, string caption, int size, FontStyle style, Vector2 pos, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.text = caption;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleLeft;
            return txt;
        }

        private static Button CreateButton(Transform parent, Font font, string caption, Vector2 pos, Vector2 sizeDelta, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.text = caption;
            txt.fontSize = 12;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            return btn;
        }

        private void ShowToast(string message, float duration)
        {
            if (string.IsNullOrEmpty(message))
                return;
            if (_hud == null)
                _hud = FindAnyObjectByType<PrototypeHUD>();
            if (_hud != null)
                _hud.ShowToast(message, duration);
        }
    }
}
