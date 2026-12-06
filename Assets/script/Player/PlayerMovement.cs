using UnityEngine;
using UnityEngine.InputSystem;

namespace RFCatacombs.Player
{
    /// <summary>
    /// Handles 4/8-directional top-down movement (WASD / Arrow Keys / Gamepad)
    /// and 4-directional Idle / Walk / Run Animator parameters for the Swordsman character.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Animator))]
    public class PlayerMovement : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float runSpeed = 7.2f;

        private Rigidbody2D rb;
        private Animator animator;
        private Vector2 moveInput;
        private Vector2 lastFacing = new Vector2(0f, -1f);
        private bool isRunning;

        public Vector2 FacingDirection => lastFacing;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
        }

        private void Update()
        {
            ReadInput();
            UpdateAnimator();
        }

        private void FixedUpdate()
        {
            if (moveInput.sqrMagnitude > 0.001f)
            {
                float currentSpeed = isRunning ? runSpeed : walkSpeed;
                rb.linearVelocity = moveInput.normalized * currentSpeed;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
        }

        private void ReadInput()
        {
            Vector2 input = Vector2.zero;
            bool shiftHeld = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }

            var gp = Gamepad.current;
            if (gp != null && input.sqrMagnitude < 0.01f)
            {
                Vector2 stick = gp.leftStick.ReadValue();
                Vector2 dpad = gp.dpad.ReadValue();
                Vector2 padInput = dpad.sqrMagnitude > stick.sqrMagnitude ? dpad : stick;
                if (padInput.sqrMagnitude > 0.04f)
                    input = padInput;
                shiftHeld |= gp.buttonSouth.isPressed;
            }

            moveInput = input.sqrMagnitude > 1f ? input.normalized : input;
            isRunning = shiftHeld && moveInput.sqrMagnitude > 0.01f;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                // Snap facing cleanly for crisp 4-directional pixel sprite selection
                if (Mathf.Abs(moveInput.x) >= Mathf.Abs(moveInput.y))
                    lastFacing = new Vector2(Mathf.Sign(moveInput.x), 0f);
                else
                    lastFacing = new Vector2(0f, Mathf.Sign(moveInput.y));
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null || !animator.isActiveAndEnabled || !animator.isInitialized || animator.runtimeAnimatorController == null)
                return;

            animator.SetFloat(MoveXHash, lastFacing.x);
            animator.SetFloat(MoveYHash, lastFacing.y);

            float animSpeed = 0f;
            if (moveInput.sqrMagnitude > 0.01f)
                animSpeed = isRunning ? 1f : 0.5f;

            animator.SetFloat(SpeedHash, animSpeed);
        }
    }
}
