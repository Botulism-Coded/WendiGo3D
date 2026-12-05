using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// A lava boat — BEHAVIOR ONLY. No geometry generation.
///
/// PREFAB CONTRACT (what your hand-tuned prefab must contain):
///   BoatPrefab (root — origin at the hull's waterline center)
///   ├─ ... your LB_* hull pieces, solid colliders welcome ...
///   └─ DeckTrigger   ← child EXACTLY named "DeckTrigger"
///        BoxCollider, isTrigger = TRUE, covering the deck and about
///        2–3 units of height so the player capsule inside it counts.
///
/// PREFAB SETUP STEPS:
///   1. Take your tuned boat, add a child named "DeckTrigger"
///   2. Add a BoxCollider to it, tick Is Trigger
///   3. Size it over the deck area (roughly hull footprint, 2–3 tall)
///   4. Save the prefab, drag it into the LavaBoat 'boatPrefab' slot
///
/// RIDING: passengers are tracked via the DeckTrigger relay and carried
/// with CharacterController.Move deltas in LateUpdate — the player is
/// NEVER parented to the boat.
///
/// LAVA SAFETY: set lavaSurfaceY to your lava plane's Y; buoyancyOffset
/// trims how deep the hull drafts (positive = higher in the water).
/// </summary>
public class LavaBoat : Interactable
{
    [Header("Prefab")]
    [Tooltip("Drag your hand-tuned boat prefab here. Needs a 'DeckTrigger' child: BoxCollider, isTrigger.")]
    public GameObject boatPrefab;

    [Header("Floating")]
    [Tooltip("World Y of the lava surface")]
    public float lavaSurfaceY = 0f;
    [Range(-2f, 2f)] public float buoyancyOffset = 0f;
    [Range(0f, 0.4f)] public float bobHeight = 0.06f;
    [Range(0f, 3f)] public float bobSpeed = 0.8f;

    [Header("Pilot Mode")]
    public bool pilotable = true;
    [Range(1f, 10f)] public float thrust = 4f;
    [Range(10f, 120f)] public float turnSpeedDeg = 45f;

    [Header("Ferry Mode (Ferryman of the Dead)")]
    public bool ferryMode = false;
    [Tooltip("Docks/waypoints, visited in order, looping")]
    public Transform[] waypoints;
    [Range(0f, 60f)] public float stopWaitTime = 6f;
    [Tooltip("Gold coins required to ride. 1 = the classical obol.")]
    public int fareInGold = 1;

    [Header("Audio")]
    public AudioClip embarkSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    // ---- state ----
    public static bool PlayerIsPiloting { get; private set; }
    private static LavaBoat pilotedBoat;

    private GameObject instance;       // instantiated prefab
    private Collider deckCollider;     // the prefab's DeckTrigger
    private readonly List<CharacterController> passengers = new List<CharacterController>();

    private bool sailing;
    private float waitTimer;
    private int wpIndex;
    private float bobPhase;
    private Vector3 lastPos;
    private float lastYaw;
    private int pilotStartFrame = -1;

    public override string InteractionPrompt
    {
        get
        {
            if (ferryMode)
            {
                if (sailing) return null;
                int gold = PlayerStats.Instance != null ? PlayerStats.Instance.goldCoins : 0;
                return gold >= fareInGold
                ? "Pay " + fareInGold + " coin — cross the lava"
                : "The ferryman wants " + fareInGold + " gold coin";
            }
            if (PlayerIsPiloting && pilotedBoat == this)
                return null;
            return pilotable ? "Take the helm" : null;
        }
    }

    // ======================================================================
    //  START — spawn prefab, wire the deck relay
    // ======================================================================

    void Start()
    {
        if (boatPrefab == null)
        {
            Debug.LogError($"LavaBoat on {name}: no boatPrefab assigned!");
            enabled = false;
            return;
        }

        // Spawn as a CHILD, pinned to the root — the root is the sole
        // authority on position/rotation from now on; the child follows.
        instance = Instantiate(boatPrefab, transform);
        instance.name = "BoatInstance";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;

        // Find DeckTrigger — direct child OR anywhere inside the prefab
        Transform dt = instance.transform.Find("DeckTrigger");
        if (dt == null)
        {
            foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
                if (t.name == "DeckTrigger") { dt = t; break; }
        }

        if (dt != null)
        {
            deckCollider = dt.GetComponent<Collider>();
            // Runtime relay: pipes the prefab's trigger events to this manager
            var relay = dt.gameObject.AddComponent<DeckRelay>();
            relay.owner = this;
        }
        else
        {
            Debug.LogWarning($"LavaBoat on {name}: prefab has no 'DeckTrigger' child — " +
            "passenger carrying will not work. See the script's prefab contract.");
        }

        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
        SnapToWater();
    }

    // ======================================================================
    //  TRIGGER RELAY (called by DeckRelay on the prefab)
    // ======================================================================

    private void NotifyEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        var cc = other.GetComponent<CharacterController>();
        if (cc != null && !passengers.Contains(cc)) passengers.Add(cc);
    }

    private void NotifyExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        var cc = other.GetComponent<CharacterController>();
        if (cc != null) passengers.Remove(cc);
    }

    /// <summary>Runtime-only relay so the prefab's trigger talks to us.
    /// (Nested MonoBehaviours can't be saved in the editor, which is fine —
    /// we add it at runtime in Start.)</summary>
    private class DeckRelay : MonoBehaviour
    {
        public LavaBoat owner;
        void OnTriggerEnter(Collider other) { if (owner != null) owner.NotifyEnter(other); }
        void OnTriggerExit(Collider other) { if (owner != null) owner.NotifyExit(other); }
    }

    // ======================================================================
    //  INTERACTION
    // ======================================================================

    public override void OnInteract(GameObject interactor)
    {
        if (ferryMode)
        {
            TryEmbark();
        }
        else if (pilotable && !PlayerIsPiloting)
        {
            if (IsPlayerAboard())
            {
                PlayerIsPiloting = true;
                pilotedBoat = this;
                pilotStartFrame = Time.frameCount;
            }
        }
    }

    void TryEmbark()
    {
        if (sailing || waypoints == null || waypoints.Length == 0) return;

        var stats = PlayerStats.Instance;
        if (stats == null) return;

        if (stats.goldCoins < fareInGold)
        {
            if (SoundManager.Instance != null && embarkSound != null)
                SoundManager.Instance.PlaySFX(embarkSound, transform.position, sfxVolume * 0.5f);
            return; // the ferryman turns you away
        }

        stats.goldCoins -= fareInGold;
        sailing = true;

        if (SoundManager.Instance != null && embarkSound != null)
            SoundManager.Instance.PlaySFX(embarkSound, transform.position, sfxVolume);
    }

    // ======================================================================
    //  MOVEMENT
    // ======================================================================

    void Update()
    {
        bobPhase += Time.deltaTime * bobSpeed;
        SnapToWater();

        if (ferryMode)
        {
            if (sailing) FerryMove();
            else
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= stopWaitTime && waypoints.Length > 0)
                {
                    sailing = true;
                    waitTimer = 0f;
                }
            }
        }
        else if (PlayerIsPiloting && pilotedBoat == this)
        {
            PilotMove();

            // E releases the helm — frame-stamp guard so the same E press
            // that took the helm doesn't instantly release it.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame
                && Time.frameCount > pilotStartFrame)
            {
                ReleaseHelm();
            }
        }
    }

    void SnapToWater()
    {
        // The ROOT drives position; the prefab child follows via parenting.
        Vector3 p = transform.position;
        p.y = lavaSurfaceY + buoyancyOffset + Mathf.Sin(bobPhase) * bobHeight;
        transform.position = p;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f); // no roll/pitch
    }

    void PilotMove()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;

        float fwd = 0f, turn = 0f;
        if (kb.wKey.isPressed) fwd += 1f;
        if (kb.sKey.isPressed) fwd -= 0.5f;
        if (kb.aKey.isPressed) turn -= 1f;
        if (kb.dKey.isPressed) turn += 1f;

        if (turn != 0f)
            transform.Rotate(0f, turn * turnSpeedDeg * Time.deltaTime, 0f);

        if (fwd != 0f)
        {
            Vector3 dir = transform.forward; dir.y = 0f; dir.Normalize();
            transform.position += dir * fwd * thrust * Time.deltaTime;
        }
    }

    void FerryMove()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        Transform target = waypoints[wpIndex];
        if (target == null) { AdvanceWaypoint(); return; }

        Vector3 to = target.position - transform.position;
        to.y = 0f;

        if (to.magnitude < 0.6f) { AdvanceWaypoint(); return; }

        float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, targetYaw,
                                           turnSpeedDeg * Time.deltaTime);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        transform.position += to.normalized * thrust * Time.deltaTime;
    }

    void AdvanceWaypoint()
    {
        sailing = false;
        waitTimer = 0f;
        wpIndex = (wpIndex + 1) % waypoints.Length;
    }

    void ReleaseHelm()
    {
        PlayerIsPiloting = false;
        if (pilotedBoat == this) pilotedBoat = null;
    }

    bool IsPlayerAboard()
    {
        if (deckCollider == null) return false;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return false;
        return deckCollider.bounds.Contains(player.transform.position);
    }

    // ======================================================================
    //  PASSENGER CARRY — delta carry in LateUpdate, never parenting
    // ======================================================================

    void LateUpdate()
    {
        Vector3 delta = transform.position - lastPos;
        float deltaYaw = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y);

        // Guard against teleport-sized deltas (scene load, respawn)
        if (delta.sqrMagnitude > 0f && delta.sqrMagnitude < 4f)
        {
            foreach (var p in passengers)
            {
                if (p == null) continue;
                p.Move(delta);
                if (Mathf.Abs(deltaYaw) > 0.01f)
                    p.transform.RotateAround(transform.position, Vector3.up, deltaYaw);
            }
        }

        lastPos = transform.position;
        lastYaw = transform.eulerAngles.y;
    }

    // ======================================================================
    //  GIZMOS
    // ======================================================================

    void OnDrawGizmosSelected()
    {
        if (waypoints != null && waypoints.Length > 1)
        {
            Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.8f);
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform a = waypoints[i];
                Transform b = waypoints[(i + 1) % waypoints.Length];
                if (a == null || b == null) continue;
                Gizmos.DrawLine(a.position, b.position);
                Gizmos.DrawWireSphere(a.position, 0.35f);
            }
        }

        Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.6f);
        Vector3 c = transform.position;
        c.y = lavaSurfaceY;
        Gizmos.DrawWireCube(c, new Vector3(4f, 0.05f, 8f));
    }

    void OnDestroy()
    {
        if (pilotedBoat == this) ReleaseHelm();
        // instance is a child — destroyed with us, nothing to clean up
    }
}
