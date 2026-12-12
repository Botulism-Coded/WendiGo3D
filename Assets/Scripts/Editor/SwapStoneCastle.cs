#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// Bulk material swap: replaces every renderer in the OPEN SCENE that uses
/// "StoneCastle" with a chosen stone material.
///
/// Menu: Tools > Swap StoneCastle Material
/// Before running: select the new stone material's .mat in the Project
/// window (e.g. one of the Sinister_Heart URP stone materials), then run
/// the menu item. Editor-only; changes are undoable (Ctrl+Z) until you save.
/// </summary>
public static class SwapStoneCastle
{
    const string OldMaterialName = "StoneCastle";

    [MenuItem("Tools/Swap StoneCastle Material")]
    static void Swap()
    {
        // The material to swap TO = whatever the user currently has selected.
        var target = Selection.activeObject as Material;
        if (target == null)
        {
            Debug.LogError("Select the new stone material in the Project window " +
                           "FIRST, then run Tools > Swap StoneCastle Material.");
            return;
        }

        // The old material is found by name anywhere in the project.
        var oldGuids = AssetDatabase.FindAssets("StoneCastle t:Material");
        Material old = null;
        foreach (var g in oldGuids)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m != null && m.name == OldMaterialName) { old = m; break; }
        }
        if (old == null)
        {
            Debug.LogError($"No material named '{OldMaterialName}' found in the project.");
            return;
        }

        int swapped = 0, objects = 0;
        foreach (var rend in Object.FindObjectsByType<Renderer>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool touched = false;
            var mats = rend.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == old)
                {
                    mats[i] = target;
                    swapped++;
                    touched = true;
                }
            }
            if (touched)
            {
                Undo.RecordObject(rend, "Swap StoneCastle Material");
                rend.sharedMaterials = mats;
                EditorUtility.SetDirty(rend);
                objects++;
            }
        }

        Debug.Log($"Swapped {swapped} material slot(s) on {objects} object(s) " +
                  $"from '{old.name}' to '{target.name}'. " +
                  "Ctrl+Z to undo. Save the scene to keep it.");
    }
}
#endif
