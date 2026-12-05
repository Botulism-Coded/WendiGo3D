using UnityEngine;

/// <summary>
/// An apple that restores health (PlayerStats.health) when collected.
///
/// Follows the CherryPickup pattern: proximity collection (walk near it, it
/// goes into you), a one-shot collected guard, chime via SoundManager.
///
/// HOUSE RULES RESPECTED:
/// - Children named AP_* are render-only (no colliders on them)
/// - The root carries the single trigger BoxCollider (get-or-add, never stacks)
/// - Materials: sharedMaterial if assigned; runtime tint only in Play mode,
///   Unity-gray in edit mode (the jukebox lesson)
/// - Never parented under anything that moves
/// </summary>
public class ApplePickup : MonoBehaviour
{
    [Header("Collection")]
    [Range(0.5f, 5f)] public float collectRadius = 2.5f;

    [Header("Effect")]
    [Range(1, 50)] public int healthRestored = 20;
    [Tooltip("Clamp health to PlayerStats.maxHealth")]
    public bool clampToMax = true;

    [Header("Audio")]
    public AudioClip collectSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    [Header("Look")]
    public Material appleMaterial;
    public Color redTint = new Color(0.8f, 0.15f, 0.15f);
    public Color stemTint = new Color(0.5f, 0.3f, 0.1f);

    private bool collected;

    void Start()
    {
        // Auto-generate apple geometry if none exists
        if (transform.Find("AP_Apple") == null) Rebuild();
    }

    #if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) Rebuild();
        };
    }
    #endif

    void Update()
    {
        if (collected) return;

        // Proximity collection — same net as CherryPickup
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        Vector3 flat = player.transform.position - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= collectRadius) Collect();
    }

    void Collect()
    {
        if (collected) return;
        collected = true;

        var stats = PlayerStats.Instance;
        if (stats != null)
        {
            stats.health += healthRestored;
            if (clampToMax)
                stats.health = Mathf.Min(stats.maxHealth, stats.health);
            Debug.Log($"Apple eaten! Health +{healthRestored} ({stats.health}/{stats.maxHealth})");
        }

        if (SoundManager.Instance != null && collectSound != null)
            SoundManager.Instance.PlaySFX(collectSound, transform.position, sfxVolume);

        Destroy(gameObject);
    }

    // ======================================================================
    //  GEOMETRY
    // ======================================================================

    [ContextMenu("Rebuild Apple")]
    void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            if (transform.GetChild(i).name.StartsWith("AP_"))
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }
        }

        // Core apple sphere
        var apple = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        apple.name = "AP_Apple";
        apple.transform.SetParent(transform, false);
        apple.transform.localPosition = Vector3.zero;
        apple.transform.localScale = Vector3.one * 0.4f;
        StripCollider(apple);
        SafeMaterial(apple.GetComponent<Renderer>(), appleMaterial, redTint);

        // Stem — tilted cylinder poking out the top
        var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stem.name = "AP_Stem";
        stem.transform.SetParent(apple.transform, false);
        stem.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
        stem.transform.localPosition = new Vector3(0f, 0.24f, 0f);
        stem.transform.localScale = new Vector3(0.05f, 0.1f, 0.05f);
        StripCollider(stem);
        SafeMaterial(stem.GetComponent<Renderer>(), appleMaterial, stemTint);

        // Leaf — flattened cube near the stem
        var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = "AP_Leaf";
        leaf.transform.SetParent(apple.transform, false);
        leaf.transform.localRotation = Quaternion.Euler(0f, 40f, 55f);
        leaf.transform.localPosition = new Vector3(0.08f, 0.22f, 0f);
        leaf.transform.localScale = new Vector3(0.18f, 0.02f, 0.1f);
        StripCollider(leaf);
        SafeMaterial(leaf.GetComponent<Renderer>(), appleMaterial,
                     new Color(0.2f, 0.5f, 0.15f));

        // Root trigger collider — get-or-add so rebuilds never stack duplicates
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = new Vector3(0.6f, 0.6f, 0.6f);
        col.isTrigger = true;
    }

    void StripCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }

    /// <summary>The jukebox-safe material pattern:
    /// sharedMaterial if provided; runtime tint in Play mode only;
    /// Unity-gray in edit mode when no material is assigned.</summary>
    void SafeMaterial(Renderer r, Material mat, Color tint)
    {
        if (r == null) return;
        if (mat != null) { r.sharedMaterial = mat; return; }
        if (Application.isPlaying) r.material.color = tint;
        // edit mode + no material: deliberately nothing
    }
}
