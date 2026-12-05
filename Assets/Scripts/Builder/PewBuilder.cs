using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Procedural church pew generator.
/// Attach to an empty GameObject, position/orient it as the anchor for the
/// FRONT-LEFT pew, then use the context menu (gear icon) -> "Build Pews".
/// </summary>
[ExecuteAlways]
public class PewBuilder : MonoBehaviour
{
    [Header("Pew Dimensions")]
    [Tooltip("Total length of one pew, tip to tip.")]
    [Range(1.0f, 6.0f)] public float pewLength = 3.0f;

    [Tooltip("Seat height from the floor.")]
    [Range(0.35f, 0.55f)] public float seatHeight = 0.45f;

    [Tooltip("Depth of the seat surface front-to-back.")]
    [Range(0.25f, 0.6f)] public float seatDepth = 0.40f;

    [Tooltip("Height of the backrest above the seat.")]
    [Range(0.3f, 0.75f)] public float backHeight = 0.50f;

    [Tooltip("Thickness of boards and panels.")]
    [Range(0.02f, 0.10f)] public float boardThickness = 0.05f;

    [Header("End Panel Shape")]
    [Tooltip("Extra height of the end panel above the backrest top.")]
    [Range(0.0f, 0.4f)] public float endCapRise = 0.15f;

    [Tooltip("Width of the solid end panels.")]
    [Range(0.04f, 0.15f)] public float endPanelWidth = 0.07f;

    [Header("Kneeler & Book Shelf")]
    public bool addKneeler = true;
    [Range(0.08f, 0.25f)] public float kneelerHeight = 0.14f;
    [Range(0.10f, 0.30f)] public float kneelerDepth = 0.18f;

    public bool addBookShelf = true;
    [Range(0.05f, 0.20f)] public float shelfHeight = 0.10f;

    [Header("Row Layout")]
    [Tooltip("Number of pews per side of the aisle.")]
    [Range(1, 20)] public int rowsPerSide = 8;

    [Tooltip("Clear space between the back of one pew and the front of the next.")]
    [Range(0.70f, 1.80f)] public float rowSpacing = 0.95f;

    [Tooltip("Width of the center aisle.")]
    [Range(0.60f, 3.00f)] public float aisleWidth = 1.20f;

    [Tooltip("Also mirror the layout to the right of the aisle.")]
    public bool buildRightSide = true;

    [Tooltip("Rows step down/up toward the altar. 0 = flat floor.")]
    [Range(-0.05f, 0.05f)] public float rowSlope = 0.0f;

    [Header("Materials")]
    public Material woodMaterial;
    public Material accentMaterial;

    [Header("Persistence")]
    [Tooltip("Auto-save materials to Assets/Generated/Materials on first build.")]
    public bool saveMaterials = true;

    [Header("Output")]
    [Tooltip("Parent for generated pews. Created if left empty.")]
    public Transform generatedRoot;

    [Header("Actions")]
    [Tooltip("Tick to rebuild in the editor.")]
    public bool rebuildNow = false;

    private const string RootName = "Generated_Pews";
    private const string MatFolder = "Assets/Generated/Materials";

    // ---------------------------------------------------------------
    // Editor / runtime hooks
    // ---------------------------------------------------------------
    private void Update()
    {
        if (rebuildNow)
        {
            rebuildNow = false;
            BuildPews();
        }
    }

    #if UNITY_EDITOR
    [ContextMenu("Build Pews")]
    private void BuildPewsMenu() => BuildPews();

    [ContextMenu("Clear Pews")]
    private void ClearPewsMenu() => ClearPews();
    #endif

    // ---------------------------------------------------------------
    // Layout
    // ---------------------------------------------------------------
    public void BuildPews()
    {
        ClearPews();

        EnsureMaterials();

        // Persist materials if requested and we're in editor
        #if UNITY_EDITOR
        if (saveMaterials)
        {
            SaveMaterialIfNew(woodMaterial, $"{MatFolder}/Pew_Wood.mat");
            SaveMaterialIfNew(accentMaterial, $"{MatFolder}/Pew_Accent.mat");
        }
        #endif

        GameObject rootGO = new GameObject(RootName);
        rootGO.transform.SetParent(transform, false);
        rootGO.transform.localPosition = Vector3.zero;
        rootGO.transform.localRotation = Quaternion.identity;
        generatedRoot = rootGO.transform;

        // Left block sits to the left of the aisle; right block mirrors it.
        float halfAisle = aisleWidth * 0.5f;

        for (int i = 0; i < rowsPerSide; i++)
        {
            float z = i * rowSpacing;
            float y = i * rowSlope;

            // LEFT SIDE ------------------------------------------------
            Vector3 leftPos = new Vector3(-halfAisle, y, z);
            CreatePew(leftPos, Quaternion.identity, $"Pew_L_{i:00}");

            // RIGHT SIDE -----------------------------------------------
            if (buildRightSide)
            {
                Vector3 rightPos = new Vector3(halfAisle, y, z);
                CreatePew(rightPos, Quaternion.Euler(0f, 180f, 0f), $"Pew_R_{i:00}");
            }
        }

        Debug.Log($"[PewBuilder] Built {rowsPerSide * (buildRightSide ? 2 : 1)} pews under '{RootName}'.");
    }

    public void ClearPews()
    {
        // Destroy the tracked root if we have it.
        if (generatedRoot != null)
        {
            SafeDestroy(generatedRoot.gameObject);
            generatedRoot = null;
        }

        // Fallback: sweep for strays named like ours.
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name == RootName || child.name.StartsWith("Pew_"))
                SafeDestroy(child.gameObject);
        }
    }

    // ---------------------------------------------------------------
    // Single pew construction
    // ---------------------------------------------------------------
    /// <summary>
    /// Builds one pew. Local origin is at the floor, centered on the pew,
    /// with the seat front edge at local Z = 0 and the backrest at +Z.
    /// The pew faces -Z (toward the altar).
    /// </summary>
    private void CreatePew(Vector3 worldPos, Quaternion rot, string pewName)
    {
        GameObject pew = new GameObject(pewName);
        pew.transform.SetParent(generatedRoot, false);
        pew.transform.position = worldPos;
        pew.transform.rotation = rot;

        float halfLen = pewLength * 0.5f;
        float t = boardThickness;

        // --- END PANELS ------------------------------------------------
        // Solid side boards, taller than the backrest for the classic silhouette.
        float endHeight = seatHeight + backHeight + endCapRise;
        float endCenterY = endHeight * 0.5f;
        float endCenterZ = seatDepth * 0.5f; // roughly centered on the seat footprint

        for (int s = -1; s <= 1; s += 2)
        {
            GameObject end = MakeBox(
                pew.transform,
                $"End_{(s < 0 ? "L" : "R")}",
                                     new Vector3(s * (halfLen - endPanelWidth * 0.5f), endCenterY, endCenterZ),
                                     new Vector3(endPanelWidth, endHeight, seatDepth + t * 2f),
                                     woodMaterial);
            AddCollider(end);
        }

        // --- SEAT ------------------------------------------------------
        GameObject seat = MakeBox(
            pew.transform,
            "Seat",
            new Vector3(0f, seatHeight, seatDepth * 0.5f),
                                  new Vector3(pewLength - endPanelWidth * 2f, t, seatDepth),
                                  woodMaterial);
        AddCollider(seat);

        // Front lip trim on the seat edge
        GameObject lip = MakeBox(
            pew.transform,
            "SeatLip",
            new Vector3(0f, seatHeight - t * 0.5f, -t * 0.5f),
                                 new Vector3(pewLength - endPanelWidth * 2f, t * 1.6f, t * 1.2f),
                                 accentMaterial);
        AddCollider(lip);

        // --- BACKREST ---------------------------------------------------
        float backTop = seatHeight + backHeight;
        GameObject back = MakeBox(
            pew.transform,
            "Backrest",
            new Vector3(0f, seatHeight + backHeight * 0.5f, seatDepth - t * 0.5f),
                                  new Vector3(pewLength - endPanelWidth * 2f, backHeight, t),
                                  woodMaterial);
        AddCollider(back);

        // Top cap rail on the backrest
        GameObject cap = MakeBox(
            pew.transform,
            "BackCap",
            new Vector3(0f, backTop + t * 0.5f, seatDepth - t * 0.5f),
                                 new Vector3(pewLength - endPanelWidth * 2f, t * 1.4f, t * 2.2f),
                                 accentMaterial);
        AddCollider(cap);

        // --- BOOK SHELF (under the seat, behind the kneeler) ------------
        if (addBookShelf)
        {
            GameObject shelf = MakeBox(
                pew.transform,
                "BookShelf",
                new Vector3(0f, shelfHeight, seatDepth * 0.72f),
                                       new Vector3(pewLength - endPanelWidth * 2f, t, seatDepth * 0.42f),
                                       woodMaterial);
            AddCollider(shelf);

            // Small retaining lip so books don't slide out
            GameObject retainer = MakeBox(
                pew.transform,
                "ShelfLip",
                new Vector3(0f, shelfHeight + t, seatDepth * 0.52f),
                                          new Vector3(pewLength - endPanelWidth * 2f, t * 1.2f, t),
                                          accentMaterial);
            AddCollider(retainer);
        }

        // --- KNEELER ----------------------------------------------------
        if (addKneeler)
        {
            GameObject kneeler = MakeBox(
                pew.transform,
                "Kneeler",
                new Vector3(0f, kneelerHeight, -kneelerDepth * 0.5f - t),
                                         new Vector3(pewLength - endPanelWidth * 2f, t * 1.3f, kneelerDepth),
                                         woodMaterial);
            AddCollider(kneeler);

            // Kneeler support brackets at both ends
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject bracket = MakeBox(
                    pew.transform,
                    $"KneelerBracket_{(s < 0 ? "L" : "R")}",
                                             new Vector3(s * (halfLen - endPanelWidth * 1.5f), kneelerHeight * 0.5f, -kneelerDepth * 0.5f - t),
                                             new Vector3(t, kneelerHeight, kneelerDepth * 0.5f),
                                             accentMaterial);
                AddCollider(bracket);
            }
        }

        // --- FLOOR RAILS (so the pew reads as a solid object) -----------
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject rail = MakeBox(
                pew.transform,
                $"Rail_{(s < 0 ? "L" : "R")}",
                                      new Vector3(s * (halfLen - endPanelWidth * 0.5f), t * 0.5f, seatDepth * 0.5f),
                                      new Vector3(endPanelWidth, t, seatDepth),
                                      accentMaterial);
            AddCollider(rail);
        }
    }

    // ---------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------
    private GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;

        // Strip the default collider; we add box colliders selectively.
        var existing = go.GetComponent<Collider>();
        if (existing != null) SafeDestroy(existing);

        var rend = go.GetComponent<MeshRenderer>();
        if (rend != null && mat != null)
        {
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        return go;
    }

    private void AddCollider(GameObject go)
    {
        if (go.GetComponent<Collider>() == null)
            go.AddComponent<BoxCollider>();
    }

    private void EnsureMaterials()
    {
        Shader shader = FindBestShader();

        if (woodMaterial == null || !IsShaderValid(woodMaterial))
        {
            woodMaterial = new Material(shader);
            woodMaterial.name = "Pew_Wood";
            woodMaterial.color = new Color(0.36f, 0.22f, 0.13f); // warm oak
            SetSmoothness(woodMaterial, 0.28f);
        }

        if (accentMaterial == null || !IsShaderValid(accentMaterial))
        {
            accentMaterial = new Material(shader);
            accentMaterial.name = "Pew_Accent";
            accentMaterial.color = new Color(0.27f, 0.16f, 0.09f); // darker trim
            SetSmoothness(accentMaterial, 0.34f);
        }
    }

    /// <summary>Picks the correct lit shader for the active render pipeline.</summary>
    private static Shader FindBestShader()
    {
        // URP?
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null && urpLit != null)
            return urpLit;

        // HDRP?
        Shader hdrpLit = Shader.Find("HDRP/Lit");
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null && hdrpLit != null)
            return hdrpLit;

        // Built-in fallback
        return Shader.Find("Standard") ?? Shader.Find("Legacy Shaders/Diffuse");
    }

    /// <summary>A material whose shader didn't survive a pipeline change renders magenta.</summary>
    private static bool IsShaderValid(Material mat)
    {
        return mat != null && mat.shader != null &&
        !mat.shader.name.Equals("Hidden/InternalErrorShader") &&
        !mat.shader.name.StartsWith("Hidden/");
    }

    /// <summary>Sets smoothness for whichever lit shader we ended up with.</summary>
    private static void SetSmoothness(Material mat, float smoothness)
    {
        if (mat.HasProperty("_Smoothness"))          mat.SetFloat("_Smoothness", smoothness);      // URP/HDRP
        else if (mat.HasProperty("_Glossiness"))     mat.SetFloat("_Glossiness", smoothness);      // Built-in Standard
        else if (mat.HasProperty("_Metallic"))       mat.SetFloat("_Metallic", 0f);
    }

    #if UNITY_EDITOR
    /// <summary>Saves a material as an asset only if it doesn't already exist.</summary>
    private static void SaveMaterialIfNew(Material mat, string path)
    {
        if (string.IsNullOrEmpty(path)) return;

        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));

        // If asset already exists with the same shader, skip
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null && existing.shader == mat.shader)
            return;

        // Delete stale asset (wrong shader) so we recreate fresh
        if (existing != null)
            AssetDatabase.DeleteAsset(path);

        AssetDatabase.CreateAsset(new Material(mat), path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }
    #endif

    private void SafeDestroy(Object obj)
    {
        if (obj == null) return;
        #if UNITY_EDITOR
        if (!Application.isPlaying)
            DestroyImmediate(obj);
        else
            Destroy(obj);
        #else
        Destroy(obj);
        #endif
    }
}
