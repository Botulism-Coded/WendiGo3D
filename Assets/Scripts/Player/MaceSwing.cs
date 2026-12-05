using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Procedural mace swing for the first-person knight. Attach to the mace
/// object (or any child of the player you want to swing). Reads left mouse
/// directly from the Input System device layer — no PlayerControls edit
/// needed. The swing is a timed rotation curve, no animation clips involved.
/// </summary>
public class MaceSwing : MonoBehaviour
{
    [Header("Swing")]
    [Tooltip("Total duration of one swing, seconds")]
    [Range(0.1f, 1.5f)] public float swingDuration = 0.45f;
    [Tooltip("How far the mace arcs down, degrees")]
    [Range(30f, 180f)] public float swingAngle = 95f;
    [Tooltip("Rest pose (local rotation) between swings")]
    public Vector3 restRotation = new Vector3(20f, 0f, 0f);

    [Header("Audio (optional)")]
    public AudioClip whooshSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private Quaternion restQuat;
    private float swingStart = -999f;
    private bool swinging;

    void Awake() => restQuat = Quaternion.Euler(restRotation);

    void Update()
    {
        bool pressed = Mouse.current != null &&
                       Mouse.current.leftButton.wasPressedThisFrame;

        if (pressed && !swinging)
        {
            swinging = true;
            swingStart = Time.time;

            if (whooshSound != null && SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(whooshSound, transform.position, sfxVolume);
        }

        if (!swinging) { transform.localRotation = restQuat; return; }

        float t = (Time.time - swingStart) / swingDuration;
        if (t >= 1f)
        {
            swinging = false;
            transform.localRotation = restQuat;
            return;
        }

        // Down fast, back up slower (ease-out on the return)
        float angle = swingAngle * (t < 0.4f
            ? Mathf.SmoothStep(0f, 1f, t / 0.4f)
            : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f));

        transform.localRotation = restQuat * Quaternion.Euler(angle, 0f, 0f);
    }
}
