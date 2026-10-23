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

        if (cherryCostNotPaid())
        {
            if (SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(rejectSound, transform.position, sfxVolume);
            return;
        }

        PlayerStats.Instance.cherries -= plantCost;
        isPlanted = true;

        targetTree.gameObject.SetActive(true);
        targetTree.PlantAsSapling();

        if (SoundManager.Instance != null && plantSound != null)
            SoundManager.Instance.PlaySFX(plantSound, transform.position, sfxVolume);
    }

    bool cherryCostNotPaid()
    {
        return plantCost > 0 && PlayerStats.Instance != null &&
        PlayerStats.Instance.cherries < plantCost;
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
