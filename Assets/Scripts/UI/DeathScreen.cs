using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;

/// <summary>
/// Full-screen death overlay: dark veil, "YOU DIED", death cause, and a
/// Respawn button (Enter also works). Built procedurally like the other
/// UI panels — no manual scene assembly.
///
/// FLOW: PlayerStats.Die(cause) now calls DeathScreen.Show(cause) instead of
/// an instant reload. Health resets to full on respawn; the scene reloads
/// from its build index (same as KillPlane used to do directly).
///
/// SETUP: add this component ONCE to the Canvas (next to HudManager/PauseMenu
/// siblings). Everything else is automatic.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    public static DeathScreen Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    [Header("Texts")]
    public string titleText = "YOU DIED";
    public string respawnLabel = "Respawn";
    public string hintLost = "Your cherries remain — the Courier remembers you.";

    [Header("Colors")]
    public Color veilColor   = new Color(0f, 0f, 0f, 0.82f);
    public Color titleColor  = new Color(0.78f, 0.12f, 0.12f);
    public Color textColor   = new Color(0.86f, 0.87f, 0.90f);
    public Color buttonColor = new Color(0.30f, 0.10f, 0.10f, 1f);
    public Color buttonHover = new Color(0.45f, 0.14f, 0.14f, 1f);

    [Header("Sizes")]
    [Range(30, 120)] public float titleFontSize = 84f;
    [Range(14, 40)]  public float bodyFontSize  = 22f;
    [Range(14, 40)]  public float buttonFontSize = 24f;
    [Range(30, 90)]  public float buttonHeight = 62f;
    [Range(160, 520)] public float buttonWidth = 340f;

    [Header("Timing")]
    [Tooltip("Fade-in seconds for the veil")]
    [Range(0f, 3f)] public float fadeIn = 1.2f;
    [Tooltip("Slow fade BEFORE death screen — plays as a dark pre-death mood")]
    public bool freezePlayerOnDeath = true;

    [Header("Sounds (optional)")]
    public AudioClip openSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    private GameObject panel;
    private Image veilImage;
    private TextMeshProUGUI causeLabel;
    private bool respawning;

    // ======================================================================
    // LIFECYCLE
    // ======================================================================

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Duplicate (persistent Canvas meeting a fresh scene's Canvas)
            Destroy(this);
            return;
        }
        Instance = this;
        IsOpen = false;
        Build();
        if (panel != null) panel.SetActive(false);
    }

    // ======================================================================
    // PUBLIC API
    // ======================================================================

    public static void Show(string cause)
    {
        if (Instance == null)
        {
            // No death screen in scene (menu scene?) — fall back to old behavior
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }
        Instance.ShowInternal(cause);
    }

    void ShowInternal(string cause)
    {
        if (IsOpen) return;
        if (panel == null) { Build(); }             // recover from a failed Build
        if (panel == null) { SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); return; }
        IsOpen = true;
        respawning = false;

        panel.SetActive(true);
        StartCoroutine(FadeVeil());

        if (causeLabel != null)
            causeLabel.text = cause != null ? $"by {cause}" : "";

        if (openSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISFX(openSound, sfxVolume);

        // Freeze the world so zombies stop chewing the corpse
        if (freezePlayerOnDeath) Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    IEnumerator FadeVeil()
    {
        float t = 0f;
        while (t < fadeIn)
        {
            // timeScale is 0 — use unscaled time for UI animation
            t += Time.unscaledDeltaTime;
            Color c = veilColor;
            c.a = Mathf.Lerp(0f, veilColor.a, t / fadeIn);
            veilImage.color = c;
            yield return null;
        }
        veilImage.color = veilColor;
    }

    public void Respawn()
    {
        if (respawning) return;
        respawning = true;

        Time.timeScale = 1f;
        IsOpen = false;

        if (panel != null) panel.SetActive(false);   // hide BEFORE reload

        var stats = PlayerStats.Instance;
        if (stats != null) stats.RefillHealth();

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ======================================================================
    // INPUT — Enter respawns
    // ======================================================================

    void Update()
    {
        if (!IsOpen) return;
        var kb = Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame) Respawn();
    }

    // ======================================================================
    // UI CONSTRUCTION
    // ======================================================================

    void Build()
    {
        panel = new GameObject("DeathPanel", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        panel.SetActive(false);        // hidden FIRST — later failures can't leak it

        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = Vector2.zero;
        prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero;
        prt.offsetMax = Vector2.zero;

        // ---- Veil ----
        veilImage = panel.AddComponent<Image>();
        veilImage.color = new Color(0, 0, 0, 0);   // faded in by coroutine
        veilImage.raycastTarget = true;             // eat clicks behind death

        // ---- Center column ----
        var stack = new GameObject("Column", typeof(RectTransform));
        stack.transform.SetParent(panel.transform, false);
        var srt = stack.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0.5f, 0.5f);
        srt.anchorMax = new Vector2(0.5f, 0.5f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.anchoredPosition = Vector2.zero;
        srt.sizeDelta = new Vector2(700f, 500f);

        var vlg = stack.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 24f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // ---- Title ----
        var title = MakeText(stack.transform, titleText, titleFontSize, titleColor,
                             FontStyles.Bold, titleFontSize * 1.3f);
        title.alignment = TextAlignmentOptions.Center;

        // ---- Cause ----
        causeLabel = MakeText(stack.transform, "", bodyFontSize, textColor,
                              FontStyles.Italic, bodyFontSize * 1.4f);
        causeLabel.alignment = TextAlignmentOptions.Center;

        // ---- Flavor ----
        var flavor = MakeText(stack.transform, hintLost, bodyFontSize * 0.85f,
                              new Color(0.55f, 0.56f, 0.6f), FontStyles.Normal,
                              bodyFontSize * 1.2f);
        flavor.alignment = TextAlignmentOptions.Center;

        // ---- Respawn button ----
        var btnGo = new GameObject("RespawnButton", typeof(RectTransform));
        btnGo.transform.SetParent(stack.transform, false);

        var blg = btnGo.AddComponent<LayoutElement>();
        blg.preferredHeight = buttonHeight;
        blg.preferredWidth = buttonWidth;

        var btnImg = btnGo.AddComponent<Image>();
        btnImg.color = buttonColor;
        btnImg.raycastTarget = true;

        var btn = btnGo.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;          // multiplied by image color
        colors.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(Respawn);

        // Label lives on its OWN child — putting TMP and Image on the same
        // GameObject is what blew up the build last time.
        var label = MakeText(btnGo.transform, respawnLabel, buttonFontSize,
                             textColor, FontStyles.Bold, buttonHeight);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        // Keyboard hint
        var hint = MakeText(stack.transform, "ENTER", bodyFontSize * 0.7f,
                            new Color(0.55f, 0.56f, 0.6f), FontStyles.Normal, 20f);
        hint.alignment = TextAlignmentOptions.Center;
    }

    TextMeshProUGUI MakeText(Transform parent, string text, float size, Color color,
                             FontStyles style, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = style;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.flexibleWidth = 1f;
        return t;
    }
}
