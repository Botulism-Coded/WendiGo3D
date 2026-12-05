#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.TerrainTools;
using System.Linq;
using MicahW.PointGrass;
using static MicahW.PointGrass.PointGrassCommon;

/// <summary>
/// ONE-CLICK GRASS v2: Tools > Plant Grass Everywhere.
/// Paints grass everywhere, configures the renderer, builds points,
/// VERIFIES the point count is actually > 0, and SAVES the scene.
/// Re-runnable. Honest console output at every step.
/// </summary>
public static class GrassSetupWizard
{
    const float PointCount = 30000f;
    const int   Chunks     = 8;

    [MenuItem("Tools/Plant Grass Everywhere")]
    static void Plant()
    {
        Debug.Log("<< GRASS WIZARD v2 >>");

        // ---------- 1. Terrain ----------
        var terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null) { Debug.LogError("WIZARD: no Terrain!"); return; }
        var data = terrain.terrainData;
        Debug.Log($"WIZARD: terrain '{terrain.name}', {data.size.x}x{data.size.z}m, " +
                  $"layers: [{string.Join(", ", data.terrainLayers.Select(l => l ? l.name : "null"))}]");

        // ---------- 2. Grass layer ----------
        TerrainLayer grassLayer = data.terrainLayers.FirstOrDefault();
        if (grassLayer == null)
        {
            Debug.LogError("WIZARD: terrain has no layers at all. Add one terrain layer " +
                           "to the terrain first (any texture), then re-run.");
            return;
        }

        // ---------- 3. Paint everywhere ----------
        int res = data.alphamapResolution;
        float[,,] splat = data.GetAlphamaps(0, 0, res, res);
        int idx = System.Array.IndexOf(data.terrainLayers, grassLayer);
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
                for (int l = 0; l < data.terrainLayers.Length; l++)
                    splat[y, x, l] = (l == idx) ? 1f : 0f;
        data.SetAlphamaps(0, 0, splat);
        Debug.Log($"WIZARD: painted '{grassLayer.name}' over {res}x{res} cells.");

        // ---------- 4. Configure renderer ----------
        var pgr = terrain.GetComponent<PointGrassRenderer>();
        if (pgr == null) pgr = terrain.gameObject.AddComponent<PointGrassRenderer>();

        pgr.distSource      = DistributionSource.TerrainData;
        pgr.terrain         = data;
        pgr.terrainLayers   = data.terrainLayers;   // ALL layers, grass first
        pgr.chunkCount      = new Vector2Int(Chunks, Chunks);
        pgr.pointCount      = PointCount;
        pgr.multiplyByArea  = false;                 // NEVER true for terrain
        pgr.useDensity      = true;
        pgr.densityCutoff   = 0.3f;
        pgr.randomiseSeed   = true;
        pgr.overwriteNormalDirection = true;
        pgr.forcedNormal    = Vector3.up;

        // Grass material from the pack's demo
        var gm = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Packages/Point-Grass-Renderer/Runtime/Demo/Materials/PGDemo_Blade.mat");
        if (gm != null) pgr.material = gm;
        else Debug.LogWarning("WIZARD: demo grass material not found — using existing.");

        // Blade mesh: flat blade is the pack default (bladeType Flat),
        // which needs NO mesh. Explicitly request it:
        pgr.bladeType = BladeType.Flat;

        EditorUtility.SetDirty(terrain);
        EditorUtility.SetDirty(pgr);

        // ---------- 5. Build + VERIFY ----------
        pgr.BuildPoints();

        var dbg = pgr.GetDebugInfo();
        if (dbg.totalPointCount <= 0)
        {
            Debug.LogError($"WIZARD FAILED: built {dbg.totalPointCount} points " +
                           $"across {dbg.bufferCount} buffers. Not saving — something " +
                           "rejected the build; tell me the console lines above this.");
            return;
        }

        Debug.Log($"WIZARD: built {dbg.totalPointCount} points across " +
                  $"{dbg.bufferCount} buffers (largest chunk {dbg.largestBuffer}).");

        // ---------- 6. PERSIST — this is the step v1 forgot ----------
        EditorSceneManagerSafeSave();
        Debug.Log("GRASS WIZARD DONE — scene SAVED with grass data. " +
                  "Look at the terrain NOW (not after a restart).");
    }

    static void EditorSceneManagerSafeSave()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        if (scene.isDirty)
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
    }
}
#endif
