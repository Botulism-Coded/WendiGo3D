using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Jukebox track-picker panel — opened by E on a Jukebox prop, driven entirely
/// by MusicManager's playlist. Generated UI, slider-tunable, boots hidden.
///
/// Keys while open: M or ESC closes. Arrow keys navigate, ENTER plays.
/// Esc respects the shared-menu handshake (PauseMenu.EscHandledFrame).
///
/// Titles are read straight from MusicManager.tracks[i].title, so naming a
/// track in the Inspector is all it takes to label it here.
/// </summary>
[ExecuteAlways]
public class JukeboxUI : MonoBehaviour
{
    public static JukeboxUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [Header("Panel Layout")]
    [Range(360, 1300)] public float panelWidth  = 600f;
    [Range(320, 1100)] public float panelHeight = 640f;
    [Range(0, 60)]     public float panelPadding = 24f;

    [Header("Row Height")]
    [Range(24, 90)] public float rowHeight = 56f;

    [Header("Colors")]
    public Color panelColor  = new Color(0f, 0f, 0f, 0.92f);
    public Color trackColor  = new Color(0.22f, 0.2f, 0.16f);
    public Color trackActive = new Color(0.35f, 0.28f, 0.14f);
    public Color textColor   = new Color(0.92f, 0.87f, 0.78f);
    public Color activeText  = new Color(1f, 0.78f, 0.42f);
    public Color hintColor   = new Color(0.55f, 0.53f, 0.48f);

    [Header("Font Sizes")]
    [Range(20, 70)] public float titleFontSize = 38f;
    [Range(12, 40)] public float rowFontSize   = 20f;
    [Range(10, 24)] public float hintFontSize  = 14f;

    [Header("Transport Buttons")]
    public bool showTransport = true;

    private GameObject panel;
    private readonly System.Collections.Generic.List<(Button btn, TextMeshProUGUI txt)> rows
    = new();
    private int selected;

    // ======================================================================
    //  LIFECYCLE
    // ======================================================================

    void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
            IsOpen = false;
            Rebuild();
            SetVisible(false);
        }
        else if (transform.Find("JukeboxPanel") == null)
        {
            Rebuild();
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

    void Update()
    {
        if (!IsOpen) return;

        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame)
        {
            // Esc handshake — claim the frame so PauseMenu doesn't also react
            PauseMenu.EscHandledFrame = Time.frameCount;
            Close();
            return;
        }

        int count = RowCount();
        if (count == 0) return;

        if (kb.downArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
        {
            selected = (selected + 1) % count;
            Refresh();
        }
        if (kb.upArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
        {
            selected = (selected - 1 + count) % count;
            Refresh();
        }

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            Play(selected);
    }

    int RowCount() => MusicManager.Instance != null ? MusicManager.Instance.TrackCount : 0;

    // ======================================================================
    //  OPEN / CLOSE
    // ======================================================================

    public void Open(Jukebox fromJukebox)
    {
        IsOpen = true;
        Rebuild();          // playlist may have changed since last open
        SetVisible(true);

        // start the cursor on whatever is currently playing
        selected = MusicManager.Instance != null
        ? Mathf.Max(0, MusicManager.Instance.CurrentIndex)
        : 0;
        Refresh();

        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void Close()
    {
        IsOpen = false;
        SetVisible(false);

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }

    void SetVisible(bool v)
    {
        if (panel != null) panel.SetActive(v);
    }

    // ======================================================================
    //  ACTIONS
    // ======================================================================

    void Play(int index)
    {
        if (MusicManager.Instance == null) return;
        selected = index;
        MusicManager.Instance.PlayTrack(index);
        Refresh();
    }

    void Refresh()
    {
        int cur = MusicManager.Instance != null ? MusicManager.Instance.CurrentIndex : -1;

        for (int i = 0; i < rows.Count; i++)
        {
            bool isCurrent  = (i == cur);
            bool isSelected = (i == selected);

            // currently-playing wins the highlight; selection shows as a marker
            rows[i].btn.image.color = isCurrent ? trackActive
            : (isSelected ? new Color(0.28f, 0.25f, 0.2f) : trackColor);

            string marker = isCurrent ? "♪  " : (isSelected ? ">  " : "    ");
            rows[i].txt.text  = marker + TrackTitle(i);
            rows[i].txt.color = isCurrent ? activeText : textColor;
        }
    }

    /// <summary>Reads the real title from MusicManager's playlist.</summary>
    string TrackTitle(int i)
    {
        var mm = MusicManager.Instance;
        if (mm == null || mm.tracks == null || i >= mm.tracks.Length) return "—";
        if (mm.tracks[i] == null) return "—";
        return string.IsNullOrEmpty(mm.tracks[i].title)
        ? $"Track {i + 1}"
        : mm.tracks[i].title;
    }

    // ======================================================================
    //  UI CONSTRUCTION
    // ======================================================================

    [ContextMenu("Rebuild UI")]
    void Rebuild()
    {
        Transform old = transform.Find("JukeboxPanel");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }
        panel = null;
        rows.Clear();

        // ---- root ----
        panel = new GameObject("JukeboxPanel", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        var rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(panelWidth, panelHeight);
        panel.AddComponent<Image>().color = panelColor;

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)panelPadding, (int)panelPadding,
                                        (int)panelPadding, (int)panelPadding);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // ---- title ----
        MakeText(panel.transform, "JUKEBOX", titleFontSize, activeText,
                 FontStyles.Bold, titleFontSize * 1.4f);

        // ---- track list (simple vertical stack; scrolls if it overflows) ----
        var listGO = new GameObject("TrackList", typeof(RectTransform));
        listGO.transform.SetParent(panel.transform, false);
        var listLE = listGO.AddComponent<LayoutElement>();
        listLE.flexibleHeight = 1f;
        listLE.flexibleWidth = 1f;

        var listLayout = listGO.AddComponent<VerticalLayoutGroup>();
        listLayout.spacing = 6f;
        listLayout.childAlignment = TextAnchor.UpperCenter;
        listLayout.childControlWidth = true;
        listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;

        int count = RowCount();
        for (int i = 0; i < count; i++)
        {
            int idx = i;   // closure capture

            var btnGO = new GameObject("Track_" + i, typeof(RectTransform));
            btnGO.transform.SetParent(listGO.transform, false);
            var img = btnGO.AddComponent<Image>();
            img.color = trackColor;

            var ble = btnGO.AddComponent<LayoutElement>();
            ble.preferredHeight = rowHeight;
            ble.flexibleWidth = 1f;

            var btn = btnGO.AddComponent<Button>();
            btn.targetGraphic = img;

            var txt = MakeText(btnGO.transform, TrackTitle(i), rowFontSize,
                               textColor, FontStyles.Normal, rowHeight);
            txt.alignment = TextAlignmentOptions.Left;

            btn.onClick.AddListener(() =>
            {
                selected = idx;
                Play(idx);
            });
            rows.Add((btn, txt));
        }

        if (count == 0)
        {
            MakeText(panel.transform, "No tracks assigned.",
                     rowFontSize, hintColor, FontStyles.Italic, rowHeight);
        }

        // ---- transport row ----
        if (showTransport && count > 0)
        {
            var row = new GameObject("Transport", typeof(RectTransform));
            row.transform.SetParent(panel.transform, false);
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            var rle = row.AddComponent<LayoutElement>();
            rle.preferredHeight = rowHeight;
            rle.flexibleWidth = 1f;

            MakeButton(row.transform, "◀ Prev", () =>
            {
                if (MusicManager.Instance != null) MusicManager.Instance.Previous();
                Refresh();
            });
            MakeButton(row.transform, "Stop", () =>
            {
                if (MusicManager.Instance != null) MusicManager.Instance.Stop();
                Refresh();
            });
            MakeButton(row.transform, "Next ▶", () =>
            {
                if (MusicManager.Instance != null) MusicManager.Instance.Next();
                Refresh();
            });
        }

        // ---- footer ----
        MakeText(panel.transform, "↑↓ select    ENTER play    ESC close",
                 hintFontSize, hintColor, FontStyles.Normal, hintFontSize * 1.5f);

        panel.SetActive(Application.isPlaying ? IsOpen : true);
        if (Application.isPlaying) Refresh();
    }

    Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = trackColor;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = rowHeight;
        le.flexibleWidth = 1f;

        var txt = MakeText(go.transform, label, rowFontSize, textColor,
                           FontStyles.Normal, rowHeight);
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        btn.onClick.AddListener(onClick);
        return btn;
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
        t.alignment = TextAlignmentOptions.Center;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.flexibleWidth = 1f;
        return t;
    }
}
