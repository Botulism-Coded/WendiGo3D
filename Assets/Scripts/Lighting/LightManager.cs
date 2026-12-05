using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// LightManager — keeps real-time shadow-casting lights within a fixed
/// SHADOW MAP FACE budget so the shadow atlas never overflows.
///
/// Important: a shadow-casting point light costs 6 shadow map faces
/// (one per cube-map direction), while a spot or directional light costs
/// only 1. This manager budgets by faces, not by light count, because
/// "4 point lights" silently means 24 atlas tiles.
///
/// Pipeline-safe: works under URP and Built-in. Never touches
/// Light.shadowResolution (Built-in only). Under URP, global resolution
/// lives in the URP Asset (Shadows > Additional Lights).
///
/// Usage: Create an empty GameObject named "LightManager", attach this
/// script, and press Play. Adjust values in the Inspector.
/// </summary>
public class LightManager : MonoBehaviour
{
    [Header("Shadow Face Budget")]
    [Tooltip("Total shadow map faces allowed per frame. Point light = 6 faces, spot = 1 face. A 2048x2048 atlas comfortably holds about 6-12 faces at medium resolution.")]
    [Range(1, 32)]
    public int maxShadowFaces = 8;

    [Tooltip("If true, lights that lose their shadow grant have shadows fully disabled (cheapest). If false, their shadow setting is left alone.")]
    public bool stripShadowsFromLosers = true;

    [Header("Importance Tuning")]
    [Tooltip("Reference transform for distance ranking. If empty, uses Camera.main.")]
    public Transform viewer;

    [Tooltip("How far away a light can be and still count as important.")]
    public float maxRelevantDistance = 60f;

    [Tooltip("Slight bonus for spot lights, since they cost 6x fewer atlas faces than point lights.")]
    [Range(0f, 1f)]
    public float spotlightPreference = 0.2f;

    [Tooltip("How often (seconds) to re-rank lights. 0 = every frame (more responsive, costs more).")]
    [Range(0f, 5f)]
    public float refreshInterval = 0.5f;

    [Header("Setup")]
    [Tooltip("Automatically snapshot original light settings on Awake so you can restore them later.")]
    public bool snapshotOriginalSettings = true;

    [Header("Debug (read-only)")]
    [Tooltip("Faces currently granted. Visible in the Inspector while playing.")]
    public int facesInUse;

    private readonly Dictionary<Light, LightShadows> _originalStates =
    new Dictionary<Light, LightShadows>();

    private float _nextRefresh;
    private Transform _viewerCache;

    /// <summary>How many shadow map faces a light consumes (point = 6, spot/directional = 1).</summary>
    public static int FaceCost(Light light)
    {
        return light.type == LightType.Point ? 6 : 1;
    }

    private void Awake()
    {
        CacheViewer();
        if (snapshotOriginalSettings)
            SnapshotAllLights();
    }

    private void Start()
    {
        RefreshLightBudget();
    }

    private void Update()
    {
        if (Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + Mathf.Max(refreshInterval, 0.001f);
            RefreshLightBudget();
        }
    }

    /// <summary>
    /// Ranks all additional (non-directional) lights by importance and
    /// grants shadow casting until the face budget is spent. Cheaper
    /// lights (spots) effectively buy more slots.
    /// </summary>
    public void RefreshLightBudget()
    {
        CacheViewer();

        // Gather candidates: enabled, active, non-directional, designer-enabled shadows.
        var candidates = new List<Light>();
        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!light.enabled || !light.gameObject.activeInHierarchy)
                continue;
            if (light.type == LightType.Directional)
                continue; // the sun/moon is managed by DayNightCycle
                if (light.shadows == LightShadows.None && !_originalStates.ContainsKey(light))
                    continue; // never touches lights the designer left shadowless

                    candidates.Add(light);
        }

        // Rank: brighter and closer wins, with a small bonus for spots.
        candidates.Sort((a, b) => Score(b).CompareTo(Score(a)));

        int budgetLeft = maxShadowFaces;
        facesInUse = 0;

        for (int i = 0; i < candidates.Count; i++)
        {
            Light light = candidates[i];
            int cost = FaceCost(light);

            if (cost <= budgetLeft)
            {
                light.shadows = LightShadows.Soft;
                budgetLeft -= cost;
                facesInUse += cost;
            }
            else if (stripShadowsFromLosers)
            {
                light.shadows = LightShadows.None;
            }
        }
    }

    /// <summary>Importance score: brightness x closeness, with a spot-light bonus.</summary>
    private float Score(Light light)
    {
        float baseScore = light.intensity;

        if (light.type == LightType.Spot)
            baseScore *= (1f + spotlightPreference);

        if (_viewerCache != null)
        {
            float dist = Vector3.Distance(light.transform.position, _viewerCache.position);
            float closeness = Mathf.Clamp01(1f - (dist / Mathf.Max(maxRelevantDistance, 0.01f)));
            baseScore *= (0.25f + 0.75f * closeness);
        }

        return baseScore;
    }

    private void CacheViewer()
    {
        if (viewer != null)
        {
            _viewerCache = viewer;
            return;
        }

        Camera cam = Camera.main;
        if (cam != null)
            _viewerCache = cam.transform;
    }

    private void SnapshotAllLights()
    {
        _originalStates.Clear();
        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            _originalStates[light] = light.shadows;
        }
    }

    /// <summary>Restores every light to the shadow setting captured at Awake (or last snapshot).</summary>
    [ContextMenu("Restore Original Light Settings")]
    public void RestoreOriginalSettings()
    {
        foreach (var kvp in _originalStates)
        {
            if (kvp.Key == null)
                continue;
            kvp.Key.shadows = kvp.Value;
        }
    }

    /// <summary>Re-capture current light settings as the new baseline.</summary>
    [ContextMenu("Snapshot Current Light Settings")]
    public void SnapshotNow()
    {
        SnapshotAllLights();
    }

    /// <summary>Force an immediate re-ranking from the Inspector or code.</summary>
    [ContextMenu("Refresh Now")]
    public void RefreshNow()
    {
        RefreshLightBudget();
    }
}
