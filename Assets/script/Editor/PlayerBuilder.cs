using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Slices the Swordsman character sprite sheets, generates 4-directional Idle/Walk/Run
    /// animations and AnimatorController BlendTrees, builds the Player_Swordsman prefab,
    /// and places the playable character with CameraFollow2D into Assets/Scenes/Gameplay.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayerBuilder
    {
        private const string CharBasePath = "Assets/asset/Characters/Swordsman";
        private const string Lvl1Path = CharBasePath + "/Lvl1";
        private const string Lvl3Path = CharBasePath + "/Lvl3";
        private const string AnimsPath = CharBasePath + "/Animations";
        private const string PrefabsPath = CharBasePath + "/Prefabs";
        private const string PrefabAssetPath = PrefabsPath + "/Player_Swordsman.prefab";
        private const string Lvl3PrefabAssetPath = PrefabsPath + "/Player_Swordsman_Lvl3.prefab";
        private const string ControllerAssetPath = AnimsPath + "/Swordsman_Controller.controller";
        private const string Lvl3ControllerAssetPath = AnimsPath + "/Swordsman_Lvl3_Controller.controller";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string Gameplay2ScenePath = "Assets/Scenes/Gameplay2.unity";
        private const string Gameplay3ScenePath = "Assets/Scenes/Gameplay3.unity";
        private const int Lvl1MaxHealth = 4;
        private const int Gameplay2MaxHealth = 7;
        private const int Lvl3MaxHealth = 12;

        private const string Lvl1IdleSheet = Lvl1Path + "/Swordsman_lvl1_Idle_with_shadow.png";
        private const string Lvl1WalkSheet = Lvl1Path + "/Swordsman_lvl1_Walk_with_shadow.png";
        private const string Lvl1RunSheet = Lvl1Path + "/Swordsman_lvl1_Run_with_shadow.png";

        private const string Lvl3IdleSheet = Lvl3Path + "/Swordsman_lvl3_Idle_with_shadow.png";
        private const string Lvl3WalkSheet = Lvl3Path + "/Swordsman_lvl3_Walk_with_shadow.png";
        private const string Lvl3RunSheet = Lvl3Path + "/Swordsman_lvl3_Run_with_shadow.png";
        private const string Lvl3AttackSheet = Lvl3Path + "/Swordsman_lvl3_attack_with_shadow.png";
        private const string Lvl3WalkAttackSheet = Lvl3Path + "/Swordsman_lvl3_Walk_Attack_with_shadow.png";
        private const string Lvl3RunAttackSheet = Lvl3Path + "/Swordsman_lvl3_Run_Attack_with_shadow.png";

        private const int FrameSize = 64;
        private const int Ppu = 16;
        private static readonly Vector2 FeetPivot = new Vector2(0.5f, 0.3125f);

        static PlayerBuilder()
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

            if (File.Exists(Lvl1IdleSheet) && NeedsPlayerBuild())
                BuildPlayer();
        }

        private static bool NeedsPlayerBuild()
        {
            if (!File.Exists(PrefabAssetPath) || !File.Exists(Lvl3PrefabAssetPath))
                return true;

            var lvl1Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath);
            var sr1 = lvl1Prefab != null ? lvl1Prefab.GetComponent<SpriteRenderer>() : null;
            if (lvl1Prefab == null || lvl1Prefab.GetComponent<PlayerAttack>() != null
                || sr1 == null || sr1.sprite == null || sr1.sprite.name.StartsWith("Lvl3_"))
                return true;

            var lvl3Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Lvl3PrefabAssetPath);
            var sr3 = lvl3Prefab != null ? lvl3Prefab.GetComponent<SpriteRenderer>() : null;
            var ph3 = lvl3Prefab != null ? lvl3Prefab.GetComponent<PlayerHealth>() : null;
            if (lvl3Prefab == null || lvl3Prefab.GetComponent<PlayerAttack>() == null
                || sr3 == null || sr3.sprite == null || !sr3.sprite.name.StartsWith("Lvl3_")
                || ph3 == null || ph3.MaxHealth != Lvl3MaxHealth)
                return true;

            if (File.Exists(Gameplay2ScenePath))
            {
                string scene2Text = File.ReadAllText(Gameplay2ScenePath);
                if (!scene2Text.Contains("propertyPath: maxHealth") || !scene2Text.Contains("HP  7 / 7"))
                    return true;
            }

            if (File.Exists(GameplayScenePath))
            {
                string sceneText = File.ReadAllText(GameplayScenePath);
                if (!sceneText.Contains("Player_Swordsman") || !sceneText.Contains("CameraFollow2D"))
                    return true;
            }

            if (File.Exists(Gameplay3ScenePath))
            {
                string scene3Text = File.ReadAllText(Gameplay3ScenePath);
                string lvl3Guid = AssetDatabase.AssetPathToGUID(Lvl3PrefabAssetPath);
                if (scene3Text.Contains("Arena_BossChamber") && !string.IsNullOrEmpty(lvl3Guid) && !scene3Text.Contains(lvl3Guid))
                    return true;
            }

            return false;
        }

        [MenuItem("Tools/RF Catacombs/Add Player Swordsman to Gameplay")]
        public static void BuildPlayer()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before adding the Swordsman player.");
                return;
            }

            try
            {
                EnsureFolder(AnimsPath);
                EnsureFolder(PrefabsPath);

                // Slice both Lvl1 (Gameplay / Gameplay2) and Lvl3 (Gameplay3 Boss Arena) sheets
                ConfigureAllSheets();
                SliceSheet(Lvl1IdleSheet, "Idle");
                SliceSheet(Lvl1WalkSheet, "Walk");
                SliceSheet(Lvl1RunSheet, "Run");

                SliceSheet(Lvl3IdleSheet, "Lvl3_Idle");
                SliceSheet(Lvl3WalkSheet, "Lvl3_Walk");
                SliceSheet(Lvl3RunSheet, "Lvl3_Run");
                SliceSheet(Lvl3AttackSheet, "Lvl3_Attack");
                SliceSheet(Lvl3WalkAttackSheet, "Lvl3_WalkAttack");
                SliceSheet(Lvl3RunAttackSheet, "Lvl3_RunAttack");
                AssetDatabase.Refresh();

                var lvl1Clips = BuildVariantClips(isLvl3: false);
                var lvl1Controller = BuildVariantController(ControllerAssetPath, lvl1Clips, includeAttack: false);
                var lvl1Prefab = BuildVariantPrefab(PrefabAssetPath, Lvl1IdleSheet, "Idle_Down_00", lvl1Controller, addAttack: false, maxHealth: Lvl1MaxHealth);

                var lvl3Clips = BuildVariantClips(isLvl3: true);
                var lvl3Controller = BuildVariantController(Lvl3ControllerAssetPath, lvl3Clips, includeAttack: true);
                var lvl3Prefab = BuildVariantPrefab(Lvl3PrefabAssetPath, Lvl3IdleSheet, "Lvl3_Idle_Down_00", lvl3Controller, addAttack: true, maxHealth: Lvl3MaxHealth);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                PlacePlayerInScene(lvl1Prefab, GameplayScenePath, new Vector3(0f, -5.5f, 0f));
                ApplyScenePlayerHealthOverride(Gameplay2ScenePath, Gameplay2MaxHealth);
                if (File.Exists(Gameplay3ScenePath) && File.ReadAllText(Gameplay3ScenePath).Contains("Arena_BossChamber"))
                    PlacePlayerInScene(lvl3Prefab, Gameplay3ScenePath, new Vector3(0f, -6.5f, 0f));

                Debug.Log("[RF Catacombs] Built Player_Swordsman (Lvl1 -> Gameplay/2) and Player_Swordsman_Lvl3 (Gameplay3 + Left-Click Attack).");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Player build failed: " + ex);
                throw;
            }
        }

        /// <summary>
        /// Ensures Player_Swordsman (Lvl1) and CameraFollow2D exist in Assets/Scenes/Gameplay.unity.
        /// Called by CatacombsBuilder after rebuilding Gameplay.unity.
        /// </summary>
        public static void EnsurePlayerInGameplayScene()
        {
            if (!File.Exists(Lvl1IdleSheet))
                return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath);
            if (prefab == null)
            {
                BuildPlayer();
                return;
            }

            PlacePlayerInScene(prefab, GameplayScenePath, new Vector3(0f, -5.5f, 0f));
        }

        private static void ConfigureAllSheets()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { CharBasePath });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = Ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        private static void SliceSheet(string assetPath, string animPrefix)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing Swordsman sheet at " + assetPath);

            byte[] pngBytes = File.ReadAllBytes(assetPath);
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(tempTex, pngBytes, false);
            Color32[] pixels = tempTex.GetPixels32();
            int tw = tempTex.width;
            int th = tempTex.height;
            UnityEngine.Object.DestroyImmediate(tempTex);

            int cols = tw / FrameSize;
            int rows = th / FrameSize; // 4 rows: ur=3 Down, ur=2 Left, ur=1 Right, ur=0 Up
            string[] rowNames = { "Up", "Right", "Left", "Down" };

            var rects = new List<SpriteRect>();
            for (int ur = rows - 1; ur >= 0; ur--)
            {
                string dirName = ur < rowNames.Length ? rowNames[ur] : $"Row{ur}";
                for (int col = 0; col < cols; col++)
                {
                    int px = col * FrameSize;
                    int py = ur * FrameSize;
                    if (!HasOpaquePixel(pixels, tw, px, py, FrameSize, FrameSize))
                        continue;

                    rects.Add(new SpriteRect
                    {
                        name = $"{animPrefix}_{dirName}_{col:D2}",
                        rect = new Rect(px, py, FrameSize, FrameSize),
                        alignment = SpriteAlignment.Custom,
                        pivot = FeetPivot,
                        spriteID = GUID.Generate()
                    });
                }
            }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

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

            dataProvider.SetSpriteRects(rects.ToArray());
            var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                var pairs = new List<SpriteNameFileIdPair>(rects.Count);
                foreach (var r in rects)
                    pairs.Add(new SpriteNameFileIdPair(r.name, r.spriteID));
                nameFileIdProvider.SetNameFileIdPairs(pairs);
            }

            dataProvider.Apply();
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

        private static Dictionary<string, AnimationClip> BuildVariantClips(bool isLvl3)
        {
            var clips = new Dictionary<string, AnimationClip>();
            string[] dirs = { "Down", "Left", "Right", "Up" };
            string pfx = isLvl3 ? "Lvl3_" : string.Empty;

            var idleSprites = LoadGroupedSprites(isLvl3 ? Lvl3IdleSheet : Lvl1IdleSheet);
            var walkSprites = LoadGroupedSprites(isLvl3 ? Lvl3WalkSheet : Lvl1WalkSheet);
            var runSprites = LoadGroupedSprites(isLvl3 ? Lvl3RunSheet : Lvl1RunSheet);

            var attackSprites = isLvl3 ? LoadGroupedSprites(Lvl3AttackSheet) : null;
            var walkAttackSprites = isLvl3 ? LoadGroupedSprites(Lvl3WalkAttackSheet) : null;
            var runAttackSprites = isLvl3 ? LoadGroupedSprites(Lvl3RunAttackSheet) : null;

            foreach (var dir in dirs)
            {
                if (idleSprites.TryGetValue($"{pfx}Idle_{dir}", out var iList))
                    clips[$"Idle_{dir}"] = CreateClip($"{pfx}Idle_{dir}", iList, 8f, loopTime: true);
                if (walkSprites.TryGetValue($"{pfx}Walk_{dir}", out var wList))
                    clips[$"Walk_{dir}"] = CreateClip($"{pfx}Walk_{dir}", wList, 10f, loopTime: true);
                if (runSprites.TryGetValue($"{pfx}Run_{dir}", out var rList))
                    clips[$"Run_{dir}"] = CreateClip($"{pfx}Run_{dir}", rList, 12f, loopTime: true);

                if (isLvl3)
                {
                    if (attackSprites.TryGetValue($"Lvl3_Attack_{dir}", out var aList))
                        clips[$"Attack_{dir}"] = CreateClip($"Lvl3_Attack_{dir}", aList, 16f, loopTime: false);
                    if (walkAttackSprites.TryGetValue($"Lvl3_WalkAttack_{dir}", out var waList))
                        clips[$"WalkAttack_{dir}"] = CreateClip($"Lvl3_WalkAttack_{dir}", waList, 14f, loopTime: false);
                    if (runAttackSprites.TryGetValue($"Lvl3_RunAttack_{dir}", out var raList))
                        clips[$"RunAttack_{dir}"] = CreateClip($"Lvl3_RunAttack_{dir}", raList, 16f, loopTime: false);
                }
            }

            return clips;
        }

        private static Dictionary<string, List<Sprite>> LoadGroupedSprites(string sheetPath)
        {
            var groups = new Dictionary<string, List<Sprite>>();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(sheetPath))
            {
                if (!(obj is Sprite spr)) continue;
                int lastUnderscore = spr.name.LastIndexOf('_');
                if (lastUnderscore <= 0) continue;
                string key = spr.name.Substring(0, lastUnderscore);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<Sprite>();
                    groups[key] = list;
                }
                list.Add(spr);
            }

            foreach (var list in groups.Values)
                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            return groups;
        }

        private static AnimationClip CreateClip(string clipName, List<Sprite> sprites, float fps, bool loopTime)
        {
            string path = $"{AnimsPath}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.frameRate = fps;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loopTime;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };

            var keyframes = new ObjectReferenceKeyframe[sprites.Count];
            for (int i = 0; i < sprites.Count; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = sprites[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController BuildVariantController(string controllerPath, Dictionary<string, AnimationClip> clips, bool includeAttack)
        {
            if (File.Exists(controllerPath))
                AssetDatabase.DeleteAsset(controllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            if (includeAttack)
                controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            var rootSm = controller.layers[0].stateMachine;

            var idleState = CreateDirectionalBlendState(controller, rootSm, "Idle", clips, "Idle");
            var walkState = CreateDirectionalBlendState(controller, rootSm, "Walk", clips, "Walk");
            var runState = CreateDirectionalBlendState(controller, rootSm, "Run", clips, "Run");

            rootSm.defaultState = idleState;

            AddInstantTransition(idleState, walkState, AnimatorConditionMode.Greater, 0.1f);
            AddInstantTransition(walkState, idleState, AnimatorConditionMode.Less, 0.1f);
            AddInstantTransition(walkState, runState, AnimatorConditionMode.Greater, 0.75f);
            AddInstantTransition(runState, walkState, AnimatorConditionMode.Less, 0.75f);
            AddInstantTransition(idleState, runState, AnimatorConditionMode.Greater, 0.75f);
            AddInstantTransition(runState, idleState, AnimatorConditionMode.Less, 0.1f);

            if (includeAttack)
            {
                var attackState = CreateDirectionalBlendState(controller, rootSm, "Attack", clips, "Attack");
                var walkAttackState = CreateDirectionalBlendState(controller, rootSm, "WalkAttack", clips, "WalkAttack");
                var runAttackState = CreateDirectionalBlendState(controller, rootSm, "RunAttack", clips, "RunAttack");

                AddAttackTriggerTransition(idleState, attackState);
                AddAttackTriggerTransition(walkState, walkAttackState);
                AddAttackTriggerTransition(runState, runAttackState);

                AddExitTransition(attackState, idleState);
                AddExitTransition(walkAttackState, walkState);
                AddExitTransition(runAttackState, runState);
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorState CreateDirectionalBlendState(
            AnimatorController controller,
            AnimatorStateMachine sm,
            string stateName,
            Dictionary<string, AnimationClip> clips,
            string prefix)
        {
            var tree = new BlendTree
            {
                name = stateName + "_BlendTree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(tree, controller);

            AddBlendChild(tree, clips, $"{prefix}_Down", new Vector2(0f, -1f));
            AddBlendChild(tree, clips, $"{prefix}_Up", new Vector2(0f, 1f));
            AddBlendChild(tree, clips, $"{prefix}_Left", new Vector2(-1f, 0f));
            AddBlendChild(tree, clips, $"{prefix}_Right", new Vector2(1f, 0f));

            var state = sm.AddState(stateName);
            state.motion = tree;
            return state;
        }

        private static void AddBlendChild(BlendTree tree, Dictionary<string, AnimationClip> clips, string key, Vector2 pos)
        {
            if (clips.TryGetValue(key, out var clip) && clip != null)
                tree.AddChild(clip, pos);
        }

        private static void AddInstantTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.exitTime = 0f;
            t.AddCondition(mode, threshold, "Speed");
        }

        private static void AddAttackTriggerTransition(AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            t.exitTime = 0f;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.95f;
            t.duration = 0f;
        }

        private static GameObject BuildVariantPrefab(
            string prefabPath,
            string idleSheetPath,
            string initialSpriteName,
            AnimatorController controller,
            bool addAttack,
            int maxHealth)
        {
            var go = new GameObject("Player_Swordsman") { tag = "Player" };

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4; // Above floor/walls base, below WallTops_Overlay (5)
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(idleSheetPath))
            {
                if (obj is Sprite spr && spr.name == initialSpriteName)
                {
                    sr.sprite = spr;
                    break;
                }
            }

            var anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.direction = CapsuleDirection2D.Horizontal;
            col.size = new Vector2(0.65f, 0.42f);
            col.offset = new Vector2(0f, 0.1f);

            go.AddComponent<PlayerMovement>();
            if (addAttack)
                go.AddComponent<PlayerAttack>();
            var playerHealth = go.AddComponent<PlayerHealth>();
            var hpSo = new SerializedObject(playerHealth);
            hpSo.FindProperty("maxHealth").intValue = maxHealth;
            hpSo.ApplyModifiedPropertiesWithoutUndo();

            // Subtle warm lantern aura so the player stays clearly visible in dark corridors
            var lightGo = new GameObject("PlayerLight2D");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var l2d = lightGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(1f, 0.85f, 0.64f, 1f);
            l2d.intensity = 0.75f;
            l2d.pointLightInnerRadius = 0.4f;
            l2d.pointLightOuterRadius = 4.6f;
            l2d.falloffIntensity = 0.6f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void PlacePlayerInScene(GameObject playerPrefab, string scenePath, Vector3 spawnPos)
        {
            if (!File.Exists(scenePath) || playerPrefab == null)
            {
                Debug.LogWarning("[RF Catacombs] Scene or prefab not found for player placement: " + scenePath);
                return;
            }

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Replace any existing Player_Swordsman to keep re-runs idempotent
            var existingPlayer = GameObject.Find("Player_Swordsman");
            if (existingPlayer != null)
                UnityEngine.Object.DestroyImmediate(existingPlayer);

            var playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            playerInst.name = "Player_Swordsman";
            playerInst.transform.position = spawnPos;

            // Configure Main Camera to follow the player at a crisp gameplay zoom
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographicSize = 7.5f;
                var follow = mainCam.GetComponent<CameraFollow2D>();
                if (follow == null)
                    follow = mainCam.gameObject.AddComponent<CameraFollow2D>();
                follow.SetTarget(playerInst.transform, snapImmediately: true);
                EditorUtility.SetDirty(mainCam.gameObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);

            // Restore previous scene if user had another scene open
            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != scenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        private static void ApplyScenePlayerHealthOverride(string scenePath, int targetMaxHealth)
        {
            if (!File.Exists(scenePath))
                return;

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            var playerGo = GameObject.Find("Player_Swordsman");
            if (playerGo != null)
            {
                var health = playerGo.GetComponent<PlayerHealth>();
                if (health != null)
                {
                    var so = new SerializedObject(health);
                    so.FindProperty("maxHealth").intValue = targetMaxHealth;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(health);
                }
            }

            var hpTextGo = GameObject.Find("HealthText");
            if (hpTextGo != null)
            {
                var hpTxt = hpTextGo.GetComponent<UnityEngine.UI.Text>();
                if (hpTxt != null)
                {
                    hpTxt.text = $"HP  {targetMaxHealth} / {targetMaxHealth}";
                    EditorUtility.SetDirty(hpTxt);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != scenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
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
    }
}
