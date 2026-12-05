using UnityEngine;

public class KillPlane : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (PlayerStats.Instance != null)
            PlayerStats.Instance.Die("the Void");   // shows DeathScreen, respawn reloads
    }
}
