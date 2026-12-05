using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Skill tree UI — boots hidden, TAB toggles open/close, ESC closes.
///
/// CURSOR: unlocks the cursor when opened (so UI clicks work), re-locks on close.
/// ESC SHARING: PauseMenu also listens for Esc. We stamp EscHandledFrame so only
/// one of the two acts per frame, and we bail if the pause menu is open.
/// </summary>
[ExecuteAlways]
public class SkillUI : MonoBehaviour
{
    public static SkillUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [Header("References")]
    public PlayerStats stats;

    [Header("Panel Size")]
    [Range(400, 1600)] public float panelWidth = 900f;
    [Range(300, 1200)] public float panelHeight = 650f;
    [Range(0, 60)]     public float panelPadding = 30f;

    [Header("Cards")]
    [Range(200, 700)] public float cardWidth = 350f;
    [Range(100, 300)] public float cardHeight = 170f;
    [Range(0, 50)]    public float gridSpacing = 20f;
    [Range(1, 4)]     public int   columns = 2;

    [Header("Colors")]
    public Color panelColor = new Color(0f, 0f, 0f, 0.85f);
    public Color cardColor  = new Color(0.25f, 0.25f, 0.3f);
    public Color cherryRed  = new Color(1f, 0.4f, 0.4f);

    [Header("Font Sizes")]
    [Range(20, 80)] public float titleFontSize     = 48f;
    [Range(16, 60)] public float cherryFontSize    = 32f;
    [Range(12, 40)] public float skillNameFontSize = 24f;
    [Range(10, 30)] public float skillDescFontSize = 17f;

    private GameObject panel;
    private TextMeshProUGUI cherryLabel;
    private readonly Dictionary<SkillId, SkillRow> rows = new();

    class SkillRow { public Button button; public TextMeshProUGUI label; }

    void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
            IsOpen = false;        // ALWAYS boot hidden
            Rebuild();
            Close();
        }
        else if (transform.Find("SkillPanel") == null)
        {
            Rebuild();             // edit-mode preview only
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

    [ContextMenu("Rebuild UI")]
    void Rebuild()
    {
        Transform old = transform.Find("SkillPanel");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }
        panel = null;
        rows.Clear();

        // ---- Root panel ----
        panel = new GameObject("SkillPanel", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        var rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(panelWidth, panelHeight);
        panel.AddComponent<Image>().color = panelColor;

        var panelLayout = panel.AddComponent<VerticalLayoutGroup>();
        panelLayout.padding = new RectOffset((int)panelPadding, (int)panelPadding,
                                             (int)(panelPadding * 0.66f), (int)panelPadding);
        panelLayout.spacing = panelPadding * 0.5f;
        panelLayout.childAlignment = TextAnchor.UpperCenter;

        // ---- Title ----
        MakeText(panel.transform, "SKILL TREE", titleFontSize, FontStyles.Bold);

        // ---- Cherry count ----
        cherryLabel = MakeText(panel.transform, "", cherryFontSize);
        cherryLabel.color = cherryRed;

        // ---- Grid ----
        var gridGO = new GameObject("SkillGrid", typeof(RectTransform));
        gridGO.transform.SetParent(panel.transform, false);

        var grid = gridGO.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(cardWidth, cardHeight);
        grid.spacing = new Vector2(gridSpacing, gridSpacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        grid.childAlignment = TextAnchor.MiddleCenter;

        // ---- Cards ----
        foreach (var kvp in SkillCatalog.All)
        {
            var btnGO = new GameObject("Card_" + kvp.Key, typeof(RectTransform));
            btnGO.transform.SetParent(gridGO.transform, false);
            btnGO.AddComponent<Image>().color = cardColor;
            var btn = btnGO.AddComponent<Button>();

            var inner = btnGO.AddComponent<VerticalLayoutGroup>();
            inner.padding = new RectOffset(12, 12, 10, 10);
            inner.spacing = 6;
            inner.childAlignment = TextAnchor.UpperLeft;

            var label = MakeText(btnGO.transform, "", skillNameFontSize, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Left;

            var desc = MakeText(btnGO.transform, kvp.Value.desc, skillDescFontSize);
            desc.alignment = TextAlignmentOptions.Left;
            desc.color = Color.gray;

            btn.onClick.AddListener(() => OnBuy(kvp.Key));
            rows[kvp.Key] = new SkillRow { button = btn, label = label };
        }

        // ---- Apply current state after rebuild ----
        panel.SetActive(Application.isPlaying ? IsOpen : true);

        Refresh();
    }

    private TextMeshProUGUI MakeText(Transform parent, string text, float size,
                                     FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;

        var le = go.AddComponent<LayoutElement>();
        le.flexibleWidth = 1f;
        le.preferredHeight = size * 1.6f;
        return t;
    }

    void OnBuy(SkillId id)
    {
        if (SkillManager.Instance != null && SkillManager.Instance.TryUnlock(id))
            Refresh();
    }

    void Refresh()
    {
        if (cherryLabel != null)
            cherryLabel.text = stats != null ? $"Cherries: {stats.cherries}" : "Cherries: 0";

        foreach (var kvp in rows)
        {
            var info = SkillCatalog.All[kvp.Key];
            var owned = SkillManager.Instance != null && SkillManager.Instance.HasSkill(kvp.Key);
            var affordable = SkillManager.Instance != null && SkillManager.Instance.CanAfford(kvp.Key);

            kvp.Value.label.text = owned
            ? $"<color=green>{info.name}</color>\n<size={skillDescFontSize}>OWNED</size>"
            : $"{info.name}\n<size={skillDescFontSize}>({info.cost} cherries)</size>";

            kvp.Value.button.interactable = !owned && affordable;
        }
    }

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;

        if (kb.tabKey.wasPressedThisFrame)
        {
            // Don't stack menus — if the pause menu is up, ignore Tab.
            if (PauseMenu.IsOpen) return;

            if (IsOpen) Close();
            else Open();
        }

        if (IsOpen && kb.escapeKey.wasPressedThisFrame)
        {
            // Claim Esc for this frame so PauseMenu doesn't also react.
            PauseMenu.EscHandledFrame = Time.frameCount;
            Close();
        }
    }

    /// <summary>Opens the skill tree — unlocks cursor so UI clicks work.</summary>
    void Open()
    {
        IsOpen = true;
        panel.SetActive(true);
        Refresh();

        // --- CURSOR FIX: unlock for UI interaction ---
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    /// <summary>Closes the skill tree — re-locks cursor for first-person control.</summary>
    void Close()
    {
        IsOpen = false;
        panel.SetActive(false);

        // --- CURSOR FIX: re-lock for FPS ---
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
    }
}
