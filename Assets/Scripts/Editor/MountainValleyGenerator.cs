#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// MOUNTAIN VALLEY GENERATOR: Tools > Generate Mountain Valley
///
/// Builds a fresh 1000x1000m terrain shaped like a mountain-ringed valley:
///   - Noisy mountain ring around all edges (peaks up to Peak Height)
///   - Rolling noise valley floor with a FLAT building shelf at origin
///     (for Ground_Grass (1)/(2) and the castle, all reset to 0,0,0)
///   - Lava basin (crater with rim) toward -X (west)
///   - Lake basin (smooth bowl) toward +X (east)
///
/// SAFETY: generates a BRAND-NEW TerrainData asset and swaps it onto the
/// existing Terrain component. The previous terrain asset stays on disk,
/// untouched. Nothing destructive happens without the explicit asset
/// having been created fresh in this same run.
///
/// All parameters are Inspector fields on a helper component? No — to
/// keep it simpler, they're constants below + a SEED you can change via
/// menu regen. Tune constants and re-run for different results.
/// </summary>
public static class MountainValleyGenerator
{
    // ---------------- TUNING CONSTANTS ----------------
    const int   Size        = 1000;    // map edge length (m)
    const int   Resolution  = 513;     // heightmap resolution (513 => ~2m/cell)
    const float PeakHeight  = 90f;     // mountain ring peak altitude (m)
    const float RingWidth   = 220f;    // how far the ring intrudes from the edge
    const float ShelfHalf   = 55f;     // half-size of flat building shelf at origin
    const float ShelfHeight = 0f;      // the shelf's target altitude (flush with y=0 cubes)
    const float ValleyNoise = 3.5f;     // rolling noise amplitude (m)
    const float BasinDepth  = 18f;     // how deep lava/lake basins dig
    const float LavaCenterX = -350f;  // basin centers
    const float LakeCenterX = 350f;
    const float BasinRadius  = 90f;

    [MenuItem("Tools/Generate Mountain Valley")]
    static void Generate()
    {
        Debug.Log("<< MOUNTAIN VALLEY GENERATOR >>");

        // ---------- 1. Find (or create) the Terrain ----------
        var terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null)
        {
            Debug.LogError("GEN: no Terrain object in the scene — create one " +
                           "(GameObject > 3D Object > Terrain) and re-run.");
            return;
        }

        // ---------- 2. Fresh TerrainData asset ----------
        string assetPath = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/Terrain_MountainValley.asset");
        var data = new TerrainData();
        data.heightmapResolution = Resolution;
        // size.y=190 + normalize(-40..150) + posY=-40 => design height == world height
        data.size = new Vector3(Size, 190f, Size);
        AssetDatabase.CreateAsset(data, assetPath);
        Debug.Log($"GEN: new terrain data at {assetPath}");

        // ---------- 3. Shape the heightmap ----------
        float[,] h = new float[Resolution, Resolution];
        int rngState = (int)(Random.value * 100000);   // re-roll each run? see seed note
        Random.InitState(rngState);
        // Multi-octave noise via layered sinusoids + value noise
        float off1 = Random.Range(0f, 1000f), off2 = Random.Range(0f, 1000f),
              off3 = Random.Range(0f, 1000f);

        for (int z = 0; z < Resolution; z++)
        {
            for (int x = 0; x < Resolution; x++)
            {
                float wx = (float)x / (Resolution - 1) * Size - Size / 2f;  // -500..500
                float wz = (float)z / (Resolution - 1) * Size - Size / 2f;

                // -- (a) Valley noise: gentle rolling floor --
                float noise =
                    Mathf.PerlinNoise(wx * 0.01f + off1, wz * 0.01f + off1) * ValleyNoise +
                    Mathf.PerlinNoise(wx * 0.04f + off2, wz * 0.04f + off2) * (ValleyNoise * 0.4f);
                float height = 0f + noise;

                // -- (b) Mountain ring: distance to nearest edge --
                float edgeDist = Mathf.Min(
                    Mathf.Min(wx + Size / 2f, Size / 2f - wx),
                    Mathf.Min(wz + Size / 2f, Size / 2f - wz));      // 0 at edge, 500 center
                if (edgeDist < RingWidth)
                {
                    float t = 1f - edgeDist / RingWidth;               // 0 at ring's inner edge, 1 at map edge
                    t = t * t;                                          // ease-in: mountains lean outward
                    float ridge = PeakHeight * t;
                    // Break the ring with noise so ridges vary
                    float ridgeNoise =
                        Mathf.PerlinNoise(wx * 0.008f + off2, wz * 0.008f + off3) * 0.5f +
                        Mathf.PerlinNoise(wx * 0.03f + off3, wz * 0.03f + off1) * 0.2f;
                    height += ridge * (0.55f + ridgeNoise);
                }

                // -- (c) Flat building shelf at origin --
                float shelfDist = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                if (shelfDist < ShelfHalf)
                {
                    float blend = Mathf.SmoothStep(0f, 1f, shelfDist / ShelfHalf);
                    height = Mathf.Lerp(ShelfHeight, height, blend);
                }

                // -- (d) Lava basin (west): circular crater with rim --
                float ldx = wx - LavaCenterX, ldz = wz;
                float lavaDist = new Vector2(ldx, ldz).magnitude;
                if (lavaDist < BasinRadius)
                {
                    float t = 1f - lavaDist / BasinRadius;
                    float crater = -BasinDepth * Mathf.SmoothStep(0f, 1f, t * 1.3f);
                    // raised rim around the crater
                    float rimT = Mathf.InverseLerp(BasinRadius * 0.55f, BasinRadius, lavaDist);
                    crater += BasinDepth * 0.35f * Mathf.Sin(rimT * Mathf.PI);
                    height += crater;
                }

                // -- (e) Lake basin (east): smooth bowl, no crater --
                float dx = wx - LakeCenterX, dz = wz;   // circular bowl
                float lakeDist = new Vector2(dx, dz).magnitude;
                if (lakeDist < BasinRadius)
                {
                    float t = 1f - lakeDist / BasinRadius;
                    height += -BasinDepth * Mathf.SmoothStep(0f, 1f, t);
                }

                // Normalize to 0..1 for the heightmap
                h[z, x] = Mathf.InverseLerp(-40f, 150f, height);
            }
        }
        data.SetHeights(0, 0, h);
        Debug.Log("GEN: heightmap shaped (ring, valley, shelf, lava, lake).");

        // ---------- 4. Swap onto the Terrain component ----------
        var oldData = terrain.terrainData;
        terrain.terrainData = data;
        var col = terrain.GetComponent<TerrainCollider>();
        if (col != null) col.terrainData = data;

        // Reposition: map centered on origin; y=-40 aligns the height
        // normalization so the shelf surface lands at world y=0 (cubes flush)
        terrain.transform.position = new Vector3(-Size / 2f, -40f, -Size / 2f);

        EditorUtility.SetDirty(terrain);
        if (col != null) EditorUtility.SetDirty(col);

        // ---------- 5. Save ----------
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (scene.isDirty) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"MOUNTAIN VALLEY DONE.\n" +
                  $"  - New asset: {assetPath} (old one untouched: {oldData.name})\n" +
                  $"  - Castle/Ground_Grass cubes at origin sit on the flat shelf " +
                  $"({ShelfHeight}m, {ShelfHalf * 2}m wide)\n" +
                  $"  - Lava crater west at x={LavaCenterX}, lake bowl east at x={LakeCenterX}, " +
                  $"both {BasinDepth}m deep\n" +
                  $"  NEXT: rebake NavMesh, then Tools > Plant Grass Everywhere. " +
                  $"Lava pool needs your lava material/geometry (a plane at shelf {ShelfHeight - BasinDepth:F0}m " +
                  $"below shelf level); the lake likewise with water.");
    }
}
#endif
