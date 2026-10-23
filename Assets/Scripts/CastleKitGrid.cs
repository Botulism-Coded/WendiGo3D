using UnityEngine;

/// <summary>
/// Edit-mode planning aid for the lava-castle kit. Drop on an empty GameObject
/// ("CastleAnchor") at the CENTER of the castle footprint, positioned at the
/// intended walkway floor height. In the Scene view it draws:
///   - the lava pool outline (grid extents at lavaLevel)
///   - the 10-unit grid lines at lava level
///   - the walkway ring on top of the walls, with crenellation ticks facing OUT
///   - ghost cubes for the four corner towers
///   - bridge centerlines linking towers through the middle, plus the central island
/// Everything is gizmo-only: invisible at runtime, costs nothing in play.
/// Move CastleAnchor to move the whole plan; keep its scale at (1,1,1).
/// </summary>
[ExecuteAlways]
public class CastleKitGrid : MonoBehaviour
{
    [Header("Grid")]
    [Tooltip("Snap unit. 5 = walls (10) span two cells, towers (5x5) fill one.")]
    [Range(1f, 20f)] public float gridSize = 5f;

    [Header("Castle Size (in grid cells)")]
    [Range(2, 12)] public int cellsX = 8;
    [Range(2, 12)] public int cellsZ = 8;

    [Header("Vertical Layout")]
    [Tooltip("How far BELOW the anchor the lava surface sits. Anchor Y = walkway floor height.")]
    [Range(0f, 30f)] public float lavaDrop = 8f;
    [Tooltip("Outer parapet: wall body height below the walkway")]
    [Range(2f, 15f)] public float wallDepth = 6f;
    [Tooltip("Merlon (crenellation tooth) height above the walkway floor. Player eye ≈ 1.6, so 1.2 = see over while standing")]
    [Range(0.4f, 2.5f)] public float merlonHeight = 1.2f;

    [Header("Walkway")]
    [Tooltip("Width of the walkable floor band behind the parapet")]
    [Range(1f, 8f)] public float walkwayWidth = 4f;

    [Header("Pieces (for the ghost previews)")]
    [Range(2f, 10f)] public float towerSize = 5f;
    [Range(4f, 25f)] public float towerHeight = 12f;

    [Header("Interior Crossing")]
    public bool showBridges = true;
    [Range(2f, 8f)] public float bridgeWidth = 3f;
    public bool showCentralIsland = true;
    [Range(5f, 20f)] public float islandSize = 10f;

    [Header("Display")]
    public bool showGrid = true;
    public bool showCornerTowers = true;
    [Range(0f, 1f)] public float gizmoAlpha = 0.6f;

    void OnDrawGizmos()
    {
        float w = cellsX * gridSize;
        float d = cellsZ * gridSize;
        Vector3 c = transform.position;
        float lavaY = c.y - lavaDrop;

        // ---- Extent corners at LAVA level and WALKWAY level ----
        Vector3 bl = new Vector3(c.x - w / 2f, lavaY, c.z - d / 2f);
        Vector3 br = new Vector3(c.x + w / 2f, lavaY, c.z - d / 2f);
        Vector3 tl = new Vector3(c.x - w / 2f, lavaY, c.z + d / 2f);
        Vector3 tr = new Vector3(c.x + w / 2f, lavaY, c.z + d / 2f);

        // ---- Lava pool outline (the castle hovers over this) ----
        Gizmos.color = new Color(1f, 0.35f, 0.1f, gizmoAlpha);
        Gizmos.DrawLine(bl, br);
        Gizmos.DrawLine(br, tr);
        Gizmos.DrawLine(tr, tl);
        Gizmos.DrawLine(tl, bl);

        // Grid lines at lava level — platform placement lives on this grid
        if (showGrid)
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, gizmoAlpha * 0.3f);
            for (float x = c.x - w / 2f + gridSize; x < c.x + w / 2f - 0.01f; x += gridSize)
                Gizmos.DrawLine(new Vector3(x, lavaY, c.z - d / 2f), new Vector3(x, lavaY, c.z + d / 2f));
            for (float z = c.z - d / 2f + gridSize; z < c.z + d / 2f - 0.01f; z += gridSize)
                Gizmos.DrawLine(new Vector3(c.x - w / 2f, lavaY, z), new Vector3(c.x + w / 2f, lavaY, z));
        }

        // ---- Walkway ring at ANCHOR height (walkway floor) ----
        // The walkable band runs just INSIDE the grid extent.
        float innerInset = 0.5f;                                  // outer face of the parapet
        float bandOuter = w / 2f - innerInset;
        Gizmos.color = new Color(0.4f, 0.8f, 1f, gizmoAlpha);
        // Outer edge of the ring (drop line: where the wall face plunges to lava)
        Vector3 wblO = new Vector3(c.x - bandOuter, c.y, c.z - d / 2f + innerInset);
        Vector3 wbrO = new Vector3(c.x + bandOuter, c.y, c.z - d / 2f + innerInset);
        Vector3 wtlO = new Vector3(c.x - bandOuter, c.y, c.z + d / 2f - innerInset);
        Vector3 wtrO = new Vector3(c.x + bandOuter, c.y, c.z + d / 2f - innerInset);
        Gizmos.DrawLine(wblO, wbrO);
        Gizmos.DrawLine(wbrO, wtrO);
        Gizmos.DrawLine(wtrO, wtlO);
        Gizmos.DrawLine(wtlO, wblO);

        // Inner edge of the ring (where the walkway stops and the chasm begins)
        float bandInner = bandOuter - walkwayWidth;
        Gizmos.color = new Color(0.4f, 0.8f, 1f, gizmoAlpha * 0.5f);
        Vector3 wblI = new Vector3(c.x - bandInner, c.y, c.z - bandInner);
        Vector3 wbrI = new Vector3(c.x + bandInner, c.y, c.z - bandInner);
        Vector3 wtlI = new Vector3(c.x - bandInner, c.y, c.z + bandInner);
        Vector3 wtrI = new Vector3(c.x + bandInner, c.y, c.z + bandInner);
        Gizmos.DrawLine(wblI, wbrI);
        Gizmos.DrawLine(wbrI, wtrI);
        Gizmos.DrawLine(wtrI, wtlI);
        Gizmos.DrawLine(wtlI, wblI);

        // Vertical drop hints: wall face from walkway down toward the lava
        Gizmos.color = new Color(1f, 0.85f, 0.3f, gizmoAlpha * 0.4f);
        Vector3[] ringOuter = { wblO, wbrO, wtrO, wtlO };
        Vector3[] ringLava  = { bl, br, tr, tl };
        for (int i = 0; i < 4; i++)
            Gizmos.DrawLine(ringOuter[i], ringLava[i]);

        // ---- Crenellation ticks along the OUTER edge, facing outward ----
        Gizmos.color = new Color(1f, 0.85f, 0.3f, gizmoAlpha);
        for (float x = wblO.x + 0.75f; x < wbrO.x; x += 1.5f)
        {
            Gizmos.DrawLine(new Vector3(x, c.y, wblO.z), new Vector3(x, c.y, wblO.z - 1f));                 // south face
            Gizmos.DrawLine(new Vector3(x, c.y, wtlO.z), new Vector3(x, c.y, wtlO.z + 1f));                 // north face
        }
        for (float z = wblO.z + 0.75f; z < wtlO.z; z += 1.5f)
        {
            Gizmos.DrawLine(new Vector3(wblO.x, c.y, z), new Vector3(wblO.x - 1f, c.y, z));                 // west face
            Gizmos.DrawLine(new Vector3(wbrO.x, c.y, z), new Vector3(wbrO.x + 1f, c.y, z));                 // east face
        }

        // ---- Corner towers (ghost wireframes, rising above the walkway) ----
        if (showCornerTowers)
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, gizmoAlpha);
            Vector3[] corners =
            {
                new Vector3(wblO.x, c.y, wblO.z),
                new Vector3(wbrO.x, c.y, wbrO.z),
                new Vector3(wtlO.x, c.y, wtlO.z),
                new Vector3(wtrO.x, c.y, wtrO.z)
            };
            foreach (var corner in corners)
            {
                // Tower body from deep below (near lava) up past the walkway
                float towerBase = lavaY + wallDepth * 0.5f;
                Vector3 tc = new Vector3(corner.x, (towerBase + c.y + towerHeight) / 2f, corner.z);
                Gizmos.DrawWireCube(tc, new Vector3(towerSize, (c.y + towerHeight) - towerBase, towerSize));
            }

            // ---- Bridges: tower-to-tower through the middle ----
            if (showBridges)
            {
                Gizmos.color = new Color(1f, 1f, 1f, gizmoAlpha * 0.6f);
                // Centerlines at walkway height between opposite towers
                Gizmos.DrawLine(new Vector3(c.x, c.y, wblO.z + towerSize / 2f), new Vector3(c.x, c.y, wtlO.z - towerSize / 2f));
                Gizmos.DrawLine(new Vector3(wblO.x + towerSize / 2f, c.y, c.z), new Vector3(wbrO.x - towerSize / 2f, c.y, c.z));
            }

            // ---- Central island ----
            if (showCentralIsland)
            {
                Gizmos.color = new Color(0.5f, 1f, 0.8f, gizmoAlpha);
                Gizmos.DrawWireCube(c + Vector3.down * (lavaDrop * 0.5f), new Vector3(islandSize, 1f, islandSize));
            }
        }
    }
}
