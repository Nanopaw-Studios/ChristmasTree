using System.Collections;
using ChristmasTree.Networking;
using ChristmasTree.UI.FrostMenu;
using FishNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChristmasTree.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private TMP_Text headerTitleText;

        [Header("Screens")]
        [SerializeField] private CanvasGroup mainScreen;
        [SerializeField] private CanvasGroup playScreen;
        [SerializeField] private CanvasGroup optionsScreen;
        [SerializeField] private CanvasGroup creditsScreen;
        [SerializeField] private CanvasGroup quitPopup;

        [Header("Main Screen Buttons")]
        [SerializeField] private Button beginButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;

        [Header("Play Screen")]
        [SerializeField] private Button hostSteamButton;
        [SerializeField] private Button hostLocalButton;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button playBackButton;

        [Header("Options Screen")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueText;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValueText;
        [SerializeField] private Button fullscreenButton;
        [SerializeField] private Button qualityButton;
        [SerializeField] private Button vsyncButton;
        [SerializeField] private Button optionsBackButton;

        [Header("Credits Screen")]
        [SerializeField] private Button creditsBackButton;

        [Header("Quit Confirmation Popup")]
        [SerializeField] private Button confirmQuitButton;
        [SerializeField] private Button cancelQuitButton;

        [Header("Frost Integration")]
        [SerializeField] private FrostMenuController frostController;
        [SerializeField] private float transitionDuration = 0.18f;

        [Header("Scene Transition")]
        [SerializeField] private string gameplaySceneName = "ChristmasTreePrototype";

        private const string GameTitle = "Operation Evergreen";

        private const string PrefVolume = "Menu_Volume";
        private const string PrefSens = "Menu_MouseSens";
        private const string PrefQuality = "Menu_Quality";
        private const string PrefVSync = "Menu_VSync";

        private CanvasGroup _activeScreen;
        private Coroutine _transitionRoutine;

        private void Awake()
        {
            if (frostController == null)
                frostController = FindAnyObjectByType<FrostMenuController>();
            if (mainScreen == null)
                mainScreen = transform.Find("MainScreen")?.GetComponent<CanvasGroup>();
            if (playScreen == null)
                playScreen = transform.Find("PlayScreen")?.GetComponent<CanvasGroup>();
            if (optionsScreen == null)
                optionsScreen = transform.Find("OptionsScreen")?.GetComponent<CanvasGroup>();
            if (creditsScreen == null)
                creditsScreen = transform.Find("CreditsScreen")?.GetComponent<CanvasGroup>();
            if (quitPopup == null)
                quitPopup = transform.Find("QuitConfirmPopup")?.GetComponent<CanvasGroup>();

            WireButtons();
            LoadSavedOptions();
            SetScreenImmediate(mainScreen, GameTitle);
            if (beginButton != null)
                beginButton.Select();
        }

        private void Update()
        {
            if (InstanceFinder.NetworkManager != null && InstanceFinder.IsClientStarted)
            {
                if (gameObject.activeSelf)
                    gameObject.SetActive(false);
            }
        }

        private void WireButtons()
        {
            if (beginButton != null)
                beginButton.onClick.AddListener(() => TransitionTo(playScreen, "Play"));
            if (optionsButton != null)
                optionsButton.onClick.AddListener(() => TransitionTo(optionsScreen, "Settings"));
            if (creditsButton != null)
                creditsButton.onClick.AddListener(() => TransitionTo(creditsScreen, "Credits"));
            if (quitButton != null)
                quitButton.onClick.AddListener(OpenQuitPopup);

            if (hostSteamButton != null)
                hostSteamButton.onClick.AddListener(() => PendingLobbyLauncher.Launch(gameplaySceneName, PendingLobbyAction.HostSteam));
            if (hostLocalButton != null)
                hostLocalButton.onClick.AddListener(() => PendingLobbyLauncher.Launch(gameplaySceneName, PendingLobbyAction.HostLocal));
            if (joinButton != null)
                joinButton.onClick.AddListener(HandleJoinClicked);
            if (playBackButton != null)
                playBackButton.onClick.AddListener(() => TransitionTo(mainScreen, GameTitle));

            if (volumeSlider != null)
                volumeSlider.onValueChanged.AddListener(ApplyVolume);
            if (sensitivitySlider != null)
                sensitivitySlider.onValueChanged.AddListener(ApplySensitivity);
            if (fullscreenButton != null)
                fullscreenButton.onClick.AddListener(ToggleFullscreen);
            if (qualityButton != null)
                qualityButton.onClick.AddListener(CycleQuality);
            if (vsyncButton != null)
                vsyncButton.onClick.AddListener(ToggleVSync);
            if (optionsBackButton != null)
                optionsBackButton.onClick.AddListener(() => TransitionTo(mainScreen, GameTitle));
            if (creditsBackButton != null)
                creditsBackButton.onClick.AddListener(() => TransitionTo(mainScreen, GameTitle));

            if (confirmQuitButton != null)
                confirmQuitButton.onClick.AddListener(QuitGame);
            if (cancelQuitButton != null)
                cancelQuitButton.onClick.AddListener(() => TransitionTo(mainScreen, GameTitle));
        }

        public void ShowMainScreen() => TransitionTo(mainScreen, GameTitle);
        public void ShowPlayScreen() => TransitionTo(playScreen, "Play");
        public void ShowOptionsScreen() => TransitionTo(optionsScreen, "Settings");

        public void OpenQuitPopup()
        {
            RectTransform[] heavy = confirmQuitButton != null
                ? new[] { confirmQuitButton.transform as RectTransform }
                : null;

            if (frostController != null && frostController.ButtonGate != null && confirmQuitButton != null)
                frostController.ButtonGate.RegisterHeavyFrostButton(confirmQuitButton, 0.60f);

            TransitionTo(quitPopup, "Quit Assignment?", heavy);
        }

        private void TransitionTo(CanvasGroup target, string headerTitle, RectTransform[] heavyFrost = null)
        {
            if (target == null || _activeScreen == target)
                return;

            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                if (mainScreen != null && mainScreen != _activeScreen && mainScreen != target) SetGroupState(mainScreen, false);
                if (playScreen != null && playScreen != _activeScreen && playScreen != target) SetGroupState(playScreen, false);
                if (optionsScreen != null && optionsScreen != _activeScreen && optionsScreen != target) SetGroupState(optionsScreen, false);
                if (creditsScreen != null && creditsScreen != _activeScreen && creditsScreen != target) SetGroupState(creditsScreen, false);
                if (quitPopup != null && quitPopup != _activeScreen && quitPopup != target) SetGroupState(quitPopup, false);
            }
            _transitionRoutine = StartCoroutine(TransitionRoutine(_activeScreen, target, headerTitle, heavyFrost));
        }

        private void SetScreenImmediate(CanvasGroup target, string headerTitle)
        {
            SetGroupState(mainScreen, mainScreen == target);
            SetGroupState(playScreen, playScreen == target);
            SetGroupState(optionsScreen, optionsScreen == target);
            SetGroupState(creditsScreen, creditsScreen == target);
            SetGroupState(quitPopup, quitPopup == target);
            _activeScreen = target;
            if (headerTitleText != null)
                headerTitleText.text = headerTitle;
        }

        private static void SetGroupState(CanvasGroup cg, bool visible)
        {
            if (cg == null)
                return;
            cg.gameObject.SetActive(visible);
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = visible;
            cg.blocksRaycasts = visible;
        }

        private IEnumerator TransitionRoutine(CanvasGroup from, CanvasGroup to, string headerTitle, RectTransform[] heavyFrost)
        {
            float half = Mathf.Max(0.05f, transitionDuration * 0.5f);

            if (from != null)
            {
                from.interactable = false;
                from.blocksRaycasts = false;
                float t = 0f;
                while (t < half)
                {
                    t += Time.unscaledDeltaTime;
                    from.alpha = 1f - Mathf.Clamp01(t / half);
                    yield return null;
                }
                from.alpha = 0f;
                from.gameObject.SetActive(false);
            }

            if (headerTitleText != null)
                headerTitleText.text = headerTitle;

            if (mainScreen != null && mainScreen != to) SetGroupState(mainScreen, false);
            if (playScreen != null && playScreen != to) SetGroupState(playScreen, false);
            if (optionsScreen != null && optionsScreen != to) SetGroupState(optionsScreen, false);
            if (creditsScreen != null && creditsScreen != to) SetGroupState(creditsScreen, false);
            if (quitPopup != null && quitPopup != to) SetGroupState(quitPopup, false);

            _activeScreen = to;
            to.gameObject.SetActive(true);
            to.alpha = 0f;
            to.interactable = true;
            to.blocksRaycasts = true;

            if (frostController != null)
                frostController.RefreshFrostForCurrentScreen(heavyFrost);

            float tIn = 0f;
            while (tIn < half)
            {
                tIn += Time.unscaledDeltaTime;
                to.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tIn / half));
                yield return null;
            }
            to.alpha = 1f;
            _transitionRoutine = null;
        }

        private void HandleJoinClicked()
        {
            string code = joinCodeInput != null ? joinCodeInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(code) || code.Equals("localhost", System.StringComparison.OrdinalIgnoreCase) || code.Contains('.'))
                PendingLobbyLauncher.Launch(gameplaySceneName, PendingLobbyAction.JoinLocal, string.IsNullOrEmpty(code) ? "localhost" : code);
            else
                PendingLobbyLauncher.Launch(gameplaySceneName, PendingLobbyAction.JoinSteam, code);
        }

        private void LoadSavedOptions()
        {
            float vol = PlayerPrefs.GetFloat(PrefVolume, 0.85f);
            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(vol);
            ApplyVolume(vol);

            float sens = PlayerPrefs.GetFloat(PrefSens, 0.16f);
            if (sensitivitySlider != null)
                sensitivitySlider.SetValueWithoutNotify(sens);
            ApplySensitivity(sens);

            if (PlayerPrefs.HasKey(PrefQuality))
                QualitySettings.SetQualityLevel(Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality), 0, QualitySettings.names.Length - 1));

            if (PlayerPrefs.HasKey(PrefVSync))
                QualitySettings.vSyncCount = PlayerPrefs.GetInt(PrefVSync) > 0 ? 1 : 0;

            RefreshOptionButtonLabels();
        }

        private void ApplyVolume(float value)
        {
            float v = Mathf.Clamp01(value);
            AudioListener.volume = v;
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.MasterVolume = v;
            PlayerPrefs.SetFloat(PrefVolume, v);
            if (volumeValueText != null)
                volumeValueText.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private void ApplySensitivity(float value)
        {
            float s = Mathf.Clamp(value, 0.05f, 0.50f);
            var player = FindAnyObjectByType<ElfPlayerController>();
            if (player != null)
                player.MouseSensitivity = s;
            PlayerPrefs.SetFloat(PrefSens, s);
            if (sensitivityValueText != null)
                sensitivityValueText.text = $"{s:F2}";
        }

        private void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            RefreshOptionButtonLabels();
        }

        private void CycleQuality()
        {
            int count = QualitySettings.names.Length;
            if (count == 0)
                return;
            int next = (QualitySettings.GetQualityLevel() + 1) % count;
            QualitySettings.SetQualityLevel(next);
            PlayerPrefs.SetInt(PrefQuality, next);
            RefreshOptionButtonLabels();
        }

        private void ToggleVSync()
        {
            int next = QualitySettings.vSyncCount > 0 ? 0 : 1;
            QualitySettings.vSyncCount = next;
            PlayerPrefs.SetInt(PrefVSync, next);
            RefreshOptionButtonLabels();
        }

        private void RefreshOptionButtonLabels()
        {
            SetButtonTitle(fullscreenButton, $"Fullscreen: {(Screen.fullScreen ? "ON" : "OFF")}");
            string qName = QualitySettings.names.Length > 0 ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "Default";
            SetButtonTitle(qualityButton, $"Quality: {qName}");
            SetButtonTitle(vsyncButton, $"VSync: {(QualitySettings.vSyncCount > 0 ? "ON" : "OFF")}");
        }

        private static void SetButtonTitle(Button btn, string text)
        {
            if (btn == null)
                return;
            var tmp = btn.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (tmp != null)
                tmp.text = text;
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
