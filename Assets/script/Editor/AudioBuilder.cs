using System;
using System.IO;
using RFCatacombs.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RFCatacombs.Editor
{
    /// <summary>
    /// Configures Gameplay_BGM.mp3 import settings and wires a looping GameplayMusic
    /// AudioSource into Assets/Scenes/Gameplay.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class AudioBuilder
    {
        private const string BgmAssetPath = "Assets/asset/Audio/Gameplay_BGM.mp3";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

        static AudioBuilder()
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

            if (File.Exists(BgmAssetPath) && NeedsMusicSetup())
                AddGameplayMusic();
        }

        private static bool NeedsMusicSetup()
        {
            if (!File.Exists(GameplayScenePath)) return false;
            string sceneText = File.ReadAllText(GameplayScenePath);
            return !sceneText.Contains("GameplayMusic");
        }

        [MenuItem("Tools/RF Catacombs/Add Gameplay Music")]
        public static void AddGameplayMusic()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[RF Catacombs] Exit Play Mode before adding Gameplay music.");
                return;
            }

            try
            {
                EnsureMusicInGameplayScene();
                Debug.Log("[RF Catacombs] Gameplay music added to Gameplay.unity cleanly.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[RF Catacombs] Adding Gameplay music failed: " + ex);
                throw;
            }
        }

        public static AudioClip ConfigureStreamingClip(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer != null)
            {
                var sampleSettings = importer.defaultSampleSettings;
                sampleSettings.loadType = AudioClipLoadType.Streaming;
                sampleSettings.compressionFormat = AudioCompressionFormat.Vorbis;
                sampleSettings.quality = 0.7f;
                importer.defaultSampleSettings = sampleSettings;
                importer.forceToMono = false;
                importer.SaveAndReimport();
            }

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null)
                throw new InvalidOperationException("Failed to load AudioClip at " + assetPath);
            return clip;
        }

        public static GameObject CreateMusicObject(string objectName, string assetPath, float volume = 0.65f)
        {
            var clip = ConfigureStreamingClip(assetPath);
            var existing = GameObject.Find(objectName);
            if (existing != null)
                UnityEngine.Object.DestroyImmediate(existing);

            var musicGo = new GameObject(objectName);
            var src = musicGo.AddComponent<AudioSource>();
            src.clip = clip;
            src.playOnAwake = true;
            src.loop = true;
            src.volume = volume;
            src.spatialBlend = 0f;

            musicGo.AddComponent<GameplayMusicPlayer>();
            return musicGo;
        }

        /// <summary>
        /// Imports Gameplay_BGM.mp3 for streaming playback and attaches GameplayMusic
        /// to Assets/Scenes/Gameplay.unity.
        /// </summary>
        public static void EnsureMusicInGameplayScene()
        {
            if (!File.Exists(BgmAssetPath) || !File.Exists(GameplayScenePath))
                return;

            string previousScenePath = EditorSceneManager.GetActiveScene().path;
            var gameplayScene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);

            CreateMusicObject("GameplayMusic", BgmAssetPath, 0.65f);

            EditorSceneManager.MarkSceneDirty(gameplayScene);
            EditorSceneManager.SaveScene(gameplayScene, GameplayScenePath);

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != GameplayScenePath && File.Exists(previousScenePath))
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
        }
    }
}
