using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RFCatacombs.Player
{
    /// <summary>
    /// Handles Left-Click melee sword attacks using Unity's New Input System,
    /// triggers directional Attack / Walk_Attack / Run_Attack animations,
    /// and applies melee hit detection in front of the player.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerAttack : MonoBehaviour
    {
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [Header("Attack Timing & Hitbox")]
        [SerializeField] private int attackDamage = 1;
        [SerializeField] private float attackCooldown = 0.35f;
        [SerializeField] private float hitWindupDelay = 0.10f;
        [SerializeField] private float attackRange = 1.05f;
        [SerializeField] private float attackRadius = 0.95f;
        [SerializeField] private LayerMask targetLayers = ~0;

        private Animator animator;
        private PlayerMovement playerMovement;
        private PlayerHealth playerHealth;

        private float cooldownTimer;
        private float pendingHitTimer = -1f;
        private Vector2 queuedAttackDir = new Vector2(0f, -1f);

        public event Action<Vector2, float, int> OnAttackPerformed;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            playerMovement = GetComponent<PlayerMovement>();
            playerHealth = GetComponent<PlayerHealth>();
        }

        private void Update()
        {
            if (cooldownTimer > 0f)
                cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);

            if (pendingHitTimer >= 0f)
            {
                pendingHitTimer -= Time.deltaTime;
                if (pendingHitTimer <= 0f)
                {
                    pendingHitTimer = -1f;
                    ExecuteMeleeHit();
                }
            }

            if (CanAttack() && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                StartAttack();
        }

        private bool CanAttack()
        {
            if (Time.timeScale <= 0f || cooldownTimer > 0f)
                return false;

            if (playerHealth != null && playerHealth.IsDead)
                return false;

            if (playerMovement != null && !playerMovement.enabled)
                return false;

            return true;
        }

        private void StartAttack()
        {
            cooldownTimer = attackCooldown;
            pendingHitTimer = Mathf.Max(0f, hitWindupDelay);
            queuedAttackDir = playerMovement != null ? playerMovement.FacingDirection : new Vector2(0f, -1f);

            if (animator != null)
            {
                animator.ResetTrigger(AttackHash);
                animator.SetTrigger(AttackHash);
            }
        }

        private void ExecuteMeleeHit()
        {
            Vector2 hitCenter = (Vector2)transform.position + new Vector2(0f, 0.3f) + queuedAttackDir.normalized * attackRange;
            Collider2D[] hits = Physics2D.OverlapCircleAll(hitCenter, attackRadius, targetLayers);
            foreach (Collider2D col in hits)
            {
                if (col == null || col.transform.IsChildOf(transform))
                    continue;

                col.SendMessageUpwards("TakeDamage", attackDamage, SendMessageOptions.DontRequireReceiver);
            }

            OnAttackPerformed?.Invoke(hitCenter, attackRadius, attackDamage);
        }
    }
}
