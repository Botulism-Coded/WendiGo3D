#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using MicahW.PointGrass;
using static MicahW.PointGrass.PointGrassCommon;

/// <summary>
/// GRASS TEST CUBE: Tools > Grass Test Cube.
/// Creates a 10x10m floor at the origin with a Point Grass Renderer in
/// MESH distribution mode — no terrain, no splatmaps, no layers. 5000
/// blades, full density. If grass appears on the cube, rendering works
/// and the terrain path is the problem. If nothing appears, the
/// material/shader is the problem.
/// </summary>
public static class GrassTestCube
{
    [MenuItem("Tools/Grass Test Cube")]
    static void Build()
    {
        Debug.Log("<< GRASS TEST CUBE >>");

        // Reuse if it exists
        var existing = GameObject.Find("GrassTestCube");
        if (existing != null) Object.DestroyImmediate(existing);

        // ---- The floor ----
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "GrassTestCube";
        floor.transform.position = new Vector3(0, 10, 0);   // up in the air where you can see it
        floor.transform.localScale = new Vector3(10f, 0.1f, 10f);
        var col = floor.GetComponent<BoxCollider>();
        if (col != null) Object.DestroyImmediate(col);       // don't interfere with gameplay

        // Point the grass at the top face of the cube (mesh distribution)
        var meshFilter = floor.GetComponent<MeshFilter>();

        // ---- Renderer config: MESH mode, everything maximal ----
        var pgr = floor.AddComponent<PointGrassRenderer>();
        pgr.distSource     = DistributionSource.Mesh;
        pgr.baseMesh       = meshFilter.sharedMesh;
        pgr.bladeType      = BladeType.Flat;
        pgr.chunkCount     = new Vector2Int(2, 2);
        pgr.pointCount     = 5000;
        pgr.multiplyByArea = false;
        pgr.useDensity     = false;   // NO density cutoff — every point lives
        pgr.useLength      = false;
        pgr.randomiseSeed  = true;
        pgr.overwriteNormalDirection = true;
        pgr.forcedNormal   = Vector3.up;

        // The pack's demo grass material
        var gm = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Packages/Point-Grass-Renderer/Runtime/Demo/Materials/PGDemo_Blade.mat");
        if (gm != null) pgr.material = gm;
        else Debug.LogWarning("TEST: PGDemo_BaseGrass.mat not found at the expected path!");

        EditorUtility.SetDirty(floor);

        pgr.BuildPoints();

        var dbg = pgr.GetDebugInfo();
        Debug.Log($"TEST CUBE: built {dbg.totalPointCount} points across {dbg.bufferCount} buffers. " +
                  "Fly the scene camera to (0,10,0) — you should see a fuzzy green square floating " +
                  "in the air. Report what you see!");
    }
}
#endif
