using System;
using RFCatacombs.Player;
using RFCatacombs.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RFCatacombs.Gameplay
{
    /// <summary>
    /// Displays an [E] prompt when the player approaches the Skull Chest, animates through
    /// its 4 frames when E is pressed, and reveals the Golden Arrow only on the winning chest.
    /// Empty chests simply open with nothing inside.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SkullChestInteractable : MonoBehaviour
    {
        [Header("Chest Animation")]
        [SerializeField] private Sprite[] frames = new Sprite[4];
        [SerializeField] private float frameInterval = 0.08f;

        [Header("Chest Contents")]
        [SerializeField] private bool hasReward;
        [SerializeField] private Sprite rewardSprite = null;

        private SpriteRenderer spriteRenderer;
        private bool isOpened;
        private bool isAnimating;
        private bool isPlayerInRange;
        private PlayerHealth nearbyPlayer;
        private GameObject promptRoot;
        private GameObject rewardVisualRoot;
        private SpriteRenderer rewardRenderer;
        private int currentFrame;
        private float frameTimer;
        private float rewardBobTime;

        private const string ArrowStoryMessage =
            "Dia menusuk dan membunuh dia sendiri tapi aneh nya dia hidup kembali lagi";
        private const string ArrowStoryFollowupGameplay2 =
            "dia sadar kalau dirinya semakin kuat";

        public bool HasReward => hasReward;
        public event Action OnRewardClaimed;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
                spriteRenderer.sprite = frames[0];

            EnsurePrompt();
            SetPromptVisible(false);
            EnsureRewardVisual();
            SetRewardVisible(false);
        }

        public void ResetChest()
        {
            isOpened = false;
            isAnimating = false;
            isPlayerInRange = false;
            nearbyPlayer = null;
            currentFrame = 0;
            frameTimer = 0f;
            rewardBobTime = 0f;

            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
                spriteRenderer.sprite = frames[0];

            SetPromptVisible(false);
            SetRewardVisible(false);
        }

        public void SetFrames(Sprite[] orderedFrames)
        {
            frames = orderedFrames;
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
                spriteRenderer.sprite = frames[0];
        }

        public void SetReward(bool containsReward, Sprite sprite)
        {
            hasReward = containsReward;
            if (sprite != null)
                rewardSprite = sprite;

            EnsureRewardVisual();
            if (rewardRenderer != null && rewardSprite != null)
                rewardRenderer.sprite = rewardSprite;

            SetRewardVisible(isOpened && hasReward && rewardSprite != null);
        }

        private void Update()
        {
            if (!isOpened && isPlayerInRange)
            {
                bool playerAlive = nearbyPlayer == null || !nearbyPlayer.IsDead;
                SetPromptVisible(playerAlive);

                if (playerAlive && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                    OpenChest();
            }

            if (isOpened && hasReward && rewardVisualRoot != null && rewardVisualRoot.activeSelf)
            {
                rewardBobTime += Time.deltaTime;
                float bobOffset = Mathf.Sin(rewardBobTime * 3.2f) * 0.08f;
                rewardVisualRoot.transform.localPosition = new Vector3(0f, 1.05f + bobOffset, 0f);
            }

            if (!isAnimating || frames == null || frames.Length == 0)
                return;

            frameTimer += Time.deltaTime;
            if (frameTimer < frameInterval)
                return;

            frameTimer -= frameInterval;
            currentFrame++;
            if (currentFrame >= frames.Length)
            {
                currentFrame = frames.Length - 1;
                isAnimating = false;
            }

            if (spriteRenderer != null && frames[currentFrame] != null)
                spriteRenderer.sprite = frames[currentFrame];
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!TryGetPlayer(other, out var playerHealth))
                return;

            isPlayerInRange = true;
            nearbyPlayer = playerHealth;
            if (!isOpened && (nearbyPlayer == null || !nearbyPlayer.IsDead))
                SetPromptVisible(true);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!TryGetPlayer(other, out _))
                return;

            isPlayerInRange = false;
            nearbyPlayer = null;
            SetPromptVisible(false);
        }

        private static bool TryGetPlayer(Collider2D other, out PlayerHealth playerHealth)
        {
            playerHealth = other.GetComponent<PlayerHealth>() ?? other.GetComponentInParent<PlayerHealth>();
            return playerHealth != null || other.CompareTag("Player");
        }

        private void OpenChest()
        {
            isOpened = true;
            isAnimating = frames != null && frames.Length > 1;
            currentFrame = 0;
            frameTimer = 0f;
            rewardBobTime = 0f;
            SetPromptVisible(false);

            if (hasReward && rewardSprite != null)
            {
                EnsureRewardVisual();
                if (rewardRenderer != null)
                    rewardRenderer.sprite = rewardSprite;
                SetRewardVisible(true);
                OnRewardClaimed?.Invoke();
                string activeScene = SceneManager.GetActiveScene().name;
                if (activeScene.Equals("Gameplay", StringComparison.OrdinalIgnoreCase))
                    ArrowStoryUI.ShowSequence(() => LoadNextScene("Gameplay2"), ArrowStoryMessage);
                else if (activeScene.Equals("Gameplay2", StringComparison.OrdinalIgnoreCase))
                    ArrowStoryUI.ShowSequence(() => LoadNextScene("Gameplay3"), ArrowStoryMessage, ArrowStoryFollowupGameplay2);
                else
                    ArrowStoryUI.Show(ArrowStoryMessage);
            }
        }

        private static void LoadNextScene(string sceneName)
        {
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                SceneManager.LoadScene(sceneName);
            else
                Debug.LogWarning($"[RF Catacombs] Scene '{sceneName}' belum terdaftar di Build Settings.");
        }

        private void EnsureRewardVisual()
        {
            if (rewardVisualRoot == null)
            {
                Transform existing = transform.Find("ChestRewardVisual");
                if (existing != null)
                {
                    rewardVisualRoot = existing.gameObject;
                    rewardRenderer = rewardVisualRoot.GetComponent<SpriteRenderer>();
                }
            }

            if (rewardVisualRoot == null)
            {
                rewardVisualRoot = new GameObject("ChestRewardVisual");
                rewardVisualRoot.transform.SetParent(transform, false);
                rewardVisualRoot.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                rewardVisualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);

                rewardRenderer = rewardVisualRoot.AddComponent<SpriteRenderer>();
                rewardRenderer.sortingOrder = 7;

                var glowGo = new GameObject("RewardGlow2D");
                glowGo.transform.SetParent(rewardVisualRoot.transform, false);
                var l2d = glowGo.AddComponent<Light2D>();
                l2d.lightType = Light2D.LightType.Point;
                l2d.color = new Color(1.0f, 0.86f, 0.35f, 1f);
                l2d.intensity = 1.2f;
                l2d.pointLightInnerRadius = 0.15f;
                l2d.pointLightOuterRadius = 1.8f;
                l2d.falloffIntensity = 0.6f;
            }

            if (rewardRenderer != null && rewardSprite != null)
                rewardRenderer.sprite = rewardSprite;
        }

        private void SetRewardVisible(bool visible)
        {
            if (rewardVisualRoot != null && rewardVisualRoot.activeSelf != visible)
                rewardVisualRoot.SetActive(visible);
        }

        private void EnsurePrompt()
        {
            Transform existing = transform.Find("ChestInteractPrompt");
            if (existing != null)
            {
                promptRoot = existing.gameObject;
                return;
            }

            promptRoot = new GameObject("ChestInteractPrompt", typeof(RectTransform));
            promptRoot.transform.SetParent(transform, false);
            promptRoot.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            promptRoot.transform.localScale = new Vector3(0.015f, 0.015f, 1f);

            var canvas = promptRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 15;

            var rt = promptRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(46f, 34f);

            var bg = promptRoot.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.05f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            var outline = promptRoot.AddComponent<Outline>();
            outline.effectColor = new Color(0.88f, 0.68f, 0.34f, 0.95f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(promptRoot.transform, false);
            var lRt = labelGo.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;

            var txt = labelGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.text = "E";
            txt.fontSize = 22;
            txt.fontStyle = FontStyle.Bold;
            txt.color = new Color(0.98f, 0.90f, 0.64f, 1f);
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
        }

        private void SetPromptVisible(bool visible)
        {
            if (promptRoot != null && promptRoot.activeSelf != visible)
                promptRoot.SetActive(visible);
        }
    }
}
