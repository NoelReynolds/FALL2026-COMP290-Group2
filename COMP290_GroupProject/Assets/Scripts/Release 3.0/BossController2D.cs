using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(AudioSource))]
public class BossController2D : MonoBehaviour
{
    // --------------------------------------------------
    // NESTED TYPES
    // --------------------------------------------------

    [System.Serializable]
    public class SoundEffect
    {
        public AudioClip clip;

        [Range(0f, 1f)]
        public float volume = 1f;
    }

    [System.Serializable]
    public class BossAttack
    {
        public string label = "Attack";

        [Tooltip("Animator Trigger parameter played for this attack.")]
        public string triggerName = "Attack1";

        [Header("Damage and Timing")]
        public int damage = 10;

        [Tooltip("Total time the boss is locked into this attack (match the clip length).")]
        public float duration = 0.6f;

        [Tooltip("Seconds after the attack starts at which damage is dealt. Add more entries for multi-hit attacks.")]
        public float[] hitTimes = { 0.2f };

        [Tooltip("Minimum seconds before this attack can be used again.")]
        public float cooldown = 1f;

        [Header("Range (gap between colliders)")]
        [Tooltip("The boss may START this attack when the player is within this gap.")]
        public float startRange = 1.6f;

        [Tooltip("The player is only hit if the gap is within this at the moment of the hit.")]
        public float hitReach = 1.9f;

        [Header("Selection Weights (0 = not used in that phase)")]
        public float weightPhase1 = 1f;
        public float weightPhase2 = 1f;

        [Header("Lunge (optional forward dash during the attack)")]
        public float lungeSpeed = 0f;
        public float lungeStartTime = 0.05f;
        public float lungeDuration = 0.25f;

        [Header("Combo (optional)")]
        [Tooltip("0 = no follow-up. 1-4 = chain straight into that attack.")]
        [Range(0, 4)]
        public int followUpAttack = 0;

        [Range(0f, 1f)] public float followUpChancePhase1 = 0f;
        [Range(0f, 1f)] public float followUpChancePhase2 = 0f;

        [Header("Sound")]
        public SoundEffect sound = new SoundEffect();

        [System.NonSerialized] public float lastUsedTime = -999f;
    }

    // --------------------------------------------------
    // INSPECTOR FIELDS
    // --------------------------------------------------

    [Header("Health")]
    [SerializeField] private int maxHealth = 500;

    [Tooltip("Phase 2 begins when health drops to this fraction of max health.")]
    [SerializeField, Range(0.05f, 0.95f)]
    private float phase2HealthPercent = 0.5f;

    [Header("Phase 2 Changes")]
    [SerializeField] private float phase2DamageMultiplier = 1.25f;
    [SerializeField] private float phase2SpeedMultiplier = 1.2f;

    [Tooltip("Multiplies the delay between actions. Lower = more aggressive.")]
    [SerializeField] private float phase2ThinkTimeMultiplier = 0.6f;

    [SerializeField] private Color phase2Tint = new Color(1f, 0.55f, 0.55f, 1f);

    [Tooltip("How long the phase-change animation (BK_weapon_buff) lasts.")]
    [SerializeField] private float phaseTransitionDuration = 1f;

    [SerializeField] private bool invulnerableDuringTransition = true;
    [SerializeField] private int healOnPhaseChange = 0;

    [Header("Engagement")]
    [Tooltip("If true the boss fights immediately. Otherwise it waits until the player is in detection range (or Engage() is called).")]
    [SerializeField] private bool startEngaged = false;
    [SerializeField] private float detectionRange = 10f;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1.5f;
    [SerializeField] private float runSpeed = 4f;

    [Tooltip("Beyond this gap the boss runs, closer than this it walks.")]
    [SerializeField] private float walkToRunDistance = 4f;

    [Header("Arena Limits (stops him rolling/running off the edge)")]
    [SerializeField] private bool limitToArena = false;
    [SerializeField] private float arenaMinX = -10f;
    [SerializeField] private float arenaMaxX = 10f;

    [Header("Ground Check")]
    [Tooltip("Layers that count as ground. Leave empty to treat every non-trigger collider as ground.")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckDistance = 0.1f;

    [Tooltip("The Animator only switches to the air pose after he has been off the ground this long. Stops 1-frame flickers (slopes, tile seams, lunges).")]
    [SerializeField] private float airborneGraceTime = 0.12f;

    [Header("Decision Making")]
    [Tooltip("Pause between actions (seconds).")]
    [SerializeField] private float thinkTime = 0.7f;

    [SerializeField] private float verticalAttackTolerance = 1.3f;

    [Header("Jump")]
    [SerializeField] private float jumpHeight = 2.5f;
    [SerializeField] private float jumpWindup = 0.2f;
    [SerializeField] private float jumpMaxHorizontalSpeed = 9f;
    [SerializeField] private float jumpMaxAirTime = 3f;

    [Tooltip("Boss only jumps toward the player when farther away than this.")]
    [SerializeField] private float jumpMinGap = 4f;
    [SerializeField] private float jumpIntervalMin = 6f;
    [SerializeField] private float jumpIntervalMax = 10f;

    [Tooltip("Extra gap left between boss and player when landing.")]
    [SerializeField] private float jumpLandingOffset = 0.4f;

    [Tooltip("Damage when he lands next to the player. 0 = none.")]
    [SerializeField] private int jumpLandDamage = 15;
    [SerializeField] private float jumpLandRadius = 1.5f;
    [SerializeField] private float landRecovery = 0.4f;

    [Header("Roll")]
    [SerializeField] private float rollSpeed = 6.5f;

    [Tooltip("Keep in sync with the clip: BK_weapon_roll is 0.8s, the controller plays it at 1.6x speed = 0.5s.")]
    [SerializeField] private float rollDuration = 0.5f;

    [Tooltip("Boss only rolls toward the player when farther away than this.")]
    [SerializeField] private float rollMinGap = 3.5f;

    [Tooltip("When rolling toward the player, stop at this gap.")]
    [SerializeField] private float rollStopGap = 1f;
    [SerializeField] private float rollIntervalMin = 4f;
    [SerializeField] private float rollIntervalMax = 7f;
    [SerializeField] private bool rollInvulnerable = true;

    [Tooltip("Phase 2 only: chance to roll away after an attack if the player is close.")]
    [SerializeField, Range(0f, 1f)] private float retreatRollChance = 0.35f;
    [SerializeField] private float retreatRollTriggerGap = 2f;

    [Header("Attacks (Attack 1-4)")]
    [SerializeField]
    private BossAttack attack1 = new BossAttack
    {
        label = "Attack 1 - Quick Slash",
        triggerName = "Attack1",
        damage = 10,
        duration = 0.733f,
        hitTimes = new[] { 0.267f },   // slash arc appears on frame 4 (4 / 15 fps)
        cooldown = 0.8f,
        startRange = 1.6f,
        hitReach = 1.9f,
        weightPhase1 = 1f,
        weightPhase2 = 0.8f,
        followUpAttack = 2,
        followUpChancePhase1 = 0.6f,
        followUpChancePhase2 = 0.5f
    };

    [SerializeField]
    private BossAttack attack2 = new BossAttack
    {
        label = "Attack 2 - Follow-up Slash (combo only)",
        triggerName = "Attack2",
        damage = 14,
        duration = 0.6f,
        hitTimes = new[] { 0.1f },
        cooldown = 1f,
        startRange = 1.6f,
        hitReach = 1.9f,
        weightPhase1 = 0f,   // only reached through Attack 1's combo
        weightPhase2 = 0f
    };

    [SerializeField]
    private BossAttack attack3 = new BossAttack
    {
        label = "Attack 3 - Wide Sweep (Phase 2)",
        triggerName = "Attack3",
        damage = 18,
        duration = 0.733f,
        hitTimes = new[] { 0.4f },
        cooldown = 3f,
        startRange = 2.2f,
        hitReach = 2.6f,
        weightPhase1 = 0f,
        weightPhase2 = 1f,
        followUpAttack = 4,
        followUpChancePhase1 = 0f,
        followUpChancePhase2 = 0.4f
    };

    [SerializeField]
    private BossAttack attack4 = new BossAttack
    {
        label = "Attack 4 - Lunge Thrust (Phase 2)",
        triggerName = "Attack4",
        damage = 22,
        duration = 0.733f,
        hitTimes = new[] { 0.25f },
        cooldown = 4f,
        startRange = 4f,
        hitReach = 2f,
        weightPhase1 = 0f,
        weightPhase2 = 0.8f,
        lungeSpeed = 9f,
        lungeStartTime = 0.05f,
        lungeDuration = 0.25f
    };

    [Header("Hit Reaction")]
    [Tooltip("The boss only staggers if he is not busy, and at most this often.")]
    [SerializeField] private float hitReactCooldown = 2.5f;
    [SerializeField] private float hitStaggerDuration = 0.33f;

    [Header("Knockback (only when he staggers)")]
    [SerializeField] private float knockbackForce = 2.5f;
    [SerializeField] private float knockbackDuration = 0.2f;
    [SerializeField] private float knockbackDeceleration = 16f;

    [Header("Damage Flash")]
    [SerializeField] private float damageFlashDuration = 0.2f;
    [SerializeField] private Color damageFlashColor = Color.red;

    [Header("Death")]
    [SerializeField] private float deathDespawnDelay = 3f;
    [SerializeField] private bool destroyOnDeath = true;

    [Header("Final Boss - End Screen")]
    [Tooltip("Enable for the final boss only.")]
    [SerializeField] private bool loadEndScreenOnDeath = true;

    [SerializeField] private string endScreenSceneName = "EndScreen";

    [Min(0f)]
    [SerializeField] private float endScreenDelay = 5f;

    [Tooltip("Assign the scene's post-boss dialogue panel. The timer waits until it opens and closes. If empty, the delay starts on defeat unless Wait For Dialogue Callback is enabled.")]
    [SerializeField] private GameObject postBossDialoguePanel;

    [Tooltip("Enable only if your dialogue closes without hiding its panel. Call BossEndScreenTransition.NotifyDialogueFinished() from the dialogue's completion method.")]
    [SerializeField] private bool waitForDialogueCallback = false;

    [Header("Audio Source")]
    [SerializeField] private AudioSource audioSource;

    [Header("Other Sound Effects")]
    [SerializeField] private SoundEffect jumpSound = new SoundEffect();
    [SerializeField] private SoundEffect landSound = new SoundEffect();
    [SerializeField] private SoundEffect rollSound = new SoundEffect();
    [SerializeField] private SoundEffect hurtSound = new SoundEffect();
    [SerializeField] private SoundEffect phaseChangeSound = new SoundEffect();
    [SerializeField] private SoundEffect deathSound = new SoundEffect();

    [Header("References")]
    [SerializeField] private SkeletonController2D player;
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = true;

    // --------------------------------------------------
    // EVENTS (hook up a boss health bar, music change, door unlock...)
    // --------------------------------------------------

    public event System.Action<int, int> HealthChanged;   // current, max
    public event System.Action<int> PhaseChanged;         // new phase number
    public event System.Action Defeated;

    // --------------------------------------------------
    // RUNTIME STATE
    // --------------------------------------------------

    private Rigidbody2D rb;
    private Collider2D bossCollider;
    private Collider2D playerCollider;

    private BossAttack[] attacks;

    private int currentHealth;
    private int currentPhase = 1;

    private bool isDead;
    private bool isEngaged;
    private bool encounterLocked;
    private bool isBusy;
    private bool phaseTwoPending;
    private bool invulnerableFromRoll;
    private bool invulnerableFromTransition;
    private bool inJumpFlight;
    private bool isGrounded = true;
    private float lastGroundedTime;
    private bool lastActionWasAttack;

    private float facing = 1f;
    private float targetVelocityX;
    private float knockbackVelocityX;
    private float knockbackTimer;

    private float nextActionTime;
    private float nextJumpTime;
    private float nextRollTime;
    private float nextHitReactTime;

    private Color originalSpriteColor = Color.white;
    private Coroutine damageFlashCoroutine;

    private readonly HashSet<string> animatorParameters = new HashSet<string>();
    private readonly HashSet<string> warnedMissingParameters = new HashSet<string>();

    private readonly Collider2D[] groundResults = new Collider2D[8];
    private ContactFilter2D groundFilter;

    private readonly List<BossAttack> eligibleAttacks = new List<BossAttack>(4);

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");

    private bool IsInvulnerable =>
        invulnerableFromRoll || invulnerableFromTransition;


    // --------------------------------------------------
    // INITIALIZATION
    // --------------------------------------------------

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bossCollider = GetComponent<Collider2D>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (player == null)
            player = FindFirstObjectByType<SkeletonController2D>();

        CachePlayerCollider();

        attacks = new[] { attack1, attack2, attack3, attack4 };

        foreach (BossAttack attack in attacks)
            attack.lastUsedTime = -999f;

        currentHealth = maxHealth;
        currentPhase = 1;

        rb.constraints |= RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (rb.gravityScale <= 0f)
        {
            Debug.LogWarning(
                name + " has Gravity Scale 0. The boss needs gravity to jump and land.",
                this
            );
        }

        if (audioSource != null)
        {
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        if (spriteRenderer != null)
        {
            originalSpriteColor = spriteRenderer.color;
            facing = spriteRenderer.flipX ? -1f : 1f;
        }
        else
        {
            Debug.LogWarning(
                name + " has no SpriteRenderer. Damage flash is unavailable.",
                this
            );
        }

        CacheAnimatorParameters();

        groundFilter = new ContactFilter2D();
        groundFilter.useTriggers = false;

        int groundMask = groundLayer.value != 0
            ? groundLayer.value
            : Physics2D.AllLayers;

        groundFilter.SetLayerMask(groundMask);

        ScheduleTimers();

        if (startEngaged)
            isEngaged = true;
    }


    private void CacheAnimatorParameters()
    {
        animatorParameters.Clear();

        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogWarning(
                name + " has no Animator or Animator Controller assigned.",
                this
            );

            return;
        }

        foreach (AnimatorControllerParameter parameter in animator.parameters)
            animatorParameters.Add(parameter.name);
    }


    private void CachePlayerCollider()
    {
        playerCollider = player != null
            ? player.GetComponent<Collider2D>()
            : null;
    }


    private void ScheduleTimers()
    {
        nextActionTime = Time.time + 0.5f;
        nextJumpTime = Time.time + Random.Range(jumpIntervalMin, jumpIntervalMax);
        nextRollTime = Time.time + Random.Range(rollIntervalMin, rollIntervalMax);
    }


    // --------------------------------------------------
    // PUBLIC API
    // --------------------------------------------------

    public void SetEncounterLocked(bool locked)
    {
        encounterLocked = locked;
        if (locked)
        {
            isEngaged = false;
            targetVelocityX = 0f;
        }
    }

    public void Engage()
    {
        if (encounterLocked || isEngaged || isDead)
            return;

        isEngaged = true;
        ScheduleTimers();

        Log("Boss engaged!");
    }


    public int GetCurrentHealth() { return currentHealth; }
    public int GetMaxHealth() { return maxHealth; }
    public int GetCurrentPhase() { return currentPhase; }
    public bool IsDead() { return isDead; }


    // --------------------------------------------------
    // MAIN UPDATE
    // --------------------------------------------------

    private void Update()
    {
        if (isDead)
            return;

        RefreshGrounded();

        if (encounterLocked)
        {
            targetVelocityX = 0f;
            UpdateAnimation();
            return;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<SkeletonController2D>();
            CachePlayerCollider();
        }

        if (player == null || player.IsDead())
        {
            if (!isBusy)
                targetVelocityX = 0f;

            UpdateAnimation();
            return;
        }

        if (!isEngaged)
        {
            float distance = Vector2.Distance(
                transform.position,
                player.transform.position
            );

            if (distance <= detectionRange)
            {
                Engage();
            }
            else
            {
                targetVelocityX = 0f;
                UpdateAnimation();
                return;
            }
        }

        if (!isBusy)
            RunAI();

        UpdateAnimation();
    }


    // --------------------------------------------------
    // PHYSICS MOVEMENT
    // --------------------------------------------------

    private void FixedUpdate()
    {
        if (isDead)
            return;

        float velocityX = targetVelocityX;

        if (knockbackTimer > 0f)
        {
            velocityX = knockbackVelocityX;

            knockbackVelocityX = Mathf.MoveTowards(
                knockbackVelocityX,
                0f,
                knockbackDeceleration * Time.fixedDeltaTime
            );

            knockbackTimer -= Time.fixedDeltaTime;

            if (knockbackTimer <= 0f)
            {
                knockbackTimer = 0f;
                knockbackVelocityX = 0f;
            }
        }

        velocityX = ClampToArena(velocityX);

        rb.linearVelocity = new Vector2(velocityX, rb.linearVelocity.y);
    }


    private float ClampToArena(float velocityX)
    {
        if (!limitToArena)
            return velocityX;

        float x = rb.position.x;

        if (x <= arenaMinX && velocityX < 0f)
            return 0f;

        if (x >= arenaMaxX && velocityX > 0f)
            return 0f;

        return velocityX;
    }


    // --------------------------------------------------
    // AI
    // --------------------------------------------------

    private void RunAI()
    {
        if (knockbackTimer > 0f)
        {
            targetVelocityX = 0f;
            return;
        }

        if (phaseTwoPending)
        {
            StartAction(PhaseTransitionRoutine());
            return;
        }

        float direction = DirectionToPlayer();
        FaceDirection(direction);

        float horizontalGap;
        float verticalGap;
        GetGapsToPlayer(out horizontalGap, out verticalGap);

        if (Time.time >= nextActionTime)
        {
            if (TryStartAction(horizontalGap, verticalGap, direction))
                return;
        }

        Approach(horizontalGap, direction);
    }


    private bool TryStartAction(
        float horizontalGap,
        float verticalGap,
        float direction)
    {
        bool jumpReady = Time.time >= nextJumpTime;
        bool rollReady = Time.time >= nextRollTime;

        // Phase 2: sometimes back off after an attack.
        bool justAttacked = lastActionWasAttack;
        lastActionWasAttack = false;

        if (justAttacked &&
            currentPhase == 2 &&
            rollReady &&
            horizontalGap <= retreatRollTriggerGap &&
            Random.value < retreatRollChance)
        {
            StartAction(RollRoutine(-direction));
            return true;
        }

        BossAttack chosen = ChooseAttack(horizontalGap, verticalGap);

        if (chosen != null)
        {
            StartAction(AttackRoutine(chosen));
            return true;
        }

        if (jumpReady && horizontalGap >= jumpMinGap)
        {
            StartAction(JumpRoutine());
            return true;
        }

        if (rollReady && horizontalGap >= rollMinGap)
        {
            StartAction(RollRoutine(direction));
            return true;
        }

        return false;
    }


    private void Approach(float horizontalGap, float direction)
    {
        float stopGap = GetApproachStopGap();

        if (horizontalGap <= stopGap)
        {
            targetVelocityX = 0f;
            return;
        }

        float speed = horizontalGap > walkToRunDistance
            ? runSpeed
            : walkSpeed;

        targetVelocityX = direction * speed * GetSpeedMultiplier();
    }


    private float GetApproachStopGap()
    {
        float shortest = float.MaxValue;

        foreach (BossAttack attack in attacks)
        {
            if (GetAttackWeight(attack) <= 0f)
                continue;

            shortest = Mathf.Min(shortest, attack.startRange);
        }

        if (shortest == float.MaxValue)
            shortest = attack1.startRange;

        return shortest * 0.9f;
    }


    // --------------------------------------------------
    // ATTACK SELECTION
    // --------------------------------------------------

    private float GetAttackWeight(BossAttack attack)
    {
        return currentPhase == 2
            ? attack.weightPhase2
            : attack.weightPhase1;
    }


    private BossAttack ChooseAttack(float horizontalGap, float verticalGap)
    {
        if (verticalGap > verticalAttackTolerance)
            return null;

        eligibleAttacks.Clear();
        float totalWeight = 0f;

        foreach (BossAttack attack in attacks)
        {
            float weight = GetAttackWeight(attack);

            if (weight <= 0f)
                continue;

            if (Time.time < attack.lastUsedTime + attack.cooldown)
                continue;

            if (horizontalGap > attack.startRange)
                continue;

            eligibleAttacks.Add(attack);
            totalWeight += weight;
        }

        if (eligibleAttacks.Count == 0)
            return null;

        float roll = Random.value * totalWeight;

        foreach (BossAttack attack in eligibleAttacks)
        {
            roll -= GetAttackWeight(attack);

            if (roll <= 0f)
                return attack;
        }

        return eligibleAttacks[eligibleAttacks.Count - 1];
    }


    // --------------------------------------------------
    // ACTION HANDLING
    // --------------------------------------------------

    private void StartAction(IEnumerator routine)
    {
        if (isDead)
            return;

        isBusy = true;
        StartCoroutine(routine);
    }


    private void EndAction()
    {
        isBusy = false;
        targetVelocityX = 0f;

        nextActionTime = Time.time + thinkTime * GetThinkMultiplier();
    }


    private float GetSpeedMultiplier()
    {
        return currentPhase == 2 ? phase2SpeedMultiplier : 1f;
    }


    private float GetThinkMultiplier()
    {
        return currentPhase == 2 ? phase2ThinkTimeMultiplier : 1f;
    }


    private int GetScaledDamage(int baseDamage)
    {
        if (currentPhase != 2)
            return baseDamage;

        return Mathf.RoundToInt(baseDamage * phase2DamageMultiplier);
    }


    // --------------------------------------------------
    // ATTACK ROUTINE
    // --------------------------------------------------

    private IEnumerator AttackRoutine(BossAttack attack)
    {
        attack.lastUsedTime = Time.time;
        targetVelocityX = 0f;

        FaceDirection(DirectionToPlayer());
        float attackDirection = facing;

        TriggerAnimation(attack.triggerName);
        PlaySound(attack.sound);

        Log(name + " uses " + attack.label);

        float[] hitTimes = attack.hitTimes != null
            ? attack.hitTimes
            : new float[0];

        int nextHitIndex = 0;
        float elapsed = 0f;

        while (elapsed < attack.duration)
        {
            bool lunging =
                attack.lungeSpeed > 0f &&
                elapsed >= attack.lungeStartTime &&
                elapsed < attack.lungeStartTime + attack.lungeDuration;

            if (lunging && HorizontalGapToPlayer() > 0.15f)
            {
                targetVelocityX =
                    attackDirection * attack.lungeSpeed * GetSpeedMultiplier();
            }
            else
            {
                targetVelocityX = 0f;
            }

            while (nextHitIndex < hitTimes.Length &&
                   elapsed >= hitTimes[nextHitIndex])
            {
                TryHitPlayer(attack);
                nextHitIndex++;
            }

            yield return null;
            elapsed += Time.deltaTime;
        }

        targetVelocityX = 0f;
        lastActionWasAttack = true;

        // Optional combo: chain straight into the next attack.
        if (!phaseTwoPending &&
            attack.followUpAttack >= 1 &&
            attack.followUpAttack <= attacks.Length &&
            player != null &&
            !player.IsDead())
        {
            BossAttack followUp = attacks[attack.followUpAttack - 1];

            float chance = currentPhase == 2
                ? attack.followUpChancePhase2
                : attack.followUpChancePhase1;

            if (chance > 0f &&
                Random.value < chance &&
                HorizontalGapToPlayer() <= followUp.startRange &&
                Time.time >= followUp.lastUsedTime + followUp.cooldown)
            {
                // The follow-up ends the action itself.
                StartCoroutine(AttackRoutine(followUp));
                yield break;
            }
        }

        EndAction();
    }


    private void TryHitPlayer(BossAttack attack)
    {
        if (player == null || isDead || player.IsDead())
            return;

        if (!IsPlayerInHitZone(attack.hitReach))
            return;

        int damage = GetScaledDamage(attack.damage);

        player.TakeDamage(damage, transform.position);

        Log(
            name + " dealt " + damage +
            " damage with " + attack.label +
            ". Player health: " +
            player.GetCurrentHealth() + "/" +
            player.GetMaxHealth()
        );
    }


    private bool IsPlayerInHitZone(float reach)
    {
        float horizontalGap;
        float verticalGap;
        GetGapsToPlayer(out horizontalGap, out verticalGap);

        if (horizontalGap > reach || verticalGap > verticalAttackTolerance)
            return false;

        // Attacks only hit in front of the boss.
        float side = PlayerCenterX() - BossCenterX();

        if (horizontalGap > 0.05f && side * facing < 0f)
            return false;

        return true;
    }


    // --------------------------------------------------
    // JUMP ROUTINE
    // --------------------------------------------------

    private IEnumerator JumpRoutine()
    {
        nextJumpTime = Time.time +
            Random.Range(jumpIntervalMin, jumpIntervalMax) *
            GetThinkMultiplier();

        targetVelocityX = 0f;
        FaceDirection(DirectionToPlayer());

        TriggerAnimation("Jump");
        PlaySound(jumpSound);

        yield return new WaitForSeconds(jumpWindup);

        // Work out the launch speed from the desired jump height, and a
        // horizontal speed that lands him just in front of the player.
        float gravity = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);

        float launchSpeed = gravity > 0.01f
            ? Mathf.Sqrt(2f * gravity * jumpHeight)
            : 8f;

        float airTime = gravity > 0.01f
            ? (2f * launchSpeed) / gravity
            : 0.8f;

        float distanceToTarget = LandingTargetX() - BossCenterX();

        float velocityX = Mathf.Clamp(
            distanceToTarget / airTime,
            -jumpMaxHorizontalSpeed,
            jumpMaxHorizontalSpeed
        );

        FaceDirection(velocityX);

        inJumpFlight = true;
        targetVelocityX = velocityX;
        rb.linearVelocity = new Vector2(velocityX, launchSpeed);

        float airTimer = 0f;

        while (airTimer < jumpMaxAirTime)
        {
            airTimer += Time.deltaTime;

            if (airTimer > 0.15f &&
                isGrounded &&
                rb.linearVelocity.y <= 0.05f)
            {
                break;
            }

            yield return null;
        }

        inJumpFlight = false;
        targetVelocityX = 0f;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        PlaySound(landSound);
        ApplyLandingImpact();

        FaceDirection(DirectionToPlayer());

        yield return new WaitForSeconds(landRecovery);

        EndAction();
    }


    private float LandingTargetX()
    {
        float direction = DirectionToPlayer();

        float bossHalfWidth = bossCollider != null
            ? bossCollider.bounds.extents.x
            : 0.5f;

        float playerHalfWidth = playerCollider != null
            ? playerCollider.bounds.extents.x
            : 0.5f;

        float standOff = bossHalfWidth + playerHalfWidth + jumpLandingOffset;

        return PlayerCenterX() - direction * standOff;
    }


    private void ApplyLandingImpact()
    {
        if (jumpLandDamage <= 0 || player == null || player.IsDead())
            return;

        float horizontalGap;
        float verticalGap;
        GetGapsToPlayer(out horizontalGap, out verticalGap);

        if (horizontalGap > jumpLandRadius ||
            verticalGap > verticalAttackTolerance)
        {
            return;
        }

        int damage = GetScaledDamage(jumpLandDamage);

        player.TakeDamage(damage, transform.position);

        Log(name + " landed on the player for " + damage + " damage.");
    }


    // --------------------------------------------------
    // ROLL ROUTINE
    // --------------------------------------------------

    private IEnumerator RollRoutine(float direction)
    {
        nextRollTime = Time.time +
            Random.Range(rollIntervalMin, rollIntervalMax) *
            GetThinkMultiplier();

        if (Mathf.Abs(direction) < 0.01f)
            direction = facing;

        direction = Mathf.Sign(direction);

        FaceDirection(direction);

        TriggerAnimation("Roll");
        PlaySound(rollSound);

        invulnerableFromRoll = rollInvulnerable;

        float elapsed = 0f;

        while (elapsed < rollDuration)
        {
            bool towardPlayer =
                Mathf.Approximately(direction, DirectionToPlayer());

            bool arrived =
                towardPlayer && HorizontalGapToPlayer() <= rollStopGap;

            targetVelocityX = arrived
                ? 0f
                : direction * rollSpeed * GetSpeedMultiplier();

            yield return null;
            elapsed += Time.deltaTime;
        }

        invulnerableFromRoll = false;
        targetVelocityX = 0f;

        FaceDirection(DirectionToPlayer());

        EndAction();
    }


    // --------------------------------------------------
    // PHASE TRANSITION
    // --------------------------------------------------

    private IEnumerator PhaseTransitionRoutine()
    {
        phaseTwoPending = false;
        currentPhase = 2;
        targetVelocityX = 0f;

        invulnerableFromTransition = invulnerableDuringTransition;

        FaceDirection(DirectionToPlayer());

        if (healOnPhaseChange > 0)
        {
            currentHealth = Mathf.Min(
                maxHealth,
                currentHealth + healOnPhaseChange
            );

            HealthChanged?.Invoke(currentHealth, maxHealth);
        }

        ResetAllTriggers();
        TriggerAnimation("PhaseChange");
        PlaySound(phaseChangeSound);

        originalSpriteColor = phase2Tint;

        if (spriteRenderer != null && damageFlashCoroutine == null)
            spriteRenderer.color = phase2Tint;

        PhaseChanged?.Invoke(2);

        Log(name + " enters PHASE 2!");

        yield return new WaitForSeconds(phaseTransitionDuration);

        invulnerableFromTransition = false;

        nextJumpTime = Time.time + 2f;
        nextRollTime = Time.time + 1.5f;

        EndAction();
    }


    // --------------------------------------------------
    // HIT REACTION
    // --------------------------------------------------

    private IEnumerator HitReactRoutine()
    {
        targetVelocityX = 0f;

        TriggerAnimation("TakeHit");
        PlaySound(hurtSound);

        yield return new WaitForSeconds(hitStaggerDuration);

        EndAction();
    }


    private void ApplyKnockback()
    {
        float direction = -DirectionToPlayer();

        if (Mathf.Abs(direction) < 0.01f)
            direction = -facing;

        knockbackVelocityX = direction * knockbackForce;
        knockbackTimer = knockbackDuration;
    }


    // --------------------------------------------------
    // TAKING DAMAGE
    // --------------------------------------------------

    public void TakeDamage(int damage)
    {
        if (encounterLocked || isDead || damage <= 0)
            return;

        if (IsInvulnerable)
        {
            Log(name + " is invulnerable and ignored " + damage + " damage.");
            return;
        }

        if (!isEngaged)
            Engage();

        currentHealth = Mathf.Max(0, currentHealth - damage);

        Log(
            name + " took " + damage +
            " damage. Health: " + currentHealth + "/" + maxHealth
        );

        HealthChanged?.Invoke(currentHealth, maxHealth);

        StartDamageFlash();

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        int phase2Threshold = Mathf.CeilToInt(maxHealth * phase2HealthPercent);

        if (currentPhase == 1 &&
            !phaseTwoPending &&
            currentHealth <= phase2Threshold)
        {
            phaseTwoPending = true;
        }

        // Super armor: only stagger when idle/walking, and not too often.
        if (!isBusy &&
            !phaseTwoPending &&
            Time.time >= nextHitReactTime)
        {
            nextHitReactTime = Time.time + hitReactCooldown;

            ApplyKnockback();
            StartAction(HitReactRoutine());
        }
    }


    // --------------------------------------------------
    // DAMAGE FLASH
    // --------------------------------------------------

    private void StartDamageFlash()
    {
        if (spriteRenderer == null)
            return;

        if (damageFlashCoroutine != null)
            StopCoroutine(damageFlashCoroutine);

        damageFlashCoroutine = StartCoroutine(FlashDamageColor());
    }


    private IEnumerator FlashDamageColor()
    {
        spriteRenderer.color = damageFlashColor;

        yield return new WaitForSeconds(damageFlashDuration);

        if (spriteRenderer != null)
            spriteRenderer.color = originalSpriteColor;

        damageFlashCoroutine = null;
    }


    // --------------------------------------------------
    // DEATH
    // --------------------------------------------------

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;
        isBusy = false;
        inJumpFlight = false;
        invulnerableFromRoll = false;
        invulnerableFromTransition = false;

        StopAllCoroutines();
        damageFlashCoroutine = null;

        targetVelocityX = 0f;
        knockbackVelocityX = 0f;
        knockbackTimer = 0f;

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (spriteRenderer != null)
            spriteRenderer.color = originalSpriteColor;

        ResetAllTriggers();
        TriggerAnimation("Die");

        PlaySound(deathSound);

        Log(name + " defeated!");

        // Start the independent transition before notifying dialogue listeners.
        // It runs on a separate GameObject, so boss despawning cannot cancel it.
        if (loadEndScreenOnDeath)
        {
            BossEndScreenTransition.Begin(
                gameObject.scene,
                endScreenSceneName,
                endScreenDelay,
                postBossDialoguePanel,
                waitForDialogueCallback
            );
        }

        Defeated?.Invoke();

        if (destroyOnDeath)
        {
            float destroyDelay = deathDespawnDelay;

            if (deathSound != null && deathSound.clip != null)
                destroyDelay = Mathf.Max(destroyDelay, deathSound.clip.length);

            Destroy(gameObject, destroyDelay);
        }
    }


    // --------------------------------------------------
    // PLAYER GEOMETRY HELPERS
    // --------------------------------------------------

    private float BossCenterX()
    {
        return bossCollider != null
            ? bossCollider.bounds.center.x
            : transform.position.x;
    }


    private float PlayerCenterX()
    {
        if (player == null)
            return transform.position.x;

        return playerCollider != null
            ? playerCollider.bounds.center.x
            : player.transform.position.x;
    }


    private float DirectionToPlayer()
    {
        if (player == null)
            return facing;

        float difference = PlayerCenterX() - BossCenterX();

        if (Mathf.Abs(difference) < 0.01f)
            return facing;

        return Mathf.Sign(difference);
    }


    private float HorizontalGapToPlayer()
    {
        float horizontalGap;
        float verticalGap;
        GetGapsToPlayer(out horizontalGap, out verticalGap);
        return horizontalGap;
    }


    private void GetGapsToPlayer(out float horizontalGap, out float verticalGap)
    {
        if (player == null)
        {
            horizontalGap = float.MaxValue;
            verticalGap = float.MaxValue;
            return;
        }

        if (playerCollider == null || bossCollider == null)
        {
            Vector2 difference =
                (Vector2)player.transform.position -
                (Vector2)transform.position;

            horizontalGap = Mathf.Abs(difference.x);
            verticalGap = Mathf.Abs(difference.y);
            return;
        }

        Bounds bossBounds = bossCollider.bounds;
        Bounds playerBounds = playerCollider.bounds;

        horizontalGap = Mathf.Max(
            0f,
            Mathf.Max(
                playerBounds.min.x - bossBounds.max.x,
                bossBounds.min.x - playerBounds.max.x
            )
        );

        verticalGap = Mathf.Max(
            0f,
            Mathf.Max(
                playerBounds.min.y - bossBounds.max.y,
                bossBounds.min.y - playerBounds.max.y
            )
        );
    }


    private void FaceDirection(float direction)
    {
        if (Mathf.Abs(direction) < 0.01f)
            return;

        facing = direction < 0f ? -1f : 1f;

        if (spriteRenderer != null)
            spriteRenderer.flipX = facing < 0f;
    }


    // --------------------------------------------------
    // GROUND CHECK
    // --------------------------------------------------

    private void RefreshGrounded()
    {
        if (bossCollider == null)
            return;

        Bounds bounds = bossCollider.bounds;

        Vector2 center = new Vector2(
            bounds.center.x,
            bounds.min.y - groundCheckDistance * 0.5f
        );

        Vector2 size = new Vector2(
            bounds.size.x * 0.9f,
            groundCheckDistance
        );

        int count = Physics2D.OverlapBox(
            center,
            size,
            0f,
            groundFilter,
            groundResults
        );

        isGrounded = false;

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = groundResults[i];

            if (hit == null || hit == bossCollider)
                continue;

            if (hit.attachedRigidbody == rb)
                continue;

            // Standing on the player does not count as ground.
            if (player != null && hit.gameObject == player.gameObject)
                continue;

            isGrounded = true;
            break;
        }

        if (isGrounded)
            lastGroundedTime = Time.time;
    }


    // --------------------------------------------------
    // AUDIO
    // --------------------------------------------------

    private void PlaySound(SoundEffect sound)
    {
        if (sound == null || sound.clip == null)
            return;

        if (audioSource == null)
        {
            Debug.LogWarning(
                name + " is missing its AudioSource component.",
                this
            );

            return;
        }

        audioSource.PlayOneShot(sound.clip, sound.volume);
    }


    // --------------------------------------------------
    // ANIMATION
    // --------------------------------------------------

    private void UpdateAnimation()
    {
        if (animator == null || isDead || rb == null)
            return;

        if (animatorParameters.Contains("Speed"))
            animator.SetFloat(SpeedHash, Mathf.Abs(rb.linearVelocity.x));

        if (animatorParameters.Contains("Grounded"))
        {
            bool animatorGrounded =
                !inJumpFlight &&
                (isGrounded || Time.time - lastGroundedTime <= airborneGraceTime);

            animator.SetBool(GroundedHash, animatorGrounded);
        }
    }


    private void TriggerAnimation(string parameterName)
    {
        if (animator == null)
            return;

        if (animatorParameters.Contains(parameterName))
        {
            animator.SetTrigger(parameterName);
            return;
        }

        if (warnedMissingParameters.Add(parameterName))
        {
            Debug.LogWarning(
                name + "'s Animator is missing the Trigger parameter '" +
                parameterName + "'. Check the Animator Controller.",
                this
            );
        }
    }


    private void ResetAllTriggers()
    {
        if (animator == null)
            return;

        foreach (BossAttack attack in attacks)
            ResetTriggerIfPresent(attack.triggerName);

        ResetTriggerIfPresent("Jump");
        ResetTriggerIfPresent("Roll");
        ResetTriggerIfPresent("TakeHit");
        ResetTriggerIfPresent("PhaseChange");
    }


    private void ResetTriggerIfPresent(string parameterName)
    {
        if (animator != null && animatorParameters.Contains(parameterName))
            animator.ResetTrigger(parameterName);
    }


    // --------------------------------------------------
    // LOGGING
    // --------------------------------------------------

    private void Log(string message)
    {
        if (debugLogs)
            Debug.Log(message, this);
    }


    // --------------------------------------------------
    // DEBUG VISUALIZATION
    // --------------------------------------------------

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        BossAttack[] list = { attack1, attack2, attack3, attack4 };
        Color[] colors = { Color.red, Color.magenta, new Color(1f, 0.5f, 0f), Color.cyan };

        Collider2D col = GetComponent<Collider2D>();
        Vector3 center = col != null ? col.bounds.center : transform.position;
        float halfWidth = col != null ? col.bounds.extents.x : 0.5f;

        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null)
                continue;

            Gizmos.color = colors[i];

            float reach = halfWidth + list[i].startRange;
            float y = center.y + i * 0.15f;

            Gizmos.DrawLine(
                new Vector3(center.x - reach, y, center.z),
                new Vector3(center.x + reach, y, center.z)
            );
        }

        if (limitToArena)
        {
            Gizmos.color = Color.green;

            Gizmos.DrawLine(
                new Vector3(arenaMinX, transform.position.y - 3f, 0f),
                new Vector3(arenaMinX, transform.position.y + 3f, 0f)
            );

            Gizmos.DrawLine(
                new Vector3(arenaMaxX, transform.position.y - 3f, 0f),
                new Vector3(arenaMaxX, transform.position.y + 3f, 0f)
            );
        }
    }
}