using UnityEngine;
using UnityEngine.SceneManagement;

public class LavaHazard : MonoBehaviour
{
    [Header("Death")]
    public string causeOfDeath = "burned";
    public float respawnDelay = 0.5f;

    [Header("Audio")]
    public AudioClip deathSound;        // the Wilhelm scream
    public float deathSoundVolume = 1f;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        Debug.Log($"Death triggered: {causeOfDeath}");

        if (PlayerStats.Instance != null)
            PlayerStats.Instance.Die(causeOfDeath);

        // Play the scream at the player's position — the SoundManager on the
        // persistent GameManager keeps it alive through the scene reload
        if (SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(deathSound, other.transform.position,
                                          deathSoundVolume);

            // Freeze player input (no component disable = no Input System warnings)
            PlayerController pc = other.GetComponent<PlayerController>();
        if (pc != null) pc.paused = true;

        Invoke(nameof(ReloadScene), respawnDelay);
    }

    void ReloadScene() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
}
