using System;
using UnityEngine;

namespace RFCatacombs.Player
{
    /// <summary>
    /// Tracks player health, handles damage from traps/obstacles with brief invulnerability
    /// frames, visual hit feedback, safe-ground fallback, and death state.
    /// </summary>
    public class PlayerHealth : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [Header("Health Settings")]
        [SerializeField] private int maxHealth = 4;
        [SerializeField] private float invulnerabilityDuration = 1.0f;

        [Header("Hit Visual Feedback")]
        [SerializeField] private Color hurtTintColor = new Color(1f, 0.3f, 0.3f, 1f);
        [SerializeField] private float hurtFlashDuration = 0.14f;
        [SerializeField] private float blinkInterval = 0.08f;

        [Header("Safe Position Fallback")]
        [SerializeField] private float safePositionSampleInterval = 0.2f;
        [SerializeField] private float hazardCheckRadius = 0.35f;

        private int currentHealth;
        private float invulnTimer;
        private float hurtFlashTimer;
        private float nextSafeSampleTime;
        private Vector3 lastSafePosition;

        private SpriteRenderer spriteRenderer;
        private Color baseSpriteColor = Color.white;
        private Rigidbody2D rb;
        private Animator animator;
        private PlayerMovement playerMovement;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => currentHealth <= 0;
        public bool IsInvulnerable => invulnTimer > 0f;
        public float HealthNormalized => maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;

        public void SetMaxHealth(int newMaxHealth, bool fillCurrentHealth = true)
        {
            maxHealth = Mathf.Max(1, newMaxHealth);
            currentHealth = fillCurrentHealth ? maxHealth : Mathf.Clamp(currentHealth, 0, maxHealth);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>Invoked whenever health changes: (currentHealth, maxHealth).</summary>
        public event Action<int, int> OnHealthChanged;

        /// <summary>Invoked when damage is successfully applied: (damageAmount).</summary>
        public event Action<int> OnDamaged;

        /// <summary>Invoked once when health reaches zero.</summary>
        public event Action OnDied;

        private void Awake()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            currentHealth = maxHealth;

            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                baseSpriteColor = spriteRenderer.color;

            rb = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            playerMovement = GetComponent<PlayerMovement>();
        }

        private void Start()
        {
            lastSafePosition = transform.position;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void Update()
        {
            if (IsDead)
                return;

            if (invulnTimer > 0f)
                invulnTimer = Mathf.Max(0f, invulnTimer - Time.deltaTime);

            if (hurtFlashTimer > 0f)
                hurtFlashTimer = Mathf.Max(0f, hurtFlashTimer - Time.deltaTime);

            UpdateHitVisuals();
            SampleSafePositionIfClear();
        }

        /// <summary>
        /// Applies damage to the player. Returns true if damage was actually taken.
        /// </summary>
        public bool TakeDamage(int amount, bool ignoreInvulnerability = false)
        {
            if (amount <= 0 || IsDead)
                return false;

            if (!ignoreInvulnerability && IsInvulnerable)
                return false;

            int previousHealth = currentHealth;
            currentHealth = Mathf.Max(0, currentHealth - amount);
            int actualDamage = previousHealth - currentHealth;

            if (actualDamage <= 0)
                return false;

            invulnTimer = invulnerabilityDuration;
            hurtFlashTimer = hurtFlashDuration;
            UpdateHitVisuals();

            OnDamaged?.Invoke(actualDamage);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0)
                HandleDeath();

            return true;
        }

        /// <summary>Restores health up to maxHealth.</summary>
        public void Heal(int amount)
        {
            if (amount <= 0 || IsDead)
                return;

            int nextHealth = Mathf.Min(maxHealth, currentHealth + amount);
            if (nextHealth == currentHealth)
                return;

            currentHealth = nextHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>Resets health back to maxHealth and re-enables player control.</summary>
        public void ResetHealth()
        {
            currentHealth = maxHealth;
            invulnTimer = 0f;
            hurtFlashTimer = 0f;

            if (spriteRenderer != null)
                spriteRenderer.color = baseSpriteColor;

            if (playerMovement != null)
                playerMovement.enabled = true;

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>Moves the player back to the last safe floor position (e.g., after touching a pit).</summary>
        public void ReturnToSafePosition()
        {
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.position = lastSafePosition;
            }
            transform.position = lastSafePosition;
        }

        private void HandleDeath()
        {
            invulnTimer = 0f;
            hurtFlashTimer = 0f;

            if (rb != null)
                rb.linearVelocity = Vector2.zero;

            if (playerMovement != null)
                playerMovement.enabled = false;

            if (animator != null && animator.isActiveAndEnabled && animator.isInitialized && animator.runtimeAnimatorController != null)
                animator.SetFloat(SpeedHash, 0f);

            if (spriteRenderer != null)
                spriteRenderer.color = new Color(baseSpriteColor.r * 0.55f, baseSpriteColor.g * 0.35f, baseSpriteColor.b * 0.35f, 0.85f);

            OnDied?.Invoke();
        }

        private void UpdateHitVisuals()
        {
            if (spriteRenderer == null)
                return;

            if (hurtFlashTimer > 0f)
            {
                spriteRenderer.color = hurtTintColor;
                return;
            }

            if (invulnTimer > 0f)
            {
                bool dimmed = Mathf.FloorToInt(invulnTimer / Mathf.Max(0.02f, blinkInterval)) % 2 == 0;
                Color c = baseSpriteColor;
                c.a = dimmed ? 0.45f : 1f;
                spriteRenderer.color = c;
            }
            else
            {
                spriteRenderer.color = baseSpriteColor;
            }
        }

        private void SampleSafePositionIfClear()
        {
            if (IsInvulnerable || Time.time < nextSafeSampleTime)
                return;

            nextSafeSampleTime = Time.time + safePositionSampleInterval;

            var hits = Physics2D.OverlapCircleAll(transform.position, hazardCheckRadius);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] != null && hits[i].GetComponentInParent<RFCatacombs.Gameplay.TrapHazard>() != null)
                    return;
            }

            lastSafePosition = transform.position;
        }
    }
}
