using UnityEngine;

/// <summary>
/// Drives the knight body's Animator from the Player's real movement.
/// Speed blends idle->walk->run; Jump fires on the space press.
/// The animator controller is BUILT PROCEDURALLY (editor ContextMenu on
/// PlayerBody: "Build Player Animator") from whatever Human Basic Motions
/// FREE clips are found in the project.
/// </summary>
public class PlayerAnimator : MonoBehaviour
{
    public Animator animator;          // auto-found on the body model
    public PlayerController playerController;

    [Header("Blend Thresholds (units/sec of real player speed)")]
    [Range(0.1f, 1f)]  public float walkThreshold = 0.5f;
    [Range(1f, 8f)]    public float runThreshold  = 4.5f;

    static readonly int HashSpeed = Animator.StringToHash("Speed");
    static readonly int HashJump  = Animator.StringToHash("Jump");

    CharacterController cc;
    UnityEngine.InputSystem.Keyboard kb;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (playerController == null) playerController = GetComponent<PlayerController>();

        // find the body model's animator
        var body = GetComponent<PlayerBody>();
        if (body != null && body.model != null)
            animator = body.model.GetComponentInChildren<Animator>();
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (animator == null) return;

        // Real horizontal movement speed of the character controller
        float speed = 0f;
        if (cc != null)
        {
            Vector3 v = cc.velocity; v.y = 0f;
            speed = v.magnitude;
        }
        // Map real speed -> animator blend value (0 idle, 1 walk, 2 run)
        float blend = speed <= walkThreshold ? 0f
                    : speed <  runThreshold  ? 1f
                    : 2f;
        animator.SetFloat(HashSpeed, blend);

        // Jump trigger — read space directly (DialogueUI pattern)
        kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame)
            animator.SetTrigger(HashJump);
    }
}
