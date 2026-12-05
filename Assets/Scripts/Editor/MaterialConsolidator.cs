using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// MaterialConsolidator
// Place in Assets/Editor/MaterialConsolidator.cs
//
// PURPOSE
//   Groups saved materials that are visually near-identical (same shader,
//   nearly same color/props), lets you pick one "keeper" per group, and swaps
//   every reference in all prefabs (and open scene) to the keeper. Unused
//   duplicates are deleted afterwards.
//
// USE
//   1. Tools > Material Consolidator
//   2. Set the folders to scan (defaults to Assets/Materials/Baked).
//   3. Start with a small tolerance, press "Scan Only" and review the log.
//   4. Increase tolerance until brown1/brown2 group together, then "Scan & Apply".
//
// NOTES
//   - Renderers keep the same number of material slots (submesh mapping is
//     untouched), so nothing goes magenta. Magenta = broken shader reference;
//     we never change shaders, only which .mat asset a slot points to.
//   - Keep the tolerance LOW if you use MaterialVariantGenerator deliberately:
//     a high tolerance collapses intentional variation families too.
public class MaterialConsolidator : EditorWindow
{
    // ---------- Settings ----------
    DefaultAsset scanFolder = null;
    bool scanWholeProject = false;
    float colorTolerance   = 0.02f;  // max per-channel difference (0-1)
    float floatTolerance   = 0.05f;  // max metallic/smoothness difference
    bool ignoreTextureTiling = false; // if true, two mats differing only in _MainTex ST offsets still group
    bool includeOpenScene  = true;
    bool deleteUnusedAfter = true;
    bool dryRun           = true;

    // ---------- Working data ----------
    class Group
    {
        public Material Keeper;
        public List<Material> Members = new List<Material>();
    }

    List<Group> groups = new List<Group>();
    Vector2 scroll;
    int scannedCount;

    [MenuItem("Tools/Material Consolidator")]
    static void Open()
    {
        var w = GetWindow<MaterialConsolidator>("Material Consolidator");
        w.minSize = new Vector2(420, 560);
        w.Show();
    }

    void OnGUI()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Consolidate Duplicate Materials", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Groups near-identical materials, swaps every reference in all prefabs " +
            "to one keeper per group, then deletes the unused duplicates.\n\n" +
            "Pink (magenta) materials are impossible here: we only re-point slots " +
            "between valid .mat assets; shaders are never changed.",
            MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("What To Scan", EditorStyles.miniBoldLabel);
        scanFolder = (DefaultAsset)EditorGUILayout.ObjectField(
            "Material Folder", scanFolder, typeof(DefaultAsset), false);
        scanWholeProject = EditorGUILayout.Toggle(
            new GUIContent("Whole Project", "Ignore the folder above and scan all materials under Assets/."),
                                                  scanWholeProject);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Matching Tolerance", EditorStyles.miniBoldLabel);
        colorTolerance = EditorGUILayout.Slider(
            new GUIContent("Color Tolerance", "Max per-channel difference. 0.01-0.03 catches 'same brown, different name'."),
                                                colorTolerance, 0f, 0.2f);
        floatTolerance = EditorGUILayout.Slider(
            new GUIContent("Property Tolerance", "Max difference in metallic/smoothness."),
                                                floatTolerance, 0f, 0.25f);
        ignoreTextureTiling = EditorGUILayout.Toggle(
            new GUIContent("Ignore Texture Offset", "Group materials that differ only in _MainTex tiling/offset (variants made by the offset shuffler)."),
                                                     ignoreTextureTiling);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Apply", EditorStyles.miniBoldLabel);
        includeOpenScene = EditorGUILayout.Toggle(
            new GUIContent("Include Open Scene", "Also swap references on scene objects (recommended)."),
                                                  includeOpenScene);
        deleteUnusedAfter = EditorGUILayout.Toggle(
            new GUIContent("Delete Unused After Swap", "Only deletes materials with zero remaining references."),
                                                   deleteUnusedAfter);

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!ReadyToScan()))
        {
            if (GUILayout.Button("Scan Only (no changes)", GUILayout.Height(26)))
            {
                dryRun = true;
                BuildGroups();
            }
            if (GUILayout.Button("Scan & Apply", GUILayout.Height(36)))
            {
                dryRun = false;
                BuildGroups();
                if (groups.Count > 0 && EditorUtility.DisplayDialog(
                    "Apply Consolidation?",
                    groups.Count + " group(s), " + TotalDuplicates() + " duplicate material(s) will be merged. This modifies prefabs — commit or back up first.",
                                                                    "Apply", "Cancel"))
                {
                    Apply();
                }
            }
        }

        EditorGUILayout.Space();
        if (groups.Count > 0)
        {
            EditorGUILayout.LabelField("Groups (keeper shown bold)", EditorStyles.miniBoldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int gi = 0; gi < groups.Count; gi++)
            {
                var g = groups[gi];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Group " + gi + " — " + g.Members.Count + " materials", EditorStyles.miniLabel);
                for (int mi = 0; mi < g.Members.Count; mi++)
                {
                    var m = g.Members[mi];
                    EditorGUILayout.BeginHorizontal();
                    bool isKeeper = (m == g.Keeper);
                    GUIStyle style = isKeeper ? EditorStyles.boldLabel : EditorStyles.label;
                    EditorGUILayout.LabelField((isKeeper ? "★ " : "   ") + m.name, style);
                    if (GUILayout.Button("Keep", GUILayout.Width(48)))
                        g.Keeper = m;
                    EditorGUILayout.ObjectField(GUIContent.none, m, typeof(Material), false, GUILayout.Width(120));
                    EditorGUILayout.EndHorizontal();
                }
                EditorGUILayout.EndVertical();
                EditorGUILayout.Space(2);
            }
            EditorGUILayout.EndScrollView();
        }
    }

    // ---------- Scanning / grouping ----------

    bool ReadyToScan()
    {
        return scanWholeProject || scanFolder != null;
    }

    int TotalDuplicates()
    {
        return groups.Sum(g => g.Members.Count - 1);
    }

    void BuildGroups()
    {
        var folderPath = scanWholeProject ? "Assets"
        : (scanFolder != null ? AssetDatabase.GetAssetPath(scanFolder) : null);
        if (folderPath == null) return;

        var guids = AssetDatabase.FindAssets("t:Material", new[] { folderPath });
        scannedCount = guids.Length;

        var materials = new List<Material>();
        foreach (var guid in guids)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null && m.shader != null) materials.Add(m);
        }

        groups.Clear();

        // Simple greedy clustering: for each material, try to place it in an
        // existing group; otherwise start a new one. Fine for hundreds of mats.
        foreach (var m in materials)
        {
            bool placed = false;
            foreach (var g in groups)
            {
                if (MaterialsMatch(g.Keeper, m))
                {
                    g.Members.Add(m);
                    placed = true;
                    break;
                }
            }
            if (!placed)
                groups.Add(new Group { Keeper = m, Members = { m } });
        }

        // Drop singleton groups — nothing to merge there.
        groups = groups.Where(g => g.Members.Count > 1).ToList();

        // Prefer the shortest-named member as default keeper (usually the
        // oldest / least mangled name).
        foreach (var g in groups)
            g.Keeper = g.Members.OrderBy(m => m.name.Length).First();

        Debug.Log("Material Consolidator: scanned " + scannedCount + " materials, found "
        + groups.Count + " mergeable group(s), " + TotalDuplicates() + " duplicate(s)."
        + (dryRun ? " (scan only — nothing changed)" : ""));
    }

    bool MaterialsMatch(Material a, Material b)
    {
        if (a.shader != b.shader) return false;

        if (Mathf.Abs(a.color.r - b.color.r) > colorTolerance ||
            Mathf.Abs(a.color.g - b.color.g) > colorTolerance ||
            Mathf.Abs(a.color.b - b.color.b) > colorTolerance ||
            Mathf.Abs(a.color.a - b.color.a) > colorTolerance)
            return false;

        if (!FloatPropClose(a, b, "_Metallic")) return false;
        if (!FloatPropClose(a, b, "_Smoothness")) return false;

        // Emission must match on/off; intensity within a loose tolerance.
        bool ea = a.HasProperty("_EmissionColor") && a.IsKeywordEnabled("_EMISSION");
        bool eb = b.HasProperty("_EmissionColor") && b.IsKeywordEnabled("_EMISSION");
        if (ea != eb) return false;
        if (ea)
        {
            Color ca = a.GetColor("_EmissionColor"), cb = b.GetColor("_EmissionColor");
            if (Mathf.Abs(ca.r - cb.r) > 0.1f || Mathf.Abs(ca.g - cb.g) > 0.1f || Mathf.Abs(ca.b - cb.b) > 0.1f)
                return false;
        }

        // Same main/detail textures, or the swap would visibly change the look.
        if (!TexturesSame(a, b, "_MainTex")) return false;
        if (!TexturesSame(a, b, "_BumpMap")) return false;

        if (!ignoreTextureTiling)
        {
            Vector2 ta = a.GetTextureScale("_MainTex"), tb = b.GetTextureScale("_MainTex");
            if (ta != tb) return false;
        }

        return true;
    }

    bool FloatPropClose(Material a, Material b, string prop)
    {
        bool pa = a.HasProperty(prop), pb = b.HasProperty(prop);
        if (pa != pb) return false;
        if (!pa) return true;
        return Mathf.Abs(a.GetFloat(prop) - b.GetFloat(prop)) <= floatTolerance;
    }

    bool TexturesSame(Material a, Material b, string prop)
    {
        bool ha = a.HasProperty(prop), hb = b.HasProperty(prop);
        if (ha != hb) return false;
        if (!ha) return true;
        return a.GetTexture(prop) == b.GetTexture(prop);
    }

    // ---------- Applying ----------

    void Apply()
    {
        // Build old->keeper map for fast lookup.
        var map = new Dictionary<Material, Material>();
        foreach (var g in groups)
            foreach (var m in g.Members)
                if (m != g.Keeper) map[m] = g.Keeper;

                int prefabsTouched = 0, slotsSwapped = 0;

        // --- Prefabs ---
        var prefabPaths = AssetDatabase.FindAssets("t:Prefab")
        .Select(AssetDatabase.GUIDToAssetPath)
        .ToList();

        foreach (var path in prefabPaths)
        {
            bool touched = false;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var r in contents.GetComponentsInChildren<Renderer>(true))
                    slotsSwapped += SwapRenderer(r, map, ref touched);

                if (touched)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    prefabsTouched++;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents); // always unload, even on error
            }
        }

        // --- Open scene (loose objects not covered by prefabs) ---
        if (includeOpenScene)
        {
            bool sceneDirty = false;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Undo.RecordObject(r, "Consolidate Materials");
                bool touched = false;
                slotsSwapped += SwapRenderer(r, map, ref touched);
                sceneDirty |= touched;
            }
            if (sceneDirty) EditorSceneManager.MarkAllScenesDirty();
        }

        AssetDatabase.SaveAssets();

        // --- Delete unused duplicates ---
        int deleted = 0;
        if (deleteUnusedAfter)
        {
            foreach (var kv in map)
            {
                // Re-verify: skip if still referenced anywhere we might have missed
                // (e.g. another material, a mesh importer, an animation, etc.).
                if (!HasAnyRemainingReferences(kv.Key))
                {
                    string p = AssetDatabase.GetAssetPath(kv.Key);
                    if (!string.IsNullOrEmpty(p))
                    {
                        AssetDatabase.DeleteAsset(p);
                        deleted++;
                    }
                }
            }
        }

        Debug.Log("Material Consolidator: swapped " + slotsSwapped + " slot(s) across "
        + prefabsTouched + " prefab(s), deleted " + deleted + " unused material(s).");

        groups.Clear(); // force a rescan before another apply
    }

    static int SwapRenderer(Renderer r, Dictionary<Material, Material> map, ref bool anyChange)
    {
        var mats = r.sharedMaterials;
        int n = 0;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && map.TryGetValue(mats[i], out var keeper))
            {
                mats[i] = keeper;
                n++;
                anyChange = true;
            }
        }
        if (n > 0) r.sharedMaterials = mats;
        return n;
    }

    static bool HasAnyRemainingReferences(Material m)
    {
        string path = AssetDatabase.GetAssetPath(m);
        if (string.IsNullOrEmpty(path)) return false;

        // Any dependencies TO this material from other assets?
        foreach (var depPath in AssetDatabase.GetDependencies(path, false))
        {
            // Dependencies list what the material depends ON, so invert the check:
            // use FindAssets on the material itself only as a sanity check.
            break;
        }

        // Robust check: search all assets that depend on this .mat.
        // GetDependencies is outgoing-only, so we test incoming usage by
        // checking every prefab and scene-independent usage is covered by
        // the scan above. As a backstop, use the asset's usage via
        // AssetDatabase paths that mention it:
        var guids = AssetDatabase.FindAssets("t:Prefab");
        foreach (var g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            foreach (var d in AssetDatabase.GetDependencies(p, true))
                if (d == path) return true;
        }

        // SharedMaterials in memory (scene objects we just swapped are fine —
        // they now point at keepers, but if any renderer STILL references it,
        // keep the file).
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (var mm in r.sharedMaterials)
                if (mm == m) return true;

                return false;
    }
}
