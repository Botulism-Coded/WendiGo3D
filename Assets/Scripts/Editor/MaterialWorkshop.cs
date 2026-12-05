using UnityEngine;
using UnityEditor;

// Material Workshop — an editor window for creating tuned materials
// Place in Assets/Editor/MaterialWorkshop.cs
// Open via: Window > Rendering > Material Workshop
public class MaterialWorkshop : EditorWindow
{
    // ---------- UI State ----------
    Color       baseColor     = new Color(0.45f, 0.38f, 0.28f);
    float       metallic      = 0f;
    float       smoothness    = 0.3f;
    bool        useEmission   = false;
    Color       emissionColor = new Color(1f, 0.65f, 0.25f);
    float       emissionIntensity = 1.5f;
    float       bumpAmount    = 0f;       // fake surface grain via noise texture
    Vector2     tiling        = new Vector2(4f, 4f);
    string      materialName  = "NewMaterial";
    bool        transparent   = false;
    float       alpha         = 1f;
    bool        saveAsAsset   = true;
    bool        autoBump      = true;      // generate subtle noise normal map
    Material    previewMat;
    Texture2D   noiseTex;

    [MenuItem("Window/Rendering/Material Workshop")]
    static void Open()
    {
        var w = GetWindow<MaterialWorkshop>("Material Workshop");
        w.minSize = new Vector2(340, 620);
        w.Show();
    }

    void OnEnable()  => RebuildPreview();
    void OnDisable() { if (previewMat != null) DestroyImmediate(previewMat); }

    void OnGUI()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Material Workshop", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Tune a material, then apply it to your selection or save it as an asset.", MessageType.Info);
        EditorGUILayout.Space();

        // ---------- Presets ----------
        EditorGUILayout.LabelField("Presets", EditorStyles.miniBoldLabel);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Wood Dark"))     Preset(new Color(0.28f,0.25f,0.20f), 0f, 0.25f, false, false);
        if (GUILayout.Button("Wood Med"))      Preset(new Color(0.45f,0.38f,0.28f), 0f, 0.3f,  false, false);
        if (GUILayout.Button("Wood Light"))    Preset(new Color(0.52f,0.49f,0.44f), 0f, 0.3f,  false, false);
        if (GUILayout.Button("Plaster"))       Preset(new Color(0.92f,0.89f,0.82f), 0f, 0.15f, false, false);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Stone"))          Preset(new Color(0.45f,0.44f,0.42f), 0f, 0.2f,  false, false);
        if (GUILayout.Button("Iron"))           Preset(new Color(0.55f,0.57f,0.60f), 0.9f, 0.6f, false, false);
        if (GUILayout.Button("Gold"))           Preset(new Color(0.85f,0.68f,0.25f), 1f, 0.8f,  false, false);
        if (GUILayout.Button("Thatch"))          Preset(new Color(0.42f,0.30f,0.15f), 0f, 0.2f,  false, false);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Window Glow"))    Preset(new Color(0.75f,0.60f,0.35f), 0f, 0.5f, true,  false, new Color(1f,0.65f,0.25f), 2.2f);
        if (GUILayout.Button("Lava"))           Preset(new Color(0.55f,0.15f,0.02f), 0f, 0.6f, true,  false, new Color(1f,0.35f,0.05f), 3.5f);
        if (GUILayout.Button("Foliage"))        Preset(new Color(0.25f,0.45f,0.20f), 0f, 0.1f, false, false);
        if (GUILayout.Button("Glass"))          Preset(new Color(0.85f,0.90f,0.95f), 0f, 0.9f, false, true);
        GUILayout.EndHorizontal();
        EditorGUILayout.Space();

        // ---------- Core properties ----------
        EditorGUILayout.LabelField("Properties", EditorStyles.miniBoldLabel);
        baseColor     = EditorGUILayout.ColorField("Base Color", baseColor);
        metallic      = EditorGUILayout.Slider("Metallic", metallic, 0f, 1f);
        smoothness    = EditorGUILayout.Slider("Smoothness", smoothness, 0f, 1f);

        EditorGUILayout.Space();
        transparent   = EditorGUILayout.Toggle("Transparent", transparent);
        if (transparent)
        {
            alpha = EditorGUILayout.Slider("Alpha", alpha, 0f, 1f);
            autoBump = false;
        }

        // ---------- Emission ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Emission (glow)", EditorStyles.miniBoldLabel);
        useEmission = EditorGUILayout.Toggle("Enabled", useEmission);
        if (useEmission)
        {
            emissionColor     = EditorGUILayout.ColorField("Emission Color", emissionColor);
            emissionIntensity = EditorGUILayout.Slider("Intensity", emissionIntensity, 0f, 8f);
        }

        // ---------- Surface grain ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Surface Grain", EditorStyles.miniBoldLabel);
        autoBump   = EditorGUILayout.Toggle(new GUIContent("Auto Noise Bump", "Generates a subtle noise texture and applies it as a bump map so surfaces don't look perfectly flat."), autoBump);
        if (autoBump)
        {
            bumpAmount = EditorGUILayout.Slider("Bump Strength", bumpAmount, 0f, 1f);
            tiling     = EditorGUILayout.Vector2Field("Texture Tiling", tiling);
        }

        // ---------- Live preview ----------
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.miniBoldLabel);
        RebuildPreview();

        // FIXED: Proper ObjectField signature
        EditorGUI.BeginDisabledGroup(true);
        EditorGUILayout.ObjectField(previewMat, typeof(Material), false);
        EditorGUI.EndDisabledGroup();

        EditorGUILayout.Space();
        EditorGUILayout.Space();

        // ---------- Actions ----------
        EditorGUILayout.LabelField("Save", EditorStyles.miniBoldLabel);
        materialName = EditorGUILayout.TextField("Material Name", materialName);
        saveAsAsset  = EditorGUILayout.Toggle(new GUIContent("Save As Asset", "If on, writes a .mat file to Assets/Materials/. If off, the material only lives on the assigned objects (like the builder scripts)."), saveAsAsset);

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!HasSelection()))
        {
            if (GUILayout.Button("Apply To Selected", GUILayout.Height(32)))
                ApplyToSelected();
        }
        if (GUILayout.Button("Save Material Only", GUILayout.Height(28)))
        {
            var m = FinalizeMaterial();
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Material Workshop", "Saved '" + m.name + "' to Assets/Materials/", "OK");
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Match Selected Material"))
            LoadFromSelection();
    }

    // ---------- Preview ----------
    void RebuildPreview()
    {
        if (previewMat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            previewMat = new Material(shader);
            previewMat.name = "Preview";
        }
        ApplySettings(previewMat);
    }

    // ---------- Apply current settings ----------
    void ApplySettings(Material m)
    {
        m.color = transparent ? WithAlpha(baseColor, alpha) : baseColor;

        if (m.HasProperty("_Metallic"))  m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);

        if (transparent)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            m.SetFloat("_Surface", 0);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            m.SetInt("_ZWrite", 1);
            m.DisableKeyword("_ALPHABLEND_ON");
            m.renderQueue = -1;
        }

        if (useEmission)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor"))
                m.SetColor("_EmissionColor", emissionColor * emissionIntensity);
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        }

        if (autoBump && bumpAmount > 0f)
        {
            Texture2D tex = GetNoiseTexture();
            if (tex != null)
            {
                if (m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", tex);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpAmount);
                }
                if (m.HasProperty("_MainTex"))
                {
                    m.SetTexture("_MainTex", tex); // grayscale noise also reads as grain in albedo
                    m.SetTextureScale("_MainTex", tiling);
                    m.SetTextureOffset("_MainTex", Vector2.zero);
                }
            }
        }
        else
        {
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        }
    }

    // ---------- Noise texture (cached per tiling change is unnecessary; one 128x128) ----------
    Texture2D GetNoiseTexture()
    {
        if (noiseTex != null) return noiseTex;

        int size = 128;
        noiseTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        noiseTex.wrapMode = TextureWrapMode.Repeat;
        noiseTex.filterMode = FilterMode.Bilinear;
        noiseTex.name = "WorkshopNoise";
        var pixels = new Color[size * size];
        // Value-noise: blocky cells blurred by sampling neighbors
        var cell = new float[size, size];
        var rng = new System.Random(12345);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                cell[x, y] = (float)rng.NextDouble();

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // average 4 neighbors to soften
                float v = (cell[x, y]
                + cell[(x + 1) % size, y]
                + cell[x, (y + 1) % size]
                + cell[(x + 1) % size, (y + 1) % size]) * 0.25f;
                var c = new Color(v, v, v, 1f);
                pixels[y * size + x] = c;
            }
        }
        noiseTex.SetPixels(pixels);
        noiseTex.Apply();
        return noiseTex;
    }

    // ---------- Actions ----------
    void ApplyToSelected()
    {
        var m = FinalizeMaterial();
        int count = 0;
        foreach (var go in Selection.gameObjects)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Apply Material");
                r.sharedMaterial = m;
                count++;
            }
        }
        Debug.Log("Material Workshop: '" + m.name + "' applied to " + count + " renderer(s).");
    }

    Material FinalizeMaterial()
    {
        // Build the real material instance from preview state
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        m.name = string.IsNullOrEmpty(materialName) ? "NewMaterial" : materialName;
        ApplySettings(m);

        if (saveAsAsset)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Materials/" + m.name + ".mat");
            AssetDatabase.CreateAsset(m, path);

            // Persist the noise texture so the asset doesn't lose its reference
            if (autoBump && bumpAmount > 0f)
            {
                var tex = Instantiate(GetNoiseTexture());
                tex.name = m.name + "_Noise";
                AssetDatabase.AddObjectToAsset(tex, m);
            }
            AssetDatabase.SaveAssets();
            return m;
        }
        return m;
    }

    void LoadFromSelection()
    {
        if (Selection.gameObjects.Length == 0) return;
        var r = Selection.gameObjects[0].GetComponentInChildren<Renderer>();
        if (r == null || r.sharedMaterial == null) return;
        var m = r.sharedMaterial;

        Undo.RecordObject(this, "Load Material");
        baseColor     = m.color;
        if (m.HasProperty("_Metallic"))  metallic   = m.GetFloat("_Metallic");
        if (m.HasProperty("_Smoothness")) smoothness = m.GetFloat("_Smoothness");
        materialName   = m.name;
        useEmission    = m.IsKeywordEnabled("_EMISSION");
        if (useEmission && m.HasProperty("_EmissionColor"))
        {
            var ec = m.GetColor("_EmissionColor");
            emissionIntensity = Mathf.Max(ec.r, ec.g, ec.b);
            emissionColor = emissionIntensity > 0.001f ? ec / emissionIntensity : Color.white;
        }
        if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null)
        {
            autoBump = true;
            tiling = m.GetTextureScale("_MainTex");
        }
    }

    void Preset(Color c, float met, float sm, bool emi, bool transp, Color? emiCol = null, float emiInt = 1.5f)
    {
        baseColor = c; metallic = met; smoothness = sm;
        useEmission = emi; transparent = transp;
        if (emiCol.HasValue) emissionColor = emiCol.Value;
        emissionIntensity = emiInt;
        if (transp) alpha = 0.5f;
        // Update name hint
        materialName = "Preset";
    }

    bool HasSelection()
    {
        foreach (var go in Selection.gameObjects)
            if (go.GetComponentInChildren<Renderer>(true) != null) return true;
            return false;
    }

    static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }
}
