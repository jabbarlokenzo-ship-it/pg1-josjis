using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.Gameplay;
using RFCatacombs.Player;
using RFCatacombs.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Slices Assets/asset/UI/HealthBar.png into 5 health stages (Empty -> Full),
    /// attaches PlayerHealth to Player_Swordsman and TrapHazard to Spike/HazardPits,
    /// and constructs the Gameplay_HUD Canvas with HealthBarUI in Assets/Scenes/Gameplay.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class HealthBarBuilder
    {
        private const string HealthBarTexturePath = "Assets/asset/UI/HealthBar.png";
        private const string GameOverImagePath = "Assets/asset/UI/GameOver_YouDied_Cutout.png";
        private const string RetryButtonAssetPath = "Assets/asset/UI/Btn_Retry.png";
        private const string MainMenuButtonAssetPath = "Assets/asset/UI/Btn_MainMenu.png";
        private const string PlayerPrefabPath = "Assets/asset/Characters/Swordsman/Prefabs/Player_Swordsman.prefab";
        private const string SpikePrefabPath = "Assets/asset/RF_Catacombs/Prefabs/Spike.prefab";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private static readonly string[] HudScenePaths =
        {
            "Assets/Scenes/Gameplay.unity",
            "Assets/Scenes/Gameplay2.unity",
            "Assets/Scenes/Gameplay3.unity"
        };

        private const int FrameWidth = 48;
        private const int FrameHeight = 13;
        private const int FrameStartX = 1;
        private const int FrameStartY = 3;
        private const int FrameCount = 5;

        static HealthBarBuilder()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += TryAutoSetup;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += TryAutoSetup;
            };
        }

        private static void TryAutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (File.Exists(HealthBarTexturePath) && NeedsHealthBarSetup())
                BuildHealthBarSystem();
        }

        private static bool NeedsHealthBarSetup()
        {
            foreach (string scenePath in HudScenePaths)
            {
                if (!File.Exists(scenePath)) continue;
                string sceneText = File.ReadAllText(scenePath);
                if (!sceneText.Contains("Gameplay_HUD")
                    || !sceneText.Contains("HealthBarImage")
                    || !sceneText.Contains("GameOverCard")
                    || !sceneText.Contains("GameOverHeaderBand")
                    || !sceneText.Contains("GameOverBannerImage")
                    || !HasAssetInScene(sceneText, GameOverImagePath)
                    || !HasAssetInScene(sceneText, RetryButtonAssetPath)
                    || !HasAssetInScene(sceneText, MainMenuButtonAssetPath))
                    return true;
            }

            if (File.Exists(PlayerPrefabPath))
            {
                var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                if (playerPrefab != null && playerPrefab.GetComponent<PlayerHealth>() == null)
                    return true;
            }

            if (File.Exists(SpikePrefabPath))
            {
                var spikePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpikePrefabPath);
                if (spikePrefab != null && spikePrefab.GetComponent<TrapHazard>() == null)
                    return true;
            }

            return false;
        }

        private static bool HasAssetInScene(string sceneText, string assetPath)
        {
            if (!File.Exists(assetPath))
                return true;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return !string.IsNullOrEmpty(guid) && sceneText.Contains(guid);
        }

        [MenuItem("Tools/RF Catacombs/Add Health Bar & Trap System to Gameplay")]
        public static void BuildHealthBarSystem()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before building the Health Bar system.");
                return;
            }

            try
            {
                EnsureHealthBarInGameplayScene();
                Debug.Log("[RF Catacombs] Health Bar & Trap system added to Gameplay cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Health Bar setup failed: " + ex);
                throw;
            }
        }

        /// <summary>
        /// Slices the HealthBar sprite sheet, updates Player & Spike prefabs,
        /// wires HazardPits, and builds Gameplay_HUD inside Assets/Scenes/Gameplay.unity.
        /// </summary>
        public static void EnsureHealthBarInGameplayScene()
        {
            if (!File.Exists(HealthBarTexturePath))
            {
                Debug.LogWarning("[RF Catacombs] Missing HealthBar texture at " + HealthBarTexturePath);
                return;
            }

            PrepareHudSprites(out Sprite[] orderedSprites, out Sprite gameOverSprite, out Sprite retryBtnSprite, out Sprite mainMenuBtnSprite);
            EnsurePlayerHealthOnPrefab();
            EnsureTrapHazardOnSpikePrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            string lastOpenedPath = null;

            foreach (string scenePath in HudScenePaths)
            {
                if (!File.Exists(scenePath))
                    continue;

                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                lastOpenedPath = scenePath;

                // Ensure HazardPits tilemap damages the player and returns them to safe ground
                var hazardPits = GameObject.Find("HazardPits");
                if (hazardPits != null)
                {
                    var trap = hazardPits.GetComponent<TrapHazard>();
                    if (trap == null)
                        trap = hazardPits.AddComponent<TrapHazard>();
                    trap.Configure(trapDamage: 1, resetToSafePosition: true, useInvulnerabilityFrames: true);
                    EditorUtility.SetDirty(hazardPits);
                }

                PlayerHealth playerHealth = EnsurePlayerAndEventSystem();
                CreateOrReplaceGameplayHud(orderedSprites, gameOverSprite, retryBtnSprite, mainMenuBtnSprite, playerHealth);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
            }

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != lastOpenedPath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        /// <summary>
        /// Attaches Gameplay_HUD and EventSystem to the currently open scene.
        /// </summary>
        public static void SetupHudInActiveScene()
        {
            if (!File.Exists(HealthBarTexturePath))
                return;

            PrepareHudSprites(out Sprite[] orderedSprites, out Sprite gameOverSprite, out Sprite retryBtnSprite, out Sprite mainMenuBtnSprite);
            PlayerHealth playerHealth = EnsurePlayerAndEventSystem();
            CreateOrReplaceGameplayHud(orderedSprites, gameOverSprite, retryBtnSprite, mainMenuBtnSprite, playerHealth);
        }

        private static void PrepareHudSprites(
            out Sprite[] orderedSprites,
            out Sprite gameOverSprite,
            out Sprite retryBtnSprite,
            out Sprite mainMenuBtnSprite)
        {
            orderedSprites = SliceHealthBarSprites();
            gameOverSprite = ConfigureSingleUISprite(GameOverImagePath);
            retryBtnSprite = ConfigureSlicedUISprite(RetryButtonAssetPath, "Btn_Retry_Tight", new Rect(1f, 27f, 448f, 134f));
            mainMenuBtnSprite = ConfigureSlicedUISprite(MainMenuButtonAssetPath, "Btn_MainMenu_Tight", new Rect(1f, 27f, 448f, 134f));
        }

        private static PlayerHealth EnsurePlayerAndEventSystem()
        {
            PlayerHealth playerHealth = null;
            var playerGo = GameObject.Find("Player_Swordsman");
            if (playerGo != null)
            {
                playerHealth = playerGo.GetComponent<PlayerHealth>();
                if (playerHealth == null)
                    playerHealth = playerGo.AddComponent<PlayerHealth>();
                EditorUtility.SetDirty(playerGo);
            }

            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSysGo = new GameObject("EventSystem");
                eventSysGo.AddComponent<EventSystem>();
                eventSysGo.AddComponent<InputSystemUIInputModule>();
            }

            return playerHealth;
        }

        private static Sprite[] SliceHealthBarSprites()
        {
            var importer = AssetImporter.GetAtPath(HealthBarTexturePath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing HealthBar texture at " + HealthBarTexturePath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            // Sheet left-to-right: 4 (Full), 3, 2, 1, 0 (Empty)
            var rects = new List<SpriteRect>(FrameCount);
            for (int i = 0; i < FrameCount; i++)
            {
                int stageValue = (FrameCount - 1) - i;
                rects.Add(new SpriteRect
                {
                    name = $"HealthBar_{stageValue}",
                    rect = new Rect(FrameStartX + i * FrameWidth, FrameStartY, FrameWidth, FrameHeight),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = GUID.Generate()
                });
            }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var existingIds = new Dictionary<string, GUID>();
            var oldRects = dataProvider.GetSpriteRects();
            if (oldRects != null)
            {
                foreach (var old in oldRects)
                    existingIds[old.name] = old.spriteID;
            }
            foreach (var r in rects)
            {
                if (existingIds.TryGetValue(r.name, out var guid))
                    r.spriteID = guid;
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            var nameFileId = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileId != null)
            {
                var pairs = new List<SpriteNameFileIdPair>(rects.Count);
                foreach (var r in rects)
                    pairs.Add(new SpriteNameFileIdPair(r.name, r.spriteID));
                nameFileId.SetNameFileIdPairs(pairs);
            }

            dataProvider.Apply();
            importer.SaveAndReimport();

            // Return ordered Empty (0) -> Full (4)
            var ordered = new Sprite[FrameCount];
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(HealthBarTexturePath))
            {
                if (!(obj is Sprite spr)) continue;
                for (int stage = 0; stage < FrameCount; stage++)
                {
                    if (spr.name == $"HealthBar_{stage}")
                        ordered[stage] = spr;
                }
            }

            return ordered;
        }

        public static Sprite ConfigureSingleUISprite(string assetPath)
        {
            if (!File.Exists(assetPath))
                return null;

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        public static Sprite ConfigureSlicedUISprite(string assetPath, string spriteName, Rect cropRect)
        {
            if (!File.Exists(assetPath))
                return null;

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var spriteRect = new SpriteRect
            {
                name = spriteName,
                rect = cropRect,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = GUID.Generate()
            };
            dataProvider.SetSpriteRects(new[] { spriteRect });

            var nameFileId = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileId != null)
                nameFileId.SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(spriteRect.name, spriteRect.spriteID) });

            dataProvider.Apply();
            importer.SaveAndReimport();

            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(assetPath))
            {
                if (obj is Sprite spr && spr.name == spriteName)
                    return spr;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void EnsurePlayerHealthOnPrefab()
        {
            if (!File.Exists(PlayerPrefabPath))
                return;

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            if (root.GetComponent<PlayerHealth>() == null)
                root.AddComponent<PlayerHealth>();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void EnsureTrapHazardOnSpikePrefab()
        {
            if (!File.Exists(SpikePrefabPath))
                return;

            var root = PrefabUtility.LoadPrefabContents(SpikePrefabPath);
            var trap = root.GetComponent<TrapHazard>();
            if (trap == null)
                trap = root.AddComponent<TrapHazard>();
            trap.Configure(trapDamage: 1, resetToSafePosition: false, useInvulnerabilityFrames: true);
            PrefabUtility.SaveAsPrefabAsset(root, SpikePrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void CreateOrReplaceGameplayHud(
            Sprite[] orderedSprites,
            Sprite gameOverSprite,
            Sprite retryBtnSprite,
            Sprite mainMenuBtnSprite,
            PlayerHealth playerHealth)
        {
            var existingHud = GameObject.Find("Gameplay_HUD");
            if (existingHud != null)
                UnityEngine.Object.DestroyImmediate(existingHud);

            var canvasGo = new GameObject("Gameplay_HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1. Full-screen Damage Flash Overlay
            var flashGo = CreateUIObject("DamageFlashOverlay", canvasGo.transform);
            StretchFull(flashGo);
            var flashImg = flashGo.AddComponent<Image>();
            flashImg.color = new Color(0.85f, 0.08f, 0.08f, 0f);
            flashImg.raycastTarget = false;

            // 2. Top-Left Health Bar Container
            var containerGo = CreateUIObject("HealthBarContainer", canvasGo.transform);
            var containerRt = containerGo.GetComponent<RectTransform>();
            containerRt.anchorMin = new Vector2(0f, 1f);
            containerRt.anchorMax = new Vector2(0f, 1f);
            containerRt.pivot = new Vector2(0f, 1f);
            containerRt.anchoredPosition = new Vector2(36f, -32f);
            containerRt.sizeDelta = new Vector2(324f, 122f);

            var panelBg = containerGo.AddComponent<Image>();
            panelBg.color = new Color(0.06f, 0.045f, 0.08f, 0.72f);
            panelBg.raycastTarget = false;

            var panelOutline = containerGo.AddComponent<Outline>();
            panelOutline.effectColor = new Color(0.68f, 0.54f, 0.28f, 0.85f);
            panelOutline.effectDistance = new Vector2(2f, -2f);

            // Health Bar Sprite Image (288 x 78 -> exact 6x scale of 48 x 13)
            var barImgGo = CreateUIObject("HealthBarImage", containerGo.transform);
            var barImgRt = barImgGo.GetComponent<RectTransform>();
            barImgRt.anchorMin = new Vector2(0.5f, 1f);
            barImgRt.anchorMax = new Vector2(0.5f, 1f);
            barImgRt.pivot = new Vector2(0.5f, 1f);
            barImgRt.anchoredPosition = new Vector2(0f, -12f);
            barImgRt.sizeDelta = new Vector2(288f, 78f);

            var barImg = barImgGo.AddComponent<Image>();
            barImg.sprite = orderedSprites != null && orderedSprites.Length > 0
                ? orderedSprites[orderedSprites.Length - 1]
                : null;
            barImg.preserveAspect = true;
            barImg.raycastTarget = false;
            barImg.color = Color.white;

            // Numeric HP Readout
            var hpTextGo = CreateUIObject("HealthText", containerGo.transform);
            var hpTextRt = hpTextGo.GetComponent<RectTransform>();
            hpTextRt.anchorMin = new Vector2(0f, 0f);
            hpTextRt.anchorMax = new Vector2(1f, 0f);
            hpTextRt.pivot = new Vector2(0.5f, 0f);
            hpTextRt.anchoredPosition = new Vector2(0f, 8f);
            hpTextRt.sizeDelta = new Vector2(-24f, 28f);

            int initialHp = playerHealth != null ? playerHealth.MaxHealth : 4;
            var hpText = hpTextGo.AddComponent<Text>();
            hpText.font = uiFont;
            hpText.text = $"HP  {initialHp} / {initialHp}";
            hpText.fontSize = 21;
            hpText.fontStyle = FontStyle.Bold;
            hpText.color = new Color(0.96f, 0.90f, 0.72f, 1f);
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.raycastTarget = false;
            AddTextOutlineAndShadow(hpTextGo);

            // 3. Layered Gothic Game Over UI Window (hidden until player health reaches 0)
            var gameOverGo = CreateUIObject("GameOverPanel", canvasGo.transform);
            StretchFull(gameOverGo);
            var gameOverBackdrop = gameOverGo.AddComponent<Image>();
            gameOverBackdrop.color = new Color(0.02f, 0.01f, 0.03f, 0.72f);

            var cardGo = CreateUIObject("GameOverCard", gameOverGo.transform);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(480f, 380f);

            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0.085f, 0.065f, 0.11f, 0.98f);
            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.68f, 0.18f, 0.20f, 0.95f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            // Inner beveled frame border
            var innerFrameGo = CreateUIObject("InnerFrame", cardGo.transform);
            var innerRt = innerFrameGo.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(10f, 10f);
            innerRt.offsetMax = new Vector2(-10f, -10f);
            var innerImg = innerFrameGo.AddComponent<Image>();
            innerImg.color = new Color(0.11f, 0.08f, 0.135f, 0.85f);
            innerImg.raycastTarget = false;
            var innerOutline = innerFrameGo.AddComponent<Outline>();
            innerOutline.effectColor = new Color(0.45f, 0.28f, 0.20f, 0.65f);
            innerOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Recessed crimson-dark header band
            var headerBandGo = CreateUIObject("GameOverHeaderBand", cardGo.transform);
            var bandRt = headerBandGo.GetComponent<RectTransform>();
            bandRt.anchorMin = new Vector2(0f, 1f);
            bandRt.anchorMax = new Vector2(1f, 1f);
            bandRt.pivot = new Vector2(0.5f, 1f);
            bandRt.anchoredPosition = new Vector2(0f, -12f);
            bandRt.sizeDelta = new Vector2(-24f, 102f);
            var bandImg = headerBandGo.AddComponent<Image>();
            bandImg.color = new Color(0.045f, 0.032f, 0.055f, 0.96f);
            bandImg.raycastTarget = false;

            // 4 corner metallic studs
            Color studColor = new Color(0.76f, 0.24f, 0.24f, 0.95f);
            CreateCornerStud(cardGo.transform, new Vector2(0f, 1f), new Vector2(14f, -14f), studColor);
            CreateCornerStud(cardGo.transform, new Vector2(1f, 1f), new Vector2(-14f, -14f), studColor);
            CreateCornerStud(cardGo.transform, new Vector2(0f, 0f), new Vector2(14f, 14f), studColor);
            CreateCornerStud(cardGo.transform, new Vector2(1f, 0f), new Vector2(-14f, 14f), studColor);

            var bannerImgGo = CreateUIObject("GameOverBannerImage", headerBandGo.transform);
            var bannerRt = bannerImgGo.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
            bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            bannerRt.anchoredPosition = Vector2.zero;
            bannerRt.sizeDelta = new Vector2(280f, 80f);

            if (gameOverSprite != null)
            {
                var bannerImg = bannerImgGo.AddComponent<Image>();
                bannerImg.sprite = gameOverSprite;
                bannerImg.preserveAspect = true;
                bannerImg.color = Color.white;
                bannerImg.raycastTarget = false;
                var shadow = bannerImgGo.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            else
            {
                var fallbackTxt = bannerImgGo.AddComponent<Text>();
                fallbackTxt.font = uiFont;
                fallbackTxt.text = "YOU DIED";
                fallbackTxt.fontSize = 46;
                fallbackTxt.fontStyle = FontStyle.Bold;
                fallbackTxt.color = new Color(0.78f, 0.16f, 0.18f, 1f);
                fallbackTxt.alignment = TextAnchor.MiddleCenter;
                fallbackTxt.raycastTarget = false;
                AddTextOutlineAndShadow(bannerImgGo);
            }

            // Divider line & subtitle
            var dividerGo = CreateUIObject("HeaderDivider", cardGo.transform);
            var divRt = dividerGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.5f, 1f);
            divRt.anchorMax = new Vector2(0.5f, 1f);
            divRt.pivot = new Vector2(0.5f, 1f);
            divRt.anchoredPosition = new Vector2(0f, -116f);
            divRt.sizeDelta = new Vector2(420f, 2f);
            var divImg = dividerGo.AddComponent<Image>();
            divImg.color = new Color(0.68f, 0.22f, 0.22f, 0.85f);
            divImg.raycastTarget = false;

            var subGo = CreateUIObject("GameOverSubtitle", cardGo.transform);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -128f);
            subRt.sizeDelta = new Vector2(-48f, 34f);
            var subTxt = subGo.AddComponent<Text>();
            subTxt.font = uiFont;
            subTxt.text = "Kamu gugur di dalam dungeon";
            subTxt.fontSize = 20;
            subTxt.color = new Color(0.86f, 0.82f, 0.78f, 1f);
            subTxt.alignment = TextAnchor.MiddleCenter;
            subTxt.raycastTarget = false;
            AddTextOutlineAndShadow(subGo);

            var retryBtn = retryBtnSprite != null
                ? CreateSpriteActionButton("RetryButton", cardGo.transform, retryBtnSprite, new Vector2(0f, -24f), new Vector2(250f, 75f))
                : CreateActionButton("RetryButton", cardGo.transform, uiFont, "RETRY",
                    new Vector2(0f, -24f), new Color(0.45f, 0.14f, 0.14f, 1f), new Color(0.88f, 0.68f, 0.34f, 1f));
            var menuBtn = mainMenuBtnSprite != null
                ? CreateSpriteActionButton("MainMenuButton", cardGo.transform, mainMenuBtnSprite, new Vector2(0f, -112f), new Vector2(250f, 75f))
                : CreateActionButton("MainMenuButton", cardGo.transform, uiFont, "MAIN MENU",
                    new Vector2(0f, -112f), new Color(0.16f, 0.14f, 0.22f, 1f), new Color(0.62f, 0.52f, 0.32f, 1f));

            gameOverGo.SetActive(false);

            // Wire HealthBarUI controller
            var hud = canvasGo.AddComponent<HealthBarUI>();
            hud.SetReferences(
                playerHealth,
                orderedSprites,
                barImg,
                hpText,
                containerRt,
                flashImg,
                gameOverGo,
                retryBtn,
                menuBtn);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void CreateCornerStud(Transform parent, Vector2 anchor, Vector2 offset, Color color)
        {
            var go = CreateUIObject("CornerStud", parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(8f, 8f);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void AddTextOutlineAndShadow(GameObject go)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private static Button CreateSpriteActionButton(
            string name,
            Transform parent,
            Sprite sprite,
            Vector2 anchoredPos,
            Vector2 size)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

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

        private static Button CreateActionButton(
            string name,
            Transform parent,
            Font font,
            string label,
            Vector2 anchoredPos,
            Color normalBg,
            Color borderColor)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(280f, 54f);

            var img = go.AddComponent<Image>();
            img.color = Color.white;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(2f, -2f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = normalBg;
            colors.highlightedColor = normalBg * 1.25f;
            colors.selectedColor = normalBg * 1.25f;
            colors.pressedColor = normalBg * 0.7f;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            var txtGo = CreateUIObject("Label", go.transform);
            StretchFull(txtGo);
            var txt = txtGo.AddComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.fontSize = 24;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.97f, 0.92f, 0.78f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            AddTextOutlineAndShadow(txtGo);

            return btn;
        }
    }
}
