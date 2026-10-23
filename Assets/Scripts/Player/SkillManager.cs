using UnityEngine;
using System.Collections.Generic;

public enum SkillId
{
    Jump,           // basic jump
    Sprint,         // the shift-to-run from our movement plan
    DoubleJump      // future upgrade
}

public static class SkillCatalog
{
    // Cost, name, and description for every skill — one place to tune
    public static readonly Dictionary<SkillId, (int cost, string name, string desc)> All =
    new Dictionary<SkillId, (int cost, string name, string desc)>
    {
        { SkillId.Jump,        (5,  "Strong Legs", "Learn to jump. Without this, platforms are just decoration.") },
        { SkillId.Sprint,      (10, "Runner",      "Hold Left Shift to sprint.") },
        { SkillId.DoubleJump,  (25, "Airborne",    "Jump again while mid-air.") },
    };
}

public class SkillManager : MonoBehaviour
{
    public static SkillManager Instance { get; private set; }
    public static bool IsOpen { get; private set; }   // for pausing player input

    private HashSet<SkillId> unlocked = new HashSet<SkillId>();

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        LoadAll();
    }

    public bool HasSkill(SkillId id) => unlocked.Contains(id);

    public bool CanAfford(SkillId id) =>
    PlayerStats.Instance != null &&
    PlayerStats.Instance.cherries >= SkillCatalog.All[id].cost;

    public bool TryUnlock(SkillId id)
    {
        if (HasSkill(id)) return false;
        if (!CanAfford(id)) return false;

        PlayerStats.Instance.cherries -= SkillCatalog.All[id].cost;
        unlocked.Add(id);
        Save(id);
        return true;
    }

    // --- Persistence: survives death reloads and closing the game ---
    private void Save(SkillId id) =>
    PlayerPrefs.SetInt("skill_" + id, 1);

    private void LoadAll()
    {
        // Clean up the retired Interact key so it can't linger in saves
        PlayerPrefs.DeleteKey("skill_Interact");

        foreach (SkillId id in System.Enum.GetValues(typeof(SkillId)))
            if (PlayerPrefs.GetInt("skill_" + id, 0) == 1)
                unlocked.Add(id);
    }
}
