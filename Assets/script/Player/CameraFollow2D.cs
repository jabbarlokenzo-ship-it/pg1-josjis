using UnityEngine;

namespace RFCatacombs.Player
{
    /// <summary>
    /// Smoothly follows the Player transform in 2D while preserving camera Z depth.
    /// </summary>
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target = null;
        [SerializeField] private float smoothSpeed = 8f;
        [SerializeField] private Vector3 offset = new Vector3(0f, 0.5f, -10f);

        private void LateUpdate()
        {
            if (target == null)
            {
                var playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null)
                    target = playerObj.transform;
                else
                    return;
            }

            Vector3 desired = target.position + offset;
            desired.z = offset.z;
            transform.position = Vector3.Lerp(transform.position, desired, smoothSpeed * Time.deltaTime);
        }

        /// <summary>Assigns the follow target and snaps the camera immediately in Edit/Play setup.</summary>
        public void SetTarget(Transform newTarget, bool snapImmediately = false)
        {
            target = newTarget;
            if (snapImmediately && target != null)
            {
                Vector3 pos = target.position + offset;
                pos.z = offset.z;
                transform.position = pos;
            }
        }
    }
}
