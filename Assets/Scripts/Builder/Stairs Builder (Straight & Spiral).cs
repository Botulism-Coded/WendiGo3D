using UnityEngine;

/// <summary>
/// Procedural Stairs Builder — supports Traditional Straight and Spiral modes.
///
/// Structure (children of GeneratedStairs):
///   Stairs_Treads     — the steps (tread + riser)
///   Stairs_Stringers  — side supports (straight) / center pole (spiral)
///   Stairs_Railing    — handrails, newels, balusters (optional)
///
/// ORIENTATION CONTRACT (Straight):
///   - Stairs climb toward +Z, rising in Y.
///   - Width spans X. Rotation for diagonal members is about the X axis,
///     with slope length on the Z scale.
///
/// ORIENTATION CONTRACT (Spiral):
///   - Central pole at origin, treads wind CCW (viewed from above)
///     through spiralTurnAngle total degrees while rising.
///   - Tread local axes: X = radial depth, Y = thickness, Z = tangential
///     width. Yaw orients radial direction outward.
///
/// Usage:
///   1. Create empty GameObject.
///   2. Add this script.
///   3. Set Mode (Straight/Spiral) and tune sliders.
///   4. Right-click → Build Stairs.
/// </summary>
public class StairsBuilder : MonoBehaviour
{
    public enum StairMode { Straight, Spiral }

    [Header("General")]
    public StairMode mode = StairMode.Straight;
    [Range(3, 30)] public int stepCount = 12;
    [Range(0.15f, 0.25f)] public float riserHeight = 0.18f;
    [Range(0.25f, 0.4f)] public float treadDepth = 0.3f;
    [Range(0.05f, 0.15f)] public float treadThickness = 0.08f;
    [Range(0.02f, 0.1f)] public float nosingOverhang = 0.04f;

    [Header("Straight Stairs")]
    [Range(1f, 4f)] public float straightWidth = 1.5f;
    [Range(0.1f, 0.4f)] public float stringerWidth = 0.25f;

    [Header("Spiral Stairs")]
    [Range(0.8f, 3f)] public float spiralRadius = 1.2f;
    [Range(0f, 360f)] public float spiralTurnAngle = 270f; // Total rotation
    [Range(0.08f, 0.2f)] public float spiralPoleSize = 0.15f;

    [Header("Railings")]
    public bool addRailings = true;
    [Range(0.8f, 1.2f)] public float railingHeight = 0.95f;
    [Range(0.04f, 0.1f)] public float railThickness = 0.06f;
    [Range(0.5f, 2.5f)] public float postSpacing = 1.5f;

    [Header("Materials")]
    public Material woodMaterial;
    public Material stoneMaterial;
    public Material ironMaterial;

    private Transform root;

    [ContextMenu("Build Stairs")]
    public void BuildStairs()
    {
        ClearExisting();

        if (woodMaterial == null) woodMaterial = MakeMat(new Color(0.45f, 0.32f, 0.18f), "Wood");
        if (stoneMaterial == null) stoneMaterial = MakeMat(new Color(0.55f, 0.54f, 0.5f), "Stone");
        if (ironMaterial == null) ironMaterial = MakeMat(new Color(0.28f, 0.28f, 0.31f), "Iron");

        root = new GameObject("GeneratedStairs").transform;
        root.SetParent(transform, false);

        if (mode == StairMode.Straight)
            BuildStraightStairs();
        else
            BuildSpiralStairs();

        if (addRailings)
            BuildRailings();
    }

    [ContextMenu("Clear Stairs")]
    public void ClearExisting()
    {
        Transform old = transform.Find("GeneratedStairs");
        if (old != null) DestroyImmediate(old.gameObject);
    }

    // ---------------------------------------------------------------- Straight
    // Climbs toward +Z: tread i occupies z in [i*treadDepth, (i+1)*treadDepth],
    // top surface at y = (i+1)*riserHeight.

    void BuildStraightStairs()
    {
        Transform treads = new GameObject("Stairs_Treads").transform;
        treads.SetParent(root, false);
        Transform stringers = new GameObject("Stairs_Stringers").transform;
        stringers.SetParent(root, false);

        float totalHeight = stepCount * riserHeight;
        float totalDepth = stepCount * treadDepth;
        float halfW = straightWidth * 0.5f;

        // --- Treads & Risers ---
        for (int i = 0; i < stepCount; i++)
        {
            float y = i * riserHeight;
            float z = i * treadDepth;

            // Riser (vertical face at front of the step)
            var riser = Cube("Riser_" + i, treads, stoneMaterial);
            riser.transform.localPosition = new Vector3(0f, y + riserHeight * 0.5f, z + treadThickness * 0.5f);
            riser.transform.localScale = new Vector3(straightWidth, riserHeight, treadThickness);
            Keep(riser);

            // Tread (horizontal step, nosing overhangs the riser below)
            var tread = Cube("Tread_" + i, treads, woodMaterial);
            tread.transform.localPosition = new Vector3(0f, y + riserHeight + treadThickness * 0.5f, z + treadDepth * 0.5f + nosingOverhang * 0.5f);
            tread.transform.localScale = new Vector3(straightWidth, treadThickness, treadDepth + nosingOverhang);
            Keep(tread);
        }

        // --- Stringers (Side Supports) ---
        // Diagonal slabs under the treads, climbing toward +Z.
        // Rotation is about the X axis; slope LENGTH is on the Z scale.
        float diagLen = Mathf.Sqrt(totalDepth * totalDepth + totalHeight * totalHeight);
        float angle = Mathf.Atan2(totalHeight, totalDepth) * Mathf.Rad2Deg;

        for (int s = 0; s < 2; s++)
        {
            float sign = (s == 0) ? -1f : 1f;
            float x = sign * (halfW - stringerWidth * 0.5f);

            var str = Cube("Stringer_" + s, stringers, stoneMaterial);
            // Midpoint of the slope line, dropped below the treads by
            // roughly one riser so the stringer supports rather than clips
            str.transform.localPosition = new Vector3(x, totalHeight * 0.5f - riserHeight * 0.5f, totalDepth * 0.5f);
            // Rotating about X: +angle tips the far (+Z) end UP for the
            // -X... no — for BOTH sides the far end must rise. The rotation
            // is identical on both sides; only the X offset differs.
            str.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            // Local axes after X-rotation: length along Z becomes the slope.
            // Scale BEFORE rotation: (width, thickness, slopeLength)
            str.transform.localScale = new Vector3(stringerWidth, treadThickness * 2f, diagLen);
            Keep(str);
        }
    }

    // ---------------------------------------------------------------- Spiral

    void BuildSpiralStairs()
    {
        Transform treads = new GameObject("Stairs_Treads").transform;
        treads.SetParent(root, false);
        Transform center = new GameObject("Stairs_CenterPole").transform;
        center.SetParent(root, false);

        float totalHeight = stepCount * riserHeight;
        float radPerStep = (spiralTurnAngle / stepCount) * Mathf.Deg2Rad;
        float innerR = spiralPoleSize * 0.5f;
        float outerR = spiralRadius;

        // --- Center Pole ---
        var pole = Cube("CenterPole", center, woodMaterial);
        pole.transform.localPosition = new Vector3(0f, totalHeight * 0.5f, 0f);
        pole.transform.localScale = new Vector3(spiralPoleSize, totalHeight, spiralPoleSize);
        Keep(pole);

        // --- Treads ---
        // Local axes per tread: X = radial depth, Y = thickness, Z =
        // tangential width. Yaw rotates the radial direction outward.
        float midR = (innerR + outerR) * 0.5f;
        float treadLen = outerR - innerR;
        float arcLen = midR * radPerStep * 1.15f; // slight overlap for a solid look

        for (int i = 0; i < stepCount; i++)
        {
            float y = (i + 1) * riserHeight - treadThickness * 0.5f;
            float angle = i * radPerStep;

            var tread = Cube("Tread_" + i, treads, woodMaterial);
            tread.transform.localPosition = new Vector3(
                Mathf.Cos(angle) * midR,
                                                        y,
                                                        Mathf.Sin(angle) * midR
            );
            // Face outward: yaw only. Cube's local X now points along the
            // radius, Z along the tangent, Y stays vertical (thickness).
            tread.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f, 0f);
            tread.transform.localScale = new Vector3(treadLen, treadThickness, arcLen);
            Keep(tread);

            // Decorative riser wedge (visual only, collider stripped) —
            // sits under the leading edge of this tread
            var riser = Cube("Riser_" + i, treads, stoneMaterial);
            float aHalf = angle + radPerStep * 0.5f;
            riser.transform.localPosition = new Vector3(
                Mathf.Cos(aHalf) * midR,
                                                        y - riserHeight * 0.5f - treadThickness * 0.5f,
                                                        Mathf.Sin(aHalf) * midR
            );
            riser.transform.localRotation = Quaternion.Euler(0f, -aHalf * Mathf.Rad2Deg + 90f, 0f);
            riser.transform.localScale = new Vector3(treadLen, riserHeight, arcLen * 0.6f);
            Strip(riser);
        }
    }

    // ---------------------------------------------------------------- Railings

    void BuildRailings()
    {
        Transform rail = new GameObject("Stairs_Railing").transform;
        rail.SetParent(root, false);

        if (mode == StairMode.Straight)
            BuildStraightRails(rail);
        else
            BuildSpiralRails(rail);
    }

    void BuildStraightRails(Transform parent)
    {
        float totalHeight = stepCount * riserHeight;
        float totalDepth = stepCount * treadDepth;
        float halfW = straightWidth * 0.5f;
        float angle = Mathf.Atan2(totalHeight, totalDepth) * Mathf.Rad2Deg;

        for (int s = 0; s < 2; s++)
        {
            float sign = (s == 0) ? -1f : 1f;
            float x = sign * (halfW - railThickness);

            // Handrail — a tilted bar riding the slope, raised above the
            // nosing line by railingHeight. Rotation about X (climbs toward
            // +Z), slope length on the Z scale.
            var handrail = Cube("Handrail_" + s, parent, ironMaterial);
            handrail.transform.localPosition = new Vector3(
                x,
                totalHeight * 0.5f + railingHeight + treadThickness,
                totalDepth * 0.5f + nosingOverhang * 0.5f);
            handrail.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            handrail.transform.localScale = new Vector3(railThickness, railThickness * 1.6f,
                                                        Mathf.Sqrt(totalHeight * totalHeight + totalDepth * totalDepth));
            Strip(handrail);

            // Newel posts at both ends, standing plumb and reaching the rail
            var postStart = Cube("Newel_Start_" + s, parent, ironMaterial);
            postStart.transform.localPosition = new Vector3(x, (railingHeight + treadThickness) * 0.5f, 0f);
            postStart.transform.localScale = new Vector3(0.1f, railingHeight + treadThickness, 0.1f);
            Keep(postStart);

            var postEnd = Cube("Newel_End_" + s, parent, ironMaterial);
            postEnd.transform.localPosition = new Vector3(
                x, totalHeight + (railingHeight + treadThickness) * 0.5f, totalDepth);
            postEnd.transform.localScale = new Vector3(0.1f, railingHeight + treadThickness, 0.1f);
            Keep(postEnd);

            // Balusters ride the slope: each stands on the nosing line at
            // its own step, reaching the tilted handrail above it.
            int balusterCount = Mathf.Max(3, (int)(totalDepth / postSpacing));
            for (int i = 0; i <= balusterCount; i++)
            {
                float t = (float)i / balusterCount;
                // Nosing line: y follows the steps as z advances
                float z = t * totalDepth;
                float stepIndex = Mathf.FloorToInt(z / treadDepth);
                float baseY = stepIndex * riserHeight + riserHeight + treadThickness;

                var bal = Cube("Baluster_" + s + "_" + i, parent, ironMaterial);
                bal.transform.localPosition = new Vector3(x, baseY + railingHeight * 0.5f, z);
                bal.transform.localScale = new Vector3(0.04f, railingHeight, 0.04f);
                Strip(bal);
            }
        }
    }

    void BuildSpiralRails(Transform parent)
    {
        float totalHeight = stepCount * riserHeight;
        float radPerStep = (spiralTurnAngle / stepCount) * Mathf.Deg2Rad;
        float outerR = spiralRadius - 0.15f; // rail slightly inside the tread edge
        float railY = railingHeight + treadThickness;

        // Newels at bottom and top, on the outer edge of first/last tread
        float a0 = 0f;
        var postStart = Cube("Newel_Start", parent, ironMaterial);
        postStart.transform.localPosition = new Vector3(
            Mathf.Cos(a0) * outerR, (riserHeight + railY) * 0.5f, Mathf.Sin(a0) * outerR);
        postStart.transform.localScale = new Vector3(0.1f, riserHeight + railY, 0.1f);
        Keep(postStart);

        float aEnd = (stepCount - 1) * radPerStep;
        var postEnd = Cube("Newel_End", parent, ironMaterial);
        postEnd.transform.localPosition = new Vector3(
            Mathf.Cos(aEnd) * outerR, totalHeight + railY * 0.5f, Mathf.Sin(aEnd) * outerR);
        postEnd.transform.localScale = new Vector3(0.1f, railY, 0.1f);
        Keep(postEnd);

        // Handrail: one short segment per step, midpoint between successive
        // rail points, oriented to connect them. Built as a look-rotation
        // so it is correct regardless of turn direction.
        for (int i = 0; i < stepCount; i++)
        {
            float ang0 = i * radPerStep;
            float ang1 = (i + 1) * radPerStep;
            float y0 = (i + 1) * riserHeight + railY;
            float y1 = (i + 2 <= stepCount) ? (i + 2) * riserHeight + railY : y0;

            Vector3 p0 = new Vector3(Mathf.Cos(ang0) * outerR, y0, Mathf.Sin(ang0) * outerR);
            Vector3 p1 = new Vector3(Mathf.Cos(ang1) * outerR, y1, Mathf.Sin(ang1) * outerR);

            Vector3 mid = (p0 + p1) * 0.5f;
            Vector3 dir = (p1 - p0);
            float len = dir.magnitude + 0.02f; // tiny overlap closes gaps

            var seg = Cube("RailSeg_" + i, parent, ironMaterial);
            seg.transform.localPosition = mid;
            // Point the cube's +Y along the segment, then flatten is
            // unnecessary — look-rotation from up-vector:
            seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized)
            * Quaternion.Euler(0f, 0f, 0f);
            seg.transform.localScale = new Vector3(railThickness, len, railThickness);
            Strip(seg);
        }

        // Balusters: one per step, standing on each tread's outer edge,
        // reaching the handrail above it
        for (int i = 0; i < stepCount; i++)
        {
            float angle = i * radPerStep;
            float treadTopY = (i + 1) * riserHeight;

            var bal = Cube("Baluster_" + i, parent, ironMaterial);
            bal.transform.localPosition = new Vector3(
                Mathf.Cos(angle) * outerR,
                                                      treadTopY + railY * 0.5f,
                                                      Mathf.Sin(angle) * outerR);
            bal.transform.localScale = new Vector3(0.04f, railY, 0.04f);
            Strip(bal);
        }
    }

    // ---------------------------------------------------------------- Utils

    GameObject Cube(string name, Transform parent, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static void Keep(GameObject go) { /* collider kept */ }

    static void Strip(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col != null) DestroyImmediate(col);
    }

    static Material MakeMat(Color color, string name)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        m.name = "Stairs_" + name;
        return m;
    }
}
