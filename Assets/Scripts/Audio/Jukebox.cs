using UnityEngine;

/// <summary>
/// The jukebox prop — an Interactable that opens the JukeboxUI panel on E.
///
/// GENERATED GEOMETRY (context menu "Rebuild Jukebox"): a wooden cabinet with
/// a glowing arch grille, brass horn, and a crank handle. Sized by sliders.
///
/// It does NOT own the music — MusicManager does. The jukebox is just a
/// physical control panel for it, so multiple jukeboxes all drive the same
/// playlist.
///
/// MATERIALS (read this):
/// - Assign woodMaterial / brassMaterial in the Inspector for best results —
///   sharedMaterial assignment is safe everywhere and previews in edit mode.
/// - If a material slot is EMPTY: in Play mode the cube gets tinted via a
///   runtime material instance (safe). In EDIT mode it stays Unity-gray —
///   deliberate, because tinting shared materials in edit mode corrupts
///   Unity's built-in default material (the fatal error we hit).
///
/// House rule respected: generated children are named JB_*, render-only, and
/// the root carries the single BoxCollider.
/// </summary>
public class Jukebox : Interactable
{
    [Header("Cabinet")]
    [Range(0.5f, 3f)] public float bodyWidth  = 1.1f;
    [Range(0.5f, 3f)] public float bodyHeight = 1.6f;
    [Range(0.3f, 2f)] public float bodyDepth  = 0.6f;

    [Header("Details")]
    [Range(0.1f, 1f)] public float grilleWidth  = 0.7f;
    [Range(0.1f, 1f)] public float grilleHeight = 0.55f;
    public bool  addHorn  = true;
    public bool  addCrank = true;

    [Header("Materials")]
    public Material woodMaterial;
    public Material brassMaterial;
    public Color woodTint  = new Color(0.33f, 0.21f, 0.12f);
    public Color brassTint = new Color(0.72f, 0.58f, 0.26f);
    public Color glowTint  = new Color(1f, 0.78f, 0.42f);

    [Header("Interaction")]
    public string promptText = "Wind the Jukebox";

    public override string InteractionPrompt => promptText;

    void Start()
    {
        if (transform.Find("JB_Body") == null) Rebuild();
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

    public override void OnInteract(GameObject interactor)
    {
        if (JukeboxUI.Instance != null)
            JukeboxUI.Instance.Open(this);
        else if (MusicManager.Instance != null)
            MusicManager.Instance.TogglePlay();   // fallback: no panel in scene
    }

    // ======================================================================
    //  GEOMETRY
    // ======================================================================

    [ContextMenu("Rebuild Jukebox")]
    void Rebuild()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            if (transform.GetChild(i).name.StartsWith("JB_"))
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }
        }

        float w = bodyWidth, h = bodyHeight, d = bodyDepth;

        // cabinet body — pivot at floor, so the box sits centred on the root
        MakeCube("JB_Body", new Vector3(0f, h * 0.5f, 0f),
                 new Vector3(w, h, d), woodMaterial, woodTint);

        // base plinth — slightly wider, grounds it visually
        MakeCube("JB_Plinth", new Vector3(0f, 0.08f, 0f),
                 new Vector3(w * 1.1f, 0.16f, d * 1.1f), woodMaterial, woodTint);

        // top cornice
        MakeCube("JB_Cornice", new Vector3(0f, h + 0.05f, 0f),
                 new Vector3(w * 1.06f, 0.1f, d * 1.06f), woodMaterial, woodTint);

        // glowing arch grille, set proud of the front face (avoids z-fighting)
        MakeCube("JB_Grille", new Vector3(0f, h * 0.56f, d * 0.5f + 0.012f),
                 new Vector3(grilleWidth, grilleHeight, 0.024f), null, glowTint);

        // grille bars — thin brass strips across the glow
        int bars = 4;
        for (int i = 0; i < bars; i++)
        {
            float t = (i + 1f) / (bars + 1f);
            float y = h * 0.56f - grilleHeight * 0.5f + grilleHeight * t;
            MakeCube("JB_GrilleBar_" + i,
                     new Vector3(0f, y, d * 0.5f + 0.026f),
                     new Vector3(grilleWidth * 0.96f, 0.022f, 0.014f),
                     brassMaterial, brassTint);
        }

        // brass horn on top
        if (addHorn)
        {
            MakeCube("JB_HornBase", new Vector3(0f, h + 0.22f, 0f),
                     new Vector3(0.16f, 0.24f, 0.16f), brassMaterial, brassTint);
            MakeCube("JB_HornBell", new Vector3(0f, h + 0.42f, 0f),
                     new Vector3(0.46f, 0.2f, 0.46f), brassMaterial, brassTint);
        }

        // crank on the right side
        if (addCrank)
        {
            MakeCube("JB_CrankArm", new Vector3(w * 0.5f + 0.07f, h * 0.42f, 0f),
                     new Vector3(0.14f, 0.045f, 0.045f), brassMaterial, brassTint);
            MakeCube("JB_CrankKnob", new Vector3(w * 0.5f + 0.14f, h * 0.42f - 0.09f, 0f),
                     new Vector3(0.055f, 0.16f, 0.055f), brassMaterial, brassTint);
        }

        // one collider on the root
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, h * 0.5f, 0f);
        col.size   = new Vector3(w * 1.12f, h + 0.1f, d * 1.12f);
        col.isTrigger = false;
    }

    void MakeCube(string objName, Vector3 localPos, Vector3 localScale,
                  Material mat, Color tint)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(transform, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = localScale;

        Collider c = cube.GetComponent<Collider>();
        if (Application.isPlaying) Destroy(c);
        else DestroyImmediate(c);

        var r = cube.GetComponent<Renderer>();
        if (r == null) return;

        if (mat != null)
        {
            // Assigned material — sharedMaterial is safe in play AND edit mode.
            r.sharedMaterial = mat;
        }
        else if (Application.isPlaying)
        {
            // Play mode, no material: tint via a runtime instance. Standard,
            // safe — instances created at runtime are cleaned up on unload.
            r.material.color = tint;
        }
        // Edit mode, no material: leave Unity's default gray. Deliberately
        // does nothing — that's the whole point.
    }
}
