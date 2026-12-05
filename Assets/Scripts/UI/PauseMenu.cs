using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Pause menu — Esc to toggle. Boots hidden, pauses time, frees the cursor.
///
/// FIT TO SCREEN: the panel auto-shrinks (uniform scale, centered) whenever it
/// would exceed the screen, so it always fits ANY aspect ratio or window size.
/// Manual Scene-view edits to PausePanel are discarded on Play — Rebuild()
/// regenerates it from the sliders. That's by design: tune the sliders.
///
/// ESC SHARING: SkillUI also uses Esc. Whichever menu handles Esc stamps
/// PauseMenu.EscHandledFrame, and the other bails out for that frame.
///
/// SETTINGS PERSISTENCE: volume / sensitivity / fullscreen save to PlayerPrefs
/// on close, and load on boot.
/// </summary>
[ExecuteAlways]
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    /// <summary>Frame on which Esc was already consumed by another menu.</summary>
    public static int EscHandledFrame = -1;

    [Header("Panel Layout")]
    [Range(360, 1400)] public float panelWidth  = 660f;
    [Range(400, 1600)] public float panelHeight = 940f;
    [Range(0, 60)]     public float panelPadding = 28f;
    [Range(0, 40)]     public float spacing = 10f;

    [Header("Fit To Screen")]
    [Tooltip("Shrink the whole panel (uniformly, centered) if it would not fit the screen")]
    public bool fitToScreen = true;
    [Range(0, 120)] public float screenMargin = 20f;

    [Header("Row Heights")]
    [Range(20, 80)] public float labelHeight   = 34f;
    [Range(20, 80)] public float sliderHeight  = 34f;
    [Range(20, 80)] public float buttonHeight  = 52f;
    [Range(20, 80)] public float toggleHeight  = 46f;

    [Header("Colors")]
    public Color panelColor   = new Color(0f, 0f, 0f, 0.93f);
    public Color sectionColor = new Color(1f, 0.74f, 0.38f);
    public Color labelColor   = new Color(0.86f, 0.87f, 0.90f);
    public Color buttonColor  = new Color(0.24f, 0.25f, 0.32f);
    public Color accentColor  = new Color(0.53f, 0.39f, 1f);
    public Color trackColor   = new Color(0.16f, 0.17f, 0.21f);
    public Color cherryRed    = new Color(1f, 0.42f, 0.42f);

    [Header("Font Sizes")]
    [Range(20, 80)] public float titleFontSize   = 46f;
    [Range(12, 40)] public float sectionFontSize = 22f;
    [Range(12, 40)] public float labelFontSize   = 19f;
    [Range(12, 40)] public float buttonFontSize  = 21f;
    [Range(12, 40)] public float cherryFontSize  = 27f;

    [Header("Defaults (first run only)")]
    [Range(0f, 1f)] public float defaultVolume = 0.8f;
    public float defaultSensitivity = 0.15f;

    [Header("Cheat Amounts")]
    public int smallCherryCheat = 25;
    public int largeCherryCheat = 250;

    [Header("Sounds (optional)")]
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip clickSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    // ---------------- runtime ----------------
    private GameObject panel;
    private RectTransform panelRt;
    private TextMeshProUGUI cherryLabel;
    private Slider volumeSlider;
    private Slider sensitivitySlider;
    private Slider musicSlider;
    private Toggle fullscreenToggle;

    private const string KEY_VOLUME = "opt_masterVolume";
    private const string KEY_SENS   = "opt_sensitivity";
    private const string KEY_FULL   = "opt_fullscreen";

    // ======================================================================
    //  LIFECYCLE
    // ======================================================================

    void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
            IsOpen = false;                 // ALWAYS boot hidden
            ApplySavedSettings();
            Rebuild();
            Close();                        // normalise timeScale + cursor
        }
        else if (transform.Find("PausePanel") == null)
        {
            Rebuild();                      // edit-mode preview only
        }
    }

    #if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying) return;  // never rebuild mid-play
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) Rebuild();
        };
    }
    #endif

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            // Another menu already claimed Esc this frame — stand down.
            if (EscHandledFrame == Time.frameCount) return;

            // Skill tree is open: Esc is its business, not ours.
            if (SkillUI.IsOpen) return;

            EscHandledFrame = Time.frameCount;
            if (IsOpen) Close();
            else Open();
        }
    }

    // ======================================================================
    //  OPEN / CLOSE
    // ======================================================================

    public void Open()
    {
        IsOpen = true;
        if (panel != null) panel.SetActive(true);

        Time.timeScale = 0f;                       // freeze the world
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        SetPlayerPaused(true);

        PullLiveValues();                          // sync sliders to current state
        FitToScreen();                             // re-fit: window may have resized
        Refresh();

        PlayUI(openSound);
    }

    public void Close()
    {
        IsOpen = false;
        if (panel != null) panel.SetActive(false);

        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        SetPlayerPaused(false);

        SaveSettings();
        PlayUI(closeSound);
    }

    void SetPlayerPaused(bool p)
    {
        // PlayerController.paused already short-circuits Update(), which is what
        // stops mouse-look drifting while the cursor is unlocked.
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.paused = p;
    }

    // ======================================================================
    //  FIT TO SCREEN
    // ======================================================================

    /// <summary>
    /// Uniformly shrink the panel so it fits the current screen, whatever its
    /// size or aspect. Anchored centre, so scaling keeps it centred.
    /// Uses the root canvas pixel rect — safe with any Canvas Scaler settings.
    /// </summary>
    void FitToScreen()
    {
        if (panelRt == null) return;

        panelRt.localScale = Vector3.one;          // measure unscaled

        if (!fitToScreen) return;

        float availW, availH;

        Canvas cv = GetComponentInParent<Canvas>();
        if (cv != null && cv.rootCanvas != null)
        {
            Rect pr = cv.rootCanvas.pixelRect;
            availW = pr.width  - screenMargin * 2f;
            availH = pr.height - screenMargin * 2f;
        }
        else
        {
            availW = Screen.width  - screenMargin * 2f;
            availH = Screen.height - screenMargin * 2f;
        }

        if (availW <= 0f || availH <= 0f) return;

        // Optional safety: if the screen is huge, still scale to fit
        float scale = Mathf.Min(availW / panelWidth, availH / panelHeight);

        if (scale < 1f)
            panelRt.localScale = Vector3.one * scale;
    }

    // Called automatically when the window/game view resizes — keeps the
    // panel fitting even mid-session (window resize, resolution change).
    void OnRectTransformDimensionsChange()
    {
        if (Application.isPlaying && IsOpen) FitToScreen();
    }

    // ======================================================================
    //  SETTINGS
    // ======================================================================

    void ApplySavedSettings()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(KEY_VOLUME, defaultVolume);
        Screen.fullScreen = PlayerPrefs.GetInt(KEY_FULL, Screen.fullScreen ? 1 : 0) == 1;
    }

    void SaveSettings()
    {
        PlayerPrefs.SetFloat(KEY_VOLUME, AudioListener.volume);
        PlayerPrefs.SetFloat(KEY_SENS, sensitivitySlider != null
        ? sensitivitySlider.value : defaultSensitivity);
        PlayerPrefs.SetInt(KEY_FULL, Screen.fullScreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>Re-read live values so the sliders never lie about the current state.</summary>
    void PullLiveValues()
    {
        if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(AudioListener.volume);

        var pc = FindFirstObjectByType<PlayerController>();
        float sens = PlayerPrefs.GetFloat(KEY_SENS, defaultSensitivity);
        if (pc != null) { pc.mouseSensitivity = sens; }
        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(sens);

        if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);

        if (musicSlider != null && MusicManager.Instance != null)
            musicSlider.SetValueWithoutNotify(MusicManager.Instance.musicVolume);
    }

    void OnVolumeChanged(float v)
    {
        AudioListener.volume = v;      // global — works without an AudioMixer
    }

    void OnSensitivityChanged(float v)
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null) pc.mouseSensitivity = v;
    }

    void OnFullscreenChanged(bool fs)
    {
        Screen.fullScreen = fs;
    }

    // ======================================================================
    //  CHEATS
    // ======================================================================

    void CheatAddCherries(int amount)
    {
        if (PlayerStats.Instance != null)
            PlayerStats.Instance.AddCherry(amount);

        Refresh();
        PlayUI(clickSound);
    }

    // ======================================================================
    //  MUSIC
    // ======================================================================

    void OnMusicVolumeChanged(float v)
    {
        if (MusicManager.Instance != null) MusicManager.Instance.SetVolume(v);
    }

    void MusicToggle()
    {
        if (MusicManager.Instance != null) MusicManager.Instance.TogglePlay();
    }

    void MusicSkip()
    {
        if (MusicManager.Instance != null) MusicManager.Instance.Next();
    }

    void MusicRewind()
    {
        if (MusicManager.Instance != null) MusicManager.Instance.Previous();
    }

    void CheatRestartLevel()
    {
        Time.timeScale = 1f;           // never reload while frozen
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void CheatQuit()
    {
        Time.timeScale = 1f;
        #if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
        #else
        Application.Quit();
        #endif
    }

    // ======================================================================
    //  REFRESH
    // ======================================================================

    void Refresh()
    {
        if (cherryLabel != null)
        {
            cherryLabel.text = PlayerStats.Instance != null
            ? $"Cherries: {PlayerStats.Instance.cherries}"
            : "Cherries: 0";
        }
    }

    void PlayUI(AudioClip clip)
    {
        if (clip != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISFX(clip, sfxVolume);
    }

    // ======================================================================
    //  UI CONSTRUCTION
    // ======================================================================

    [ContextMenu("Rebuild UI")]
    void Rebuild()
    {
        Transform old = transform.Find("PausePanel");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }
        panel = null;

        // ---- Root panel ----
        panel = new GameObject("PausePanel", typeof(RectTransform));
        panel.transform.SetParent(transform, false);
        var rt = panel.GetComponent<RectTransform>();
        panelRt = rt;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(panelWidth, panelHeight);
        panel.AddComponent<Image>().color = panelColor;

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset((int)panelPadding, (int)panelPadding,
                                        (int)panelPadding, (int)panelPadding);
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // ---- Title ----
        MakeLabel(panel.transform, "PAUSED", titleFontSize, Color.white,
                  FontStyles.Bold, titleFontSize * 1.5f);

        // ---- Live cherry count ----
        cherryLabel = MakeLabel(panel.transform, "Cherries: 0", cherryFontSize, cherryRed,
                                FontStyles.Bold, cherryFontSize * 1.4f);

        // ---- VOLUME ----
        MakeSection(panel.transform, "VOLUME");
        volumeSlider = MakeSlider(panel.transform, "Master Volume", 0f, 1f,
                                  AudioListener.volume, OnVolumeChanged);

        // ---- CONTROLS ----
        MakeSection(panel.transform, "CONTROLS");
        sensitivitySlider = MakeSlider(panel.transform, "Mouse Sensitivity", 0.02f, 0.6f,
                                       PlayerPrefs.GetFloat(KEY_SENS, defaultSensitivity),
                                       OnSensitivityChanged);
        fullscreenToggle = MakeToggle(panel.transform, "Fullscreen",
                                      Screen.fullScreen, OnFullscreenChanged);

        // ---- MUSIC ----
        MakeSection(panel.transform, "MUSIC");
        // 'opt_musicVolume' mirrors MusicManager's private PlayerPrefs key.
        musicSlider = MakeSlider(panel.transform, "Music Volume", 0f, 1f,
                                 PlayerPrefs.GetFloat("opt_musicVolume", 0.6f),
                                 OnMusicVolumeChanged);

        var musicRow = MakeRow(panel.transform, buttonHeight);
        MakeButton(musicRow, "Prev", MusicRewind, buttonFontSize);
        MakeButton(musicRow, "Play / Pause", MusicToggle, buttonFontSize);
        MakeButton(musicRow, "Next", MusicSkip, buttonFontSize);

        // ---- CHEATS ----
        MakeSection(panel.transform, "CHEATS");

        var cheatRow = MakeRow(panel.transform, buttonHeight);
        MakeButton(cheatRow, $"+{smallCherryCheat} Cherries",
                   () => CheatAddCherries(smallCherryCheat), buttonFontSize);
        MakeButton(cheatRow, $"+{largeCherryCheat} Cherries",
                   () => CheatAddCherries(largeCherryCheat), buttonFontSize);

        // ("Unlock All Skills" removed — leveling stays earned, not granted)

        // ---- SYSTEM ----
        MakeSection(panel.transform, "SYSTEM");

        MakeButton(panel.transform, "Resume", Close, buttonFontSize);

        var sysRow = MakeRow(panel.transform, buttonHeight);
        MakeButton(sysRow, "Restart Level", CheatRestartLevel, buttonFontSize);
        MakeButton(sysRow, "Quit Game", CheatQuit, buttonFontSize);

        // ---- Apply visibility + fit after rebuild ----
        FitToScreen();
        panel.SetActive(Application.isPlaying ? IsOpen : true);
        Refresh();
    }

    // ---------------- builders ----------------

    TextMeshProUGUI MakeLabel(Transform parent, string text, float size, Color color,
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

    void MakeSection(Transform parent, string text)
    {
        var t = MakeLabel(parent, text, sectionFontSize, sectionColor,
                          FontStyles.Bold, sectionFontSize * 1.8f);
        t.alignment = TextAlignmentOptions.Left;
    }

    RectTransform MakeRow(Transform parent, float height)
    {
        var go = new GameObject("Row", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.flexibleWidth = 1f;

        return go.GetComponent<RectTransform>();
    }

    Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick,
                      float fontSize)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<Image>().color = buttonColor;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = buttonHeight;
        le.flexibleWidth = 1f;

        var txt = MakeLabel(go.transform, label, fontSize, Color.white,
                            FontStyles.Normal, buttonHeight);
        var txtRt = txt.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        btn.onClick.AddListener(() => { PlayUI(clickSound); onClick?.Invoke(); });
        return btn;
    }

    Slider MakeSlider(Transform parent, string label, float min, float max, float value,
                      UnityEngine.Events.UnityAction<float> onChange)
    {
        // caption above the slider
        var cap = MakeLabel(parent, label, labelFontSize, labelColor,
                            FontStyles.Normal, labelHeight);
        cap.alignment = TextAlignmentOptions.Left;

        // --- slider root ---
        var go = new GameObject("Slider_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = sliderHeight;
        le.flexibleWidth = 1f;

        var slider = go.AddComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.value = value;

        // background track
        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(go.transform, false);
        var bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0f, 0.3f);
        bgRt.anchorMax = new Vector2(1f, 0.7f);
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = trackColor;

        // fill area + fill
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        var faRt = fillArea.GetComponent<RectTransform>();
        faRt.anchorMin = new Vector2(0f, 0.3f);
        faRt.anchorMax = new Vector2(1f, 0.7f);
        faRt.offsetMin = new Vector2(8f, 0f);
        faRt.offsetMax = new Vector2(-8f, 0f);

        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(fillArea.transform, false);
        var fRt = fill.GetComponent<RectTransform>();
        fRt.anchorMin = Vector2.zero;
        fRt.anchorMax = Vector2.one;
        fRt.offsetMin = Vector2.zero;
        fRt.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = accentColor;

        // handle slide area + handle
        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(go.transform, false);
        var haRt = handleArea.GetComponent<RectTransform>();
        haRt.anchorMin = Vector2.zero;
        haRt.anchorMax = Vector2.one;
        haRt.offsetMin = new Vector2(12f, 0f);
        haRt.offsetMax = new Vector2(-12f, 0f);

        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(handleArea.transform, false);
        var hRt = handle.GetComponent<RectTransform>();
        hRt.sizeDelta = new Vector2(22f, 0f);
        handle.GetComponent<Image>().color = accentColor;

        slider.fillRect = fRt;
        slider.handleRect = hRt;
        slider.targetGraphic = handle.GetComponent<Image>();

        slider.onValueChanged.AddListener(onChange);
        return slider;
    }

    Toggle MakeToggle(Transform parent, string label, bool value,
                      UnityEngine.Events.UnityAction<bool> onChange)
    {
        var go = new GameObject("Toggle_" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = toggleHeight;
        le.flexibleWidth = 1f;

        var toggle = go.AddComponent<Toggle>();

        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = false;
        h.childControlHeight = false;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        // box
        var box = new GameObject("Background", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(go.transform, false);
        var boxRt = box.GetComponent<RectTransform>();
        boxRt.sizeDelta = new Vector2(toggleHeight * 0.6f, toggleHeight * 0.6f);
        box.GetComponent<Image>().color = trackColor;

        // checkmark
        var check = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
        check.transform.SetParent(box.transform, false);
        var chRt = check.GetComponent<RectTransform>();
        chRt.anchorMin = new Vector2(0.18f, 0.18f);
        chRt.anchorMax = new Vector2(0.82f, 0.82f);
        chRt.offsetMin = Vector2.zero;
        chRt.offsetMax = Vector2.zero;
        check.GetComponent<Image>().color = accentColor;

        // label
        var txt = MakeLabel(go.transform, label, labelFontSize, labelColor,
                            FontStyles.Normal, toggleHeight);
        txt.alignment = TextAlignmentOptions.Left;
        var txtLe = txt.GetComponent<LayoutElement>();
        txtLe.preferredWidth = panelWidth - panelPadding * 2f - toggleHeight;

        toggle.targetGraphic = box.GetComponent<Image>();
        toggle.graphic = check.GetComponent<Image>();
        toggle.isOn = value;
        toggle.onValueChanged.AddListener(onChange);

        return toggle;
    }
}
