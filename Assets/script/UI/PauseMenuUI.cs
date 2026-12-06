using RFCatacombs.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RFCatacombs.UI
{
    /// <summary>
    /// Controls the Pause Menu HUD button and Escape-key pause modal across all gameplay scenes,
    /// freezing Time.timeScale cleanly and suspending player movement/attack while paused.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("Player & Scene")]
        [SerializeField] private PlayerHealth playerHealth = null;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("Pause UI Elements")]
        [SerializeField] private Button pauseButton = null;
        [SerializeField] private GameObject pausePanel = null;
        [SerializeField] private Button resumeButton = null;
        [SerializeField] private Button restartButton = null;
        [SerializeField] private Button mainMenuButton = null;

        private bool isPaused;
        private PlayerMovement cachedMovement;
        private PlayerAttack cachedAttack;
        private bool movementWasEnabled;
        private bool attackWasEnabled;

        public bool IsPaused => isPaused;

        public void SetReferences(
            PlayerHealth health,
            Button hudPauseButton,
            GameObject modalPanel,
            Button resumeBtn,
            Button restartBtn,
            Button menuBtn)
        {
            playerHealth = health;
            pauseButton = hudPauseButton;
            pausePanel = modalPanel;
            resumeButton = resumeBtn;
            restartButton = restartBtn;
            mainMenuButton = menuBtn;
        }

        private void Awake()
        {
            Time.timeScale = 1f;
            isPaused = false;

            if (pausePanel != null)
                pausePanel.SetActive(false);

            if (pauseButton != null)
                pauseButton.onClick.AddListener(TogglePause);

            if (resumeButton != null)
                resumeButton.onClick.AddListener(Resume);

            if (restartButton != null)
                restartButton.onClick.AddListener(RestartGameplay);

            if (mainMenuButton != null)
                mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TogglePause();
        }

        private void OnDestroy()
        {
            if (isPaused)
                Time.timeScale = 1f;

            if (pauseButton != null)
                pauseButton.onClick.RemoveListener(TogglePause);

            if (resumeButton != null)
                resumeButton.onClick.RemoveListener(Resume);

            if (restartButton != null)
                restartButton.onClick.RemoveListener(RestartGameplay);

            if (mainMenuButton != null)
                mainMenuButton.onClick.RemoveListener(ReturnToMainMenu);
        }

        public void TogglePause()
        {
            if (isPaused)
            {
                Resume();
                return;
            }

            if (CanPause())
                Pause();
        }

        private bool CanPause()
        {
            if (playerHealth == null)
                playerHealth = FindFirstObjectByType<PlayerHealth>();

            if (playerHealth != null && playerHealth.IsDead)
                return false;

            if (VictoryUI.IsShowing || ArrowStoryUI.IsShowingOrClosedThisFrame)
                return false;

            return true;
        }

        public void Pause()
        {
            if (isPaused)
                return;

            isPaused = true;
            Time.timeScale = 0f;

            cachedMovement = FindFirstObjectByType<PlayerMovement>();
            if (cachedMovement != null)
            {
                movementWasEnabled = cachedMovement.enabled;
                cachedMovement.enabled = false;

                var rb = cachedMovement.GetComponent<Rigidbody2D>();
                if (rb != null)
                    rb.linearVelocity = Vector2.zero;

                var anim = cachedMovement.GetComponent<Animator>();
                if (anim != null && anim.isActiveAndEnabled && anim.isInitialized && anim.runtimeAnimatorController != null)
                    anim.SetFloat("Speed", 0f);
            }
            else
            {
                movementWasEnabled = false;
            }

            cachedAttack = FindFirstObjectByType<PlayerAttack>();
            if (cachedAttack != null)
            {
                attackWasEnabled = cachedAttack.enabled;
                cachedAttack.enabled = false;
            }
            else
            {
                attackWasEnabled = false;
            }

            if (pauseButton != null)
                pauseButton.gameObject.SetActive(false);

            if (pausePanel != null)
                pausePanel.SetActive(true);
        }

        public void Resume()
        {
            if (!isPaused)
                return;

            isPaused = false;
            Time.timeScale = 1f;

            if (pausePanel != null)
                pausePanel.SetActive(false);

            if (pauseButton != null)
                pauseButton.gameObject.SetActive(true);

            bool playerAlive = playerHealth == null || !playerHealth.IsDead;
            if (playerAlive)
            {
                if (cachedMovement != null && movementWasEnabled)
                    cachedMovement.enabled = true;
                if (cachedAttack != null && attackWasEnabled)
                    cachedAttack.enabled = true;
            }
        }

        public void RestartGameplay()
        {
            isPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ReturnToMainMenu()
        {
            isPaused = false;
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(mainMenuSceneName))
                SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
