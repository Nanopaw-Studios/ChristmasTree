using System.IO;
using ChristmasTree.UI;
using ChristmasTree.UI.FrostMenu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ChristmasTree.Editor
{
    public static class MainMenuStyleBuilder
    {
        private const string OutDir = "Assets/Textures/UI/MainMenu";
        private const string ResourcesUiDir = "Assets/Resources/UI";
        private const string BarkPath = "Assets/Textures/Trunk/T_Trunk_Bark_Albedo.png";
        private const string AlmendraRegularPath = "Assets/TextMesh Pro/Fonts/Almendra-Regular SDF.asset";
        private const string AlmendraBoldPath = "Assets/TextMesh Pro/Fonts/Almendra-Bold SDF.asset";

        private static readonly Color32 ColTitleCream = new Color32(0xF3, 0xE6, 0xD3, 255);
        private static readonly Color32 ColLabelActive = new Color32(0xF6, 0xD3, 0xCF, 255);
        private static readonly Color32 ColLabelMuted = new Color32(0xBB, 0xA9, 0x94, 255);
        private static readonly Color32 ColIconActive = new Color32(0xE9, 0xC3, 0xB4, 255);
        private static readonly Color32 ColIconMuted = new Color32(0x9E, 0x93, 0x88, 255);
        private static readonly Color32 ColGoldFocus = new Color32(0xFF, 0xD2, 0x7A, 255);
        private static readonly Color32 ColRail = new Color32(0xE8, 0xB8, 0xB8, 255);
        private static readonly Color32 ColVersion = new Color32(0xC9, 0xB8, 0xA3, 171);

        [MenuItem("Tools/Christmas Tree/Apply Main Menu Design Sheet")]
        public static void ApplyDesignSheetToActiveScene()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(ResourcesUiDir);
            Texture2D rawBark = LoadBarkTexture();
            Color[] seamlessBark = MakeSeamlessBarkBuffer(rawBark, out int bw, out int bh);
            if (rawBark != null)
                Object.DestroyImmediate(rawBark);

            Sprite playPlank = SavePlankSprite("UI_Plank_Play.png", seamlessBark, bw, bh, 544, 118, -40, 0.08f, true, 3, 16, 101);
            Sprite secPlank1 = SavePlankSprite("UI_Plank_Secondary_1.png", seamlessBark, bw, bh, 359, 62, -170, 0.55f, false, 4, 12, 202);
            Sprite secPlank2 = SavePlankSprite("UI_Plank_Secondary_2.png", seamlessBark, bw, bh, 359, 62, -95, 0.55f, false, 4, 12, 303);
            Sprite secPlank3 = SavePlankSprite("UI_Plank_Secondary_3.png", seamlessBark, bw, bh, 359, 62, -25, 0.55f, false, 4, 12, 404);
            Sprite widePlank = SavePlankSprite("UI_Plank_Wide.png", seamlessBark, bw, bh, 480, 62, -90, 0.55f, false, 4, 12, 505);
            CopyPlankToResources("UI_Plank_Secondary_1.png", "UI_Plank_Secondary.png", new Vector4(12, 12, 12, 12));

            Sprite snowCap = SaveSnowCapSprite("UI_Snow_Cap.png");
            Sprite lightWire = SaveLightWireSprite("UI_Light_Wire.png");
            Sprite lightBulb = SaveBulbSprite("UI_Light_Bulb.png");
            Sprite iconPlay = SaveIconPlay("UI_Icon_Play.png");
            Sprite iconSettings = SaveIconSettings("UI_Icon_Settings.png");
            Sprite iconCredits = SaveIconCredits("UI_Icon_Credits.png");
            Sprite iconQuit = SaveIconQuit("UI_Icon_Quit.png");
            Sprite focusOutline = SaveFocusOutlineSprite("UI_Focus_Outline.png");

            var hudCanvas = GameObject.Find("HUDCanvas")?.GetComponent<Canvas>();
            if (hudCanvas == null)
            {
                Debug.LogError("[MainMenuStyleBuilder] HUDCanvas not found.");
                return;
            }

            if (hudCanvas.TryGetComponent<CanvasScaler>(out var scaler))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            var controlsHint = hudCanvas.transform.Find("ControlsHint");
            if (controlsHint != null)
                controlsHint.gameObject.SetActive(false);

            Transform menuTf = hudCanvas.transform.Find("Menu");
            if (menuTf == null)
            {
                Debug.LogError("[MainMenuStyleBuilder] HUDCanvas/Menu not found.");
                return;
            }

            if (menuTf.TryGetComponent<Image>(out var menuBg))
                menuBg.color = new Color(0f, 0f, 0f, 0f);
            var menuRt = (RectTransform)menuTf;
            menuRt.anchorMin = new Vector2(0f, 0.5f);
            menuRt.anchorMax = new Vector2(0f, 0.5f);
            menuRt.pivot = new Vector2(0f, 0.5f);
            menuRt.anchoredPosition = new Vector2(134f, -10f);
            menuRt.sizeDelta = new Vector2(580f, 540f);

            // Title: "Operation Evergreen" cleanly above SnowCap
            Transform titleTf = menuTf.Find("Text (TMP)");
            TMP_FontAsset fontRegular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AlmendraRegularPath);
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AlmendraBoldPath);
            if (titleTf != null && titleTf.TryGetComponent<TMP_Text>(out var titleTmp))
            {
                if (fontRegular == null)
                    fontRegular = titleTmp.font;
                if (fontBold == null)
                    fontBold = fontRegular;

                titleTmp.font = fontBold;
                titleTmp.text = "Operation Evergreen";
                titleTmp.fontSize = 52f;
                titleTmp.fontStyle = FontStyles.Normal;
                titleTmp.characterSpacing = 1.5f;
                titleTmp.color = ColTitleCream;
                titleTmp.alignment = TextAlignmentOptions.BottomLeft;
                titleTmp.raycastTarget = false;
                var trt = (RectTransform)titleTf;
                trt.anchorMin = new Vector2(0f, 1f);
                trt.anchorMax = new Vector2(0f, 1f);
                trt.pivot = new Vector2(0f, 1f);
                trt.anchoredPosition = new Vector2(36f, 24f);
                trt.sizeDelta = new Vector2(620f, 70f);
                EnsureDropShadow(titleTf.gameObject, new Vector2(3f, -4f), 0.78f);
            }

            // Vertical Rail on left edge of MenuRoot
            GameObject railGo = FindOrCreateChild(menuTf, "Rail");
            var railRt = (RectTransform)railGo.transform;
            railRt.anchorMin = new Vector2(0f, 0f);
            railRt.anchorMax = new Vector2(0f, 1f);
            railRt.pivot = new Vector2(0f, 0.5f);
            railRt.anchoredPosition = Vector2.zero;
            railRt.sizeDelta = new Vector2(2f, -20f);
            var railImg = GetOrAdd<Image>(railGo);
            railImg.sprite = null;
            railImg.color = ColRail;
            railImg.raycastTarget = false;
            EnsureDropShadow(railGo, new Vector2(2f, -2f), 0.53f);

            // Restyle MainScreen
            Transform mainTf = menuTf.Find("MainScreen");
            if (mainTf != null)
            {
                if (mainTf.TryGetComponent<VerticalLayoutGroup>(out var vlg))
                    Object.DestroyImmediate(vlg);

                var mainRt = (RectTransform)mainTf;
                mainRt.anchorMin = new Vector2(0f, 1f);
                mainRt.anchorMax = new Vector2(0f, 1f);
                mainRt.pivot = new Vector2(0f, 1f);
                mainRt.anchoredPosition = new Vector2(36f, -86f);
                mainRt.sizeDelta = new Vector2(544f, 430f);

                Button playBtn = StyleMainButton(mainTf, "Start", "Play", new Vector2(0f, 0f), new Vector2(544f, 118f),
                    playPlank, iconPlay, 68f, 30f, 100f, 58f, ColLabelActive, ColIconActive, fontRegular,
                    hoverSlide: 4f, pressSlide: 2f, hoverBrightness: 1.12f, tintOnHover: false, focusOutline, new Vector2(10f, -12f), 0.80f);

                // SnowCap right after Start so it draws on top
                GameObject snowGo = FindOrCreateChild(mainTf, "SnowCap");
                snowGo.transform.SetSiblingIndex(playBtn.transform.GetSiblingIndex() + 1);
                var snowRt = (RectTransform)snowGo.transform;
                snowRt.anchorMin = new Vector2(0f, 1f);
                snowRt.anchorMax = new Vector2(0f, 1f);
                snowRt.pivot = new Vector2(0f, 1f);
                snowRt.anchoredPosition = new Vector2(-8f, 25f);
                snowRt.sizeDelta = new Vector2(560f, 46f);
                var snowImg = GetOrAdd<Image>(snowGo);
                snowImg.sprite = snowCap;
                snowImg.color = Color.white;
                snowImg.raycastTarget = false;
                EnsureDropShadow(snowGo, new Vector2(2f, -4f), 0.55f);

                BuildLightsRow(mainTf, lightWire, lightBulb, snowGo.transform.GetSiblingIndex() + 1);

                Button settingsBtn = StyleMainButton(mainTf, "Options", "Settings", new Vector2(49f, -176f), new Vector2(359f, 62f),
                    secPlank1, iconSettings, 46f, 14f, 92f, 40f, ColLabelMuted, ColIconMuted, fontRegular,
                    hoverSlide: 6f, pressSlide: 3f, hoverBrightness: 1.20f, tintOnHover: true, focusOutline, new Vector2(9f, -10f), 0.73f);

                Button creditsBtn = StyleMainButton(mainTf, "Credits", "Credits", new Vector2(49f, -262f), new Vector2(359f, 62f),
                    secPlank2, iconCredits, 46f, 14f, 92f, 40f, ColLabelMuted, ColIconMuted, fontRegular,
                    hoverSlide: 6f, pressSlide: 3f, hoverBrightness: 1.20f, tintOnHover: true, focusOutline, new Vector2(9f, -10f), 0.73f);

                Button quitBtn = StyleMainButton(mainTf, "Quit", "Quit", new Vector2(49f, -348f), new Vector2(359f, 62f),
                    secPlank3, iconQuit, 46f, 14f, 92f, 40f, ColLabelMuted, ColIconMuted, fontRegular,
                    hoverSlide: 6f, pressSlide: 3f, hoverBrightness: 1.20f, tintOnHover: true, focusOutline, new Vector2(9f, -10f), 0.73f);

                SetExplicitVerticalNav(playBtn, quitBtn, settingsBtn);
                SetExplicitVerticalNav(settingsBtn, playBtn, creditsBtn);
                SetExplicitVerticalNav(creditsBtn, settingsBtn, quitBtn);
                SetExplicitVerticalNav(quitBtn, creditsBtn, playBtn);

                var creditsCg = EnsureCreditsScreen(menuTf, secPlank1, iconQuit, focusOutline, fontRegular, out Button creditsBackBtn);
                LayoutPlayScreen(menuTf.Find("PlayScreen"), widePlank, secPlank2, fontRegular);
                LayoutOptionsScreen(menuTf.Find("OptionsScreen"), widePlank, secPlank3, fontRegular);
                LayoutQuitPopup(menuTf.Find("QuitConfirmPopup"), widePlank, secPlank1, fontRegular);

                var mmc = GetOrAdd<MainMenuController>(menuTf.gameObject);
                {
                    var so = new SerializedObject(mmc);
                    so.FindProperty("headerTitleText").objectReferenceValue = menuTf.Find("Text (TMP)")?.GetComponent<TMP_Text>();
                    so.FindProperty("mainScreen").objectReferenceValue = mainTf.GetComponent<CanvasGroup>();
                    so.FindProperty("playScreen").objectReferenceValue = menuTf.Find("PlayScreen")?.GetComponent<CanvasGroup>();
                    so.FindProperty("optionsScreen").objectReferenceValue = menuTf.Find("OptionsScreen")?.GetComponent<CanvasGroup>();
                    so.FindProperty("creditsScreen").objectReferenceValue = creditsCg;
                    so.FindProperty("quitPopup").objectReferenceValue = menuTf.Find("QuitConfirmPopup")?.GetComponent<CanvasGroup>();

                    so.FindProperty("beginButton").objectReferenceValue = playBtn;
                    so.FindProperty("optionsButton").objectReferenceValue = settingsBtn;
                    so.FindProperty("creditsButton").objectReferenceValue = creditsBtn;
                    so.FindProperty("quitButton").objectReferenceValue = quitBtn;

                    var playTf = menuTf.Find("PlayScreen");
                    if (playTf != null)
                    {
                        so.FindProperty("hostSteamButton").objectReferenceValue = playTf.Find("HostSteam")?.GetComponent<Button>();
                        so.FindProperty("hostLocalButton").objectReferenceValue = playTf.Find("HostLocal")?.GetComponent<Button>();
                        so.FindProperty("joinCodeInput").objectReferenceValue = playTf.Find("JoinRow/JoinInput")?.GetComponent<TMP_InputField>();
                        so.FindProperty("joinButton").objectReferenceValue = playTf.Find("JoinRow/JoinBtn")?.GetComponent<Button>();
                        so.FindProperty("playBackButton").objectReferenceValue = playTf.Find("Back")?.GetComponent<Button>();
                    }

                    var optTf = menuTf.Find("OptionsScreen");
                    if (optTf != null)
                    {
                        so.FindProperty("volumeSlider").objectReferenceValue = optTf.Find("VolumeRow/Slider")?.GetComponent<Slider>();
                        so.FindProperty("volumeValueText").objectReferenceValue = optTf.Find("VolumeRow/Value")?.GetComponent<TMP_Text>();
                        so.FindProperty("sensitivitySlider").objectReferenceValue = optTf.Find("SensRow/Slider")?.GetComponent<Slider>();
                        so.FindProperty("sensitivityValueText").objectReferenceValue = optTf.Find("SensRow/Value")?.GetComponent<TMP_Text>();
                        so.FindProperty("fullscreenButton").objectReferenceValue = optTf.Find("FullscreenBtn")?.GetComponent<Button>();
                        so.FindProperty("qualityButton").objectReferenceValue = optTf.Find("QualityBtn")?.GetComponent<Button>();
                        so.FindProperty("vsyncButton").objectReferenceValue = optTf.Find("VSyncBtn")?.GetComponent<Button>();
                        so.FindProperty("optionsBackButton").objectReferenceValue = optTf.Find("Back")?.GetComponent<Button>();
                    }

                    so.FindProperty("creditsBackButton").objectReferenceValue = creditsBackBtn;

                    var quitTf = menuTf.Find("QuitConfirmPopup");
                    if (quitTf != null)
                    {
                        so.FindProperty("confirmQuitButton").objectReferenceValue = quitTf.Find("ConfirmQuit")?.GetComponent<Button>();
                        so.FindProperty("cancelQuitButton").objectReferenceValue = quitTf.Find("CancelQuit")?.GetComponent<Button>();
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(mmc);
                }
            }

            // VersionLabel bottom-left on HUDCanvas
            GameObject verGo = FindOrCreateChild(hudCanvas.transform, "VersionLabel");
            var verRt = (RectTransform)verGo.transform;
            verRt.anchorMin = Vector2.zero;
            verRt.anchorMax = Vector2.zero;
            verRt.pivot = Vector2.zero;
            verRt.anchoredPosition = new Vector2(24f, 16f);
            verRt.sizeDelta = new Vector2(120f, 24f);
            var verTmp = GetOrAdd<TextMeshProUGUI>(verGo);
            if (fontRegular != null) verTmp.font = fontRegular;
            verTmp.text = "v0.1";
            verTmp.fontSize = 15f;
            verTmp.fontStyle = FontStyles.Normal;
            verTmp.color = ColVersion;
            verTmp.alignment = TextAlignmentOptions.BottomLeft;
            verTmp.raycastTarget = false;

            // FrostMenuController & FrostMenuButtonGate
            var frostRoot = GameObject.Find("FrostMenuPrototype");
            if (frostRoot != null)
            {
                var maskCtrl = GetOrAdd<FrostMaskController>(frostRoot);
                var gate = GetOrAdd<FrostMenuButtonGate>(frostRoot);
                var audio = GetOrAdd<FrostMenuAudio>(frostRoot);
                var fmc = GetOrAdd<FrostMenuController>(frostRoot);

                var overlayTf = frostRoot.transform.Find("FrostOverlayCanvas");
                var glassImg = overlayTf?.Find("FrostGlassImage")?.GetComponent<RawImage>();
                if (glassImg != null)
                    glassImg.color = new Color(1f, 1f, 1f, 0.06f); // clean edit-mode preview

                var wipeHint = overlayTf?.Find("WipeHint")?.GetComponent<CanvasGroup>();
                if (wipeHint != null)
                    wipeHint.alpha = 0f;

                var cursorGo = overlayTf?.Find("WarmCursor")?.gameObject;
                var particleGo = overlayTf?.Find("ParticlePoolRoot")?.gameObject;
                var cursorVis = cursorGo != null ? GetOrAdd<FrostCursorVisual>(cursorGo) : null;
                var particleOv = particleGo != null ? GetOrAdd<FrostParticleOverlay>(particleGo) : null;

                {
                    var so = new SerializedObject(gate);
                    so.FindProperty("gateConfirmationButtonsOnly").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(gate);
                }
                {
                    var so = new SerializedObject(fmc);
                    so.FindProperty("targetMenuCanvas").objectReferenceValue = hudCanvas;
                    if (overlayTf != null) so.FindProperty("overlayCanvas").objectReferenceValue = overlayTf.GetComponent<Canvas>();
                    so.FindProperty("frostGlassImage").objectReferenceValue = glassImg;
                    so.FindProperty("maskController").objectReferenceValue = maskCtrl;
                    so.FindProperty("cursorVisual").objectReferenceValue = cursorVis;
                    so.FindProperty("particleOverlay").objectReferenceValue = particleOv;
                    so.FindProperty("menuAudio").objectReferenceValue = audio;
                    so.FindProperty("buttonGate").objectReferenceValue = gate;
                    so.FindProperty("wipeHintGroup").objectReferenceValue = wipeHint;
                    so.FindProperty("frostOpacity").floatValue = 0.08f;
                    so.FindProperty("edgeRoughness").floatValue = 0.25f;
                    so.FindProperty("condensationStrength").floatValue = 0.06f;
                    so.FindProperty("cursorGlowIntensity").floatValue = 0f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(fmc);
                }

                if (menuTf.TryGetComponent<MainMenuController>(out var mmc))
                {
                    var so = new SerializedObject(mmc);
                    so.FindProperty("frostController").objectReferenceValue = fmc;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(mmc);
                }
            }

            EditorUtility.SetDirty(hudCanvas.gameObject);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[MainMenuStyleBuilder] Applied Operation Evergreen Main Menu Design Sheet.");
        }

        private static Button StyleMainButton(
            Transform parent, string objName, string labelText, Vector2 pos, Vector2 size,
            Sprite plankSprite, Sprite iconSprite, float iconSize, float iconX, float labelX, float fontSize,
            Color labelCol, Color iconCol, TMP_FontAsset font,
            float hoverSlide, float pressSlide, float hoverBrightness, bool tintOnHover,
            Sprite focusOutlineSprite, Vector2 shadowOffset, float shadowAlpha)
        {
            GameObject go = FindOrCreateChild(parent, objName);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            if (go.TryGetComponent<RectMask2D>(out var rm))
                Object.DestroyImmediate(rm);

            var desc = go.transform.Find("Description");
            if (desc != null)
                desc.gameObject.SetActive(false);

            var img = GetOrAdd<Image>(go);
            img.sprite = plankSprite;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = true;

            var btn = GetOrAdd<Button>(go);
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = img;

            EnsureDropShadow(go, shadowOffset, shadowAlpha);

            GameObject outlineGo = FindOrCreateChild(go.transform, "FocusOutline");
            var outRt = (RectTransform)outlineGo.transform;
            outRt.anchorMin = Vector2.zero;
            outRt.anchorMax = Vector2.one;
            outRt.offsetMin = new Vector2(-4f, -4f);
            outRt.offsetMax = new Vector2(4f, 4f);
            var outImg = GetOrAdd<Image>(outlineGo);
            outImg.sprite = focusOutlineSprite;
            outImg.type = Image.Type.Sliced;
            outImg.color = ColGoldFocus;
            outImg.raycastTarget = false;
            outImg.enabled = false;

            GameObject iconGo = FindOrCreateChild(go.transform, "Icon");
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(iconX, 0f);
            iconRt.sizeDelta = new Vector2(iconSize, iconSize);
            var iconImg = GetOrAdd<Image>(iconGo);
            iconImg.sprite = iconSprite;
            iconImg.color = iconCol;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            EnsureDropShadow(iconGo, new Vector2(2f, -3f), 0.53f);

            GameObject lblGo = FindOrCreateChild(go.transform, "Text (TMP)");
            var lblRt = (RectTransform)lblGo.transform;
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(labelX, 0f);
            lblRt.offsetMax = new Vector2(-12f, 0f);
            var tmp = GetOrAdd<TextMeshProUGUI>(lblGo);
            if (font != null) tmp.font = font;
            tmp.text = labelText;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.enableAutoSizing = false;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = labelCol;
            tmp.raycastTarget = false;
            EnsureDropShadow(lblGo, new Vector2(2f, -3f), 0.55f);

            var fx = GetOrAdd<MenuButtonFX>(go);
            fx.hoverSlide = hoverSlide;
            fx.pressSlide = pressSlide;
            fx.hoverBrightness = hoverBrightness;
            fx.label = tintOnHover ? tmp : null;
            fx.icon = tintOnHover ? iconImg : null;
            fx.focusOutline = outImg;
            fx.tintOnHover = tintOnHover;
            fx.duration = 0.18f;
            fx.CaptureBaseline();

            return btn;
        }

        private static void BuildLightsRow(Transform parent, Sprite wireSprite, Sprite bulbSprite, int siblingIdx)
        {
            GameObject rowGo = FindOrCreateChild(parent, "LightsRow");
            rowGo.transform.SetSiblingIndex(siblingIdx);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(0f, 1f);
            rowRt.pivot = new Vector2(0f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -120f);
            rowRt.sizeDelta = new Vector2(544f, 36f);

            Color32 pink = new Color32(0xFF, 0x4F, 0xA3, 255);
            Color32 green = new Color32(0x4C, 0xF0, 0x4C, 255);
            Color32 red = new Color32(0xFF, 0x1F, 0x1F, 255);
            Color32 purple = new Color32(0xA9, 0x6B, 0xFF, 255);
            Color32 yellow = new Color32(0xFF, 0xE6, 0x6B, 255);
            Color32 cyan = new Color32(0x4C, 0xF0, 0xF0, 255);

            Color32[][] segColors =
            {
                new[] { pink, green, red, purple, yellow },
                new[] { cyan, pink, green, red, purple },
                new[] { yellow, cyan, pink, green, red }
            };
            Vector2[] bulbPos =
            {
                new Vector2(20f, -13f), new Vector2(51f, -20f), new Vector2(83f, -23f),
                new Vector2(116f, -20f), new Vector2(148f, -13f)
            };

            for (int s = 0; s < 3; s++)
            {
                GameObject segGo = FindOrCreateChild(rowGo.transform, $"LightSegment_{s + 1}");
                var segRt = (RectTransform)segGo.transform;
                segRt.anchorMin = new Vector2(0f, 1f);
                segRt.anchorMax = new Vector2(0f, 1f);
                segRt.pivot = new Vector2(0f, 1f);
                segRt.anchoredPosition = new Vector2(s * 181f, 0f);
                segRt.sizeDelta = new Vector2(181f, 33f);

                var wireImg = GetOrAdd<Image>(segGo);
                wireImg.sprite = wireSprite;
                wireImg.color = Color.black;
                wireImg.raycastTarget = false;
                EnsureDropShadow(segGo, new Vector2(2f, -3f), 0.55f);

                for (int b = 0; b < 5; b++)
                {
                    int globalIdx = s * 5 + b;
                    GameObject bGo = FindOrCreateChild(segGo.transform, $"Bulb_{b + 1}");
                    var bRt = (RectTransform)bGo.transform;
                    bRt.anchorMin = new Vector2(0f, 1f);
                    bRt.anchorMax = new Vector2(0f, 1f);
                    bRt.pivot = new Vector2(0.5f, 0.5f);
                    bRt.anchoredPosition = bulbPos[b];
                    bRt.sizeDelta = new Vector2(14f, 14f);

                    var bImg = GetOrAdd<Image>(bGo);
                    bImg.sprite = bulbSprite;
                    bImg.color = segColors[s][b];
                    bImg.raycastTarget = false;
                    EnsureDropShadow(bGo, new Vector2(2f, -3f), 0.60f);

                    var tw = GetOrAdd<LightTwinkle>(bGo);
                    tw.period = 3f;
                    tw.minAlpha = 0.7f;
                    tw.offset = (globalIdx % 3 == 0) ? 1.9f : ((globalIdx % 2 == 0) ? 1.0f : 0f);
                }
            }
        }

        private static CanvasGroup EnsureCreditsScreen(
            Transform menuTf, Sprite secPlank, Sprite backIcon, Sprite focusOutline, TMP_FontAsset font, out Button backBtn)
        {
            GameObject crGo = FindOrCreateChild(menuTf, "CreditsScreen");
            var crRt = (RectTransform)crGo.transform;
            crRt.anchorMin = new Vector2(0f, 1f);
            crRt.anchorMax = new Vector2(0f, 1f);
            crRt.pivot = new Vector2(0f, 1f);
            crRt.anchoredPosition = new Vector2(36f, -86f);
            crRt.sizeDelta = new Vector2(544f, 430f);

            var cg = GetOrAdd<CanvasGroup>(crGo);
            crGo.SetActive(false);

            GameObject bodyGo = FindOrCreateChild(crGo.transform, "CreditsText");
            var bodyRt = (RectTransform)bodyGo.transform;
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(0f, 1f);
            bodyRt.pivot = new Vector2(0f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, 0f);
            bodyRt.sizeDelta = new Vector2(520f, 260f);
            var tmp = GetOrAdd<TextMeshProUGUI>(bodyGo);
            if (font != null) tmp.font = font;
            tmp.text = "Operation Evergreen\n\nA Festive Co-op Chaos Experience\nBuilt with Unity & FishNet";
            tmp.fontSize = 32f;
            tmp.color = ColLabelActive;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.raycastTarget = false;
            EnsureDropShadow(bodyGo, new Vector2(2f, -3f), 0.6f);

            backBtn = StyleMainButton(crGo.transform, "Back", "Back", new Vector2(49f, -290f), new Vector2(359f, 62f),
                secPlank, backIcon, 46f, 14f, 92f, 42f, ColLabelMuted, ColIconMuted, font,
                hoverSlide: 6f, pressSlide: 3f, hoverBrightness: 1.20f, tintOnHover: true, focusOutline, new Vector2(9f, -10f), 0.73f);

            return cg;
        }

        private static void LayoutPlayScreen(Transform tf, Sprite widePlank, Sprite secPlank, TMP_FontAsset font)
        {
            if (tf == null) return;
            PrepareSubScreen(tf);
            StyleSubButton(tf.Find("HostSteam"), new Vector2(0f, 0f), new Vector2(480f, 62f), widePlank, font);
            StyleSubButton(tf.Find("HostLocal"), new Vector2(0f, -80f), new Vector2(480f, 62f), widePlank, font);

            var joinRow = tf.Find("JoinRow") as RectTransform;
            if (joinRow != null)
            {
                joinRow.anchorMin = new Vector2(0f, 1f);
                joinRow.anchorMax = new Vector2(0f, 1f);
                joinRow.pivot = new Vector2(0f, 1f);
                joinRow.anchoredPosition = new Vector2(0f, -160f);
                joinRow.sizeDelta = new Vector2(480f, 62f);

                var inputRt = joinRow.Find("JoinInput") as RectTransform;
                if (inputRt != null)
                {
                    inputRt.anchorMin = new Vector2(0f, 0.5f);
                    inputRt.anchorMax = new Vector2(0f, 0.5f);
                    inputRt.pivot = new Vector2(0f, 0.5f);
                    inputRt.anchoredPosition = Vector2.zero;
                    inputRt.sizeDelta = new Vector2(300f, 62f);
                    ApplyFontRecursive(inputRt, font);
                }

                var joinBtn = joinRow.Find("JoinBtn");
                if (joinBtn != null)
                {
                    StyleSubButton(joinBtn, new Vector2(316f, 0f), new Vector2(164f, 62f), secPlank, font);
                    var jrt = (RectTransform)joinBtn;
                    jrt.anchorMin = new Vector2(0f, 0.5f);
                    jrt.anchorMax = new Vector2(0f, 0.5f);
                    jrt.pivot = new Vector2(0f, 0.5f);
                    jrt.anchoredPosition = new Vector2(316f, 0f);
                }
            }

            StyleSubButton(tf.Find("Back"), new Vector2(0f, -250f), new Vector2(359f, 62f), secPlank, font);
        }

        private static void LayoutOptionsScreen(Transform tf, Sprite widePlank, Sprite secPlank, TMP_FontAsset font)
        {
            if (tf == null) return;
            PrepareSubScreen(tf);
            PositionRow(tf.Find("VolumeRow"), new Vector2(0f, 0f), new Vector2(480f, 64f), font);
            PositionRow(tf.Find("SensRow"), new Vector2(0f, -74f), new Vector2(480f, 64f), font);
            StyleSubButton(tf.Find("FullscreenBtn"), new Vector2(0f, -152f), new Vector2(480f, 62f), widePlank, font);
            StyleSubButton(tf.Find("QualityBtn"), new Vector2(0f, -226f), new Vector2(480f, 62f), widePlank, font);
            StyleSubButton(tf.Find("VSyncBtn"), new Vector2(0f, -300f), new Vector2(480f, 62f), widePlank, font);
            StyleSubButton(tf.Find("Back"), new Vector2(0f, -378f), new Vector2(359f, 62f), secPlank, font);
        }

        private static void LayoutQuitPopup(Transform tf, Sprite widePlank, Sprite secPlank, TMP_FontAsset font)
        {
            if (tf == null) return;
            PrepareSubScreen(tf);
            var promptRt = tf.Find("Prompt") as RectTransform;
            if (promptRt != null)
            {
                promptRt.anchorMin = new Vector2(0f, 1f);
                promptRt.anchorMax = new Vector2(0f, 1f);
                promptRt.pivot = new Vector2(0f, 1f);
                promptRt.anchoredPosition = new Vector2(0f, 0f);
                promptRt.sizeDelta = new Vector2(480f, 70f);
                if (promptRt.TryGetComponent<TMP_Text>(out var pt))
                {
                    if (font != null) pt.font = font;
                    pt.color = ColLabelActive;
                    pt.alignment = TextAlignmentOptions.MidlineLeft;
                }
            }
            StyleSubButton(tf.Find("ConfirmQuit"), new Vector2(0f, -90f), new Vector2(480f, 62f), widePlank, font);
            StyleSubButton(tf.Find("CancelQuit"), new Vector2(0f, -170f), new Vector2(359f, 62f), secPlank, font);
        }

        private static void PrepareSubScreen(Transform tf)
        {
            if (tf.TryGetComponent<VerticalLayoutGroup>(out var vlg))
                Object.DestroyImmediate(vlg);
            var rt = (RectTransform)tf;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(36f, -86f);
            rt.sizeDelta = new Vector2(544f, 450f);
        }

        private static void PositionRow(Transform tf, Vector2 pos, Vector2 size, TMP_FontAsset font)
        {
            if (tf is RectTransform rt)
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
                ApplyFontRecursive(rt, font);
            }
        }

        private static void ApplyFontRecursive(Transform root, TMP_FontAsset font)
        {
            if (root == null || font == null) return;
            foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
            {
                tmp.font = font;
                tmp.fontStyle = FontStyles.Normal;
            }
        }

        private static void StyleSubButton(Transform tf, Vector2 pos, Vector2 size, Sprite plankSprite, TMP_FontAsset font)
        {
            if (tf == null) return;
            var rt = (RectTransform)tf;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var desc = tf.Find("Description");
            if (desc != null) desc.gameObject.SetActive(false);
            if (tf.TryGetComponent<RectMask2D>(out var rm)) Object.DestroyImmediate(rm);

            if (tf.TryGetComponent<Image>(out var img))
            {
                img.sprite = plankSprite;
                img.type = Image.Type.Simple;
                img.color = Color.white;
            }
            if (tf.TryGetComponent<Button>(out var btn))
                btn.transition = Selectable.Transition.None;

            EnsureDropShadow(tf.gameObject, new Vector2(9f, -10f), 0.73f);

            var tmp = tf.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                if (font != null) tmp.font = font;
                tmp.color = ColLabelActive;
                tmp.fontSize = 30f;
                tmp.fontStyle = FontStyles.Normal;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
            }

            var fx = GetOrAdd<MenuButtonFX>(tf.gameObject);
            fx.hoverSlide = 6f;
            fx.pressSlide = 3f;
            fx.hoverBrightness = 1.18f;
            fx.tintOnHover = false;
            fx.duration = 0.18f;
            fx.CaptureBaseline();
        }

        private static void SetExplicitVerticalNav(Button btn, Button up, Button down)
        {
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = up;
            nav.selectOnDown = down;
            btn.navigation = nav;
        }

        private static void EnsureDropShadow(GameObject go, Vector2 dist, float alpha)
        {
            var sh = GetOrAdd<Shadow>(go);
            sh.effectDistance = dist;
            sh.effectColor = new Color(0f, 0f, 0f, alpha);
        }

        private static GameObject FindOrCreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
                return existing.gameObject;
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static Texture2D LoadBarkTexture()
        {
            if (!File.Exists(BarkPath))
                return null;
            byte[] bytes = File.ReadAllBytes(BarkPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);
            return tex;
        }

        private static Color[] MakeSeamlessBarkBuffer(Texture2D bark, out int bw, out int bh)
        {
            if (bark == null)
            {
                bw = 1; bh = 1;
                return new[] { new Color(0.45f, 0.32f, 0.22f, 1f) };
            }

            bw = bark.width;
            bh = bark.height;
            Color[] src = bark.GetPixels();
            Color[] dst = new Color[src.Length];
            int blendW = Mathf.Max(16, bw / 4);

            // Mirror-free horizontal wrap cross-blend over 25% seam zone
            for (int y = 0; y < bh; y++)
            {
                for (int x = 0; x < bw; x++)
                {
                    int shiftedX = (x + bw / 2) % bw;
                    Color a = src[y * bw + x];
                    Color b = src[y * bw + shiftedX];

                    float distToEdge = Mathf.Min(x, bw - 1 - x);
                    float w = distToEdge < blendW ? Mathf.SmoothStep(0.5f, 0f, distToEdge / blendW) : 0f;
                    dst[y * bw + x] = Color.Lerp(a, b, w);
                }
            }
            return dst;
        }

        private static void CopyPlankToResources(string srcFileName, string dstFileName, Vector4 border)
        {
            string srcPath = $"{OutDir}/{srcFileName}";
            string dstPath = $"{ResourcesUiDir}/{dstFileName}";
            if (!File.Exists(srcPath))
                return;
            File.Copy(srcPath, dstPath, true);
            AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(dstPath) is TextureImporter imp)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.spriteBorder = border;
                imp.filterMode = FilterMode.Bilinear;
                imp.textureCompression = TextureImporterCompression.Compressed;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
        }

        private static Sprite SavePlankSprite(string fileName, Color[] barkPx, int bw, int bh, int w, int h, int offsetX, float tintAlpha, bool withSeams, int cornerR, int border, int seed)
        {
            var rng = new System.Random(seed);
            var slatEdges = new System.Collections.Generic.List<float> { 0f };
            var slatTones = new System.Collections.Generic.List<float>();
            var slatShiftX = new System.Collections.Generic.List<int>();
            var slatShiftY = new System.Collections.Generic.List<int>();

            float cursor = 0f;
            while (cursor < w)
            {
                cursor += 23f + (float)rng.NextDouble() * 12f;
                slatEdges.Add(cursor);
                slatTones.Add(0.91f + (float)rng.NextDouble() * 0.18f);
                slatShiftX.Add(rng.Next(0, 340));
                slatShiftY.Add(rng.Next(0, 340));
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            Color darkWalnut = new Color(0.11f, 0.07f, 0.04f, 1f);
            Color warmLight = new Color(0.56f, 0.42f, 0.27f, 1f);
            Color frameCol = new Color(0.14f, 0.09f, 0.06f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float wobble = Mathf.Sin(y * 0.11f + seed * 0.7f) * 0.85f + Mathf.Sin(y * 0.27f + seed) * 0.35f;

                for (int x = 0; x < w; x++)
                {
                    float alpha = RoundedRectAlpha(x, y, w, h, cornerR);
                    if (alpha <= 0.001f)
                    {
                        px[y * w + x] = Color.clear;
                        continue;
                    }

                    float wx = x + wobble;
                    int slatIdx = 0;
                    float minSeamDist = 999f;
                    for (int s = 0; s < slatEdges.Count - 1; s++)
                    {
                        if (wx >= slatEdges[s] && wx < slatEdges[s + 1])
                        {
                            slatIdx = s;
                            minSeamDist = Mathf.Min(wx - slatEdges[s], slatEdges[s + 1] - wx);
                            break;
                        }
                    }

                    int sx = slatShiftX[slatIdx];
                    int sy = slatShiftY[slatIdx];
                    int bx = (((x - offsetX + sx) % 340 + 340) % 340) * bw / 340;
                    int by = (((y + sy) % 340 + 340) % 340) * bh / 340;
                    Color bark = barkPx[by * bw + bx];

                    Color c = withSeams
                        ? Color.Lerp(bark, warmLight, 0.32f)
                        : Color.Lerp(bark, darkWalnut, tintAlpha);

                    c *= slatTones[slatIdx];

                    // Hand-carved recessed slat seam
                    if (minSeamDist < 1.8f)
                    {
                        float seam = 1f - Mathf.Clamp01(minSeamDist / 1.8f);
                        c = Color.Lerp(c, new Color(0.05f, 0.03f, 0.02f, 1f), seam * 0.62f);
                    }

                    if (withSeams)
                    {
                        // Warm directional spotlight behind Play label on left, gentle vignette on right
                        float nx = x / (float)(w - 1);
                        float leftGlow = Mathf.Exp(-Mathf.Pow((nx - 0.22f) / 0.34f, 2f)) * 0.14f;
                        c = Color.Lerp(c, new Color(0.95f, 0.80f, 0.62f, 1f), leftGlow);

                        if (Mathf.Abs(x - 181) < 1 || Mathf.Abs(x - 362) < 1)
                            c = Color.Lerp(c, Color.black, 0.30f);
                    }
                    else
                    {
                        if (x < 2 || x >= w - 2 || y < 2 || y >= h - 2)
                            c = Color.Lerp(c, frameCol, 0.85f);
                        else if (y == h - 3)
                            c = Color.Lerp(c, new Color(0.85f, 0.72f, 0.58f, 1f), 0.12f);
                    }

                    // Bottom grounding edge shadow
                    if (y < 6)
                        c = Color.Lerp(c, Color.black, (1f - y / 6f) * (withSeams ? 0.35f : 0.42f));
                    // Subtle top shadow under snow on Play
                    if (withSeams && ny > 0.90f)
                        c = Color.Lerp(c, Color.black, ((ny - 0.90f) / 0.10f) * 0.28f);

                    c.a = alpha;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, new Vector4(border, border, border, border), TextureImporterCompression.Compressed);
        }

        private static float RoundedRectAlpha(float x, float y, int w, int h, float r)
        {
            float cx = x < r ? r : (x >= w - r ? w - r - 1f : x);
            float cy = y < r ? r : (y >= h - r ? h - r - 1f : y);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - r;
            return Mathf.Clamp01(0.5f - d);
        }

        private static float EvalSpline(float[] knots, float u)
        {
            float scaled = Mathf.Clamp01(u) * (knots.Length - 1);
            int i0 = Mathf.Clamp((int)scaled, 0, knots.Length - 2);
            float t = scaled - i0;
            float smooth = t * t * (3f - 2f * t);
            return Mathf.Lerp(knots[i0], knots[i0 + 1], smooth);
        }

        private static Sprite SaveSnowCapSprite(string fileName)
        {
            const int w = 600, h = 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            Color c0 = Color.white;
            Color c1 = new Color32(0xEF, 0xF4, 0xFC, 255);
            Color c2 = new Color32(0xC8, 0xD7, 0xF2, 255);
            Color c3 = new Color32(0x9B, 0xB0, 0xD8, 255);

            // Hand-authored asymmetrical snow mounds & irregular overhanging scalloped drips
            float[] topKnots = { 26f, 41f, 44f, 40f, 43f, 42f, 38f, 43f, 41f, 44f, 42f, 40f, 43f, 39f, 25f };
            float[] botKnots = { 17f, 12f, 18f, 9f, 17f, 13f, 6f, 16f, 11f, 18f, 8f, 15f, 11f, 17f, 12f, 7f, 16f, 13f, 18f };

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float endTaper = Mathf.Clamp01(Mathf.Min(u / 0.035f, (1f - u) / 0.035f));
                float microNoise = Mathf.Sin(u * 47f) * 0.9f + Mathf.Cos(u * 83f + 1.1f) * 0.5f;
                float topY = EvalSpline(topKnots, u) + microNoise - (1f - endTaper) * 10f;
                float botY = EvalSpline(botKnots, u) + Mathf.Sin(u * 61f + 0.4f) * 0.8f + (1f - endTaper) * 6f;

                for (int y = 0; y < h; y++)
                {
                    float dTop = topY - y;
                    float dBot = y - botY;
                    float edgeDist = Mathf.Min(dTop, dBot);
                    float a = Mathf.Clamp01(edgeDist / 1.5f);

                    if (a > 0.001f)
                    {
                        float v = 1f - Mathf.Clamp01((y - botY) / Mathf.Max(1f, topY - botY));
                        Color col = v < 0.42f
                            ? Color.Lerp(c0, c1, v / 0.42f)
                            : (v < 0.76f ? Color.Lerp(c1, c2, (v - 0.42f) / 0.34f) : Color.Lerp(c2, c3, (v - 0.76f) / 0.24f));
                        col.a = a;
                        px[y * w + x] = col;
                    }
                    else
                    {
                        px[y * w + x] = Color.clear;
                    }
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, Vector4.zero, TextureImporterCompression.Uncompressed);
        }

        private static Sprite SaveLightWireSprite(string fileName)
        {
            const int w = 181, h = 33;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;

            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float wireY = (h - 2f) - Mathf.Sin(u * Mathf.PI) * 15f;
                for (int y = 0; y < h; y++)
                {
                    float d = Mathf.Abs(y - wireY);
                    if (d <= 2.2f)
                        px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (d - 1.2f)));
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, Vector4.zero, TextureImporterCompression.Uncompressed);
        }

        private static Sprite SaveBulbSprite(string fileName)
        {
            const int s = 28;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color[] px = new Color[s * s];
            Vector2 center = new Vector2(13.5f, 13.5f);
            Vector2 specCenter = new Vector2(10.5f, 16.5f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center);
                    float a = Mathf.Clamp01(1f - (d - 9.5f) / 2.2f);
                    if (d <= 11.7f && a > 0.001f)
                    {
                        float rimDark = Mathf.Lerp(1f, 0.76f, Mathf.Clamp01(d / 10.5f));
                        float spec = Mathf.Exp(-Mathf.Pow(Vector2.Distance(new Vector2(x, y), specCenter) / 3.0f, 2f)) * 0.45f;
                        float rgb = Mathf.Clamp01(rimDark + spec);
                        px[y * s + x] = new Color(rgb, rgb, rgb, a);
                    }
                    else
                    {
                        px[y * s + x] = Color.clear;
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, Vector4.zero, TextureImporterCompression.Uncompressed);
        }

        private static Sprite SaveSupersampledIcon(string fileName, int size, System.Func<float, float, bool> insideFn)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                    {
                        float py = y + (sy + 0.5f) * 0.25f;
                        for (int sx = 0; sx < 4; sx++)
                        {
                            float pxSub = x + (sx + 0.5f) * 0.25f;
                            if (insideFn(pxSub, py))
                                hits++;
                        }
                    }
                    px[y * size + x] = hits > 0 ? new Color(1f, 1f, 1f, hits / 16f) : Color.clear;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, Vector4.zero, TextureImporterCompression.Uncompressed);
        }

        private static Sprite SaveIconPlay(string fileName)
        {
            return SaveSupersampledIcon(fileName, 68, (x, y) =>
            {
                float ny = Mathf.Abs(y - 33.5f) / 24.5f;
                float nx = (x - 14f) / 41f;
                return nx >= 0f && nx <= 1f && ny <= (1f - nx);
            });
        }

        private static Sprite SaveIconSettings(string fileName)
        {
            Vector2 c = new Vector2(31.5f, 31.5f);
            return SaveSupersampledIcon(fileName, 64, (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - c;
                float d = p.magnitude;
                float a = Mathf.Atan2(p.y, p.x);
                float wave = Mathf.Cos(a * 8f);
                float tooth = 20.5f + Mathf.Clamp01((wave + 0.15f) / 0.55f) * 5.8f;
                return d <= tooth && d >= 9.2f;
            });
        }

        private static Sprite SaveIconCredits(string fileName)
        {
            return SaveSupersampledIcon(fileName, 64, (x, y) =>
            {
                float dx = Mathf.Abs(x - 31.5f);
                bool trunk = dx <= 4.2f && y >= 7f && y <= 20f;
                bool lowerTier = y >= 17f && y <= 40f && dx <= (40f - y) * 1.05f;
                bool upperTier = y >= 32f && y <= 57f && dx <= (57f - y) * 0.85f;
                return trunk || lowerTier || upperTier;
            });
        }

        private static Sprite SaveIconQuit(string fileName)
        {
            return SaveSupersampledIcon(fileName, 64, (x, y) =>
            {
                bool topBar = x >= 32f && x <= 51f && y >= 49f && y <= 53.5f;
                bool botBar = x >= 32f && x <= 51f && y >= 10.5f && y <= 15f;
                bool rightBar = x >= 46.5f && x <= 51f && y >= 10.5f && y <= 53.5f;
                bool shaft = x >= 11f && x <= 34f && Mathf.Abs(y - 32f) <= 2.6f;
                bool head = x >= 27f && x <= 40.5f && Mathf.Abs(y - 32f) <= (40.5f - x) * 0.95f;
                return topBar || botBar || rightBar || shaft || head;
            });
        }

        private static Sprite SaveFocusOutlineSprite(string fileName)
        {
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = (x < 2 || x >= w - 2 || y < 2 || y >= h - 2) ? Color.white : Color.clear;
            tex.SetPixels(px);
            tex.Apply();
            return WriteAndImportSprite(fileName, tex, new Vector4(4, 4, 4, 4), TextureImporterCompression.Uncompressed);
        }

        private static bool InsideRoundedRect(int x, int y, int w, int h, int r)
        {
            int cx = x < r ? r : (x >= w - r ? w - r - 1 : x);
            int cy = y < r ? r : (y >= h - r ? h - r - 1 : y);
            int dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        private static Sprite WriteAndImportSprite(string fileName, Texture2D tex, Vector4 border, TextureImporterCompression comp)
        {
            string path = $"{OutDir}/{fileName}";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 100f;
                imp.spriteBorder = border;
                imp.filterMode = FilterMode.Bilinear;
                imp.textureCompression = comp;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
