using UnityEngine;

public class PlantingPot : Interactable
{
    [Header("Cost")]
    public int plantCost = 1;

    [Header("Tree")]
    [Tooltip("Drag the CherryTree this pot grows")]
    public CherryTree targetTree;

    [Header("Audio")]
    public AudioClip plantSound;
    public AudioClip rejectSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private bool isPlanted;

    public override string InteractionPrompt
    {
        get
        {
            if (isPlanted) return "";

            if (PlayerStats.Instance == null)
                return ""; // stats missing — show nothing rather than lie

                if (cherryCostNotPaid())
                    return $"Requires {plantCost} cherries";

            return $"Plant Tree ({plantCost})";
        }
    }

    void Start()
    {
        if (targetTree == null)
        {
            Debug.LogWarning($"PlantingPot on {name}: no Target Tree assigned!");
            return;
        }

        targetTree.gameObject.SetActive(false);
    }

    public override void OnInteract(GameObject interactor)
    {
        if (isPlanted) return;

        var stats = PlayerStats.Instance;
        if (stats == null)
        {
            Debug.LogError($"PlantingPot on {name}: PlayerStats.Instance is null! "
            + "Is there a GameObject with PlayerStats in the scene?");
            return;
        }

        if (cherryCostNotPaid())
        {
            if (SoundManager.Instance != null && rejectSound != null)
                SoundManager.Instance.PlaySFX(rejectSound, transform.position, sfxVolume);
            return;
        }

        stats.cherries -= plantCost;
        isPlanted = true;

        targetTree.gameObject.SetActive(true);
        targetTree.PlantAsSapling();

        if (SoundManager.Instance != null && plantSound != null)
            SoundManager.Instance.PlaySFX(plantSound, transform.position, sfxVolume);
    }

    bool cherryCostNotPaid()
    {
        var stats = PlayerStats.Instance;

        return stats != null && plantCost > 0 && stats.cherries < plantCost;
    }

    void OnDrawGizmosSelected()
    {
        if (targetTree != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, targetTree.transform.position);
            Gizmos.DrawWireSphere(targetTree.transform.position, 0.5f);
        }
    }
}
