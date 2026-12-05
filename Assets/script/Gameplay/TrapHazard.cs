using RFCatacombs.Player;
using UnityEngine;

namespace RFCatacombs.Gameplay
{
    /// <summary>
    /// Damages the player when they touch a trap or hazard obstacle (Trigger or Solid Collider2D).
    /// Attach to Spike traps, HazardPits tilemap, or any damaging obstacle.
    /// </summary>
    public class TrapHazard : MonoBehaviour
    {
        [Header("Trap Damage Settings")]
        [SerializeField] private int damage = 1;
        [SerializeField] private bool returnToSafePosition = false;
        [SerializeField] private bool respectInvulnerability = true;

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

        private void TryDamageTarget(Collider2D other)
        {
            if (other == null)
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
