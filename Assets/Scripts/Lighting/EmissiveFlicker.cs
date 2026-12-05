using System.Collections.Generic;
using UnityEngine;

// Runtime emissive flicker for torches, braziers, lava, and windows.
// Attach to any object whose material has an emission color.
//
// Usage options:
//   1. Add component manually to a brazier/torch/light.
//   2. Select objects, then use the menu: GameObject > Effects > Add Emissive Flicker
//
// Each instance gets a random time offset (phase) so a row of torches
// never flickers in unison.
[DisallowMultipleComponent]
public class EmissiveFlicker : MonoBehaviour
{
    [Header("Flicker Range (multiplier on emission color)")]
    [Range(0f, 3f)] public float minIntensity = 0.75f;
    [Range(0f, 3f)] public float maxIntensity = 1.35f;

    [Header("Speed")]
    [Tooltip("How fast the flicker cycles.")]
    [Range(0.1f, 10f)] public float flickerSpeed = 2.5f;

    [Header("Character")]
    [Range(0f, 1f)]
    [Tooltip("0 = smooth sine wave, 1 = chaotic fire-like noise.")]
    public float chaos = 0.6f;

    [Header("Linked Light (optional)")]
    [Tooltip("Flicker this light in sync with the material. Auto-grabs one on the same object if left empty.")]
    public Light linkedLight;
    [Range(0f, 1f)] public float lightIntensityScale = 1f;

    [Header("Setup")]
    [Tooltip("Seed for this object's flicker pattern. Randomized per instance on Awake.")]
    public int seed = 0;

    Renderer rend;
    MaterialPropertyBlock mpb;
    static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");

    float phase;             // random offset per instance
    Color baseEmission;      // original emission color at full intensity
    float baseLightIntensity;
    bool hasEmission;

    void Awake()
    {
        if (seed == 0) seed = Random.Range(1, int.MaxValue);
        phase = (seed % 1000) * 0.3731f; // deterministic pseudo-random offset

        rend = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();

        // Grab a light on this object if none linked
        if (linkedLight == null) linkedLight = GetComponent<Light>();
        if (linkedLight != null) baseLightIntensity = linkedLight.intensity;

        // Cache the material's current emission color as our baseline.
        if (rend != null)
        {
            var m = rend.sharedMaterial;
            if (m != null && m.HasProperty(EmissionColorID))
            {
                baseEmission = m.GetColor(EmissionColorID);
                // Recover the unsaturated base if intensity was baked in
                // (e.g. Workshop writes color * intensity).
                float peak = Mathf.Max(baseEmission.r, baseEmission.g, baseEmission.b);
                if (peak > 1f) baseEmission /= peak;
                hasEmission = peak > 0.001f;
            }
        }
    }

    void Update()
    {
        float t = Time.time * flickerSpeed + phase;

        // Layer a slow sway and a fast stutter, blended by 'chaos'
        float slow = Mathf.Sin(t) * 0.5f + 0.5f;                          // 0..1
        float fast = Mathf.PerlinNoise(t * 3.1f, seed * 0.001f);          // 0..1 noise
        float blend = Mathf.Lerp(slow, fast, chaos);

        float intensity = Mathf.Lerp(minIntensity, maxIntensity, blend);

        if (hasEmission && rend != null)
        {
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorID, baseEmission * intensity);
            rend.SetPropertyBlock(mpb);
        }

        if (linkedLight != null)
            linkedLight.intensity = baseLightIntensity * Mathf.Lerp(1f, intensity, lightIntensityScale);
    }

    void OnDisable()
    {
        // Restore originals so the object doesn't get stuck dimmed
        if (hasEmission && rend != null)
        {
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorID, baseEmission);
            rend.SetPropertyBlock(mpb);
        }
        if (linkedLight != null) linkedLight.intensity = baseLightIntensity;
    }

    #if UNITY_EDITOR
    // Menu: attach to everything selected (renderer or light, children included)
    [UnityEditor.MenuItem("GameObject/Effects/Add Emissive Flicker")]
    static void AddToFacingSelection()
    {
        int added = 0;
        foreach (var go in UnityEditor.Selection.gameObjects)
        {
            var targets = new List<Component>();

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m != null && m.HasProperty(EmissionColorID))
                    targets.Add(r);
            }
            foreach (var l in go.GetComponentsInChildren<Light>(true))
                if (l.GetComponent<EmissiveFlicker>() == null && !targets.Contains(l.transform))
                    targets.Add(l.transform);

            foreach (var c in targets)
            {
                var host = c is Renderer r2 ? r2.gameObject : c.gameObject;
                if (host.GetComponent<EmissiveFlicker>() == null)
                {
                    UnityEditor.Undo.AddComponent<EmissiveFlicker>(host);
                    added++;
                }
            }
        }
        if (added > 0)
            Debug.Log($"EmissiveFlicker: added to {added} object(s). Each gets an independent flicker pattern.");
        else
            Debug.LogWarning("EmissiveFlicker: no renderers with emission or lights found in selection.");
    }
    #endif
}
