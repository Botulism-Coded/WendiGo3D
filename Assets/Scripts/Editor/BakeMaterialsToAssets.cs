using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

// BakeMaterialsToAssets
// Place in Assets/Editor/BakeMaterialsToAssets.cs
//
// PURPOSE
//   Builder scripts that use "new Material(...)" create materials that exist
//   only in memory. Scene objects look fine, but prefabs made from them lose
//   the material and render magenta.
//
//   This tool walks the selection, finds every material that is NOT already a
//   saved asset, creates a real .mat asset for it (copying shader, keywords,
//   textures and all properties), and reassigns it. Afterwards the objects are
//   safe to turn into prefabs.
//
// USE
//   1. Build your props in the scene (do NOT close Unity first).
//   2. Select the prop root object.
//   3. Tools > Bake Materials To Assets  ->  press Bake.
//   4. Now drag the objects into the Project window to make prefabs.
public class BakeMaterialsToAssets : EditorWindow
{
    string folder = "Assets/Materials/Baked";

    [MenuItem("Tools/Bake Materials To Assets")]
    static void Open()
    {
        var w = GetWindow<BakeMaterialsToAssets>("Bake Materials");
        w.minSize = new Vector2(380, 260);
        w.Show();
    }

    // One-click bake straight from the menu bar
    [MenuItem("Tools/Bake Materials To Assets (Selected, Quick)")]
    static void QuickBake()
    {
        var w = GetWindow<BakeMaterialsToAssets>("Bake Materials");
        w.folder = "Assets/Materials/Baked";
        w.Bake(false);
    }

    void OnGUI()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Bake In-Memory Materials", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Converts materials that only exist in memory into saved .mat assets, " +
            "so prefabs keep their materials instead of turning magenta.\n\n" +
            "Must be run while the objects are still displaying correctly in the scene.",
            MessageType.Info);

        EditorGUILayout.Space();
        folder = EditorGUILayout.TextField("Output Folder", folder);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Selection", EditorStyles.miniBoldLabel);
        int rendererCount = 0;
        foreach (var go in Selection.gameObjects)
            rendererCount += go.GetComponentsInChildren<Renderer>(true).Length;
        EditorGUILayout.LabelField("Renderers selected: " + rendererCount);

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(rendererCount == 0))
        {
            if (GUILayout.Button("Scan Only (no changes)", GUILayout.Height(26)))
                Bake(true);

            if (GUILayout.Button("Bake Materials", GUILayout.Height(36)))
                Bake(false);
        }
    }

    void Bake(bool scanOnly)
    {
        var roots = Selection.gameObjects;
        if (roots == null || roots.Length == 0)
        {
            Debug.LogWarning("Bake Materials: nothing selected.");
            return;
        }

        if (!scanOnly)
            EnsureFolder(folder);

        var cache = new Dictionary<string, Material>();
        var renderers = new List<Renderer>();
        foreach (var go in roots)
            renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));

        int reused = 0;      // already a saved asset
        int missing = 0;     // null material slot
        int swapped = 0;     // slots repointed to a baked asset
        int created = 0;     // new .mat files written

        foreach (var r in renderers)
        {
            Material[] mats = r.sharedMaterials;
            bool dirty = false;

            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];

                if (src == null)
                {
                    missing++;
                    continue;
                }

                // Already a real asset (includes built-in defaults) - leave it be.
                if (AssetDatabase.Contains(src))
                {
                    reused++;
                    continue;
                }

                string key = MakeKey(src);

                Material baked;
                if (!cache.ContainsKey(key))
                {
                    if (scanOnly)
                    {
                        cache[key] = null;
                        created++;
                    }
                    else
                    {
                        // Copying the source preserves shader, keywords,
                        // textures, tiling and every numeric property.
                        baked = new Material(src);
                        baked.name = "Baked_" + key;

                        string path = AssetDatabase.GenerateUniqueAssetPath(
                            folder + "/" + baked.name + ".mat");
                        AssetDatabase.CreateAsset(baked, path);
                        cache[key] = baked;
                        created++;
                    }
                }

                if (!scanOnly)
                {
                    baked = cache[key];
                    if (baked != null && mats[i] != baked)
                    {
                        mats[i] = baked;
                        dirty = true;
                        swapped++;
                    }
                }
            }

            if (dirty)
            {
                Undo.RecordObject(r, "Bake Materials");
                r.sharedMaterials = mats;
            }
        }

        if (!scanOnly)
            AssetDatabase.SaveAssets();

        string verb = scanOnly ? "would be created" : "created";
        Debug.Log("Bake Materials: " + created + " unique material(s) " + verb
        + ", " + swapped + " slot(s) repointed, "
        + reused + " already-saved material(s) left untouched, "
        + missing + " empty slot(s) skipped.");

        if (!scanOnly && created == 0 && missing == 0 && reused > 0)
        {
            Debug.Log("Bake Materials: everything in the selection is already backed by saved assets. "
            + "Safe to make prefabs.");
        }

        if (missing > 0)
        {
            Debug.LogWarning("Bake Materials: " + missing + " renderer slot(s) have NO material at all. "
            + "Those objects lost their materials already and must be rebuilt from the builder script.");
        }
    }

    // ---------- Key derivation ----------
    // Two objects sharing identical colour/emission/metallic/smoothness end up
    // sharing one baked asset, which keeps the material count sane.
    static string MakeKey(Material m)
    {
        string k = ColorKey(m.color);

        if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION"))
            k += "_E" + ColorKey(m.GetColor("_EmissionColor"));

        if (m.HasProperty("_Metallic"))
            k += "_M" + Mathf.RoundToInt(m.GetFloat("_Metallic") * 100f);

        if (m.HasProperty("_Smoothness"))
            k += "_S" + Mathf.RoundToInt(m.GetFloat("_Smoothness") * 100f);

        return k;
    }

    static string ColorKey(Color c)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f)
        + "-" + Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f)
        + "-" + Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f)
        + "-" + Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f);
    }

    // ---------- Folder ----------
    static void EnsureFolder(string full)
    {
        if (string.IsNullOrEmpty(full)) full = "Assets/Materials/Baked";

        string[] parts = full.Split('/');
        string running = parts[0]; // "Assets"

        for (int i = 1; i < parts.Length; i++)
        {
            string next = running + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(running, parts[i]);
            running = next;
        }
    }
}
