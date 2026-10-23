using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    public static PlayerStats Instance { get; private set; }

    [Header("Energy (Cherries)")]
    public int cherries = 0;
    public int maxEnergy = 10;
    public float energy;

    [Header("Deaths")]
    public int deaths = 0;

    void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else
        {
            Instance = this;
            energy = maxEnergy;
            DontDestroyOnLoad(gameObject);
        }
    }

    public void AddCherry(int amount)
    {
        cherries += amount;
        energy = Mathf.Min(maxEnergy, energy + amount);
        Debug.Log($"Cherry collected! Total: {cherries}");
    }

    public void Die(string cause)
    {
        deaths++;
        Debug.Log($"Died: {cause}. Total deaths: {deaths}");
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
