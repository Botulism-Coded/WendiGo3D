using UnityEngine;

/// <summary>
/// A framed talking picture — NPC-without-a-model. Drag ANY sprite into the
/// portrait slot; the frame auto-fits to the sprite's aspect ratio (re-fit
/// happens live in edit mode via OnValidate, and on Start in play mode).
///
/// ANIMATION: optionally supply a 'frames' array for a flipbook portrait
/// (blinking crow, slow head turn). Export a GIF to individual PNGs, import
/// them as Sprites, drop them in order. All frames should share dimensions —
/// the frame is sized from frames[0].
///
/// MATERIALS: never touches renderer.material, so the "Instantiating material
/// due to calling renderer.material during edit mode" leak warnings are gone.
/// One cached runtime material tints all four border cubes; in edit mode with
/// no material assigned the frame simply renders Unity-default gray.
///
/// Press E to examine: shows the portrait + subtitle in DialogueUI and plays
/// the matching voice clip. Each subsequent E (DialogueUI.Advance) plays the
/// next line until the list runs out and the dialogue closes.
///
/// INPUT RACE: DialogueUI swallows the E that opened the dialogue, so this
/// script only reacts to the *next* E press — no double-trigger skipping.
///
/// ESC handling: if the player ESC-closes the dialogue mid-conversation, the
/// Closed event resets our talking state so the picture isn't stuck mid-line.
///
/// GEOMETRY: generated entirely by code. Border cubes + a SpriteRenderer child.
/// No colliders on generated children — the root holds the one BoxCollider.
/// </summary>
public class PictureFrame : Interactable
{
    [System.Serializable]
    public class PictureLine
    {
        [TextArea(2, 4)] public string subtitle = "...";
        public AudioClip voice;
    }

    [Header("The Picture")]
    [Tooltip("Any sprite — the frame re-fits to its aspect ratio automatically")]
    public Sprite portrait;

    [Header("Animation (optional)")]
    [Tooltip("Leave EMPTY for a still portrait. Otherwise: flipbook frames played " +
    "in order and looped. All frames should share pixel dimensions.")]
    public Sprite[] frames;
    [Tooltip("Flipbook playback speed. 6–8 reads well at portrait scale.")]
    [Range(1f, 24f)] public float frameRate = 6f;
    [Tooltip("ON = portrait always animates. OFF = only while the dialogue is open.")]
    public bool animateAlways = true;

    [Header("Frame Sizing")]
    [Tooltip("World-units for the picture's LONGEST side")]
    [Range(0.5f, 6f)] public float maxSize = 1.6f;
    [Tooltip("Border thickness in world units")]
    [Range(0.03f, 0.4f)] public float borderThickness = 0.1f;
    [Tooltip("How far the border sticks out in front of the wall")]
    [Range(0f, 0.3f)] public float borderDepth = 0.06f;

    [Header("Materials")]
    [Tooltip("Wood/gold frame material. Leave null for default gray in the editor.")]
    public Material frameMaterial;
    public Color frameTint = new Color(0.45f, 0.3f, 0.15f);

    [Header("Dialogue")]
    public string speakerName = "Crow";
    public PictureLine[] lines;
    [Range(0f, 1f)] public float voiceVolume = 0.9f;

    [Header("Interaction")]
    public float colliderPadding = 0.15f;

    // ---- runtime ----
    private int currentIndex;          // dialogue line index
    private bool talking;
    private SpriteRenderer picRenderer;
    private int frameIndex;            // flipbook frame index
    private float frameTimer;
    private Material runtimeMat;

    public override string InteractionPrompt => talking ? "Listen" : $"Examine {speakerName}";

    /// <summary>The sprite that defines the frame's dimensions.</summary>
    private Sprite SourceSprite =>
    (frames != null && frames.Length > 0) ? frames[0] : portrait;

    /// <summary>The sprite currently shown (advances if a frame list is supplied).
    /// Protected: subclasses (CrowRadio) announce through DialogueUI with it.</summary>
    protected Sprite CurrentFrame
    {
        get
        {
            if (frames == null || frames.Length == 0) return portrait;
            return frames[Mathf.Clamp(frameIndex, 0, frames.Length - 1)];
        }
    }

    void Start()
    {
        Fit();
    }

    // ==================================================================
    //  FLIPBOOK
    // ==================================================================

    void Update()
    {
        if (picRenderer == null) return;
        if (frames == null || frames.Length < 2) return;
        if (!animateAlways && !talking) return;

        frameTimer += Time.deltaTime;
        if (frameTimer < 1f / Mathf.Max(frameRate, 0.01f)) return;

        frameTimer = 0f;
        frameIndex = (frameIndex + 1) % frames.Length;
        picRenderer.sprite = CurrentFrame;
    }

    // ==================================================================
    //  EDIT-MODE REBUILD  (only when something geometric actually changed)
    // ==================================================================

    #if UNITY_EDITOR
    private Sprite _vPortrait;
    private Sprite[] _vFrames;
    private int _vFrameCount = -1;
    private float _vMaxSize, _vBorder, _vDepth, _vPad;
    private Material _vMat;

    void OnValidate()
    {
        if (Application.isPlaying) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;

            // Tweaking voiceVolume, frameRate or a dialogue line must NOT tear
            // the frame down — only re-fit when the picture or its dimensions moved.
            bool changed =
            _vPortrait != portrait ||
            _vFrames != frames ||
            _vFrameCount != (frames != null ? frames.Length : 0) ||
            !Mathf.Approximately(_vMaxSize, maxSize) ||
            !Mathf.Approximately(_vBorder, borderThickness) ||
            !Mathf.Approximately(_vDepth, borderDepth) ||
            !Mathf.Approximately(_vPad, colliderPadding) ||
            _vMat != frameMaterial;

            if (!changed) return;

            _vPortrait = portrait;
            _vFrames = frames;
            _vFrameCount = frames != null ? frames.Length : 0;
            _vMaxSize = maxSize;
            _vBorder = borderThickness;
            _vDepth = borderDepth;
            _vPad = colliderPadding;
            _vMat = frameMaterial;

            Fit();
        };
    }
    #endif

    // ==================================================================
    //  AUTO-FITTING FRAME GEOMETRY
    // ==================================================================

    [ContextMenu("Rebuild Frame")]
    void Fit()
    {
        // clear previous generated children
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (!child.name.StartsWith("PF_")) continue;

            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }

        picRenderer = null;
        frameIndex = 0;
        frameTimer = 0f;

        Sprite source = SourceSprite;
        if (source == null) return;

        // --- picture plane (SpriteRenderer keeps aspect automatically) ---
        var picGO = new GameObject("PF_Picture");
        picGO.transform.SetParent(transform, false);
        picGO.transform.localPosition = Vector3.zero;

        var sr = picGO.AddComponent<SpriteRenderer>();
        sr.sprite = source;
        picRenderer = sr;

        // uniform scale so the LONGEST side equals maxSize — aspect preserved
        Vector2 size = source.bounds.size;      // world units at scale 1
        float longest = Mathf.Max(size.x, size.y);
        float scale = maxSize / Mathf.Max(longest, 0.0001f);
        picGO.transform.localScale = Vector3.one * scale;

        float w = size.x * scale;
        float h = size.y * scale;
        float t = borderThickness;
        float z = borderDepth * 0.5f;

        // One material object shared by all four cubes.
        Material mat = ResolveFrameMaterial();

        // --- border: four cubes hugging the picture's actual edges ---
        MakeBorderCube("PF_Border_Top",
                       new Vector3(0f,  h / 2f + t / 2f, z), new Vector3(w + t * 2f, t, borderDepth), mat);
        MakeBorderCube("PF_Border_Bottom",
                       new Vector3(0f, -h / 2f - t / 2f, z), new Vector3(w + t * 2f, t, borderDepth), mat);
        MakeBorderCube("PF_Border_Left",
                       new Vector3(-w / 2f - t / 2f, 0f, z), new Vector3(t, h, borderDepth), mat);
        MakeBorderCube("PF_Border_Right",
                       new Vector3( w / 2f + t / 2f, 0f, z), new Vector3(t, h, borderDepth), mat);

        // --- one root collider covering picture + border ---
        BoxCollider col = GetComponent<BoxCollider>();
        if (col == null) col = gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0f, z);
        col.size = new Vector3(w + t * 2f + colliderPadding,
                               h + t * 2f + colliderPadding,
                               borderDepth + 0.1f);
        col.isTrigger = false;      // solid — pictures are wall furniture
    }

    void MakeBorderCube(string objName, Vector3 localPos, Vector3 localScale, Material mat)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = objName;
        cube.transform.SetParent(transform, false);
        cube.transform.localPosition = localPos;
        cube.transform.localScale = localScale;

        // render-only: the root collider does the blocking
        Collider c = cube.GetComponent<Collider>();
        if (c != null)
        {
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }

        // sharedMaterial ONLY. Reading or writing renderer.material is what
        // produced the "Instantiating material during edit mode" leak warnings.
        var r = cube.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
    }

    /// <summary>
    /// Returns the border material. An assigned material wins. Otherwise a single
    /// cached runtime material supplies the tint. In edit mode with nothing
    /// assigned we return null and the cubes stay Unity-default gray — critically,
    /// nothing is instantiated, so no leak warnings.
    /// </summary>
    Material ResolveFrameMaterial()
    {
        if (frameMaterial != null) return frameMaterial;
        if (!Application.isPlaying) return null;

        if (runtimeMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh == null) return null;

            runtimeMat = new Material(sh);
            runtimeMat.name = "PF_FrameTint (runtime)";
        }

        runtimeMat.color = frameTint;
        return runtimeMat;
    }

    // ==================================================================
    //  DIALOGUE SEQUENCE
    // ==================================================================

    public override void OnInteract(GameObject interactor)
    {
        if (lines == null || lines.Length == 0) return;

        if (talking)
        {
            // pressing E mid-conversation nudges the dialogue onward
            AdvanceLine();
            return;
        }

        talking = true;
        currentIndex = 0;
        frameTimer = 0f;
        ShowLine(currentIndex);
    }

    void OnEnable()
    {
        DialogueUI.Advance += AdvanceLine;
        DialogueUI.Closed  += OnDialogueClosed;
    }

    void OnDisable()
    {
        DialogueUI.Advance -= AdvanceLine;
        DialogueUI.Closed  -= OnDialogueClosed;
    }

    /// <summary>ESC-closed mid-conversation: reset cleanly instead of sticking.</summary>
    void OnDialogueClosed()
    {
        talking = false;
    }

    void AdvanceLine()
    {
        if (!talking) return;

        currentIndex++;
        if (currentIndex >= lines.Length)
        {
            talking = false;
            DialogueUI.Close();
            return;
        }

        ShowLine(currentIndex);
    }

    void ShowLine(int index)
    {
        if (index < 0 || index >= lines.Length) return;
        var line = lines[index];

        if (DialogueUI.Instance != null)
            DialogueUI.Instance.Show(CurrentFrame, line.subtitle, speakerName);
        else
            Debug.Log($"[{speakerName}] {line.subtitle}");   // fallback until panel exists

            if (line.voice != null && SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(line.voice, transform.position, voiceVolume);
    }

    void OnDestroy()
    {
        if (runtimeMat != null && Application.isPlaying) Destroy(runtimeMat);
    }
}
