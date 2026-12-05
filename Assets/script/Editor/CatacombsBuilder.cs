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
        private const string ScenePath = "Assets/Scenes/CatacombsScene.unity";

        private const string MainTilesetPng = SpritesPath + "/Tilesets/mainlevbuild.png";
        private const string DecorativePng = SpritesPath + "/Props/decorative.png";

        private const int TilePx = 16;
        private const int GridCols = 64;
        private const int GridRows = 40;

        static CatacombsBuilder()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += () =>
            {
                if (File.Exists(MainTilesetPng) && (!File.Exists(ScenePath) || NeedsExpandedRebuild()))
                {
                    BuildAll();
                }
            };
        }

        private static bool NeedsExpandedRebuild()
        {
            if (!File.Exists(ScenePath)) return true;
            string content = File.ReadAllText(ScenePath);
            return content.Contains("m_Tiles: {}") || !content.Contains("GhostGates");
        }

        [MenuItem("Tools/RF Catacombs/Build Everything")]
        public static void BuildAll()
        {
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
                    tile.colliderType = Tile.ColliderType.Sprite;
                    AssetDatabase.CreateAsset(tile, tileAssetPath);
                }
                else
                {
                    tile.sprite = sprite;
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
                addLight: true, lightColor: new Color(1f, 0.72f, 0.35f), innerR: 0.15f, outerR: 2.4f, intensity: 0.95f, lightOffsetY: 0.5f);

            prefabs["CandleB"] = CreateAnimatedPrefab("CandleB",
                AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesPath}/Animated/CandleB/candleB_01.png"),
                $"{AnimsPath}/CandleB.controller", 4,
                addLight: true, lightColor: new Color(1f, 0.72f, 0.35f), innerR: 0.2f, outerR: 2.8f, intensity: 1.05f, lightOffsetY: 0.5f);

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
                "Pot_Brown_XL", "Pot_Brown_Lg", "Pot_Brown_Md", "Pot_Green_XL", "Pot_Green_Lg", "Pot_Green_Md"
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
                "Bones_Pair", "Bones_Cluster", "Bones_Single", "Skull_Fragment", "Pillar_BrokenTop",
                "Pot_Brown_XL_Broken", "Pot_Brown_Lg_Broken", "Pot_Brown_Md_Broken",
                "Pot_Green_XL_Broken", "Pot_Green_Lg_Broken", "Pot_Green_Md_Broken"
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
            bool addTriggerCollider = false)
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

        private static GameObject CreateStaticPropPrefab(string name, Sprite sprite, int sortingOrder, bool addCollider, bool isLitBrazier)
        {
            var go = new GameObject(name);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            if (addCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                var bounds = sprite.bounds;
                // Keep base footprint collider neat for 2.5D top-down feel
                col.size = new Vector2(Mathf.Max(0.4f, bounds.size.x * 0.85f), Mathf.Min(bounds.size.y, 0.9f));
                col.offset = new Vector2(bounds.center.x, bounds.min.y + col.size.y * 0.5f);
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

            // Camera (frames the expanded 7-zone Catacombs dungeon cleanly)
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(-0.5f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 29f;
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

            void PaintNorthWallBay(int x, int y, int width, bool niche, bool cobwebOrBars, bool bars)
            {
                if (cobwebOrBars)
                {
                    // 4-tile tall alcove/bars + top cap
                    int srcCol = bars ? 17 : 23;
                    int srcW = bars ? 5 : 4;
                    for (int ox = 0; ox < width; ox += srcW)
                    {
                        int w = Mathf.Min(srcW, width - ox);
                        PaintBlock(tmWalls, x + ox, y, srcCol, 23, w, 4);
                    }
                    for (int ox = 0; ox < width; ox += 4)
                    {
                        int w = Mathf.Min(4, width - ox);
                        PaintBlock(tmWalls, x + ox, y + 4, 4, 36, w, 1);
                    }
                }
                else
                {
                    // 5-tile tall brick or tomb niche + top cap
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
            // 1. FLOOR LAYOUT (7 Interconnected Catacombs Zones + Corridors)
            // =========================================================================

            // Zone 1: Central Sanctum (-10..9, -8..7)
            FillFloorPattern(-10, 9, -8, 7, 52, 21, 2, 2);
            FillFloorPattern(-5, 4, -5, 4, 46, 24, 2, 3); // Inner dais

            // Corridors from Central Sanctum (main routes + upper Ghost Shortcut passages)
            FillFloorPattern(-13, -11, -2, 0, 49, 21, 2, 2);  // West corridor
            FillFloorPattern(-13, -11,  3, 5, 49, 21, 2, 2);  // West upper Ghost Shortcut
            FillFloorPattern(10, 12, -2, 0, 49, 21, 2, 2);    // East corridor
            FillFloorPattern(10, 12,  3, 5, 49, 21, 2, 2);    // East upper Ghost Shortcut
            FillFloorPattern(-2, 1, -15, -9, 49, 21, 2, 2);   // South corridor

            // Zone 2: West Ossuary & Prison Wing (-27..-14, -8..7)
            FillFloorPattern(-27, -14, -8, 7, 58, 10, 4, 4);

            // Zone 3: East Treasure Vault & Well (13..26, -8..7)
            FillFloorPattern(13, 26, -8, 7, 46, 10, 4, 4);

            // Zone 4: South Abyssal Crossroads (-14..13, -27..-16)
            FillFloorPattern(-14, 13, -27, -16, 52, 15, 2, 2);
            FillFloorPattern(-4, 3, -27, -16, 46, 21, 2, 2);  // Central stone bridge

            // Zone 5: North-West Upper Crypt (-31..-14, 14..22) + stair connector (-22..-19, 8..13)
            FillFloorPattern(-31, -14, 14, 22, 58, 21, 2, 2);
            FillFloorPattern(-22, -19, 8, 13, 46, 21, 2, 2);

            // Zone 6: North-East Royal Tomb (13..30, 14..22) + stair connector (18..21, 8..13)
            FillFloorPattern(13, 30, 14, 22, 46, 24, 2, 3);
            FillFloorPattern(18, 21, 8, 13, 46, 21, 2, 2);

            // Zone 7A: South-West Catacomb Cellar (-31..-18, -27..-16) + corridors
            FillFloorPattern(-31, -18, -27, -16, 58, 15, 2, 2);
            FillFloorPattern(-17, -15, -22, -20, 49, 21, 2, 2);
            FillFloorPattern(-22, -19, -15, -9, 49, 21, 2, 2); // Vertical Ghost Shortcut to Zone 2

            // Zone 7B: South-East Reliquary (17..30, -27..-16) + corridors
            FillFloorPattern(17, 30, -27, -16, 49, 15, 2, 2);
            FillFloorPattern(14, 16, -22, -20, 49, 21, 2, 2);
            FillFloorPattern(18, 21, -15, -9, 49, 21, 2, 2);  // Vertical Ghost Shortcut to Zone 3

            // =========================================================================
            // 2. FLOOR DETAILS & LETHAL PIT HAZARDS (Grates, Abyss Pits, Wells, Stairs)
            // =========================================================================
            // Central Sanctum 6x6 Grate (-3..2, -3..2) + flanking drains
            PaintBlock(tmFloorDetail, -3, -3, 30, 22, 6, 6);
            PaintBlock(tmFloorDetail, -7, -2, 31, 20, 2, 2);
            PaintBlock(tmFloorDetail,  5, -2, 31, 20, 2, 2);
            // Small mossy drains in West Wing, SW Cellar & NW Crypt
            PaintBlock(tmFloorDetail, -24, -5, 31, 17, 2, 2);
            PaintBlock(tmFloorDetail, -17, -6, 34, 17, 1, 2);
            PaintBlock(tmFloorDetail, -26, -23, 31, 17, 2, 2);
            PaintBlock(tmFloorDetail, -29, 16, 31, 17, 2, 2);

            // Lethal Abyss Pits & Wells on HazardPits (Trigger Colliders)
            PaintBlock(tmHazardPits, 19, -6, 39, 12, 4, 4);   // East Vault Well
            PaintBlock(tmHazardPits, 24, 16, 39, 12, 4, 4);   // NE Tomb Well
            PaintBlock(tmHazardPits, 14, 16, 39, 12, 4, 4);   // NE Tomb Twin Well
            PaintBlock(tmHazardPits, -13, -25, 37, 17, 8, 7); // South Crossroads West Chasm
            PaintBlock(tmHazardPits,   5, -25, 37, 17, 8, 7); // South Crossroads East Chasm
            PaintBlock(tmHazardPits, -21, 16, 39, 12, 4, 4);  // NW Crypt Abyss Well
            PaintBlock(tmHazardPits, -27, -21, 39, 12, 4, 4); // SW Cellar Pit
            PaintBlock(tmHazardPits,  23, -24, 39, 12, 4, 4); // SE Reliquary Pit

            // Walkable Grand Stairs connecting West Wing <-> NW Crypt and East Vault <-> NE Royal Tomb
            PaintBlock(tmFloorDetail, -22, 8, 55, 33, 4, 5);
            PaintBlock(tmFloorDetail,  18, 8, 55, 33, 4, 5);
            // Rubble patches
            PaintBlock(tmFloorDetail, -8, -6, 17, 16, 2, 2);
            PaintBlock(tmFloorDetail,  6, -6, 24, 15, 2, 2);
            PaintBlock(tmFloorDetail, -28, 18, 17, 16, 2, 2);
            PaintBlock(tmFloorDetail,  21, -24, 24, 15, 2, 2);

            // =========================================================================
            // 3. WALLS, PORTALS & GHOST-PASSABLE SHORTCUT GATES
            // =========================================================================

            // --- Zone 1: Central Sanctum North Wall (y = 8..13) ---
            PaintNorthWallBay(-10, 8, 7, niche: false, cobwebOrBars: false, bars: false); // -10..-4
            PaintBlock(tmWalls, -3, 8, 9, 28, 1, 6);                                    // Left buttress
            PaintBlock(tmWalls, -2, 8, 40, 34, 5, 6);                                   // Grand North Portal (-2..2)
            PaintBlock(tmWalls,  3, 8, 10, 28, 1, 6);                                   // Right buttress
            PaintNorthWallBay(4, 8, 6, niche: true, cobwebOrBars: false, bars: false);  // 4..9
            PaintSouthBorder(-10, -3, -9);
            PaintSouthBorder(2, 9, -9);

            // --- Zone 2: West Wing Walls ---
            PaintNorthWallBay(-27, 8, 5, niche: false, cobwebOrBars: true, bars: true); // Prison bars (-27..-23)
            PaintNorthWallBay(-18, 8, 4, niche: false, cobwebOrBars: true, bars: false);// Cobweb alcove (-18..-15)
            // Inner Prison Cell Iron Gate on GhostGates (-26..-21, y = 0..4) -> Ghost-passable shortcut to treasure!
            PaintBlock(tmGhostGates, -26, 0, 31, 33, 6, 5);
            PaintVerticalWall(-29, -8, 8, 1, 2);                                        // Outer West wall
            PaintSouthBorder(-27, -23, -9);                                             // Leaves -22..-19 open for Ghost Shortcut
            PaintSouthBorder(-18, -14, -9);

            // --- Zone 3: East Vault Walls ---
            PaintNorthWallBay(13, 8, 4, niche: true, cobwebOrBars: false, bars: false); // 13..16
            PaintBlock(tmWalls, 17, 8, 9, 28, 1, 5);
            PaintNorthWallBay(22, 8, 5, niche: false, cobwebOrBars: true, bars: false); // Cobweb alcove (22..26)
            PaintVerticalWall(27, -8, 8, 17, 2);                                        // Outer East wall
            PaintSouthBorder(13, 17, -9);                                               // Leaves 18..21 open for Ghost Shortcut
            PaintSouthBorder(22, 26, -9);

            // --- Sanctum <-> West & East Corridor Dividers (Main lower corridor + Upper Ghost Shortcut) ---
            PaintVerticalWall(-11, 6, 8, 25, 1);
            PaintVerticalWall(-11, 1, 2, 25, 1);
            PaintVerticalWall(-11, -8, -3, 25, 1);
            PaintVerticalWall(-13, 6, 8, 29, 1);
            PaintVerticalWall(-13, 1, 2, 29, 1);
            PaintVerticalWall(-13, -8, -3, 29, 1);
            PaintBlock(tmWallTops, -13, 1, 26, 37, 3, 2); // Arch lintel over West Corridor
            PaintBlock(tmWallTops, -13, 6, 26, 37, 3, 2); // Arch lintel over West Ghost Shortcut
            PaintBlock(tmGhostGates, -13, 2, 37, 33, 2, 5); // Closed Stone Door blocking living player

            PaintVerticalWall(10, 6, 8, 29, 1);
            PaintVerticalWall(10, 1, 2, 29, 1);
            PaintVerticalWall(10, -8, -3, 29, 1);
            PaintVerticalWall(12, 6, 8, 25, 1);
            PaintVerticalWall(12, 1, 2, 25, 1);
            PaintVerticalWall(12, -8, -3, 25, 1);
            PaintBlock(tmWallTops, 10, 1, 26, 37, 3, 2);  // Arch lintel over East Corridor
            PaintBlock(tmWallTops, 10, 6, 26, 37, 3, 2);  // Arch lintel over East Ghost Shortcut
            PaintBlock(tmGhostGates, 10, 2, 37, 33, 2, 5); // Closed Stone Door blocking living player

            // --- Zone 5: North-West Upper Crypt (-31..-14, y = 14..22) ---
            PaintNorthWallBay(-31, 23, 8, niche: false, cobwebOrBars: true, bars: false);
            PaintNorthWallBay(-23, 23, 5, niche: false, cobwebOrBars: true, bars: true);
            PaintNorthWallBay(-18, 23, 4, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(-33, 14, 24, 1, 2);
            PaintVerticalWall(-14, 14, 24, 17, 1);
            PaintVerticalWall(-23, 9, 13, 25, 1);
            PaintVerticalWall(-18, 9, 13, 29, 1);
            PaintSouthBorder(-31, -23, 13);
            PaintSouthBorder(-18, -14, 13);

            // --- Zone 6: North-East Royal Tomb (13..30, y = 14..22) ---
            PaintNorthWallBay(13, 23, 6, niche: true, cobwebOrBars: false, bars: false);
            PaintBlock(tmWalls, 19, 23, 40, 34, 5, 6); // Second Grand Shrine Portal
            PaintNorthWallBay(24, 23, 7, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(12, 14, 24, 1, 1);
            PaintVerticalWall(31, 14, 24, 17, 2);
            PaintVerticalWall(17, 9, 13, 25, 1);
            PaintVerticalWall(22, 9, 13, 29, 1);
            PaintSouthBorder(13, 17, 13);
            PaintSouthBorder(22, 30, 13);

            // --- Zone 4: South Abyssal Crossroads (-14..13, y = -27..-16) ---
            PaintVerticalWall(-3, -15, -9, 25, 1);
            PaintVerticalWall( 2, -15, -9, 29, 1);
            PaintBlock(tmWallTops, -3, -10, 25, 37, 3, 2); // South Corridor arch left
            PaintBlock(tmWallTops,  0, -10, 27, 37, 3, 2); // South Corridor arch right
            PaintNorthWallBay(-14, -15, 11, niche: false, cobwebOrBars: false, bars: false);
            PaintNorthWallBay(  3, -15, 11, niche: true,  cobwebOrBars: false, bars: false);
            PaintSouthBorder(-14, 13, -28);

            // --- Zone 7A: South-West Catacomb Cellar (-31..-18, y = -27..-16) ---
            PaintVerticalWall(-15, -19, -15, 25, 1);
            PaintVerticalWall(-15, -27, -23, 25, 1);
            PaintVerticalWall(-17, -19, -15, 29, 1);
            PaintVerticalWall(-17, -27, -23, 29, 1);
            PaintBlock(tmWallTops, -17, -19, 26, 37, 3, 2);
            PaintNorthWallBay(-31, -15, 8, niche: false, cobwebOrBars: true, bars: true);
            PaintVerticalWall(-23, -15, -9, 25, 1);
            PaintVerticalWall(-18, -15, -9, 29, 1);
            PaintBlock(tmGhostGates, -22, -14, 32, 33, 4, 5); // Barred Iron Gate Ghost Shortcut!
            PaintVerticalWall(-33, -27, -13, 1, 2);
            PaintSouthBorder(-31, -18, -28);

            // --- Zone 7B: South-East Reliquary (17..30, y = -27..-16) ---
            PaintVerticalWall(14, -19, -15, 29, 1);
            PaintVerticalWall(14, -27, -23, 29, 1);
            PaintVerticalWall(16, -19, -15, 25, 1);
            PaintVerticalWall(16, -27, -23, 25, 1);
            PaintBlock(tmWallTops, 14, -19, 26, 37, 3, 2);
            PaintVerticalWall(17, -15, -9, 25, 1);
            PaintVerticalWall(22, -15, -9, 29, 1);
            PaintBlock(tmGhostGates, 18, -14, 32, 33, 4, 5); // Barred Iron Gate Ghost Shortcut!
            PaintNorthWallBay(23, -15, 8, niche: true, cobwebOrBars: false, bars: false);
            PaintVerticalWall(31, -27, -13, 17, 2);
            PaintSouthBorder(17, 30, -28);

            // =========================================================================
            // 4. PROPS, TRAPS & 2D LIGHTING PLACEMENT
            // =========================================================================
            // Named zone markers so scene hierarchy stays super organized
            var zonesRoot = new GameObject("Zones");
            new GameObject("Zone_Central_Sanctum").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_West_Prison").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_East_Vault").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_South_Crossroads").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_NW_Crypt").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_NE_RoyalTomb").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_SW_Cellar").transform.SetParent(zonesRoot.transform);
            new GameObject("Zone_SE_Reliquary").transform.SetParent(zonesRoot.transform);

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
                l2d.pointLightOuterRadius = 3.2f;
                l2d.falloffIntensity = 0.65f;
            }

            // Torches across all 7 zones
            Vector3[] torchPositions =
            {
                // Central Sanctum
                new Vector3(-3.0f, 10.2f, 0f), new Vector3( 3.0f, 10.2f, 0f),
                new Vector3(-8.0f, 10.2f, 0f), new Vector3( 8.0f, 10.2f, 0f),
                // West Wing
                new Vector3(-24.5f, 9.6f, 0f), new Vector3(-16.0f, 9.6f, 0f),
                // East Vault
                new Vector3(15.0f, 9.6f, 0f), new Vector3(24.5f, 9.6f, 0f),
                // NW Crypt
                new Vector3(-28.0f, 24.6f, 0f), new Vector3(-20.0f, 24.6f, 0f), new Vector3(-15.5f, 24.6f, 0f),
                // NE Royal Tomb
                new Vector3(16.0f, 24.6f, 0f), new Vector3(19.0f, 25.2f, 0f), new Vector3(24.0f, 25.2f, 0f), new Vector3(28.0f, 24.6f, 0f),
                // South Crossroads
                new Vector3(-10.0f, -13.2f, 0f), new Vector3(-4.0f, -13.2f, 0f),
                new Vector3(  4.0f, -13.2f, 0f), new Vector3(10.0f, -13.2f, 0f),
                // SW Cellar & SE Reliquary
                new Vector3(-27.0f, -13.2f, 0f), new Vector3(-20.0f, -13.2f, 0f),
                new Vector3( 20.0f, -13.2f, 0f), new Vector3( 27.0f, -13.2f, 0f),
            };
            foreach (var p in torchPositions)
                Place("Torch", p, lightingProps.transform);

            // Candles
            Vector3[] candleBPos =
            {
                new Vector3(-3.8f,  2.8f, 0f), new Vector3( 3.8f,  2.8f, 0f),
                new Vector3(22.5f,  2.2f, 0f), new Vector3(20.5f, 18.0f, 0f),
                new Vector3(22.5f, 18.0f, 0f), new Vector3( 0.0f,-19.5f, 0f),
                new Vector3(23.5f,-19.5f, 0f)
            };
            foreach (var p in candleBPos) Place("CandleB", p, lightingProps.transform);

            Vector3[] candleAPos =
            {
                new Vector3(-3.8f, -3.4f, 0f), new Vector3( 3.8f, -3.4f, 0f),
                new Vector3(-22.0f,-6.2f, 0f), new Vector3(-24.0f, 17.5f, 0f),
                new Vector3(-24.0f,-20.5f,0f), new Vector3( 26.5f,-21.5f, 0f)
            };
            foreach (var p in candleAPos) Place("CandleA", p, lightingProps.transform);

            // Pillars
            Place("Pillar_Brazier", new Vector3(-6.5f,  2.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 6.5f,  2.5f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3(-6.5f, -5.0f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3( 6.5f, -5.0f, 0f), cryptProps.transform);

            Place("Pillar_Chained",    new Vector3(-18.5f, -2.5f, 0f), cryptProps.transform);
            Place("Pillar_BrokenBase", new Vector3( 16.0f, -2.5f, 0f), cryptProps.transform);

            Place("Pillar_Skull",   new Vector3(-3.5f, -17.5f, 0f), cryptProps.transform);
            Place("Pillar_Skull",   new Vector3( 3.5f, -17.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3(-3.5f, -24.5f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3( 3.5f, -24.5f, 0f), cryptProps.transform);

            Place("Pillar_Brazier", new Vector3(16.5f, 17.0f, 0f), cryptProps.transform);
            Place("Pillar_Brazier", new Vector3(26.5f, 17.0f, 0f), cryptProps.transform);
            Place("Pillar_Tall",    new Vector3(-26.5f, 17.0f, 0f), cryptProps.transform);
            Place("Pillar_Chained", new Vector3(-16.5f, 17.0f, 0f), cryptProps.transform);

            // Hanging braziers & chains
            Place("HangingBrazier_Lit", new Vector3(-5.5f, 11.8f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3( 5.5f, 11.8f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3(17.5f, 26.2f, 0f), lightingProps.transform);
            Place("HangingBrazier_Lit", new Vector3(25.5f, 26.2f, 0f), lightingProps.transform);
            Place("Chains_Long",        new Vector3(-25.0f, 11.2f, 0f), cryptProps.transform);
            Place("Chains_Double",      new Vector3(-23.5f, 11.2f, 0f), cryptProps.transform);
            Place("Chains_Long",        new Vector3(-28.0f, -12.5f, 0f), cryptProps.transform);
            Place("Chains_Double",      new Vector3(-25.5f, -12.5f, 0f), cryptProps.transform);

            // Spectral cyan markers highlighting each Ghostly Shortcut gate
            PlaceGhostMarker("GhostShortcut_SanctumWestDoor",  new Vector3(-11.5f,  4.0f, 0f));
            PlaceGhostMarker("GhostShortcut_SanctumEastDoor",  new Vector3( 11.0f,  4.0f, 0f));
            PlaceGhostMarker("GhostShortcut_PrisonCellGate",   new Vector3(-23.0f,  2.0f, 0f));
            PlaceGhostMarker("GhostShortcut_WestSouthGate",    new Vector3(-20.5f,-11.5f, 0f));
            PlaceGhostMarker("GhostShortcut_EastSouthGate",    new Vector3( 19.5f,-11.5f, 0f));

            // Dense Spike Trap Gauntlets + Sacrifice Pads ("Ghostly Shortcut: Die to Pass Obstacles")
            Vector3[] spikePositions =
            {
                // Central Sanctum dais flanks + sacrifice pads in front of Upper Ghost Shortcut doors
                new Vector3(-4.5f,  0.5f, 0f), new Vector3(-4.5f, -1.5f, 0f),
                new Vector3( 4.5f,  0.5f, 0f), new Vector3( 4.5f, -1.5f, 0f),
                new Vector3(-9.5f,  4.2f, 0f), new Vector3(-9.5f,  3.2f, 0f),
                new Vector3( 9.5f,  4.2f, 0f), new Vector3( 9.5f,  3.2f, 0f),

                // Main West & East Corridor zigzag gauntlets
                new Vector3(-12.5f,  0.2f, 0f), new Vector3(-11.5f, -0.8f, 0f),
                new Vector3(-12.5f, -1.8f, 0f), new Vector3(-10.5f, -0.8f, 0f),
                new Vector3( 10.5f,  0.2f, 0f), new Vector3( 11.5f, -0.8f, 0f),
                new Vector3( 10.5f, -1.8f, 0f), new Vector3( 12.5f, -0.8f, 0f),

                // West Prison sacrifice pads (at cell bars, south shortcut gate, and north stairs)
                new Vector3(-24.0f, -1.2f, 0f), new Vector3(-22.0f, -1.2f, 0f),
                new Vector3(-21.0f, -7.8f, 0f), new Vector3(-20.0f, -7.8f, 0f),
                new Vector3(-21.5f,  6.8f, 0f), new Vector3(-20.5f,  6.8f, 0f), new Vector3(-19.5f, 6.8f, 0f),
                new Vector3(-15.5f, -4.5f, 0f), new Vector3(-15.5f, -6.5f, 0f),

                // East Vault trap maze + sacrifice pads (at south shortcut gate & north stairs)
                new Vector3(15.5f,  2.0f, 0f), new Vector3(17.5f,  0.5f, 0f),
                new Vector3(15.5f, -1.0f, 0f), new Vector3(17.5f, -4.5f, 0f),
                new Vector3(24.5f, -2.0f, 0f), new Vector3(24.5f, -4.0f, 0f),
                new Vector3(19.0f, -7.8f, 0f), new Vector3(20.0f, -7.8f, 0f),
                new Vector3(18.5f,  6.8f, 0f), new Vector3(19.5f,  6.8f, 0f), new Vector3(20.5f, 6.8f, 0f),

                // NW Crypt & NE Royal Tomb pit-edge gauntlets
                new Vector3(-23.5f, 16.5f, 0f), new Vector3(-23.5f, 19.5f, 0f),
                new Vector3(-16.5f, 15.5f, 0f), new Vector3(-16.5f, 19.5f, 0f),
                new Vector3( 18.5f, 16.0f, 0f), new Vector3( 22.5f, 16.0f, 0f),
                new Vector3( 18.5f, 19.5f, 0f), new Vector3( 22.5f, 19.5f, 0f),

                // South Corridor & Abyssal Bridge staggered gauntlet
                new Vector3(-1.5f, -11.5f, 0f), new Vector3( 0.5f, -11.5f, 0f),
                new Vector3(-0.5f, -13.5f, 0f), new Vector3( 1.5f, -13.5f, 0f),
                new Vector3(-2.5f, -16.5f, 0f), new Vector3( 2.5f, -16.5f, 0f),
                new Vector3(-1.5f, -19.5f, 0f), new Vector3( 0.5f, -19.5f, 0f),
                new Vector3(-2.5f, -21.5f, 0f), new Vector3( 2.5f, -21.5f, 0f),
                new Vector3(-1.5f, -24.5f, 0f), new Vector3( 0.5f, -24.5f, 0f),
                // Narrow chasm-rim spikes
                new Vector3(-13.5f, -17.0f, 0f), new Vector3(-5.5f, -17.0f, 0f),
                new Vector3(  4.5f, -17.0f, 0f), new Vector3(12.5f, -17.0f, 0f),
                new Vector3( -5.5f, -25.5f, 0f), new Vector3( 4.5f, -25.5f, 0f),

                // SW Cellar & SE Reliquary corridors and pit traps
                new Vector3(-15.5f, -20.2f, 0f), new Vector3(-15.5f, -21.2f, 0f), new Vector3(-15.5f, -22.2f, 0f),
                new Vector3( 15.5f, -20.2f, 0f), new Vector3( 15.5f, -21.2f, 0f), new Vector3( 15.5f, -22.2f, 0f),
                new Vector3(-22.5f, -19.5f, 0f), new Vector3(-22.5f, -21.5f, 0f),
                new Vector3( 20.5f, -21.5f, 0f), new Vector3( 20.5f, -23.5f, 0f),
            };
            foreach (var p in spikePositions)
                Place("Spike", p, trapsProps.transform);

            // Reward chest inside barred West Prison cell (Ghostly Shortcut payoff!)
            Place("Chest_Small_Closed_A", new Vector3(-24.5f, 5.0f, 0f), cryptProps.transform);

            // Sarcophagi
            Place("Sarcophagus_V_Intact",    new Vector3( 23.5f,  1.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_V_Cracked",   new Vector3( 25.5f,  1.0f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Open",      new Vector3(-22.5f, -3.2f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_MossCrack", new Vector3(-22.5f, -6.4f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Intact",    new Vector3( 21.5f, 20.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_MossIntact",new Vector3(-24.0f, 19.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_H_Open",      new Vector3(-24.0f,-19.5f, 0f), cryptProps.transform);
            Place("Sarcophagus_V_Intact",    new Vector3( 27.5f,-21.0f, 0f), cryptProps.transform);

            // Treasure Chests
            Place("Chest_Large_Closed_A", new Vector3( 23.5f,  4.0f, 0f), cryptProps.transform);
            Place("Chest_Small_Open_A",   new Vector3( 25.2f,  4.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3( 24.5f, -5.8f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_A", new Vector3( 19.0f, 18.5f, 0f), cryptProps.transform);
            Place("Chest_Large_Closed_B", new Vector3( 24.0f, 18.5f, 0f), cryptProps.transform);
            Place("Chest_Small_Closed_A", new Vector3( 22.0f,-20.0f, 0f), cryptProps.transform);
            Place("Chest_Small_Open_B",   new Vector3( 24.0f,-20.0f, 0f), cryptProps.transform);
            Place("Chest_Large_Open_A",   new Vector3(-28.0f, 19.5f, 0f), cryptProps.transform);

            // Pots, Broken Pots & Bones
            Place("Pot_Brown_XL",        new Vector3(-8.5f,  5.2f, 0f), cryptProps.transform);
            Place("Pot_Brown_Md",        new Vector3(-7.6f,  4.9f, 0f), cryptProps.transform);
            Place("Pot_Brown_Lg_Broken", new Vector3( 8.2f,  5.2f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-26.0f, -1.5f, 0f), cryptProps.transform);
            Place("Pot_Green_Md_Broken", new Vector3(-25.1f, -1.8f, 0f), cryptProps.transform);
            Place("Pot_Brown_Lg",        new Vector3( 14.5f,  4.0f, 0f), cryptProps.transform);
            Place("Pot_Green_XL",        new Vector3(-29.5f,-18.0f, 0f), cryptProps.transform);
            Place("Pot_Green_Lg_Broken", new Vector3(-28.4f,-18.5f, 0f), cryptProps.transform);
            Place("Pot_Brown_XL",        new Vector3( 28.5f,-17.5f, 0f), cryptProps.transform);
            Place("Pot_Brown_Md",        new Vector3( 27.6f,-17.8f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-20.0f, -4.5f, 0f), cryptProps.transform);
            Place("Bones_Pair",          new Vector3(-16.5f, -2.0f, 0f), cryptProps.transform);
            Place("Skull_Fragment",      new Vector3( -5.0f, -6.5f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-22.5f,  2.2f, 0f), cryptProps.transform);
            Place("Bones_Cluster",       new Vector3(-22.0f,-24.5f, 0f), cryptProps.transform);
            Place("Skull_Fragment",      new Vector3(  1.2f,-23.0f, 0f), cryptProps.transform);

            foreach (var tm in new[] { tmFloor, tmFloorDetail, tmHazardPits, tmWalls, tmGhostGates, tmWallTops })
            {
                tm.CompressBounds();
                tm.RefreshAllTiles();
                EditorUtility.SetDirty(tm);
            }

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
                comp.isTrigger = isTrigger;
            }

            return tm;
        }
    }
}
