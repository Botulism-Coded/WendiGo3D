using UnityEngine;
using TMPro;

public class HudManager : MonoBehaviour
{
    public TextMeshProUGUI cherryCountText;
    public TextMeshProUGUI deathCountText;

    void Update()
    {
        if (PlayerStats.Instance == null) return;

        cherryCountText.text = PlayerStats.Instance.cherries.ToString();
        deathCountText.text  = PlayerStats.Instance.deaths.ToString();
    }
}
