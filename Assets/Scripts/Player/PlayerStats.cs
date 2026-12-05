using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    [Header("Cherries (Currency)")]
    public int cherries = 0;

    [Header("Health")]
    public int maxHealth = 100;
    public float health;

    [Header("Deaths")]
    public int deaths = 0;

    // ---- NEW: Ferryman currency ----
    [Header("Currency: Gold Coins")]
    [Tooltip("The obol paid to the ferryman — 1 coin per crossing")]
    public int goldCoins = 0;

    void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else
        {
            Instance = this;
            health = maxHealth;
            DontDestroyOnLoad(gameObject);
        }
    }

    public void AddCherry(int amount)
    {
        cherries += amount;
        // Cherries now ONLY buy skills — eating one heals a little, though
        health = Mathf.Min(maxHealth, health + amount * 2);
        Debug.Log($"Cherry collected! Total: {cherries}");
    }

    /// <summary>Add gold coins to inventory (used by ferry payments).</summary>
    public void AddGoldCoin(int amount)
    {
        goldCoins += amount;
        Debug.Log($"Gold coin collected! Total: {goldCoins}");
    }

    public void Die(string cause)
    {
        if (DeathScreen.IsOpen) return;          // can't die twice
        deaths++;
        Debug.Log($"Died: {cause}. Total deaths: {deaths}");
        DeathScreen.Show(cause);                 // fall back to reload if no screen
    }

    /// <summary>Restore health to max (called on respawn).</summary>
    public void RefillHealth() => health = maxHealth;

    /// <summary>Damage taken (zombie bites, hazards); hitting 0 is death.</summary>
    public void TakeDamage(float amount, string cause)
    {
        if (DeathScreen.IsOpen) return;          // already dead — no overkill
        health = Mathf.Max(0f, health - amount);
        Debug.Log($"Took {amount} damage ({cause}) — health {health}/{maxHealth}");
        if (health <= 0f) Die(cause);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
