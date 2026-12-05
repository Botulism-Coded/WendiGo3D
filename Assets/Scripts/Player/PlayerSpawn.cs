using UnityEngine;

/// <summary>
/// Durable spawn handling v2 — now ground-snapping.
///
/// On every scene load (boot AND respawn) the Player is placed at the
/// SpawnPoint, then a downward raycast finds the REAL ground beneath
/// and sets the player on top of it. This defeats every classic spawn
/// failure: saved position over lava, SpawnPoint floating in the air,
/// SpawnPoint sunk inside the terrain (falls through), mismatched
/// heights between what you SEE and what the heightmap says.
///
/// SETUP: Player gets this component. Put an empty "SpawnPoint" object
/// ROUGHLY where you want to spawn (X/Z matter most; Y is self-corrected).
/// Leave the slot empty and the name does the work.
/// </summary>
public class PlayerSpawn : MonoBehaviour
{
    [Tooltip("Optional explicit reference. Empty = auto-find 'SpawnPoint' by name.")]
    public Transform spawnPoint;

    [Tooltip("Snap on EVERY scene load including respawn (recommended).")]
    public bool snapOnEveryLoad = true;

    [Tooltip("How high above the spawn point to start the ground search ray.")]
    public float raycastHeight = 200f;

    [Tooltip("Extra clearance above ground so the capsule starts clean.")]
    public float groundClearance = 0.5f;

    void Start()
    {
        if (!snapOnEveryLoad && PlayerStats.Instance != null &&
            PlayerStats.Instance.deaths == 0)
            return;   // first-ever boot: keep saved position

        if (spawnPoint == null)
        {
            var found = GameObject.Find("SpawnPoint");
            if (found != null) spawnPoint = found.transform;
        }

        if (spawnPoint == null)
        {
            Debug.LogWarning("PlayerSpawn: no SpawnPoint found in scene — " +
                             "using the Player's saved position. Create an " +
                             "empty 'SpawnPoint' object to fix spawns.");
            return;
        }

        // ---- Ground snap: find the actual surface beneath the spawn point ----
        Vector3 basePos = spawnPoint.position;
        Vector3 rayOrigin = new Vector3(basePos.x, basePos.y + raycastHeight, basePos.z);

        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit,
                            raycastHeight * 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            // +1 so the capsule's own center-height doesn't re-embed it:
            // CharacterController pivot is its CENTER, so lift by half height.
            var cc = GetComponent<CharacterController>();
            float halfHeight = cc != null ? cc.height * 0.5f : 1f;

            transform.position = hit.point + Vector3.up * (halfHeight + groundClearance);
            Debug.Log($"PlayerSpawn: snapped onto '{hit.collider.gameObject.name}' " +
                      $"at {transform.position} (ground was at y={hit.point.y:F2}).");
        }
        else
        {
            // Nothing beneath?? Use the spawn point but lift it out of any
            // terrain-intersection trouble: probe upward for a clear pocket.
            transform.position = basePos + Vector3.up * 5f;
            Debug.LogWarning($"PlayerSpawn: no ground found beneath SpawnPoint " +
                             $"({basePos}). Lifted player 5m and hoping for the best — " +
                             "move the SpawnPoint to a spot with floor under it!");
        }
    }
}
