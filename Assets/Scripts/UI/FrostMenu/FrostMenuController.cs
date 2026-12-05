using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChristmasTree.UI.FrostMenu
{
    public class FrostMenuController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Canvas targetMenuCanvas;
        [SerializeField] private Canvas overlayCanvas;
        [SerializeField] private RawImage frostGlassImage;
        [SerializeField] private FrostMaskController maskController;
        [SerializeField] private FrostCursorVisual cursorVisual;
        [SerializeField] private FrostParticleOverlay particleOverlay;
        [SerializeField] private FrostMenuAudio menuAudio;
        [SerializeField] private FrostMenuButtonGate buttonGate;

        [Header("Frost Material Settings")]
        [Range(0.2f, 1.0f)] [SerializeField] private float frostOpacity = 0.78f;
        [Range(0f, 1f)] [SerializeField] private float edgeRoughness = 0.34f;
        [Range(0f, 1f)] [SerializeField] private float condensationStrength = 0.42f;
        [Range(0f, 1.5f)] [SerializeField] private float cursorGlowIntensity = 0.48f;
        [Range(0.02f, 0.25f)] [SerializeField] private float cursorGlowRadius = 0.085f;
        [SerializeField] private float crackEffectDuration = 0.35f;
        [SerializeField] private CanvasGroup wipeHintGroup;

        private static readonly int FrostOpacityId = Shader.PropertyToID("_FrostOpacity");
        private static readonly int EdgeRoughnessId = Shader.PropertyToID("_EdgeRoughness");
        private static readonly int CondensationStrengthId = Shader.PropertyToID("_CondensationStrength");
        private static readonly int CursorUvId = Shader.PropertyToID("_CursorUV");
        private static readonly int CursorGlowIntensityId = Shader.PropertyToID("_CursorGlowIntensity");
        private static readonly int CursorGlowRadiusId = Shader.PropertyToID("_CursorGlowRadius");
        private static readonly int CrackParamsId = Shader.PropertyToID("_CrackParams");

        private Material _runtimeMaterial;
        private Vector2 _lastMouseUV;
        private Vector2 _lastMouseScreen;
        private bool _hasLastMouse;
        private bool _wasWiping;
        private Vector2 _crackUV = new Vector2(-1f, -1f);
        private float _crackTimer;
        private bool _overlayActive = true;
        private float _totalClearedProgress;

        private readonly System.Collections.Generic.List<RectTransform> _buttonRectBuffer = new System.Collections.Generic.List<RectTransform>();

        public FrostMaskController MaskController => maskController;
        public FrostMenuButtonGate ButtonGate => buttonGate;

        private void Awake()
        {
            ResolveReferences();
            SetupFrostMaterial();

            if (buttonGate != null)
            {
                buttonGate.Initialize(targetMenuCanvas);
                buttonGate.OnButtonRevealed += HandleButtonRevealed;
                buttonGate.OnRevealedButtonClicked += HandleRevealedButtonClicked;
                buttonGate.OnButtonDiscovered += HandleButtonDiscovered;
            }
        }

        private void Start()
        {
            if (maskController != null)
            {
                if (maskController.FrostButtonsOnly && buttonGate != null)
                {
                    Canvas.ForceUpdateCanvases();
                    buttonGate.DiscoverButtons();
                    buttonGate.GetActiveButtonRects(_buttonRectBuffer);
                    maskController.ResetFrostForRects(_buttonRectBuffer, buttonGate.UiCamera);
                }
                else
                {
                    maskController.ResetFrost();
                }
            }
            if (buttonGate != null)
                buttonGate.EvaluateButtons(maskController, force: true);
        }

        private void OnDestroy()
        {
            if (buttonGate != null)
            {
                buttonGate.OnButtonRevealed -= HandleButtonRevealed;
                buttonGate.OnRevealedButtonClicked -= HandleRevealedButtonClicked;
                buttonGate.OnButtonDiscovered -= HandleButtonDiscovered;
            }

            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
                _runtimeMaterial = null;
            }
        }

        private void Update()
        {
            bool shouldBeActive = ShouldFrostBeActive();
            SetOverlayActive(shouldBeActive);
            if (!shouldBeActive)
            {
                menuAudio?.UpdateWipeAudio(false, 0f, Time.unscaledDeltaTime);
                return;
            }

            float dt = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            Vector2 screenPos = mouse != null ? mouse.position.ReadValue() : _lastMouseScreen;
            bool leftHeld = mouse != null && mouse.leftButton.isPressed;

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            Vector2 currUV = new Vector2(screenPos.x / sw, screenPos.y / sh);
            float aspect = sw / sh;

            if (!_hasLastMouse)
            {
                _lastMouseUV = currUV;
                _lastMouseScreen = screenPos;
                _hasLastMouse = true;
            }

            Vector2 screenVel = dt > 0.0001f ? (screenPos - _lastMouseScreen) / dt : Vector2.zero;
            float speedNorm = Mathf.Clamp01(screenVel.magnitude / 1400f);

            if (leftHeld && maskController != null)
            {
                Vector2 fromUV = _wasWiping ? _lastMouseUV : currUV;
                float cleared = maskController.WipeSegment(fromUV, currUV, dt);
                if (cleared > 0.01f)
                {
                    _totalClearedProgress += cleared;
                    particleOverlay?.EmitWipeCrystals(screenPos, screenVel, cleared);
                    if (cleared > 0.35f)
                        menuAudio?.PlayCrystalBreak();
                }
            }
            else if (speedNorm > 0.1f)
            {
                menuAudio?.PlayHoverShimmer(speedNorm);
            }

            _wasWiping = leftHeld;
            _lastMouseUV = currUV;
            _lastMouseScreen = screenPos;

            if (maskController != null)
            {
                maskController.UpdateSimulation(dt);
                maskController.ApplyIfDirty();
                buttonGate?.EvaluateButtons(maskController);
            }

            particleOverlay?.Tick(dt);
            menuAudio?.UpdateWipeAudio(leftHeld, Mathf.Max(0.25f, speedNorm), dt);

            bool overRevealed = buttonGate != null && buttonGate.IsPointOverRevealedButton(screenPos);
            cursorVisual?.UpdateCursor(screenPos, true, leftHeld, overRevealed, dt);

            if (_crackTimer > 0f)
                _crackTimer = Mathf.Max(0f, _crackTimer - dt);

            if (wipeHintGroup != null)
            {
                float targetAlpha = _totalClearedProgress >= 8f ? 0f : (0.72f + 0.22f * Mathf.Sin(Time.unscaledTime * 2.4f));
                wipeHintGroup.alpha = Mathf.MoveTowards(wipeHintGroup.alpha, targetAlpha, dt * 1.8f);
            }

            UpdateShaderParameters(currUV, leftHeld, aspect);
        }

        public void SimulateWipeSegment(Vector2 fromScreenPos, Vector2 toScreenPos, float dt = 0.05f)
        {
            if (maskController == null)
                return;

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            Vector2 fromUV = new Vector2(fromScreenPos.x / sw, fromScreenPos.y / sh);
            Vector2 toUV = new Vector2(toScreenPos.x / sw, toScreenPos.y / sh);

            float cleared = maskController.WipeSegment(fromUV, toUV, dt);
            maskController.ApplyIfDirty();
            buttonGate?.EvaluateButtons(maskController, force: true);
            particleOverlay?.EmitWipeCrystals(toScreenPos, (toScreenPos - fromScreenPos) / Mathf.Max(0.01f, dt), cleared);
            UpdateShaderParameters(toUV, true, sw / sh);
        }

        private bool ShouldFrostBeActive()
        {
            if (Cursor.lockState == CursorLockMode.Locked)
                return false;

            if (targetMenuCanvas == null)
                return true;

            Transform intro = targetMenuCanvas.transform.Find("IntroCard");
            Transform menu = targetMenuCanvas.transform.Find("Menu");
            Transform mp = targetMenuCanvas.transform.Find("MultiplayerPanel");
            bool introVisible = intro != null && intro.gameObject.activeInHierarchy;
            bool menuVisible = menu != null && menu.gameObject.activeInHierarchy;
            bool mpVisible = mp != null && mp.gameObject.activeInHierarchy;
            return introVisible || menuVisible || mpVisible;
        }

        private void SetOverlayActive(bool active)
        {
            if (_overlayActive == active)
                return;

            _overlayActive = active;
            if (overlayCanvas != null)
                overlayCanvas.enabled = active;
            cursorVisual?.SetOsCursorHidden(active);
            if (!active)
                buttonGate?.RestoreAllButtons();
        }

        private void ResolveReferences()
        {
            if (targetMenuCanvas == null)
                targetMenuCanvas = GameObject.Find("HUDCanvas")?.GetComponent<Canvas>();
            if (overlayCanvas == null)
                overlayCanvas = GetComponentInChildren<Canvas>(true);
            if (frostGlassImage == null)
                frostGlassImage = GetComponentInChildren<RawImage>(true);
            if (maskController == null)
                maskController = GetComponent<FrostMaskController>();
            if (cursorVisual == null)
                cursorVisual = GetComponentInChildren<FrostCursorVisual>(true);
            if (particleOverlay == null)
                particleOverlay = GetComponentInChildren<FrostParticleOverlay>(true);
            if (menuAudio == null)
                menuAudio = GetComponent<FrostMenuAudio>();
            if (buttonGate == null)
                buttonGate = GetComponent<FrostMenuButtonGate>();
        }

        private void SetupFrostMaterial()
        {
            if (frostGlassImage == null || maskController == null)
                return;

            maskController.EnsureInitialized();
            frostGlassImage.texture = maskController.MaskTexture;
            frostGlassImage.raycastTarget = false;

            Shader shader = Shader.Find("ChristmasTree/UI/FrozenGlassOverlay");
            if (shader != null)
            {
                _runtimeMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                frostGlassImage.material = _runtimeMaterial;
            }
        }

        private void UpdateShaderParameters(Vector2 cursorUV, bool isWiping, float aspect)
        {
            if (_runtimeMaterial == null)
                return;

            _runtimeMaterial.SetFloat(FrostOpacityId, frostOpacity);
            _runtimeMaterial.SetFloat(EdgeRoughnessId, edgeRoughness);
            _runtimeMaterial.SetFloat(CondensationStrengthId, condensationStrength);
            _runtimeMaterial.SetVector(CursorUvId, new Vector4(cursorUV.x, cursorUV.y, isWiping ? 1f : 0f, aspect));
            _runtimeMaterial.SetFloat(CursorGlowIntensityId, cursorGlowIntensity);
            _runtimeMaterial.SetFloat(CursorGlowRadiusId, cursorGlowRadius);

            float crackProgress = crackEffectDuration > 0f && _crackTimer > 0f
                ? 1f - (_crackTimer / crackEffectDuration)
                : 0f;
            _runtimeMaterial.SetVector(CrackParamsId, new Vector4(_crackUV.x, _crackUV.y, crackProgress, aspect));
        }

        public void RefreshFrostForCurrentScreen(RectTransform[] heavyFrostRects = null)
        {
            if (maskController == null || buttonGate == null)
                return;

            Canvas.ForceUpdateCanvases();
            buttonGate.DiscoverButtons();
            buttonGate.ResetRevealStates();

            if (maskController.FrostButtonsOnly)
            {
                buttonGate.GetActiveButtonRects(_buttonRectBuffer);
                maskController.ResetFrostForRects(_buttonRectBuffer, buttonGate.UiCamera);
                if (heavyFrostRects != null)
                {
                    for (int i = 0; i < heavyFrostRects.Length; i++)
                    {
                        if (heavyFrostRects[i] != null)
                            maskController.StampFrostRect(heavyFrostRects[i], buttonGate.UiCamera, 28f);
                    }
                }
            }
            else
            {
                maskController.ResetFrost();
            }

            buttonGate.EvaluateButtons(maskController, force: true);
        }

        private void HandleButtonDiscovered(RectTransform rt)
        {
            if (maskController != null && maskController.FrostButtonsOnly && buttonGate != null)
            {
                Canvas.ForceUpdateCanvases();
                maskController.StampFrostRect(rt, buttonGate.UiCamera);
            }
        }

        private void HandleButtonRevealed(Vector2 screenPos)
        {
            menuAudio?.PlayButtonRevealed();
            particleOverlay?.EmitWipeCrystals(screenPos, Vector2.up * 40f, 1.5f);
        }

        private void HandleRevealedButtonClicked(Vector2 screenPos)
        {
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            _crackUV = new Vector2(screenPos.x / sw, screenPos.y / sh);
            _crackTimer = crackEffectDuration;
            particleOverlay?.EmitCrackBurst(screenPos);
            menuAudio?.PlayButtonCrackSelect();
        }
    }
}
