using UnityEngine;

/// <summary>
/// Talkable NPC: press E near it to run a multi-line conversation through
/// the existing DialogueUI. Works on the skeleton, the knight, or any
/// model — animation optional (idles happily without an Animator).
///
/// SETUP:
///   1. Drop the Skeleton_110 prefab in the scene (gatehouse guard, etc.).
///   2. Add this component. Give it a BoxCollider (approx the body —
///      remember PlayerInteract raycasts forward up to ~3m, so the
///      collider must be reachable, not buried in the floor).
///   3. Type your lines in the Inspector. Each string = one subtitle.
///   4. Optional: portrait sprite + speaker name shown above the text.
///
/// BEHAVIOR:
///   - E starts the dialogue at line 0.
///   - Each E/SPACE/click advances one line (DialogueUI handles that).
///   - ESC or reaching the end closes it. Talking again restarts at 0,
///     or use "cycleLines" to rotate through conversations on each talk.
///   - The NPC turns to face you while you talk.
///   - While DialogueUI.IsOpen, PlayerInteract stops raycasting, so the
///     same E press can't chain-trigger other NPCs mid-conversation.
/// </summary>
public class TalkableNPC : Interactable
{
    [Header("Identity")]
    public string npcName = "Gate Guard";
    public Sprite portrait;

    [Header("Conversation")]
    [TextArea(2, 4)]
    public string[] lines =
    {
        "Halt. State your business at the castle.",
        "...Cherries, you say? Very well. The courtyard is open to pilgrims.",
        "Watch your step near the lava. We lose more visitors that way."
    };

    [Tooltip("Each E-talk plays the next conversation group (lines split by blank entries), looping. " +
             "Off = every talk plays from line 0.")]
    public bool cycleLines = false;

    [Tooltip("Turn to look at the player while talking")]
    public bool facePlayer = true;
    [Range(1f, 10f)] public float turnSpeed = 5f;

    [Header("Sounds (via SoundManager)")]
    public AudioClip greetSound;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    private int lineIndex;
    private int conversationIndex;
    private int talksStarted;
    private Transform player;
    private bool facing;

    public override string InteractionPrompt
    {
        get
        {
            if (DialogueUI.IsOpen) return "";
            return cycleLines && talksStarted > 0 ? "Talk more" : "Talk";
        }
    }

    public override void OnInteract(GameObject interactor)
    {
        player = interactor.transform;
        facing = true;

        if (greetSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(greetSound, transform.position, sfxVolume);

        // Where does this conversation start?
        if (cycleLines)
        {
            lineIndex = FindConversationStart(conversationIndex);
            talksStarted++;
        }
        else
        {
            lineIndex = 0;
            talksStarted++;
        }

        ShowCurrentLine();

        DialogueUI.Advance -= OnAdvance;    // guard against double-subscribe
        DialogueUI.Advance += OnAdvance;
        DialogueUI.Closed  -= OnClosed;
        DialogueUI.Closed  += OnClosed;
    }

    void OnAdvance()
    {
        lineIndex++;
        if (lineIndex >= lines.Length)
        {
            DialogueUI.Close();
            return;
        }
        // In cycle mode, a blank line ends this conversation group
        if (cycleLines && string.IsNullOrWhiteSpace(lines[lineIndex]))
        {
            DialogueUI.Close();
            return;
        }
        ShowCurrentLine();
    }

    void OnClosed()
    {
        DialogueUI.Advance -= OnAdvance;
        DialogueUI.Closed  -= OnClosed;

        if (cycleLines)
        {
            // Point at the next conversation group (wrap around)
            int next = FindConversationStart(conversationIndex + 1);
            conversationIndex = next;
        }
    }

    void ShowCurrentLine()
    {
        string text = lines[lineIndex];
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.Show(portrait, text, npcName);
    }

    // ---- Conversation groups (cycle mode): groups separated by blank lines ----
    int FindConversationStart(int group)
    {
        if (lines.Length == 0) return 0;

        // Count how many groups exist
        int groups = 1;
        for (int i = 0; i < lines.Length; i++)
            if (string.IsNullOrWhiteSpace(lines[i])) groups++;

        group = ((group % groups) + groups) % groups;

        int current = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) current++;
            if (current == group && !string.IsNullOrWhiteSpace(lines[i])) return i;
            if (current == group && group == 0 && i == 0) return 0;
        }
        return 0;
    }

    void Update()
    {
        // Keep facing the player while the dialogue is open
        if (!facePlayer || !facing || !DialogueUI.IsOpen || player == null)
        {
            facing = DialogueUI.IsOpen;
            return;
        }

        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.Slerp(transform.rotation, look,
                                                   turnSpeed * Time.deltaTime);
        }
    }

    void OnDisable()
    {
        // Never leave dangling event subscriptions behind
        DialogueUI.Advance -= OnAdvance;
        DialogueUI.Closed  -= OnClosed;
    }
}
