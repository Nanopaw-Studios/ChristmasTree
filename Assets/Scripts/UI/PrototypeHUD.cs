using System;
using System.IO;
using ChristmasTree.Nursery;
using ChristmasTree.UI;
using FishNet;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChristmasTree
{
    public class PrototypeHUD : MonoBehaviour
    {
        [SerializeField] private TreeStateTracker treeState;
        [SerializeField] private ElfPlayerController playerController;
        [SerializeField] private PlayerGrabber playerGrabber;

        [SerializeField] private GameObject introPanel;
        [SerializeField] private Button introStartButton;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Slider volumeSlider;

        [SerializeField] private Image crosshairDot;
        [SerializeField] private GameObject promptBox;
        [SerializeField] private Text promptText;
        [SerializeField] private GameObject holdBarRoot;
        [SerializeField] private Image holdBarFill;
        [SerializeField] private Text checklistText;
        [SerializeField] private CanvasGroup finaleBannerGroup;
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private Text toastText;

        private bool _introActive = false;
        private bool _paused;
        private float _toastTimer;
        private float _toastElapsed;
        private float _toastDuration;
        private float _finaleBannerTarget;
        private float _checklistRefreshTimer;
        private CanvasGroup _promptGroup;
        private CanvasGroup _toastGroup;
        private float _promptAlpha;

        private const string PrefVolume = "Menu_Volume";
        private const string PrefSens = "Menu_MouseSens";
        private const string PrefQuality = "Menu_Quality";
        private Text _qualityButtonText;
        private Text _nameSourceButtonText;

        public bool IsIntroActive => _introActive;
        public bool IsPaused => _paused;

        public void BindLocalPlayer(ElfPlayerController controller, PlayerGrabber grabber)
        {
            playerController = controller;
            playerGrabber = grabber;

            if (sensitivitySlider != null && playerController != null)
            {
                float savedSens = PlayerPrefs.GetFloat(PrefSens, playerController.MouseSensitivity);
                playerController.MouseSensitivity = savedSens;
                sensitivitySlider.onValueChanged.RemoveAllListeners();
                sensitivitySlider.SetValueWithoutNotify(playerController.MouseSensitivity);
                sensitivitySlider.onValueChanged.AddListener(v =>
                {
                    if (playerController != null)
                        playerController.MouseSensitivity = v;
                    PlayerPrefs.SetFloat(PrefSens, v);
                });
            }

            if (MusicManager.Instance != null)
                MusicManager.Instance.StartAmbientMode();

            if (playerController != null)
                playerController.SetControlsEnabled(!_paused);
        }

        public void Configure(
            TreeStateTracker tracker,
            ElfPlayerController controller,
            PlayerGrabber grabber,
            GameObject intro,
            Button startBtn,
            GameObject pause,
            Button resumeBtn,
            Button resetBtn,
            Button quitBtn,
            Slider sensSlider,
            Slider volSlider,
            Image crosshair,
            GameObject promptObj,
            Text promptLabel,
            GameObject holdRoot,
            Image holdFill,
            Text checklist,
            CanvasGroup finaleBanner,
            GameObject toastObj,
            Text toastLabel)
        {
            treeState = tracker;
            playerController = controller;
            playerGrabber = grabber;
            introPanel = intro;
            introStartButton = startBtn;
            pausePanel = pause;
            resumeButton = resumeBtn;
            resetButton = resetBtn;
            quitButton = quitBtn;
            sensitivitySlider = sensSlider;
            volumeSlider = volSlider;
            crosshairDot = crosshair;
            promptBox = promptObj;
            promptText = promptLabel;
            holdBarRoot = holdRoot;
            holdBarFill = holdFill;
            checklistText = checklist;
            finaleBannerGroup = finaleBanner;
            toastRoot = toastObj;
            toastText = toastLabel;
        }

        private void Awake()
        {
            if (introStartButton != null)
                introStartButton.onClick.AddListener(DismissIntro);
            if (resumeButton != null)
                resumeButton.onClick.AddListener(() => SetPaused(false));
            if (resetButton != null)
                resetButton.onClick.AddListener(ResetPrototypeScene);
            if (quitButton != null)
                quitButton.onClick.AddListener(QuitPrototype);

            if (sensitivitySlider != null && playerController != null)
            {
                float savedSens = PlayerPrefs.GetFloat(PrefSens, playerController.MouseSensitivity);
                playerController.MouseSensitivity = savedSens;
                sensitivitySlider.SetValueWithoutNotify(playerController.MouseSensitivity);
                sensitivitySlider.onValueChanged.AddListener(v =>
                {
                    if (playerController != null)
                        playerController.MouseSensitivity = v;
                    PlayerPrefs.SetFloat(PrefSens, v);
                });
            }

            float savedVol = PlayerPrefs.GetFloat(PrefVolume, 0.85f);
            AudioListener.volume = savedVol;
            if (ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.MasterVolume = savedVol;

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(savedVol);
                volumeSlider.onValueChanged.AddListener(v =>
                {
                    AudioListener.volume = v;
                    if (ChristmasAudio.Instance != null)
                        ChristmasAudio.Instance.MasterVolume = v;
                    PlayerPrefs.SetFloat(PrefVolume, v);
                });
            }

            if (promptBox != null)
            {
                _promptGroup = promptBox.GetComponent<CanvasGroup>();
                if (_promptGroup == null)
                    _promptGroup = promptBox.AddComponent<CanvasGroup>();
                _promptGroup.alpha = 0f;
            }

            if (toastRoot != null)
            {
                _toastGroup = toastRoot.GetComponent<CanvasGroup>();
                if (_toastGroup == null)
                    _toastGroup = toastRoot.AddComponent<CanvasGroup>();
                _toastGroup.alpha = 0f;
            }

            if (pausePanel != null)
            {
                SetupPauseQualityButton();
                pausePanel.SetActive(false);
            }
            if (toastRoot != null)
                toastRoot.SetActive(false);
            if (finaleBannerGroup != null)
                finaleBannerGroup.alpha = 0f;

            if (PlayerPrefs.HasKey(PrefQuality))
            {
                int q = Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
                QualitySettings.SetQualityLevel(q, true);
                RefreshQualityButtonLabel();
            }

            StyleCompactPrompt();
            ApplyEvergreenTheme();
        }

        private void ApplyEvergreenTheme()
        {
            if (promptBox != null)
            {
                EvergreenUITheme.StyleWoodPanel(promptBox.GetComponent<Image>());
                EvergreenUITheme.StyleText(promptText, EvergreenUITheme.LabelActive);
            }
            if (holdBarRoot != null)
            {
                EvergreenUITheme.StyleWoodPanel(holdBarRoot.GetComponent<Image>(), EvergreenUITheme.WoodDarkFallback, false);
                if (holdBarFill != null)
                    holdBarFill.color = EvergreenUITheme.Gold;
            }
            if (toastRoot != null)
            {
                EvergreenUITheme.StyleWoodPanel(toastRoot.GetComponent<Image>());
                EvergreenUITheme.StyleText(toastText, EvergreenUITheme.Gold);
            }
            if (finaleBannerGroup != null)
            {
                EvergreenUITheme.StyleWoodPanel(finaleBannerGroup.GetComponent<Image>());
                EvergreenUITheme.AddTopAccentRail(finaleBannerGroup.transform);
                var ft = finaleBannerGroup.GetComponentInChildren<Text>(true);
                EvergreenUITheme.StyleText(ft, EvergreenUITheme.Gold);
            }
            if (pausePanel != null)
            {
                EvergreenUITheme.StyleWoodPanel(pausePanel.GetComponent<Image>());
                EvergreenUITheme.AddTopAccentRail(pausePanel.transform);
                var pTitle = pausePanel.transform.Find("PauseTitle")?.GetComponent<Text>();
                EvergreenUITheme.StyleText(pTitle, EvergreenUITheme.LabelActive);
                EvergreenUITheme.StyleSlider(sensitivitySlider);
                EvergreenUITheme.StyleSlider(volumeSlider);
                EvergreenUITheme.StyleWoodButton(resumeButton, EvergreenUITheme.WoodGreenTint);
                EvergreenUITheme.StyleWoodButton(resetButton, EvergreenUITheme.WoodButtonTint);
                EvergreenUITheme.StyleWoodButton(quitButton, EvergreenUITheme.WoodCrimsonTint);
                var qBtn = pausePanel.transform.Find("QualityButton")?.GetComponent<Button>();
                EvergreenUITheme.StyleWoodButton(qBtn, EvergreenUITheme.WoodButtonTint);
                var nBtn = pausePanel.transform.Find("NameSourceButton")?.GetComponent<Button>();
                EvergreenUITheme.StyleWoodButton(nBtn, EvergreenUITheme.WoodButtonTint);
            }
            var hintTf = transform.Find("ControlsHint");
            if (hintTf != null)
            {
                EvergreenUITheme.StyleWoodPanel(hintTf.GetComponent<Image>());
                EvergreenUITheme.StyleText(hintTf.GetComponentInChildren<Text>(true), EvergreenUITheme.Cream);
            }
        }

        private void SetupPauseQualityButton()
        {
            if (pausePanel == null || resumeButton == null)
                return;

            if (pausePanel.transform.Find("QualityButton") != null)
                return;

            if (pausePanel.TryGetComponent<RectTransform>(out var panelRt))
                panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x, 510f);

            Transform sensContainer = sensitivitySlider != null && sensitivitySlider.transform.parent != null && sensitivitySlider.transform.parent != pausePanel.transform
                ? sensitivitySlider.transform.parent
                : (sensitivitySlider != null ? sensitivitySlider.transform : null);
            Transform volContainer = volumeSlider != null && volumeSlider.transform.parent != null && volumeSlider.transform.parent != pausePanel.transform
                ? volumeSlider.transform.parent
                : (volumeSlider != null ? volumeSlider.transform : null);

            if (sensContainer != null && sensContainer.TryGetComponent<RectTransform>(out var sensRt))
                sensRt.anchoredPosition = new Vector2(sensRt.anchoredPosition.x, 132f);
            if (volContainer != null && volContainer.TryGetComponent<RectTransform>(out var volRt))
                volRt.anchoredPosition = new Vector2(volRt.anchoredPosition.x, 74f);

            var qualityGo = Instantiate(resumeButton.gameObject, pausePanel.transform);
            qualityGo.name = "QualityButton";
            if (qualityGo.TryGetComponent<RectTransform>(out var qRt))
                qRt.anchoredPosition = new Vector2(0f, 12f);

            var nameSrcGo = Instantiate(resumeButton.gameObject, pausePanel.transform);
            nameSrcGo.name = "NameSourceButton";
            if (nameSrcGo.TryGetComponent<RectTransform>(out var nRt))
                nRt.anchoredPosition = new Vector2(0f, -42f);

            if (resumeButton.TryGetComponent<RectTransform>(out var resRt))
                resRt.anchoredPosition = new Vector2(resRt.anchoredPosition.x, -96f);
            if (resetButton != null && resetButton.TryGetComponent<RectTransform>(out var rstRt))
                rstRt.anchoredPosition = new Vector2(rstRt.anchoredPosition.x, -150f);
            if (quitButton != null && quitButton.TryGetComponent<RectTransform>(out var quitRt))
                quitRt.anchoredPosition = new Vector2(quitRt.anchoredPosition.x, -204f);

            var qBtn = qualityGo.GetComponent<Button>();
            if (qBtn != null)
            {
                qBtn.onClick.RemoveAllListeners();
                qBtn.onClick.AddListener(CycleQualityTier);
            }

            var nBtn = nameSrcGo.GetComponent<Button>();
            if (nBtn != null)
            {
                nBtn.onClick.RemoveAllListeners();
                nBtn.onClick.AddListener(ToggleNameSource);
            }

            _qualityButtonText = qualityGo.GetComponentInChildren<Text>(true);
            _nameSourceButtonText = nameSrcGo.GetComponentInChildren<Text>(true);
            RefreshQualityButtonLabel();
            RefreshNameSourceButtonLabel();
        }

        private void ToggleNameSource()
        {
            ChristmasTree.Networking.NetworkElfPlayer.UseDiscordDisplayName =
                !ChristmasTree.Networking.NetworkElfPlayer.UseDiscordDisplayName;
            RefreshNameSourceButtonLabel();
        }

        private void RefreshNameSourceButtonLabel()
        {
            if (_nameSourceButtonText == null)
                return;
            bool useDiscord = ChristmasTree.Networking.NetworkElfPlayer.UseDiscordDisplayName;
            _nameSourceButtonText.text = useDiscord ? "Name: Discord" : "Name: Steam";
        }

        private void CycleQualityTier()
        {
            string[] names = QualitySettings.names;
            if (names == null || names.Length == 0)
                return;
            int next = (QualitySettings.GetQualityLevel() + 1) % names.Length;
            QualitySettings.SetQualityLevel(next, true);
            PlayerPrefs.SetInt(PrefQuality, next);
            RefreshQualityButtonLabel();
        }

        private void RefreshQualityButtonLabel()
        {
            if (_qualityButtonText == null)
                return;
            string[] names = QualitySettings.names;
            int idx = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, names.Length - 1));
            string tierName = names.Length > 0 ? names[idx] : "Default";
            _qualityButtonText.text = $"Quality: {tierName}";
        }

        private void StyleCompactPrompt()
        {
            if (promptBox != null)
            {
                var rt = promptBox.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(0f, -44f);
                    rt.sizeDelta = new Vector2(200f, 28f);
                }
                var img = promptBox.GetComponent<Image>();
                if (img != null)
                    img.color = new Color(0.06f, 0.08f, 0.12f, 0.62f);
            }

            if (promptText != null)
            {
                promptText.fontSize = 13;
                promptText.fontStyle = FontStyle.Bold;
                promptText.color = Color.white;
                promptText.alignment = TextAnchor.MiddleCenter;
                promptText.horizontalOverflow = HorizontalWrapMode.Overflow;
                var txtRt = promptText.rectTransform;
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(10f, 2f);
                txtRt.offsetMax = new Vector2(-10f, -2f);

                if (promptText.GetComponent<Shadow>() == null)
                {
                    var shadow = promptText.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
                    shadow.effectDistance = new Vector2(1f, -1f);
                }
            }
        }

        private void Start()
        {
            if (treeState != null)
                treeState.OnStateChanged += RefreshChecklist;

            if (introPanel != null)
                introPanel.SetActive(false);

            _introActive = false;
            RefreshChecklist();
        }

        private void OnDestroy()
        {
            if (treeState != null)
                treeState.OnStateChanged -= RefreshChecklist;
        }

        public void DismissIntro()
        {
            if (!_introActive)
                return;

            _introActive = false;
            if (introPanel != null)
                introPanel.SetActive(false);
            if (playerController != null)
                playerController.SetControlsEnabled(true);
            if (MusicManager.Instance != null)
                MusicManager.Instance.StartAmbientMode();
        }

        public void SetFinaleBannerVisible(bool visible)
        {
            _finaleBannerTarget = visible ? 1f : 0f;
        }

        public void ShowToast(string message, float duration = 2.5f)
        {
            if (toastRoot == null || toastText == null)
                return;
            toastText.text = message;
            toastRoot.SetActive(true);
            _toastDuration = Mathf.Max(0.4f, duration);
            _toastTimer = _toastDuration;
            _toastElapsed = 0f;
            if (_toastGroup != null)
                _toastGroup.alpha = 0f;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (_introActive && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                {
                    DismissIntro();
                    return;
                }

                if (!_introActive && kb.escapeKey.wasPressedThisFrame && !BranchCuttingMinigame.BlocksPauseEsc && (treeState == null || !treeState.IsFinaleActive))
                    SetPaused(!_paused);

                if (kb.f12Key.wasPressedThisFrame)
                    TakeScreenshot();
            }

            UpdatePromptAndCrosshair();
            UpdateToast();
            UpdateFinaleBanner();

            _checklistRefreshTimer += Time.deltaTime;
            if (_checklistRefreshTimer >= 0.5f)
            {
                _checklistRefreshTimer = 0f;
                RefreshChecklist();
            }
        }

        private void UpdatePromptAndCrosshair()
        {
            if (playerGrabber == null)
                return;

            bool showPrompt = !_introActive && !_paused && !BranchCuttingMinigame.IsAnyActive && !string.IsNullOrEmpty(playerGrabber.CurrentPrompt);
            _promptAlpha = Mathf.MoveTowards(_promptAlpha, showPrompt ? 1f : 0f, Time.deltaTime * 14f);
            if (promptBox != null)
            {
                bool active = _promptAlpha > 0.01f;
                if (promptBox.activeSelf != active)
                    promptBox.SetActive(active);
                if (_promptGroup != null)
                    _promptGroup.alpha = _promptAlpha;
            }
            if (promptText != null && showPrompt)
            {
                promptText.text = playerGrabber.CurrentPrompt;
                if (promptBox != null && promptBox.TryGetComponent<RectTransform>(out RectTransform boxRt))
                {
                    float targetW = Mathf.Clamp(promptText.preferredWidth + 24f, 110f, 360f);
                    float curW = Mathf.Lerp(boxRt.sizeDelta.x, targetW, Time.deltaTime * 18f);
                    boxRt.sizeDelta = new Vector2(curW, 28f);
                }
            }

            float hold = playerGrabber.HoldProgress;
            if (holdBarRoot != null)
                holdBarRoot.SetActive(hold > 0.01f);
            if (holdBarFill != null)
                holdBarFill.fillAmount = hold;

            if (crosshairDot != null)
            {
                bool active = playerGrabber.HasInteractTarget;
                bool snapping = playerGrabber.IsSnapping;
                Color targetColor = snapping
                    ? new Color(1f, 0.88f, 0.25f, 1f)
                    : (active ? Color.white : new Color(1f, 1f, 1f, 0.65f));
                float targetScale = snapping ? 1.55f : (active ? 1.25f : 1f);
                float t = Time.deltaTime * 16f;
                crosshairDot.color = Color.Lerp(crosshairDot.color, targetColor, t);
                crosshairDot.rectTransform.localScale = Vector3.Lerp(
                    crosshairDot.rectTransform.localScale,
                    new Vector3(targetScale, targetScale, 1f),
                    t);
            }
        }

        private void UpdateToast()
        {
            if (_toastTimer > 0f)
            {
                _toastElapsed += Time.deltaTime;
                _toastTimer -= Time.deltaTime;
                if (_toastGroup != null)
                {
                    float fadeIn = Mathf.Clamp01(_toastElapsed / 0.15f);
                    float fadeOut = Mathf.Clamp01(_toastTimer / 0.40f);
                    _toastGroup.alpha = Mathf.Min(fadeIn, fadeOut);
                }
                if (_toastTimer <= 0f && toastRoot != null)
                    toastRoot.SetActive(false);
            }
        }

        private void UpdateFinaleBanner()
        {
            if (finaleBannerGroup == null)
                return;

            if (!Mathf.Approximately(finaleBannerGroup.alpha, _finaleBannerTarget))
                finaleBannerGroup.alpha = Mathf.MoveTowards(finaleBannerGroup.alpha, _finaleBannerTarget, Time.deltaTime * 1.8f);
        }

        private void RefreshChecklist()
        {
            if (checklistText == null || treeState == null)
                return;

            string logMark = treeState.IsTrunkUpright ? "[x]" : "[ ]";
            string branchMark = treeState.FilledBranchSockets > 0 ? "[x]" : "[ ]";
            string starMark = treeState.IsStarPlaced ? "[x]" : "[ ]";
            string switchMark = treeState.HasFinaleCompleted ? "[x]" : "[ ]";
            int presents = treeState.CountPresentsNearTree();

            checklistText.text =
                "<b>NORTH POLE TREE PROJECT</b>\n" +
                $"{logMark} Stand up the fallen log\n" +
                $"{branchMark} Branches: {treeState.FilledBranchSockets}/{treeState.TotalBranchSockets}\n" +
                $"    Baubles: {treeState.FilledBaubles}  |  Lights: {treeState.FilledFairyLights}\n" +
                $"    Presents under tree: {presents}\n" +
                $"{starMark} Place Star Topper\n" +
                $"{switchMark} Pull Lights-On Switch";
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            if (paused)
                RefreshNameSourceButtonLabel();
            if (pausePanel != null)
                pausePanel.SetActive(paused);
            bool isNetworked = InstanceFinder.NetworkManager != null
                && (InstanceFinder.IsServerStarted || InstanceFinder.IsClientStarted);
            Time.timeScale = (!isNetworked && paused) ? 0f : 1f;
            if (playerController != null)
                playerController.SetControlsEnabled(!paused);
        }

        private void ResetPrototypeScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void QuitPrototype()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void TakeScreenshot()
        {
            string filename = $"ChristmasTree_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string path = Path.Combine(Application.persistentDataPath, filename);
            ScreenCapture.CaptureScreenshot(path);
            ShowToast($"Saved screenshot: {filename}", 3f);
        }
    }
}
