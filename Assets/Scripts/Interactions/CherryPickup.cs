using UnityEngine;

public class CherryPickup : MonoBehaviour
{
    public int energyAmount = 1;
    public float bobSpeed = 2f;
    public float bobHeight = 0.15f;

    [Tooltip("Safety net: collect when the player is this close, even if no trigger event fired. 0 disables.")]
    public float collectRadius = 1f;

    [HideInInspector] public bool physicsMode = false; // true while growing on a branch or falling

    private Vector3 startPos;
    private Transform player;
    private bool collected;   // guards against OnTriggerEnter + Update proximity both firing

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        if (physicsMode || collected) return;   // still on the branch, mid-fall, or already counted

        // --- idle bob + spin ---
        float y = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
        transform.position = new Vector3(startPos.x, y, startPos.z);
        transform.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);

        // --- proximity safety net ---
        // Catches any case where the trigger event never fired (collider
        // re-enabled while already overlapping, etc.)
        if (collectRadius <= 0f) return;

        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) player = go.transform;
        }

        if (player != null &&
            (player.position - transform.position).sqrMagnitude <= collectRadius * collectRadius)
        {
            Collect();
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected) return;                 // already counted — Destroy is end-of-frame
        if (physicsMode) return;               // not harvestable while growing/falling
        if (!other.CompareTag("Player")) return;
        Collect();
    }

    void Collect()
    {
        if (collected) return;
        collected = true;

        if (SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(chimeSound, transform.position, 0.9f);

        if (PlayerStats.Instance != null)
            PlayerStats.Instance.AddCherry(energyAmount);

        Destroy(gameObject);
    }

    [Header("Sound")]
    public AudioClip chimeSound;

    /// <summary>
    /// Called by CherryTree when a fallen cherry touches down.
    /// Rebases the bob origin and hands control back to idle bob/spin.
    /// </summary>
    public void LandAtCurrentPosition()
    {
        startPos = transform.position;
        physicsMode = false;
        transform.rotation = Quaternion.identity;
    }
}
