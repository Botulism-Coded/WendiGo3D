using UnityEngine;

/// <summary>
/// Attaches a visible body (the Fantasy Knight) to the first-person Player.
/// The model is parented to the Player transform so it moves with you;
/// the camera stays at eye height looking through the head, which is fine
/// because cameras don't collide — but we hide any meshes whose names match
/// the head/hair/helmet list if you want a cleaner view (edit hideParts).
///
/// SETUP: drop the knight model prefab as a child of Player (or let the
/// field below reference it), then add this component to Player and drag
/// the knight's root into "model". Runtime: nothing to do — it just works.
/// </summary>
public class PlayerBody : MonoBehaviour
{
    [Header("Body Model")]
    [Tooltip("The knight model root, parented under this Player object")]
    public Transform model;

    [Tooltip("Local offset of the model relative to the Player origin (feet)")]
    public Vector3 modelOffset = new Vector3(0f, 0f, 0f);

    [Tooltip("Local rotation applied to the model (degrees)")]
    public Vector3 modelRotation = Vector3.zero;

    [Header("First-Person Visibility")]
    [Tooltip("Name substrings of child meshes to hide from the camera " +
             "(head parts sit in front of the lens otherwise)")]
    public string[] hideParts = { "Head", "Hair", "Helmet" };

    [Tooltip("Shadow-casting for the hidden parts: None = they vanish completely")]
    public bool keepShadowsOnHiddenParts = false;

    void Start()
    {
        if (model == null)
        {
            // Convenience: first direct child that isn't a known system object
            foreach (Transform child in transform)
            {
                if (child.GetComponent<PlayerController>() != null) continue;
                if (child.name.Contains("Camera")) continue;
                model = child;
                break;
            }
        }

        if (model == null)
        {
            Debug.LogWarning("PlayerBody: no body model assigned or found.");
            return;
        }

        // Position the body
        model.localPosition = modelOffset;
        model.localRotation = Quaternion.Euler(modelRotation);

        // Hide head-region meshes from first-person view
        foreach (string part in hideParts)
        {
            foreach (var rend in model.GetComponentsInChildren<Renderer>())
            {
                if (rend.name.Contains(part))
                {
                    rend.shadowCastingMode = keepShadowsOnHiddenParts
                        ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.enabled = !keepShadowsOnHiddenParts;
                }
            }
        }
    }
}
