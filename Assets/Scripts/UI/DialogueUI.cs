using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Bottom-screen dialogue panel: portrait left, speaker name, subtitle line.
/// Any E / SPACE / ENTER / left-click advances one line; ESC closes.
///
/// API:
///   DialogueUI.Instance.Show(sprite, line);
///   DialogueUI.Show(sprite, line, "Crow");   // name shown above the text
///   DialogueUI.Close();
///   static event Action Advance              // fired on each advance press
///   static event Action Closed               // fired on any close (esc or end)
///   DialogueUI.IsOpen                         // for input lockouts
///
/// INPUT RACE GUARDS:
///   InputHandledFrame is stamped on Show() and on every advance, so the same
///   keypress that opened the dialogue can never also advance it — regardless
///   of script execution order.
/// </summary>
[ExecuteAlways]
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    public static event System.Action Advance;
    public static event System.Action Closed;

    /// <summary>Frame on which dialogue consumed an advance/open key.</summary>
    public static int InputHandledFrame = -1;

    [Header("Panel Layout")]
    [Range(500, 1600)] public float panelWidth  = 900f;
    [Range(120, 420)]  public float panelHeight = 230f;
    [Range(0, 60)]     public float panelPadding = 22f;
    [Range(60, 300)]   public float portraitSize = 150f;
    [Range(0, 50)]     public float textGap = 14f;

    [Header("Portrait Fallback (no sprite given)")]
    public Color fallbackPortraitColor = new Color(0.2f, 0.22f, 0.28f);

    [Header("Fonts & Colors")]
    [Range(14, 48)] public float speakerFontSize = 26f;
    [Range(12, 40)] public float lineFontSize    = 21f;
    [Range(10, 24)] public float hintFontSize    = 14f;
    public Color panelColor   = new Color(0f, 0f, 0f, 0.88f);
    public Color speakerColor = new Color(1f, 0.74f, 0.38f);
    public Color lineColor    = new Color(0.92f, 0.93f, 0.95f);
    public Color hintColor    = new Color(0.55f, 0.57f, 0.62f);

    [Header("Sounds (optional)")]
    public AudioClip openSound;
    public AudioClip advanceSound;
    public AudioClip closeSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private GameObject panel;
    private Image portraitImage;
    private GameObject portraitRoot;
    private TextMeshProUGUI speakerLabel;
    private TextMeshProUGUI lineLabel;

    // ======================================================================
    //  LIFECYCLE
    // ======================================================================

    void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
            IsOpen = false;             // ALWAYS boot hidden
            Rebuild();
            SetVisible(false);
        }
        else if (transform.Find("DialoguePanel") == null)
        {
            Rebuild();                  // edit-mode preview
        }
    }

    #if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying) return;

        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) Rebuild();
        };
    }
    #endif

    // ======================================================================
    //  PUBLIC API
    // ======================================================================

    /// <summary>Show one line of dialogue. Speaker name optional.</summary>
    public void Show(Sprite portrait, string line, string speaker = null)
    {
        if (panel == null) return;

        // Swallow the keypress that OPENED this dialogue (input-race guard)
        InputHandledFrame = Time.frameCount;

        IsOpen = true;
        SetVisible(true);

        if (portrait != null)
        {
            portraitRoot.SetActive(true);
            portraitImage.sprite = portrait;
            portraitImage.color = Color.white;
        }
        else
        {
            // no sprite: show a neutral plate so layout doesn't jump around
            portraitRoot.SetActive(true);
            portraitImage.sprite = null;
            portraitImage.color = fallbackPortraitColor;
        }

        speakerLabel.text = string.IsNullOrEmpty(speaker) ? "" : speaker;
        lineLabel.text = line ?? "";

        if (openSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISFX(openSound, sfxVolume);
    }

    /// <summary>Hide the panel. Fires Closed so listeners reset their state.</summary>
    public static void Close()
    {
        if (Instance == null) return;

        IsOpen = false;
        Instance.SetVisible(false);

        if (Instance.closeSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISFX(Instance.closeSound, Instance.sfxVolume);

        Closed?.Invoke();
    }

    // ======================================================================
    //  INPUT
    // ======================================================================

    void Update()
    {
        if (!IsOpen) return;

        var kb = Keyboard.current;
        bool advanceKey = false;

        if (kb != null)
        {
            advanceKey = kb.eKey.wasPressedThisFrame
            || kb.spaceKey.wasPressedThisFrame
            || kb.enterKey.wasPressedThisFrame
            || kb.numpadEnterKey.wasPressedThisFrame;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            advanceKey = true;

        // The key that opened the dialogue must not also advance it
        if (advanceKey && InputHandledFrame == Time.frameCount) return;

        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (advanceKey)
        {
            InputHandledFrame = Time.frameCount;

            if (advanceSound != null && SoundManager.Instance != null)
                SoundManager.Instance.PlayUISFX(advanceSound, sfxVolume);

            Advance?.Invoke();
        }
    }

    void SetVisible(bool v)
    {
        if (panel != null) panel.SetActive(v);
    }

    // ======================================================================
    //  UI CONSTRUCTION
    // ======================================================================

    [ContextMenu("Rebuild UI")]
    void Rebuild()
    {
        Transform old = transform.Find("DialoguePanel");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }
        panel = null;

        // ---- Root panel, anchored bottom-centre ----
        panel = new GameObject("DialoguePanel", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        var rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);      // 40 px off the bottom edge
        rt.sizeDelta = new Vector2(panelWidth, panelHeight);
        panel.AddComponent<Image>().color = panelColor;

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)panelPadding, (int)panelPadding,
                                        (int)(panelPadding * 0.7f), (int)(panelPadding * 0.7f));
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // ---- Content row: portrait left, text stack right ----
        var row = new GameObject("Row", typeof(RectTransform));
        row.transform.SetParent(panel.transform, false);

        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(0, 0, 0, 0);               // RectOffset has no .zero
        h.spacing = panelPadding;
        h.childAlignment = TextAnchor.UpperLeft;
        h.childControlWidth = false;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        var rowLE = row.AddComponent<LayoutElement>();
        rowLE.flexibleWidth = 1f;
        rowLE.minHeight = portraitSize;

        // ---- Portrait ----
        portraitRoot = new GameObject("Portrait", typeof(RectTransform));
        portraitRoot.transform.SetParent(row.transform, false);
        portraitImage = portraitRoot.AddComponent<Image>();
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;
        portraitImage.color = fallbackPortraitColor;

        var pLE = portraitRoot.AddComponent<LayoutElement>();
        pLE.preferredWidth = portraitSize;
        pLE.preferredHeight = portraitSize;
        pLE.flexibleWidth = 0f;

        // ---- Text stack ----
        var textStack = new GameObject("Texts", typeof(RectTransform));
        textStack.transform.SetParent(row.transform, false);

        var v = textStack.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(0, 0, 0, 0);               // RectOffset has no .zero
        v.spacing = 4f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var tsLE = textStack.AddComponent<LayoutElement>();
        tsLE.flexibleWidth = 1f;

        speakerLabel = MakeText(textStack.transform, "", speakerFontSize,
                                speakerColor, FontStyles.Bold, speakerFontSize * 1.3f);
        speakerLabel.alignment = TextAlignmentOptions.Left;

        lineLabel = MakeText(textStack.transform, "", lineFontSize,
                             lineColor, FontStyles.Normal, lineFontSize * 2.6f);
        lineLabel.alignment = TextAlignmentOptions.Left;

        // ---- Hint line ----
        var hint = MakeText(panel.transform, "E  to continue     ESC to end",
                            hintFontSize, hintColor, FontStyles.Normal, hintFontSize * 1.4f);
        hint.alignment = TextAlignmentOptions.Right;

        panel.SetActive(Application.isPlaying ? IsOpen : true);
    }

    TextMeshProUGUI MakeText(Transform parent, string text, float size, Color color,
                             FontStyles style, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.flexibleWidth = 1f;
        return t;
    }
}
