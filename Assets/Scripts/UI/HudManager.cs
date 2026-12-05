using UnityEngine;
using TMPro;

public class HudManager : MonoBehaviour
{
    public TextMeshProUGUI cherryCountText;
    public TextMeshProUGUI deathCountText;
    public TextMeshProUGUI healthText;

    [Range(0f, 1f)] public float lowHealthFlashThreshold = 0.25f;

    void Update()
    {
        if (PlayerStats.Instance == null) return;

        cherryCountText.text = PlayerStats.Instance.cherries.ToString();
        deathCountText.text  = PlayerStats.Instance.deaths.ToString();

        if (healthText != null)
        {
            float frac = PlayerStats.Instance.health / PlayerStats.Instance.maxHealth;
            healthText.text = $"Health {PlayerStats.Instance.health:F0}/{PlayerStats.Instance.maxHealth}";
            // low-health warning pulse
            healthText.color = frac <= lowHealthFlashThreshold
                ? Color.Lerp(Color.red, Color.white, (Mathf.Sin(Time.time * 6f) + 1f) * 0.5f)
                : Color.white;
        }
    }
}
