using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Slices the Skull Chest (Col 8) from Assets/asset/Props/Custom_Chests.png,
    /// builds SkullChest.prefab, and places one chest inside every one of the 19 rooms
    /// in Assets/Scenes/Gameplay.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class ChestBuilder
    {
        private const string ChestSheetPath = "Assets/asset/Props/Custom_Chests.png";
        private const string ArrowSpritePath = "Assets/asset/Props/GoldenArrow.png";
        private const string ChestPrefabPath = "Assets/asset/Props/SkullChest.prefab";
        private static readonly string[] TargetScenePaths =
        {
            "Assets/Scenes/Gameplay.unity",
            "Assets/Scenes/Gameplay2.unity"
        };
        private const int MinChestCount = 4;
        private const int MaxChestCount = 5;

        private static readonly Rect[] SkullChestFrameRects =
        {
            new Rect(263f, 104f, 18f, 16f), // Closed
            new Rect(263f,  72f, 18f, 16f), // Cracked
            new Rect(263f,  40f, 18f, 19f), // Half open
            new Rect(263f,   8f, 18f, 20f)  // Open
        };

        private readonly struct RoomChestPlacement
        {
            public readonly string ZoneName;
            public readonly Vector3 Position;

            public RoomChestPlacement(string zoneName, float x, float y)
            {
                ZoneName = zoneName;
                Position = new Vector3(x, y, 0f);
            }
        }

        private static readonly RoomChestPlacement[] AllRoomPlacements =
        {
            new RoomChestPlacement("Zone_Central_Sanctum",     0.0f,   6.5f),
            new RoomChestPlacement("Zone_West_Prison",       -18.5f,   5.0f),
            new RoomChestPlacement("Zone_East_Vault",         17.5f,  -5.5f),
            new RoomChestPlacement("Zone_FarWest_Chamber",   -41.0f,   6.5f),
            new RoomChestPlacement("Zone_FarEast_Reliquary",  39.5f,  -7.0f),
            new RoomChestPlacement("Zone_ExtremeWest_Dungeon",-60.0f,  6.5f),
            new RoomChestPlacement("Zone_ExtremeEast_Ossuary",59.5f,   6.5f),
            new RoomChestPlacement("Zone_NW_Crypt",          -27.0f,  20.5f),
            new RoomChestPlacement("Zone_NE_RoyalTomb",       18.5f,  26.5f),
            new RoomChestPlacement("Zone_North_Crown",         6.5f,  20.5f),
            new RoomChestPlacement("Zone_FarNW_Abyss",       -46.5f,  26.5f),
            new RoomChestPlacement("Zone_FarNE_Shrine",       45.5f,  20.5f),
            new RoomChestPlacement("Zone_North_Apex",          0.0f,  45.5f),
            new RoomChestPlacement("Zone_South_Crossroads",    3.5f, -25.5f),
            new RoomChestPlacement("Zone_SW_Cellar",         -33.0f, -26.0f),
            new RoomChestPlacement("Zone_SE_Reliquary",       29.0f, -24.5f),
            new RoomChestPlacement("Zone_FarSW_Gauntlet",    -63.5f, -26.0f),
            new RoomChestPlacement("Zone_FarSE_Gauntlet",     62.5f, -26.0f),
            new RoomChestPlacement("Zone_Deep_Abyss",          0.0f, -49.0f)
        };

        static ChestBuilder()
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

            if (File.Exists(ChestSheetPath) && NeedsChestSetup())
                PlaceChestsInAllRooms();
        }

        private static bool NeedsChestSetup()
        {
            if (!File.Exists(ChestPrefabPath))
                return true;

            var chestPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefabPath);
            var triggerCol = chestPrefab != null ? chestPrefab.GetComponent<CircleCollider2D>() : null;
            if (triggerCol == null || triggerCol.radius < 1.2f)
                return true;

            foreach (string scenePath in TargetScenePaths)
            {
                if (SceneNeedsChestSetup(scenePath))
                    return true;
            }

            return false;
        }

        private static bool SceneNeedsChestSetup(string scenePath)
        {
            if (!File.Exists(scenePath))
                return false;

            string sceneText = File.ReadAllText(scenePath);
            if (!sceneText.Contains("RoomChests")
                || !sceneText.Contains("candidatePositions")
                || !sceneText.Contains("minChests")
                || !sceneText.Contains("goldenArrowSprite"))
                return true;

            return !HasAssetInScene(sceneText, ArrowSpritePath)
                || !HasAssetInScene(sceneText, ChestPrefabPath);
        }

        private static bool HasAssetInScene(string sceneText, string assetPath)
        {
            if (!File.Exists(assetPath))
                return true;
            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return !string.IsNullOrEmpty(guid) && sceneText.Contains(guid);
        }

        [MenuItem("Tools/RF Catacombs/Place Skull Chests in All Rooms")]
        public static void PlaceChestsInAllRooms()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before placing room chests.");
                return;
            }

            try
            {
                Sprite[] frames = SliceSkullChestFrames();
                Sprite arrowSprite = SliceArrowSprite();
                var prefab = BuildOrUpdateChestPrefab(frames, arrowSprite);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                PopulateChestsInTargetScenes(prefab, arrowSprite);
                Debug.Log("[RF Catacombs] Configured randomized Skull Chests + Golden Arrow across Gameplay scenes cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Chest placement failed: " + ex);
                throw;
            }
        }

        private static Sprite[] SliceSkullChestFrames()
        {
            var importer = AssetImporter.GetAtPath(ChestSheetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing chest sprite sheet at " + ChestSheetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 16;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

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

            var rects = new SpriteRect[SkullChestFrameRects.Length];
            var pairs = new SpriteNameFileIdPair[SkullChestFrameRects.Length];
            for (int i = 0; i < SkullChestFrameRects.Length; i++)
            {
                string frameName = $"SkullChest_{i}";
                GUID id = existingIds.TryGetValue(frameName, out var oldGuid) ? oldGuid : GUID.Generate();
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = SkullChestFrameRects[i],
                    alignment = SpriteAlignment.BottomCenter,
                    pivot = new Vector2(0.5f, 0f),
                    spriteID = id
                };
                pairs[i] = new SpriteNameFileIdPair(frameName, id);
            }

            dataProvider.SetSpriteRects(rects);
            var nameFileId = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileId != null)
                nameFileId.SetNameFileIdPairs(pairs);

            dataProvider.Apply();
            importer.SaveAndReimport();

            var ordered = new Sprite[SkullChestFrameRects.Length];
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(ChestSheetPath))
            {
                if (!(obj is Sprite spr)) continue;
                for (int i = 0; i < SkullChestFrameRects.Length; i++)
                {
                    if (spr.name == $"SkullChest_{i}")
                        ordered[i] = spr;
                }
            }

            return ordered;
        }

        private static Sprite SliceArrowSprite()
        {
            if (!File.Exists(ArrowSpritePath))
                return null;

            const string spriteName = "GoldenArrow_Loot";
            var importer = AssetImporter.GetAtPath(ArrowSpritePath) as TextureImporter;
            if (importer == null)
                return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 700;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var rect = new SpriteRect
            {
                name = spriteName,
                rect = new Rect(38f, 56f, 810f, 124f),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = GUID.Generate()
            };
            dataProvider.SetSpriteRects(new[] { rect });

            var nameFileId = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileId != null)
                nameFileId.SetNameFileIdPairs(new[] { new SpriteNameFileIdPair(rect.name, rect.spriteID) });

            dataProvider.Apply();
            importer.SaveAndReimport();

            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(ArrowSpritePath))
            {
                if (obj is Sprite spr && spr.name == spriteName)
                    return spr;
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
        }

        private static GameObject BuildOrUpdateChestPrefab(Sprite[] frames, Sprite arrowSprite)
        {
            var go = new GameObject("SkullChest");
            go.transform.localScale = new Vector3(1.15f, 1.15f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
            sr.sortingOrder = 3;

            // Solid base collider so player doesn't walk straight through the chest
            var solidCol = go.AddComponent<BoxCollider2D>();
            solidCol.isTrigger = false;
            solidCol.size = new Vector2(0.95f, 0.52f);
            solidCol.offset = new Vector2(0f, 0.28f);

            // Trigger zone comfortably larger than the chest base so the player can stand nearby and press E
            var triggerCol = go.AddComponent<CircleCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.radius = 1.35f;
            triggerCol.offset = new Vector2(0f, 0.42f);

            var interactable = go.AddComponent<SkullChestInteractable>();
            interactable.SetFrames(frames);
            interactable.SetReward(false, arrowSprite);

            // Subtle pale crimson/gold highlight so chests stand out in dark rooms
            var lightGo = new GameObject("ChestGlow2D");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            var l2d = lightGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(0.98f, 0.62f, 0.38f, 1f);
            l2d.intensity = 0.75f;
            l2d.pointLightInnerRadius = 0.15f;
            l2d.pointLightOuterRadius = 1.9f;
            l2d.falloffIntensity = 0.65f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, ChestPrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void PopulateChestsInTargetScenes(GameObject chestPrefab, Sprite arrowSprite)
        {
            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            string lastOpenedPath = null;

            foreach (string scenePath in TargetScenePaths)
            {
                if (!File.Exists(scenePath))
                    continue;

                PopulateChestsInScene(scenePath, chestPrefab, arrowSprite);
                lastOpenedPath = scenePath;
            }

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != lastOpenedPath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        private static void PopulateChestsInScene(string scenePath, GameObject chestPrefab, Sprite arrowSprite)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var propsRoot = GameObject.Find("Props");
            var existingChests = GameObject.Find("RoomChests");
            if (existingChests != null)
                UnityEngine.Object.DestroyImmediate(existingChests);

            var chestsRoot = new GameObject("RoomChests");
            if (propsRoot != null)
                chestsRoot.transform.SetParent(propsRoot.transform, false);

            var candidatePositions = new Vector3[AllRoomPlacements.Length];
            for (int i = 0; i < AllRoomPlacements.Length; i++)
                candidatePositions[i] = AllRoomPlacements[i].Position;

            var pool = new SkullChestInteractable[MaxChestCount];
            for (int i = 0; i < MaxChestCount; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(chestPrefab);
                inst.name = $"SkullChest_Slot_{i + 1}";
                inst.transform.SetParent(chestsRoot.transform, false);
                pool[i] = inst.GetComponent<SkullChestInteractable>();
            }

            var randomizer = chestsRoot.AddComponent<ChestRandomizer>();
            randomizer.SetSpawnData(pool, candidatePositions, arrowSprite, MinChestCount, MaxChestCount);
            randomizer.RandomizeChests();
            EditorUtility.SetDirty(randomizer);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
