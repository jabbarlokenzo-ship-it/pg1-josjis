using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.Gameplay;
using RFCatacombs.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Slices Witch Doctor sprite sheets from Monster_Pack_40, builds Animations/Controller
    /// and WitchDoctor_Boss.prefab, and places the 20-hit boss into Assets/Scenes/Gameplay3.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class MonsterBuilder
    {
        private const string BasePath = "Assets/asset/Characters/Monsters/WitchDoctor";
        private const string AnimsPath = BasePath + "/Animations";
        private const string ControllerPath = AnimsPath + "/WitchDoctor_Controller.controller";
        private const string PrefabPath = BasePath + "/WitchDoctor_Boss.prefab";
        private const string Gameplay3ScenePath = "Assets/Scenes/Gameplay3.unity";

        private const string IdleSheet = BasePath + "/Witch_Doctor_Idle.png";
        private const string MoveSheet = BasePath + "/Witch_Doctor_Move.png";
        private const string SkillSheet = BasePath + "/Witch_Doctor_Skill.png";
        private const string YouWinBannerPath = "Assets/asset/UI/Victory_YouWin.jpg";
        private const string PlayAgainBtnPath = "Assets/asset/UI/Btn_PlayAgain.png";
        private const string MainMenuBtnPath = "Assets/asset/UI/Btn_MainMenu.png";

        private const int CellSize = 128;
        private const int Ppu = 16;
        private static readonly Vector2 BossFeetPivot = new Vector2(0.5f, 0.375f);

        static MonsterBuilder()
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

            if (File.Exists(IdleSheet) && NeedsMonsterBuild())
                BuildBossMonster();
        }

        private static bool NeedsMonsterBuild()
        {
            if (!File.Exists(PrefabPath) || !File.Exists(ControllerPath))
                return true;

            var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var existingAnim = existingPrefab != null ? existingPrefab.GetComponent<Animator>() : null;
            var existingBoss = existingPrefab != null ? existingPrefab.GetComponent<BossMonster>() : null;
            if (existingAnim == null || existingAnim.runtimeAnimatorController == null
                || existingBoss == null || !existingBoss.HasFallbackFrames)
                return true;

            if (!File.Exists(Gameplay3ScenePath))
                return false;

            string text = File.ReadAllText(Gameplay3ScenePath);
            if (!text.Contains("Arena_BossChamber"))
                return false;

            if (!text.Contains("WitchDoctor_Boss") || !text.Contains("VictoryCanvas"))
                return true;

            if (File.Exists(PlayAgainBtnPath))
            {
                string playAgainGuid = AssetDatabase.AssetPathToGUID(PlayAgainBtnPath);
                if (!string.IsNullOrEmpty(playAgainGuid) && !text.Contains(playAgainGuid))
                    return true;
            }

            if (File.Exists(YouWinBannerPath))
            {
                string youWinGuid = AssetDatabase.AssetPathToGUID(YouWinBannerPath);
                if (!string.IsNullOrEmpty(youWinGuid) && !text.Contains(youWinGuid))
                    return true;
            }

            string prefabGuid = AssetDatabase.AssetPathToGUID(PrefabPath);
            return !string.IsNullOrEmpty(prefabGuid) && !text.Contains(prefabGuid);
        }

        [MenuItem("Tools/RF Catacombs/Build & Place Witch Doctor Boss in Gameplay3")]
        public static void BuildBossMonster()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before building the Boss Monster.");
                return;
            }

            try
            {
                EnsureFolder(AnimsPath);

                SliceMonsterSheet(IdleSheet, "WitchDoctor_Idle");
                SliceMonsterSheet(MoveSheet, "WitchDoctor_Move");
                SliceMonsterSheet(SkillSheet, "WitchDoctor_Skill");
                AssetDatabase.Refresh();

            var clips = BuildAllClips();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var controller = BuildController(clips);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var prefab = BuildBossPrefab(controller);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EnsureBossInGameplay3(prefab);
                Debug.Log("[RF Catacombs] Witch Doctor boss (20 hits) placed into Gameplay3 cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Boss build failed: " + ex);
                throw;
            }
        }

        public static void EnsureBossInActiveScene()
        {
            if (!File.Exists(IdleSheet))
                return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                EnsureFolder(AnimsPath);
                SliceMonsterSheet(IdleSheet, "WitchDoctor_Idle");
                SliceMonsterSheet(MoveSheet, "WitchDoctor_Move");
                SliceMonsterSheet(SkillSheet, "WitchDoctor_Skill");
                AssetDatabase.Refresh();
                var clips = BuildAllClips();
                var controller = BuildController(clips);
                prefab = BuildBossPrefab(controller);
            }

            PlaceBossInCurrentScene(prefab);
        }

        private static void SliceMonsterSheet(string assetPath, string prefix)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing Witch Doctor sheet at " + assetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = Ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            byte[] pngBytes = File.ReadAllBytes(assetPath);
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(tempTex, pngBytes, false);
            int cols = tempTex.width / CellSize;
            int rows = tempTex.height / CellSize;
            UnityEngine.Object.DestroyImmediate(tempTex);

            string[] rowNames = { "Up", "Right", "Left", "Down" };
            var rects = new List<SpriteRect>();
            for (int ur = rows - 1; ur >= 0; ur--)
            {
                string dir = ur < rowNames.Length ? rowNames[ur] : $"Row{ur}";
                for (int col = 0; col < cols; col++)
                {
                    rects.Add(new SpriteRect
                    {
                        name = $"{prefix}_{dir}_{col:D2}",
                        rect = new Rect(col * CellSize, ur * CellSize, CellSize, CellSize),
                        alignment = SpriteAlignment.Custom,
                        pivot = BossFeetPivot,
                        spriteID = GUID.Generate()
                    });
                }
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
        }

        private static Dictionary<string, AnimationClip> BuildAllClips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            string[] dirs = { "Down", "Left", "Right", "Up" };

            var idleSprites = LoadGroupedSprites(IdleSheet);
            var moveSprites = LoadGroupedSprites(MoveSheet);
            var skillSprites = LoadGroupedSprites(SkillSheet);

            foreach (var dir in dirs)
            {
                if (idleSprites.TryGetValue($"WitchDoctor_Idle_{dir}", out var iList))
                    clips[$"Idle_{dir}"] = CreateClip($"WitchDoctor_Idle_{dir}", iList, 6f, loopTime: true);
                if (moveSprites.TryGetValue($"WitchDoctor_Move_{dir}", out var mList))
                    clips[$"Move_{dir}"] = CreateClip($"WitchDoctor_Move_{dir}", mList, 8f, loopTime: true);
                if (skillSprites.TryGetValue($"WitchDoctor_Skill_{dir}", out var sList))
                    clips[$"Skill_{dir}"] = CreateClip($"WitchDoctor_Skill_{dir}", sList, 10f, loopTime: false);
            }

            return clips;
        }

        private static Dictionary<string, List<Sprite>> LoadGroupedSprites(string sheetPath)
        {
            var groups = new Dictionary<string, List<Sprite>>();
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(sheetPath))
            {
                if (!(obj is Sprite spr)) continue;
                int sep = spr.name.LastIndexOf('_');
                if (sep <= 0) continue;
                string key = spr.name.Substring(0, sep);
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
                keyframes[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            if (File.Exists(ControllerPath))
                AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var idleState = CreateDirectionalBlendState(controller, sm, "Idle", clips, "Idle");
            var moveState = CreateDirectionalBlendState(controller, sm, "Move", clips, "Move");
            var skillState = CreateDirectionalBlendState(controller, sm, "Skill", clips, "Skill");
            sm.defaultState = idleState;

            var toMove = idleState.AddTransition(moveState);
            toMove.hasExitTime = false; toMove.duration = 0f;
            toMove.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdle = moveState.AddTransition(idleState);
            toIdle.hasExitTime = false; toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            var idleAttack = idleState.AddTransition(skillState);
            idleAttack.hasExitTime = false; idleAttack.duration = 0f;
            idleAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            var moveAttack = moveState.AddTransition(skillState);
            moveAttack.hasExitTime = false; moveAttack.duration = 0f;
            moveAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");

            var exitAttack = skillState.AddTransition(idleState);
            exitAttack.hasExitTime = true; exitAttack.exitTime = 0.95f; exitAttack.duration = 0f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            var savedController = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            return savedController != null ? savedController : controller;
        }

        private static AnimatorState CreateDirectionalBlendState(
            AnimatorController controller, AnimatorStateMachine sm, string stateName,
            Dictionary<string, AnimationClip> clips, string prefix)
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

            void Add(string key, Vector2 pos)
            {
                if (clips.TryGetValue(key, out var clip) && clip != null)
                    tree.AddChild(clip, pos);
            }
            Add($"{prefix}_Down", new Vector2(0f, -1f));
            Add($"{prefix}_Up", new Vector2(0f, 1f));
            Add($"{prefix}_Left", new Vector2(-1f, 0f));
            Add($"{prefix}_Right", new Vector2(1f, 0f));

            var state = sm.AddState(stateName);
            state.motion = tree;
            return state;
        }

        private static GameObject BuildBossPrefab(AnimatorController controller)
        {
            var go = new GameObject("WitchDoctor_Boss");
            go.transform.localScale = new Vector3(1.35f, 1.35f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 4;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(IdleSheet))
            {
                if (obj is Sprite spr && spr.name == "WitchDoctor_Idle_Down_00")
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
            col.direction = CapsuleDirection2D.Vertical;
            col.size = new Vector2(0.85f, 0.95f);
            col.offset = new Vector2(0f, 0.45f);

            var boss = go.AddComponent<BossMonster>();
            var idleSprites = LoadGroupedSprites(IdleSheet);
            var moveSprites = LoadGroupedSprites(MoveSheet);
            var skillSprites = LoadGroupedSprites(SkillSheet);
            Sprite[] GetGroup(Dictionary<string, List<Sprite>> map, string key) =>
                map.TryGetValue(key, out var list) ? list.ToArray() : Array.Empty<Sprite>();

            boss.ConfigureAnimations(
                controller,
                GetGroup(idleSprites, "WitchDoctor_Idle_Down"),
                GetGroup(idleSprites, "WitchDoctor_Idle_Up"),
                GetGroup(idleSprites, "WitchDoctor_Idle_Left"),
                GetGroup(idleSprites, "WitchDoctor_Idle_Right"),
                GetGroup(moveSprites, "WitchDoctor_Move_Down"),
                GetGroup(moveSprites, "WitchDoctor_Move_Up"),
                GetGroup(moveSprites, "WitchDoctor_Move_Left"),
                GetGroup(moveSprites, "WitchDoctor_Move_Right"),
                GetGroup(skillSprites, "WitchDoctor_Skill_Down"),
                GetGroup(skillSprites, "WitchDoctor_Skill_Up"),
                GetGroup(skillSprites, "WitchDoctor_Skill_Left"),
                GetGroup(skillSprites, "WitchDoctor_Skill_Right"));

            var lightGo = new GameObject("BossAura2D");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            var l2d = lightGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(0.68f, 0.34f, 0.95f, 1f);
            l2d.intensity = 1.25f;
            l2d.pointLightInnerRadius = 0.35f;
            l2d.pointLightOuterRadius = 4.2f;
            l2d.falloffIntensity = 0.6f;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static void EnsureBossInGameplay3(GameObject bossPrefab)
        {
            if (!File.Exists(Gameplay3ScenePath) || bossPrefab == null)
                return;

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(Gameplay3ScenePath, OpenSceneMode.Single);

            PlaceBossInCurrentScene(bossPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, Gameplay3ScenePath);

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != Gameplay3ScenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }

        private static void PlaceBossInCurrentScene(GameObject bossPrefab)
        {
            if (bossPrefab == null) return;

            var existing = GameObject.Find("WitchDoctor_Boss");
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var spawnPoint = GameObject.Find("MonsterSpawnPoint");
            Vector3 spawnPos = spawnPoint != null ? spawnPoint.transform.position : new Vector3(0f, 3.5f, 0f);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            inst.name = "WitchDoctor_Boss";
            inst.transform.position = spawnPos;

            var existingVictory = GameObject.Find("VictoryCanvas");
            if (existingVictory != null)
                UnityEngine.Object.DestroyImmediate(existingVictory);

            Sprite youWinSpr = HealthBarBuilder.ConfigureSlicedUISprite(YouWinBannerPath, "Victory_YouWin_Compact", new Rect(76f, 211f, 482f, 95f));
            Sprite playAgainSpr = HealthBarBuilder.ConfigureSlicedUISprite(PlayAgainBtnPath, "Btn_PlayAgain_Tight", new Rect(1f, 27f, 448f, 134f));
            Sprite mainMenuSpr = HealthBarBuilder.ConfigureSlicedUISprite(MainMenuBtnPath, "Btn_MainMenu_Tight", new Rect(1f, 27f, 448f, 134f));

            var victoryGo = new GameObject("VictoryCanvas");
            var victoryUi = victoryGo.AddComponent<VictoryUI>();
            victoryUi.SetVictorySprites(youWinSpr, playAgainSpr, mainMenuSpr);
            EditorUtility.SetDirty(victoryUi);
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
