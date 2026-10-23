using UnityEngine;

public class PlayerIcicleSpawner : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject iciclePrefab;

    [Header("Spawn Field Shape")]
    [Range(1f, 20f)]   public float spawnRadius = 5f;    // circular area around player
    [Range(2f, 30f)]    public float spawnHeight = 12f;  // how far above the player

    [Header("Spawn Rate")]
    [Range(0.1f, 10f)]  public float spawnsPerSecond = 0.5f;

    [Header("Icicle Size")]
    [Range(0.2f, 2f)]   public float minScale = 0.6f;
    [Range(0.5f, 8f)] public float maxScale = 4f;

    [Header("Safety")]
    [Range(0f, 5f)]     public float directHitProtection = 0.5f; // don't spawn right on player's head

    [Header("Cleanup")]
    [Range(2f, 60f)]    public float icicleLifetime = 8f;

    private float timer;

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnIcicle();
            timer = 1f / spawnsPerSecond;
        }
    }

    void SpawnIcicle()
    {
        // Random point in a circle (XZ plane) centered on the player
        Vector2 circle = Random.insideUnitCircle * spawnRadius;

        // Push points that would land directly on the player's head outward
        // (inner exclusion ring so the field doesn't guarantee headshots)
        if (circle.magnitude < directHitProtection)
            circle = circle.normalized * directHitProtection;

        Vector3 spawnPos = transform.position + new Vector3(circle.x, spawnHeight, circle.y);

        // Spawn with point facing down (cones point up by default)
        Quaternion rotation = Quaternion.Euler(180f, Random.Range(0f, 360f), 0f);
        GameObject icicle = Instantiate(iciclePrefab, spawnPos, rotation);

        // Random size within slider range
        float size = Random.Range(minScale, maxScale);
        icicle.transform.localScale = Vector3.one * size;

        // Scheduled cleanup
        Destroy(icicle, icicleLifetime);
    }

    // Visualize the spawn field in the editor (invisible in game)
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
        DrawGizmosCircle(transform.position + Vector3.up * spawnHeight, spawnRadius);

        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        DrawGizmosCircle(transform.position + Vector3.up * spawnHeight, directHitProtection);
    }

    void DrawGizmosCircle(Vector3 center, float radius)
    {
        const int segments = 40;
        Vector3 prev = center + new Vector3(radius, 0, 0);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i / (float)segments * Mathf.PI * 2f;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
