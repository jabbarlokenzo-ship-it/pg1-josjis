using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/MainMenu.unity with the user's dungeon door background,
    /// Ghostly Shortcut title, PLAY / SETTINGS / CREDIT / KELUAR buttons, and Build Settings wiring.
    /// </summary>
    [InitializeOnLoad]
    public static class MainMenuBuilder
    {
        private const string BackgroundAssetPath = "Assets/asset/UI/MainMenu_Background.jpg";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        static MainMenuBuilder()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += TryAutoBuild;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += TryAutoBuild;
            };
        }

        private static void TryAutoBuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (File.Exists(BackgroundAssetPath) && NeedsMainMenuBuild())
                BuildMainMenu();
        }

        private static bool NeedsMainMenuBuild()
        {
            if (!File.Exists(MainMenuScenePath)) return true;
            string content = File.ReadAllText(MainMenuScenePath);
            return !content.Contains("MainMenu_Canvas")
                || !content.Contains("SettingsPanel")
                || !content.Contains("CreditPanel")
                || content.Contains("CatacombsScene");
        }

        [MenuItem("Tools/RF Catacombs/Build Main Menu")]
        public static void BuildMainMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before building the Main Menu scene.");
                return;
            }

            try
            {
                EnsureFolder("Assets/Scenes");
                Sprite bgSprite = ConfigureBackgroundSprite();

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                // Camera
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camGo.transform.position = new Vector3(0f, 0f, -10f);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.03f, 0.025f, 0.045f, 1f);
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();

                // EventSystem (New Input System UI module)
                var eventSysGo = new GameObject("EventSystem");
                eventSysGo.AddComponent<EventSystem>();
                eventSysGo.AddComponent<InputSystemUIInputModule>();

                // Canvas
                var canvasGo = new GameObject("MainMenu_Canvas");
                var canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 0;

                var scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                canvasGo.AddComponent<GraphicRaycaster>();

                Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

                // 1. Background Image (EnvelopeParent keeps aspect ratio without stretching)
                var bgGo = CreateUIObject("BackgroundImage", canvasGo.transform);
                StretchFull(bgGo);
                var bgImg = bgGo.AddComponent<Image>();
                bgImg.sprite = bgSprite;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
                var fitter = bgGo.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = bgSprite != null && bgSprite.rect.height > 0f
                    ? bgSprite.rect.width / bgSprite.rect.height
                    : 1024f / 682f;

                // 2. Subtle Dark Vignette Overlay for text legibility
                var overlayGo = CreateUIObject("DarkOverlay", canvasGo.transform);
                StretchFull(overlayGo);
                var overlayImg = overlayGo.AddComponent<Image>();
                overlayImg.color = new Color(0.03f, 0.025f, 0.05f, 0.32f);
                overlayImg.raycastTarget = false;

                // 3. Title Header (Top-Center)
                var titlePanel = CreateUIObject("TitleGroup", canvasGo.transform);
                var titleRt = titlePanel.GetComponent<RectTransform>();
                titleRt.anchorMin = new Vector2(0.5f, 1f);
                titleRt.anchorMax = new Vector2(0.5f, 1f);
                titleRt.pivot = new Vector2(0.5f, 1f);
                titleRt.anchoredPosition = new Vector2(0f, -64f);
                titleRt.sizeDelta = new Vector2(1100f, 180f);

                var titleText = CreateText("TitleText", titlePanel.transform, uiFont, "GHOSTLY SHORTCUT", 78, FontStyle.Bold,
                    new Color(0.96f, 0.84f, 0.56f, 1f), TextAnchor.MiddleCenter);
                var tRt = titleText.rectTransform;
                tRt.anchorMin = new Vector2(0f, 0.42f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                AddTextOutlineAndShadow(titleText.gameObject, new Color(0.08f, 0.05f, 0.03f, 0.95f), new Vector2(2f, -2f));

                var subText = CreateText("SubtitleText", titlePanel.transform, uiFont, "Mati untuk Melewati Rintangan", 30, FontStyle.Italic,
                    new Color(0.45f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
                var sRt = subText.rectTransform;
                sRt.anchorMin = new Vector2(0f, 0f);
                sRt.anchorMax = new Vector2(1f, 0.42f);
                sRt.offsetMin = Vector2.zero;
                sRt.offsetMax = Vector2.zero;
                AddTextOutlineAndShadow(subText.gameObject, new Color(0.02f, 0.08f, 0.12f, 0.95f), new Vector2(1.5f, -1.5f));

                // 4. Menu Button Stack (PLAY, SETTINGS, CREDIT, KELUAR)
                var menuPanel = CreateUIObject("MenuButtons", canvasGo.transform);
                var menuRt = menuPanel.GetComponent<RectTransform>();
                menuRt.anchorMin = new Vector2(0.5f, 0f);
                menuRt.anchorMax = new Vector2(0.5f, 0f);
                menuRt.pivot = new Vector2(0.5f, 0f);
                menuRt.anchoredPosition = new Vector2(0f, 58f);
                menuRt.sizeDelta = new Vector2(400f, 300f);

                var vlg = menuPanel.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 14f;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var playBtn = CreateMenuButton("PlayButton", menuPanel.transform, uiFont, "PLAY",
                    new Color(0.14f, 0.10f, 0.09f, 0.92f),
                    new Color(0.28f, 0.19f, 0.14f, 0.96f),
                    new Color(0.80f, 0.62f, 0.30f, 1f),
                    new Color(0.98f, 0.90f, 0.64f, 1f), 62f);

                var settingsBtn = CreateMenuButton("SettingsButton", menuPanel.transform, uiFont, "SETTINGS",
                    new Color(0.10f, 0.11f, 0.14f, 0.92f),
                    new Color(0.18f, 0.21f, 0.27f, 0.96f),
                    new Color(0.65f, 0.66f, 0.72f, 1f),
                    new Color(0.92f, 0.92f, 0.94f, 1f), 62f);

                var creditBtn = CreateMenuButton("CreditButton", menuPanel.transform, uiFont, "CREDIT",
                    new Color(0.08f, 0.11f, 0.14f, 0.92f),
                    new Color(0.14f, 0.22f, 0.28f, 0.96f),
                    new Color(0.32f, 0.74f, 0.84f, 1f),
                    new Color(0.75f, 0.94f, 1f, 1f), 62f);

                var quitBtn = CreateMenuButton("QuitButton", menuPanel.transform, uiFont, "KELUAR",
                    new Color(0.12f, 0.09f, 0.10f, 0.92f),
                    new Color(0.24f, 0.13f, 0.14f, 0.96f),
                    new Color(0.62f, 0.34f, 0.30f, 1f),
                    new Color(0.92f, 0.76f, 0.72f, 1f), 62f);

                // 5. Settings Modal Panel
                var settingsPanel = BuildModalBackdrop("SettingsPanel", canvasGo.transform, new Vector2(760f, 440f),
                    new Color(0.65f, 0.66f, 0.72f, 1f), out var settingsCard);

                var sTitle = CreateText("SettingsTitle", settingsCard.transform, uiFont, "SETTINGS", 40, FontStyle.Bold,
                    new Color(0.96f, 0.84f, 0.56f, 1f), TextAnchor.MiddleCenter);
                AnchorTop(sTitle.rectTransform, -30f, 60f);

                // Master Volume Row
                var volLabel = CreateText("VolumeLabel", settingsCard.transform, uiFont, "Master Volume", 26, FontStyle.Bold,
                    new Color(0.92f, 0.91f, 0.88f, 1f), TextAnchor.MiddleLeft);
                var vlRt = volLabel.rectTransform;
                vlRt.anchorMin = new Vector2(0f, 1f);
                vlRt.anchorMax = new Vector2(0f, 1f);
                vlRt.pivot = new Vector2(0f, 0.5f);
                vlRt.anchoredPosition = new Vector2(64f, -150f);
                vlRt.sizeDelta = new Vector2(240f, 44f);

                var volumeSlider = CreateSlider("VolumeSlider", settingsCard.transform, new Vector2(130f, -150f), new Vector2(340f, 30f));

                // Fullscreen Row
                var fsLabel = CreateText("FullscreenLabel", settingsCard.transform, uiFont, "Fullscreen", 26, FontStyle.Bold,
                    new Color(0.92f, 0.91f, 0.88f, 1f), TextAnchor.MiddleLeft);
                var flRt = fsLabel.rectTransform;
                flRt.anchorMin = new Vector2(0f, 1f);
                flRt.anchorMax = new Vector2(0f, 1f);
                flRt.pivot = new Vector2(0f, 0.5f);
                flRt.anchoredPosition = new Vector2(64f, -230f);
                flRt.sizeDelta = new Vector2(240f, 44f);

                var fullscreenToggle = CreateToggle("FullscreenToggle", settingsCard.transform, new Vector2(-10f, -230f));

                var closeSettingsBtn = CreateMenuButton("CloseSettingsButton", settingsCard.transform, uiFont, "CLOSE",
                    new Color(0.14f, 0.10f, 0.09f, 0.95f),
                    new Color(0.28f, 0.19f, 0.14f, 1f),
                    new Color(0.80f, 0.62f, 0.30f, 1f),
                    new Color(0.98f, 0.90f, 0.64f, 1f), 60f);
                AnchorBottomCenter(closeSettingsBtn.GetComponent<RectTransform>(), 32f, new Vector2(260f, 60f));

                // 6. Credit Modal Panel
                var creditPanel = BuildModalBackdrop("CreditPanel", canvasGo.transform, new Vector2(840f, 480f),
                    new Color(0.32f, 0.74f, 0.84f, 1f), out var creditCard);

                var cTitle = CreateText("CreditTitle", creditCard.transform, uiFont, "CREDIT", 40, FontStyle.Bold,
                    new Color(0.45f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
                AnchorTop(cTitle.rectTransform, -30f, 60f);

                string credits =
                    "GHOSTLY SHORTCUT\n" +
                    "Mati untuk Melewati Rintangan\n\n" +
                    "• Environment & Tileset Art:\n" +
                    "  Rogue Fantasy Catacombs (RF_Catacombs_v1.0) by Szadi art\n\n" +
                    "• Engine & Pipeline:\n" +
                    "  Unity 6 (URP 2D)";

                var cBody = CreateText("CreditBody", creditCard.transform, uiFont, credits, 25, FontStyle.Normal,
                    new Color(0.90f, 0.89f, 0.86f, 1f), TextAnchor.MiddleCenter);
                var cbRt = cBody.rectTransform;
                cbRt.anchorMin = Vector2.zero;
                cbRt.anchorMax = Vector2.one;
                cbRt.offsetMin = new Vector2(48f, 110f);
                cbRt.offsetMax = new Vector2(-48f, -100f);

                var closeCreditBtn = CreateMenuButton("CloseCreditButton", creditCard.transform, uiFont, "CLOSE",
                    new Color(0.08f, 0.11f, 0.14f, 0.95f),
                    new Color(0.14f, 0.22f, 0.28f, 1f),
                    new Color(0.32f, 0.74f, 0.84f, 1f),
                    new Color(0.75f, 0.94f, 1f, 1f), 60f);
                AnchorBottomCenter(closeCreditBtn.GetComponent<RectTransform>(), 32f, new Vector2(260f, 60f));

                // 7. Wire MainMenuController on Canvas
                var ctrl = canvasGo.AddComponent<MainMenuController>();
                var so = new SerializedObject(ctrl);
                so.FindProperty("gameSceneName").stringValue = "Gameplay";
                so.FindProperty("playButton").objectReferenceValue = playBtn;
                so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
                so.FindProperty("creditButton").objectReferenceValue = creditBtn;
                so.FindProperty("quitButton").objectReferenceValue = quitBtn;
                so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
                so.FindProperty("closeSettingsButton").objectReferenceValue = closeSettingsBtn;
                so.FindProperty("volumeSlider").objectReferenceValue = volumeSlider;
                so.FindProperty("fullscreenToggle").objectReferenceValue = fullscreenToggle;
                so.FindProperty("creditPanel").objectReferenceValue = creditPanel;
                so.FindProperty("closeCreditButton").objectReferenceValue = closeCreditBtn;
                so.ApplyModifiedPropertiesWithoutUndo();

                settingsPanel.SetActive(false);
                creditPanel.SetActive(false);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, MainMenuScenePath);
                RegisterBuildSettingsScenes();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[RF Catacombs] Main Menu built cleanly -> " + MainMenuScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Main Menu build failed: " + ex);
                throw;
            }
        }

        private static GameObject BuildModalBackdrop(string name, Transform parent, Vector2 cardSize, Color borderColor, out GameObject cardGo)
        {
            var backdrop = CreateUIObject(name, parent);
            StretchFull(backdrop);
            var backdropImg = backdrop.AddComponent<Image>();
            backdropImg.color = new Color(0.02f, 0.02f, 0.04f, 0.78f);

            cardGo = CreateUIObject("ModalCard", backdrop.transform);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = cardSize;
            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0.07f, 0.06f, 0.09f, 0.97f);
            var outline = cardGo.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(3f, -3f);
            return backdrop;
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 posFromTopCenter, Vector2 size)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = posFromTopCenter;
            rt.sizeDelta = size;

            var bg = CreateUIObject("Background", go.transform);
            StretchFull(bg);
            bg.AddComponent<Image>().color = new Color(0.16f, 0.14f, 0.18f, 1f);

            var fillArea = CreateUIObject("Fill Area", go.transform);
            StretchFull(fillArea);
            var fill = CreateUIObject("Fill", fillArea.transform);
            StretchFull(fill);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.80f, 0.62f, 0.30f, 1f);

            var handleArea = CreateUIObject("Handle Slide Area", go.transform);
            StretchFull(handleArea);
            var handle = CreateUIObject("Handle", handleArea.transform);
            var hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(22f, 38f);
            var handleImg = handle.AddComponent<Image>();
            handleImg.color = new Color(0.98f, 0.90f, 0.64f, 1f);

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            return slider;
        }

        private static Toggle CreateToggle(string name, Transform parent, Vector2 posFromTopCenter)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = posFromTopCenter;
            rt.sizeDelta = new Vector2(40f, 40f);

            var bg = CreateUIObject("Background", go.transform);
            StretchFull(bg);
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = new Color(0.16f, 0.14f, 0.18f, 1f);
            var bgOutline = bg.AddComponent<Outline>();
            bgOutline.effectColor = new Color(0.80f, 0.62f, 0.30f, 1f);
            bgOutline.effectDistance = new Vector2(2f, -2f);

            var check = CreateUIObject("Checkmark", bg.transform);
            var cRt = check.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.18f, 0.18f);
            cRt.anchorMax = new Vector2(0.82f, 0.82f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            var checkImg = check.AddComponent<Image>();
            checkImg.color = new Color(0.45f, 0.92f, 1f, 1f);

            var toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = bgImg;
            toggle.graphic = checkImg;
            toggle.isOn = true;
            return toggle;
        }

        private static void AnchorTop(RectTransform rt, float y, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(0f, height);
        }

        private static void AnchorBottomCenter(RectTransform rt, float y, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = size;
        }

        private static Sprite ConfigureBackgroundSprite()
        {
            var importer = AssetImporter.GetAtPath(BackgroundAssetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing Main Menu background at " + BackgroundAssetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundAssetPath);
        }

        private static void RegisterBuildSettingsScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(MainMenuScenePath))
                scenes.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));
            if (File.Exists(GameplayScenePath))
                scenes.Add(new EditorBuildSettingsScene(GameplayScenePath, true));
            if (File.Exists(SampleScenePath))
                scenes.Add(new EditorBuildSettingsScene(SampleScenePath, false));

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            var parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            var name = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Text CreateText(string name, Transform parent, Font font, string content, int size, FontStyle style, Color color, TextAnchor align)
        {
            var go = CreateUIObject(name, parent);
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static void AddTextOutlineAndShadow(GameObject go, Color color, Vector2 distance)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(distance.x * 1.5f, distance.y * 1.5f);
        }

        private static Button CreateMenuButton(string name, Transform parent, Font font, string label,
            Color normalBg, Color highlightBg, Color borderCol, Color labelCol, float height)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(400f, height);

            var img = go.AddComponent<Image>();
            img.color = Color.white;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderCol;
            outline.effectDistance = new Vector2(2f, -2f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = normalBg;
            colors.highlightedColor = highlightBg;
            colors.selectedColor = highlightBg;
            colors.pressedColor = borderCol * 0.7f;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            var txt = CreateText("Label", go.transform, font, label, 26, FontStyle.Bold, labelCol, TextAnchor.MiddleCenter);
            StretchFull(txt.gameObject);
            AddTextOutlineAndShadow(txt.gameObject, new Color(0f, 0f, 0f, 0.9f), new Vector2(1.5f, -1.5f));

            return btn;
        }
    }
}
