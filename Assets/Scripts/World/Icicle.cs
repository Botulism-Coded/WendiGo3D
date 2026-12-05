using UnityEngine;

public class Icicle : MonoBehaviour
{
    public float lifetime = 8f;

    [Header("Natural Tumbling")]
    public float topplingTorque = 15f;  // How hard to kick it sideways on hit
    public float randomInitialSpin = 0.5f;

    private Rigidbody rb;
    private bool hasLanded;

    void Start()
    {
        rb = GetComponent<Rigidbody>();

        // Initial random wobble so it never falls perfectly straight
        rb.angularVelocity = Random.insideUnitSphere * randomInitialSpin;
        rb.maxAngularVelocity = 20f;

        Invoke(nameof(DestroySelf), lifetime);
    }

    void OnCollisionEnter(Collision collision)
    {
        // HIT A ZOMBIE? Deal damage, then behave like a normal landing
        var zombie = collision.gameObject.GetComponentInParent<ZombieNPC>();
        if (zombie != null)
        {
            zombie.TakeDamage(10f);
            Debug.Log($"{name} struck {collision.gameObject.name}!");
        }

        // Only topple once (when first hitting ground, not every bounce)
        if (hasLanded) return;

        // Check if it's mostly vertical (tip up/down)
        float verticality = Mathf.Abs(transform.up.y);

        // If standing upright (verticality > 0.7 means more than 45° from horizontal),
        // KICK IT SIDWAYS so it can't balance
        if (verticality > 0.7f)
        {
            hasLanded = true;

            // Calculate a random horizontal direction to knock it over
            Vector3 horizontalDir = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;

            // Apply torque perpendicular to the cone axis (sideways kick)
            rb.AddTorque(horizontalDir * topplingTorque, ForceMode.Impulse);

            // Optional: add a little upward nudge so it pops off the exact contact point
            rb.AddForce(Vector3.up * 0.5f, ForceMode.Impulse);
        }
    }

    void DestroySelf() => Destroy(gameObject);
}
