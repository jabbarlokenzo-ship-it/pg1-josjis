using System;
using System.Collections;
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
        private bool hasPendingArrow;
        private bool isClaimingArrow;
        private PlayerHealth nearbyPlayer;
        private GameObject promptRoot;
        private GameObject rewardVisualRoot;
        private SpriteRenderer rewardRenderer;
        private Light2D rewardLight;
        private int currentFrame;
        private float frameTimer;
        private float rewardBobTime;
        private float arrowEmergeTimer;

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
            StopAllCoroutines();
            isOpened = false;
            isAnimating = false;
            isPlayerInRange = false;
            hasPendingArrow = false;
            isClaimingArrow = false;
            nearbyPlayer = null;
            currentFrame = 0;
            frameTimer = 0f;
            rewardBobTime = 0f;
            arrowEmergeTimer = 0f;

            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && frames != null && frames.Length > 0 && frames[0] != null)
                spriteRenderer.sprite = frames[0];

            if (promptRoot != null)
                promptRoot.transform.localPosition = new Vector3(0f, 1.35f, 0f);

            ResetRewardTransform();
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
            if (Time.timeScale <= 0f)
                return;

            bool ePressed = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool playerAlive = nearbyPlayer == null || !nearbyPlayer.IsDead;

            if (!isOpened && isPlayerInRange)
            {
                SetPromptVisible(playerAlive);
                if (playerAlive && ePressed)
                    OpenChest();
            }
            else if (isOpened && hasPendingArrow && !isClaimingArrow && isPlayerInRange)
            {
                SetPromptVisible(playerAlive);
                if (playerAlive && ePressed)
                {
                    StartCoroutine(PlayArrowClaimAnimation());
                }
            }
            else if (isOpened && !hasPendingArrow)
            {
                SetPromptVisible(false);
            }

            if (isOpened && hasPendingArrow && !isClaimingArrow && rewardVisualRoot != null && rewardVisualRoot.activeSelf)
            {
                rewardBobTime += Time.deltaTime;
                arrowEmergeTimer = Mathf.Min(0.35f, arrowEmergeTimer + Time.deltaTime);
                float emergeT = Mathf.SmoothStep(0f, 1f, arrowEmergeTimer / 0.35f);
                float baseY = Mathf.Lerp(0.32f, 1.10f, emergeT);
                float bobOffset = Mathf.Sin(rewardBobTime * 3.2f) * 0.08f * emergeT;
                rewardVisualRoot.transform.localPosition = new Vector3(0f, baseY + bobOffset, 0f);
                rewardVisualRoot.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1f, emergeT);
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
            bool canInteract = (!isOpened || (hasPendingArrow && !isClaimingArrow)) && (nearbyPlayer == null || !nearbyPlayer.IsDead);
            if (canInteract)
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
            playerHealth = other.GetComponentInParent<PlayerHealth>();
            return playerHealth != null || other.CompareTag("Player");
        }

        private void OpenChest()
        {
            isOpened = true;
            isAnimating = frames != null && frames.Length > 1;
            currentFrame = 0;
            frameTimer = 0f;
            rewardBobTime = 0f;
            arrowEmergeTimer = 0f;
            SetPromptVisible(false);

            if (hasReward && rewardSprite != null)
            {
                hasPendingArrow = true;
                EnsureRewardVisual();
                ResetRewardTransform();
                if (rewardRenderer != null)
                    rewardRenderer.sprite = rewardSprite;
                rewardVisualRoot.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                rewardVisualRoot.transform.localScale = Vector3.one * 0.45f;
                SetRewardVisible(true);

                if (promptRoot != null)
                    promptRoot.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                SetPromptVisible(isPlayerInRange);
            }
        }

        private IEnumerator PlayArrowClaimAnimation()
        {
            hasPendingArrow = false;
            isClaimingArrow = true;
            SetPromptVisible(false);

            var playerMove = nearbyPlayer != null
                ? nearbyPlayer.GetComponent<PlayerMovement>()
                : FindFirstObjectByType<PlayerMovement>();

            bool movementWasEnabled = playerMove != null && playerMove.enabled;
            if (playerMove != null)
            {
                playerMove.enabled = false;
                var prb = playerMove.GetComponent<Rigidbody2D>();
                if (prb != null)
                    prb.linearVelocity = Vector2.zero;
                var panim = playerMove.GetComponent<Animator>();
                if (panim != null && panim.isInitialized && panim.runtimeAnimatorController != null)
                    panim.SetFloat("Speed", 0f);
            }

            EnsureRewardVisual();
            SetRewardVisible(true);
            Transform arrowTf = rewardVisualRoot.transform;
            Vector3 playerTargetPos = playerMove != null
                ? playerMove.transform.position + new Vector3(0f, 0.6f, 0f)
                : transform.position + new Vector3(0f, 1.0f, 0f);

            Vector3 startWorldPos = arrowTf.position;
            Vector3 apexWorldPos = playerTargetPos + new Vector3(0f, 1.45f, 0f);
            Quaternion startRot = arrowTf.rotation;
            // Point the left-facing arrowhead cleanly downward (+90 deg Z) above player
            Quaternion aimDownRot = Quaternion.Euler(0f, 0f, 90f);

            // Phase 1: Lift & aim Golden Arrow toward the player (0.45s)
            float t = 0f;
            const float liftDuration = 0.45f;
            while (t < liftDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / liftDuration));
                arrowTf.position = Vector3.Lerp(startWorldPos, apexWorldPos, p);
                arrowTf.rotation = Quaternion.Slerp(startRot, aimDownRot, p);
                arrowTf.localScale = Vector3.one * Mathf.Lerp(1f, 1.25f, p);
                if (rewardLight != null)
                    rewardLight.intensity = Mathf.Lerp(1.2f, 2.5f, p);
                yield return null;
            }

            // Phase 2: Swift downward pierce into player (0.20s)
            t = 0f;
            const float strikeDuration = 0.20f;
            Vector3 impactPos = playerTargetPos - new Vector3(0f, 0.1f, 0f);
            while (t < strikeDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / strikeDuration);
                arrowTf.position = Vector3.Lerp(apexWorldPos, impactPos, p * p);
                yield return null;
            }

            // Phase 3: Flash golden-crimson energy on impact and fade arrow (0.45s)
            SpriteRenderer playerSr = playerMove != null ? playerMove.GetComponent<SpriteRenderer>() : null;
            Color origPlayerColor = playerSr != null ? playerSr.color : Color.white;
            t = 0f;
            const float fadeDuration = 0.45f;
            while (t < fadeDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / fadeDuration);

                if (playerSr != null)
                {
                    bool flash = p < 0.55f && Mathf.FloorToInt(t * 24f) % 2 == 0;
                    playerSr.color = flash ? new Color(1f, 0.35f, 0.35f, 1f) : origPlayerColor;
                }

                if (rewardRenderer != null)
                {
                    Color c = Color.white;
                    c.a = 1f - p;
                    rewardRenderer.color = c;
                }

                if (rewardLight != null)
                    rewardLight.intensity = Mathf.Lerp(3.0f, 0f, p);

                arrowTf.localScale = Vector3.one * Mathf.Lerp(1.25f, 0.7f, p);
                yield return null;
            }

            if (playerSr != null)
                playerSr.color = origPlayerColor;

            SetRewardVisible(false);
            ResetRewardTransform();
            isClaimingArrow = false;

            if (playerMove != null && movementWasEnabled)
                playerMove.enabled = true;

            OnRewardClaimed?.Invoke();
            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene.Equals("Gameplay", StringComparison.OrdinalIgnoreCase))
                ArrowStoryUI.ShowSequence(() => LoadNextScene("Gameplay2"), ArrowStoryMessage);
            else if (activeScene.Equals("Gameplay2", StringComparison.OrdinalIgnoreCase))
                ArrowStoryUI.ShowSequence(() => LoadNextScene("Gameplay3"), ArrowStoryMessage, ArrowStoryFollowupGameplay2);
            else
                ArrowStoryUI.Show(ArrowStoryMessage);
        }

        private void ResetRewardTransform()
        {
            if (rewardVisualRoot == null)
                return;
            rewardVisualRoot.transform.localPosition = new Vector3(0f, 1.10f, 0f);
            rewardVisualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            rewardVisualRoot.transform.localScale = Vector3.one;
            if (rewardRenderer != null)
                rewardRenderer.color = Color.white;
            if (rewardLight != null)
                rewardLight.intensity = 1.2f;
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
                    rewardLight = rewardVisualRoot.GetComponentInChildren<Light2D>();
                }
            }

            if (rewardVisualRoot == null)
            {
                rewardVisualRoot = new GameObject("ChestRewardVisual");
                rewardVisualRoot.transform.SetParent(transform, false);
                rewardVisualRoot.transform.localPosition = new Vector3(0f, 1.10f, 0f);
                rewardVisualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);

                rewardRenderer = rewardVisualRoot.AddComponent<SpriteRenderer>();
                rewardRenderer.sortingOrder = 7;

                var glowGo = new GameObject("RewardGlow2D");
                glowGo.transform.SetParent(rewardVisualRoot.transform, false);
                rewardLight = glowGo.AddComponent<Light2D>();
                rewardLight.lightType = Light2D.LightType.Point;
                rewardLight.color = new Color(1.0f, 0.86f, 0.35f, 1f);
                rewardLight.intensity = 1.2f;
                rewardLight.pointLightInnerRadius = 0.15f;
                rewardLight.pointLightOuterRadius = 1.8f;
                rewardLight.falloffIntensity = 0.6f;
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
