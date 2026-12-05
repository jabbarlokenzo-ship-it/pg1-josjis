using RFCatacombs.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RFCatacombs.UI
{
    /// <summary>
    /// Controls the Gameplay Health Bar HUD, adjusting the bar sprite, numeric readout,
    /// damage shake/flash feedback, and Game Over overlay when player health changes.
    /// </summary>
    public class HealthBarUI : MonoBehaviour
    {
        [Header("Player Reference")]
        [SerializeField] private PlayerHealth playerHealth = null;

        [Header("Health Bar Sprites (Ordered Empty -> Full)")]
        [SerializeField] private Sprite[] healthSprites = new Sprite[5];

        [Header("UI Elements")]
        [SerializeField] private Image healthImage = null;
        [SerializeField] private Text healthText = null;
        [SerializeField] private RectTransform barContainer = null;
        [SerializeField] private Image damageFlashOverlay = null;

        [Header("Colors")]
        [SerializeField] private Color healthyTextColor = new Color(0.96f, 0.90f, 0.72f, 1f);
        [SerializeField] private Color warningTextColor = new Color(0.98f, 0.68f, 0.25f, 1f);
        [SerializeField] private Color criticalTextColor = new Color(0.95f, 0.26f, 0.26f, 1f);
        [SerializeField] private Color barHitTint = new Color(1f, 0.45f, 0.45f, 1f);

        [Header("Feedback Animation")]
        [SerializeField] private float shakeDuration = 0.26f;
        [SerializeField] private float shakeMagnitude = 10f;
        [SerializeField] private float punchScaleAmount = 1.12f;
        [SerializeField] private float damageOverlayMaxAlpha = 0.34f;
        [SerializeField] private float damageOverlayFadeSpeed = 2.6f;

        [Header("Game Over UI")]
        [SerializeField] private GameObject gameOverPanel = null;
        [SerializeField] private Button retryButton = null;
        [SerializeField] private Button mainMenuButton = null;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private Vector2 baseBarAnchoredPos;
        private bool hasBasePos;
        private float shakeTimer;
        private float overlayAlpha;
        private bool isBound;

        private void Awake()
        {
            if (barContainer != null)
            {
                baseBarAnchoredPos = barContainer.anchoredPosition;
                hasBasePos = true;
            }

            if (gameOverPanel != null)
                gameOverPanel.SetActive(false);

            if (damageFlashOverlay != null)
            {
                Color c = damageFlashOverlay.color;
                c.a = 0f;
                damageFlashOverlay.color = c;
            }

            if (retryButton != null)
                retryButton.onClick.AddListener(RestartGameplay);

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        private void Start()
        {
            TryBindPlayerHealth();
        }

        private void Update()
        {
            if (!isBound)
                TryBindPlayerHealth();

            UpdateFeedbackAnimations();
        }

        private void OnDestroy()
        {
            UnbindPlayerHealth();

            if (retryButton != null)
                retryButton.onClick.RemoveListener(RestartGameplay);

            if (mainMenuButton != null)
                mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
        }

        public void SetReferences(
            PlayerHealth targetHealth,
            Sprite[] orderedSprites,
            Image barImg,
            Text hpLabel,
            RectTransform container,
            Image flashOverlay,
            GameObject gameOverRoot,
            Button retryBtn,
            Button menuBtn)
        {
            playerHealth = targetHealth;
            healthSprites = orderedSprites;
            healthImage = barImg;
            healthText = hpLabel;
            barContainer = container;
            damageFlashOverlay = flashOverlay;
            gameOverPanel = gameOverRoot;
            retryButton = retryBtn;
            mainMenuButton = menuBtn;
        }

        private void TryBindPlayerHealth()
        {
            if (playerHealth == null)
            {
                var playerGo = GameObject.FindWithTag("Player");
                if (playerGo != null)
                    playerHealth = playerGo.GetComponent<PlayerHealth>();

                if (playerHealth == null)
                    playerHealth = FindFirstObjectByType<PlayerHealth>();
            }

            if (playerHealth == null || isBound)
                return;

            playerHealth.OnHealthChanged += HandleHealthChanged;
            playerHealth.OnDamaged += HandleDamaged;
            playerHealth.OnDied += HandleDied;
            isBound = true;

            HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            if (playerHealth.IsDead)
                HandleDied();
        }

        private void UnbindPlayerHealth()
        {
            if (!isBound || playerHealth == null)
                return;

            playerHealth.OnHealthChanged -= HandleHealthChanged;
            playerHealth.OnDamaged -= HandleDamaged;
            playerHealth.OnDied -= HandleDied;
            isBound = false;
        }

        private void HandleHealthChanged(int currentHealth, int maxHealth)
        {
            UpdateBarSprite(currentHealth, maxHealth);
            UpdateHealthText(currentHealth, maxHealth);
        }

        private void HandleDamaged(int damageAmount)
        {
            shakeTimer = shakeDuration;
            overlayAlpha = damageOverlayMaxAlpha;
        }

        private void HandleDied()
        {
            if (gameOverPanel != null)
                gameOverPanel.SetActive(true);
        }

        private void UpdateBarSprite(int currentHealth, int maxHealth)
        {
            if (healthImage == null || healthSprites == null || healthSprites.Length == 0)
                return;

            int maxIndex = healthSprites.Length - 1;
            int spriteIndex;

            if (currentHealth <= 0)
            {
                spriteIndex = 0;
            }
            else if (currentHealth >= maxHealth || maxHealth <= 0)
            {
                spriteIndex = maxIndex;
            }
            else
            {
                float ratio = Mathf.Clamp01((float)currentHealth / maxHealth);
                spriteIndex = Mathf.Clamp(Mathf.RoundToInt(ratio * maxIndex), 1, maxIndex);
            }

            if (healthSprites[spriteIndex] != null)
                healthImage.sprite = healthSprites[spriteIndex];
        }

        private void UpdateHealthText(int currentHealth, int maxHealth)
        {
            if (healthText == null)
                return;

            healthText.text = $"HP  {Mathf.Max(0, currentHealth)} / {Mathf.Max(1, maxHealth)}";

            float ratio = maxHealth > 0 ? (float)currentHealth / maxHealth : 0f;
            if (currentHealth <= 1 || ratio <= 0.25f)
                healthText.color = criticalTextColor;
            else if (ratio <= 0.5f)
                healthText.color = warningTextColor;
            else
                healthText.color = healthyTextColor;
        }

        private void UpdateFeedbackAnimations()
        {
            if (barContainer != null && hasBasePos)
            {
                if (shakeTimer > 0f)
                {
                    shakeTimer = Mathf.Max(0f, shakeTimer - Time.unscaledDeltaTime);
                    float progress = shakeDuration > 0f ? shakeTimer / shakeDuration : 0f;
                    float offsetX = Mathf.Sin(Time.unscaledTime * 55f) * shakeMagnitude * progress;
                    float offsetY = Mathf.Cos(Time.unscaledTime * 42f) * (shakeMagnitude * 0.35f) * progress;
                    barContainer.anchoredPosition = baseBarAnchoredPos + new Vector2(offsetX, offsetY);

                    float scale = Mathf.Lerp(1f, punchScaleAmount, progress);
                    barContainer.localScale = new Vector3(scale, scale, 1f);

                    if (healthImage != null)
                        healthImage.color = Color.Lerp(Color.white, barHitTint, progress);
                }
                else
                {
                    barContainer.anchoredPosition = baseBarAnchoredPos;
                    barContainer.localScale = Vector3.one;
                    if (healthImage != null)
                        healthImage.color = Color.white;
                }
            }

            if (damageFlashOverlay != null && (overlayAlpha > 0f || damageFlashOverlay.color.a > 0f))
            {
                overlayAlpha = Mathf.Max(0f, overlayAlpha - damageOverlayFadeSpeed * Time.unscaledDeltaTime);
                Color c = damageFlashOverlay.color;
                c.a = overlayAlpha;
                damageFlashOverlay.color = c;
            }
        }

        /// <summary>Reloads the current gameplay scene.</summary>
        public void RestartGameplay()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>Loads the Main Menu scene.</summary>
        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(mainMenuSceneName))
                SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
