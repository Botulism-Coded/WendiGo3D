using UnityEngine;

/// <summary>
/// The mythic orchard, one script. Four fruits, one pickup pattern
/// (mirrors ApplePickup exactly):
/// - GoldenApple  — full health restore (Iðunn's apples of youth)
/// - PoisonApple  — damages health (feed to thieves someday; hurts you today)
/// - BlackCherry  — +5 cherries (Prunus serotina — botanically real)
/// - PomegranateSeed — PERSEPHONE BINDING: eat a seed and your next six
///   deaths respawn you HERE (the pomegranate tree's roots). Six seeds,
///   six returns — the contract of the underworld, enforced by fruit.
///
/// HOUSE RULES:
/// - Children named MF_* are render-only (no colliders)
/// - Proximity collection via Update distance check (same net as CherryPickup)
/// - Materials: sharedMaterial if assigned, runtime tint in Play mode only,
///   Unity-gray in edit mode with no material assigned
///
/// RESPAWN HOOKUP (important): in whatever script handles player death/
/// respawn, replace the hardcoded spawn position with:
///     Vector3 spawn = MythicFruit.OnDeathRespawn(defaultSpawnPos);
/// Until you wire that, pomegranates still collect and bind — they just
/// won't redirect the respawn yet. The state lives in statics so it survives
/// however your respawn is implemented.
/// </summary>
public class MythicFruit : MonoBehaviour
{
    public enum FruitKind { GoldenApple, PoisonApple, BlackCherry, PomegranateSeed }

    [Header("Fruit")]
    public FruitKind kind = FruitKind.PomegranateSeed;

    [Header("Collection")]
    [Range(0.5f, 5f)] public float collectRadius = 2.5f;

    [Header("Effects")]
    [Range(1, 10)]  public int blackCherryValue = 5;   // BlackCherry only
    [Range(1, 10)]  public int poisonDrain = 5;         // PoisonApple only
    [Range(1, 12)]  public int persephoneDeaths = 6;    // Pomegranate only

    [Header("Audio")]
    public AudioClip collectSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    [Header("Materials")]
    public Material fruitMaterial; // optional override for all kinds

    // ---- Persephone binding state (survives via statics) ----
    public static Vector3 BoundRespawnPoint { get; private set; }
    public static int DeathsRemaining { get; private set; }
    public static bool HasBound => DeathsRemaining > 0;

    private bool collected;

    void Start()
    {
        if (transform.Find("MF_Body") == null) Rebuild();
    }

    #if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Rebuild(); };
    }
    #endif

    void Update()
    {
        if (collected) return;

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

        switch (kind)
        {
            case FruitKind.GoldenApple:
                if (stats != null)
                {
                    stats.health = stats.maxHealth;
                    Debug.Log("Golden apple — Iðunn's gift. Health fully restored.");
                }
                break;

            case FruitKind.PoisonApple:
                if (stats != null)
                {
                    stats.health = Mathf.Max(0f, stats.health - poisonDrain);
                    Debug.Log($"Poison apple! Health drained ({poisonDrain}). " +
                    "Why did you eat that?");
                }
                break;

            case FruitKind.BlackCherry:
                if (stats != null)
                {
                    stats.AddCherry(blackCherryValue);
                    Debug.Log($"Black cherry — rare stock. +{blackCherryValue} cherries.");
                }
                break;

            case FruitKind.PomegranateSeed:
                BoundRespawnPoint = transform.position;
                DeathsRemaining = persephoneDeaths;
                Debug.Log($"Pomegranate seed. Your soul is bound to this spot for the " +
                $"next {persephoneDeaths} deaths. Six seeds, six returns.");
                break;
        }

        if (SoundManager.Instance != null && collectSound != null)
            SoundManager.Instance.PlaySFX(collectSound, transform.position, sfxVolume);

        Destroy(gameObject);
    }

    // ======================================================================
    //  PERSEPHONE RESPAWN — call this from your death/respawn code
    // ======================================================================

    /// <summary>
    /// Call when the player dies. Returns the position they should respawn at:
    /// the pomegranate binding if one is active (and consumes one death of
    /// it), otherwise the default spawn you pass in.
    ///
    /// Usage in your respawn script:
    ///     transform.position = MythicFruit.OnDeathRespawn(defaultSpawn);
    /// </summary>
    public static Vector3 OnDeathRespawn(Vector3 defaultSpawn)
    {
        if (DeathsRemaining > 0)
        {
            DeathsRemaining--;
            if (DeathsRemaining == 0)
                Debug.Log("The pomegranate's hold on you is spent. The contract is fulfilled.");
            else
                Debug.Log($"The seed pulls you back. {DeathsRemaining} return(s) remain.");
            return BoundRespawnPoint;
        }
        return defaultSpawn;
    }

    /// <summary>Manually clear any active binding (debug/cheat use).</summary>
    public static void ClearBinding()
    {
        DeathsRemaining = 0;
    }

    // ======================================================================
    //  GEOMETRY
    // ======================================================================

    [ContextMenu("Rebuild Fruit")]
    void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            if (transform.GetChild(i).name.StartsWith("MF_"))
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }
        }

        switch (kind)
        {
            case FruitKind.GoldenApple:      BuildApple(new Color(1f, 0.82f, 0.2f));  break; // gold
            case FruitKind.PoisonApple:     BuildApple(new Color(0.45f, 0.1f, 0.35f)); break; // bruised violet
            case FruitKind.BlackCherry:     BuildCherry(new Color(0.12f, 0.05f, 0.08f)); break; // near-black
            case FruitKind.PomegranateSeed: BuildPomegranate(); break;
        }
    }

    // ---------- builders ----------

    void BuildApple(Color tint)
    {
        var body = Sphere("MF_Body", Vector3.zero, tint);
        body.transform.localScale = new Vector3(0.4f, 0.38f, 0.4f); // slightly squat

        // stem
        var stem = Cube("MF_Stem", new Vector3(0f, 0.22f, 0f),
                        new Vector3(0.04f, 0.14f, 0.04f),
                        new Color(0.4f, 0.26f, 0.1f));
        stem.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);

        // leaf
        var leaf = Cube("MF_Leaf", new Vector3(0.09f, 0.24f, 0.02f),
                        new Vector3(0.16f, 0.02f, 0.09f),
                        new Color(0.2f, 0.5f, 0.15f));
        leaf.transform.localRotation = Quaternion.Euler(0f, 40f, 50f);
    }

    void BuildCherry(Color tint)
    {
        Sphere("MF_Body", Vector3.zero, tint).transform.localScale =
        Vector3.one * 0.28f;

        var stem = Cube("MF_Stem", new Vector3(0f, 0.3f, 0f),
                        new Vector3(0.025f, 0.34f, 0.025f),
                        new Color(0.35f, 0.4f, 0.15f));
        stem.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
    }

    void BuildPomegranate()
    {
        var body = Sphere("MF_Body", Vector3.zero, new Color(0.62f, 0.1f, 0.12f));
        body.transform.localScale = new Vector3(0.42f, 0.4f, 0.42f);

        // the crown — small calyx spikes ringing the top
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            float r = 0.09f;
            var spike = Cube("MF_Crown_" + i,
                             new Vector3(Mathf.Cos(a) * r, 0.26f, Mathf.Sin(a) * r),
                             new Vector3(0.05f, 0.12f, 0.05f),
                             new Color(0.75f, 0.25f, 0.1f));
            spike.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f)
            * Quaternion.Euler(14f, 0f, 0f);
        }
    }

    // ---------- primitives (render-only, safe materials) ----------

    GameObject Sphere(string objName, Vector3 localPos, Color tint)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = objName;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * 0.4f;
        StripAndTint(go, tint);
        return go;
    }

    GameObject Cube(string objName, Vector3 localPos, Vector3 localScale, Color tint)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = objName;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        StripAndTint(go, tint);
        return go;
    }

    void StripAndTint(GameObject go, Color tint)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        var r = go.GetComponent<Renderer>();
        if (r == null) return;
        if (fruitMaterial != null) { r.sharedMaterial = fruitMaterial; return; }
        if (Application.isPlaying) r.material.color = tint;
        // edit mode + no material: gray, no leaks — the jukebox lesson
    }
}
