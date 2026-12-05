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
        private const string PlayerPrefabPath = "Assets/asset/Characters/Swordsman/Prefabs/Player_Swordsman.prefab";
        private const string SpikePrefabPath = "Assets/asset/RF_Catacombs/Prefabs/Spike.prefab";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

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
            if (!File.Exists(GameplayScenePath))
                return false;

            string sceneText = File.ReadAllText(GameplayScenePath);
            if (!sceneText.Contains("Gameplay_HUD") || !sceneText.Contains("HealthBarImage"))
                return true;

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

            Sprite[] orderedSprites = SliceHealthBarSprites();
            EnsurePlayerHealthOnPrefab();
            EnsureTrapHazardOnSpikePrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!File.Exists(GameplayScenePath))
            {
                Debug.LogWarning("[RF Catacombs] Gameplay scene not found at " + GameplayScenePath);
                return;
            }

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            var gameplayScene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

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

            // Ensure player in scene has PlayerHealth
            PlayerHealth playerHealth = null;
            var playerGo = GameObject.Find("Player_Swordsman");
            if (playerGo != null)
            {
                playerHealth = playerGo.GetComponent<PlayerHealth>();
                if (playerHealth == null)
                    playerHealth = playerGo.AddComponent<PlayerHealth>();
                EditorUtility.SetDirty(playerGo);
            }

            // Ensure EventSystem exists for Game Over buttons
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSysGo = new GameObject("EventSystem");
                eventSysGo.AddComponent<EventSystem>();
                eventSysGo.AddComponent<InputSystemUIInputModule>();
            }

            CreateOrReplaceGameplayHud(orderedSprites, playerHealth);

            EditorSceneManager.MarkSceneDirty(gameplayScene);
            EditorSceneManager.SaveScene(gameplayScene, GameplayScenePath);

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != GameplayScenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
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

        private static void CreateOrReplaceGameplayHud(Sprite[] orderedSprites, PlayerHealth playerHealth)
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

            var hpText = hpTextGo.AddComponent<Text>();
            hpText.font = uiFont;
            hpText.text = "HP  4 / 4";
            hpText.fontSize = 21;
            hpText.fontStyle = FontStyle.Bold;
            hpText.color = new Color(0.96f, 0.90f, 0.72f, 1f);
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.raycastTarget = false;
            AddTextOutlineAndShadow(hpTextGo);

            // 3. Game Over Overlay Panel (hidden until player health reaches 0)
            var gameOverGo = CreateUIObject("GameOverPanel", canvasGo.transform);
            StretchFull(gameOverGo);
            var gameOverBackdrop = gameOverGo.AddComponent<Image>();
            gameOverBackdrop.color = new Color(0.03f, 0.02f, 0.04f, 0.82f);

            var cardGo = CreateUIObject("GameOverCard", gameOverGo.transform);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(480f, 300f);

            var cardImg = cardGo.AddComponent<Image>();
            cardImg.color = new Color(0.09f, 0.07f, 0.12f, 0.96f);
            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.75f, 0.22f, 0.22f, 0.9f);
            cardOutline.effectDistance = new Vector2(2.5f, -2.5f);

            var titleGo = CreateUIObject("GameOverTitle", cardGo.transform);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -28f);
            titleRt.sizeDelta = new Vector2(-40f, 60f);

            var titleTxt = titleGo.AddComponent<Text>();
            titleTxt.font = uiFont;
            titleTxt.text = "YOU DIED";
            titleTxt.fontSize = 46;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.color = new Color(0.95f, 0.26f, 0.26f, 1f);
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.raycastTarget = false;
            AddTextOutlineAndShadow(titleGo);

            var subGo = CreateUIObject("GameOverSubtitle", cardGo.transform);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -92f);
            subRt.sizeDelta = new Vector2(-48f, 36f);

            var subTxt = subGo.AddComponent<Text>();
            subTxt.font = uiFont;
            subTxt.text = "Fell to the catacomb traps";
            subTxt.fontSize = 20;
            subTxt.color = new Color(0.84f, 0.80f, 0.76f, 1f);
            subTxt.alignment = TextAnchor.MiddleCenter;
            subTxt.raycastTarget = false;

            var retryBtn = CreateActionButton("RetryButton", cardGo.transform, uiFont, "RETRY",
                new Vector2(0f, -34f), new Color(0.45f, 0.14f, 0.14f, 1f), new Color(0.88f, 0.68f, 0.34f, 1f));
            var menuBtn = CreateActionButton("MainMenuButton", cardGo.transform, uiFont, "MAIN MENU",
                new Vector2(0f, -104f), new Color(0.16f, 0.14f, 0.22f, 1f), new Color(0.62f, 0.52f, 0.32f, 1f));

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
