using UnityEngine;

namespace RFCatacombs.Audio
{
    /// <summary>
    /// Ensures background music plays continuously in the Gameplay scene
    /// and honors the saved MasterVolume setting from the Main Menu.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GameplayMusicPlayer : MonoBehaviour
    {
        private const string VolumePrefKey = "MasterVolume";

        private AudioSource audioSource;

        private void Awake()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, 1f));

            audioSource = GetComponent<AudioSource>();
            if (audioSource != null)
            {
                audioSource.loop = true;
                audioSource.spatialBlend = 0f;
                if (audioSource.clip != null && !audioSource.isPlaying)
                    audioSource.Play();
            }
        }
    }
}
