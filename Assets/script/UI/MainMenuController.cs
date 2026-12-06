using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RFCatacombs.UI
{
    /// <summary>
    /// Controls Main Menu navigation, Settings modal (volume & fullscreen),
    /// Credit modal, and application exit for Ghostly Shortcut.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        private const string VolumePrefKey = "MasterVolume";
        private const string FullscreenPrefKey = "Fullscreen";

        [Header("Scene Navigation")]
        [SerializeField] private string gameSceneName = "Gameplay";

        [Header("Menu Buttons")]
        [SerializeField] private Button playButton = null;
        [SerializeField] private Button howToPlayButton = null;
        [SerializeField] private Button settingsButton = null;
        [SerializeField] private Button creditButton = null;
        [SerializeField] private Button quitButton = null;

        [Header("How To Play Modal")]
        [SerializeField] private GameObject howToPlayPanel = null;
        [SerializeField] private Button closeHowToPlayButton = null;

        [Header("Settings Modal")]
        [SerializeField] private GameObject settingsPanel = null;
        [SerializeField] private Button closeSettingsButton = null;
        [SerializeField] private Slider volumeSlider = null;
        [SerializeField] private Toggle fullscreenToggle = null;

        [Header("Credit Modal")]
        [SerializeField] private GameObject creditPanel = null;
        [SerializeField] private Button closeCreditButton = null;

        private void Awake()
        {
            if (playButton != null)
                playButton.onClick.AddListener(PlayGame);

            if (howToPlayButton != null)
                howToPlayButton.onClick.AddListener(OpenHowToPlay);

            if (closeHowToPlayButton != null)
                closeHowToPlayButton.onClick.AddListener(CloseHowToPlay);

            if (settingsButton != null)
                settingsButton.onClick.AddListener(OpenSettings);

            if (closeSettingsButton != null)
                closeSettingsButton.onClick.AddListener(CloseSettings);

            if (creditButton != null)
                creditButton.onClick.AddListener(OpenCredit);

            if (closeCreditButton != null)
                closeCreditButton.onClick.AddListener(CloseCredit);

            if (quitButton != null)
                quitButton.onClick.AddListener(QuitGame);

            InitSettingsValues();

            if (howToPlayPanel != null)
                howToPlayPanel.SetActive(false);

            if (settingsPanel != null)
                settingsPanel.SetActive(false);

            if (creditPanel != null)
                creditPanel.SetActive(false);
        }

        private void InitSettingsValues()
        {
            float savedVol = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
            AudioListener.volume = Mathf.Clamp01(savedVol);

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(AudioListener.volume);
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }

            bool savedFs = PlayerPrefs.GetInt(FullscreenPrefKey, Screen.fullScreen ? 1 : 0) == 1;
            Screen.fullScreen = savedFs;

            if (fullscreenToggle != null)
            {
                fullscreenToggle.SetIsOnWithoutNotify(savedFs);
                fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (howToPlayPanel != null && howToPlayPanel.activeSelf)
                    CloseHowToPlay();
                else if (settingsPanel != null && settingsPanel.activeSelf)
                    CloseSettings();
                else if (creditPanel != null && creditPanel.activeSelf)
                    CloseCredit();
            }
        }

        private void OnDestroy()
        {
            if (playButton != null) playButton.onClick.RemoveListener(PlayGame);
            if (howToPlayButton != null) howToPlayButton.onClick.RemoveListener(OpenHowToPlay);
            if (closeHowToPlayButton != null) closeHowToPlayButton.onClick.RemoveListener(CloseHowToPlay);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OpenSettings);
            if (closeSettingsButton != null) closeSettingsButton.onClick.RemoveListener(CloseSettings);
            if (creditButton != null) creditButton.onClick.RemoveListener(OpenCredit);
            if (closeCreditButton != null) closeCreditButton.onClick.RemoveListener(CloseCredit);
            if (quitButton != null) quitButton.onClick.RemoveListener(QuitGame);

            if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(OnVolumeChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);
        }

        /// <summary>Loads the Catacombs gameplay scene.</summary>
        public void PlayGame()
        {
            if (!string.IsNullOrEmpty(gameSceneName))
                SceneManager.LoadScene(gameSceneName);
        }

        /// <summary>Opens the How To Play modal.</summary>
        public void OpenHowToPlay()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (creditPanel != null) creditPanel.SetActive(false);
            if (howToPlayPanel != null) howToPlayPanel.SetActive(true);
        }

        /// <summary>Closes the How To Play modal.</summary>
        public void CloseHowToPlay()
        {
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
        }

        /// <summary>Opens the Settings modal.</summary>
        public void OpenSettings()
        {
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            if (creditPanel != null) creditPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        /// <summary>Closes the Settings modal.</summary>
        public void CloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        /// <summary>Opens the Credit modal.</summary>
        public void OpenCredit()
        {
            if (howToPlayPanel != null) howToPlayPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (creditPanel != null) creditPanel.SetActive(true);
        }

        /// <summary>Closes the Credit modal.</summary>
        public void CloseCredit()
        {
            if (creditPanel != null) creditPanel.SetActive(false);
        }

        private void OnVolumeChanged(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(VolumePrefKey, clamped);
            PlayerPrefs.Save();
        }

        private void OnFullscreenChanged(bool isFullscreen)
        {
            Screen.fullScreen = isFullscreen;
            PlayerPrefs.SetInt(FullscreenPrefKey, isFullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Exits the game (or stops Play Mode in the Unity Editor).</summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
