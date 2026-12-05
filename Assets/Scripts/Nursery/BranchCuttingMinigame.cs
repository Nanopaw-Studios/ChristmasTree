using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChristmasTree.Nursery
{
    public class BranchCuttingMinigame : MonoBehaviour
    {
        private static BranchCuttingMinigame _instance;

        private Canvas _canvas;
        private GameObject _panelRoot;
        private Text _titleText;
        private Text _cutPctText;
        private Image _cutFill;
        private RectTransform _trackArea;
        private Image _zoneA;
        private Image _zoneB;
        private Image _trackFill;
        private RectTransform _markerRt;
        private Image _markerImg;
        private Text _trackLeftText;
        private Text _trackRightText;
        private Text _instructionText;
        private Text _feedbackText;

        private bool _isActive;
        private int _openedFrame = -1;
        private int _lastCancelFrame = -1;
        private NurseryTool _tool;
        private HarvestableBranch _branch;
        private ElfPlayerController _playerController;
        private PlayerGrabber _playerGrabber;

        private float _cutProgress;
        private float _toughness = 1f;
        private float _feedbackAlpha;

        private float _knifeHeat;
        private bool _knifeOverheated;

        private float _shearsTension;
        private bool _shearsAwaitRelease;

        private float _sawPos;
        private bool _sawNeedRight = true;
        private float _sawStrokeTimer;

        private float _axePhase;
        private float _axeCursor;
        private float _axeTargetCenter = 0.5f;
        private float _axeCooldownUntil;
        private float _qualityAccum;
        private int _qualitySamples;

        public static event System.Action<float> OnLocalMinigameCompleted;

        public static bool IsAnyActive => _instance != null && _instance._isActive;
        public static bool BlocksPauseEsc => _instance != null && (_instance._isActive || _instance._lastCancelFrame == Time.frameCount);

        public static BranchCuttingMinigame EnsureInstance()
        {
            if (_instance != null)
                return _instance;

            var existing = FindAnyObjectByType<BranchCuttingMinigame>();
            if (existing != null)
                return existing;

            var go = new GameObject("BranchCuttingMinigameUI");
            return go.AddComponent<BranchCuttingMinigame>();
        }

        public static void AbortIfActive()
        {
            if (_instance != null && _instance._isActive)
                _instance.CancelMinigame(false);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            BuildUI();
            if (_panelRoot != null)
                _panelRoot.SetActive(false);
        }

        private void OnDisable()
        {
            if (_isActive)
                CancelMinigame(false);
        }

        private void OnDestroy()
        {
            if (_isActive)
                CancelMinigame(false);
            if (_instance == this)
                _instance = null;
        }

        public void BeginMinigame(
            NurseryTool tool,
            HarvestableBranch branch,
            ElfPlayerController playerController,
            PlayerGrabber playerGrabber)
        {
            if (tool == null || branch == null || !branch.CanChop)
                return;

            if (_isActive)
                CancelMinigame(false);

            _tool = tool;
            _branch = branch;
            _playerController = playerController != null ? playerController : FindAnyObjectByType<ElfPlayerController>();
            _playerGrabber = playerGrabber != null ? playerGrabber : (_playerController != null ? _playerController.GetComponentInChildren<PlayerGrabber>() : null);

            _isActive = true;
            _openedFrame = Time.frameCount;
            _cutProgress = 0f;
            _feedbackAlpha = 0f;
            _qualityAccum = 0f;
            _qualitySamples = 0;

            TreeSize size = branch.OwnerPlot != null ? branch.OwnerPlot.Size : TreeSize.Medium;
            _toughness = NurseryDefaults.GetBranchToughness(size);

            _knifeHeat = 0.12f;
            _knifeOverheated = false;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            bool heldNow = (mouse != null && mouse.leftButton.isPressed) || (kb != null && kb.eKey.isPressed);
            _shearsTension = 0f;
            _shearsAwaitRelease = heldNow;

            _sawPos = 0.15f;
            _sawNeedRight = true;
            _sawStrokeTimer = 0f;

            _axePhase = 0.25f;
            _axeCursor = 0.25f;
            _axeTargetCenter = 0.5f;
            _axeCooldownUntil = Time.time + 0.18f;

            if (_playerController != null)
                _playerController.SetMinigameLocked(true);

            ConfigureVisualLayoutForTool();
            RefreshBars();

            if (_panelRoot != null)
                _panelRoot.SetActive(true);
        }

        private void Update()
        {
            if (!_isActive)
                return;

            if (_tool == null || _tool.Item == null || _tool.Item.State != GrabbableItem.ItemState.Held
                || _branch == null || !_branch.CanChop || !_branch.gameObject.activeInHierarchy
                || (_playerController != null && _playerController.IsSleepLocked))
            {
                CancelMinigame(false);
                return;
            }

            if (Time.frameCount <= _openedFrame)
                return;

            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            if ((mouse != null && mouse.rightButton.wasPressedThisFrame)
                || (kb != null && kb.escapeKey.wasPressedThisFrame))
            {
                _lastCancelFrame = Time.frameCount;
                CancelMinigame(true);
                return;
            }

            bool primaryDown = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                            || (kb != null && kb.eKey.wasPressedThisFrame);
            bool primaryHeld = (mouse != null && mouse.leftButton.isPressed)
                            || (kb != null && kb.eKey.isPressed);
            bool primaryUp = (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                          || (kb != null && kb.eKey.wasReleasedThisFrame);

            switch (_tool.ToolType)
            {
                case NurseryToolType.ButterKnife:
                    UpdateButterKnife(primaryDown);
                    break;
                case NurseryToolType.PruningShears:
                    UpdatePruningShears(primaryHeld, primaryUp);
                    break;
                case NurseryToolType.HandSaw:
                    UpdateHandSaw(mouse, kb, primaryDown);
                    break;
                case NurseryToolType.Axe:
                    UpdateAxeStrike(primaryDown);
                    break;
                default:
                    CompleteCut();
                    return;
            }

            RefreshBars();

            if (_cutProgress >= 1f)
                CompleteCut();
        }

        private void UpdateButterKnife(bool down)
        {
            float coolRate = _knifeOverheated ? 0.56f : 0.36f;
            _knifeHeat = Mathf.MoveTowards(_knifeHeat, 0f, coolRate * Time.deltaTime);

            if (_knifeOverheated && _knifeHeat <= 0.16f)
            {
                _knifeOverheated = false;
                ShowFeedback("BLADE READY", new Color(0.75f, 0.95f, 1f));
            }

            if (down && !_knifeOverheated)
            {
                _knifeHeat += 0.18f;
                if (_knifeHeat >= 1f)
                {
                    _knifeHeat = 1f;
                    _knifeOverheated = true;
                    _qualityAccum += 0.25f;
                    _qualitySamples++;
                    NurseryAudio.EnsureInstance().PlayKnifeSlip();
                    _tool.TriggerCuttingStroke(-1f, true);
                    ShowFeedback("BLADE SLIPPED! Cool down", new Color(1f, 0.35f, 0.30f));
                }
                else
                {
                    bool inSweetZone = _knifeHeat >= 0.40f && _knifeHeat <= 0.84f;
                    _qualityAccum += inSweetZone ? 1.0f : 0.65f;
                    _qualitySamples++;
                    float gain = (inSweetZone ? 0.115f : 0.065f) / _toughness;
                    _cutProgress = Mathf.Clamp01(_cutProgress + gain);
                    NurseryAudio.EnsureInstance().PlayKnifeScrape();
                    _tool.TriggerCuttingStroke(1f, true);
                    _branch.OwnerPlot?.RequestChopHitFx(_branch.BranchIndex);
                    if (_playerController != null)
                        _playerController.AddCameraShake(inSweetZone ? 0.045f : 0.025f);
                    ShowFeedback(
                        inSweetZone ? "SWEET SCRAPE!" : "SCRAPE",
                        inSweetZone ? new Color(1f, 0.85f, 0.25f) : new Color(0.85f, 0.92f, 1f));
                }
            }
        }

        private void UpdatePruningShears(bool held, bool up)
        {
            if (_shearsAwaitRelease)
            {
                if (!held)
                    _shearsAwaitRelease = false;
                return;
            }

            if (held)
            {
                _shearsTension += Time.deltaTime * 1.18f;
                if (_shearsTension >= 1.04f)
                {
                    _shearsTension = 0f;
                    _shearsAwaitRelease = true;
                    _qualityAccum += 0.25f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.08f / _toughness));
                    NurseryAudio.EnsureInstance().PlayKnifeSlip();
                    _tool.TriggerCuttingStroke(-0.5f, true);
                    ShowFeedback("OVER-SQUEEZED!", new Color(1f, 0.38f, 0.32f));
                }
                return;
            }

            if (up && _shearsTension > 0.03f)
            {
                float val = _shearsTension;
                _shearsTension = 0f;
                if (val >= 0.60f && val <= 0.88f)
                {
                    _qualityAccum += 1.0f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.36f / _toughness));
                    NurseryAudio.EnsureInstance().PlayShearsSnap();
                    _tool.TriggerCuttingStroke(1f, true);
                    _branch.OwnerPlot?.RequestChopHitFx(_branch.BranchIndex);
                    if (_playerController != null)
                        _playerController.AddCameraShake(0.09f);
                    ShowFeedback("CLEAN SNAP!", new Color(0.45f, 1f, 0.55f));
                }
                else
                {
                    _qualityAccum += 0.45f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.11f / _toughness));
                    NurseryAudio.EnsureInstance().PlayKnifeScrape();
                    _tool.TriggerCuttingStroke(0.4f, true);
                    ShowFeedback(val < 0.60f ? "TOO EARLY!" : "TOO LATE!", new Color(1f, 0.72f, 0.32f));
                }
            }
        }

        private void UpdateHandSaw(Mouse mouse, Keyboard kb, bool down)
        {
            _sawStrokeTimer += Time.deltaTime;
            float delta = 0f;

            if (mouse != null)
                delta += mouse.delta.ReadValue().x * 0.0042f;
            if (kb != null)
            {
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                    delta += Time.deltaTime * 2.4f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                    delta -= Time.deltaTime * 2.4f;
            }
            if (down)
                delta += _sawNeedRight ? 0.36f : -0.36f;

            _sawPos = Mathf.Clamp01(_sawPos + delta);

            bool hitRight = _sawNeedRight && _sawPos >= 0.90f;
            bool hitLeft = !_sawNeedRight && _sawPos <= 0.10f;
            if (hitRight || hitLeft)
            {
                bool rhythm = _sawStrokeTimer <= 0.85f;
                _qualityAccum += rhythm ? 1.0f : 0.65f;
                _qualitySamples++;
                float gain = (rhythm ? 0.27f : 0.20f) / _toughness;
                _cutProgress = Mathf.Clamp01(_cutProgress + gain);
                NurseryAudio.EnsureInstance().PlaySawStroke();
                _tool.TriggerCuttingStroke(_sawNeedRight ? 1f : -1f, true);
                _branch.OwnerPlot?.RequestChopHitFx(_branch.BranchIndex);
                if (_playerController != null)
                    _playerController.AddCameraShake(0.055f);
                ShowFeedback(
                    rhythm ? "FAST SAW STROKE!" : (_sawNeedRight ? "PUSHED RIGHT!" : "PULLED LEFT!"),
                    rhythm ? new Color(1f, 0.86f, 0.28f) : new Color(0.55f, 0.95f, 1f));
                _sawNeedRight = !_sawNeedRight;
                _sawStrokeTimer = 0f;
            }
        }

        private void UpdateAxeStrike(bool down)
        {
            _axePhase += Time.deltaTime * 1.48f;
            _axeCursor = Mathf.PingPong(_axePhase, 1f);

            if (down && Time.time >= _axeCooldownUntil)
            {
                _axeCooldownUntil = Time.time + 0.22f;
                float dist = Mathf.Abs(_axeCursor - _axeTargetCenter);
                if (dist <= 0.085f)
                {
                    _qualityAccum += 1.0f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.85f / _toughness));
                    NurseryAudio.EnsureInstance().PlayAxeCleave();
                    _tool.TriggerCuttingStroke(1f, true);
                    _branch.OwnerPlot?.RequestChopHitFx(_branch.BranchIndex);
                    if (_playerController != null)
                        _playerController.AddCameraShake(0.16f);
                    ShowFeedback("CRITICAL CLEAVE!", new Color(1f, 0.86f, 0.20f));
                }
                else if (dist <= 0.22f)
                {
                    _qualityAccum += 0.65f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.45f / _toughness));
                    NurseryAudio.EnsureInstance().PlayAxeChop();
                    _tool.TriggerCuttingStroke(0.75f, true);
                    _branch.OwnerPlot?.RequestChopHitFx(_branch.BranchIndex);
                    if (_playerController != null)
                        _playerController.AddCameraShake(0.09f);
                    ShowFeedback("SOLID CHOP!", new Color(0.45f, 1f, 0.55f));
                }
                else
                {
                    _qualityAccum += 0.25f;
                    _qualitySamples++;
                    _cutProgress = Mathf.Clamp01(_cutProgress + (0.14f / _toughness));
                    NurseryAudio.EnsureInstance().PlayAxeSwing();
                    _tool.TriggerCuttingStroke(0.35f, true);
                    ShowFeedback("GLANCING BLOW!", new Color(1f, 0.55f, 0.35f));
                }

                if (_cutProgress < 1f)
                {
                    _axeTargetCenter = Mathf.Clamp(Random.Range(0.30f, 0.70f), 0.26f, 0.74f);
                    LayoutZoneBands(_axeTargetCenter - 0.22f, _axeTargetCenter + 0.22f, _axeTargetCenter - 0.085f, _axeTargetCenter + 0.085f);
                }
            }
        }

        private void CompleteCut()
        {
            HarvestableBranch targetBranch = _branch;
            float quality = _qualitySamples > 0 ? Mathf.Clamp01(_qualityAccum / _qualitySamples) : 0.75f;
            EndMinigameInternal();

            if (targetBranch != null && targetBranch.OwnerPlot != null && targetBranch.CanChop)
            {
                targetBranch.OwnerPlot.RequestChopBranch(targetBranch.BranchIndex);
                OnLocalMinigameCompleted?.Invoke(quality);
            }
        }

        private void CancelMinigame(bool playAudio)
        {
            EndMinigameInternal();
            if (playAudio && ChristmasAudio.Instance != null)
                ChristmasAudio.Instance.PlayDetach();
        }

        private void EndMinigameInternal()
        {
            _isActive = false;
            _tool = null;
            _branch = null;
            if (_playerController != null)
                _playerController.SetMinigameLocked(false);
            if (_panelRoot != null)
                _panelRoot.SetActive(false);
        }

        private void ConfigureVisualLayoutForTool()
        {
            if (_tool == null || _branch == null)
                return;

            string toolTitle = NurseryDefaults.GetToolDisplayName(_tool.ToolType).ToUpperInvariant();
            string sizeTitle = _branch.SizeLabel.ToUpperInvariant();
            _titleText.text = $"{toolTitle} — {sizeTitle} BRANCH";

            _zoneA.gameObject.SetActive(false);
            _zoneB.gameObject.SetActive(false);
            _trackFill.gameObject.SetActive(false);
            _markerRt.gameObject.SetActive(false);
            _trackLeftText.text = string.Empty;
            _trackRightText.text = string.Empty;

            switch (_tool.ToolType)
            {
                case NurseryToolType.ButterKnife:
                    _zoneA.gameObject.SetActive(true);
                    _zoneA.color = new Color(1f, 0.72f, 0.16f, 0.38f);
                    SetZoneAnchors(_zoneA.rectTransform, 0.40f, 0.84f);
                    _trackFill.gameObject.SetActive(true);
                    _markerRt.gameObject.SetActive(true);
                    _instructionText.text = "Tap [LMB / E] to whittle — keep Heat inside the Amber Zone!";
                    break;

                case NurseryToolType.PruningShears:
                    _zoneA.gameObject.SetActive(true);
                    _zoneA.color = new Color(0.28f, 0.92f, 0.42f, 0.42f);
                    SetZoneAnchors(_zoneA.rectTransform, 0.60f, 0.88f);
                    _trackFill.gameObject.SetActive(true);
                    _markerRt.gameObject.SetActive(true);
                    _instructionText.text = "Hold [LMB / E] to squeeze handles, RELEASE inside the Green Snap Zone!";
                    break;

                case NurseryToolType.HandSaw:
                    _zoneA.gameObject.SetActive(true);
                    _zoneB.gameObject.SetActive(true);
                    SetZoneAnchors(_zoneA.rectTransform, 0.00f, 0.12f);
                    SetZoneAnchors(_zoneB.rectTransform, 0.88f, 1.00f);
                    _markerRt.gameObject.SetActive(true);
                    _instructionText.text = "Sweep [Mouse Left/Right] or press [A / D] back-and-forth to saw!";
                    break;

                case NurseryToolType.Axe:
                    _zoneA.gameObject.SetActive(true);
                    _zoneB.gameObject.SetActive(true);
                    _zoneA.color = new Color(0.28f, 0.90f, 0.42f, 0.42f);
                    _zoneB.color = new Color(1f, 0.84f, 0.18f, 0.72f);
                    LayoutZoneBands(_axeTargetCenter - 0.22f, _axeTargetCenter + 0.22f, _axeTargetCenter - 0.085f, _axeTargetCenter + 0.085f);
                    _markerRt.gameObject.SetActive(true);
                    _instructionText.text = "Click [LMB / E] inside the Gold / Green Strike Zone to chop!";
                    break;
            }
        }

        private void LayoutZoneBands(float minA, float maxA, float minB, float maxB)
        {
            SetZoneAnchors(_zoneA.rectTransform, Mathf.Clamp01(minA), Mathf.Clamp01(maxA));
            SetZoneAnchors(_zoneB.rectTransform, Mathf.Clamp01(minB), Mathf.Clamp01(maxB));
        }

        private static void SetZoneAnchors(RectTransform rt, float minX, float maxX)
        {
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetFillBarNormalized(Image fillImg, float normalized)
        {
            if (fillImg == null)
                return;
            RectTransform rt = fillImg.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Clamp01(normalized), 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void RefreshBars()
        {
            SetFillBarNormalized(_cutFill, _cutProgress);
            if (_cutPctText != null)
                _cutPctText.text = $"BRANCH CUT: {Mathf.RoundToInt(_cutProgress * 100f)}%";

            if (_tool != null)
            {
                float norm = 0f;
                switch (_tool.ToolType)
                {
                    case NurseryToolType.ButterKnife:
                        norm = Mathf.Clamp01(_knifeHeat);
                        SetFillBarNormalized(_trackFill, norm);
                        _trackFill.color = _knifeOverheated
                            ? new Color(0.95f, 0.22f, 0.22f, 0.82f)
                            : (_knifeHeat >= 0.40f && _knifeHeat <= 0.84f
                                ? new Color(1f, 0.75f, 0.18f, 0.82f)
                                : new Color(0.32f, 0.75f, 0.96f, 0.75f));
                        _markerImg.color = Color.white;
                        break;

                    case NurseryToolType.PruningShears:
                        norm = Mathf.Clamp01(_shearsTension);
                        SetFillBarNormalized(_trackFill, norm);
                        _trackFill.color = (norm >= 0.60f && norm <= 0.88f)
                            ? new Color(0.35f, 0.98f, 0.45f, 0.85f)
                            : new Color(0.88f, 0.78f, 0.35f, 0.75f);
                        _markerImg.color = Color.white;
                        break;

                    case NurseryToolType.HandSaw:
                        norm = Mathf.Clamp01(_sawPos);
                        float pulse = 0.45f + 0.35f * Mathf.Sin(Time.time * 10f);
                        _zoneA.color = _sawNeedRight ? new Color(0.2f, 0.2f, 0.2f, 0.25f) : new Color(0.25f, 0.92f, 1f, pulse);
                        _zoneB.color = _sawNeedRight ? new Color(0.25f, 0.92f, 1f, pulse) : new Color(0.2f, 0.2f, 0.2f, 0.25f);
                        _trackLeftText.text = _sawNeedRight ? "" : "<<< PULL";
                        _trackRightText.text = _sawNeedRight ? "PUSH >>>" : "";
                        _markerImg.color = new Color(1f, 0.90f, 0.28f, 1f);
                        break;

                    case NurseryToolType.Axe:
                        norm = Mathf.Clamp01(_axeCursor);
                        _markerImg.color = Color.white;
                        break;
                }

                float width = _trackArea.rect.width > 0f ? _trackArea.rect.width : 544f;
                _markerRt.anchoredPosition = new Vector2((norm - 0.5f) * width, 0f);
            }

            if (_feedbackAlpha > 0f && _feedbackText != null)
            {
                _feedbackAlpha = Mathf.MoveTowards(_feedbackAlpha, 0f, Time.deltaTime * 1.4f);
                Color c = _feedbackText.color;
                c.a = _feedbackAlpha;
                _feedbackText.color = c;
            }
        }

        private void ShowFeedback(string text, Color color)
        {
            if (_feedbackText == null)
                return;
            color.a = 1f;
            _feedbackText.color = color;
            _feedbackText.text = text;
            _feedbackAlpha = 1f;
        }

        private void BuildUI()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("MinigameCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 45;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panelRoot = CreateRect("MinigamePanel", canvasGo.transform, new Color(0.05f, 0.07f, 0.11f, 0.90f));
            var panelRt = _panelRoot.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0f);
            panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0.5f, 0f);
            panelRt.anchoredPosition = new Vector2(0f, 82f);
            panelRt.sizeDelta = new Vector2(580f, 196f);

            _titleText = CreateLabel("Title", _panelRoot.transform, font, 17, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopBand(_titleText.rectTransform, 18f, -190f, 8f, 34f);

            Text cancelHint = CreateLabel("CancelHint", _panelRoot.transform, font, 13, FontStyle.Normal, TextAnchor.MiddleRight, new Color(0.75f, 0.80f, 0.88f));
            cancelHint.text = "[RMB / Esc] Cancel";
            SetTopBand(cancelHint.rectTransform, 360f, -18f, 8f, 34f);

            GameObject cutBg = CreateRect("CutBarBg", _panelRoot.transform, new Color(0.14f, 0.17f, 0.22f, 1f));
            SetTopBand(cutBg.GetComponent<RectTransform>(), 18f, -18f, 40f, 66f);

            GameObject cutFillGo = CreateRect("CutBarFill", cutBg.transform, new Color(0.28f, 0.84f, 0.42f, 1f));
            _cutFill = cutFillGo.GetComponent<Image>();
            SetFillBarNormalized(_cutFill, 0f);

            _cutPctText = CreateLabel("CutPct", cutBg.transform, font, 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetStretch(_cutPctText.rectTransform);

            GameObject trackBg = CreateRect("MechanicTrackBg", _panelRoot.transform, new Color(0.12f, 0.14f, 0.19f, 1f));
            _trackArea = trackBg.GetComponent<RectTransform>();
            SetTopBand(_trackArea, 18f, -18f, 76f, 124f);

            GameObject fillGo = CreateRect("MechanicFill", trackBg.transform, Color.white);
            _trackFill = fillGo.GetComponent<Image>();
            SetFillBarNormalized(_trackFill, 0f);

            _zoneA = CreateRect("ZoneA", trackBg.transform, Color.green).GetComponent<Image>();
            _zoneB = CreateRect("ZoneB", trackBg.transform, Color.yellow).GetComponent<Image>();

            _trackLeftText = CreateLabel("TrackLeft", trackBg.transform, font, 15, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetTopBand(_trackLeftText.rectTransform, 12f, -280f, 0f, 48f);

            _trackRightText = CreateLabel("TrackRight", trackBg.transform, font, 15, FontStyle.Bold, TextAnchor.MiddleRight, Color.white);
            SetTopBand(_trackRightText.rectTransform, 280f, -12f, 0f, 48f);

            GameObject markerGo = CreateRect("CursorMarker", trackBg.transform, Color.white);
            _markerRt = markerGo.GetComponent<RectTransform>();
            _markerRt.anchorMin = new Vector2(0.5f, 0f);
            _markerRt.anchorMax = new Vector2(0.5f, 1f);
            _markerRt.pivot = new Vector2(0.5f, 0.5f);
            _markerRt.sizeDelta = new Vector2(8f, 10f);
            _markerImg = markerGo.GetComponent<Image>();

            _feedbackText = CreateLabel("Feedback", _panelRoot.transform, font, 16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.yellow);
            SetTopBand(_feedbackText.rectTransform, 18f, -18f, 130f, 154f);

            _instructionText = CreateLabel("Instruction", _panelRoot.transform, font, 14, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.88f, 0.92f, 0.98f));
            SetTopBand(_instructionText.rectTransform, 18f, -18f, 158f, 186f);
        }

        private static GameObject CreateRect(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static Text CreateLabel(string name, Transform parent, Font font, int fontSize, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static void SetTopBand(RectTransform rt, float leftInset, float rightNegativeInset, float topDist, float bottomDist)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(leftInset, -bottomDist);
            rt.offsetMax = new Vector2(rightNegativeInset, -topDist);
        }

        private static void SetStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
