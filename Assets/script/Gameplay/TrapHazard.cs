using RFCatacombs.Player;
using UnityEngine;

namespace RFCatacombs.Gameplay
{
    /// <summary>
    /// Damages the player when they touch a trap or hazard obstacle (Trigger or Solid Collider2D).
    /// For animated Spike traps, slows down the cycle speed and only deals damage while
    /// the spikes are visibly extended (safe when retracted/going down).
    /// </summary>
    public class TrapHazard : MonoBehaviour
    {
        [Header("Trap Damage Settings")]
        [SerializeField] private int damage = 1;
        [SerializeField] private bool returnToSafePosition = false;
        [SerializeField] private bool respectInvulnerability = true;

        [Header("Animated Spike Timing")]
        [SerializeField] private float spikeAnimationSpeed = 0.42f;
        [SerializeField] private bool onlyDamageWhenExtended = true;
        [SerializeField] private int minHazardousSpikeFrame = 3;

        private Animator animator;
        private SpriteRenderer spriteRenderer;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();

            if (animator != null && spikeAnimationSpeed > 0f)
                animator.speed = spikeAnimationSpeed;
        }

        public void Configure(int trapDamage, bool resetToSafePosition, bool useInvulnerabilityFrames = true)
        {
            damage = Mathf.Max(1, trapDamage);
            returnToSafePosition = resetToSafePosition;
            respectInvulnerability = useInvulnerabilityFrames;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryDamageTarget(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryDamageTarget(other);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision != null)
                TryDamageTarget(collision.collider);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (collision != null)
                TryDamageTarget(collision.collider);
        }

        private bool IsHazardActive()
        {
            if (!onlyDamageWhenExtended || animator == null || spriteRenderer == null)
                return true;

            Sprite currentSprite = spriteRenderer.sprite;
            if (currentSprite == null)
                return false;

            string spriteName = currentSprite.name;
            int sep = spriteName.LastIndexOf('_');
            if (sep >= 0 && sep + 1 < spriteName.Length
                && int.TryParse(spriteName.Substring(sep + 1), out int frameIndex))
            {
                return frameIndex >= minHazardousSpikeFrame;
            }

            return true;
        }

        private void TryDamageTarget(Collider2D other)
        {
            if (other == null || !IsHazardActive())
                return;

            var health = other.GetComponentInParent<PlayerHealth>();
            if (health == null)
                return;

            bool damaged = health.TakeDamage(damage, !respectInvulnerability);
            if (damaged && returnToSafePosition && !health.IsDead)
                health.ReturnToSafePosition();
        }
    }
}
