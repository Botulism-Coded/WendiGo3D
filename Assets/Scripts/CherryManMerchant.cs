using UnityEngine;

/// <summary>
/// BEHAVIOR for the Cherry Man — the wandering fruit-broker.
///
/// He buys cherries and pays in gold coins. Gold pays the ferryman's
/// obol (LavaBoat ferry fare). This closes the economy loop:
///   pot → tree → cherries → CHERRY MAN → gold → FERRYMAN → across the lava
///
/// Put this on the prefab root AFTER building the visual with
/// CherryManAssetBuilder and stripping that script. Pure logic —
/// generates nothing, references only its own Inspector slots.
///
/// E press = one trade: cherriesPerCoin cherries → 1 gold coin.
/// Set tradeAllOnInteract to convert the whole stash in one press.
/// </summary>
public class CherryManMerchant : Interactable
{
    [Header("Exchange Rate")]
    [Tooltip("Cherries required per 1 gold coin")]
    [Range(1, 50)] public int cherriesPerCoin = 5;
    [Tooltip("Convert the player's entire cherry stash per E press instead of one coin")]
    public bool tradeAllOnInteract = false;

    [Header("Future Shop (unused for now)")]
    [Tooltip("Gold price of the apple he sells — 0 = shop disabled")]
    public int applePriceInGold = 0;

    [Header("Audio")]
    public AudioClip tradeSound;
    public AudioClip rejectSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private int tradesMade;

    public override string InteractionPrompt
    {
        get
        {
            var stats = PlayerStats.Instance;
            if (stats == null) return "";

            if (stats.cherries < cherriesPerCoin)
                return $"The Cherry Man wants {cherriesPerCoin} cherries for gold " +
                $"(you have {stats.cherries})";

            if (tradeAllOnInteract)
            {
                int coins = stats.cherries / cherriesPerCoin;
                return $"Sell {coins * cherriesPerCoin} cherries for {coins} gold";
            }
            return $"Sell {cherriesPerCoin} cherries → 1 gold";
        }
    }

    public override void OnInteract(GameObject interactor)
    {
        var stats = PlayerStats.Instance;
        if (stats == null) return;

        if (stats.cherries < cherriesPerCoin)
        {
            if (SoundManager.Instance != null && rejectSound != null)
                SoundManager.Instance.PlaySFX(rejectSound, transform.position, sfxVolume);
            Debug.Log("Cherry Man: \"Come back when your basket is heavier.\"");
            return;
        }

        int coins = tradeAllOnInteract
        ? stats.cherries / cherriesPerCoin
        : 1;

        stats.cherries -= coins * cherriesPerCoin;
        stats.AddGoldCoin(coins);
        tradesMade++;

        if (SoundManager.Instance != null && tradeSound != null)
            SoundManager.Instance.PlaySFX(tradeSound, transform.position, sfxVolume);

        Debug.Log($"Cherry Man trades: -{coins * cherriesPerCoin} cherries, " +
        $"+{coins} gold. Total gold: {stats.goldCoins}");
    }

    /// <summary>Total lifetime trades — for future favor/discount systems.</summary>
    public int TradesMade => tradesMade;
}
