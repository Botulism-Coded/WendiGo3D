using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 5f;
    public float jumpForce = 6f;
    public float gravity = -18f;

    [Header("Crouch")]
    [Tooltip("Hold LEFT CTRL to crouch (same key descends while flying)")]
    [Range(0.5f, 1.8f)] public float crouchHeight = 1.1f;
    [Range(0.2f, 1f)]   public float crouchSpeedMultiplier = 0.5f;
    [Range(2f, 15f)]    public float crouchLerpSpeed = 8f;
    [Tooltip("Radius used when testing whether there's room to stand")]
    public float standCheckRadius = 0.35f;
    [Tooltip("Forgiveness margin — obstructions within this distance of the standing " +
    "top are ignored, so a grazing ceiling can't jam you crouched forever")]
    [Range(0f, 0.3f)] public float standClearance = 0.08f;

    [Header("Camera Height")]
    [Tooltip("How fast the eye eases between standing / crouched / helm heights")]
    [Range(2f, 20f)] public float camEaseSpeed = 8f;
    [Tooltip("Eye rise while piloting a boat — the tiller-seat view")]
    [Range(0f, 3f)] public float pilotEyeBoost = 1.2f;

    [Header("Flight")]
    [Tooltip("F toggles flight. While flying: WASD follows your look direction (incl. pitch), SPACE ascends, CTRL descends.")]
    public bool canFly = true;
    public float flySpeed = 10f;
    public float flyAscendSpeed = 6f;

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

    [Header("Debug")]
    [Tooltip("Log every crouch state change to the Console — turn on if crouch misbehaves")]
    public bool logCrouchChanges = false;

    private CharacterController controller;
    private float pitch;
    private PlayerControls controls;
    private Vector2 moveInput;
    private bool jumpPressed;
    private bool flyDescentHeld;
    private bool flying;
    private PlayerSwimming swimming;
    private int jumpsUsed;
    private Vector3 velocity;
    private Vector3 knockbackVelocity;

    // ---- crouch state ----
    private bool crouching;
    private float standHeight;
    private float standCenterY;
    private float standCamY;
    private bool overheadBlocked;

    public bool IsCrouching => crouching;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        swimming = GetComponent<PlayerSwimming>();
        controls = new PlayerControls();

        controls.Player.Move.performed += ctx => moveInput = ctx.ReadValue<Vector2>();
        controls.Player.Move.canceled  += ctx => moveInput = Vector2.zero;
        controls.Player.Jump.performed += ctx => jumpPressed = true;

        // cache standing measurements so we can always restore them
        standHeight = controller.height;
        standCenterY = controller.center.y;
        if (cameraHolder != null) standCamY = cameraHolder.localPosition.y;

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


    //  ENABLE / DISABLE — NULL-SAFE


    void OnEnable()
    {
        if (controls != null) controls.Enable();
    }

    void OnDisable()
    {
        if (controls != null) controls.Disable();
    }

    void Update()
    {
        if (paused) return;

        // ---- MENUS: cursor is unlocked, so look must NOT run ----
        bool menuOpen = SkillUI.IsOpen || DialogueUI.IsOpen || PauseMenu.IsOpen || JukeboxUI.IsOpen;
        if (menuOpen)
        {
            jumpPressed = false;
            return;
        }

        //  LOOK FIRST
        // FIX: this used to sit BELOW the pilot lockout, so taking the helm
        // killed mouse look entirely and froze your pitch wherever it was.
        // Look is now always available in-world, including at the helm.
        HandleLook();

        // ---- PILOTING: no walking, no crouch, no flight — but look is free ----
        if (LavaBoat.PlayerIsPiloting)
        {
            jumpPressed = false;
            if (flying) flying = false;          // can't fly from the helm
            if (crouching) SetCrouch(false, true); // stand at the tiller
            return;
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.fKey.wasPressedThisFrame && canFly) flying = !flying;
            flyDescentHeld = kb.leftCtrlKey.isPressed;
        }

        HandleMovement();
    }

    void HandleLook()
    {
        if (Mouse.current != null)
        {
            var mouseDelta = Mouse.current.delta.ReadValue();

            if (!float.IsFinite(mouseDelta.x) || !float.IsFinite(mouseDelta.y))
                return;

            transform.Rotate(0f, mouseDelta.x * mouseSensitivity, 0f);
            pitch = Mathf.Clamp(pitch - mouseDelta.y * mouseSensitivity, -maxPitch, maxPitch);
        }
        else if (Gamepad.current != null)
        {
            var stick = Gamepad.current.rightStick.ReadValue();
            if (!float.IsFinite(stick.x) || !float.IsFinite(stick.y)) return;

            transform.Rotate(0f, stick.x * stickSensitivity * Time.deltaTime, 0f);
            pitch = Mathf.Clamp(pitch - stick.y * stickSensitivity * Time.deltaTime, -maxPitch, maxPitch);
        }

        if (cameraHolder != null && float.IsFinite(pitch))
            cameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void HandleMovement()
    {
        // ---------------- FLIGHT MODE ----------------
        if (flying)
        {
            Vector3 camForward = cameraHolder != null ? cameraHolder.forward : transform.forward;
            Vector3 camRight   = cameraHolder != null ? cameraHolder.right   : transform.right;
            camForward.Normalize();
            camRight.Normalize();

            Vector3 move = camForward * moveInput.y + camRight * moveInput.x;

            if (jumpPressed) move += Vector3.up * flyAscendSpeed;
            if (flyDescentHeld) move -= Vector3.up * flyAscendSpeed;

            bool sprintHeld = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            bool sprinting = sprintHeld
            && SkillManager.Instance != null
            && SkillManager.Instance.HasSkill(SkillId.Sprint);
            float speed = flySpeed * (sprinting ? sprintMultiplier : 1f);

            controller.Move(move * speed * Time.deltaTime);

            if (controller.isGrounded && move.y < 0f) flying = false;

            velocity = Vector3.zero;
            jumpPressed = false;
            return;
        }

        // ---------------- SWIM BRANCH ----------------
        if (swimming != null && swimming.InWater)
        {
            if (crouching) SetCrouch(false, true);

            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = transform.right; right.y = 0f; right.Normalize();
            Vector3 inputDir = (fwd * moveInput.y + right * moveInput.x).normalized;

            controller.Move(swimming.GetSwimMovement(inputDir, jumpPressed));
            jumpPressed = false;
            return;
        }

        // ---------------- CROUCH STATE MACHINE ----------------
        bool wantCrouch = flyDescentHeld && controller.isGrounded;
        ApplyCrouch(wantCrouch);

        // ---------------- WALKING ----------------
        bool hasDoubleJump = SkillManager.Instance != null
        && SkillManager.Instance.HasSkill(SkillId.DoubleJump);
        int maxJumps = hasDoubleJump ? 2 : 1;

        if (controller.isGrounded)
        {
            velocity.y = -2f;
            jumpsUsed = 0;
        }

        if (jumpPressed)
        {
            if (crouching && !overheadBlocked) SetCrouch(false, true);

            if (jumpsUsed < maxJumps)
            {
                velocity.y = jumpForce;
                jumpsUsed++;
            }
            jumpPressed = false;
        }

        Vector3 fwd2 = transform.forward; fwd2.y = 0f; fwd2.Normalize();
        Vector3 right2 = transform.right; right2.y = 0f; right2.Normalize();
        Vector3 moveDir = (fwd2 * moveInput.y + right2 * moveInput.x).normalized;

        bool sprintHeld2 = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        bool sprinting2 = !crouching && sprintHeld2
        && SkillManager.Instance != null
        && SkillManager.Instance.HasSkill(SkillId.Sprint);

        float walkSpeedNow = walkSpeed;
        if (sprinting2) walkSpeedNow *= sprintMultiplier;
        else if (crouching) walkSpeedNow *= crouchSpeedMultiplier;

        velocity.x = moveDir.x * walkSpeedNow;
        velocity.z = moveDir.z * walkSpeedNow;
        velocity.y += gravity * Time.deltaTime;

        velocity += knockbackVelocity;
        knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero,
                                         knockbackDecay * Time.deltaTime);

        controller.Move(velocity * Time.deltaTime);
    }


    //  CROUCH  (capsule only — camera height is handled in LateUpdate)


    void ApplyCrouch(bool want)
    {
        bool wasCrouching = crouching;
        overheadBlocked = CheckOverhead();

        // stand only if there's room
        if (!want && crouching && overheadBlocked) want = true;

        if (want != crouching || crouching)
        {
            float targetH = want ? crouchHeight : standHeight;
            float targetC = want
            ? standCenterY - (standHeight - crouchHeight) * 0.5f
            : standCenterY;

            float k = crouchLerpSpeed * Time.deltaTime;

            controller.height = Mathf.Lerp(controller.height, targetH, k);
            Vector3 c = controller.center;
            c.y = Mathf.Lerp(c.y, targetC, k);
            controller.center = c;
        }

        crouching = want;

        if (logCrouchChanges && wasCrouching != crouching)
            Debug.Log($"[Crouch] {(crouching ? "CROUCHED" : "STOOD UP")}" +
            $" — overhead blocked: {overheadBlocked}");
    }

    /// <summary>Snap to a crouch state instantly (used when leaving walking).</summary>
    void SetCrouch(bool on, bool snap)
    {
        crouching = on;
        if (!snap) return;

        controller.height = on ? crouchHeight : standHeight;
        Vector3 c = controller.center;
        c.y = on ? standCenterY - (standHeight - crouchHeight) * 0.5f : standCenterY;
        controller.center = c;
    }

    //Is there something above the head that would block standing?
    // Ignores collider AND grants a forgiveness margin, so a ceiling
    //that merely grazes the standing top can't jam crouched forever.</summary>
    bool CheckOverhead()
    {
        float r = Mathf.Min(standCheckRadius, controller.radius);
        Vector3 feet = transform.position + Vector3.up * (controller.center.y - controller.height * 0.5f);

        Vector3 p1 = feet + Vector3.up * (crouchHeight - r);
        Vector3 p2 = feet + Vector3.up * (standHeight - r - standClearance);
        if (p2.y <= p1.y) return false;

        var hits = Physics.OverlapCapsule(p1, p2, r, ~0, QueryTriggerInteraction.Ignore);
        foreach (var col in hits)
        {
            if (col.transform.IsChildOf(transform)) continue;
            if (col.isTrigger) continue;
            return true;
        }
        return false;
    }

    //  CAMERA HEIGHT — single authority, always converges

    //
    // Previously crouch code wrote the camera Y, and nothing restored it if a
    // state change interrupted the lerp. Now one place owns it: whatever the
    // current state, the eye eases toward the correct height every frame.

    void LateUpdate()
    {
        if (cameraHolder == null) return;

        float targetY = standCamY;
        if (LavaBoat.PlayerIsPiloting)
            targetY = standCamY + pilotEyeBoost;                     // tiller seat
            else if (crouching)
                targetY = standCamY - (standHeight - crouchHeight) * 0.5f;

        Vector3 cp = cameraHolder.localPosition;
        cp.y = Mathf.Lerp(cp.y, targetY, camEaseSpeed * Time.deltaTime);
        cameraHolder.localPosition = cp;
    }

    void OnDestroy() => controls?.Dispose();
}
