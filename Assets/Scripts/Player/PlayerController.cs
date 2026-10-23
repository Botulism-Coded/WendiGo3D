using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float jumpForce = 6f;
    public float gravity = -18f;

    [Header("Sprint (Runner skill)")]
    [Tooltip("Horizontal speed multiplier while holding Left Shift with Runner unlocked")]
    [Range(1f, 3f)] public float sprintMultiplier = 1.8f;

    [Header("Knockback")]
    public float knockbackDecay = 4f;
    [Tooltip("Impulse strength when an icicle hits you — playtest said 3 felt weak")]
    [Range(0f, 15f)] public float icicleKnockback = 3f;

    [Header("Mouse Look")]
    public Transform cameraHolder;
    public float mouseSensitivity = 0.15f;
    public float stickSensitivity = 8f;
    public float maxPitch = 80f;

    [Header("State")]
    public bool paused = false;

    private CharacterController controller;
    private float pitch;
    private PlayerControls controls;
    private Vector2 moveInput;
    private bool jumpPressed;
    private PlayerSwimming swimming;
    private int jumpsUsed;
    private Vector3 velocity;
    private Vector3 knockbackVelocity;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        swimming = GetComponent<PlayerSwimming>();
        controls = new PlayerControls();

        controls.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        controls.Player.Move.canceled  += ctx => moveInput = Vector2.zero;
        controls.Player.Jump.performed += ctx => jumpPressed = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>Kickback from icicles — decays over time.</summary>
    public void AddImpulse(Vector3 impulse) => knockbackVelocity += impulse;

    /// <summary>Collision check for icicle impacts.</summary>
    void OnCollisionEnter(Collision collision)
    {
        foreach (ContactPoint contact in collision.contacts)
        {
            var icicle = contact.otherCollider.attachedRigidbody?.gameObject.GetComponent<Icicle>();
            if (icicle != null)
            {
                Vector3 pushDir = (contact.point - transform.position).normalized + Vector3.up * 0.5f;
                AddImpulse(pushDir.normalized * icicleKnockback);
                Debug.Log("Icicle impact! Pushing player.");
            }
        }
    }

    void OnEnable()  => controls.Enable();
    void OnDisable() => controls.Disable();

    void Update()
    {
        if (paused) return;

        // MENU/DIALOGUE LOCKOUT: freeze input while skill tree or crow dialogue is open
        if (SkillUI.IsOpen || DialogueUI.IsOpen) return;

        HandleLook();
        HandleMovement();
    }

    void HandleLook()
    {
        if (Mouse.current != null)
        {
            var mouseDelta = Mouse.current.delta.ReadValue();
            transform.Rotate(0f, mouseDelta.x * mouseSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - mouseDelta.y * mouseSensitivity, -maxPitch, maxPitch);
        }
        else if (Gamepad.current != null)
        {
            var stick = Gamepad.current.rightStick.ReadValue();
            transform.Rotate(0f, stick.x * stickSensitivity * Time.deltaTime, 0f);
            pitch = Mathf.Clamp(pitch - stick.y * stickSensitivity * Time.deltaTime, -maxPitch, maxPitch);
        }
        cameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void HandleMovement()
    {
        // --- SWIM BRANCH (dormant until you build water) ---
        if (swimming != null && swimming.InWater)
        {
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = transform.right; right.y = 0f; right.Normalize();
            Vector3 inputDir = (fwd * moveInput.y + right * moveInput.x).normalized;

            controller.Move(swimming.GetSwimMovement(inputDir, jumpPressed));
            jumpPressed = false;
            return;
        }

        // --- SKILL GATES ---
        // Jump = 1 air-jump. Airborne = 2. No Strong Legs = 0.
        bool hasJump = SkillManager.Instance != null
        && SkillManager.Instance.HasSkill(SkillId.Jump);
        bool hasDoubleJump = SkillManager.Instance != null
        && SkillManager.Instance.HasSkill(SkillId.DoubleJump);
        int maxJumps = 0;
        if (hasJump) maxJumps = hasDoubleJump ? 2 : 1;

        if (controller.isGrounded)
        {
            velocity.y = -2f;
            jumpsUsed = 0;
        }

        if (jumpPressed)
        {
            if (jumpsUsed < maxJumps)
            {
                velocity.y = jumpForce;
                jumpsUsed++;
            }
            jumpPressed = false;   // consume input either way
        }

        // NOTE: fwd2/right2 — renamed to avoid CS0136 clash with the swim branch's fwd/right
        Vector3 fwd2 = transform.forward; fwd2.y = 0f; fwd2.Normalize();
        Vector3 right2 = transform.right; right2.y = 0f; right2.Normalize();
        Vector3 moveDir = (fwd2 * moveInput.y + right2 * moveInput.x).normalized;

        // --- SPRINT (Runner skill) ---
        bool sprintHeld = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        bool sprinting = sprintHeld
        && SkillManager.Instance != null
        && SkillManager.Instance.HasSkill(SkillId.Sprint);
        float speed = sprinting ? walkSpeed * sprintMultiplier : walkSpeed;

        velocity.x = moveDir.x * speed;
        velocity.z = moveDir.z * speed;
        velocity.y += gravity * Time.deltaTime;

        // Apply knockback (icicles) on top of movement
        velocity += knockbackVelocity;
        knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero,
                                         knockbackDecay * Time.deltaTime);

        controller.Move(velocity * Time.deltaTime);
    }

    void OnDestroy() => controls?.Dispose();
}
