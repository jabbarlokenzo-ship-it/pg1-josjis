using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Builds the complete RF Catacombs environment cleanly from the RF_Catacombs_v1.0 assets:
    /// slices sprites, generates Tile assets and a Tile Palette, creates AnimationClips,
    /// AnimatorControllers, Prefabs, and constructs Assets/Scenes/CatacombsScene.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class CatacombsBuilder
    {
        private const string BasePath = "Assets/asset/RF_Catacombs";
        private const string SpritesPath = BasePath + "/Sprites";
        private const string TilesPath = BasePath + "/Tiles";
        private const string PalettesPath = BasePath + "/Palettes";
        private const string AnimsPath = BasePath + "/Animations";
        private const string PrefabsPath = BasePath + "/Prefabs";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        private const string MainTilesetPng = SpritesPath + "/Tilesets/mainlevbuild.png";
        private const string DecorativePng = SpritesPath + "/Props/decorative.png";

        private const int TilePx = 16;
        private const int GridCols = 64;
        private const int GridRows = 40;

        static CatacombsBuilder()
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

            if (File.Exists(MainTilesetPng) && (!File.Exists(ScenePath) || NeedsExpandedRebuild()))
                BuildAll();
            else if (File.Exists(MainTilesetPng) && NeedsSolidPropColliderSync())
                SyncSolidPropColliders();
        }

        private static bool NeedsExpandedRebuild()
        {
            if (!File.Exists(ScenePath)) return true;
            string content = File.ReadAllText(ScenePath);
            return content.Contains("m_Tiles: {}")
                || !content.Contains("Zone_North_Apex")
                || !content.Contains("m_GeometryType: 1")
                || !content.Contains("CleanArchitecture_v1");
        }

        private static bool NeedsSolidPropColliderSync()
        {
            if (!HasSolidBoxCollider($"{PrefabsPath}/CandleA.prefab"))
                return true;
            if (!HasSolidBoxCollider($"{PrefabsPath}/CandleB.prefab"))
                return true;
            if (!HasSolidBoxCollider($"{PrefabsPath}/Pot_Brown_Lg_Broken.prefab"))
                return true;

            var sarco = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsPath}/Sarcophagus_V_Intact.prefab");
            var sarcoCol = sarco != null ? sarco.GetComponent<BoxCollider2D>() : null;
            if (sarcoCol == null || sarcoCol.isTrigger || sarcoCol.size.y < 1.5f)
                return true;

            return false;
        }

        private static bool HasSolidBoxCollider(string prefabPath)
        {
            if (!File.Exists(prefabPath))
                return true;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                return true;

            var col = prefab.GetComponent<BoxCollider2D>();
            return col != null && !col.isTrigger;
        }

        [MenuItem("Tools/RF Catacombs/Sync Solid Prop Colliders")]
        public static void SyncSolidPropColliders()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before syncing prop colliders.");
                return;
            }

            SetAnimatedPrefabSolidCollider($"{PrefabsPath}/CandleA.prefab", new Vector2(0.45f, 0.36f), new Vector2(0f, 0.18f));
            SetAnimatedPrefabSolidCollider($"{PrefabsPath}/CandleB.prefab", new Vector2(0.75f, 0.40f), new Vector2(0f, 0.20f));

            string[] solidStaticToSync =
            {
                "Sarcophagus_H_Intact", "Sarcophagus_H_Cracked", "Sarcophagus_H_Open",
                "Sarcophagus_H_MossIntact", "Sarcophagus_H_MossCrack", "Sarcophagus_H_MossOpen",
                "Sarcophagus_V_Intact", "Sarcophagus_V_Cracked", "Sarcophagus_V_Open",
                "Pot_Brown_XL_Broken", "Pot_Brown_Lg_Broken", "Pot_Brown_Md_Broken",
                "Pot_Green_XL_Broken", "Pot_Green_Lg_Broken", "Pot_Green_Md_Broken"
            };

            foreach (string propName in solidStaticToSync)
                EnsureStaticPrefabSolidCollider($"{PrefabsPath}/{propName}.prefab", propName);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[RF Catacombs] Synced solid BoxCollider2D on CandleA, CandleB, broken pots, and sarcophagi.");
        }

        private static void SetAnimatedPrefabSolidCollider(string prefabPath, Vector2 size, Vector2 offset)
        {
            if (!File.Exists(prefabPath))
                return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return;

            try
            {
                var col = root.GetComponent<BoxCollider2D>();
                if (col == null)
                    col = root.AddComponent<BoxCollider2D>();
                col.isTrigger = false;
                col.size = size;
                col.offset = offset;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureStaticPrefabSolidCollider(string prefabPath, string propName)
        {
            if (!File.Exists(prefabPath))
                return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return;

            try
            {
                var sr = root.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    var col = root.GetComponent<BoxCollider2D>();
                    if (col == null)
                        col = root.AddComponent<BoxCollider2D>();
                    col.isTrigger = false;
                    ApplyStaticPropColliderBounds(col, propName, sr.sprite.bounds);
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Tools/RF Catacombs/Build Everything")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before building CatacombsScene.");
                return;
            }

            try
            {
                EnsureFolders();
                ConfigureSingleSprites();
                SliceMainTileset();
                SliceDecorativeSprites();
                AssetDatabase.Refresh();

                BuildTilesAndPalette();
                BuildAnimations();
                BuildPrefabs();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                BuildScene();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                PlayerBuilder.EnsurePlayerInGameplayScene();
                AudioBuilder.EnsureMusicInGameplayScene();
                HealthBarBuilder.EnsureHealthBarInGameplayScene();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[RF Catacombs] Build completed cleanly -> " + ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Build failed: " + ex);
                throw;
            }
        }

        private static void EnsureFolders()
        {
            CreateFolderIfMissing("Assets/Scenes");
            CreateFolderIfMissing(TilesPath);
            CreateFolderIfMissing(PalettesPath);
            CreateFolderIfMissing(AnimsPath);
            CreateFolderIfMissing(PrefabsPath);
        }

        private static void CreateFolderIfMissing(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;
            var parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            var name = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                CreateFolderIfMissing(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static void ApplyPixelArtSettings(TextureImporter importer, SpriteImportMode mode, Vector2? singlePivot = null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = TilePx;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;

            if (mode == SpriteImportMode.Single && singlePivot.HasValue)
            {
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = singlePivot.Value;
                importer.SetTextureSettings(settings);
            }
        }

        private static void ConfigureSingleSprites()
        {
            ConfigureAnimFolder("CandleA", "candleA_0", 1, 4, new Vector2(0.5f, 0.0f));
            ConfigureAnimFolder("CandleB", "candleB_0", 1, 4, new Vector2(0.5f, 0.0f));
            ConfigureAnimFolder("Torch", "torch_", 1, 4, new Vector2(0.5f, 0.5f));
            ConfigureAnimFolder("Spike", "spike_", 0, 4, new Vector2(0.5f, 0.0f));
        }

        private static void ConfigureAnimFolder(string folder, string prefix, int startIdx, int endIdx, Vector2 pivot)
        {
            for (int i = startIdx; i <= endIdx; i++)
            {
                string path = $"{SpritesPath}/Animated/{folder}/{prefix}{i}.png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                ApplyPixelArtSettings(importer, SpriteImportMode.Single, pivot);
                importer.SaveAndReimport();
            }
        }

        private static void SliceMainTileset()
        {
            var importer = AssetImporter.GetAtPath(MainTilesetPng) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing tileset texture at " + MainTilesetPng);

            ApplyPixelArtSettings(importer, SpriteImportMode.Multiple);
            importer.SaveAndReimport();

            // Read raw PNG bytes into a temporary Texture2D so we never depend on importer.isReadable
            byte[] pngBytes = File.ReadAllBytes(MainTilesetPng);
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(tempTex, pngBytes, false);
            Color32[] pixels = tempTex.GetPixels32();
            int tw = tempTex.width;
            UnityEngine.Object.DestroyImmediate(tempTex);

            var rects = new List<SpriteRect>();

            for (int ur = GridRows - 1; ur >= 0; ur--)
            {
                for (int col = 0; col < GridCols; col++)
                {
                    int px = col * TilePx;
                    int py = ur * TilePx;
                    if (!HasOpaquePixel(pixels, tw, px, py, TilePx, TilePx))
                        continue;

                    rects.Add(new SpriteRect
                    {
                        name = $"tile_{col}_{ur}",
                        rect = new Rect(px, py, TilePx, TilePx),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = GUID.Generate()
                    });
                }
            }

            ApplySpriteRects(importer, rects.ToArray());
            importer.SaveAndReimport();
        }

        private static bool HasOpaquePixel(Color32[] pixels, int tw, int x, int y, int w, int h)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int row = (y + dy) * tw;
                for (int dx = 0; dx < w; dx++)
                {
                    if (pixels[row + x + dx].a > 0)
                        return true;
                }
            }
            return false;
        }

        private struct PropDef
        {
            public string Name;
            public Rect Rect;
            public Vector2 Pivot;

            public PropDef(string name, int x, int unityY, int w, int h, float pivotX = 0.5f, float pivotY = 0.0f)
            {
                Name = name;
                Rect = new Rect(x, unityY, w, h);
                Pivot = new Vector2(pivotX, pivotY);
            }
        }

        private static void SliceDecorativeSprites()
        {
            var importer = AssetImporter.GetAtPath(DecorativePng) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing decorative texture at " + DecorativePng);

            ApplyPixelArtSettings(importer, SpriteImportMode.Multiple);
            importer.SaveAndReimport();

            var defs = new[]
            {
                // Pillars & Hanging Props (top row)
                new PropDef("Pillar_Skull",         1, 192, 13, 44),
                new PropDef("Pillar_Brazier",      17, 192, 14, 48),
                new PropDef("Pillar_BrokenTop",    32, 224, 16, 12, 0.5f, 0.5f),
                new PropDef("Pillar_BrokenBase",   33, 192, 13, 28),
                new PropDef("Pillar_Chained",      49, 192, 13, 42),
                new PropDef("Pillar_Tall",         65, 192, 13, 48),
                new PropDef("HangingBrazier_Empty",81, 208, 14, 32, 0.5f, 1.0f),
                new PropDef("HangingBrazier_Lit",  97, 208, 14, 32, 0.5f, 1.0f),
                new PropDef("Chains_Double",      113, 218, 14, 22, 0.5f, 1.0f),
                new PropDef("Chains_Short",       132, 218,  7, 22, 0.5f, 1.0f),
                new PropDef("Chains_Long",        148, 210,  7, 30, 0.5f, 1.0f),

                // Bones & Fragments
                new PropDef("Bones_Pair",         162, 225, 10, 11, 0.5f, 0.5f),
                new PropDef("Bones_Cluster",      178, 225, 13, 11, 0.5f, 0.5f),
                new PropDef("Bones_Single",       197, 226,  5,  9, 0.5f, 0.5f),
                new PropDef("Skull_Fragment",     212, 224,  5,  5, 0.5f, 0.5f),

                // Sarcophagi (Horizontal & Vertical variants)
                new PropDef("Sarcophagus_H_Cracked",   5, 160, 37, 27, 0.5f, 0.5f),
                new PropDef("Sarcophagus_H_Intact",    5, 128, 37, 27, 0.5f, 0.5f),
                new PropDef("Sarcophagus_H_Open",      5,  96, 37, 24, 0.5f, 0.5f),
                new PropDef("Sarcophagus_H_MossCrack", 5,  64, 37, 27, 0.5f, 0.5f),
                new PropDef("Sarcophagus_H_MossIntact",5,  32, 37, 27, 0.5f, 0.5f),
                new PropDef("Sarcophagus_H_MossOpen",  5,   0, 37, 24, 0.5f, 0.5f),
                new PropDef("Sarcophagus_V_Cracked",  55, 144, 18, 43, 0.5f, 0.5f),
                new PropDef("Sarcophagus_V_Intact",   87, 144, 18, 43, 0.5f, 0.5f),
                new PropDef("Sarcophagus_V_Open",     87,  96, 18, 38, 0.5f, 0.5f),

                // Chests (cleanly separated)
                new PropDef("Chest_Small_Closed_A", 130, 160, 12, 21),
                new PropDef("Chest_Small_Open_A",   130, 144, 12, 15),
                new PropDef("Chest_Large_Closed_A", 144, 160, 16, 25),
                new PropDef("Chest_Large_Open_A",   144, 144, 16, 16),
                new PropDef("Chest_Small_Closed_B", 170, 160, 12, 21),
                new PropDef("Chest_Small_Open_B",   170, 144, 12, 15),
                new PropDef("Chest_Large_Closed_B", 200, 160, 16, 25),
                new PropDef("Chest_Large_Open_B",   200, 144, 16, 16),

                // Brown Pots (intact + broken)
                new PropDef("Pot_Brown_XL",         144, 112, 16, 20),
                new PropDef("Pot_Brown_Lg",         162, 112, 12, 16),
                new PropDef("Pot_Brown_Md",         179, 112,  9, 15),
                new PropDef("Pot_Brown_Sm",         196, 112,  8, 12),
                new PropDef("Pot_Brown_XS",         212, 112,  8, 11),
                new PropDef("Pot_Brown_XL_Broken",  144,  96, 16, 13),
                new PropDef("Pot_Brown_Lg_Broken",  162,  96, 12, 12),
                new PropDef("Pot_Brown_Md_Broken",  179,  96,  9, 10),
                new PropDef("Pot_Brown_Sm_Broken",  196,  96,  8,  8),
                new PropDef("Pot_Brown_XS_Broken",  212,  96,  8,  9),

                // Green Pots (intact + broken)
                new PropDef("Pot_Green_XL",         144,  64, 16, 20),
                new PropDef("Pot_Green_Lg",         162,  64, 12, 16),
                new PropDef("Pot_Green_Md",         179,  64,  9, 15),
                new PropDef("Pot_Green_Sm",         196,  64,  8, 12),
                new PropDef("Pot_Green_XS",         212,  64,  8, 11),
                new PropDef("Pot_Green_XL_Broken",  144,  48, 16, 13),
                new PropDef("Pot_Green_Lg_Broken",  162,  48, 12, 12),
                new PropDef("Pot_Green_Md_Broken",  179,  48,  9, 10),
                new PropDef("Pot_Green_Sm_Broken",  196,  48,  8,  8),
                new PropDef("Pot_Green_XS_Broken",  212,  48,  8,  9),
            };

            var rects = new SpriteRect[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                rects[i] = new SpriteRect
                {
                    name = defs[i].Name,
                    rect = defs[i].Rect,
                    alignment = SpriteAlignment.Custom,
                    pivot = defs[i].Pivot,
                    spriteID = GUID.Generate()
                };
            }

            ApplySpriteRects(importer, rects);
            importer.SaveAndReimport();
        }

        private static void ApplySpriteRects(TextureImporter importer, SpriteRect[] rects)
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            // Preserve existing GUIDs by name if re-running
            var existing = new Dictionary<string, GUID>();
            var oldRects = dataProvider.GetSpriteRects();
            if (oldRects != null)
            {
                foreach (var r in oldRects)
                    existing[r.name] = r.spriteID;
            }

            foreach (var r in rects)
            {
                if (existing.TryGetValue(r.name, out var guid))
                    r.spriteID = guid;
            }

            dataProvider.SetSpriteRects(rects);

            var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                var pairs = new List<SpriteNameFileIdPair>(rects.Length);
                foreach (var r in rects)
                    pairs.Add(new SpriteNameFileIdPair(r.name, r.spriteID));
                nameFileIdProvider.SetNameFileIdPairs(pairs);
            }

            dataProvider.Apply();
        }

        private static Dictionary<Vector2Int, Tile> BuildTilesAndPalette()
        {
            var lookup = new Dictionary<Vector2Int, Tile>();
            var allSprites = AssetDatabase.LoadAllAssetsAtPath(MainTilesetPng);

            foreach (var obj in allSprites)
            {
                if (!(obj is Sprite sprite)) continue;
                // sprite.name is tile_{col}_{ur}
                var parts = sprite.name.Split('_');
                if (parts.Length != 3) continue;
                if (!int.TryParse(parts[1], out int col) || !int.TryParse(parts[2], out int ur)) continue;

                string tileAssetPath = $"{TilesPath}/{sprite.name}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(tileAssetPath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.Grid;
                    AssetDatabase.CreateAsset(tile, tileAssetPath);
                }
                else
                {
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.Grid;
                    EditorUtility.SetDirty(tile);
                }

                lookup[new Vector2Int(col, ur)] = tile;
            }

            // Build or refresh the Tile Palette prefab
            string palettePath = $"{PalettesPath}/RF_Catacombs_Palette.prefab";
            if (File.Exists(palettePath))
                AssetDatabase.DeleteAsset(palettePath);

            GameObject paletteAsset = GridPaletteUtility.CreateNewPalette(
                PalettesPath,
                "RF_Catacombs_Palette",
                GridLayout.CellLayout.Rectangle,
                GridPalette.CellSizing.Automatic,
                Vector3.one,
                GridLayout.CellSwizzle.XYZ);

            if (paletteAsset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(paletteAsset);
                var tm = instance.GetComponentInChildren<Tilemap>();
                if (tm != null)
                {
                    foreach (var kv in lookup)
                        tm.SetTile(new Vector3Int(kv.Key.x, kv.Key.y, 0), kv.Value);
                }
                PrefabUtility.ApplyPrefabInstance(instance, InteractionMode.AutomatedAction);
                UnityEngine.Object.DestroyImmediate(instance);
            }

            return lookup;
        }

        private static void BuildAnimations()
        {
            CreateSpriteAnimAndController("CandleA", LoadSprites("CandleA", "candleA_0", 1, 4), 8f, new[] { 0, 1, 2, 3 });
            CreateSpriteAnimAndController("CandleB", LoadSprites("CandleB", "candleB_0", 1, 4), 8f, new[] { 0, 1, 2, 3 });
            CreateSpriteAnimAndController("Torch", LoadSprites("Torch", "torch_", 1, 4), 10f, new[] { 0, 1, 2, 3 });
            CreateSpriteAnimAndController("Spike", LoadSprites("Spike", "spike_", 0, 4), 8f, new[] { 0, 0, 0, 1, 2, 3, 4, 4, 4, 3, 2, 1 });
        }

        private static List<Sprite> LoadSprites(string folder, string prefix, int startIdx, int endIdx)
        {
            var list = new List<Sprite>();
            for (int i = startIdx; i <= endIdx; i++)
            {
                string path = $"{SpritesPath}/Animated/{folder}/{prefix}{i}.png";
                var spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (spr != null) list.Add(spr);
            }
            return list;
        }

        private static void CreateSpriteAnimAndController(string animName, List<Sprite> sprites, float fps, int[] sequence)
        {
            string clipPath = $"{AnimsPath}/{animName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = fps;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };

            var keyframes = new ObjectReferenceKeyframe[sequence.Length];
            for (int i = 0; i < sequence.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[Mathf.Clamp(sequence[i], 0, sprites.Count - 1)]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            EditorUtility.SetDirty(clip);

            string ctrlPath = $"{AnimsPath}/{animName}.controller";
            if (File.Exists(ctrlPath))
                AssetDatabase.DeleteAsset(ctrlPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var state = controller.layers[0].stateMachine.AddState(animName);
            state.motion = clip;
            controller.layers[0].stateMachine.defaultState = state;
            EditorUtility.SetDirty(controller);
        }

        private static Dictionary<string, GameObject> BuildPrefabs()
        {
            var prefabs = new Dictionary<string, GameObject>();

            // Animated prefabs
            prefabs["Torch"] = CreateAnimatedPrefab("Torch",
                AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesPath}/Animated/Torch/torch_1.png"),
                $"{AnimsPath}/Torch.controller", 3,
                addLight: true, lightColor: new Color(1f, 0.58f, 0.22f), innerR: 0.4f, outerR: 4.8f, intensity: 1.35f, lightOffsetY: 0.2f);

            prefabs["CandleA"] = CreateAnimatedPrefab("CandleA",
                AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesPath}/Animated/CandleA/candleA_01.png"),
                $"{AnimsPath}/CandleA.controller", 4,
                addLight: true, lightColor: new Color(1f, 0.72f, 0.35f), innerR: 0.15f, outerR: 2.4f, intensity: 0.95f, lightOffsetY: 0.5f,
                addTriggerCollider: false, addSolidCollider: true, solidSize: new Vector2(0.45f, 0.36f), solidOffset: new Vector2(0f, 0.18f));

            prefabs["CandleB"] = CreateAnimatedPrefab("CandleB",
                AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesPath}/Animated/CandleB/candleB_01.png"),
                $"{AnimsPath}/CandleB.controller", 4,
                addLight: true, lightColor: new Color(1f, 0.72f, 0.35f), innerR: 0.2f, outerR: 2.8f, intensity: 1.05f, lightOffsetY: 0.5f,
                addTriggerCollider: false, addSolidCollider: true, solidSize: new Vector2(0.75f, 0.40f), solidOffset: new Vector2(0f, 0.20f));

            prefabs["Spike"] = CreateAnimatedPrefab("Spike",
                AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesPath}/Animated/Spike/spike_0.png"),
                $"{AnimsPath}/Spike.controller", 2,
                addLight: false, lightColor: Color.white, innerR: 0f, outerR: 0f, intensity: 0f, lightOffsetY: 0f,
                addTriggerCollider: true);

            // Load decorative sprites by name
            var decSprites = new Dictionary<string, Sprite>();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(DecorativePng))
            {
                if (obj is Sprite s) decSprites[s.name] = s;
            }

            // Static prop prefabs
            string[] solidProps =
            {
                "Pillar_Tall", "Pillar_Chained", "Pillar_Skull", "Pillar_Brazier", "Pillar_BrokenBase",
                "Sarcophagus_H_Intact", "Sarcophagus_H_Cracked", "Sarcophagus_H_Open",
                "Sarcophagus_H_MossIntact", "Sarcophagus_H_MossCrack", "Sarcophagus_H_MossOpen",
                "Sarcophagus_V_Intact", "Sarcophagus_V_Cracked", "Sarcophagus_V_Open",
                "Chest_Large_Closed_A", "Chest_Large_Open_A", "Chest_Small_Closed_A", "Chest_Small_Open_A",
                "Pot_Brown_XL", "Pot_Brown_Lg", "Pot_Brown_Md", "Pot_Green_XL", "Pot_Green_Lg", "Pot_Green_Md",
                "Pot_Brown_XL_Broken", "Pot_Brown_Lg_Broken", "Pot_Brown_Md_Broken",
                "Pot_Green_XL_Broken", "Pot_Green_Lg_Broken", "Pot_Green_Md_Broken"
            };

            foreach (var pName in solidProps)
            {
                if (!decSprites.TryGetValue(pName, out var spr)) continue;
                bool isLitBrazier = pName == "Pillar_Brazier";
                prefabs[pName] = CreateStaticPropPrefab(pName, spr, 3, addCollider: true, isLitBrazier: isLitBrazier);
            }

            string[] nonSolidProps =
            {
                "HangingBrazier_Empty", "HangingBrazier_Lit", "Chains_Double", "Chains_Short", "Chains_Long",
                "Bones_Pair", "Bones_Cluster", "Bones_Single", "Skull_Fragment", "Pillar_BrokenTop"
            };

            foreach (var pName in nonSolidProps)
            {
                if (!decSprites.TryGetValue(pName, out var spr)) continue;
                int order = pName.StartsWith("Hanging") || pName.StartsWith("Chains") ? 5 : 2;
                bool isLit = pName == "HangingBrazier_Lit";
                prefabs[pName] = CreateStaticPropPrefab(pName, spr, order, addCollider: false, isLitBrazier: isLit);
            }

            return prefabs;
        }

        private static GameObject CreateAnimatedPrefab(
            string name, Sprite initialSprite, string controllerPath, int sortingOrder,
            bool addLight, Color lightColor, float innerR, float outerR, float intensity, float lightOffsetY,
            bool addTriggerCollider = false, bool addSolidCollider = false,
            Vector2? solidSize = null, Vector2? solidOffset = null)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = initialSprite;
            sr.sortingOrder = sortingOrder;

            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);

            if (addTriggerCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(0.75f, 0.65f);
                col.offset = new Vector2(0f, 0.35f);
            }
            else if (addSolidCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = false;
                col.size = solidSize ?? new Vector2(0.55f, 0.38f);
                col.offset = solidOffset ?? new Vector2(0f, 0.19f);
            }

            if (addLight)
            {
                var lightGo = new GameObject("PointLight2D");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, lightOffsetY, 0f);
                var l2d = lightGo.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = lightColor;
                l2d.intensity = intensity;
                l2d.pointLightInnerRadius = innerR;
                l2d.pointLightOuterRadius = outerR;
                l2d.falloffIntensity = 0.6f;
            }

            string path = $"{PrefabsPath}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void ApplyStaticPropColliderBounds(BoxCollider2D col, string propName, Bounds bounds)
        {
            if (col == null)
                return;

            if (propName.StartsWith("Sarcophagus", StringComparison.Ordinal))
            {
                // Stone sarcophagi lie flat on the floor, so cover nearly the entire coffin footprint
                col.size = new Vector2(Mathf.Max(0.5f, bounds.size.x * 0.88f), Mathf.Max(0.6f, bounds.size.y * 0.84f));
                col.offset = new Vector2(bounds.center.x, bounds.center.y - 0.04f);
                return;
            }

            // Keep base footprint collider neat for tall 2.5D pillars, chests, and pots
            col.size = new Vector2(Mathf.Max(0.4f, bounds.size.x * 0.85f), Mathf.Min(bounds.size.y, 0.9f));
            col.offset = new Vector2(bounds.center.x, bounds.min.y + col.size.y * 0.5f);
        }

        private static GameObject CreateStaticPropPrefab(string name, Sprite sprite, int sortingOrder, bool addCollider, bool isLitBrazier)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            if (addCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = false;
                ApplyStaticPropColliderBounds(col, name, sprite.bounds);
            }

            if (isLitBrazier)
            {
                var lightGo = new GameObject("BrazierLight2D");
                lightGo.transform.SetParent(go.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, name.StartsWith("Hanging") ? -1.4f : 2.1f, 0f);
                var l2d = lightGo.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = new Color(0.55f, 0.85f, 1.0f);
                l2d.intensity = 1.0f;
                l2d.pointLightInnerRadius = 0.3f;
                l2d.pointLightOuterRadius = 3.6f;
                l2d.falloffIntensity = 0.6f;
            }

            string path = $"{PrefabsPath}/{name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Load tiles and prefabs AFTER NewScene so UnloadUnusedAssets cannot invalidate references
            var tiles = LoadTileDictionary();
            var prefabs = LoadPrefabDictionary();

            // Camera (frames the grand 11-zone Catacombs dungeon cleanly)
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(-0.5f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 37f;
            cam.backgroundColor = new Color(0.043f, 0.039f, 0.059f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            // Global 2D Light
            var globalLightGo = new GameObject("Global Light 2D");
            var globalLight = globalLightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.42f, 0.45f, 0.60f, 1f);
            globalLight.intensity = 0.40f;

            // Grid & Tilemap Layers
            var gridGo = new GameObject("Catacombs_Grid");
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = Vector3.one;

            var tmFloor = CreateTilemapLayer(gridGo.transform, "Floor", 0, addCollider: false);
            var tmFloorDetail = CreateTilemapLayer(gridGo.transform, "FloorDetail", 1, addCollider: false);
            var tmHazardPits = CreateTilemapLayer(gridGo.transform, "HazardPits", 1, addCollider: true, isTrigger: true);
            var tmWalls = CreateTilemapLayer(gridGo.transform, "Walls", 2, addCollider: true);
            var tmGhostGates = CreateTilemapLayer(gridGo.transform, "GhostGates", 3, addCollider: true);
            var tmWallTops = CreateTilemapLayer(gridGo.transform, "WallTops_Overlay", 5, addCollider: false);

            Tile T(int col, int ur) => tiles.TryGetValue(new Vector2Int(col, ur), out var t) ? t : null;

            void PaintBlock(Tilemap tm, int destX, int destY, int srcColStart, int srcUrBottom, int w, int h)
            {
                for (int dy = 0; dy < h; dy++)
                {
                    for (int dx = 0; dx < w; dx++)
                    {
                        var tile = T(srcColStart + dx, srcUrBottom + dy);
                        if (tile != null)
                            tm.SetTile(new Vector3Int(destX + dx, destY + dy, 0), tile);
                    }
                }
            }

            void FillFloorPattern(int xMin, int xMax, int yMin, int yMax, int srcCol, int srcUr, int pw, int ph)
            {
                for (int y = yMin; y <= yMax; y++)
                {
                    for (int x = xMin; x <= xMax; x++)
                    {
                        int dx = ((x - xMin) % pw + pw) % pw;
                        int dy = ((y - yMin) % ph + ph) % ph;
                        var tile = T(srcCol + dx, srcUr + dy);
                        if (tile != null)
                            tmFloor.SetTile(new Vector3Int(x, y, 0), tile);
                    }
                }
            }

            void PaintVerticalWall(int x, int yMin, int yMax, int srcCol, int width)
            {
                for (int y = yMin; y <= yMax; y++)
                    PaintBlock(tmWalls, x, y, srcCol, 30, width, 1);
            }

            // Clean 3-tile-thick stone divider: left trim (29), solid dark interior (5,35), right trim (25)
            void PaintDividerWall3(int xLeft, int yMin, int yMax)
            {
                var fill = T(5, 35) ?? T(5, 36);
                for (int y = yMin; y <= yMax; y++)
                {
                    PaintBlock(tmWalls, xLeft, y, 29, 30, 1, 1);
                    if (fill != null)
                        tmWalls.SetTile(new Vector3Int(xLeft + 1, y, 0), fill);
                    PaintBlock(tmWalls, xLeft + 2, y, 25, 30, 1, 1);
                }
            }

            void PaintSouthBorder(int xMin, int xMax, int y)
            {
                var wallEdge = T(5, 36);
                if (wallEdge == null) return;
                for (int x = xMin; x <= xMax; x++)
                {
                    tmWalls.SetTile(new Vector3Int(x, y, 0), wallEdge);
                    tmWallTops.SetTile(new Vector3Int(x, y, 0), wallEdge);
                }
            }

            // Uniform 6-tile-tall North Wall Bay (y .. y+5) across brick, niche, barred cell & cobweb variants
            void PaintNorthWallBay(int x, int y, int width, bool niche, bool cobwebOrBars, bool bars)
            {
                if (cobwebOrBars)
                {
                    int srcCol = bars ? 17 : 23;
                    for (int ox = 0; ox < width; ox += 4)
                    {
                        int w = Mathf.Min(4, width - ox);
                        PaintBlock(tmWalls, x + ox, y,     5,      28, w, 1); // 1-tile brick base
                        PaintBlock(tmWalls, x + ox, y + 1, srcCol, 24, w, 3); // 3-tile barred/cobweb bay
                        PaintBlock(tmWalls, x + ox, y + 4, 5,      32, w, 1); // 1-tile brick cornice
                        PaintBlock(tmWalls, x + ox, y + 5, 4,      36, w, 1); // 1-tile top stone cap
                    }
                }
                else
                {
                    int srcCol = niche ? 11 : 5;
                    for (int ox = 0; ox < width; ox += 4)
                    {
                        int w = Mathf.Min(4, width - ox);
                        PaintBlock(tmWalls, x + ox, y, srcCol, 28, w, 5);
                        PaintBlock(tmWalls, x + ox, y + 5, 4, 36, w, 1);
                    }
                }
            }

            // =========================================================================
            // 1. FLOOR LAYOUT (19-Zone Mega-Catacombs Citadel for Single-Level Game)
            // =========================================================================

            // --- ROW 0: Central & East/West Wings ---
            // Z1: Central Sanctum (-12..11, -9..8)
            FillFloorPattern(-12, 11, -9, 8, 52, 21, 2, 2);
            FillFloorPattern(-6, 5, -6, 5, 46, 24, 2, 3);
            FillFloorPattern(-15, -13, -2, 1, 49, 21, 2, 2);  // West main corridor
            FillFloorPattern(-15, -13,  4, 6, 49, 21, 2, 2);  // West Ghost Shortcut
            FillFloorPattern(12, 14, -2, 1, 49, 21, 2, 2);    // East main corridor
            FillFloorPattern(12, 14,  4, 6, 49, 21, 2, 2);    // East Ghost Shortcut
            FillFloorPattern(-2, 1, -18, -10, 49, 21, 2, 2);  // South corridor

            // Z2: West Prison Hall (-33..-16, -9..8)
            FillFloorPattern(-33, -16, -9, 8, 58, 10, 4, 4);
            FillFloorPattern(-36, -34, -2, 1, 49, 21, 2, 2);  // Z2 <-> Z8 corridor

            // Z3: East Treasure Vault (15..32, -9..8)
            FillFloorPattern(15, 32, -9, 8, 46, 10, 4, 4);
            FillFloorPattern(33, 35, -2, 1, 49, 21, 2, 2);    // Z3 <-> Z9 corridor

            // Z8: Far West Chamber (-54..-37, -11..10) + Z13 Extreme West (-69..-58, -11..10)
            FillFloorPattern(-54, -37, -11, 10, 58, 15, 2, 2);
            FillFloorPattern(-57, -55, -2, 1, 49, 21, 2, 2);  // Z8 <-> Z13 corridor
            FillFloorPattern(-69, -58, -11, 10, 58, 10, 4, 4);

            // Z9: Far East Reliquary (36..53, -11..10) + Z14 Extreme East (57..68, -11..10)
            FillFloorPattern(36, 53, -11, 10, 49, 15, 2, 2);
            FillFloorPattern(54, 56, -2, 1, 49, 21, 2, 2);    // Z9 <-> Z14 corridor
            FillFloorPattern(57, 68, -11, 10, 46, 10, 4, 4);

            // --- ROW +1: North Row (y = 19..30) ---
            // Z10: North Crown Hall (-12..11, 19..30)
            FillFloorPattern(-12, 11, 19, 30, 52, 24, 2, 3);
            FillFloorPattern(-15, -13, 23, 25, 49, 21, 2, 2); // Z5 <-> Z10
            FillFloorPattern( 12,  14, 23, 25, 49, 21, 2, 2); // Z10 <-> Z6

            // Z5: NW Crypt (-35..-16, 19..30) + stairs from Z2 (-25..-22, 9..18)
            FillFloorPattern(-35, -16, 19, 30, 58, 21, 2, 2);
            FillFloorPattern(-25, -22, 9, 18, 46, 21, 2, 2);
            FillFloorPattern(-38, -36, 23, 25, 49, 21, 2, 2); // Z5 <-> Z11

            // Z6: NE Royal Tomb (15..34, 19..30) + stairs from Z3 (21..24, 9..18)
            FillFloorPattern(15, 34, 19, 30, 46, 24, 2, 3);
            FillFloorPattern(21, 24, 9, 18, 46, 21, 2, 2);
            FillFloorPattern(35, 37, 23, 25, 49, 21, 2, 2);   // Z6 <-> Z12

            // Z11: Far NW Abyss Vault (-67..-39, 19..30) + Ghost Shortcut from Z8 (-48..-45, 11..18) + stairs from Z13 (-65..-62, 11..18)
            FillFloorPattern(-67, -39, 19, 30, 58, 15, 2, 2);
            FillFloorPattern(-48, -45, 11, 18, 49, 21, 2, 2);
            FillFloorPattern(-65, -62, 11, 18, 46, 21, 2, 2);

            // Z12: Far NE Shrine Vault (38..66, 19..30) + Ghost Shortcut from Z9 (44..47, 11..18) + stairs from Z14 (61..64, 11..18)
            FillFloorPattern(38, 66, 19, 30, 49, 15, 2, 2);
            FillFloorPattern(44, 47, 11, 18, 49, 21, 2, 2);
            FillFloorPattern(61, 64, 11, 18, 46, 21, 2, 2);

            // --- ROW +2: Northern Apex Throne Vault (y = 39..48) ---
            // Z15: Northern Final Sanctum (-24..23, 39..48)
            FillFloorPattern(-24, 23, 39, 48, 46, 24, 2, 3);
            FillFloorPattern(-6, 5, 40, 47, 52, 24, 2, 3);
            FillFloorPattern(-2, 1, 31, 38, 46, 21, 2, 2);    // Grand Stairs from Z10
            FillFloorPattern(-23, -20, 31, 38, 49, 21, 2, 2); // West Ghost Shortcut from Z5
            FillFloorPattern( 19,  22, 31, 38, 49, 21, 2, 2); // East Ghost Shortcut from Z6

            // --- ROW -1: South Row (y = -34..-19) ---
            // Z4: South Abyssal Crossroads (-15..14, -34..-19)
            FillFloorPattern(-15, 14, -34, -19, 52, 15, 2, 2);
            FillFloorPattern(-5, 4, -34, -19, 46, 21, 2, 2);

            // Z7A: SW Catacomb Cellar (-42..-19, -34..-19) + Z17 Far SW Gauntlet (-67..-46, -34..-19)
            FillFloorPattern(-42, -19, -34, -19, 58, 15, 2, 2);
            FillFloorPattern(-18, -16, -27, -24, 49, 21, 2, 2);
            FillFloorPattern(-25, -22, -18, -10, 49, 21, 2, 2); // Vertical Ghost Shortcut to Z2
            FillFloorPattern(-45, -43, -27, -24, 49, 21, 2, 2); // Z7A <-> Z17
            FillFloorPattern(-67, -46, -34, -19, 58, 10, 4, 4);
            FillFloorPattern(-65, -62, -18, -12, 49, 21, 2, 2); // Z17 <-> Z13

            // Z7B: SE Reliquary (18..41, -34..-19) + Z18 Far SE Crypt (45..66, -34..-19)
            FillFloorPattern(18, 41, -34, -19, 49, 15, 2, 2);
            FillFloorPattern(15, 17, -27, -24, 49, 21, 2, 2);
            FillFloorPattern(21, 24, -18, -10, 49, 21, 2, 2);  // Vertical Ghost Shortcut to Z3
            FillFloorPattern(42, 44, -27, -24, 49, 21, 2, 2);  // Z7B <-> Z18
            FillFloorPattern(45, 66, -34, -19, 46, 10, 4, 4);
            FillFloorPattern(61, 64, -18, -12, 49, 21, 2, 2);  // Z18 <-> Z14

            // --- ROW -2: Deep Abyssal Catacombs (y = -52..-43) ---
            // Z16: Deep Abyssal Catacombs (-26..25, -52..-43)
            FillFloorPattern(-26, 25, -52, -43, 52, 15, 2, 2);
            FillFloorPattern(-6, 5, -52, -43, 46, 21, 2, 2);
            FillFloorPattern(-2, 1, -42, -35, 49, 21, 2, 2);   // Z4 <-> Z16 South Abyss Bridge
            FillFloorPattern(-25, -22, -42, -35, 49, 21, 2, 2);// Ghost Shortcut Z7A <-> Z16
            FillFloorPattern( 21,  24, -42, -35, 49, 21, 2, 2);// Ghost Shortcut Z7B <-> Z16

            // =========================================================================
            // 2. FLOOR DETAILS & LETHAL PIT HAZARDS
            // =========================================================================
            PaintBlock(tmFloorDetail, -3, -3, 30, 22, 6, 6);   // Z1 6x6 Grate
            PaintBlock(tmFloorDetail, -3, 22, 30, 22, 6, 6);   // Z10 6x6 Grate
            PaintBlock(tmFloorDetail, -3, -50, 30, 22, 6, 6);  // Z16 Deep 6x6 Grate
            PaintBlock(tmFloorDetail, -30, -5, 31, 17, 2, 2);
            PaintBlock(tmFloorDetail, -48, -5, 31, 17, 2, 2);
            PaintBlock(tmFloorDetail, -64, -5, 31, 17, 2, 2);
            PaintBlock(tmFloorDetail,  44, -5, 31, 20, 2, 2);
            PaintBlock(tmFloorDetail,  62, -5, 31, 20, 2, 2);

            // 11 Lethal Abyss Pits & Wells on HazardPits (Trigger Colliders)
            PaintBlock(tmHazardPits,  25, -6, 39, 12, 4, 4);   // Z3 East Vault Well
            PaintBlock(tmHazardPits, -32, 23, 39, 12, 4, 4);   // Z5 NW Crypt Well
            PaintBlock(tmHazardPits,  28, 23, 39, 12, 4, 4);   // Z6 NE Tomb Well
            PaintBlock(tmHazardPits, -18, 42, 39, 12, 4, 4);   // Z15 Apex West Well
            PaintBlock(tmHazardPits,  14, 42, 39, 12, 4, 4);   // Z15 Apex East Well
            PaintBlock(tmHazardPits, -60, 21, 37, 17, 8, 7);   // Z11 Far NW Cross Abyss Pit
            PaintBlock(tmHazardPits,  51, 21, 37, 17, 8, 7);   // Z12 Far NE Cross Abyss Pit
            PaintBlock(tmHazardPits, -14, -30, 37, 17, 8, 7);  // Z4 South Crossroads West Chasm
            PaintBlock(tmHazardPits,   6, -30, 37, 17, 8, 7);  // Z4 South Crossroads East Chasm
            PaintBlock(tmHazardPits, -20, -51, 37, 17, 8, 7);  // Z16 Deep Abyss West Chasm
            PaintBlock(tmHazardPits,  12, -51, 37, 17, 8, 7);  // Z16 Deep Abyss East Chasm

            // Walkable Grand Stairs connecting tiers
            PaintBlock(tmFloorDetail, -25,  9, 55, 33, 4, 5);  // Z2 -> Z5
            PaintBlock(tmFloorDetail,  21,  9, 55, 33, 4, 5);  // Z3 -> Z6
            PaintBlock(tmFloorDetail, -65, 11, 55, 33, 4, 5);  // Z13 -> Z11
            PaintBlock(tmFloorDetail,  61, 11, 55, 33, 4, 5);  // Z14 -> Z12
            PaintBlock(tmFloorDetail,  -2, 31, 55, 33, 4, 5);  // Z10 -> Z15 Apex

            // Rubble patches
            PaintBlock(tmFloorDetail, -10, -7, 17, 16, 2, 2);
            PaintBlock(tmFloorDetail,   8, -7, 24, 15, 2, 2);
            PaintBlock(tmFloorDetail, -42, 22, 17, 16, 2, 2);
            PaintBlock(tmFloorDetail,  30, -30, 24, 15, 2, 2);

            // =========================================================================
            // 3. WALLS, PORTALS & 11 GHOST-PASSABLE SHORTCUT GATES
            // =========================================================================

            // --- Z1 Central Sanctum ---
            PaintNorthWallBay(-12, 9, 9, niche: false, cobwebOrBars: false, bars: false);
            PaintBlock(tmWalls, -3, 9, 9, 28, 1, 6);
            PaintBlock(tmWalls, -2, 9, 40, 34, 5, 6);
            PaintBlock(tmWalls,  3, 9, 10, 28, 1, 6);
            PaintNorthWallBay(4, 9, 8, niche: true, cobwebOrBars: false, bars: false);
            PaintSouthBorder(-12, -3, -10);
            PaintSouthBorder(2, 11, -10);

            // --- Z2 West Prison Hall & Z3 East Treasure Vault ---
            PaintNorthWallBay(-33, 9, 7, niche: false, cobwebOrBars: true, bars: true);
            PaintNorthWallBay(-21, 9, 6, niche: false, cobwebOrBars: true, bars: false);
            PaintBlock(tmGhostGates, -32, 1, 31, 33, 6, 5); // GhostGate #3: Prison Cell
            PaintSouthBorder(-33, -26, -10);
            PaintSouthBorder(-21, -16, -10);

            PaintNorthWallBay(15, 9, 5, niche: true, cobwebOrBars: false, bars: false);
            PaintBlock(tmWalls, 20, 9, 9, 28, 1, 5);
            PaintNorthWallBay(25, 9, 8, niche: false, cobwebOrBars: true, bars: false);
            PaintSouthBorder(15, 20, -10);
            PaintSouthBorder(25, 32, -10);

            // --- Z1 <-> Z2 & Z1 <-> Z3 Dividers (Main + Upper GhostGate #1 & #2) ---
            PaintDividerWall3(-15, 7, 9);
            PaintDividerWall3(-15, 2, 3);
            PaintDividerWall3(-15, -9, -3);
            PaintBlock(tmWallTops, -15, 2, 26, 37, 3, 2);
            PaintBlock(tmWallTops, -15, 7, 26, 37, 3, 2);
            PaintBlock(tmGhostGates, -15, 4, 37, 33, 2, 3); // GhostGate #1 cleanly inside 4..6 doorway

            PaintDividerWall3(12, 7, 9);
            PaintDividerWall3(12, 2, 3);
            PaintDividerWall3(12, -9, -3);
            PaintBlock(tmWallTops, 12, 2, 26, 37, 3, 2);
            PaintBlock(tmWallTops, 12, 7, 26, 37, 3, 2);
            PaintBlock(tmGhostGates, 12, 4, 37, 33, 2, 3); // GhostGate #2 cleanly inside 4..6 doorway

            // --- Z2 <-> Z8 & Z3 <-> Z9 Dividers ---
            PaintDividerWall3(-36, 2, 9);
            PaintDividerWall3(-36, -9, -3);
            PaintBlock(tmWallTops, -36, 2, 26, 37, 3, 2);

            PaintDividerWall3(33, 2, 9);
            PaintDividerWall3(33, -9, -3);
            PaintBlock(tmWallTops, 33, 2, 26, 37, 3, 2);

            // --- Z8 Far West & Z13 Extreme West ---
            PaintNorthWallBay(-54, 11, 5, niche: false, cobwebOrBars: true, bars: true);
            PaintNorthWallBay(-44, 11, 8, niche: false, cobwebOrBars: true, bars: false);
            PaintBlock(tmGhostGates, -48, 12, 32, 33, 4, 5); // GhostGate #6: Z8 -> Z11
            PaintSouthBorder(-54, -37, -12);

            PaintDividerWall3(-57, 2, 10);
            PaintDividerWall3(-57, -11, -3);
            PaintBlock(tmWallTops, -57, 2, 26, 37, 3, 2);
            PaintNorthWallBay(-69, 11, 3, niche: false, cobwebOrBars: true, bars: true);
            PaintNorthWallBay(-61, 11, 3, niche: false, cobwebOrBars: true, bars: false);
            PaintVerticalWall(-71, -11, 11, 1, 2);
            PaintSouthBorder(-69, -66, -12);
            PaintSouthBorder(-61, -58, -12);

            // --- Z9 Far East & Z14 Extreme East ---
            PaintNorthWallBay(36, 11, 7, niche: true, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(48, 11, 6, niche: false, cobwebOrBars: true, bars: false);
            PaintBlock(tmGhostGates, 44, 12, 32, 33, 4, 5); // GhostGate #7: Z9 -> Z12
            PaintSouthBorder(36, 53, -12);

            PaintDividerWall3(54, 2, 10);
            PaintDividerWall3(54, -11, -3);
            PaintBlock(tmWallTops, 54, 2, 26, 37, 3, 2);
            PaintNorthWallBay(57, 11, 3, niche: true, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(65, 11, 4, niche: false, cobwebOrBars: true, bars: false);
            PaintVerticalWall(69, -11, 11, 17, 2);
            PaintSouthBorder(57, 60, -12);
            PaintSouthBorder(65, 68, -12);

            // --- ROW +1: Z11, Z5, Z10, Z6, Z12 (y = 19..30) ---
            // Z11 (-67..-39)
            PaintNorthWallBay(-67, 31, 12, niche: false, cobwebOrBars: true, bars: true);
            PaintNorthWallBay(-55, 31, 17, niche: false, cobwebOrBars: true, bars: false);
            PaintVerticalWall(-69, 19, 32, 1, 2);
            PaintVerticalWall(-66, 12, 18, 25, 1); PaintVerticalWall(-61, 12, 18, 29, 1);
            PaintVerticalWall(-49, 12, 18, 25, 1); PaintVerticalWall(-44, 12, 18, 29, 1);
            PaintSouthBorder(-67, -66, 18); PaintSouthBorder(-61, -49, 18); PaintSouthBorder(-44, -39, 18);

            // Z11 <-> Z5 Divider
            PaintDividerWall3(-38, 26, 31);
            PaintDividerWall3(-38, 19, 22);
            PaintBlock(tmWallTops, -38, 26, 26, 37, 3, 2);

            // Z5 (-35..-16)
            PaintNorthWallBay(-35, 31, 11, niche: false, cobwebOrBars: true, bars: false);
            PaintNorthWallBay(-19, 31,  4, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(-26, 10, 18, 25, 1); PaintVerticalWall(-21, 10, 18, 29, 1);
            PaintSouthBorder(-35, -26, 18); PaintSouthBorder(-21, -16, 18);

            // Z5 <-> Z10 Divider
            PaintDividerWall3(-15, 26, 31);
            PaintDividerWall3(-15, 19, 22);
            PaintBlock(tmWallTops, -15, 26, 26, 37, 3, 2);

            // Z10 (-12..11)
            PaintNorthWallBay(-12, 31, 9, niche: false, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(  2, 31, 10, niche: true, cobwebOrBars: false, bars: false);
            PaintSouthBorder(-12, 11, 18);

            // Z10 <-> Z6 Divider
            PaintDividerWall3(12, 26, 31);
            PaintDividerWall3(12, 19, 22);
            PaintBlock(tmWallTops, 12, 26, 26, 37, 3, 2);

            // Z6 (15..34)
            PaintNorthWallBay(15, 31, 3, niche: true, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(23, 31, 12, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(20, 10, 18, 25, 1); PaintVerticalWall(25, 10, 18, 29, 1);
            PaintSouthBorder(15, 20, 18); PaintSouthBorder(25, 34, 18);

            // Z6 <-> Z12 Divider
            PaintDividerWall3(35, 26, 31);
            PaintDividerWall3(35, 19, 22);
            PaintBlock(tmWallTops, 35, 26, 26, 37, 3, 2);

            // Z12 (38..66)
            PaintNorthWallBay(38, 31, 14, niche: true, cobwebOrBars: false, bars: false);
            PaintBlock(tmWalls, 52, 31, 40, 34, 5, 6);
            PaintNorthWallBay(57, 31, 10, niche: false, cobwebOrBars: true, bars: false);
            PaintVerticalWall(67, 19, 32, 17, 2);
            PaintVerticalWall(43, 12, 18, 25, 1); PaintVerticalWall(48, 12, 18, 29, 1);
            PaintVerticalWall(60, 12, 18, 25, 1); PaintVerticalWall(65, 12, 18, 29, 1);
            PaintSouthBorder(38, 43, 18); PaintSouthBorder(48, 60, 18); PaintSouthBorder(65, 66, 18);

            // --- ROW +2: Z15 Northern Apex Throne Vault (-24..23, y = 39..48) ---
            PaintVerticalWall(-3, 31, 38, 25, 1);  PaintVerticalWall( 2, 31, 38, 29, 1);
            PaintVerticalWall(-24, 31, 38, 25, 1); PaintVerticalWall(-19, 31, 38, 29, 1);
            PaintVerticalWall( 18, 31, 38, 25, 1); PaintVerticalWall( 23, 31, 38, 29, 1);
            PaintBlock(tmGhostGates, -23, 32, 32, 33, 4, 5); // GhostGate #8: Z5 -> Apex
            PaintBlock(tmGhostGates,  19, 32, 32, 33, 4, 5); // GhostGate #9: Z6 -> Apex
            PaintNorthWallBay(-24, 49, 21, niche: true, cobwebOrBars: false, bars: false);
            PaintBlock(tmWalls, -3, 49, 9, 28, 1, 6);
            PaintBlock(tmWalls, -2, 49, 40, 34, 5, 6);       // Final Apex Throne Portal
            PaintBlock(tmWalls,  3, 49, 10, 28, 1, 6);
            PaintNorthWallBay(4, 49, 20, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(-26, 39, 50, 1, 2);
            PaintVerticalWall( 24, 39, 50, 17, 2);
            PaintSouthBorder(-24, -24, 38); PaintSouthBorder(-19, -3, 38);
            PaintSouthBorder(2, 18, 38); PaintSouthBorder(23, 23, 38);

            // --- ROW -1: Z17, Z7A, Z4, Z7B, Z18 (y = -34..-19) ---
            // Z4 (-15..14)
            PaintVerticalWall(-3, -18, -10, 25, 1); PaintVerticalWall(2, -18, -10, 29, 1);
            PaintBlock(tmWallTops, -3, -11, 25, 37, 3, 2);
            PaintBlock(tmWallTops,  0, -11, 27, 37, 3, 2);
            PaintNorthWallBay(-15, -18, 12, niche: false, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(  3, -18, 12, niche: true,  cobwebOrBars: false, bars: false);
            PaintSouthBorder(-15, -3, -35); PaintSouthBorder(2, 14, -35);

            // Z7A (-42..-19)
            PaintDividerWall3(-18, -23, -18);
            PaintDividerWall3(-18, -34, -28);
            PaintBlock(tmWallTops, -18, -23, 26, 37, 3, 2);
            PaintNorthWallBay(-42, -18, 16, niche: false, cobwebOrBars: true, bars: true);
            PaintVerticalWall(-26, -18, -10, 25, 1); PaintVerticalWall(-21, -18, -10, 29, 1);
            PaintBlock(tmGhostGates, -25, -16, 32, 33, 4, 5); // GhostGate #4: Z2 <-> Z7A
            PaintNorthWallBay(-20, -18, 2, niche: false, cobwebOrBars: true, bars: false);
            PaintSouthBorder(-42, -26, -35); PaintSouthBorder(-21, -19, -35);

            // Z7A <-> Z17 Divider
            PaintDividerWall3(-45, -23, -18);
            PaintDividerWall3(-45, -34, -28);
            PaintBlock(tmWallTops, -45, -23, 26, 37, 3, 2);

            // Z17 (-67..-46)
            PaintNorthWallBay(-60, -18, 14, niche: false, cobwebOrBars: true, bars: false);
            PaintVerticalWall(-67, -18, -12, 1, 1);
            PaintVerticalWall(-66, -18, -12, 25, 1); PaintVerticalWall(-61, -18, -12, 29, 1);
            PaintVerticalWall(-46, -18, -13, 25, 1);
            PaintBlock(tmWallTops, -66, -13, 25, 37, 3, 2);
            PaintBlock(tmWallTops, -63, -13, 27, 37, 3, 2);
            PaintVerticalWall(-69, -34, -15, 1, 2);
            PaintSouthBorder(-67, -46, -35);

            // Z7B (18..41)
            PaintDividerWall3(15, -23, -18);
            PaintDividerWall3(15, -34, -28);
            PaintBlock(tmWallTops, 15, -23, 26, 37, 3, 2);
            PaintNorthWallBay(18, -18, 2, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(20, -18, -10, 25, 1); PaintVerticalWall(25, -18, -10, 29, 1);
            PaintBlock(tmGhostGates, 21, -16, 32, 33, 4, 5); // GhostGate #5: Z3 <-> Z7B
            PaintNorthWallBay(26, -18, 16, niche: true, cobwebOrBars: false, bars: false);
            PaintSouthBorder(18, 20, -35); PaintSouthBorder(25, 41, -35);

            // Z7B <-> Z18 Divider
            PaintDividerWall3(42, -23, -18);
            PaintDividerWall3(42, -34, -28);
            PaintBlock(tmWallTops, 42, -23, 26, 37, 3, 2);

            // Z18 (45..66)
            PaintNorthWallBay(45, -18, 15, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(60, -18, -12, 25, 1); PaintVerticalWall(65, -18, -12, 29, 1);
            PaintVerticalWall(66, -18, -12, 17, 1);
            PaintBlock(tmWallTops, 60, -13, 25, 37, 3, 2);
            PaintBlock(tmWallTops, 63, -13, 27, 37, 3, 2);
            PaintVerticalWall(67, -34, -15, 17, 2);
            PaintSouthBorder(45, 66, -35);

            // --- ROW -2: Z16 Deep Abyssal Catacombs (-26..25, y = -52..-43) ---
            PaintVerticalWall(-3, -42, -35, 25, 1);  PaintVerticalWall( 2, -42, -35, 29, 1);
            PaintVerticalWall(-26, -42, -35, 25, 1); PaintVerticalWall(-21, -42, -35, 29, 1);
            PaintVerticalWall( 20, -42, -35, 25, 1); PaintVerticalWall( 25, -42, -35, 29, 1);
            PaintBlock(tmGhostGates, -25, -40, 32, 33, 4, 5); // GhostGate #10: Z7A -> Deep
            PaintBlock(tmGhostGates,  21, -40, 32, 33, 4, 5); // GhostGate #11: Z7B -> Deep
            PaintNorthWallBay(-20, -42, 17, niche: false, cobwebOrBars: true, bars: false);
            PaintNorthWallBay(  3, -42, 17, niche: true,  cobwebOrBars: false, bars: false);
            PaintVerticalWall(-28, -52, -40, 1, 2);
            PaintVerticalWall( 26, -52, -40, 17, 2);
            PaintSouthBorder(-26, 25, -53);

            // =========================================================================
            // 3B. AUTOMATIC 8-NEIGHBOR PERIMETER SEAL (Guarantees zero map leaks!)
            // =========================================================================
            var sealTile = T(5, 35) ?? T(5, 36);
            if (sealTile != null)
            {
                tmFloor.CompressBounds();
                var floorBounds = tmFloor.cellBounds;
                int sealedCount = 0;
                for (int y = floorBounds.yMin; y <= floorBounds.yMax; y++)
                {
                    for (int x = floorBounds.xMin; x <= floorBounds.xMax; x++)
                    {
                        var p = new Vector3Int(x, y, 0);
                        if (!tmFloor.HasTile(p)) continue;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                var np = new Vector3Int(x + dx, y + dy, 0);
                                if (!tmFloor.HasTile(np) && !tmWalls.HasTile(np) && !tmGhostGates.HasTile(np))
                                {
                                    tmWalls.SetTile(np, sealTile);
                                    sealedCount++;
                                }
                            }
                        }
                    }
                }
                Debug.Log($"[RF Catacombs] Auto-sealed {sealedCount} perimeter cells.");
            }
            new GameObject("CleanArchitecture_v1").transform.SetParent(gridGo.transform);

            // =========================================================================
            // 4. PROPS, INCREASED TRAPS & 2D LIGHTING PLACEMENT
            // =========================================================================
            var zonesRoot = new GameObject("Zones");
            string[] zoneNames =
            {
                "Zone_Central_Sanctum", "Zone_West_Prison", "Zone_East_Vault",
                "Zone_FarWest_Chamber", "Zone_FarEast_Reliquary",
                "Zone_ExtremeWest_Dungeon", "Zone_ExtremeEast_Ossuary",
                "Zone_NW_Crypt", "Zone_NE_RoyalTomb", "Zone_North_Crown",
                "Zone_FarNW_Abyss", "Zone_FarNE_Shrine", "Zone_North_Apex",
                "Zone_South_Crossroads", "Zone_SW_Cellar", "Zone_SE_Reliquary",
                "Zone_FarSW_Gauntlet", "Zone_FarSE_Gauntlet", "Zone_Deep_Abyss"
            };
            foreach (var zName in zoneNames)
                new GameObject(zName).transform.SetParent(zonesRoot.transform);

            var propsRoot = new GameObject("Props");
            var lightingProps = new GameObject("LightingProps");
            var trapsProps = new GameObject("Traps");
            var ghostShortcutsRoot = new GameObject("GhostShortcuts");
            var cryptProps = new GameObject("CryptProps");
            lightingProps.transform.SetParent(propsRoot.transform);
            trapsProps.transform.SetParent(propsRoot.transform);
            ghostShortcutsRoot.transform.SetParent(propsRoot.transform);
            cryptProps.transform.SetParent(propsRoot.transform);

            void Place(string key, Vector3 pos, Transform parent)
            {
                if (!prefabs.TryGetValue(key, out var pf)) return;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.SetParent(parent, false);
                inst.transform.position = pos;
            }

            void PlaceGhostMarker(string label, Vector3 pos)
            {
                var go = new GameObject(label);
                go.transform.SetParent(ghostShortcutsRoot.transform, false);
                go.transform.position = pos;
                var l2d = go.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = new Color(0.32f, 0.92f, 1.0f, 1f);
                l2d.intensity = 1.25f;
                l2d.pointLightInnerRadius = 0.25f;
                l2d.pointLightOuterRadius = 3.5f;
                l2d.falloffIntensity = 0.65f;
            }

            // Torches across all 19 zones
            Vector3[] torchPositions =
            {
                new Vector3(-3.0f, 11.2f, 0f), new Vector3( 3.0f, 11.2f, 0f),
                new Vector3(-9.5f, 11.2f, 0f), new Vector3( 9.5f, 11.2f, 0f),
                new Vector3(-30.0f, 10.6f, 0f), new Vector3(-19.0f, 10.6f, 0f),
                new Vector3( 17.5f, 10.6f, 0f), new Vector3( 29.0f, 10.6f, 0f),
                new Vector3(-51.0f, 12.2f, 0f), new Vector3(-40.5f, 12.2f, 0f),
                new Vector3( 39.5f, 12.2f, 0f), new Vector3( 50.5f, 12.2f, 0f),
                new Vector3(-67.0f, 12.2f, 0f), new Vector3(-59.5f, 12.2f, 0f),
                new Vector3( 58.5f, 12.2f, 0f), new Vector3( 66.5f, 12.2f, 0f),

                new Vector3(-60.0f, 32.6f, 0f), new Vector3(-46.0f, 32.6f, 0f),
                new Vector3(-31.0f, 32.6f, 0f), new Vector3(-18.0f, 32.6f, 0f),
                new Vector3( -8.5f, 33.0f, 0f), new Vector3(  8.5f, 33.0f, 0f),
                new Vector3( 17.0f, 32.6f, 0f), new Vector3( 29.0f, 32.6f, 0f),
                new Vector3( 45.0f, 32.6f, 0f), new Vector3( 52.0f, 33.2f, 0f), new Vector3( 57.0f, 33.2f, 0f), new Vector3( 63.0f, 32.6f, 0f),

                // Apex Throne Vault
                new Vector3(-18.0f, 51.2f, 0f), new Vector3(-9.0f, 51.2f, 0f),
                new Vector3( -3.0f, 51.2f, 0f), new Vector3( 3.0f, 51.2f, 0f),
                new Vector3(  9.0f, 51.2f, 0f), new Vector3(18.0f, 51.2f, 0f),

                // South Row & Deep Abyss
                new Vector3(-56.0f, -16.2f, 0f), new Vector3(-48.0f, -16.2f, 0f),
                new Vector3(-36.0f, -16.2f, 0f), new Vector3(-28.0f, -16.2f, 0f),
                new Vector3(-11.0f, -16.2f, 0f), new Vector3( -4.5f, -16.2f, 0f),
                new Vector3(  4.5f, -16.2f, 0f), new Vector3( 11.0f, -16.2f, 0f),
                new Vector3( 28.0f, -16.2f, 0f), new Vector3( 36.0f, -16.2f, 0f),
                new Vector3( 48.0f, -16.2f, 0f), new Vector3( 56.0f, -16.2f, 0f),
                new Vector3(-16.0f, -40.2f, 0f), new Vector3( -6.0f, -40.2f, 0f),
                new Vector3(  6.0f, -40.2f, 0f), new Vector3( 16.0f, -40.2f, 0f),
            };
            foreach (var p in torchPositions)
                Place("Torch", p, lightingProps.transform);

            // Candles
            Vector3[] candleBPos =
            {
                new Vector3(-3.8f,  2.8f, 0f), new Vector3( 3.8f,  2.8f, 0f),
                new Vector3(-3.8f, 27.8f, 0f), new Vector3( 3.8f, 27.8f, 0f),
                new Vector3(-5.0f, 44.5f, 0f), new Vector3( 5.0f, 44.5f, 0f),
                new Vector3(28.5f,  2.5f, 0f), new Vector3( 0.0f,-26.0f, 0f),
                new Vector3( 0.0f,-46.5f, 0f), new Vector3(36.0f,-25.0f, 0f)
            };
            foreach (var p in candleBPos) Place("CandleB", p, lightingProps.transform);

            Vector3[] candleAPos =
            {
                new Vector3(-3.8f, -3.4f, 0f), new Vector3( 3.8f, -3.4f, 0f),
                new Vector3(-26.0f,-6.5f, 0f), new Vector3(-42.0f, 24.0f, 0f),
                new Vector3(-48.0f,-5.0f, 0f), new Vector3( 48.0f, -5.0f, 0f),
                new Vector3(-64.0f, 0.0f, 0f), new Vector3( 64.0f,  0.0f, 0f),
                new Vector3(-56.0f,-27.0f,0f), new Vector3( 56.0f,-27.0f, 0f)
            };
            foreach (var p in candleAPos) Place("CandleA", p, lightingProps.transform);

            // Pillars
            Place("Pillar_Brazier", new Vector3(-7.5f,  3.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 7.5f,  3.5f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3(-7.5f, -5.5f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3( 7.5f, -5.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3(-7.0f, 27.0f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 7.0f, 27.0f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3(-8.5f, 43.0f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 8.5f, 43.0f, 0f), cryptProps.transform);
            Place("Pillar_Skull",   new Vector3(-4.5f,-21.5f, 0f), cryptProps.transform);
            Place("Pillar_Skull",   new Vector3( 4.5f,-21.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3(-4.5f,-30.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 4.5f,-30.5f, 0f), cryptProps.transform);
            Place("Pillar_Skull",   new Vector3(-5.0f,-45.0f, 0f), cryptProps.transform);
            Place("Pillar_Skull",   new Vector3( 5.0f,-45.0f, 0f), cryptProps.transform);
            Place("Pillar_Chained", new Vector3(-20.0f,-2.5f, 0f), cryptProps.transform);
            Place("Pillar_Chained", new Vector3(-61.0f,-3.0f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3( 60.0f,-3.0f, 0f), cryptProps.transform);

            // Hanging braziers & chains
            Place("HangingBrazier_Lit", new Vector3(-6.0f, 13.0f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3( 6.0f, 13.0f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3(-6.0f, 52.5f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3( 6.0f, 52.5f, 0f), lightingProps.transform);
            Place("Chains_Long",        new Vector3(-30.0f, 12.2f, 0f), cryptProps.transform);
            Place("Chains_Double",      new Vector3(-28.0f, 12.2f, 0f), cryptProps.transform);

            // 11 Spectral cyan markers highlighting each Ghostly Shortcut gate
            PlaceGhostMarker("GhostShortcut_SanctumWestDoor",   new Vector3(-13.5f,  4.5f, 0f));
            PlaceGhostMarker("GhostShortcut_SanctumEastDoor",   new Vector3( 13.0f,  4.5f, 0f));
            PlaceGhostMarker("GhostShortcut_PrisonCellGate",    new Vector3(-29.0f,  2.5f, 0f));
            PlaceGhostMarker("GhostShortcut_WestSouthGate",     new Vector3(-23.5f,-13.0f, 0f));
            PlaceGhostMarker("GhostShortcut_EastSouthGate",     new Vector3( 22.5f,-13.0f, 0f));
            PlaceGhostMarker("GhostShortcut_FarWestNorthGate",  new Vector3(-46.5f, 13.5f, 0f));
            PlaceGhostMarker("GhostShortcut_FarEastNorthGate",  new Vector3( 45.5f, 13.5f, 0f));
            PlaceGhostMarker("GhostShortcut_ApexWestGate",      new Vector3(-21.5f, 34.0f, 0f));
            PlaceGhostMarker("GhostShortcut_ApexEastGate",      new Vector3( 20.5f, 34.0f, 0f));
            PlaceGhostMarker("GhostShortcut_DeepWestGate",      new Vector3(-23.5f,-38.0f, 0f));
            PlaceGhostMarker("GhostShortcut_DeepEastGate",      new Vector3( 22.5f,-38.0f, 0f));

            // Increased Spike Traps & Obstacles (~72 Spikes across all 19 zones for single-level challenge!)
            Vector3[] spikePositions =
            {
                // Sacrifice pads next to all 11 Ghost Shortcut gates
                new Vector3(-11.5f,  4.5f, 0f), new Vector3( 11.0f,  4.5f, 0f),
                new Vector3(-29.0f, -0.5f, 0f), new Vector3(-27.5f, -0.5f, 0f),
                new Vector3(-23.5f, -8.5f, 0f), new Vector3( 22.5f, -8.5f, 0f),
                new Vector3(-46.5f,  9.5f, 0f), new Vector3( 45.5f,  9.5f, 0f),
                new Vector3(-21.5f, 29.5f, 0f), new Vector3( 20.5f, 29.5f, 0f),
                new Vector3(-23.5f,-33.5f, 0f), new Vector3( 22.5f,-33.5f, 0f),

                // Z1 Sanctum dais flanks + West/East/South corridors
                new Vector3(-5.0f,  0.5f, 0f), new Vector3(-5.0f, -1.5f, 0f),
                new Vector3( 5.0f,  0.5f, 0f), new Vector3( 5.0f, -1.5f, 0f),
                new Vector3(-13.5f,  0.5f, 0f), new Vector3(-14.5f, -1.0f, 0f), new Vector3(-13.5f, -2.0f, 0f),
                new Vector3( 12.5f,  0.5f, 0f), new Vector3( 13.5f, -1.0f, 0f), new Vector3( 12.5f, -2.0f, 0f),

                // Z2 <-> Z8 & Z3 <-> Z9 & Outer Wing corridors
                new Vector3(-34.5f,  0.2f, 0f), new Vector3(-35.5f, -1.5f, 0f),
                new Vector3( 33.5f,  0.2f, 0f), new Vector3( 34.5f, -1.5f, 0f),
                new Vector3(-56.0f,  0.2f, 0f), new Vector3(-55.5f, -1.5f, 0f),
                new Vector3( 55.0f,  0.2f, 0f), new Vector3( 54.5f, -1.5f, 0f),

                // Stairway gauntlets (Z2->Z5, Z3->Z6, Z13->Z11, Z14->Z12, Z10->Z15)
                new Vector3(-24.5f,  7.5f, 0f), new Vector3(-22.5f,  7.5f, 0f),
                new Vector3( 21.5f,  7.5f, 0f), new Vector3( 23.5f,  7.5f, 0f),
                new Vector3(-64.5f,  9.5f, 0f), new Vector3(-62.5f,  9.5f, 0f),
                new Vector3( 61.5f,  9.5f, 0f), new Vector3( 63.5f,  9.5f, 0f),
                new Vector3( -1.5f, 30.0f, 0f), new Vector3(  0.5f, 30.0f, 0f),

                // Row +1 Corridors & Pit Gauntlets (Z11, Z5, Z10, Z6, Z12)
                new Vector3(-37.0f, 24.5f, 0f), new Vector3(-36.5f, 23.0f, 0f),
                new Vector3(-14.0f, 24.5f, 0f), new Vector3(-13.5f, 23.0f, 0f),
                new Vector3( 12.5f, 24.5f, 0f), new Vector3( 13.5f, 23.0f, 0f),
                new Vector3( 35.5f, 24.5f, 0f), new Vector3( 36.5f, 23.0f, 0f),
                new Vector3(-51.5f, 23.0f, 0f), new Vector3(-51.5f, 25.0f, 0f),
                new Vector3( 49.5f, 23.0f, 0f), new Vector3( 49.5f, 25.0f, 0f),

                // Z15 Apex Throne Vault final gauntlet
                new Vector3(-11.5f, 41.5f, 0f), new Vector3(-11.5f, 45.5f, 0f),
                new Vector3( 11.5f, 41.5f, 0f), new Vector3( 11.5f, 45.5f, 0f),
                new Vector3( -2.5f, 41.5f, 0f), new Vector3(  2.5f, 41.5f, 0f),

                // South Crossroads Bridge & Side Wings (Z4, Z7A, Z7B, Z17, Z18)
                new Vector3( -1.5f,-13.5f, 0f), new Vector3(  0.5f,-15.5f, 0f),
                new Vector3( -3.0f,-21.5f, 0f), new Vector3(  2.0f,-21.5f, 0f),
                new Vector3( -1.0f,-25.5f, 0f), new Vector3(  1.5f,-28.5f, 0f),
                new Vector3(-17.0f,-25.0f, 0f), new Vector3(-16.5f,-26.5f, 0f),
                new Vector3( 16.0f,-25.0f, 0f), new Vector3( 16.5f,-26.5f, 0f),
                new Vector3(-44.0f,-25.0f, 0f), new Vector3( 43.0f,-25.0f, 0f),

                // Z16 Deep Abyssal Catacombs bridge & flanks
                new Vector3( -1.5f,-38.0f, 0f), new Vector3(  0.5f,-39.5f, 0f),
                new Vector3( -9.5f,-46.5f, 0f), new Vector3(  9.5f,-46.5f, 0f),
            };
            foreach (var p in spikePositions)
                Place("Spike", p, trapsProps.transform);

            // Reward chest inside barred West Prison cell
            Place("Chest_Small_Closed_A", new Vector3(-30.0f, 5.5f, 0f), cryptProps.transform);

            // Sarcophagi
            Place("Sarcophagus_V_Intact",     new Vector3( 29.5f,  1.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_V_Cracked",    new Vector3( 31.5f,  1.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Open",       new Vector3(-26.5f, -3.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_MossCrack",  new Vector3(-26.5f, -6.8f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",     new Vector3( -9.5f, 24.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",     new Vector3(  8.5f, 24.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_MossIntact", new Vector3(-42.0f, 26.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",     new Vector3( 42.0f, 26.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Open",       new Vector3(-64.0f, -6.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_V_Intact",     new Vector3( 65.5f, -6.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",     new Vector3(-13.5f, 44.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",     new Vector3( 12.5f, 44.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Open",       new Vector3(-55.5f,-26.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_V_Cracked",    new Vector3( 57.5f,-27.0f, 0f), cryptProps.transform);

            // Treasure Chests
            Place("Chest_Large_Closed_A", new Vector3( 28.5f,  4.5f, 0f), cryptProps.transform);
            Place("Chest_Small_Open_A",   new Vector3( 30.5f,  4.5f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3( -1.5f, 47.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3(  1.5f, 47.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3( -1.5f, 29.2f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3(  1.5f, 29.2f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3( 48.0f,  6.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3( 64.0f,  6.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3(-64.0f, 26.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3( 62.0f, 26.0f, 0f), cryptProps.transform);
            Place("Chest_Small_Closed_A", new Vector3(-58.0f,-22.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3( -7.5f,-44.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3(  7.5f,-44.0f, 0f), cryptProps.transform);

            // Pots, Broken Pots & Bones
            Place("Pot_Brown_XL",        new Vector3(-10.5f,  5.5f, 0f), cryptProps.transform);
            Place("Pot_Brown_Md",        new Vector3( -9.5f,  5.2f, 0f), cryptProps.transform);
            Place("Pot_Brown_Lg_Broken", new Vector3(  9.8f,  5.5f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-32.0f, -1.5f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-52.5f,  5.5f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-67.5f,  5.5f, 0f), cryptProps.transform);
            Place("Pot_Brown_Lg",        new Vector3( 17.0f,  4.5f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-58.5f,-29.0f, 0f), cryptProps.transform);
            Place("Pot_Brown_XL",        new Vector3( 58.5f,-22.0f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-22.5f, -5.0f, 0f), cryptProps.transform);
            Place("Bones_Pair",          new Vector3(-18.5f, -2.0f, 0f), cryptProps.transform);
            Place("Skull_Fragment",      new Vector3( -6.0f, -7.0f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-64.5f, 22.0f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-12.0f,-49.0f, 0f), cryptProps.transform);
            Place("Skull_Fragment",      new Vector3( 10.0f,-49.0f, 0f), cryptProps.transform);

            foreach (var tm in new[] { tmFloor, tmFloorDetail, tmHazardPits, tmWalls, tmGhostGates, tmWallTops })
            {
                tm.CompressBounds();
                tm.RefreshAllTiles();
                var tmc = tm.GetComponent<TilemapCollider2D>();
                if (tmc != null)
                {
                    tmc.ProcessTilemapChanges();
                    EditorUtility.SetDirty(tmc);
                }
                var comp = tm.GetComponent<CompositeCollider2D>();
                if (comp != null)
                {
                    comp.GenerateGeometry();
                    EditorUtility.SetDirty(comp);
                }
                EditorUtility.SetDirty(tm);
            }
            Physics2D.SyncTransforms();

            Debug.Log($"[RF Catacombs] Tile counts -> Floor={tmFloor.GetUsedTilesCount()}, FloorDetail={tmFloorDetail.GetUsedTilesCount()}, HazardPits={tmHazardPits.GetUsedTilesCount()}, Walls={tmWalls.GetUsedTilesCount()}, GhostGates={tmGhostGates.GetUsedTilesCount()}, WallTops={tmWallTops.GetUsedTilesCount()}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Dictionary<Vector2Int, Tile> LoadTileDictionary()
        {
            var dict = new Dictionary<Vector2Int, Tile>();
            string[] guids = AssetDatabase.FindAssets("t:Tile", new[] { TilesPath });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) continue;
                var parts = tile.name.Split('_');
                if (parts.Length == 3 && int.TryParse(parts[1], out int col) && int.TryParse(parts[2], out int ur))
                {
                    dict[new Vector2Int(col, ur)] = tile;
                }
            }
            return dict;
        }

        private static Dictionary<string, GameObject> LoadPrefabDictionary()
        {
            var dict = new Dictionary<string, GameObject>();
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsPath });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (pf != null)
                    dict[pf.name] = pf;
            }
            return dict;
        }

        private static Tilemap CreateTilemapLayer(Transform parent, string name, int sortingOrder, bool addCollider, bool isTrigger = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<Tilemap>();
            var tmr = go.AddComponent<TilemapRenderer>();
            tmr.sortingOrder = sortingOrder;

            if (addCollider)
            {
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
                var tmc = go.AddComponent<TilemapCollider2D>();
                tmc.compositeOperation = Collider2D.CompositeOperation.Merge;
                var comp = go.AddComponent<CompositeCollider2D>();
                comp.geometryType = CompositeCollider2D.GeometryType.Polygons;
                comp.generationType = CompositeCollider2D.GenerationType.Synchronous;
                comp.isTrigger = isTrigger;
            }

            return tm;
        }
    }
}
