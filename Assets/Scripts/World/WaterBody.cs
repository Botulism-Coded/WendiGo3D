using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Interactive water — stamp on an empty GameObject, tune sliders, done.
///
/// SHAPES: Rectangle or Circle (shape field). In Circle mode the radius is
/// derived from the smaller of sizeX/sizeZ (radius = min/2), so the water
/// always fits the footprint you've already laid out.
///
/// PREFAB-SAFE:
///   • Edit Mode preserves existing children — never DestroyImmediate on
///     prefab contents; children are only (re)built when missing.
///   • At runtime, generated children are owned by the script and cleaned
///     up safely, keeping prefab instances intact across Play Mode.
///   • All material assignment goes through sharedMaterial (never .material)
///     so nothing is silently instantiated/leaked in Edit Mode.
///
/// Generates (context menu "Rebuild Water Surface"):
///   W_Surface   — subdivided mesh (grid or polar disc), CPU wave animation
///   W_Trigger   — BoxCollider (rect) or convex MeshCollider cylinder (circle),
///                 isTrigger, on the Water layer
///   W_Splash    — ParticleSystem that bursts spray on entries
///
/// PLAYER SWIM DETECTION: PlayerSwimming finds water by itself — it
/// sphere-checks against its `waterLayers` mask every frame. Make sure the
/// Water layer is checked in PlayerSwimming's waterLayers mask.
///
/// RUNTIME FEATURES:
///   • Waves: sine swell computed from WORLD position, so tiled WaterBodies
///     match seamlessly. CPU-side mesh animation — keep gridResolution ≤ ~36.
///   • Buoyancy: Rigidbodies in the trigger float, bobbing in sync with the
///     visible wave height, with damping so they settle.
///   • Splash: particle burst + SoundManager SFX on anything entering.
///
/// NOTE: waves are VISUAL + buoyancy-sample only — keep the GameObject's
/// rotation at zero (waves and colliders use world axes).
/// </summary>
[ExecuteAlways]
public class WaterBody : MonoBehaviour
{
    public enum WaterShape { Rectangle, Circle }

    [Header("Shape")]
    public WaterShape shape = WaterShape.Rectangle;

    [Header("Size")]
    [Range(2f, 100f)] public float sizeX = 20f;
    [Range(2f, 100f)] public float sizeZ = 20f;
    [Tooltip("How far below the surface the trigger volume extends")]
    [Range(1f, 15f)] public float depth = 4f;

    [Header("Mesh Resolution (lower = faster)")]
    [Range(4, 48)] public int gridResolution = 24;
    [Tooltip("Circle mode: segments around the rim (multiples of 4 look best)")]
    [Range(8, 96)] public int circleSegments = 32;

    [Header("Waves")]
    [Range(0f, 1f)]   public float waveHeight = 0.25f;
    [Range(0f, 4f)]   public float waveSpeed = 1.0f;
    [Range(1f, 25f)]  public float waveLength = 6f;
    [Tooltip("Animate waves in the editor too (constant repaints — keep off normally)")]
    public bool animateInEditor = false;

    [Header("Look")]
    public Color waterColor = new Color(0.15f, 0.45f, 0.75f, 0.6f);
    [Tooltip("Assign your own material to override the generated one")]
    public Material waterMaterial;

    [Header("Water Detection")]
    [Tooltip("Layer for W_Trigger — PlayerSwimming's waterLayers mask must include it. 4 = Unity's built-in Water layer.")]
    public int triggerLayer = 4;

    [Header("Buoyancy")]
    [Range(0f, 40f)]  public float buoyancyStrength = 14f;
    [Range(0f, 6f)]   public float waterDrag = 1.5f;
    [Range(0f, 2f)]   public float angularDrag = 0.8f;

    [Header("Splash")]
    public bool enableSplash = true;
    [Range(10, 80)] public int splashParticleCount = 30;
    public AudioClip splashSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    // ---------------- runtime ----------------
    private Mesh mesh;
    private Mesh triggerMesh;                       // cylinder collider mesh (circle mode)
    private Vector3[] baseVerts;
    private Transform surface;
    private ParticleSystem splashPS;
    private readonly HashSet<Rigidbody> floating = new();
    private readonly HashSet<Rigidbody> wetThisFrame = new();

    private const float TWO_PI = Mathf.PI * 2f;

    // Persistent auto-material paths. History: generated materials used
    // HideAndDontSave (never saved), so EXITING PLAY MODE destroyed the
    // material the edit-mode renderer was holding → pink after play,
    // fine during play. Saved-asset materials survive everything.
    const string AutoWaterMatPath  = "Assets/Materials/WaterBody_Auto.mat";
    const string AutoSplashMatPath = "Assets/Materials/WaterBody_Splash_Auto.mat";

    // Track if we've already built children this session (prefab-safe)
    private bool childrenBuiltThisSession = false;

    /// <summary>Effective radius in Circle mode; 0 in Rectangle mode.</summary>
    public float CircleRadius => shape == WaterShape.Circle ? Mathf.Min(sizeX, sizeZ) * 0.5f : 0f;

    // ======================================================================
    //  GENERATION
    // ======================================================================

    [ContextMenu("Rebuild Water Surface")]
    void Rebuild()
    {
        bool isRuntime = Application.isPlaying;

        // ---------- Clear only runtime-generated children ----------
        // In Edit Mode, DON'T destroy children — preserve prefab structure
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name.StartsWith("W_"))
            {
                if (isRuntime && childrenBuiltThisSession)
                    Destroy(child.gameObject);
            }
        }

        EnsureSurfaceChild(isRuntime);
        EnsureTriggerChild(isRuntime);

        if (enableSplash)
            EnsureSplashChild(isRuntime);

        // Initial mesh setup
        if (surface != null)
        {
            var mf = surface.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null)
            {
                mesh = new Mesh { name = "WaterMesh" };
                mf.sharedMesh = mesh;
            }
            BuildMesh();
            Animate(0f);
        }

        if (isRuntime)
            childrenBuiltThisSession = true;
    }

    void EnsureSurfaceChild(bool isRuntime)
    {
        surface = transform.Find("W_Surface");

        if (surface == null)
        {
            var surfGO = new GameObject("W_Surface");
            surfGO.transform.SetParent(transform, false);
            surface = surfGO.transform;

            surfGO.AddComponent<MeshFilter>();
            surfGO.AddComponent<MeshRenderer>();
        }

        // Material setup — persistent saved asset (NOT HideAndDontSave:
        // those die on exiting Play Mode and leave the edit-mode renderer
        // pink). sharedMaterial ONLY, so prefab instances stay linked.
        var mr = surface.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (waterMaterial == null)
                waterMaterial = LoadOrCreateSavedMaterial(AutoWaterMatPath, "WaterBody_Auto");

            waterMaterial.color = waterColor;
            mr.sharedMaterial = waterMaterial;
        }
    }

    void EnsureTriggerChild(bool isRuntime)
    {
        var trigGO = transform.Find("W_Trigger")?.gameObject;

        if (trigGO == null)
        {
            trigGO = new GameObject("W_Trigger");
            trigGO.transform.SetParent(transform, false);
        }

        trigGO.layer = triggerLayer;

        if (shape == WaterShape.Rectangle)
        {
            // Box collider — remove any leftover mesh collider from circle mode
            var oldMC = trigGO.GetComponent<MeshCollider>();
            if (oldMC != null) DestroyOrImmediate(oldMC, isRuntime);

            var box = trigGO.GetComponent<BoxCollider>();
            if (box == null) box = trigGO.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, -depth * 0.5f, 0f);
            box.size = new Vector3(sizeX, depth, sizeZ);
        }
        else
        {
            // Cylinder collider — remove any leftover box from rect mode
            var oldBox = trigGO.GetComponent<BoxCollider>();
            if (oldBox != null) DestroyOrImmediate(oldBox, isRuntime);

            var mc = trigGO.GetComponent<MeshCollider>();
            if (mc == null) mc = trigGO.AddComponent<MeshCollider>();

            // ORDER MATTERS: a MeshCollider must be convex BEFORE it can be
            // a trigger — setting isTrigger on a non-convex mesh collider
            // throws "Triggers on concave MeshColliders are not supported".
            mc.convex = true;
            mc.isTrigger = true;

            // Recreate the collider mesh only if size actually changed
            if (triggerMesh == null || TriggerMeshDirty())
            {
                if (triggerMesh != null)
                {
                    if (isRuntime) Destroy(triggerMesh);
                    else DestroyImmediate(triggerMesh);
                }
                triggerMesh = BuildCylinderTriggerMesh();
            }
            mc.sharedMesh = triggerMesh;
        }
    }

    bool TriggerMeshDirty()
    {
        // Cheap check: compare current params against the mesh's bounds
        float radius = CircleRadius;
        var b = triggerMesh.bounds;
        return !Mathf.Approximately(b.size.x, radius * 2f) ||
        !Mathf.Approximately(b.size.y, depth);
    }

    void EnsureSplashChild(bool isRuntime)
    {
        var psGO = transform.Find("W_Splash")?.gameObject;

        if (psGO == null)
        {
            psGO = new GameObject("W_Splash");
            psGO.transform.SetParent(transform, false);
            splashPS = psGO.AddComponent<ParticleSystem>();

            var main = splashPS.main;
            main.startLifetime = 0.7f;
            main.startSpeed = 3f;
            main.startSize = 0.15f;
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var emission = splashPS.emission;
            emission.rateOverTime = 0f;   // burst-only

            var shapePs = splashPS.shape;
            shapePs.enabled = true;
            shapePs.shapeType = ParticleSystemShapeType.Circle;
            shapePs.radius = 0.4f;

            var psr = psGO.GetComponent<ParticleSystemRenderer>();
            // sharedMaterial ONLY — assigning .material instantiates a copy
            // every call in Edit Mode (the "leaking materials" console error)
            psr.sharedMaterial = LoadOrCreateSavedMaterial(AutoSplashMatPath, "WaterBody_Splash_Auto");
        }
        else
        {
            splashPS = psGO.GetComponent<ParticleSystem>();
        }
    }

    void DestroyOrImmediate(Object obj, bool isRuntime)
    {
        if (obj == null) return;
        if (isRuntime) Destroy(obj);
        else DestroyImmediate(obj);
        // Safe here: we're only removing COMPONENTS on generated trigger
        // children (never prefab asset contents), and only when the shape
        // mode changed.
    }

#if UNITY_EDITOR
    /// <summary>Loads a persistent material from disk, creating + saving it on
    /// first use. Saved assets survive Play Mode round-trips — HideAndDontSave
    /// materials died on exiting Play and left the edit-mode renderer pink.</summary>
    Material LoadOrCreateSavedMaterial(string path, string name)
    {
        var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        var dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
            System.IO.Directory.CreateDirectory(dir);

        m = new Material(Shader.Find("Sprites/Default")) { name = name };
        UnityEditor.AssetDatabase.CreateAsset(m, path);
        return m;
    }
#else
    // Runtime builds have no AssetDatabase — a plain in-memory material is
    // correct here: renderer and material live and die with the same scene.
    Material LoadOrCreateSavedMaterial(string path, string name)
        => new Material(Shader.Find("Sprites/Default")) { name = name + " (runtime)" };
#endif

    // ======================================================================
    //  MESH BUILDING — rectangle grid or polar disc
    // ======================================================================

    void BuildMesh()
    {
        if (mesh == null) return;

        if (shape == WaterShape.Rectangle) BuildGridMesh();
        else BuildDiscMesh();
    }

    void BuildGridMesh()
    {
        int res = Mathf.Max(1, gridResolution);
        int side = res + 1;

        baseVerts = new Vector3[side * side];
        var tris = new int[res * res * 6];
        var uvs = new Vector2[side * side];

        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
                baseVerts[i] = new Vector3(
                    -sizeX / 2f + sizeX * x / res,
                    0f,
                    -sizeZ / 2f + sizeZ * z / res);
                uvs[i] = new Vector2(x / (float)res, z / (float)res);
            }
        }

        int t = 0;
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                int i = z * side + x;
                tris[t++] = i;                tris[t++] = i + side;     tris[t++] = i + side + 1;
                tris[t++] = i;                tris[t++] = i + side + 1; tris[t++] = i + 1;
            }
        }

        CommitMesh(baseVerts, uvs, tris);
    }

    void BuildDiscMesh()
    {
        int segs = Mathf.Max(8, circleSegments);
        // Rings of vertices from center (ring 0) to rim (ring `rings`)
        int rings = Mathf.Max(2, gridResolution);
        float radius = CircleRadius;

        // vertex 0 = center; ring r (1..rings), seg s: 1 + (r-1)*segs + s
        int vertCount = 1 + rings * segs;
        baseVerts = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];

        baseVerts[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int r = 1; r <= rings; r++)
        {
            float rr = radius * r / (float)rings;
            for (int s = 0; s < segs; s++)
            {
                float a = TWO_PI * s / segs;
                int i = 1 + (r - 1) * segs + s;
                baseVerts[i] = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                uvs[i] = new Vector2(
                    0.5f + Mathf.Cos(a) * 0.5f * r / rings,
                                     0.5f + Mathf.Sin(a) * 0.5f * r / rings);
            }
        }

        var tris = new int[(rings * segs) * 2 * 3];
        int t = 0;

        for (int s = 0; s < segs; s++)
        {
            int sNext = (s + 1) % segs;

            // center fan: ring 0 → ring 1
            int inner = 0;
            int outer = 1 + s;
            int outerNext = 1 + sNext;
            // same winding pattern as the grid mesh (inner, outer, outerNext)
            tris[t++] = inner; tris[t++] = outer; tris[t++] = outerNext;

            // quads between ring r and r+1 (skip after the outermost ring)
            for (int r = 1; r < rings; r++)
            {
                int a = 1 + (r - 1) * segs + s;        // inner, this seg
                int b = 1 + (r - 1) * segs + sNext;    // inner, next seg
                int c = 1 + r * segs + s;              // outer, this seg
                int d = 1 + r * segs + sNext;          // outer, next seg
                tris[t++] = a; tris[t++] = c; tris[t++] = d;
                tris[t++] = a; tris[t++] = d; tris[t++] = b;
            }
        }

        CommitMesh(baseVerts, uvs, tris);
    }

    void CommitMesh(Vector3[] verts, Vector2[] uvs, int[] tris)
    {
        mesh.Clear();
        mesh.vertices = (Vector3[])verts.Clone();
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    /// <summary>Low-poly closed cylinder used as the circular trigger volume.
    /// Vertical, spanning ±depth/2 around the trigger child (matching the
    /// box collider's center placement).</summary>
    Mesh BuildCylinderTriggerMesh()
    {
        int segs = Mathf.Max(8, circleSegments);
        float radius = CircleRadius;

        var cyl = new Mesh { name = "WaterTriggerCylinder" };

        // side verts: bottom ring then top ring; plus two center caps
        var verts = new Vector3[segs * 2 + 2];
        var tris = new int[segs * 4 * 3]; // side quads + both caps

        for (int s = 0; s < segs; s++)
        {
            float a = TWO_PI * s / segs;
            float x = Mathf.Cos(a) * radius;
            float z = Mathf.Sin(a) * radius;
            verts[s] = new Vector3(x, -depth * 0.5f, z);       // bottom
            verts[segs + s] = new Vector3(x, depth * 0.5f, z); // top
        }
        verts[segs * 2] = new Vector3(0f, -depth * 0.5f, 0f);      // bottom cap center
        verts[segs * 2 + 1] = new Vector3(0f, depth * 0.5f, 0f);   // top cap center

        int t = 0;
        for (int s = 0; s < segs; s++)
        {
            int sNext = (s + 1) % segs;

            // side quads
            int b0 = s, b1 = sNext;
            int tp0 = segs + s, tp1 = segs + sNext;
            tris[t++] = b0; tris[t++] = tp0; tris[t++] = b1;
            tris[t++] = b1; tris[t++] = tp0; tris[t++] = tp1;

            // bottom cap (faces down: reversed winding)
            tris[t++] = segs * 2; tris[t++] = tp1; tris[t++] = tp0;
            // top cap (faces up)
            tris[t++] = segs * 2 + 1; tris[t++] = b0; tris[t++] = b1;
        }

        cyl.vertices = verts;
        cyl.triangles = tris;
        cyl.RecalculateNormals();
        cyl.RecalculateBounds();
        return cyl;
    }

    // ======================================================================
    //  WAVE SAMPLING (shared by visuals AND buoyancy — they always agree)
    // ======================================================================

    /// <summary>Wave height at a WORLD XZ position at time t. World-based so
    /// tiled WaterBodies match seamlessly.</summary>
    public float WaveHeightAt(float worldX, float worldZ, float t)
    {
        if (waveHeight <= 0f) return 0f;

        float wx = Mathf.Sin((worldX / waveLength) * TWO_PI + t * waveSpeed);
        float wz = Mathf.Sin((worldZ / (waveLength * 1.3f)) * TWO_PI + t * waveSpeed * 0.8f);
        return (wx + wz) * 0.5f * waveHeight;
    }

    void Animate(float t)
    {
        if (mesh == null || baseVerts == null || surface == null) return;

        var verts = mesh.vertices;
        Vector3 origin = transform.position;

        for (int i = 0; i < baseVerts.Length; i++)
        {
            float worldX = origin.x + baseVerts[i].x;
            float worldZ = origin.z + baseVerts[i].z;
            verts[i].y = WaveHeightAt(worldX, worldZ, t);
        }

        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    // ======================================================================
    //  LIFECYCLE
    // ======================================================================

    void Awake()
    {
        // Only rebuild at runtime — in Edit Mode, children persist
        if (Application.isPlaying)
        {
            Rebuild();
        }
    }

    #if UNITY_EDITOR
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;

            if (!Application.isPlaying)
            {
                // Build only what's missing (prefab-safe); update when shape changes
                if (transform.Find("W_Surface") == null ||
                    transform.Find("W_Trigger") == null ||
                    TriggerShapeMismatch())
                {
                    Rebuild();
                }
            }
            else if (mesh != null && baseVerts == null)
            {
                Rebuild();
            }
        };
    }

    bool TriggerShapeMismatch()
    {
        var trig = transform.Find("W_Trigger");
        if (trig == null) return true;

        if (shape == WaterShape.Rectangle)
            return trig.GetComponent<BoxCollider>() == null;
        else
            return trig.GetComponent<MeshCollider>() == null;
    }
    #endif

    void Update()
    {
        bool animate = Application.isPlaying || animateInEditor;
        if (!animate || mesh == null || surface == null) return;

        Animate(Time.time);
    }

    void FixedUpdate()
    {
        if (!Application.isPlaying) return;

        wetThisFrame.Clear();

        // ---------- BUOYANCY ----------
        foreach (var rb in floating)
        {
            if (rb == null) continue;
            wetThisFrame.Add(rb);

            Vector3 pos = rb.position;
            float waveY = transform.position.y + WaveHeightAt(pos.x, pos.z, Time.time);

            float submersion = Mathf.Clamp01((waveY - pos.y) / 1.5f);
            if (submersion <= 0f) continue;

            float force = buoyancyStrength * submersion;
            rb.AddForce(Vector3.up * force, ForceMode.Acceleration);

            rb.linearVelocity *= Mathf.Clamp01(1f - waterDrag * submersion * Time.fixedDeltaTime);
            rb.angularVelocity *= Mathf.Clamp01(1f - angularDrag * submersion * Time.fixedDeltaTime);
        }

        floating.RemoveWhere(rb => !wetThisFrame.Contains(rb));
    }

    // ======================================================================
    //  TRIGGER — entries, exits, splashes
    // ======================================================================

    void OnTriggerEnter(Collider other)
    {
        if (!Application.isPlaying) return;

        Vector3 pos = other.bounds.center;
        float waveY = transform.position.y + WaveHeightAt(pos.x, pos.z, Time.time);

        Rigidbody rb = other.attachedRigidbody;
        if (rb != null) floating.Add(rb);

        if (enableSplash && splashPS != null)
        {
            splashPS.transform.position = new Vector3(pos.x, waveY, pos.z);
            splashPS.Emit(splashParticleCount);
        }

        if (enableSplash && splashSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(splashSound, pos, sfxVolume);
    }

    void OnTriggerExit(Collider other)
    {
        if (!Application.isPlaying) return;

        var rb = other.attachedRigidbody;
        if (rb != null) floating.Remove(rb);
    }

    // ======================================================================
    //  GIZMO — footprint + wave cross-section while placing
    // ======================================================================

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.35f);

        Vector3 c = transform.position;

        if (shape == WaterShape.Rectangle)
        {
            Gizmos.DrawWireCube(new Vector3(c.x, c.y - depth / 2f, c.z),
                                new Vector3(sizeX, depth, sizeZ));
        }
        else
        {
            float radius = CircleRadius;
            // vertical extent (cylinder wireframe)
            Vector3 prevTop = Vector3.zero, prevBot = Vector3.zero;
            for (int i = 0; i <= 48; i++)
            {
                float a = TWO_PI * i / 48f;
                float x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
                Vector3 top = new Vector3(c.x + x, c.y, c.z + z);
                Vector3 bot = new Vector3(c.x + x, c.y - depth, c.z + z);
                if (i > 0)
                {
                    Gizmos.DrawLine(prevTop, top);
                    Gizmos.DrawLine(prevBot, bot);
                }
                prevTop = top; prevBot = bot;
            }
        }

        // wave hint — sample the wave function across the widest axis
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.8f);
        Vector3 prev = Vector3.zero;
        float span = shape == WaterShape.Circle ? CircleRadius * 2f : sizeX;
        for (int i = 0; i <= 24; i++)
        {
            float fx = -span / 2f + span * i / 24f;
            float y = WaveHeightAt(c.x + fx, c.z, 0f);
            Vector3 p = new Vector3(c.x + fx, c.y + y, c.z);
            if (i > 0) Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
