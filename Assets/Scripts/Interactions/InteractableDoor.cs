using UnityEngine;

/// <summary>
/// Swinging castle door. Press E to open (swings inward), press E again to close.
/// Attach to the object that holds the door's collider — your "FrontDoor".
/// Works with PlayerInteract automatically (it raycasts for Interactable).
/// </summary>
public class InteractableDoor : Interactable
{
    [Header("Swing")]
    [Tooltip("Opening angle in degrees. NEGATIVE swings the door inward (into the room); " +
    "POSITIVE swings it outward. If it swings the wrong way, flip the sign.")]
    [Range(-180f, 180f)] public float openAngle = -100f;

    [Tooltip("Degrees per second — how fast the door swings")]
    [Range(30f, 360f)] public float swingSpeed = 150f;

    [Tooltip("Small delay before the door starts moving, so the creak plays first")]
    [Range(0f, 1f)] public float openDelay = 0.15f;

    [Header("Hinge")]
    [Tooltip("OPTIONAL: drag HingeTop (or any empty GameObject sitting on the hinge edge) here. " +
    "The door rotates around this point in world space.")]
    public Transform hingeTransform;

    [Tooltip("If no Hinge Transform is assigned, this local-space offset from the " +
    "door's closed position marks the hinge edge. (-0.5, 0, 0) = left edge of a " +
    "1-unit-wide door.")]
    public Vector3 hingeOffset = new Vector3(-0.5f, 0f, 0f);

    [Header("Sound")]
    [Tooltip("Creak when opening. Leave null for silent.")]
    public AudioClip openSound;
    [Tooltip("Thunk when closing. Leave null for silent.")]
    public AudioClip closeSound;
    [Range(0f, 1f)] public float soundVolume = 0.8f;

    // ---- internal state ----
    private Vector3 closedPos;
    private Quaternion closedRot;
    private Vector3 hingePos;
    private float currentAngle;
    private float targetAngle;
    private float swingDelayTimer;
    private AudioSource audioSrc;

    public bool IsOpen => targetAngle != 0f;

    public override string InteractionPrompt => IsOpen ? "Close Door" : "Open Door";

    void Awake()
    {
        // Cache the CLOSED pose — every frame we re-derive the door's
        // rotation from this, so interrupting a swing mid-way is always clean.
        closedPos = transform.position;
        closedRot = transform.rotation;

        hingePos = hingeTransform != null
        ? hingeTransform.position
        : closedPos + transform.TransformVector(hingeOffset);

        audioSrc = GetComponent<AudioSource>();

        currentAngle = 0f;
        targetAngle = 0f;
    }

    public override void OnInteract(GameObject interactor)
    {
        if (IsOpen)
        {
            targetAngle = 0f;
            PlaySound(closeSound);
        }
        else
        {
            targetAngle = openAngle;
            PlaySound(openSound);
            swingDelayTimer = openDelay;   // creak first, then swing
        }
    }

    void Update()
    {
        if (Mathf.Approximately(currentAngle, targetAngle)) return;

        if (swingDelayTimer > 0f)
        {
            swingDelayTimer -= Time.deltaTime;
            return;
        }

        currentAngle = Mathf.MoveTowards(currentAngle, targetAngle,
                                         swingSpeed * Time.deltaTime);

        // Rebuild the pose from the closed state, then rotate it around the
        // hinge point. This is what makes the door pivot on its edge instead
        // of spinning around its own center.
        transform.SetPositionAndRotation(closedPos, closedRot);
        transform.RotateAround(hingePos, Vector3.up, currentAngle);
    }

    void PlaySound(AudioClip clip)
    {
        if (clip == null) return;

        if (audioSrc == null)
        {
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f;   // 3D sound — quieter from a distance
            audioSrc.playOnAwake = false;
        }
        audioSrc.PlayOneShot(clip, soundVolume);
    }
}
