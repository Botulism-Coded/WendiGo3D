using UnityEngine;

/// <summary>
/// Grid-of-cubes iron portcullis.
///
/// PIVOT-FREE: the script captures wherever you placed the root as the CLOSED
/// position in Awake, then travels raisedHeight up from there. Move the root
/// around freely in the editor — the script follows your placement instead of
/// snapping to zero.
///
/// GRID: hand-built children (VerticalBar / HorizontalBar) are the source of
/// truth. The "Rebuild Iron Grid" generator is still here if you ever want to
/// regenerate from scratch, but DO NOT run it on a hand-built grid unless you
/// delete the hand-built bars first — it only cleans up its own "PC_" children.
///
/// COLLIDER: one BoxCollider on the root does the blocking. Use
/// "Fit Collider To Grid" to size it to your actual bars.
/// </summary>
public class Portcullis : Interactable
{
    [Header("Grid Dimensions (match your built grid)")]
    [Tooltip("Total height of the grid = how far it must travel to clear the doorway")]
    public float passageHeight = 7f;
    public float passageWidth = 4f;

    [Header("Movement")]
    [Tooltip("How far up the grid travels when open. Should equal passageHeight for a clean clear.")]
    public float raisedHeight = 7f;
    [Tooltip("Units per second — slow and heavy feels right, like real machinery")]
    public float moveSpeed = 1.2f;
    public bool startOpen = false;

    [Header("Linked Gate (optional)")]
    [Tooltip("The other portcullis. If set, operating either operates both. Wire BOTH gates to each other for two-way operation.")]
    public Portcullis twin;

    [Header("Generator (only used by Rebuild Iron Grid)")]
    public Material ironMaterial;
    [Range(2, 20)] public int verticalBars = 10;
    [Range(0.1f, 0.6f)] public float barThickness = 0.25f;
    [Range(1, 10)] public int braceRows = 6;
    public bool spikedTips = false;

    [Header("Audio")]
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip rejectSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    [Header("Safety")]
    [Tooltip("Refuse to lower if the player is within this horizontal distance (don't squash anyone).")]
    public float playerClearRadius = 2f;

    private bool open;
    private float restY;      // captured CLOSED position — whatever you placed
    private float targetY;

    public bool IsOpen => open;

    public override string InteractionPrompt => open ? "Lower Portcullis" : "Raise Portcullis";

    void Awake()
    {
        // Capture the authored placement as the CLOSED position.
        restY = transform.localPosition.y;

        open = startOpen;
        targetY = open ? restY + raisedHeight : restY;

        Vector3 lp = transform.localPosition;
        lp.y = targetY;
        transform.localPosition = lp;
    }

    public override void OnInteract(GameObject interactor)
    {
        bool wantOpen = !open;

        // SAFETY: never lower the grid onto the player standing under it
        if (!wantOpen && interactor != null)
        {
            Vector3 flat = interactor.transform.position - transform.position;
            flat.y = 0f;
            if (flat.magnitude < playerClearRadius)
            {
                if (SoundManager.Instance != null)
                    SoundManager.Instance.PlaySFX(rejectSound, transform.position, sfxVolume);
                return;
            }
        }

        SetState(wantOpen);

        // Operate the linked gate too (driven directly — no recursion)
        if (twin != null)
            twin.SetState(wantOpen);
    }

    /// <summary>Snap the gate to a state and play its sound. Safe to call externally.</summary>
    public void SetState(bool newOpen)
    {
        open = newOpen;
        targetY = open ? restY + raisedHeight : restY;

        if (SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(open ? openSound : closeSound,
                                          transform.position, sfxVolume);
    }

    void Update()
    {
        // Slow, constant-speed grind — same MoveTowards feel as the chest lid
        Vector3 lp = transform.localPosition;
        if (Mathf.Approximately(lp.y, targetY)) return;

        lp.y = Mathf.MoveTowards(lp.y, targetY, moveSpeed * Time.deltaTime);
        transform.localPosition = lp;
    }

    //  HELPERS

    [ContextMenu("Fit Collider To Grid (children)")]
    void FitColliderToChildren()
    {
        Renderer[] rends = GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) { Debug.LogWarning("Portcullis: no renderers to fit."); return; }

        Bounds local = new Bounds();
        bool first = true;

        foreach (Renderer r in rends)
        {
            Bounds b = r.bounds;              // world-space AABB
            Vector3 c = b.center, e = b.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                                                 (i & 2) == 0 ? -e.y : e.y,
                                                 (i & 4) == 0 ? -e.z : e.z);
                Vector3 lp = transform.InverseTransformPoint(corner);
                if (first) { local = new Bounds(lp, Vector3.zero); first = false; }
                else local.Encapsulate(lp);
            }
        }

        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.center = local.center;
        col.size = local.size;
        col.isTrigger = false;

        Debug.Log($"Portcullis: fitted collider — center {col.center}, size {col.size} on {name}");
    }

    [ContextMenu("Strip Child Colliders (keep root)")]
    void StripChildColliders()
    {
        int stripped = 0;
        foreach (Transform child in transform)
        {
            Collider c = child.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
                stripped++;
            }
        }
        Debug.Log($"Portcullis: stripped {stripped} child colliders on {name}. " +
        "Run 'Fit Collider To Grid' to resize the root collider.");
    }

    // ============  OPTIONAL GENERATOR (see header note)  ============

    [ContextMenu("Rebuild Iron Grid (deletes PC_ children only)")]
    void RebuildGrid()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name.StartsWith("PC_"))
            {
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        // --- Vertical bars ---
        for (int b = 0; b < verticalBars; b++)
        {
            float t = (verticalBars == 1) ? 0.5f : b / (float)(verticalBars - 1);
            float x = Mathf.Lerp(-passageWidth / 2f + barThickness,
                                 passageWidth / 2f - barThickness, t);

            MakeCube("PC_Bar_" + b,
                     new Vector3(x, passageHeight / 2f, 0f),
                     new Vector3(barThickness, passageHeight, barThickness));

            if (spikedTips)
                MakeCube("PC_Tip_" + b,
                         new Vector3(x, -0.2f, 0f),
                         new Vector3(barThickness * 0.5f, 0.5f, barThickness * 0.5f));
        }

        // --- Horizontal braces: top bar flush with grid top, evenly stepped ---
        float margin = barThickness / 2f;                       // half a bar
        float top = passageHeight / 2f - margin;                // centre-pivot coords
        float bottom = -passageHeight / 2f + margin;
        for (int r = 0; r < braceRows; r++)
        {
            float t = (braceRows == 1) ? 0.5f : r / (float)(braceRows - 1);
            float y = Mathf.Lerp(top, bottom, t);

            MakeCube("PC_Brace_" + r,
                     new Vector3(0f, y, 0f),
                     new Vector3(passageWidth, barThickness, barThickness * 1.2f));
        }

        FitColliderToChildren();
        Debug.Log($"Portcullis: rebuilt grid — {verticalBars} bars, {braceRows} braces on {name}");
    }

    void MakeCube(string objName, Vector3 localPos, Vector3 localScale)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(transform, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = localScale;

        Collider c = cube.GetComponent<Collider>();
        if (c != null)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        if (ironMaterial != null)
            cube.GetComponent<Renderer>().sharedMaterial = ironMaterial;
    }

    // Shows where the grid parks when raised, relative to YOUR placement
    void OnDrawGizmosSelected()
    {
        float rest = Application.isPlaying ? restY : transform.localPosition.y;

        Gizmos.color = open ? new Color(0f, 1f, 0.4f, 0.5f) : new Color(1f, 0.85f, 0.2f, 0.5f);
        Vector3 closedCenter = transform.parent != null
        ? transform.parent.TransformPoint(new Vector3(transform.localPosition.x, rest, transform.localPosition.z))
        : transform.position;

        Vector3 raisedCenter = closedCenter + Vector3.up * raisedHeight;

        Gizmos.DrawWireCube(closedCenter, new Vector3(passageWidth, passageHeight, 0.5f));
        Gizmos.color = new Color(0f, 1f, 0.4f, 0.35f);
        Gizmos.DrawWireCube(raisedCenter, new Vector3(passageWidth, passageHeight, 0.5f));
        Gizmos.DrawLine(closedCenter, raisedCenter);
    }
}
