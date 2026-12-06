using System;
using System.Collections;
using RFCatacombs.Player;
using RFCatacombs.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RFCatacombs.Gameplay
{
    /// <summary>
    /// Controls the Witch Doctor boss in Gameplay3: chases the player, performs Skill attacks,
    /// takes 20 hits to defeat, displays a Boss HP bar, and triggers the Victory UI on death.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class BossMonster : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [Header("Boss Stats")]
        [SerializeField] private string bossTitle = "WITCH DOCTOR";
        [SerializeField] private int maxHealth = 20;
        [SerializeField] private float moveSpeed = 3.1f;

        [Header("Attack Settings")]
        [SerializeField] private float attackRange = 1.65f;
        [SerializeField] private float attackHitRadius = 1.95f;
        [SerializeField] private float attackCooldown = 1.35f;
        [SerializeField] private float attackWindupDelay = 0.25f;
        [SerializeField] private int attackDamage = 1;

        [Header("Hit Feedback")]
        [SerializeField] private Color hitFlashColor = new Color(1f, 0.35f, 0.35f, 1f);
        [SerializeField] private float hitFlashDuration = 0.12f;
        [SerializeField] private float knockbackSpeed = 3.2f;
        [SerializeField] private float knockbackDuration = 0.10f;

        [Header("Animation Fallback")]
        [SerializeField] private RuntimeAnimatorController fallbackController = null;
        [SerializeField] private Sprite[] idleDown = new Sprite[0];
        [SerializeField] private Sprite[] idleUp = new Sprite[0];
        [SerializeField] private Sprite[] idleLeft = new Sprite[0];
        [SerializeField] private Sprite[] idleRight = new Sprite[0];
        [SerializeField] private Sprite[] moveDown = new Sprite[0];
        [SerializeField] private Sprite[] moveUp = new Sprite[0];
        [SerializeField] private Sprite[] moveLeft = new Sprite[0];
        [SerializeField] private Sprite[] moveRight = new Sprite[0];
        [SerializeField] private Sprite[] skillDown = new Sprite[0];
        [SerializeField] private Sprite[] skillUp = new Sprite[0];
        [SerializeField] private Sprite[] skillLeft = new Sprite[0];
        [SerializeField] private Sprite[] skillRight = new Sprite[0];

        private Rigidbody2D rb;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private Color baseColor = Color.white;

        private Transform playerTarget;
        private PlayerHealth playerHealth;
        private Vector2 facingDir = new Vector2(0f, -1f);
        private Vector2 knockbackVelocity;

        private int currentHealth;
        private bool isDead;
        private float attackTimer;
        private float pendingStrikeTimer = -1f;
        private float skillAnimTimer;
        private float spriteAnimTimer;
        private float flashTimer;
        private float knockbackTimer;

        private GameObject bossHudRoot;
        private Image bossHpFill;
        private Text bossHpText;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool IsDead => isDead;

        public event Action<int, int> OnHealthChanged;
        public event Action OnDefeated;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                baseColor = spriteRenderer.color;

            if (animator != null)
            {
                animator.enabled = true;
                if (animator.runtimeAnimatorController == null && fallbackController != null)
                {
                    animator.runtimeAnimatorController = fallbackController;
                    animator.Rebind();
                }
            }

            maxHealth = Mathf.Max(1, maxHealth);
            currentHealth = maxHealth;
        }

        public void ConfigureAnimations(
            RuntimeAnimatorController controller,
            Sprite[] iDown, Sprite[] iUp, Sprite[] iLeft, Sprite[] iRight,
            Sprite[] mDown, Sprite[] mUp, Sprite[] mLeft, Sprite[] mRight,
            Sprite[] sDown, Sprite[] sUp, Sprite[] sLeft, Sprite[] sRight)
        {
            fallbackController = controller;
            idleDown = iDown ?? Array.Empty<Sprite>();
            idleUp = iUp ?? Array.Empty<Sprite>();
            idleLeft = iLeft ?? Array.Empty<Sprite>();
            idleRight = iRight ?? Array.Empty<Sprite>();
            moveDown = mDown ?? Array.Empty<Sprite>();
            moveUp = mUp ?? Array.Empty<Sprite>();
            moveLeft = mLeft ?? Array.Empty<Sprite>();
            moveRight = mRight ?? Array.Empty<Sprite>();
            skillDown = sDown ?? Array.Empty<Sprite>();
            skillUp = sUp ?? Array.Empty<Sprite>();
            skillLeft = sLeft ?? Array.Empty<Sprite>();
            skillRight = sRight ?? Array.Empty<Sprite>();
        }

        public bool HasFallbackFrames =>
            idleDown != null && idleDown.Length > 0 && moveDown != null && moveDown.Length > 0;

        private void Start()
        {
            FindPlayerTarget();
            BuildBossHpHud();
            UpdateBossHpHud();
        }

        private void Update()
        {
            if (isDead || Time.timeScale <= 0f)
                return;

            if (playerTarget == null)
                FindPlayerTarget();

            UpdateHitFlash();

            if (knockbackTimer > 0f)
                knockbackTimer = Mathf.Max(0f, knockbackTimer - Time.deltaTime);

            if (attackTimer > 0f)
                attackTimer = Mathf.Max(0f, attackTimer - Time.deltaTime);

            if (skillAnimTimer > 0f)
                skillAnimTimer = Mathf.Max(0f, skillAnimTimer - Time.deltaTime);

            if (pendingStrikeTimer >= 0f)
            {
                pendingStrikeTimer -= Time.deltaTime;
                if (pendingStrikeTimer <= 0f)
                {
                    pendingStrikeTimer = -1f;
                    PerformSkillStrike();
                }
            }

            if (playerTarget != null && (playerHealth == null || !playerHealth.IsDead))
            {
                Vector2 toPlayer = (Vector2)playerTarget.position - (Vector2)transform.position;
                float dist = toPlayer.magnitude;

                UpdateFacingDirection(toPlayer);

                if (dist <= attackRange && attackTimer <= 0f && pendingStrikeTimer < 0f)
                    StartSkillAttack();
            }

            UpdateAnimator();
        }

        private void FixedUpdate()
        {
            if (isDead || rb == null)
                return;

            if (knockbackTimer > 0f)
            {
                rb.linearVelocity = knockbackVelocity;
                return;
            }

            if (playerTarget == null || (playerHealth != null && playerHealth.IsDead) || pendingStrikeTimer >= 0f)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            Vector2 toPlayer = (Vector2)playerTarget.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            if (dist > attackRange * 0.85f)
                rb.linearVelocity = toPlayer.normalized * moveSpeed;
            else
                rb.linearVelocity = Vector2.zero;
        }

        public void TakeDamage(int amount)
        {
            if (isDead || amount <= 0)
                return;

            currentHealth = Mathf.Max(0, currentHealth - amount);
            flashTimer = hitFlashDuration;

            if (playerTarget != null)
            {
                Vector2 pushDir = ((Vector2)transform.position - (Vector2)playerTarget.position).normalized;
                if (pushDir.sqrMagnitude > 0.001f)
                {
                    knockbackVelocity = pushDir * knockbackSpeed;
                    knockbackTimer = knockbackDuration;
                }
            }

            UpdateBossHpHud();
            OnHealthChanged?.Invoke(currentHealth, maxHealth);

            if (currentHealth <= 0)
                HandleDefeat();
        }

        private void FindPlayerTarget()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null)
            {
                var found = FindFirstObjectByType<PlayerMovement>();
                if (found != null)
                    playerGo = found.gameObject;
            }

            if (playerGo != null)
            {
                playerTarget = playerGo.transform;
                playerHealth = playerGo.GetComponent<PlayerHealth>();
            }
        }

        private bool CanAnimate =>
            animator != null
            && animator.isActiveAndEnabled
            && animator.runtimeAnimatorController != null
            && animator.isInitialized;

        private void StartSkillAttack()
        {
            attackTimer = attackCooldown;
            pendingStrikeTimer = attackWindupDelay;
            skillAnimTimer = 0.6f;

            if (CanAnimate)
            {
                animator.ResetTrigger(AttackHash);
                animator.SetTrigger(AttackHash);
            }
        }

        private void PerformSkillStrike()
        {
            if (isDead || playerTarget == null || playerHealth == null || playerHealth.IsDead)
                return;

            float dist = Vector2.Distance(transform.position, playerTarget.position);
            if (dist <= attackHitRadius)
                playerHealth.TakeDamage(attackDamage);
        }

        private void HandleDefeat()
        {
            isDead = true;
            pendingStrikeTimer = -1f;

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.simulated = false;
            }

            foreach (Collider2D col in GetComponents<Collider2D>())
                col.enabled = false;

            if (bossHudRoot != null)
                bossHudRoot.SetActive(false);

            OnDefeated?.Invoke();
            StartCoroutine(PlayDefeatSequence());
        }

        private IEnumerator PlayDefeatSequence()
        {
            // Pause player combat movement cleanly during defeat vanish + cutscene
            var playerMove = FindFirstObjectByType<PlayerMovement>();
            if (playerMove != null)
            {
                playerMove.enabled = false;
                var prb = playerMove.GetComponent<Rigidbody2D>();
                if (prb != null)
                    prb.linearVelocity = Vector2.zero;
                var panim = playerMove.GetComponent<Animator>();
                if (panim != null && panim.isInitialized && panim.runtimeAnimatorController != null)
                    panim.SetFloat(SpeedHash, 0f);
            }

            var playerAttack = FindFirstObjectByType<PlayerAttack>();
            if (playerAttack != null)
                playerAttack.enabled = false;

            if (animator != null)
                animator.speed = 0f;

            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;
            Light2D auraLight = GetComponentInChildren<Light2D>();
            float startLightIntensity = auraLight != null ? auraLight.intensity : 0f;

            // Phase 1: Final blow tremor & bright flash (0.35s)
            float shakeDuration = 0.35f;
            float t = 0f;
            while (t < shakeDuration)
            {
                t += Time.deltaTime;
                float p = t / shakeDuration;
                float jitter = (1f - p * 0.4f) * 0.08f;
                transform.position = startPos + new Vector3(
                    Mathf.Sin(t * 70f) * jitter,
                    Mathf.Cos(t * 58f) * (jitter * 0.6f),
                    0f);

                if (spriteRenderer != null)
                {
                    bool pulse = Mathf.FloorToInt(t * 22f) % 2 == 0;
                    spriteRenderer.color = pulse ? Color.white : hitFlashColor;
                }
                yield return null;
            }

            transform.position = startPos;

            // Phase 2: Spectral vanish & dissolve upward (0.95s)
            float vanishDuration = 0.95f;
            t = 0f;
            while (t < vanishDuration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / vanishDuration);
                float ease = p * p;

                transform.position = startPos + new Vector3(0f, 0.55f * p, 0f);
                float sx = Mathf.Lerp(startScale.x, startScale.x * 0.25f, ease);
                float sy = Mathf.Lerp(startScale.y, startScale.y * 1.18f, p);
                transform.localScale = new Vector3(sx, sy, startScale.z);

                if (spriteRenderer != null)
                {
                    Color vanishTint = Color.Lerp(Color.white, new Color(0.72f, 0.55f, 1f, 1f), p);
                    vanishTint.a = 1f - ease;
                    spriteRenderer.color = vanishTint;
                }

                if (auraLight != null)
                    auraLight.intensity = Mathf.Lerp(startLightIntensity, 0f, ease);

                yield return null;
            }

            if (spriteRenderer != null)
                spriteRenderer.enabled = false;

            yield return new WaitForSeconds(0.25f);

            string defeatedSubtitle = $"{bossTitle} telah dikalahkan dalam 20 serangan!";
            ArrowStoryUI.ShowSequence(
                () => VictoryUI.Show(defeatedSubtitle),
                "setelah berhasil mengalahkan monster dia akhirnya bisa keluar bebas dari dungeon tersebut");

            Destroy(gameObject);
        }

        private void UpdateFacingDirection(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.001f)
                return;

            if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y))
                facingDir = new Vector2(Mathf.Sign(dir.x), 0f);
            else
                facingDir = new Vector2(0f, Mathf.Sign(dir.y));
        }

        private void UpdateAnimator()
        {
            bool isMoving = rb != null && rb.linearVelocity.sqrMagnitude > 0.05f && pendingStrikeTimer < 0f && knockbackTimer <= 0f;

            if (CanAnimate && animator.GetCurrentAnimatorClipInfoCount(0) > 0)
            {
                animator.SetFloat(MoveXHash, facingDir.x);
                animator.SetFloat(MoveYHash, facingDir.y);
                animator.SetFloat(SpeedHash, isMoving ? 1f : 0f);
                return;
            }

            // Fallback direct sprite-frame animation so the boss never looks frozen
            if (spriteRenderer == null)
                return;

            Sprite[] activeFrames;
            float fps;
            if (skillAnimTimer > 0f)
            {
                activeFrames = SelectDirectionFrames(skillDown, skillUp, skillLeft, skillRight);
                fps = 10f;
            }
            else if (isMoving)
            {
                activeFrames = SelectDirectionFrames(moveDown, moveUp, moveLeft, moveRight);
                fps = 8f;
            }
            else
            {
                activeFrames = SelectDirectionFrames(idleDown, idleUp, idleLeft, idleRight);
                fps = 6f;
            }

            if (activeFrames == null || activeFrames.Length == 0)
                return;

            spriteAnimTimer += Time.deltaTime * fps;
            int idx = Mathf.FloorToInt(spriteAnimTimer) % activeFrames.Length;
            if (activeFrames[idx] != null)
                spriteRenderer.sprite = activeFrames[idx];
        }

        private Sprite[] SelectDirectionFrames(Sprite[] down, Sprite[] up, Sprite[] left, Sprite[] right)
        {
            if (Mathf.Abs(facingDir.x) >= Mathf.Abs(facingDir.y))
                return facingDir.x < 0f ? left : right;
            return facingDir.y > 0f ? up : down;
        }

        private void UpdateHitFlash()
        {
            if (spriteRenderer == null)
                return;

            if (flashTimer > 0f)
            {
                flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
                spriteRenderer.color = hitFlashColor;
            }
            else
            {
                spriteRenderer.color = baseColor;
            }
        }

        private void BuildBossHpHud()
        {
            var canvasGo = new GameObject("BossHealthHUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 15;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            bossHudRoot = new GameObject("BossBarPanel", typeof(RectTransform));
            bossHudRoot.transform.SetParent(canvasGo.transform, false);
            var panelRt = bossHudRoot.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 1f);
            panelRt.anchorMax = new Vector2(0.5f, 1f);
            panelRt.pivot = new Vector2(0.5f, 1f);
            panelRt.anchoredPosition = new Vector2(0f, -24f);
            panelRt.sizeDelta = new Vector2(540f, 72f);

            var panelImg = bossHudRoot.AddComponent<Image>();
            panelImg.color = new Color(0.06f, 0.045f, 0.08f, 0.82f);
            panelImg.raycastTarget = false;

            var outline = bossHudRoot.AddComponent<Outline>();
            outline.effectColor = new Color(0.68f, 0.25f, 0.82f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);

            Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var titleGo = new GameObject("BossName", typeof(RectTransform));
            titleGo.transform.SetParent(bossHudRoot.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -6f);
            titleRt.sizeDelta = new Vector2(-24f, 26f);

            bossHpText = titleGo.AddComponent<Text>();
            bossHpText.font = uiFont;
            bossHpText.fontSize = 20;
            bossHpText.fontStyle = FontStyle.Bold;
            bossHpText.color = new Color(0.95f, 0.88f, 0.98f, 1f);
            bossHpText.alignment = TextAnchor.MiddleCenter;
            bossHpText.raycastTarget = false;

            var barBgGo = new GameObject("BossHpTrack", typeof(RectTransform));
            barBgGo.transform.SetParent(bossHudRoot.transform, false);
            var bgRt = barBgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0f);
            bgRt.anchorMax = new Vector2(1f, 0f);
            bgRt.pivot = new Vector2(0.5f, 0f);
            bgRt.anchoredPosition = new Vector2(0f, 12f);
            bgRt.sizeDelta = new Vector2(-36f, 20f);

            var trackImg = barBgGo.AddComponent<Image>();
            trackImg.color = new Color(0.16f, 0.08f, 0.14f, 1f);
            trackImg.raycastTarget = false;

            var fillGo = new GameObject("BossHpFill", typeof(RectTransform));
            fillGo.transform.SetParent(barBgGo.transform, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            fillRt.pivot = new Vector2(0f, 0.5f);

            bossHpFill = fillGo.AddComponent<Image>();
            bossHpFill.color = new Color(0.76f, 0.16f, 0.24f, 1f);
            bossHpFill.raycastTarget = false;
        }

        private void UpdateBossHpHud()
        {
            if (bossHpText != null)
                bossHpText.text = $"{bossTitle}   HP {currentHealth} / {maxHealth}";

            if (bossHpFill != null)
            {
                float ratio = maxHealth > 0 ? Mathf.Clamp01((float)currentHealth / maxHealth) : 0f;
                bossHpFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            }
        }
    }
}
