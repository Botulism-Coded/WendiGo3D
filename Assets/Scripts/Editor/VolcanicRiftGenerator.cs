#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

/// <summary>
/// VOLCANIC RIFT v1 — Tools > Volcanic Rift.
///
/// WHAT IT BUILDS:
///   • STEEP mountain ring around the whole map (RingFalloff = exponent;
///     2 = old gentle hills, 4+ = cliff walls).
///   • Broken volcano WEST: cone with a crater, plus a notched breach in
///     the rim facing EAST (toward map center).
///   • A lava river carved from the breach, meandering north-east into...
///   • ...a MASSIVE lava lake in a broad caldera bowl (auto-placed lava
///     plane with M_Lava01 + LavaHazard, causeOfDeath "lava").
///   • GIANT alpine lake EAST: huge smooth bowl (auto-placed anchor
///     GameObject at the recommended WaterBody spot).
///   • Flat shelf at origin, world y = shelfHeight (0 = flush with cubes).
///   • One placeholder grass-green TerrainLayer, so the terrain isn't a
///     gray void and the Grass Setup Wizard can run immediately.
///
/// HOW TO USE:
///   Tools > Volcanic Rift > Configure...  → tune sliders → GENERATE.
///   Tools > Volcanic Rift > Generate Now (defaults) → no window, defaults.
///
/// SAFETY CONTRACT (same as the old generator):
///   • Fresh TerrainData asset per run — NEVER overwrites; old assets stay
///     on disk. Roll back = re-assign an old asset in the Inspector.
///   • BOTH Terrain AND TerrainCollider get the new data (no fall-through).
///   • Refuses to guess if the scene has multiple Terrains (names them).
///   • Heights are TRUE METERS (no re-normalized stretching): the computed
///     height IS the world Y; terrain is placed so shelfHeight lands exactly
///     at world y = shelfHeight.
/// </summary>
public class VolcanicRiftGenerator : EditorWindow
{
    // ---------------- MOUNTAINS ----------------
    [Header("Mountains")]
    public int mapSize = 1000;
    [Tooltip("Draft resolution. Snapped to 129/257/513 automatically.")]
    [Range(129, 513)] public int resolution = 257;
    [Tooltip("Mountain ring altitude. The old map used 90.")]
    [Range(40f, 260f)] public float peakHeight = 150f;
    [Tooltip("How far the mountain ring reaches inward from the map edge.")]
    [Range(120f, 480f)] public float ringWidth = 260f;
    [Tooltip("Steepness exponent. 2 = gentle hill, 5 = cliff face.")]
    [Range(1.5f, 6f)] public float ringFalloff = 3.2f;

    // ---------------- VOLCANO ----------------
    [Header("Volcano (West — breach faces East)")]
    [Tooltip("Altitude of the volcano cone top (before the crater dish).")]
    [Range(60f, 260f)] public float volcanoHeight = 140f;
    [Tooltip("Radius of the volcano cone base, centred west at x=-350.")]
    [Range(130f, 400f)] public float volcanoRadius = 200f;
    [Tooltip("Width of the breach notch carved in the east crater rim.")]
    [Range(20f, 120f)] public float breachWidth = 60f;
    [Tooltip("Depth of the breach: how far below the cone top the notch floor sits. Higher = deeper gash.")]
    [Range(0f, 80f)] public float breachDepth = 55f;
    [Tooltip("Crater bowl carved into the volcano top.")]
    [Range(30f, 150f)] public float craterRadius = 70f;
    [Range(5f, 60f)] public float craterDepth = 25f;

    // ---------------- LAVA LAKE (CALDERA) ----------------
    [Header("Lava Lake (caldera north of the volcano)")]
    [Tooltip("Bowl radius of the massive lava lake.")]
    [Range(80f, 320f)] public float calderaRadius = 200f;
    [Tooltip("Bowl depth below the surrounding terrain.")]
    [Range(8f, 80f)] public float calderaDepth = 26f;

    // ---------------- LAVA RIVER ----------------
    [Header("Lava River (breach to lava lake)")]
    [Tooltip("Channel width of the lava river.")]
    [Range(4f, 40f)] public float riverWidth = 18f;
    [Tooltip("How deep the river channel digs below the terrain.")]
    [Range(3f, 30f)] public float riverCarve = 10f;
    [Tooltip("Sine meander strength — how much the river wiggles.")]
    [Range(0.5f, 5f)] public float riverMeander = 2f;

    // ---------------- ALPINE LAKE ----------------
    [Header("Alpine Lake (East — giant)")]
    [Tooltip("Bowl radius of the giant eastern water lake.")]
    [Range(100f, 400f)] public float lakeRadius = 240f;
    [Range(20f, 100f)] public float lakeDepth = 42f;

    // ---------------- SHELF ----------------
    [Header("Shelf (castle grounds at origin)")]
    [Range(30f, 120f)] public float shelfHalf = 55f;
    [Tooltip("World Y of the flat shelf. 0 = flush with the Ground_Grass cubes.")]
    public float shelfHeight = 0f;

    // ---------------- NOISE / SEED ----------------
    [Header("Noise & Seed")]
    [Range(0f, 15f)] public float valleyNoise = 3f;
    [Tooltip("Same seed = same map. Change it for a different noise pattern.")]
    [Range(1, 999)] public int seed = 7;

    // ---------------- POST-GENERATE ----------------
    [Header("Post-Generate")]
    [Tooltip("Auto-place the lava plane (M_Lava01) + LavaHazard trigger in the caldera.")]
    public bool autoLavaLake = true;
    [Tooltip("Auto-place an anchor GameObject at the recommended east-lake WaterBody spot.")]
    public bool autoWaterAnchor = true;
    [Tooltip("Auto-create a grass-green placeholder TerrainLayer (fixes gray terrain + lets the Grass Wizard run).")]
    public bool autoBaseLayer = true;

    // ---------------- INTERNALS ----------------
    float _minH, _maxH;

    // Layout positions (centre spots on the XZ plane, metres)
    Vector2 VolcanoPos => new Vector2(-350f, 0f);
    Vector2 CalderaPos => new Vector2(-170f, 120f);
    Vector2 LakePos    => new Vector2(330f, 0f);

    // =====================================================================
    //  MENUS
    // =====================================================================

    [MenuItem("Tools/Volcanic Rift/Configure...", false, 20)]
    public static void ShowWindow() => GetWindow<VolcanicRiftGenerator>("Volcanic Rift");

    [MenuItem("Tools/Volcanic Rift/Generate Now (defaults)", false, 21)]
    static void GenerateDefaults()
    {
        var w = CreateInstance<VolcanicRiftGenerator>();
        w.Generate();
    }

    // =====================================================================
    //  WINDOW UI — draws every public field with its Header/Range/Tooltip
    // =====================================================================

    void OnGUI()
    {
        EditorGUILayout.LabelField("Volcanic Rift — sliders, then bake", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        var so = new SerializedObject(this);
        var it = so.GetIterator();
        bool first = true;
        while (it.NextVisible(first))
        {
            EditorGUILayout.PropertyField(it, true);
            first = false;
        }
        so.ApplyModifiedProperties();

        EditorGUILayout.Space(12);
        EditorGUILayout.HelpBox(
            "Generate writes a FRESH TerrainData asset and swaps it onto the " +
            "scene's Terrain (Terrain + TerrainCollider, always both). Previous " +
            "assets stay on disk — rollback = re-assign an old one in the Inspector.",
            MessageType.Info);

        GUI.enabled = !EditorApplication.isCompiling;
        if (GUILayout.Button("GENERATE TERRAIN", GUILayout.Height(40)))
            Generate();
        GUI.enabled = true;
    }

    // =====================================================================
    //  NOISE — small, seeded, deterministic
    // =====================================================================

    float Noise(float x, float z, float freq, int octaves)
    {
        float sum = 0f, amp = 1f, f = freq;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * (Mathf.PerlinNoise(seed * 13.37f + x * f,
                                             seed * 7.77f + z * f) * 2f - 1f);
            amp *= 0.5f;
            f *= 2f;
        }
        return sum;
    }

    // =====================================================================
    //  HEIGHTFIELD — all values are TRUE METRES (world Y)
    // =====================================================================

    float[,] ComputeHeights(int res, float worldSize)
    {
        var hm = new float[res, res];
        float cell = worldSize / (res - 1);
        float half = worldSize * 0.5f;

        Vector2 volc = VolcanoPos, caldera = CalderaPos, lake = LakePos;

        _minH = float.MaxValue; _maxH = float.MinValue;

        // river geometry (mouth = where the breach exits the cone)
        Vector2 mouth = volc + new Vector2(volcanoRadius * 0.85f, 0f);
        Vector2 rDir = (caldera - mouth).normalized;
        float rLen = Vector2.Distance(mouth, caldera);

        for (int z = 0; z < res; z++)
        {
            float wz = -half + z * cell;
            for (int x = 0; x < res; x++)
            {
                float wx = -half + x * cell;
                var p = new Vector2(wx, wz);

                // ---------- BASE VALLEY ----------
                float height = shelfHeight + valleyNoise * Noise(wx, wz, 0.004f, 3);

                // ---------- MOUNTAIN RING (steep) ----------
                float edge = Mathf.Min(Mathf.Min(wx + half, half - wx),
                                       Mathf.Min(wz + half, half - wz));
                if (edge < ringWidth)
                {
                    float t = 1f - edge / ringWidth;               // 1 at the map border
                    height += peakHeight * Mathf.Pow(t, ringFalloff);
                    // craggy ridge noise, strongest near the border
                    height += Mathf.Pow(t, ringFalloff * 0.5f) *
                              (valleyNoise * 2f) * Noise(wx, wz, 0.02f, 2);
                }

                // ---------- VOLCANO CONE ----------
                float dV = Vector2.Distance(p, volc);
                if (dV < volcanoRadius)
                {
                    float t = 1f - dV / volcanoRadius;
                    float cone = volcanoHeight * Mathf.SmoothStep(0f, 1f, t);
                    cone *= 1f + 0.12f * Noise(wx, wz, 0.03f, 2); // jagged flanks
                    height = Mathf.Max(height, cone);

                    // ---------- CRATER (dish in the top) ----------
                    if (dV < craterRadius)
                    {
                        float ct = 1f - dV / craterRadius;
                        height -= craterDepth * Mathf.SmoothStep(0f, 1f, ct);
                    }
                }

                // ---------- BREACH (notch in the EAST crater rim) ----------
                {
                    float alongX = wx - volc.x;                    // + = east of centre
                    // wedge widens a little as it moves away from the cone centre
                    float halfW = breachWidth * 0.5f * (1f + 0.4f * Mathf.Clamp01(alongX / volcanoRadius));
                    // start just outside the crater floor so the dish survives
                    if (alongX > craterRadius * 0.5f && alongX < volcanoRadius * 1.05f &&
                        Mathf.Abs(wz - volc.y) < halfW)
                    {
                        float lateral = 1f - Mathf.Abs(wz - volc.y) / halfW; // 1 at centreline
                        float blend = Mathf.SmoothStep(0f, 1f, lateral);
                        float notchFloor = volcanoHeight - breachDepth;
                        // carve: pull terrain down toward the notch floor (never raise)
                        height = Mathf.Lerp(height, Mathf.Min(height, notchFloor), blend);
                    }
                }

                // ---------- LAVA RIVER (mouth to caldera) ----------
                {
                    float along = Vector2.Dot(p - mouth, rDir);
                    if (along > 0f && along < rLen)
                    {
                        float meander = Mathf.Sin(along * 0.02f * riverMeander) * riverMeander * 8f;
                        float lat = ((wx - mouth.x) * rDir.y - (wz - mouth.y) * rDir.x) - meander;
                        float wid = riverWidth * Mathf.Lerp(0.6f, 1.4f, along / rLen);
                        float dist = Mathf.Abs(lat);
                        if (dist < wid)
                        {
                            float t = 1f - dist / wid;
                            float floorAt = Mathf.Lerp(shelfHeight - riverCarve,
                                                       shelfHeight - calderaDepth * 0.55f,
                                                       along / rLen);
                            height = Mathf.Lerp(height, Mathf.Min(height, floorAt),
                                                Mathf.SmoothStep(0f, 1f, t));
                        }
                    }
                }

                // ---------- CALDERA (massive lava lake bowl) ----------
                {
                    float dC = Vector2.Distance(p, caldera);
                    if (dC < calderaRadius)
                    {
                        float t = 1f - dC / calderaRadius;
                        float bowl = Mathf.SmoothStep(0f, 1f, t);
                        float target = shelfHeight - calderaDepth * bowl;
                        height = Mathf.Lerp(height, target, bowl);
                        // raised rim ring
                        float rimT = Mathf.InverseLerp(calderaRadius * 0.85f, calderaRadius, dC);
                        height += calderaDepth * 0.20f * Mathf.Sin(rimT * Mathf.PI);
                    }
                }

                // ---------- ALPINE LAKE (giant smooth bowl east) ----------
                {
                    float dL = Vector2.Distance(p, lake);
                    if (dL < lakeRadius)
                    {
                        float t = 1f - dL / lakeRadius;
                        float bowl = Mathf.SmoothStep(0f, 1f, t);
                        float target = shelfHeight - lakeDepth * bowl;
                        height = Mathf.Lerp(height, target, bowl);
                    }
                }

                // ---------- FLAT SHELF AT ORIGIN (authoritative — last) ----------
                {
                    float dS = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                    if (dS < shelfHalf)
                        height = Mathf.Lerp(shelfHeight, height,
                                            Mathf.SmoothStep(0f, 1f, dS / shelfHalf));
                }

                hm[z, x] = height;
                if (height < _minH) _minH = height;
                if (height > _maxH) _maxH = height;
            }
        }

        // convert to Unity's 0..1 (kept exact: range = data.size.y, placed at _minH)
        float range = Mathf.Max(1f, _maxH - _minH);
        for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                hm[z, x] = (hm[z, x] - _minH) / range;

        return hm;
    }

    // =====================================================================
    //  GENERATE
    // =====================================================================

    void Generate()
    {
        Debug.Log("<< VOLCANIC RIFT GENERATOR >>");

        // ---------- 1. Terrain: exactly one, or name them and stop ----------
        var terrains = Object.FindObjectsByType<Terrain>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Terrain terrain;
        if (terrains.Length == 0)
        {
            var go = new GameObject("Terrain");
            terrain = go.AddComponent<Terrain>();
            go.AddComponent<TerrainCollider>();
        }
        else if (terrains.Length == 1)
        {
            terrain = terrains[0];
        }
        else
        {
            var names = new string[terrains.Length];
            for (int i = 0; i < terrains.Length; i++) names[i] = terrains[i].name;
            Debug.LogError("RIFT: MULTIPLE Terrains in scene [" + string.Join(", ", names) +
                           "]. Delete the extra ones (keep one), then re-run. Refusing to guess.");
            return;
        }

        // ---------- 2. Snap resolution to a valid heightmap size ----------
        int res = resolution < 200 ? 129 : resolution < 400 ? 257 : 513;
        if (res != resolution)
            Debug.Log($"RIFT: resolution {resolution} snapped to {res} (valid sizes: 129/257/513).");

        // ---------- 3. Fresh TerrainData asset (never overwrite) ----------
        int n = 1;
        while (File.Exists($"Assets/Terrain_VolcanicRift{n}.asset")) n++;
        string assetPath = $"Assets/Terrain_VolcanicRift{n}.asset";

        var data = new TerrainData();   // NOT ScriptableObject.CreateInstance —
                                        // TerrainData derives from Object, not ScriptableObject
        data.heightmapResolution = res;
        data.size = new Vector3(mapSize, 600f, mapSize);   // Y range placeholder (fixed below)

        // ---------- 4. Shape it ----------
        var hm = ComputeHeights(res, mapSize);
        float range = Mathf.Max(1f, _maxH - _minH);
        data.size = new Vector3(mapSize, range, mapSize);  // true metres
        data.SetHeights(0, 0, hm);
        Debug.Log($"RIFT: heightmap {res}x{res} baked. World heights {_minH:F1}m to {_maxH:F1}m.");

        AssetDatabase.CreateAsset(data, assetPath);
        data = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);

        // ---------- 5. Base terrain layer (grass green, real PNG on disk) ----------
        if (autoBaseLayer)
            data.terrainLayers = new[] { CreateGrassLayer() };

        // ---------- 6. Swap onto Terrain + Collider (ALWAYS both) ----------
        terrain.terrainData = data;
        var col = terrain.GetComponent<TerrainCollider>();
        if (col != null) col.terrainData = data;
        else terrain.gameObject.AddComponent<TerrainCollider>().terrainData = data;

        // URP terrain material — Unity's built-in "Default-Terrain-Standard"
        // renders MAGENTA under URP. The URP package ships its own terrain
        // material; assign it so the terrain shades correctly.
        var terrainMat = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/TerrainLit.mat");
        if (terrainMat != null)
        {
            terrain.materialTemplate = terrainMat;   // NOT .material — Terrain
                                                      // exposes its material
                                                      // as materialTemplate
            Debug.Log("RIFT: assigned URP TerrainLit material (built-in terrain material would be pink).");
        }
        else
        {
            Debug.LogWarning("RIFT: URP TerrainLit.mat not found in the URP package. " +
                             "Create a material with shader 'Universal Render Pipeline/Terrain/Lit' " +
                             "and assign it to the Terrain component's Material slot.");
        }

        // heightmap 0 = world _minH, so shelfHeight (baked in the field data)
        // lands exactly at world y = shelfHeight.
        terrain.transform.position = new Vector3(-mapSize / 2f, _minH, -mapSize / 2f);
        Debug.Log($"RIFT: terrain positioned at {terrain.transform.position} (shelf at world y={shelfHeight}).");

        // ---------- 7. Lava plane + LavaHazard in the caldera ----------
        float lavaTopY = shelfHeight - calderaDepth * 0.55f;
        if (autoLavaLake)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Stylized Lava Materials/Lava01/M_Lava01.mat");
            if (mat == null)
                Debug.LogWarning("RIFT: M_Lava01.mat not found — the lava plane will be gray. Assign a lava material manually.");

            float diameter = calderaRadius * 1.7f;

            // Visual: a thin flattened cube (no rotation math, no mesh-collider trigger exception).
            var lavaVis = GameObject.Find("LavaLake_Auto");
            bool visExisted = lavaVis != null;
            if (lavaVis == null)
            {
                lavaVis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lavaVis.name = "LavaLake_Auto";
                var vc = lavaVis.GetComponent<Collider>();
                if (vc != null) DestroyImmediate(vc);       // kill trigger is a separate box below
            }
            lavaVis.GetComponent<Renderer>().sharedMaterial = mat;
            lavaVis.transform.position = new Vector3(CalderaPos.x, lavaTopY - 0.1f, CalderaPos.y);
            lavaVis.transform.localScale = new Vector3(diameter, 0.2f, diameter);
            if (!visExisted) Undo.RegisterCreatedObjectUndo(lavaVis, "RIFT: lava visual");

            // Kill zone: dedicated trigger box hanging below the surface.
            // LavaHazard lives here (tag check + PlayerStats.Instance.Die path).
            var trig = GameObject.Find("LavaLake_Trig");
            bool trigExisted = trig != null;
            if (trig == null)
            {
                trig = new GameObject("LavaLake_Trig");
                var bc = trig.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.center = new Vector3(0f, -6f, 0f);
                bc.size = new Vector3(diameter, 12f, diameter);
                trig.AddComponent<LavaHazard>().causeOfDeath = "lava";
            }
            trig.transform.position = new Vector3(CalderaPos.x, lavaTopY, CalderaPos.y);
            if (!trigExisted) Undo.RegisterCreatedObjectUndo(trig, "RIFT: lava trigger");

            Debug.Log($"RIFT: lava lake placed at {CalderaPos}, surface y={lavaTopY:F1} " +
                      "(M_Lava01 + LavaHazard 'lava', trigger 12m thick).");
        }

        // ---------- 8. Water anchor for the east lake ----------
        float waterY = shelfHeight - lakeDepth * 0.55f;
        if (autoWaterAnchor)
        {
            var anchor = GameObject.Find("WaterAnchor_EastLake");
            bool anchorExisted = anchor != null;
            if (anchor == null) anchor = new GameObject("WaterAnchor_EastLake");
            anchor.transform.position = new Vector3(LakePos.x, waterY, LakePos.y);
            anchor.transform.rotation = Quaternion.identity;
            if (!anchorExisted) Undo.RegisterCreatedObjectUndo(anchor, "RIFT: water anchor");

            Debug.Log($"RIFT: WaterAnchor_EastLake at ({LakePos.x}, {waterY:F1}, {LakePos.y}). " +
                      $"Add a WaterBody here: shape=Circle, sizeX=sizeZ={(lakeRadius * 1.5f):F0} " +
                      $"(radius {lakeRadius * 0.75f:F0}m), then Rebuild Water Surface.");
        }

        // ---------- 9. Persist ----------
        EditorUtility.SetDirty(terrain);
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();

        Debug.Log("VOLCANIC RIFT DONE.\n" +
                  $"  - New asset: {assetPath} (older assets untouched — rollback = re-assign)\n" +
                  "  - Steep ring, breached volcano west, lava river north to caldera,\n" +
                  "    giant alpine lake east, shelf flush at origin, grass layer set.\n" +
                  "  - NEXT: eyeball it. Wrong shape? Adjust sliders + Generate AGAIN\n" +
                  "    (each run is a fresh asset — experimenting is free).");
    }

    // =====================================================================
    //  PLACEHOLDER GRASS LAYER — generated PNG on disk, so nothing dangles
    // =====================================================================

    TerrainLayer CreateGrassLayer()
    {
        const string folder = "Assets/RiftAuto";
        const string texPath = folder + "/grass_base.png";
        const string layerPath = folder + "/TL_GrassBase.asset";

        Directory.CreateDirectory(folder);

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, false);
            var px = new Color32[128 * 128];
            for (int y = 0; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    float v = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.12f, y * 0.12f);
                    px[y * 128 + x] = new Color(
                        0.30f * v, 0.45f * v, 0.17f * v, 1f);
                }
            }
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(texPath, t.EncodeToPNG());
            DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath);
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        var existing = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
        if (existing != null) { existing.diffuseTexture = tex; return existing; }

        var tl = new TerrainLayer { diffuseTexture = tex };
        AssetDatabase.CreateAsset(tl, layerPath);
        return tl;
    }
}
#endif
