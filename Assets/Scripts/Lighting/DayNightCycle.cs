using UnityEngine;

// DayNightCycle — runtime sun rotation, ambient tint, fog, and shadow transitions.
// Drop onto an empty GameObject called "DayNightController".
//
// Setup:
//   GameObject > Effects > Add Day Night Cycle
//   Then assign your Directional Light to "Sun Light" (auto-finds one if left empty).
//
// Everything is tunable in the Inspector while playing, so you can dial in
// the mood and then copy the values back out of Play Mode.
public class DayNightCycle : MonoBehaviour
{
    // ---------- Cycle ----------
    [Header("Cycle Duration")]
    [Tooltip("Real-time seconds for one full 24-hour cycle.")]
    [Range(20f, 900f)] public float cycleDuration = 240f;

    [Tooltip("Current time of day. 0 = midnight, 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.")]
    [Range(0f, 1f)] public float timeOfDay = 0.3f;

    [Header("Playback")]
    public bool animate = true;
    [Tooltip("Multiplier on cycle speed. Negative reverses time.")]
    [Range(-4f, 4f)] public float timeScale = 1f;

    // ---------- Sun ----------
    [Header("Sun")]
    public Light sunLight;
    [Tooltip("Yaw of the sun's orbit path.")]
    [Range(0f, 360f)] public float sunYaw = 170f;
    [Tooltip("Tilt of the orbit plane. Lower = sun passes closer to overhead.")]
    [Range(0f, 60f)] public float sunTilt = 15f;

    [Header("Sun Intensity")]
    [Range(0f, 4f)] public float noonIntensity = 1.4f;
    [Range(0f, 4f)] public float nightIntensity = 0.02f;
    [Range(0f, 1f)] public float moonIntensity = 0.12f;

    [Header("Sun Color")]
    [ColorUsage(false)] public Color sunriseColor = new Color(1f, 0.62f, 0.35f);
    [ColorUsage(false)] public Color noonColor    = new Color(1f, 0.97f, 0.9f);
    [ColorUsage(false)] public Color sunsetColor  = new Color(1f, 0.45f, 0.22f);
    [ColorUsage(false)] public Color moonColor    = new Color(0.55f, 0.65f, 0.9f);

    // ---------- Ambient ----------
    [Header("Ambient Light")]
    [ColorUsage(false)] public Color dawnAmbient  = new Color(0.34f, 0.30f, 0.36f);
    [ColorUsage(false)] public Color noonAmbient  = new Color(0.46f, 0.47f, 0.50f);
    [ColorUsage(false)] public Color duskAmbient  = new Color(0.28f, 0.22f, 0.24f);
    [ColorUsage(false)] public Color nightAmbient = new Color(0.045f, 0.055f, 0.095f);
    [Range(0f, 3f)] public float ambientIntensity = 1f;

    // ---------- Shadows ----------
    [Header("Shadows")]
    public bool animateShadows = true;
    [Range(0f, 1f)] public float shadowStrengthDay = 0.75f;
    [Range(0f, 1f)] public float shadowStrengthNight = 0.35f;

    // ---------- Fog ----------
    [Header("Fog (requires fog enabled in Lighting settings)")]
    public bool animateFog = false;
    [Range(0f, 0.3f)] public float fogDawn = 0.012f;
    [Range(0f, 0.3f)] public float fogNoon = 0.004f;
    [Range(0f, 0.3f)] public float fogDusk = 0.018f;
    [Range(0f, 0.3f)] public float fogNight = 0.035f;
    [ColorUsage(false)] public Color fogDayColor = new Color(0.66f, 0.71f, 0.78f);
    [ColorUsage(false)] public Color fogNightColor = new Color(0.08f, 0.10f, 0.16f);

    // ---------- Emissive coupling ----------
    [Header("Emissive Coupling")]
    [Tooltip("Broadcasts a night factor (0 = full day, 1 = full night) that EmissiveFlicker can read, so torches burn brighter after dark.")]
    public bool broadcastNightFactor = true;
    public static float NightFactor = 0f;

    // ---------- Internal ----------
    float lastTimeOfDay;

    void Reset()
    {
        // Try to grab the scene's directional light automatically
        if (sunLight == null)
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sunLight = l; break; }
        }
    }

    void Start()
    {
        if (sunLight == null) Reset();
        lastTimeOfDay = timeOfDay;
    }

    void Update()
    {
        if (animate)
        {
            float delta = Time.deltaTime / Mathf.Max(1f, cycleDuration) * timeScale;
            timeOfDay = Mathf.Repeat(timeOfDay + delta, 1f);
        }

        Apply(timeOfDay);
        lastTimeOfDay = timeOfDay;
    }

    void Apply(float tod)
    {
        // --- Sun position ---
        // tod 0.25 -> sunrise (east horizon), 0.5 -> overhead, 0.75 -> sunset
        float elevation = Mathf.Sin((tod - 0.25f) * Mathf.PI * 2f); // -1..1
        float azimuth = (tod - 0.25f) * 360f;

        if (sunLight != null)
        {
            float pitch = elevation * (90f - sunTilt) + sunTilt;
            sunLight.transform.rotation = Quaternion.Euler(pitch, sunYaw + azimuth, 0f);
        }

        bool isDay = elevation > 0f;
        float dayAmount = Mathf.Clamp01(elevation);          // 0 at horizon, 1 overhead
        float horizonAmount = 1f - Mathf.Abs(elevation);      // 1 at horizon crossings

        // --- Night factor (for emissive coupling) ---
        float night = Mathf.Clamp01(1f - elevation * 2.5f);
        NightFactor = night;

        // --- Sun intensity & color ---
        if (sunLight != null)
        {
            if (isDay)
            {
                sunLight.intensity = Mathf.Lerp(nightIntensity, noonIntensity, dayAmount);
                // Warm at horizon, neutral overhead
                Color warm = Color.Lerp(sunriseColor, noonColor, dayAmount);
                Color cool = Color.Lerp(sunsetColor, noonColor, dayAmount);
                sunLight.color = Color.Lerp(warm, cool, Mathf.Clamp01(azimuth / 200f));
            }
            else
            {
                sunLight.intensity = moonIntensity;
                sunLight.color = moonColor;
            }

            if (animateShadows)
                sunLight.shadowStrength = Mathf.Lerp(shadowStrengthNight, shadowStrengthDay, dayAmount);
        }

        // --- Ambient ---
        Color amb;
        if (tod < 0.25f)       amb = Color.Lerp(nightAmbient, dawnAmbient, tod / 0.25f);
        else if (tod < 0.375f) amb = Color.Lerp(dawnAmbient, noonAmbient, (tod - 0.25f) / 0.125f);
        else if (tod < 0.625f) amb = Color.Lerp(noonAmbient, duskAmbient, (tod - 0.375f) / 0.25f);
        else if (tod < 0.75f)  amb = Color.Lerp(duskAmbient, nightAmbient, (tod - 0.625f) / 0.125f);
        else                   amb = Color.Lerp(nightAmbient, nightAmbient, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = amb * ambientIntensity;

        // --- Fog ---
        if (animateFog)
        {
            float fog;
            if (tod < 0.25f)       fog = Mathf.Lerp(fogNight, fogDawn, tod / 0.25f);
            else if (tod < 0.5f)   fog = Mathf.Lerp(fogDawn, fogNoon, (tod - 0.25f) / 0.25f);
            else if (tod < 0.75f)  fog = Mathf.Lerp(fogNoon, fogDusk, (tod - 0.5f) / 0.25f);
            else                   fog = Mathf.Lerp(fogDusk, fogNight, (tod - 0.75f) / 0.25f);

            RenderSettings.fogDensity = fog;
            RenderSettings.fogColor = Color.Lerp(fogDayColor, fogNightColor, night);
        }
    }

    // ---------- Public helpers ----------
    /// Jump straight to a given time (0..1). Useful for screenshots.
    public void SetTime(float tod) => timeOfDay = Mathf.Repeat(tod, 1f);

    /// Human-readable phase name for UI/debug.
    public string GetPhaseName()
    {
        if (timeOfDay < 0.21f) return "Night";
        if (timeOfDay < 0.29f) return "Dawn";
        if (timeOfDay < 0.46f) return "Morning";
        if (timeOfDay < 0.54f) return "Midday";
        if (timeOfDay < 0.71f) return "Afternoon";
        if (timeOfDay < 0.79f) return "Dusk";
        return "Night";
    }

    #if UNITY_EDITOR
    [UnityEditor.MenuItem("GameObject/Effects/Add Day Night Cycle")]
    static void CreateController()
    {
        var go = new GameObject("DayNightController");
        var comp = go.AddComponent<DayNightCycle>();

        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { comp.sunLight = l; break; }

            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Add Day Night Cycle");
        UnityEditor.Selection.activeGameObject = go;
        Debug.Log("DayNightCycle: created. Drag 'timeOfDay' to scrub through the day in the Inspector.");
    }
    #endif
}
