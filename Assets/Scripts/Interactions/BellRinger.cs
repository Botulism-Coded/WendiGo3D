using UnityEngine;

/// <summary>
/// Rings the procedurally built church bell. Attach alongside BellBuilder
/// (or on any GameObject with a child named "YokePivot").
///
/// Physics: simple pendulum — the swing angle accelerates toward center,
/// decays with damping, and the clapper strikes whenever the bell passes
/// a strike-threshold angle going in either direction. That naturally
/// produces the real "dong... dong... dong..." rhythm: fast swings at the
/// start of a ring, slowing as the bell loses energy, each extreme hitting
/// the clapper.
///
/// Interaction: call Interact() from your player interaction system
/// (same pattern as your chest/flower pot interactions), or toggle
/// useProximityKey for automatic nearby keypress handling.
///
/// Sound: routes through your SoundManager.PlaySFX — full 3D positional
/// audio with pitch variation, no AudioSource configuration on this object.
/// </summary>
public class BellRinger : MonoBehaviour
{
    [Header("Bell Reference")]
    [Tooltip("The pivot that swings. Auto-found under GeneratedBell/YokePivot if left empty.")]
    public Transform yokePivot;

    [Header("Swing Physics")]
    [Range(20f, 170f)] public float maxSwingAngle = 70f;    // degrees from vertical
    [Range(0.1f, 3f)] public float swingFrequency = 0.7f;   // pendulum speed factor
    [Range(0f, 0.5f)] public float dampingPerSecond = 0.06f; // energy loss rate
    [Range(0f, 0.5f)] public float strikeThreshold = 0.35f;  // fraction of current amplitude to trigger strike

    [Header("Sound")]
    public AudioClip bellClip;
    [Range(0f, 1f)] public float ringVolume = 0.9f;
    [Range(0.2f, 4f)] public float ringCooldown = 1.2f;     // min seconds between strikes
    [Tooltip("Extra pitch drop while the bell is still energetic (real bells ring slightly sharper when struck hard).")]
    [Range(0f, 0.2f)] public float energyPitchEffect = 0.06f;

    [Header("Interaction")]
    public bool useProximityKey = true;
    [Tooltip("Key that rings the bell when the player is close.")]
    public KeyCode interactKey = KeyCode.E;
    [Range(1f, 8f)] public float interactRange = 2.5f;
    public Transform player;                                // drag your Player here

    [Header("Auto-Ring")]
    public bool autoRingOnStart = false;
    [Range(0f, 60f)] public float autoRingInterval = 300f;  // e.g., church bell every 5 min

    // Runtime state
    private float angle;          // current swing angle (degrees)
    private float angularVel;     // degrees per second
    private float amplitude;      // current peak angle (energy)
    private float lastStrikeTime;
    private float nextAutoRing;

    private void Start()
    {
        FindPivotIfNeeded();

        if (autoRingOnStart)
            Ring();
        nextAutoRing = Time.time + autoRingInterval;
    }

    private void FindPivotIfNeeded()
    {
        if (yokePivot != null) return;

        Transform generated = transform.Find("GeneratedBell");
        if (generated != null)
            yokePivot = generated.Find("YokePivot");

        if (yokePivot == null)
            Debug.LogWarning("[BellRinger] No YokePivot found. Run BellBuilder.BuildBell() first, " +
            "or assign the pivot manually in the Inspector.");
    }

    private void Update()
    {
        HandleInteraction();
        HandleAutoRing();
    }

    private void FixedUpdate()
    {
        if (yokePivot == null) return;

        // --- Pendulum physics ---
        // Angular acceleration proportional to sin(angle) — real pendulum behavior,
        // so the bell moves slower near the extremes and faster through the bottom.
        float rad = angle * Mathf.Deg2Rad;
        float accel = -swingFrequency * swingFrequency * 800f * Mathf.Sin(rad);

        angularVel += accel * Time.fixedDeltaTime;
        angularVel *= 1f - (dampingPerSecond * Time.fixedDeltaTime);

        float prevAngle = angle;
        angle += angularVel * Time.fixedDeltaTime;

        // Clamp: bell physically can't exceed maxSwingAngle (headstock hits frame)
        if (Mathf.Abs(angle) > maxSwingAngle)
        {
            angle = Mathf.Sign(angle) * maxSwingAngle;
            angularVel *= -0.4f; // bounce, losing energy
        }

        // Apply rotation around the axle (Z axis — matches BellBuilder orientation)
        yokePivot.localRotation = Quaternion.Euler(0f, 0f, angle);

        // Track energy decay of the amplitude for strike detection
        amplitude = Mathf.Max(Mathf.Abs(angle), Mathf.Abs(prevAngle));

        // --- Clapper strike detection ---
        // Strike when passing the threshold angle with enough speed.
        bool crossedThreshold =
        (prevAngle < strikeThreshold * maxSwingAngle && angle >= strikeThreshold * maxSwingAngle) ||
        (prevAngle > -strikeThreshold * maxSwingAngle && angle <= -strikeThreshold * maxSwingAngle);

        if (crossedThreshold &&
            Mathf.Abs(angularVel) > 40f &&
            Time.time - lastStrikeTime > ringCooldown)
        {
            Strike();
        }
    }

    // ------------------------------------------------ Ringing

    /// <summary>Give the bell a full-energy swing (player interaction entry point).</summary>
    public void Ring()
    {
        if (yokePivot == null) FindPivotIfNeeded();
        if (yokePivot == null) return;

        amplitude = maxSwingAngle;
        // Start from rest at a moderate angle and let physics carry it
        angle = maxSwingAngle * 0.6f;
        angularVel = 0f;
        lastStrikeTime = Time.time;  // brief grace so the first strike isn't instant
    }

    /// <summary>Alias matching your chest/interaction naming conventions.</summary>
    public void Interact() => Ring();

    /// <summary>Directly trigger a single strike sound (for scripted moments).</summary>
    public void Strike()
    {
        lastStrikeTime = Time.time;

        if (SoundManager.Instance != null && bellClip != null)
        {
            // Energy-based pitch: vigorous swings ring a touch sharper, calm ones deeper.
            float energy01 = Mathf.Clamp01(Mathf.Abs(angularVel) / 600f);
            float pitchVar = energyPitchEffect * (0.5f - energy01); // small ± around default

            Vector3 pos = yokePivot != null ? yokePivot.position : transform.position;
            SoundManager.Instance.PlaySFX(bellClip, pos, ringVolume, pitchVar);
        }
        else if (bellClip == null)
        {
            Debug.LogWarning("[BellRinger] No bellClip assigned — the bell swings silently.");
        }
    }

    // ------------------------------------------------ Interaction handling

    private void HandleInteraction()
    {
        if (!useProximityKey || player == null) return;

        float dist = Vector3.Distance(player.position, transform.position);
        if (dist <= interactRange && Input.GetKeyDown(interactKey))
            Interact();
    }

    private void HandleAutoRing()
    {
        if (autoRingInterval <= 0f) return;

        if (Time.time >= nextAutoRing)
        {
            Ring();
            nextAutoRing = Time.time + autoRingInterval;
        }
    }

    /// <summary>Is the bell currently in motion?</summary>
    public bool IsSwinging => amplitude > 2f && Mathf.Abs(angularVel) > 5f;

    /// <summary>Remaining swing energy, 0-1. Useful for quest logic ("ring 3 times").</summary>
    public float SwingEnergy => Mathf.Clamp01(amplitude / maxSwingAngle);
}
