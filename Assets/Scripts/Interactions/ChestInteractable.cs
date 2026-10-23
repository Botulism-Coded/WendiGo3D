using UnityEngine;

public class ChestInteractable : Interactable
{
    [Header("Lid Animation")]
    public Transform lidHinge;
    public float openAngle = 115f;
    public float closedAngle = 0f;
    public float openSpeed = 90f;

    [Header("Contents")]
    public int cherryCost = 0;
    public GameObject[] containedCherries;
    public float popForce = 5f;

    [Header("Audio")]
    public AudioClip openSound;
    public AudioClip closeSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    private bool isOpen;
    private bool animating;

    public override string InteractionPrompt =>
    isOpen ? "Close" :
    (cherryCost > 0 && PlayerStats.Instance != null &&
    PlayerStats.Instance.cherries < cherryCost
    ? $"Requires {cherryCost} cherries"
    : "Open");

    public override void OnInteract(GameObject interactor)
    {
        Debug.Log($"CHEST: OnInteract fired! isOpen={isOpen}, animating={animating}");

        if (animating) return;

        // --- PAY COST ON OPEN ONLY ---
        if (!isOpen && cherryCost > 0)
        {
            if (PlayerStats.Instance == null ||
                PlayerStats.Instance.cherries < cherryCost)
                return; // prompt says cost, stay shut

                PlayerStats.Instance.cherries -= cherryCost;
        }

        // --- PLAY SOUND ON TOGGLE ---
        if (SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(isOpen ? closeSound : openSound,
                                          transform.position, sfxVolume);

            isOpen = !isOpen; // TOGGLE STATE
            StartCoroutine(AnimateLid());

        // --- POP CHERRIES ON OPEN ONLY ---
        if (isOpen)
        {
            foreach (var c in containedCherries)
            {
                Debug.Log($"Popping {c?.name ?? "NULL ENTRY"} | " +
                $"rb={(c != null && c.GetComponent<Rigidbody>() != null)} | " +
                $"pos={(c != null ? c.transform.position.ToString("F2") : "n/a")}");

                if (c == null) continue;

                c.SetActive(true);
                c.transform.SetParent(null);
                var cp = c.GetComponent<CherryPickup>();
                if (cp != null) cp.physicsMode = true;

                Rigidbody rb = c.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    Vector3 impulse = new Vector3(
                        Random.Range(-1f, 1f),
                                                  popForce,
                                                  Random.Range(-1f, 1f)
                    );
                    rb.AddForce(impulse, ForceMode.Impulse);
                }
            }
        }
        // When closing: cherries don't spawn, just lid closes
    }

    System.Collections.IEnumerator AnimateLid()
    {
        animating = true;
        Quaternion target = isOpen
        ? Quaternion.Euler(openAngle, 0f, 0f)
        : Quaternion.Euler(closedAngle, 0f, 0f);

        while (Quaternion.Angle(lidHinge.localRotation, target) > 0.5f)
        {
            lidHinge.localRotation = Quaternion.RotateTowards(
                lidHinge.localRotation, target, openSpeed * Time.deltaTime);
            yield return null;
        }
        lidHinge.localRotation = target;
        animating = false;
    }
}
