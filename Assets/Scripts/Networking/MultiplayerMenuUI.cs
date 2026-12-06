using ChristmasTree.UI;
using FishNet;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.Networking
{
    public class MultiplayerMenuUI : MonoBehaviour
    {
        [SerializeField] private PrototypeHUD hud;

        private GameObject _panelRoot;
        private Text _statusText;
        private Text _lobbyIdText;
        private InputField _joinInput;
        private Button _inviteButton;
        private Button _copyLobbyButton;
        private Button _disconnectButton;

        private void Awake()
        {
            if (hud == null)
                hud = GetComponent<PrototypeHUD>();

            BuildUI();
        }

        private void Start()
        {
            if (SteamLobbyManager.Instance != null)
            {
                SteamLobbyManager.Instance.OnStatusChanged += HandleStatusChanged;
                HandleStatusChanged(SteamLobbyManager.Instance.LastStatus);
            }
        }

        private void OnDestroy()
        {
            if (SteamLobbyManager.Instance != null)
                SteamLobbyManager.Instance.OnStatusChanged -= HandleStatusChanged;
        }

        private void Update()
        {
            if (_panelRoot == null)
                return;

            bool isConnected = InstanceFinder.NetworkManager != null && InstanceFinder.IsClientStarted;
            bool shouldShow = !isConnected || (hud != null && hud.IsPaused);
            if (_panelRoot.activeSelf != shouldShow)
                _panelRoot.SetActive(shouldShow);

            if (shouldShow)
                RefreshDynamicButtons(isConnected);
        }

        private void RefreshDynamicButtons(bool isConnected)
        {
            var lobby = SteamLobbyManager.Instance;
            bool inSteamLobby = lobby != null && lobby.IsInLobby;

            if (_lobbyIdText != null)
                _lobbyIdText.text = inSteamLobby ? $"Lobby ID: {lobby.CurrentLobbyId}" : "Lobby ID: —";

            if (_inviteButton != null)
                _inviteButton.interactable = inSteamLobby;
            if (_copyLobbyButton != null)
                _copyLobbyButton.interactable = inSteamLobby;
            if (_disconnectButton != null)
                _disconnectButton.interactable = isConnected || (InstanceFinder.NetworkManager != null && InstanceFinder.IsServerStarted);
        }

        private void HandleStatusChanged(string status)
        {
            if (_statusText != null)
                _statusText.text = status;
        }

        private void BuildUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _panelRoot = new GameObject("MultiplayerPanel", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(transform, false);
            RectTransform rt = _panelRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-18f, -18f);
            rt.sizeDelta = new Vector2(310f, 325f);

            Image bg = _panelRoot.GetComponent<Image>();
            EvergreenUITheme.StyleWoodPanel(bg);
            EvergreenUITheme.AddTopAccentRail(_panelRoot.transform);

            float y = -12f;
            CreateLabel(_panelRoot.transform, font, "MULTIPLAYER (APPID 480)", 14, FontStyle.Bold, new Vector2(12f, y), new Vector2(286f, 22f), EvergreenUITheme.Gold);
            y -= 24f;

            _statusText = CreateLabel(_panelRoot.transform, font, "Initializing...", 12, FontStyle.Normal, new Vector2(12f, y), new Vector2(286f, 20f), EvergreenUITheme.LabelActive);
            y -= 20f;

            _lobbyIdText = CreateLabel(_panelRoot.transform, font, "Lobby ID: —", 11, FontStyle.Normal, new Vector2(12f, y), new Vector2(286f, 18f), EvergreenUITheme.Cream);
            y -= 26f;

            CreateButton(_panelRoot.transform, font, "Host (Steam Lobby)", new Vector2(12f, y), new Vector2(138f, 30f), EvergreenUITheme.WoodGreenTint, () =>
            {
                SteamLobbyManager.Instance?.HostSteamLobby();
            });
            _inviteButton = CreateButton(_panelRoot.transform, font, "Invite Friends", new Vector2(160f, y), new Vector2(138f, 30f), EvergreenUITheme.WoodButtonTint, () =>
            {
                SteamLobbyManager.Instance?.InviteFriends();
            });
            y -= 36f;

            _joinInput = CreateInputField(_panelRoot.transform, font, "Lobby ID / SteamID / IP...", new Vector2(12f, y), new Vector2(286f, 28f));
            y -= 34f;

            CreateButton(_panelRoot.transform, font, "Join (Steam)", new Vector2(12f, y), new Vector2(138f, 28f), EvergreenUITheme.WoodButtonTint, () =>
            {
                SteamLobbyManager.Instance?.JoinSteamByCode(_joinInput.text);
            });
            _copyLobbyButton = CreateButton(_panelRoot.transform, font, "Copy Lobby ID", new Vector2(160f, y), new Vector2(138f, 28f), EvergreenUITheme.WoodButtonTint, () =>
            {
                if (SteamLobbyManager.Instance != null && SteamLobbyManager.Instance.IsInLobby)
                {
                    GUIUtility.systemCopyBuffer = SteamLobbyManager.Instance.CurrentLobbyId.ToString();
                    if (hud != null)
                        hud.ShowToast("Copied Steam Lobby ID!", 2f);
                }
            });
            y -= 38f;

            CreateLabel(_panelRoot.transform, font, "LOCAL TESTING (TUGBOAT)", 11, FontStyle.Bold, new Vector2(12f, y), new Vector2(286f, 18f), EvergreenUITheme.LabelMuted);
            y -= 22f;

            CreateButton(_panelRoot.transform, font, "Host Local", new Vector2(12f, y), new Vector2(138f, 28f), EvergreenUITheme.WoodGreenTint, () =>
            {
                SteamLobbyManager.Instance?.HostLocal();
            });
            CreateButton(_panelRoot.transform, font, "Join Local", new Vector2(160f, y), new Vector2(138f, 28f), EvergreenUITheme.WoodButtonTint, () =>
            {
                string ip = string.IsNullOrWhiteSpace(_joinInput.text) ? "127.0.0.1" : _joinInput.text;
                SteamLobbyManager.Instance?.JoinLocal(ip);
            });
            y -= 36f;

            _disconnectButton = CreateButton(_panelRoot.transform, font, "Disconnect", new Vector2(12f, y), new Vector2(286f, 28f), EvergreenUITheme.WoodCrimsonTint, () =>
            {
                SteamLobbyManager.Instance?.Disconnect();
            });
        }

        private static Text CreateLabel(Transform parent, Font font, string text, int size, FontStyle style, Vector2 pos, Vector2 sizeDelta, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            var lbl = go.GetComponent<Text>();
            lbl.font = font;
            lbl.text = text;
            lbl.fontSize = size;
            lbl.fontStyle = style;
            lbl.color = color;
            lbl.alignment = TextAnchor.MiddleLeft;
            return lbl;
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

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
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
            txt.color = EvergreenUITheme.LabelActive;
            txt.alignment = TextAnchor.MiddleCenter;

            EvergreenUITheme.StyleWoodButton(btn, bgColor);
            return btn;
        }

        private static InputField CreateInputField(Transform parent, Font font, string placeholder, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject("InputField", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            go.GetComponent<Image>().color = EvergreenUITheme.InputBg;
            var outline = go.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = EvergreenUITheme.FrameBorder;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            var input = go.GetComponent<InputField>();

            var phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phGo.transform.SetParent(go.transform, false);
            var phRt = phGo.GetComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(8f, 2f);
            phRt.offsetMax = new Vector2(-8f, -2f);
            var phTxt = phGo.GetComponent<Text>();
            phTxt.font = font;
            phTxt.text = placeholder;
            phTxt.fontSize = 12;
            phTxt.fontStyle = FontStyle.Italic;
            phTxt.color = new Color(0.6f, 0.65f, 0.72f, 0.75f);
            phTxt.alignment = TextAnchor.MiddleLeft;

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(8f, 2f);
            txtRt.offsetMax = new Vector2(-8f, -2f);
            var txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.text = string.Empty;
            txt.fontSize = 12;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.supportRichText = false;

            input.textComponent = txt;
            input.placeholder = phTxt;
            return input;
        }
    }
}
