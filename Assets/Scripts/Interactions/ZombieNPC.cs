using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Hostile zombie AI: patrols, spots the player, chases via NavMeshAgent,
/// attacks on cooldown, and dies (fall animation) when damaged.
///
/// SETUP (per zombie in the scene):
///   1. Drop a Zombie1/2/3 prefab in the scene.
///   2. Add this component + a CapsuleCollider (radius 0.35, height 1.7,
///      center y 0.85) + a NavMeshAgent.
///   3. Assign the pack's Zombie.controller to the prefab's Animator,
///      then use the ContextMenu "Rebuild Zombie Animator" below to
///      procedurally generate a parameter-driven controller at
///      Assets/Zombie/Animations/ZombieNPC.controller. Assign THAT to
///      the Animator. (The pack's stock controller has no parameters —
///      its transitions are hardcoded, so code can't drive it.)
///   4. Bake the NavMesh: Window > AI > Navigation, mark your floors/
///      walkways as Walkable, Bake.
///
/// ANIMATION STATES (must exist in the assigned controller):
///   Z_Idle, Z_Walk1_InPlace, Z_Run_InPlace, Z_Attack, Z_FallingForward
///
/// DAMAGE IN: EnemyHealth.TakeDamage(float) — call from icicles, weapons.
/// DAMAGE OUT: damages PlayerStats.health and knocks the player back.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class ZombieNPC : MonoBehaviour
{
    public enum State { Patrolling, Chasing, Attacking, Dead }

    [Header("State")]
    public State state = State.Patrolling;

    [Header("Detection")]
    [Tooltip("How far the zombie can see the player")]
    [Range(3f, 60f)] public float sightRange = 15f;
    [Tooltip("Angle in degrees the zombie can see within, facing forward")]
    [Range(30f, 360f)] public float fieldOfView = 140f;
    [Tooltip("If the player gets THIS close, they're noticed even behind the zombie")]
    [Range(0f, 5f)] public float hearRadius = 2f;

    [Header("Movement")]
    [Range(0.5f, 8f)] public float walkSpeed = 1.5f;
    [Range(0.5f, 8f)] public float chaseSpeed = 3.5f;

    [Header("Patrol")]
    [Tooltip("Empty = stand still. Otherwise walk between these points. " +
             "Or set patrolRadius > 0 to wander randomly around the spawn spot.")]
    public Transform[] patrolPoints;
    [Range(0f, 40f)] public float patrolRadius = 0f;
    [Range(0.5f, 10f)] public float patrolPauseTime = 2f;

    [Header("Combat")]
    [Range(0.5f, 4f)] public float attackRange = 1.6f;
    [Range(0.25f, 5f)] public float attackCooldown = 1.5f;
    [Tooltip("Player health drained per hit")]
    public float attackDamage = 20f;
    [Range(1f, 15f)] public float playerKnockback = 4f;

    [Header("Health")]
    public float maxHealth = 20f;

    [Header("Sounds (via SoundManager)")]
    public AudioClip growlSound;
    public AudioClip attackSound;
    public AudioClip deathSound;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    private NavMeshAgent agent;
    private Animator animator;
    private PlayerStats playerStats;
    private Transform player;
    private PlayerController playerController;

    private int patrolIndex;
    private float patrolWaitUntil;
    private float nextAttackTime;
    private float health;
    private Vector3 spawnPos;
    private bool dying;
    private bool warnedOffMesh;      // one-time diagnostic, not a per-frame spammer

    static readonly int HashSpeed      = Animator.StringToHash("speed");
    static readonly int HashAttacking  = Animator.StringToHash("attacking");
    static readonly int HashDeath      = Animator.StringToHash("death");

    // ======================================================================
    // LIFECYCLE
    // ======================================================================

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        health = maxHealth;
        spawnPos = transform.position;
    }

    void Start()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            player = pc.transform;
            playerStats = PlayerStats.Instance ?? pc.GetComponent<PlayerStats>();
            playerController = pc;
        }
        EnterPatrol();
    }

    void Update()
    {
        if (dying) return;

        // Zombie eyes — player could be gone (menu scene etc.)
        if (player == null)
        {
            FindPlayer();
            if (player == null) { SetAnimSpeed(0f); return; }
        }

        float dist = Vector3.Distance(transform.position, player.position);

        // ---- Death check ----
        if (health <= 0f) { Die(); return; }

        // ---- State machine ----
        switch (state)
        {
            case State.Patrolling: UpdatePatrol(dist); break;
            case State.Chasing:    UpdateChase(dist);  break;
            case State.Attacking:  UpdateAttack(dist); break;
        }

        // Feed movement speed to the animator (blend idle/walk/run)
        float speed = agent.velocity.magnitude;
        SetAnimSpeed(speed);
    }

    // ======================================================================
    // STATES
    // ======================================================================

    void EnterPatrol()
    {
        state = State.Patrolling;
        agent.speed = walkSpeed;
        if (patrolRadius > 0f && patrolPoints.Length == 0)
            TrySetDestination(RandomNavPoint(spawnPos, patrolRadius));
        else if (patrolPoints.Length > 0)
            TrySetDestination(patrolPoints[patrolIndex].position);
    }

    /// <summary>
    /// SetDestination throws if the agent isn't on a NavMesh (unbaked spawn
    /// spot, off-mesh island). Guard it: warn ONCE, then silently skip so
    /// the console stays readable while the level's bake is fixed.
    /// </summary>
    bool TrySetDestination(Vector3 target)
    {
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.SetDestination(target);
            return true;
        }

        if (!warnedOffMesh)
        {
            warnedOffMesh = true;
            Debug.LogWarning(
                $"{name} at {transform.position} is NOT on a NavMesh. " +
                "Rebake (Window > AI > Navigation > Bake) and make sure the " +
                "ground under this zombie has Navigation Static ticked.",
                gameObject);
        }
        return false;
    }

    void UpdatePatrol(float distToPlayer)
    {
        if (CanSeePlayer(distToPlayer))
        {
            if (growlSound != null && SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(growlSound, transform.position, sfxVolume);
            state = State.Chasing;
            return;
        }

        // Arrived at destination?
        if (!agent.pathPending && agent.remainingDistance < 0.5f)
        {
            if (Time.time >= patrolWaitUntil)
            {
                if (patrolPoints.Length > 0)
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                    agent.SetDestination(patrolPoints[patrolIndex].position);
                }
                else if (patrolRadius > 0f)
                {
                    agent.SetDestination(RandomNavPoint(spawnPos, patrolRadius));
                }
                patrolWaitUntil = Time.time + patrolPauseTime;
            }
            else
            {
                agent.ResetPath();      // stand still while pausing
            }
        }
    }

    void UpdateChase(float distToPlayer)
    {
        agent.speed = chaseSpeed;
        TrySetDestination(player.position);

        if (distToPlayer <= attackRange)
        {
            state = State.Attacking;
            return;
        }

        // Lost sight for a while? Give up and go home (simple: just re-patrol)
        if (!CanSeePlayer(distToPlayer) && distToPlayer > sightRange * 1.5f)
        {
            EnterPatrol();
        }
    }

    void UpdateAttack(float distToPlayer)
    {
        agent.ResetPath();

        // Face the player
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.01f)
        {
            Quaternion look = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 6f * Time.deltaTime);
        }

        if (distToPlayer > attackRange * 1.2f)
        {
            animator.SetBool(HashAttacking, false);
            state = State.Chasing;
            return;
        }

        // Swing!
        if (Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            animator.SetBool(HashAttacking, true);
            Attack();       // damage lands immediately for the demo
        }
    }

    // ======================================================================
    // COMBAT
    // ======================================================================

    void Attack()
    {
        if (attackSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(attackSound, transform.position, sfxVolume);

        // Still close enough by the time the swing lands?
        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > attackRange * 1.3f) return;

        if (playerStats != null)
        {
            playerStats.TakeDamage(attackDamage, name);
            Debug.Log($"{name} hit you! Health down to {playerStats.health:F0}");
        }

        // Knock the player back (horizontal shove away from the zombie)
        if (playerController != null)
        {
            Vector3 dir = (player.position - transform.position);
            dir.y = 0f;
            dir.Normalize();
            playerController.AddImpulse(dir * playerKnockback);
        }
    }

    /// <summary>Call from icicles, weapons, traps. Negative amounts heal (why not).</summary>
    public void TakeDamage(float amount)
    {
        if (dying) return;
        health -= amount;

        // Getting hit makes it chase you even if it didn't see you
        if (state == State.Patrolling)
        {
            state = State.Chasing;
            if (player != null) TrySetDestination(player.position);
        }

        if (health <= 0f) Die();
    }

    void Die()
    {
        dying = true;
        state = State.Dead;

        agent.enabled = false;
        animator.SetBool(HashAttacking, false);
        animator.SetTrigger(HashDeath);

        if (deathSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(deathSound, transform.position, sfxVolume);

        // Disable collider so the corpse doesn't block the player
        foreach (var col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        Destroy(gameObject, 6f);    // corpse lingers a moment
    }

    // ======================================================================
    // HELPERS
    // ======================================================================

    bool CanSeePlayer(float distToPlayer)
    {
        if (distToPlayer > sightRange) return false;
        if (distToPlayer <= hearRadius) return true;   // too close to miss

        Vector3 dirToPlayer = (player.position - transform.position).normalized;
        float halfFov = fieldOfView * 0.5f;
        if (Vector3.Angle(transform.forward, dirToPlayer) > halfFov) return false;

        // Line of sight: walls block zombie vision
        Vector3 eye = transform.position + Vector3.up * 1.5f;
        if (Physics.Raycast(eye, dirToPlayer, out RaycastHit hit, distToPlayer))
        {
            if (hit.collider.GetComponentInParent<PlayerController>() == null)
                return false;   // something solid in the way
        }
        return true;
    }

    Vector3 RandomNavPoint(Vector3 center, float radius)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 candidate = center + Random.insideUnitSphere * radius;
            candidate.y = center.y;
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                return hit.position;
        }
        return center;
    }

    void FindPlayer()
    {
        var pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            player = pc.transform;
            playerStats = PlayerStats.Instance ?? pc.GetComponent<PlayerStats>();
            playerController = pc;
        }
    }

    void SetAnimSpeed(float speed)
    {
        if (animator != null) animator.SetFloat(HashSpeed, speed);
    }

    // ======================================================================
    // ICICLE DAMAGE BRIDGE
    // Icicle.cs doesn't know about enemies. This component sits on the
    // zombie and listens for icicle impacts on any of its colliders.
    // ======================================================================

    void OnCollisionEnter(Collision collision)
    {
        var icicle = collision.gameObject.GetComponent<Icicle>();
        if (icicle != null)
        {
            TakeDamage(10f);
            Debug.Log($"{name} took an icicle hit! Health: {Mathf.Max(0, health):F0}/{maxHealth:F0}");
        }
    }

    // ======================================================================
    // EDITOR: PROCEDURAL ANIMATOR BUILD
    // ======================================================================

#if UNITY_EDITOR
    [ContextMenu("Rebuild Zombie Animator")]
    void BuildAnimator()
    {
        string folder = "Assets/Zombie/Animations";
        string path  = folder + "/ZombieNPC.controller";

        // Locate the animation clips
        string idle  = folder + "/Z_Idle.anim";
        string walk  = folder + "/Z_Walk1_InPlace.anim";
        string run   = folder + "/Z_Run_InPlace.anim";
        string atk   = folder + "/Z_Attack.anim";
        string die   = folder + "/Z_FallingForward.anim";
        string die2  = folder + "/Z_FallingBack.anim";

        foreach (string p in new[] { idle, walk, run, atk, die, die2 })
        {
            if (System.IO.File.Exists(p)) continue;
            Debug.LogError($"Missing clip: {p} — animator not built.");
            return;
        }

        var clips = new (string path, string name)[]
        {
            (idle, "Z_Idle"), (walk, "Z_Walk1_InPlace"), (run, "Z_Run_InPlace"),
            (atk, "Z_Attack"), (die, "Z_FallingForward"), (die2, "Z_FallingBack")
        };

        var controller = UnityEditor.Animations.AnimatorController.
            CreateAnimatorControllerAtPath(path);

        // Parameters this script drives
        controller.AddParameter("speed",     AnimatorControllerParameterType.Float);
        controller.AddParameter("attacking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("death",     AnimatorControllerParameterType.Trigger);

        var layer = controller.layers[0];

        // ---- States ----
        var sIdle = layer.stateMachine.AddState("Z_Idle");
        sIdle.motion = LoadClip(idle);
        var sWalk = layer.stateMachine.AddState("Z_Walk1_InPlace");
        sWalk.motion = LoadClip(walk);
        var sRun = layer.stateMachine.AddState("Z_Run_InPlace");
        sRun.motion = LoadClip(run);
        var sAtk = layer.stateMachine.AddState("Z_Attack");
        sAtk.motion = LoadClip(atk);
        var sDieF = layer.stateMachine.AddState("Z_FallingForward");
        sDieF.motion = LoadClip(die);
        var sDieB = layer.stateMachine.AddState("Z_FallingBack");
        sDieB.motion = LoadClip(die2);

        layer.stateMachine.defaultState = sIdle;

        // ---- Transitions ----
        // speed blends idle <-> walk <-> run
        CondTrans(sIdle, sWalk, "speed", 0.1f, UnityEditor.Animations.AnimatorConditionMode.Greater);
        CondTrans(sWalk, sRun,  "speed", 2.5f, UnityEditor.Animations.AnimatorConditionMode.Greater);
        CondTrans(sRun,  sWalk, "speed", 2.5f, UnityEditor.Animations.AnimatorConditionMode.Less);
        CondTrans(sWalk, sIdle, "speed", 0.1f, UnityEditor.Animations.AnimatorConditionMode.Less);

        // attacking bool takes over from locomotion
        CondTrans(sIdle, sAtk, "attacking", 0f, UnityEditor.Animations.AnimatorConditionMode.If);
        CondTrans(sWalk, sAtk, "attacking", 0f, UnityEditor.Animations.AnimatorConditionMode.If);
        CondTrans(sRun,  sAtk, "attacking", 0f, UnityEditor.Animations.AnimatorConditionMode.If);
        CondTrans(sAtk, sIdle, "attacking", 0f, UnityEditor.Animations.AnimatorConditionMode.IfNot);

        // death trigger from anywhere via AnyState
        var anyDeath = layer.stateMachine.AddAnyStateTransition(sDieF);
        anyDeath.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "death");
        anyDeath.hasExitTime = false;

        // Exit-forward: death states have no exit transitions (corpse lies there)

        UnityEditor.AssetDatabase.SaveAssets();
        UnityEditor.EditorUtility.SetDirty(controller);
        Debug.Log($"Built ZombieNPC.controller with 6 states. " +
                  $"Assign it to the Animator on '{name}'.");

        // ---- Auto-assign to our own Animator ----
        var anim = GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.runtimeAnimatorController = controller;
            UnityEditor.EditorUtility.SetDirty(anim);
            Debug.Log($"Assigned ZombieNPC.controller to '{anim.name}'.");
        }

        AnimationClip LoadClip(string p)
            => UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
    }

    static void CondTrans(UnityEditor.Animations.AnimatorState from,
                           UnityEditor.Animations.AnimatorState to,
                           string param, float threshold,
                           UnityEditor.Animations.AnimatorConditionMode mode)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.AddCondition(mode, threshold, param);
    }
#endif
}
