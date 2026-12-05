#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// Repair pass for the Fantasy Knight materials (v3 — final).
/// v2 recovered normal/metallic/occlusion from surviving legacy slots, but
/// the albedos were unrecoverable, so v3 assigns base maps explicitly by
/// file path. Idempotent: re-running just reconfirms correct slots.
///
/// Menu: Tools > Fix Pink Knight Materials
/// </summary>
public static class KnightMaterialFixer
{
    // material path -> its albedo texture path
    static readonly (string mat, string albedo)[] Assignments =
    {
        ("Assets/Fantasy knight/Materials/Mat_Armor_1.mat",
         "Assets/Fantasy knight/Texture/Armor/T_Armor_Base_color_1.tga"),
        ("Assets/Fantasy knight/Materials/Mat_Armor_2.mat",
         "Assets/Fantasy knight/Texture/Armor/T_Armor_Base_color_2.tga"),
        ("Assets/Fantasy knight/Materials/Mat_Armor_3.mat",
         "Assets/Fantasy knight/Texture/Armor/T_Armor_Base_color_3.tga"),
        ("Assets/Fantasy knight/Materials/Mat_Armor_4.mat",
         "Assets/Fantasy knight/Texture/Armor/T_Armor_Base_color_4.tga"),
        ("Assets/Fantasy knight/Materials/Mat_Hair.mat",
         "Assets/Fantasy knight/Texture/Hair/T_Hair_Alpha.png"),
        // The material Unity auto-extracts from the model FBX — it ships empty
        // (URP/Lit, zero textures = pure white). Give it the armor-1 texture
        // so raw model instances aren't white.
        ("Assets/Fantasy knight/Base mesh/Materials/Mat_Armor.mat",
         "Assets/Fantasy knight/Texture/Armor/T_Armor_Base_color_1.tga"),
    };

    [MenuItem("Tools/Fix Pink Knight Materials")]
    static void FixAll()
    {
        Debug.Log("<< FIXER v4 RUNNING >>  (if you don't see this banner, the editor compiled a stale version)");
        if (Application.isPlaying)
        {
            Debug.LogWarning("You are in PLAY MODE. Exit Play Mode first, then run this again.");
            return;
        }

        int ok = 0;
        foreach (var (matPath, albedoPath) in Assignments)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);

            if (mat == null) { Debug.LogError($"Missing material: {matPath}"); continue; }
            if (tex == null) { Debug.LogError($"Missing texture: {albedoPath}"); continue; }

            mat.SetTexture("_BaseMap", tex);
            mat.EnableKeyword("_NORMALMAP");          // re-assert map keywords
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Cull", 0f);                // two-sided

            EditorUtility.SetDirty(mat);
            ok++;
            Debug.Log($"Finished {mat.name}: albedo={tex.name} OK");
        }

        AssetDatabase.SaveAssets();

        // ---- VERIFY: reload from disk and prove the references survived ----
        int verified = 0;
        foreach (var (matPath, _) in Assignments)
        {
            AssetDatabase.ImportAsset(matPath);                       // force a clean reload
            var reloaded = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var slot = reloaded != null ? reloaded.GetTexture("_BaseMap") : null;
            if (slot != null) { verified++; Debug.Log($"VERIFIED on disk: {reloaded.name} -> {slot.name}"); }
            else              Debug.LogError($"NOT PERSISTED: {matPath} — Base Map still empty after save!");
        }
        Debug.Log($"FIXER v4 done — assigned {ok}/{Assignments.Length}, verified on disk {verified}/{Assignments.Length}. " +
                  "If verified < assigned, the editor failed to persist — restart Unity and run once more.");
    }
}
#endif
