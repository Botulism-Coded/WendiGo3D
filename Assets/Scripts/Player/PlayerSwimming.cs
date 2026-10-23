using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerSwimming : MonoBehaviour
{
    [Header("Detection")]
    public LayerMask waterLayers;      // assign the Water layer
    public Transform headPoint;        // empty child at eye height (~1.6)

    [Header("Swimming")]
    public float swimSpeed = 3f;

    [Header("Breath")]
    public float maxBreath = 10f;          // seconds underwater before drowning
    public float breathRefillRate = 4f;    // per second at surface
    public float drownRespawnDelay = 0.5f;

    [Header("Wetness")]
    public float soakDuration = 15f;       // how long you stay wet after leaving water

    public bool InWater { get; private set; }
    public bool HeadUnderwater { get; private set; }
    public float BreathRemaining { get; private set; }
    public bool IsSoaked { get; private set; }   // future Leidenfrost / lava-skim flag

    private PlayerController player;
    private float wetnessTimer;
    private bool drowning;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        BreathRemaining = maxBreath;
    }

    void Update()
    {
        // --- Body in water? ---
        InWater = Physics.CheckSphere(transform.position + Vector3.up * 0.5f, 0.5f, waterLayers);

        // --- Wetness persists a while after leaving — the lava-skim hook ---
        if (InWater) wetnessTimer = soakDuration;
        else wetnessTimer -= Time.deltaTime;
        IsSoaked = wetnessTimer > 0f;

        // --- Head under the surface? ---
        if (InWater && headPoint != null)
        {
            Collider[] waters = Physics.OverlapSphere(headPoint.position, 0.3f, waterLayers);
            HeadUnderwater = waters.Length > 0;
        }
        else
        {
            HeadUnderwater = false;
        }

        // --- Breath ---
        if (HeadUnderwater)
        {
            BreathRemaining -= Time.deltaTime;

            if (BreathRemaining <= 0f && !drowning)
            {
                drowning = true;
                BreathRemaining = 0f;

                // Same freeze pattern as LavaHazard — no component disabling,
                // so no Input System leak warnings
                if (player != null) player.paused = true;

                if (PlayerStats.Instance != null)
                    PlayerStats.Instance.Die("drowned");

                Invoke(nameof(ReloadScene), drownRespawnDelay);
            }
        }
        else
        {
            BreathRemaining = Mathf.Min(maxBreath,
                                        BreathRemaining + breathRefillRate * Time.deltaTime);
        }
    }

    void ReloadScene() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

    /// <summary>
    /// Called by PlayerController instead of normal movement while in water.
    /// Returns the world-space displacement for this frame (already scaled by deltaTime).
    /// </summary>
    public Vector3 GetSwimMovement(Vector3 inputDir, bool jumpPressed)
    {
        Vector3 move = inputDir * swimSpeed;

        // Jump key = swim upward
        if (jumpPressed) move += Vector3.up * swimSpeed;

        return move * Time.deltaTime;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 0.5f, 1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.5f);

        if (headPoint != null)
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.6f);
            Gizmos.DrawWireSphere(headPoint.position, 0.3f);
        }
    }
}
