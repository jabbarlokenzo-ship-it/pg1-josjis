using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/MainMenu.unity with the user's dungeon door background,
    /// BLEED TO ASCEND title logo, custom PLAY / SETTING / CREDIT / EXIT buttons, and Build Settings wiring.
    /// </summary>
    [InitializeOnLoad]
    public static class MainMenuBuilder
    {
        private const string BackgroundAssetPath = "Assets/asset/UI/MainMenu_Background.jpg";
        private const string PlayButtonAssetPath = "Assets/asset/UI/Btn_Play.png";
        private const string HowToPlayButtonAssetPath = "Assets/asset/UI/Btn_HowToPlay.png";
        private const string SettingButtonAssetPath = "Assets/asset/UI/Btn_Setting.png";
        private const string CreditButtonAssetPath = "Assets/asset/UI/Btn_Credit.png";
        private const string ExitButtonAssetPath = "Assets/asset/UI/Btn_Exit.png";
        private const string TitleLogoAssetPath = "Assets/asset/UI/Title_BleedToAscend.png";
        private const string MainMenuMusicAssetPath = "Assets/asset/Audio/MainMenu_BGM.mp3";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string Gameplay2ScenePath = "Assets/Scenes/Gameplay2.unity";
        private const string Gameplay3ScenePath = "Assets/Scenes/Gameplay3.unity";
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
            else if (NeedsBuildSettingsUpdate())
                RegisterBuildSettingsScenes();
        }

        private static bool NeedsBuildSettingsUpdate()
        {
            string[] required = { MainMenuScenePath, GameplayScenePath, Gameplay2ScenePath, Gameplay3ScenePath };
            var existing = EditorBuildSettings.scenes;
            foreach (string path in required)
            {
                if (!File.Exists(path)) continue;
                bool foundEnabled = false;
                foreach (var s in existing)
                {
                    if (s.path == path && s.enabled)
                    {
                        foundEnabled = true;
                        break;
                    }
                }
                if (!foundEnabled)
                    return true;
            }
            return false;
        }

        private static bool NeedsMainMenuBuild()
        {
            if (!File.Exists(MainMenuScenePath)) return true;
            string content = File.ReadAllText(MainMenuScenePath);
            return !content.Contains("MainMenu_Canvas")
                || !content.Contains("HowToPlayButton")
                || !content.Contains("HowToPlayPanel")
                || !content.Contains("SettingsPanel")
                || !content.Contains("CreditPanel")
                || !content.Contains("craftpix.net/freebies/free-swordsman")
                || !content.Contains("MSya2Bbs2ompmqnps")
                || !content.Contains("TitleLogo")
                || !content.Contains("BLEED TO ASCEND")
                || content.Contains("SubtitleText")
                || !content.Contains("MainMenuMusic")
                || content.Contains("CatacombsScene")
                || !HasAssetInScene(content, PlayButtonAssetPath)
                || !HasAssetInScene(content, HowToPlayButtonAssetPath)
                || !HasAssetInScene(content, SettingButtonAssetPath)
                || !HasAssetInScene(content, CreditButtonAssetPath)
                || !HasAssetInScene(content, ExitButtonAssetPath)
                || !HasAssetInScene(content, TitleLogoAssetPath)
                || !HasAssetInScene(content, MainMenuMusicAssetPath);
        }

        private static bool HasAssetInScene(string sceneContent, string assetPath)
        {
            if (!File.Exists(assetPath)) return true;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return !string.IsNullOrEmpty(guid) && sceneContent.Contains(guid);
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
                Sprite bgSprite = ConfigureUISprite(BackgroundAssetPath);
                Sprite titleLogoSprite = File.Exists(TitleLogoAssetPath)
                    ? ConfigureSlicedUISprite(TitleLogoAssetPath, "Title_BleedToAscend", new Rect(16f, 38f, 303f, 80f))
                    : null;
                Sprite playBtnSprite = File.Exists(PlayButtonAssetPath)
                    ? ConfigureSlicedUISprite(PlayButtonAssetPath, "Btn_Play_Tight", new Rect(1f, 27f, 448f, 134f))
                    : null;
                Sprite howToPlayBtnSprite = File.Exists(HowToPlayButtonAssetPath)
                    ? ConfigureSlicedUISprite(HowToPlayButtonAssetPath, "Btn_HowToPlay_Tight", new Rect(1f, 27f, 448f, 134f))
                    : null;
                Sprite settingBtnSprite = File.Exists(SettingButtonAssetPath)
                    ? ConfigureSlicedUISprite(SettingButtonAssetPath, "Btn_Setting_Tight", new Rect(1f, 59f, 448f, 134f))
                    : null;
                Sprite creditBtnSprite = File.Exists(CreditButtonAssetPath)
                    ? ConfigureSlicedUISprite(CreditButtonAssetPath, "Btn_Credit_Tight", new Rect(1f, 27f, 448f, 134f))
                    : null;
                Sprite exitBtnSprite = File.Exists(ExitButtonAssetPath)
                    ? ConfigureSlicedUISprite(ExitButtonAssetPath, "Btn_Exit_Tight", new Rect(1f, 27f, 448f, 134f))
                    : null;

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
                titleRt.anchoredPosition = new Vector2(0f, -48f);
                titleRt.sizeDelta = new Vector2(760f, 180f);

                if (titleLogoSprite != null)
                {
                    var logoGo = CreateUIObject("TitleLogo", titlePanel.transform);
                    var logoRt = logoGo.GetComponent<RectTransform>();
                    logoRt.anchorMin = Vector2.zero;
                    logoRt.anchorMax = Vector2.one;
                    logoRt.offsetMin = Vector2.zero;
                    logoRt.offsetMax = Vector2.zero;

                    var logoImg = logoGo.AddComponent<Image>();
                    logoImg.sprite = titleLogoSprite;
                    logoImg.preserveAspect = true;
                    logoImg.raycastTarget = false;
                    logoImg.color = Color.white;

                    var logoShadow = logoGo.AddComponent<Shadow>();
                    logoShadow.effectColor = new Color(0.05f, 0.03f, 0.02f, 0.90f);
                    logoShadow.effectDistance = new Vector2(3f, -3f);
                }
                else
                {
                    var titleText = CreateText("TitleText", titlePanel.transform, uiFont, "BLEED TO ASCEND", 74, FontStyle.Bold,
                        new Color(0.96f, 0.84f, 0.56f, 1f), TextAnchor.MiddleCenter);
                    var tRt = titleText.rectTransform;
                    tRt.anchorMin = Vector2.zero;
                    tRt.anchorMax = Vector2.one;
                    tRt.offsetMin = Vector2.zero;
                    tRt.offsetMax = Vector2.zero;
                    AddTextOutlineAndShadow(titleText.gameObject, new Color(0.08f, 0.05f, 0.03f, 0.95f), new Vector2(2f, -2f));
                }

                // 4. Menu Button Stack (PLAY, HOW TO PLAY, SETTING, CREDIT, EXIT)
                var menuPanel = CreateUIObject("MenuButtons", canvasGo.transform);
                var menuRt = menuPanel.GetComponent<RectTransform>();
                menuRt.anchorMin = new Vector2(0.5f, 0f);
                menuRt.anchorMax = new Vector2(0.5f, 0f);
                menuRt.pivot = new Vector2(0.5f, 0f);
                menuRt.anchoredPosition = new Vector2(0f, 22f);
                menuRt.sizeDelta = new Vector2(310f, 444f);

                var vlg = menuPanel.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 6f;
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var playBtn = playBtnSprite != null
                    ? CreateSpriteButton("PlayButton", menuPanel.transform, playBtnSprite, 84f)
                    : CreateMenuButton("PlayButton", menuPanel.transform, uiFont, "PLAY",
                        new Color(0.14f, 0.10f, 0.09f, 0.92f),
                        new Color(0.28f, 0.19f, 0.14f, 0.96f),
                        new Color(0.80f, 0.62f, 0.30f, 1f),
                        new Color(0.98f, 0.90f, 0.64f, 1f), 58f);

                var howToPlayBtn = howToPlayBtnSprite != null
                    ? CreateSpriteButton("HowToPlayButton", menuPanel.transform, howToPlayBtnSprite, 84f)
                    : CreateMenuButton("HowToPlayButton", menuPanel.transform, uiFont, "HOW TO PLAY",
                        new Color(0.14f, 0.10f, 0.09f, 0.92f),
                        new Color(0.28f, 0.19f, 0.14f, 0.96f),
                        new Color(0.84f, 0.66f, 0.32f, 1f),
                        new Color(0.98f, 0.90f, 0.64f, 1f), 58f);

                var settingsBtn = settingBtnSprite != null
                    ? CreateSpriteButton("SettingsButton", menuPanel.transform, settingBtnSprite, 84f)
                    : CreateMenuButton("SettingsButton", menuPanel.transform, uiFont, "SETTING",
                        new Color(0.10f, 0.11f, 0.14f, 0.92f),
                        new Color(0.18f, 0.21f, 0.27f, 0.96f),
                        new Color(0.65f, 0.66f, 0.72f, 1f),
                        new Color(0.92f, 0.92f, 0.94f, 1f), 58f);

                var creditBtn = creditBtnSprite != null
                    ? CreateSpriteButton("CreditButton", menuPanel.transform, creditBtnSprite, 84f)
                    : CreateMenuButton("CreditButton", menuPanel.transform, uiFont, "CREDIT",
                        new Color(0.08f, 0.11f, 0.14f, 0.92f),
                        new Color(0.14f, 0.22f, 0.28f, 0.96f),
                        new Color(0.32f, 0.74f, 0.84f, 1f),
                        new Color(0.75f, 0.94f, 1f, 1f), 58f);

                var quitBtn = exitBtnSprite != null
                    ? CreateSpriteButton("QuitButton", menuPanel.transform, exitBtnSprite, 84f)
                    : CreateMenuButton("QuitButton", menuPanel.transform, uiFont, "EXIT",
                        new Color(0.12f, 0.09f, 0.10f, 0.92f),
                        new Color(0.24f, 0.13f, 0.14f, 0.96f),
                        new Color(0.62f, 0.34f, 0.30f, 1f),
                        new Color(0.92f, 0.76f, 0.72f, 1f), 58f);

                // 5. How To Play Modal Panel
                var howToPlayPanel = BuildHowToPlayModal(canvasGo.transform, uiFont, out Button closeHowToPlayBtn);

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
                var creditPanel = BuildCreditModal(canvasGo.transform, uiFont, out Button closeCreditBtn);

                // 7. Wire MainMenuController on Canvas
                var ctrl = canvasGo.AddComponent<MainMenuController>();
                var so = new SerializedObject(ctrl);
                so.FindProperty("gameSceneName").stringValue = "Gameplay";
                so.FindProperty("playButton").objectReferenceValue = playBtn;
                so.FindProperty("howToPlayButton").objectReferenceValue = howToPlayBtn;
                so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
                so.FindProperty("creditButton").objectReferenceValue = creditBtn;
                so.FindProperty("quitButton").objectReferenceValue = quitBtn;
                so.FindProperty("howToPlayPanel").objectReferenceValue = howToPlayPanel;
                so.FindProperty("closeHowToPlayButton").objectReferenceValue = closeHowToPlayBtn;
                so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
                so.FindProperty("closeSettingsButton").objectReferenceValue = closeSettingsBtn;
                so.FindProperty("volumeSlider").objectReferenceValue = volumeSlider;
                so.FindProperty("fullscreenToggle").objectReferenceValue = fullscreenToggle;
                so.FindProperty("creditPanel").objectReferenceValue = creditPanel;
                so.FindProperty("closeCreditButton").objectReferenceValue = closeCreditBtn;
                so.ApplyModifiedPropertiesWithoutUndo();

                howToPlayPanel.SetActive(false);
                settingsPanel.SetActive(false);
                creditPanel.SetActive(false);

                // 8. Main Menu Background Music
                if (File.Exists(MainMenuMusicAssetPath))
                    AudioBuilder.CreateMusicObject("MainMenuMusic", MainMenuMusicAssetPath, 0.65f);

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

        private static GameObject BuildCreditModal(Transform parent, Font uiFont, out Button closeBtn)
        {
            Color cyanAccent = new Color(0.32f, 0.74f, 0.84f, 1f);
            var panel = BuildModalBackdrop("CreditPanel", parent, new Vector2(1080f, 700f), cyanAccent, out GameObject cardGo);

            var innerFrame = CreateUIObject("InnerFrame", cardGo.transform);
            var innerRt = innerFrame.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(10f, 10f);
            innerRt.offsetMax = new Vector2(-10f, -10f);
            var innerImg = innerFrame.AddComponent<Image>();
            innerImg.color = new Color(0f, 0f, 0f, 0f);
            innerImg.raycastTarget = false;
            var innerOutline = innerFrame.AddComponent<Outline>();
            innerOutline.effectColor = new Color(0.32f, 0.74f, 0.84f, 0.28f);
            innerOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var headerBand = CreateUIObject("CreditHeaderBand", cardGo.transform);
            var hbRt = headerBand.GetComponent<RectTransform>();
            hbRt.anchorMin = new Vector2(0f, 1f);
            hbRt.anchorMax = new Vector2(1f, 1f);
            hbRt.pivot = new Vector2(0.5f, 1f);
            hbRt.anchoredPosition = new Vector2(0f, -12f);
            hbRt.sizeDelta = new Vector2(-24f, 92f);
            var hbImg = headerBand.AddComponent<Image>();
            hbImg.color = new Color(0.045f, 0.045f, 0.07f, 0.95f);
            hbImg.raycastTarget = false;

            var cTitle = CreateText("CreditTitle", headerBand.transform, uiFont, "CREDIT", 38, FontStyle.Bold,
                new Color(0.45f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
            AnchorTop(cTitle.rectTransform, -8f, 46f);
            AddTextOutlineAndShadow(cTitle.gameObject, new Color(0f, 0f, 0f, 0.9f), new Vector2(1.5f, -1.5f));

            var cSub = CreateText("CreditSubtitle", headerBand.transform, uiFont,
                "Terima kasih kepada asset asset berikut:", 20, FontStyle.Bold,
                new Color(0.86f, 0.90f, 0.92f, 1f), TextAnchor.MiddleCenter);
            AnchorTop(cSub.rectTransform, -56f, 30f);

            var divider = CreateUIObject("CreditHeaderDivider", cardGo.transform);
            var divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.05f, 1f);
            divRt.anchorMax = new Vector2(0.95f, 1f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.anchoredPosition = new Vector2(0f, -108f);
            divRt.sizeDelta = new Vector2(0f, 2f);
            var divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.32f, 0.74f, 0.84f, 0.65f);
            divImg.raycastTarget = false;

            var listCard = CreateSectionCard("CreditListCard", cardGo.transform,
                new Vector2(36f, 108f), new Vector2(-36f, -124f), new Color(0.32f, 0.74f, 0.84f, 0.45f));

            string credits =
                "1. https://craftpix.net/freebies/free-swordsman-1-3-level-pixel-top-down-sprite-character-pack/?srsltid=AY6E962CjbNl_skgIXhPFLpR1y0lYfUxeDuZynlDBA7CQV1LTadgtO9S\n" +
                "2. https://pixelserial.itch.io/rpg-pixel-art-chests\n" +
                "3. https://freetouse.com/music/conquest/blacksmith\n" +
                "4. https://freetouse.com/music/zolvi/system-pulse\n" +
                "5. https://id.pinterest.com/pin/474637248210471598/\n" +
                "6. https://share.google/0XDCU6Q5MncPnaesi\n" +
                "7. https://admurin.itch.io/monster-pack-40\n" +
                "8. https://share.google/F6PNzrFoJO7v8838v\n" +
                "9. https://id.pinterest.com/pin/433190057899284039/\n" +
                "10. https://pin.it/38xIr0OgO\n" +
                "11. https://share.google/MSya2Bbs2ompmqnps";

            var cBody = CreateText("CreditBody", listCard.transform, uiFont, credits, 17, FontStyle.Normal,
                new Color(0.90f, 0.92f, 0.94f, 1f), TextAnchor.MiddleLeft);
            cBody.lineSpacing = 1.24f;
            var cbRt = cBody.rectTransform;
            cbRt.anchorMin = Vector2.zero;
            cbRt.anchorMax = Vector2.one;
            cbRt.offsetMin = new Vector2(24f, 14f);
            cbRt.offsetMax = new Vector2(-24f, -14f);

            closeBtn = CreateMenuButton("CloseCreditButton", cardGo.transform, uiFont, "CLOSE",
                new Color(0.08f, 0.11f, 0.14f, 0.95f),
                new Color(0.14f, 0.22f, 0.28f, 1f),
                cyanAccent,
                new Color(0.75f, 0.94f, 1f, 1f), 58f);
            AnchorBottomCenter(closeBtn.GetComponent<RectTransform>(), 26f, new Vector2(260f, 58f));

            return panel;
        }

        private static GameObject BuildHowToPlayModal(Transform parent, Font uiFont, out Button closeBtn)
        {
            Color goldAccent = new Color(0.84f, 0.66f, 0.32f, 1f);
            Color cyanAccent = new Color(0.42f, 0.86f, 0.96f, 1f);
            Color emberAccent = new Color(0.92f, 0.50f, 0.36f, 1f);

            var panel = BuildModalBackdrop("HowToPlayPanel", parent, new Vector2(960f, 660f), goldAccent, out GameObject cardGo);

            // Inner Gothic frame & header band
            var innerFrame = CreateUIObject("InnerFrame", cardGo.transform);
            var innerRt = innerFrame.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(10f, 10f);
            innerRt.offsetMax = new Vector2(-10f, -10f);
            var innerImg = innerFrame.AddComponent<Image>();
            innerImg.color = new Color(0f, 0f, 0f, 0f);
            innerImg.raycastTarget = false;
            var innerOutline = innerFrame.AddComponent<Outline>();
            innerOutline.effectColor = new Color(0.84f, 0.66f, 0.32f, 0.28f);
            innerOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var headerBand = CreateUIObject("HeaderBand", cardGo.transform);
            var hbRt = headerBand.GetComponent<RectTransform>();
            hbRt.anchorMin = new Vector2(0f, 1f);
            hbRt.anchorMax = new Vector2(1f, 1f);
            hbRt.pivot = new Vector2(0.5f, 1f);
            hbRt.anchoredPosition = new Vector2(0f, -12f);
            hbRt.sizeDelta = new Vector2(-24f, 96f);
            var hbImg = headerBand.AddComponent<Image>();
            hbImg.color = new Color(0.045f, 0.035f, 0.065f, 0.95f);
            hbImg.raycastTarget = false;

            var hTitle = CreateText("HowToPlayTitle", headerBand.transform, uiFont, "HOW TO PLAY", 38, FontStyle.Bold,
                new Color(0.98f, 0.86f, 0.56f, 1f), TextAnchor.MiddleCenter);
            AnchorTop(hTitle.rectTransform, -8f, 48f);
            AddTextOutlineAndShadow(hTitle.gameObject, new Color(0f, 0f, 0f, 0.9f), new Vector2(1.5f, -1.5f));

            var hSub = CreateText("HowToPlaySubtitle", headerBand.transform, uiFont,
                "Panduan Resmi Bertahan Hidup di Bleed to Ascend", 18, FontStyle.Italic,
                new Color(0.78f, 0.74f, 0.68f, 1f), TextAnchor.MiddleCenter);
            AnchorTop(hSub.rectTransform, -58f, 28f);

            var divider = CreateUIObject("HeaderDivider", cardGo.transform);
            var divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.06f, 1f);
            divRt.anchorMax = new Vector2(0.94f, 1f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.anchoredPosition = new Vector2(0f, -112f);
            divRt.sizeDelta = new Vector2(0f, 2f);
            var divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.84f, 0.66f, 0.32f, 0.65f);
            divImg.raycastTarget = false;

            // Body container split cleanly into Left (Controls) & Right (Stages + Hazards)
            var controlsCard = CreateSectionCard("ControlsCard", cardGo.transform,
                new Vector2(36f, 108f), new Vector2(-504f, -130f), new Color(0.84f, 0.66f, 0.32f, 0.45f));

            var ctrlHeader = CreateText("ControlsHeader", controlsCard.transform, uiFont, "KONTROL PERMAINAN", 22, FontStyle.Bold,
                new Color(0.98f, 0.86f, 0.56f, 1f), TextAnchor.MiddleLeft);
            var chRt = ctrlHeader.rectTransform;
            chRt.anchorMin = new Vector2(0f, 1f);
            chRt.anchorMax = new Vector2(1f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(0f, -14f);
            chRt.sizeDelta = new Vector2(-36f, 34f);

            CreateControlRow(controlsCard.transform, uiFont, -62f, "WASD / PANAH", "Bergerak ke segala arah");
            CreateControlRow(controlsCard.transform, uiFont, -130f, "SHIFT", "Tahan untuk berlari lebih cepat");
            CreateControlRow(controlsCard.transform, uiFont, -198f, "E", "Buka peti & ambil Panah Emas");
            CreateControlRow(controlsCard.transform, uiFont, -266f, "KLIK KIRI", "Serang Boss (aktif di Stage 3)");
            CreateControlRow(controlsCard.transform, uiFont, -334f, "ESC / SPASI", "Tutup jendela / lanjut teks cerita");

            // Right Top Card: 3-Stage Flow
            var stagesCard = CreateSectionCard("StagesCard", cardGo.transform,
                new Vector2(476f, 304f), new Vector2(-36f, -130f), new Color(0.42f, 0.86f, 0.96f, 0.45f));

            var stgHeader = CreateText("StagesHeader", stagesCard.transform, uiFont, "ALUR 3 STAGE & TUJUAN", 22, FontStyle.Bold,
                cyanAccent, TextAnchor.MiddleLeft);
            var shRt = stgHeader.rectTransform;
            shRt.anchorMin = new Vector2(0f, 1f);
            shRt.anchorMax = new Vector2(1f, 1f);
            shRt.pivot = new Vector2(0.5f, 1f);
            shRt.anchoredPosition = new Vector2(0f, -14f);
            shRt.sizeDelta = new Vector2(-36f, 32f);

            string stagesBody =
                "• Stage 1 (4 HP) & Stage 2 (7 HP):\n" +
                "  Jelajahi ruangan Catacombs dan periksa peti tengkorak\n" +
                "  dengan tombol [E] untuk menemukan Panah Emas.\n" +
                "  Tekan [E] sekali lagi saat Panah Emas muncul.\n\n" +
                "• Stage 3 — Boss Arena (12 HP):\n" +
                "  Hadapi Witch Doctor dan kalahkan dengan 20 serangan\n" +
                "  Klik Kiri agar terbebas dari dungeon!";

            var stgText = CreateText("StagesBody", stagesCard.transform, uiFont, stagesBody, 17, FontStyle.Normal,
                new Color(0.92f, 0.91f, 0.88f, 1f), TextAnchor.UpperLeft);
            stgText.lineSpacing = 1.15f;
            var sbRt = stgText.rectTransform;
            sbRt.anchorMin = Vector2.zero;
            sbRt.anchorMax = Vector2.one;
            sbRt.offsetMin = new Vector2(18f, 12f);
            sbRt.offsetMax = new Vector2(-18f, -52f);

            // Right Bottom Card: Obstacles & Tips
            var hazardsCard = CreateSectionCard("HazardsCard", cardGo.transform,
                new Vector2(476f, 108f), new Vector2(-36f, -372f), new Color(0.92f, 0.50f, 0.36f, 0.45f));

            var hazHeader = CreateText("HazardsHeader", hazardsCard.transform, uiFont, "RINTANGAN & TIPS", 22, FontStyle.Bold,
                emberAccent, TextAnchor.MiddleLeft);
            var hhRt = hazHeader.rectTransform;
            hhRt.anchorMin = new Vector2(0f, 1f);
            hhRt.anchorMax = new Vector2(1f, 1f);
            hhRt.pivot = new Vector2(0.5f, 1f);
            hhRt.anchoredPosition = new Vector2(0f, -14f);
            hhRt.sizeDelta = new Vector2(-36f, 32f);

            string hazardsBody =
                "• Jebakan Duri (Spike): Lewati hanya saat duri turun.\n" +
                "• Jurang Gelap: Jangan terjatuh, HP akan berkurang 1.\n" +
                "• Peti Panah Emas selalu berpindah acak tiap permainan.";

            var hazText = CreateText("HazardsBody", hazardsCard.transform, uiFont, hazardsBody, 17, FontStyle.Normal,
                new Color(0.92f, 0.91f, 0.88f, 1f), TextAnchor.UpperLeft);
            hazText.lineSpacing = 1.18f;
            var hzRt = hazText.rectTransform;
            hzRt.anchorMin = Vector2.zero;
            hzRt.anchorMax = Vector2.one;
            hzRt.offsetMin = new Vector2(18f, 12f);
            hzRt.offsetMax = new Vector2(-18f, -52f);

            closeBtn = CreateMenuButton("CloseHowToPlayButton", cardGo.transform, uiFont, "CLOSE",
                new Color(0.14f, 0.10f, 0.09f, 0.95f),
                new Color(0.28f, 0.19f, 0.14f, 1f),
                goldAccent,
                new Color(0.98f, 0.90f, 0.64f, 1f), 58f);
            AnchorBottomCenter(closeBtn.GetComponent<RectTransform>(), 26f, new Vector2(260f, 58f));

            return panel;
        }

        private static GameObject CreateSectionCard(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax, Color borderColor)
        {
            var card = CreateUIObject(name, parent);
            var rt = card.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = card.AddComponent<Image>();
            img.color = new Color(0.05f, 0.04f, 0.07f, 0.92f);
            img.raycastTarget = false;
            var outline = card.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return card;
        }

        private static void CreateControlRow(Transform parent, Font uiFont, float yFromTop, string keyText, string descText)
        {
            var row = CreateUIObject("Row_" + keyText.Replace(" ", "_"), parent);
            var rRt = row.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, yFromTop);
            rRt.sizeDelta = new Vector2(-36f, 54f);

            var badge = CreateUIObject("KeyBadge", row.transform);
            var bRt = badge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0.5f);
            bRt.anchorMax = new Vector2(0f, 0.5f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(142f, 40f);
            var bImg = badge.AddComponent<Image>();
            bImg.color = new Color(0.16f, 0.11f, 0.10f, 1f);
            bImg.raycastTarget = false;
            var bOutline = badge.AddComponent<Outline>();
            bOutline.effectColor = new Color(0.84f, 0.66f, 0.32f, 0.85f);
            bOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var keyLabel = CreateText("KeyLabel", badge.transform, uiFont, keyText, 16, FontStyle.Bold,
                new Color(0.98f, 0.90f, 0.64f, 1f), TextAnchor.MiddleCenter);
            StretchFull(keyLabel.gameObject);

            var descLabel = CreateText("DescLabel", row.transform, uiFont, descText, 17, FontStyle.Normal,
                new Color(0.92f, 0.91f, 0.88f, 1f), TextAnchor.MiddleLeft);
            var dRt = descLabel.rectTransform;
            dRt.anchorMin = Vector2.zero;
            dRt.anchorMax = Vector2.one;
            dRt.offsetMin = new Vector2(156f, 0f);
            dRt.offsetMax = Vector2.zero;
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

        private static Sprite ConfigureUISprite(string assetPath)
        {
            var importer = PrepareUISpriteImporter(assetPath);
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite ConfigureSlicedUISprite(string assetPath, string spriteName, Rect cropRect)
        {
            var importer = PrepareUISpriteImporter(assetPath);
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var rect = new SpriteRect
            {
                name = spriteName,
                rect = cropRect,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = GUID.Generate()
            };
            dataProvider.SetSpriteRects(new[] { rect });

            var nameFileId = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileId != null)
            {
                nameFileId.SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(rect.name, rect.spriteID) });
            }

            dataProvider.Apply();
            importer.SaveAndReimport();

            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Sprite sprite && sprite.name == spriteName)
                    return sprite;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static TextureImporter PrepareUISpriteImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing UI texture at " + assetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            return importer;
        }

        private static Button CreateSpriteButton(string name, Transform parent, Sprite sprite, float height)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(330f, height);

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = Color.white;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(0.94f, 0.94f, 0.94f, 1f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            return btn;
        }

        private static void RegisterBuildSettingsScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            string[] orderedPaths = { MainMenuScenePath, GameplayScenePath, Gameplay2ScenePath, Gameplay3ScenePath };
            foreach (string path in orderedPaths)
            {
                if (File.Exists(path))
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            }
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
