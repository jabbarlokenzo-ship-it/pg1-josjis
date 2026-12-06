using System;
using System.Collections.Generic;
using System.IO;
using RFCatacombs.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Converts Assets/Scenes/Gameplay3.unity into a single sealed Boss Arena room
    /// dedicated to fighting the monster (with no chests, no spikes, and no pit traps).
    /// </summary>
    [InitializeOnLoad]
    public static class ArenaBuilder
    {
        private const string Gameplay3ScenePath = "Assets/Scenes/Gameplay3.unity";
        private const string TilesPath = "Assets/asset/RF_Catacombs/Tiles";
        private const string PrefabsPath = "Assets/asset/RF_Catacombs/Prefabs";
        private const string PlayerPrefabPath = "Assets/asset/Characters/Swordsman/Prefabs/Player_Swordsman_Lvl3.prefab";
        private const string FallbackPlayerPrefabPath = "Assets/asset/Characters/Swordsman/Prefabs/Player_Swordsman.prefab";
        private const string GameplayBgmPath = "Assets/asset/Audio/Gameplay_BGM.mp3";

        static ArenaBuilder()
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

            if (File.Exists(Gameplay3ScenePath) && NeedsArenaRebuild())
                BuildMonsterArena();
        }

        private static bool NeedsArenaRebuild()
        {
            if (!File.Exists(Gameplay3ScenePath))
                return false;

            string text = File.ReadAllText(Gameplay3ScenePath);
            if (!text.Contains("Arena_BossChamber")
                || text.Contains("Zone_North_Apex")
                || text.Contains("RoomChests")
                || text.Contains("HazardPits"))
                return true;

            if (File.Exists(PlayerPrefabPath))
            {
                string lvl3Guid = AssetDatabase.AssetPathToGUID(PlayerPrefabPath);
                if (!string.IsNullOrEmpty(lvl3Guid) && !text.Contains(lvl3Guid))
                    return true;
            }

            return false;
        }

        [MenuItem("Tools/RF Catacombs/Build Gameplay3 Monster Arena")]
        public static void BuildMonsterArena()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before building Gameplay3 arena.");
                return;
            }

            try
            {
                string previousScenePath = EditorSceneManager.GetActiveScene().path;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var tiles = LoadTileDictionary();
                var prefabs = LoadPrefabDictionary();

                // Camera
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camGo.transform.position = new Vector3(0f, -2f, -10f);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 7.5f;
                cam.backgroundColor = new Color(0.043f, 0.039f, 0.059f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                camGo.AddComponent<AudioListener>();
                camGo.AddComponent<UniversalAdditionalCameraData>();

                // Global 2D Light
                var globalLightGo = new GameObject("Global Light 2D");
                var globalLight = globalLightGo.AddComponent<Light2D>();
                globalLight.lightType = Light2D.LightType.Global;
                globalLight.color = new Color(0.42f, 0.45f, 0.60f, 1f);
                globalLight.intensity = 0.44f;

                // Grid & Tilemap Layers (NO HazardPits, NO GhostGates)
                var gridGo = new GameObject("Arena_Grid");
                var grid = gridGo.AddComponent<Grid>();
                grid.cellSize = Vector3.one;

                var tmFloor = CreateTilemapLayer(gridGo.transform, "Floor", 0, addCollider: false);
                var tmFloorDetail = CreateTilemapLayer(gridGo.transform, "FloorDetail", 1, addCollider: false);
                var tmWalls = CreateTilemapLayer(gridGo.transform, "Walls", 2, addCollider: true);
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

                void PaintNorthWallBay(int x, int y, int width, bool niche, bool bars)
                {
                    if (bars)
                    {
                        for (int ox = 0; ox < width; ox += 4)
                        {
                            int w = Mathf.Min(4, width - ox);
                            PaintBlock(tmWalls, x + ox, y,     5,  28, w, 1);
                            PaintBlock(tmWalls, x + ox, y + 1, 17, 24, w, 3);
                            PaintBlock(tmWalls, x + ox, y + 4, 5,  32, w, 1);
                            PaintBlock(tmWalls, x + ox, y + 5, 4,  36, w, 1);
                        }
                    }
                    else
                    {
                        int srcCol = niche ? 11 : 5;
                        for (int ox = 0; ox < width; ox += 4)
                        {
                            int w = Mathf.Min(4, width - ox);
                            PaintBlock(tmWalls, x + ox, y,     srcCol, 28, w, 5);
                            PaintBlock(tmWalls, x + ox, y + 5, 4,      36, w, 1);
                        }
                    }
                }

                // Single Grand Boss Arena Chamber (-14..13, -10..9)
                FillFloorPattern(-14, 13, -10, 9, 52, 15, 2, 2);
                FillFloorPattern(-8, 7, -6, 5, 46, 24, 2, 3);
                PaintBlock(tmFloorDetail, -3, -3, 30, 22, 6, 6);

                // Solid North Wall (-14..13, y = 10..15)
                PaintNorthWallBay(-14, 10, 8, niche: false, bars: false);
                PaintNorthWallBay(-6,  10, 4, niche: true,  bars: false);
                PaintNorthWallBay(-2,  10, 4, niche: false, bars: true);
                PaintNorthWallBay(2,   10, 4, niche: true,  bars: false);
                PaintNorthWallBay(6,   10, 8, niche: false, bars: false);

                // Solid West & East Walls
                for (int y = -10; y <= 15; y++)
                {
                    PaintBlock(tmWalls, -16, y, 1, 30, 2, 1);
                    PaintBlock(tmWalls, 14,  y, 17, 30, 2, 1);
                }

                // Solid South Border (y = -11)
                var wallEdge = T(5, 36);
                if (wallEdge != null)
                {
                    for (int x = -14; x <= 13; x++)
                    {
                        tmWalls.SetTile(new Vector3Int(x, -11, 0), wallEdge);
                        tmWallTops.SetTile(new Vector3Int(x, -11, 0), wallEdge);
                    }
                }

                // Automatic 8-neighbor perimeter seal
                var sealTile = T(5, 35) ?? T(5, 36);
                if (sealTile != null)
                {
                    tmFloor.CompressBounds();
                    var bounds = tmFloor.cellBounds;
                    for (int y = bounds.yMin; y <= bounds.yMax; y++)
                    {
                        for (int x = bounds.xMin; x <= bounds.xMax; x++)
                        {
                            var p = new Vector3Int(x, y, 0);
                            if (!tmFloor.HasTile(p)) continue;

                            for (int dy = -1; dy <= 1; dy++)
                            {
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    if (dx == 0 && dy == 0) continue;
                                    var np = new Vector3Int(x + dx, y + dy, 0);
                                    if (!tmFloor.HasTile(np) && !tmWalls.HasTile(np))
                                        tmWalls.SetTile(np, sealTile);
                                }
                            }
                        }
                    }
                }

                // Arena marker & decorative battle lighting (NO chests, NO traps)
                var arenaZone = new GameObject("Arena_BossChamber");
                var propsRoot = new GameObject("Props");
                var lightingProps = new GameObject("LightingProps");
                var pillarProps = new GameObject("ArenaPillars");
                lightingProps.transform.SetParent(propsRoot.transform, false);
                pillarProps.transform.SetParent(propsRoot.transform, false);

                void Place(string key, Vector3 pos, Transform parent)
                {
                    if (!prefabs.TryGetValue(key, out var pf)) return;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    inst.transform.SetParent(parent, false);
                    inst.transform.position = pos;
                }

                Vector3[] torches =
                {
                    new Vector3(-11.0f, 12.2f, 0f),
                    new Vector3(-5.0f,  12.2f, 0f),
                    new Vector3( 5.0f,  12.2f, 0f),
                    new Vector3( 11.0f, 12.2f, 0f)
                };
                foreach (var pos in torches)
                    Place("Torch", pos, lightingProps.transform);

                Place("HangingBrazier_Lit", new Vector3(-6.5f, 13.5f, 0f), lightingProps.transform);
                Place("HangingBrazier_Lit", new Vector3( 6.5f, 13.5f, 0f), lightingProps.transform);

                Place("Pillar_Brazier", new Vector3(-10.5f,  5.5f, 0f), pillarProps.transform);
                Place("Pillar_Brazier", new Vector3( 10.5f,  5.5f, 0f), pillarProps.transform);
                Place("Pillar_Brazier", new Vector3(-10.5f, -5.5f, 0f), pillarProps.transform);
                Place("Pillar_Brazier", new Vector3( 10.5f, -5.5f, 0f), pillarProps.transform);

                Place("CandleB", new Vector3(-4.5f,  6.5f, 0f), lightingProps.transform);
                Place("CandleB", new Vector3( 4.5f,  6.5f, 0f), lightingProps.transform);
                Place("CandleA", new Vector3(-12.0f,-8.5f, 0f), lightingProps.transform);
                Place("CandleA", new Vector3( 12.0f,-8.5f, 0f), lightingProps.transform);

                // Rebuild Wall CompositeCollider2D geometry
                var tmc = tmWalls.GetComponent<TilemapCollider2D>();
                if (tmc != null)
                {
                    tmc.ProcessTilemapChanges();
                    EditorUtility.SetDirty(tmc);
                }
                var comp = tmWalls.GetComponent<CompositeCollider2D>();
                if (comp != null)
                {
                    comp.GenerateGeometry();
                    EditorUtility.SetDirty(comp);
                }
                Physics2D.SyncTransforms();

                // Spawn upgraded Lvl3 Player_Swordsman (with Left-Click attack) in lower arena
                if (!File.Exists(PlayerPrefabPath))
                    PlayerBuilder.BuildPlayer();

                var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                if (playerPrefab == null)
                    playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FallbackPlayerPrefabPath);
                if (playerPrefab != null)
                {
                    var playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                    playerInst.name = "Player_Swordsman";
                    playerInst.transform.position = new Vector3(0f, -6.5f, 0f);

                    var follow = camGo.AddComponent<CameraFollow2D>();
                    follow.SetTarget(playerInst.transform, snapImmediately: true);
                }

                // Monster spawn anchor & Witch Doctor boss in north arena half
                var monsterSpawn = new GameObject("MonsterSpawnPoint");
                monsterSpawn.transform.SetParent(arenaZone.transform, false);
                monsterSpawn.transform.position = new Vector3(0f, 3.5f, 0f);
                MonsterBuilder.EnsureBossInActiveScene();

                // Gameplay Music & HUD
                if (File.Exists(GameplayBgmPath))
                    AudioBuilder.CreateMusicObject("GameplayMusic", GameplayBgmPath, 0.65f);

                HealthBarBuilder.SetupHudInActiveScene();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, Gameplay3ScenePath);

                if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != Gameplay3ScenePath && File.Exists(previousScenePath))
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);

                Debug.Log("[RF Catacombs] Built single-room monster arena cleanly -> " + Gameplay3ScenePath);
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Arena build failed: " + ex);
                throw;
            }
        }

        private static Dictionary<Vector2Int, Tile> LoadTileDictionary()
        {
            var dict = new Dictionary<Vector2Int, Tile>();
            string[] guids = AssetDatabase.FindAssets("t:Tile", new[] { TilesPath });
            foreach (string g in guids)
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(AssetDatabase.GUIDToAssetPath(g));
                if (tile == null) continue;
                var parts = tile.name.Split('_');
                if (parts.Length == 3 && int.TryParse(parts[1], out int col) && int.TryParse(parts[2], out int ur))
                    dict[new Vector2Int(col, ur)] = tile;
            }
            return dict;
        }

        private static Dictionary<string, GameObject> LoadPrefabDictionary()
        {
            var dict = new Dictionary<string, GameObject>();
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsPath });
            foreach (string g in guids)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g));
                if (pf != null)
                    dict[pf.name] = pf;
            }
            return dict;
        }

        private static Tilemap CreateTilemapLayer(Transform parent, string name, int sortingOrder, bool addCollider)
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
            }

            return tm;
        }
    }
}
