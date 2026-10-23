using System.Collections.Generic;
using UnityEngine;

public enum TreeStage { Sapling, Growing, Mature }

public class CherryTree : MonoBehaviour
{
    [Header("Anchors")]
    [Tooltip("Leave empty to auto-find children named 'Anchor...'")]
    public Transform[] anchors;

    [Header("Cherry Prefab")]
    public GameObject cherryPrefab;
    public float budScale = 0.15f;
    public float fullScale = 0.3f;
    [Range(2, 8)] public int growthStages = 4;
    [Range(0f, 1f)] public float stageSmoothing = 0.35f;
    public float cherryGrowTime = 25f;

    [Header("Yield")]
    public int totalCrop = 12;
    public float budInterval = 4f;
    public int maxGrowingAtOnce = 4;

    [Header("Falling")]
    public float fallGravity = -14f;
    public float landOffset = 0.3f;
    public LayerMask groundLayers = ~0;
    public float destroyBelowY = -50f;

    [Header("Tree Growth")]
    [Tooltip("Starting size as a fraction of the full tree (0.12 = starts as a sprig)")]
    [Range(0.02f, 0.5f)] public float startSize = 0.12f;
    [Tooltip("Final size multiplier — 1 = the size you placed it at in the editor")]
    [Range(0.5f, 3f)] public float finishSize = 1f;
    [Tooltip("Growth speed in scale-units per second. Time to mature ≈ (finish - start) / rate. 0.015 ≈ 60 seconds")]
    [Range(0.005f, 0.5f)] public float growthRate = 0.015f;

    [Header("Stage")]
    [Tooltip("Scene-placed trees: set Mature. Pot-grown trees start as Sapling via the pot.")]
    public TreeStage stage = TreeStage.Mature;

    [Header("Audio")]
    public AudioClip budSound;
    public AudioClip landSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    // ---------- runtime ----------
    class Cherry
    {
        public GameObject obj;
        public Transform anchor;
        public Collider col;
        public float growTimer;
        public float fallSpeed;
        public bool falling;
    }

    readonly List<Cherry> active = new List<Cherry>();
    int cropRemaining;
    float budTimer;
    Vector3 baseScale;      // the size as authored in the editor
    Vector3 targetScale;    // baseScale * finishSize
    bool initialized;
    bool fruiting;

    public bool IsMature => stage == TreeStage.Mature;
    public int CropRemaining => cropRemaining;

    void Start()
    {
        EnsureInit();
        if (stage == TreeStage.Mature) BeginFruiting();
    }

    // Idempotent init — safe no matter who calls first (pot or Unity)
    void EnsureInit()
    {
        if (initialized) return;
        initialized = true;

        baseScale = transform.localScale;
        targetScale = baseScale * finishSize;
        cropRemaining = totalCrop;
        budTimer = budInterval;

        if (anchors == null || anchors.Length == 0) AutoFindAnchors();
    }

    void Update()
    {
        if (stage != TreeStage.Mature)
        {
            GrowTree();
            return;
        }

        if (!fruiting) BeginFruiting();

        if (cropRemaining > 0 && active.Count < maxGrowingAtOnce)
        {
            budTimer -= Time.deltaTime;
            if (budTimer <= 0f)
            {
                SpawnBud();
                budTimer = budInterval;
            }
        }

        for (int i = active.Count - 1; i >= 0; i--)
        {
            var c = active[i];
            if (c.obj == null) { active.RemoveAt(i); continue; }

            if (!c.falling) UpdateGrowing(c);
            else UpdateFalling(c, i);
        }
    }

    // ================= GROWTH OF THE TREE ITSELF =================

    void GrowTree()
    {
        // No cherries until the tree reaches full size — this method is the
        // ONLY path to BeginFruiting(), so budding is locked behind maturity.
        transform.localScale = Vector3.MoveTowards(transform.localScale,
                                                   targetScale,
                                                   growthRate * Time.deltaTime);

        if ((targetScale - transform.localScale).sqrMagnitude < 0.000001f)
        {
            transform.localScale = targetScale;
            BeginFruiting();
        }
    }

    void BeginFruiting()
    {
        stage = TreeStage.Mature;
        fruiting = true;
        budTimer = budInterval;
    }

    /// <summary>Called by the planting pot — resets to a tiny sapling.</summary>
    public void PlantAsSapling()
    {
        EnsureInit();
        fruiting = false;
        cropRemaining = totalCrop;
        budTimer = budInterval;
        stage = TreeStage.Sapling;
        transform.localScale = baseScale * startSize;
    }

    // ================= BUDDING =================

    void SpawnBud()
    {
        if (cherryPrefab == null) return;

        Transform chosen = PickFreeAnchor();
        if (chosen == null) return;

        GameObject obj = Instantiate(cherryPrefab, chosen.position, chosen.rotation, chosen);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;
        obj.transform.localScale = Vector3.one * budScale;

        var cp = obj.GetComponent<CherryPickup>();
        if (cp != null) cp.physicsMode = true;

        var rb = obj.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

        var col = obj.GetComponent<Collider>();

        active.Add(new Cherry { obj = obj, anchor = chosen, col = col });
        cropRemaining--;

        if (SoundManager.Instance != null && budSound != null)
            SoundManager.Instance.PlaySFX(budSound, chosen.position, sfxVolume);
    }

    Transform PickFreeAnchor()
    {
        var free = new List<Transform>();
        foreach (var a in anchors)
        {
            if (a == null) continue;
            bool taken = false;
            foreach (var c in active)
                if (c.anchor == a) { taken = true; break; }
                if (!taken) free.Add(a);
        }
        if (free.Count == 0) return null;
        return free[Random.Range(0, free.Count)];
    }

    // ================= CHERRY GROWTH =================

    void UpdateGrowing(Cherry c)
    {
        c.growTimer += Time.deltaTime;
        float t = Mathf.Clamp01(c.growTimer / cherryGrowTime);

        float stepped = Mathf.Floor(t * growthStages) / growthStages;
        float eased = Mathf.Lerp(stepped, t, stageSmoothing);
        float s = Mathf.Lerp(budScale, fullScale, eased);

        c.obj.transform.localScale = Vector3.one * s;

        if (t >= 1f) Detach(c);
    }

    void Detach(Cherry c)
    {
        Vector3 worldScale = c.obj.transform.lossyScale;
        c.obj.transform.SetParent(null, true);
        c.obj.transform.localScale = worldScale;

        c.obj.transform.position += new Vector3(Random.Range(-0.08f, 0.08f), 0f,
                                                Random.Range(-0.08f, 0.08f));

        c.falling = true;
        c.fallSpeed = 0f;
    }

    // ================= FALLING =================

    void UpdateFalling(Cherry c, int index)
    {
        Vector3 pos = c.obj.transform.position;

        if (pos.y < destroyBelowY)
        {
            Destroy(c.obj);
            active.RemoveAt(index);
            return;
        }

        c.fallSpeed += fallGravity * Time.deltaTime;
        float step = Mathf.Abs(c.fallSpeed) * Time.deltaTime;

        if (FindGround(pos, step + 0.4f, out RaycastHit hit))
        {
            c.obj.transform.position = hit.point + Vector3.up * landOffset;
            Land(c);
            active.RemoveAt(index);
            return;
        }

        c.obj.transform.position = pos + Vector3.down * step;
    }

    bool FindGround(Vector3 origin, float distance, out RaycastHit best)
    {
        best = default;
        float closest = float.MaxValue;
        bool found = false;

        var hits = Physics.RaycastAll(origin, Vector3.down, distance, groundLayers);
        foreach (var h in hits)
        {
            if (h.collider.isTrigger) continue;
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < closest) { closest = h.distance; best = h; found = true; }
        }
        return found;
    }

    void Land(Cherry c)
    {

        var cp = c.obj.GetComponent<CherryPickup>();
        if (cp != null) cp.LandAtCurrentPosition();

        if (SoundManager.Instance != null && landSound != null)
            SoundManager.Instance.PlaySFX(landSound, c.obj.transform.position,
                                          sfxVolume * 0.6f);
    }

    // ================= HELPERS =================

    void AutoFindAnchors()
    {
        var found = new List<Transform>();

        foreach (Transform child in transform)
            if (child.name.StartsWith("Anchor")) found.Add(child);

            if (found.Count == 0)
                foreach (Transform child in transform)
                    foreach (Transform grand in child)
                        if (grand.name.StartsWith("Anchor")) found.Add(grand);

                        anchors = found.ToArray();
        Debug.Log($"CherryTree: auto-found {anchors.Length} anchors on {name}");
    }

    void OnDrawGizmosSelected()
    {
        if (anchors == null) return;
        Gizmos.color = new Color(1f, 0.4f, 0.7f, 0.9f);
        foreach (var a in anchors)
            if (a != null) Gizmos.DrawWireSphere(a.position, 0.35f);
    }
}
