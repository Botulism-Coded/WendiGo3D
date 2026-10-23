using UnityEngine;
using UnityEngine.SceneManagement;

public class KillPlane : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (PlayerStats.Instance != null)
            PlayerStats.Instance.Die("falling");

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
