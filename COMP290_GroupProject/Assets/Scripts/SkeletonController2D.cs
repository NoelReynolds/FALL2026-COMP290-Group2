using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(AudioSource))]
public class SkeletonController2D : MonoBehaviour
{
    public bool isPossessed = true;
    // Explicit terminal/body death signal; the exit does not have to catch a transient flag.
    public static event System.Action<SkeletonController2D, bool> PlayerDied;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDeathListeners() { PlayerDied = null; }
    private void NotifyDeath(bool diedAsGhost)
    {
        var listeners = PlayerDied;
        if (listeners == null) return;
        foreach (System.Action<SkeletonController2D, bool> listener in listeners.GetInvocationList())
        {
            try { listener(this, diedAsGhost); }
            catch (System.Exception ex) { Debug.LogException(ex, this); }
        }
    }

    // ReaperSpawner reads this flag during the post-death ghost escape.
    // Normal voluntary ghost transformations do not start a second chance.
    [System.NonSerialized] public bool isInSecondChance = false;
    [Header("Second Chance Ghost")]
    [Tooltip("Optional existing halo child. Leave empty if another component controls the original halo.")]
    [SerializeField] private GameObject secondChanceHalo;
    [Tooltip("Draw a simple halo if no existing halo child is found. Disable if your original halo is managed elsewhere.")]
    [SerializeField] private bool drawFallbackHalo = true;
    [Tooltip("Seconds to play the skeleton death animation before becoming the halo ghost.")]
    [SerializeField, Min(0f)] private float skeletonDeathAnimationSeconds = 3f;
    [Tooltip("Optional full Animator state path, e.g. Base Layer.GhostIdle. Leave blank to use the normal IsGhost transition.")]
    [SerializeField] private string ghostRecoveryState = "";
    [SerializeField, Min(0f)] private float reaperGraceSeconds = 1f;
    private bool bodyDeathPending;
    private float bodyDeathEndsAt;
    public bool IsBodyDeathPending => bodyDeathPending;
    [Tooltip("Maximum gap between the player and the Reaper body colliders, in world units. Not a pivot-to-pivot distance.")]
    [SerializeField, Min(0.05f)] private float maximumReaperHitDistance = 0.5f;
    [Tooltip("Shared immunity after a Reaper hit, including hits from other Reapers.")]
    [SerializeField, Min(0.1f)] private float reaperHitImmunitySeconds = 0.9f;
    private float reaperDamageAllowedAt;
    private bool warnedUnverifiedReaperDamage;
    private Sprite fallbackHaloSprite;
    private Texture2D fallbackHaloTexture;
    private readonly float ghostTransformDelay = 1f;
    private float ghostTransformTick = 0;
    private float skelGravHolder;
    private float verticalInput;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float runSpeed = 7f;
    [SerializeField] private float jumpForce = 10f;

    [Header("Ground Detection")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckDistance = 0.12f;
    [SerializeField] private float groundCheckWidth = 0.8f;

    [Header("Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animator Parameter Names")]
    [Tooltip("Must match the Trigger name in the Animator window exactly (case-sensitive).")]
    [SerializeField] private string dieTriggerName = "Die";

    [Header("Audio")]
    [Tooltip("Sound played when the skeleton performs Attack 1.")]
    [SerializeField] private AudioClip attack1Sound;

    [Tooltip("Sound played when the skeleton performs Attack 2.")]
    [SerializeField] private AudioClip attack2Sound;

    [Tooltip("Sound played when the skeleton successfully jumps.")]
    [SerializeField] private AudioClip jumpSound;

    [Tooltip("Sound played when the skeleton takes non-fatal damage.")]
    [SerializeField] private AudioClip takeDamageSound;

    [Tooltip("Sound played when the skeleton dies.")]
    [SerializeField] private AudioClip dieSound;

    [Tooltip("Optional sound played when the skeleton first raises its shield.")]
    [SerializeField] private AudioClip shieldSound;

    [Range(0f, 1f)]
    [SerializeField] private float soundEffectVolume = 1f;

    [Header("Health")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField, Min(1)] private int ghostMaxHealth = 20;
    [Tooltip("Skeleton HP restored when the halo ghost reaches a shrine after death.")]
    [SerializeField, Min(1)] private int shrineRecoveryHealth = 40;

    [Header("Combat")]
    [SerializeField] private float attackCooldown = 0.5f;
    [SerializeField] private int attack1Damage = 10;
    [SerializeField] private int attack2Damage = 20;

    [Header("Attack Detection")]
    [SerializeField] private Transform attackPoint;
    [SerializeField] private float attackRange = 0.85f;
    [SerializeField] private float attackForwardOffset = 0.65f;
    [SerializeField] private float attackVerticalOffset = 0.2f;
    [SerializeField] private LayerMask enemyLayer;

    [Header("Knockback")]
    [SerializeField] private float knockbackForce = 5.5f;
    [SerializeField] private float knockbackDuration = 0.25f;
    [SerializeField] private float knockbackDeceleration = 16f;

    private Rigidbody2D rb;
    private Collider2D skeletonCollider;
    private AudioSource audioSource;

    // Optional: the ambrosia moves. Everything below works fine if this is missing.
    private SkeletonAmbrosiaAbilities abilities;

    // All controls (keyboard, mouse, controller) are read through this.
    private SkeletonInput input;

    private float horizontalInput;
    private bool isGrounded;
    private bool isRunning;
    private bool isShielding;
    private bool isDead;

    private int currentHealth;
    // Kept separately from ghost HP so voluntary transformation cannot heal the body.
    private int storedSkeletonHealth;
    private float lastAttackTime;
    private float jumpGroundLockTimer;

    private float knockbackVelocityX;
    private float knockbackTimer;

    private const float JumpGroundLockDuration = 0.15f;

    // Parameter name -> type, built once so we don't allocate every frame.
    private readonly Dictionary<string, AnimatorControllerParameterType> animatorParams =
        new Dictionary<string, AnimatorControllerParameterType>();

    private static readonly int SpeedHash =
        Animator.StringToHash("Speed");

    private static readonly int IsGroundedHash =
        Animator.StringToHash("IsGrounded");

    private static readonly int IsRunningHash =
        Animator.StringToHash("IsRunning");

    private static readonly int IsShieldingHash =
        Animator.StringToHash("IsShielding");

    private static readonly int IsGhostHash =
        Animator.StringToHash("IsGhost");

    private static readonly int Attack1Hash =
        Animator.StringToHash("Attack1");

    private static readonly int Attack2Hash =
        Animator.StringToHash("Attack2");

    private static readonly int TakeHitHash =
        Animator.StringToHash("TakeHit");

    private static readonly int JumpHash =
        Animator.StringToHash("Jump");

    // --------------------------------------------------
    // PUBLIC INFO (used by the ambrosia abilities)
    // --------------------------------------------------

    public bool IsGrounded => isGrounded;

    public bool IsShielding => isShielding;

    public bool IsFacingLeft =>
        spriteRenderer != null && spriteRenderer.flipX;

    // --------------------------------------------------
    // INITIALIZATION
    // --------------------------------------------------

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        skeletonCollider = GetComponent<Collider2D>();
        audioSource = GetComponent<AudioSource>();
        abilities = GetComponent<SkeletonAmbrosiaAbilities>();

        input = GetComponent<SkeletonInput>();
        if (input == null)
            input = gameObject.AddComponent<SkeletonInput>();

        skelGravHolder = rb.gravityScale;

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (animator != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                animatorParams[parameter.name] = parameter.type;
        }

        currentHealth = GetMaxHealth();
        // A player initially spawned in ghost form has an undamaged body by default.
        storedSkeletonHealth = isPossessed ? currentHealth : Mathf.Max(1, maxHealth);
        // Prefer the existing halo; do not replace its art or animation.
        if (secondChanceHalo == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child == transform) continue;
                string n = child.name.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
                if (n == "halo" || n == "ghosthalo" || n == "secondchancehalo" || n == "soulhalo")
                {
                    secondChanceHalo = child.gameObject;
                    break;
                }
            }
        }
        UpdateSecondChanceVisual();

        if (rb.bodyType != RigidbodyType2D.Dynamic)
        {
            Debug.LogWarning(
                "Skeleton Rigidbody2D should use Dynamic Body Type.",
                this
            );
        }

        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Audio clips will play only when requested by this script.
        if (audioSource != null)
        {
            audioSource.playOnAwake = false;

            // Use 2D audio so sound volume does not depend on
            // the distance between the skeleton and the camera.
            audioSource.spatialBlend = 0f;
        }
    }

    // --------------------------------------------------
    // AUDIO
    // --------------------------------------------------

    private void PlaySound(AudioClip clip)
    {
        if (audioSource == null || clip == null)
            return;

        audioSource.PlayOneShot(
            clip,
            soundEffectVolume
        );
    }

    // --------------------------------------------------
    // HELPERS FOR THE AMBROSIA MOVES
    // --------------------------------------------------

    // True while an ambrosia attack is playing or the Nova barrier is up.
    private bool AbilityBusy =>
        abilities != null && abilities.IsBusy;

    // 1 normally. Lower (or 0) while an ambrosia move slows or roots you.
    private float AbilityMoveMultiplier =>
        abilities != null ? abilities.CurrentMoveMultiplier : 1f;

    // --------------------------------------------------
    // UPDATE
    // --------------------------------------------------

    private void Update()
    {
        if (bodyDeathPending)
        {
            if (Time.time >= bodyDeathEndsAt)
                RecoverAsGhostAfterBodyDeath();
            return;
        }
        if (isDead)
            return;

        if (jumpGroundLockTimer > 0f)
            jumpGroundLockTimer -= Time.deltaTime;

        CheckGrounded();

        // The shield is decided BEFORE movement so that raising it
        // stops the skeleton on the same frame (no sliding).
        HandleShield();

        HandleMovementInput();
        HandleJump();
        HandleCombatInput();
        UpdateAnimations();
    }

    // --------------------------------------------------
    // PHYSICS UPDATE
    // --------------------------------------------------

    private void FixedUpdate()
    {
        if (isDead)
            return;

        if (ghostTransformTick > 0) ghostTransformTick -= Time.fixedDeltaTime;

        if (!isPossessed && rb.gravityScale != 0) rb.gravityScale = 0;
        else if (isPossessed) rb.gravityScale = skelGravHolder;

        // Knockback takes priority over regular movement.
        if (knockbackTimer > 0f)
        {
            rb.linearVelocity = new Vector2(
                knockbackVelocityX,
                rb.linearVelocity.y
            );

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

            return;
        }

        // Wraith Lunge: the dash overrides normal movement while it lasts.
        if (isPossessed &&
            abilities != null &&
            abilities.TryGetLungeVelocity(out float lungeVelocityX))
        {
            rb.linearVelocity = new Vector2(
                lungeVelocityX,
                rb.linearVelocity.y
            );

            return;
        }

        float currentSpeed =
            (isRunning ? runSpeed : walkSpeed) * AbilityMoveMultiplier;

        if (isPossessed)
        {
            // horizontalInput is 0 while shielding or rooted by a move,
            // so the skeleton stops instead of sliding.
            rb.linearVelocity = new Vector2(
                horizontalInput * currentSpeed,
                rb.linearVelocity.y
            );
        }
        else
        {
            // Ghost form flies in every direction.
            rb.linearVelocity = new Vector2(
                horizontalInput * currentSpeed,
                verticalInput * currentSpeed
            );
        }
    }

    // --------------------------------------------------
    // GROUND DETECTION
    // --------------------------------------------------

    private void CheckGrounded()
    {
        if (!isPossessed) return;
        if (skeletonCollider == null || jumpGroundLockTimer > 0f)
        {
            isGrounded = false;
            return;
        }

        Bounds bounds = skeletonCollider.bounds;

        Vector2 checkPosition = new Vector2(
            bounds.center.x,
            bounds.min.y - 0.02f
        );

        Vector2 checkSize = new Vector2(
            Mathf.Max(0.05f, bounds.size.x * groundCheckWidth),
            groundCheckDistance
        );

        Collider2D groundCollider = Physics2D.OverlapBox(
            checkPosition,
            checkSize,
            0f,
            groundLayer
        );

        isGrounded = groundCollider != null;
    }

    // --------------------------------------------------
    // MOVEMENT
    // --------------------------------------------------

    private void HandleMovementInput()
    {
        horizontalInput = 0f;
        verticalInput = 0f;

        // You can't walk or turn while the shield is up, or while
        // an ambrosia move roots you (movement multiplier of 0).
        bool canMove = !isShielding && AbilityMoveMultiplier > 0f;

        if (canMove)
            horizontalInput = input.MoveX;

        if (input.TransformHeld && GetAltarDetection() && ghostTransformTick <= 0)
        {
            if (!isPossessed || (isPossessed && isGrounded))
            {
                TransformAtShrine();
            }
        }

        // Up/down only matters in ghost form (W/S or left stick).
        if (!isPossessed) verticalInput = input.MoveY;

        // No running while shielding or using an ambrosia move.
        isRunning =
            input.RunHeld &&
            !isShielding &&
            !AbilityBusy;

        if (canMove && spriteRenderer != null)
        {
            if (horizontalInput < 0f)
                spriteRenderer.flipX = true;
            else if (horizontalInput > 0f)
                spriteRenderer.flipX = false;
        }
    }

    private void TransformAtShrine()
    {
        if (isPossessed)
        {
            // Voluntary change: remember the exact body HP before entering ghost form.
            storedSkeletonHealth = currentHealth;
            isPossessed = false;
            isInSecondChance = false;
            currentHealth = GetMaxHealth();
        }
        else
        {
            // Capture this BEFORE clearing the flag; only a real second chance
            // earns the partial resurrection health.
            bool returningAfterDeath = isInSecondChance;
            isPossessed = true;
            isInSecondChance = false;

            currentHealth = Mathf.Clamp(
                returningAfterDeath ? shrineRecoveryHealth : storedSkeletonHealth,
                1, GetMaxHealth());
            storedSkeletonHealth = currentHealth;
        }

        UpdateSecondChanceVisual();
        ghostTransformTick = ghostTransformDelay;
        Debug.Log($"[Skeleton] Shrine transition: possessed={isPossessed}; HP={currentHealth}/{GetMaxHealth()}.", this);
    }

    // --------------------------------------------------
    // ALTAR DETECTION
    // --------------------------------------------------

    private bool GetAltarDetection()
    {
        GameObject[] altarObjects = GameObject.FindGameObjectsWithTag("Shrine");
        if (altarObjects.Length == 0) return false;

        float dist2closestAltar = 6f;
        for (int i = 0; i < altarObjects.Length; i++)
        {
            float _tempDist = (Mathf.Abs(altarObjects[i].gameObject.transform.position.x - gameObject.transform.position.x) +
                Mathf.Abs(altarObjects[i].gameObject.transform.position.y - gameObject.transform.position.y));
            if (_tempDist < dist2closestAltar)
            {
                dist2closestAltar = _tempDist;
            }
        }

        if (dist2closestAltar <= 5.5f) return true;
        else return false;
    }

    // --------------------------------------------------
    // JUMPING
    // --------------------------------------------------

    private void HandleJump()
    {
        if (!isPossessed) return;
        if (!input.JumpDown)
            return;

        // No jumping while the shield is up or during an ambrosia move.
        if (isShielding || AbilityBusy)
            return;

        if (!isGrounded)
        {
            Debug.Log("Jump blocked: skeleton is not grounded.");
            return;
        }

        rb.linearVelocity = new Vector2(
            rb.linearVelocity.x,
            jumpForce
        );

        isGrounded = false;
        jumpGroundLockTimer = JumpGroundLockDuration;

        if (animator != null &&
            HasParameter(
                "Jump",
                AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(JumpHash);
        }

        // Play only when the jump is successful.
        PlaySound(jumpSound);
    }

    // --------------------------------------------------
    // COMBAT INPUT
    // --------------------------------------------------

    private void HandleCombatInput()
    {
        // Left click (or X) = Attack 1, right click (or Y) = Attack 2.
        // The ambrosia moves live on E / R / F / C and Ctrl.
        if (input.Attack1Down)
            Attack1();

        if (input.Attack2Down)
            Attack2();
    }

    // --------------------------------------------------
    // ATTACK 1
    // --------------------------------------------------

    public void Attack1()
    {
        if (isDead || isShielding || !isPossessed || AbilityBusy)
            return;

        if (Time.time < lastAttackTime + attackCooldown)
            return;

        lastAttackTime = Time.time;

        if (animator != null &&
            HasParameter(
                "Attack1",
                AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(Attack1Hash);
        }

        // Play the attack sound when the attack is accepted,
        // whether or not an enemy is within range.
        PlaySound(attack1Sound);

        Debug.Log("Skeleton Attack 1! Damage: " + attack1Damage);

        DamageEnemiesInRange(attack1Damage);
    }

    // --------------------------------------------------
    // ATTACK 2
    // --------------------------------------------------

    public void Attack2()
    {
        if (isDead || isShielding || !isPossessed || AbilityBusy)
            return;

        if (Time.time < lastAttackTime + attackCooldown)
            return;

        lastAttackTime = Time.time;

        if (animator != null &&
            HasParameter(
                "Attack2",
                AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(Attack2Hash);
        }

        // Play the attack sound when the attack is accepted.
        PlaySound(attack2Sound);

        Debug.Log("Skeleton Attack 2! Damage: " + attack2Damage);

        DamageEnemiesInRange(attack2Damage);
    }

    // --------------------------------------------------
    // ENEMY HIT DETECTION
    // --------------------------------------------------

    private void DamageEnemiesInRange(int damage)
    {
        if (!isPossessed) return;

        Vector2 hitPosition = GetAttackPosition();

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            hitPosition,
            attackRange,
            enemyLayer
        );

        if (hits.Length == 0)
        {
            Debug.Log(
                "Attack missed. No enemies detected. " +
                "Check Attack Point, Attack Range, and Enemy Layer."
            );
            return;
        }

        HashSet<EnemyController2D> damagedEnemies =
            new HashSet<EnemyController2D>();
        HashSet<BossController2D> damagedBosses =
            new HashSet<BossController2D>();

        bool foundDamageTarget = false;

        foreach (Collider2D hit in hits)
        {
            if (hit == null)
                continue;

            // Check bosses first, so a boss never receives both damage paths.
            BossController2D boss =
                hit.GetComponentInParent<BossController2D>();

            if (boss != null)
            {
                if (boss.IsDead() || !damagedBosses.Add(boss))
                    continue;

                foundDamageTarget = true;
                int healthBefore = boss.GetCurrentHealth();
                boss.TakeDamage(damage);
                int healthAfter = boss.GetCurrentHealth();

                Debug.Log(
                    "Skeleton attacked boss " + boss.name +
                    ". Damage applied: " + (healthBefore - healthAfter) +
                    ". Boss health: " + healthAfter +
                    "/" + boss.GetMaxHealth() +
                    (healthBefore == healthAfter
                        ? " (no damage applied; check boss invulnerability)."
                        : "."),
                    boss
                );
                continue;
            }

            EnemyController2D enemy =
                hit.GetComponentInParent<EnemyController2D>();

            if (enemy == null || enemy.IsDead())
                continue;

            if (!damagedEnemies.Add(enemy))
                continue;

            foundDamageTarget = true;
            enemy.TakeDamage(damage);

            Debug.Log(
                "Skeleton hit " + enemy.name +
                " for " + damage + " damage."
            );
        }

        if (!foundDamageTarget)
        {
            Debug.Log(
                "Attack overlapped colliders but found no living " +
                "EnemyController2D or BossController2D target. " +
                "Check that the controller is on the collider object or a parent."
            );
        }
    }

    private Vector2 GetAttackPosition()
    {
        if (attackPoint != null)
            return attackPoint.position;

        float facingDirection = 1f;

        if (spriteRenderer != null && spriteRenderer.flipX)
            facingDirection = -1f;

        return (Vector2)transform.position +
               new Vector2(
                   facingDirection * attackForwardOffset,
                   attackVerticalOffset
               );
    }

    // --------------------------------------------------
    // SHIELD
    // --------------------------------------------------

    // The shield only works while you are standing on the ground and not
    // using an ambrosia move. Raising it roots you in place: HandleMovementInput
    // ignores A/D while isShielding is true, so there is no sliding.
    private void HandleShield()
    {
        // Remember the previous state so the sound plays once
        // when the shield is raised, not every frame it is held.
        bool wasShielding = isShielding;

        isShielding =
            isPossessed &&
            isGrounded &&
            !AbilityBusy &&
            input.ShieldHeld;

        if (animator != null &&
            HasParameter(
                "IsShielding",
                AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(IsShieldingHash, isShielding);
        }

        // Play the optional shield sound only when shielding starts.
        if (isShielding && !wasShielding)
        {
            PlaySound(shieldSound);
        }
    }

    // --------------------------------------------------
    // HEALTH AND DAMAGE
    // --------------------------------------------------

    // Retains compatibility with existing calls that only
    // provide damage and do not provide an attacker's position.
    public void TakeDamage(int damage)
    {
        float facingDirection = 1f;

        if (spriteRenderer != null && spriteRenderer.flipX)
            facingDirection = -1f;

        Vector2 estimatedSourcePosition =
            (Vector2)transform.position -
            new Vector2(facingDirection, 0f);

        TakeDamage(damage, estimatedSourcePosition);
    }

    // Called by an enemy that knows its own position.
    public void TakeDamage(int damage, Vector2 sourcePosition)
    {
        ApplyDamage(damage, sourcePosition, false);
    }

    // Old position-only calls cannot establish that a Reaper actually reached us.
    // Preserve the signature for older scripts, but reject unverified damage.
    public void TakeReaperDamage(int damage, Vector2 sourcePosition)
    {
        if (!warnedUnverifiedReaperDamage && !isPossessed && isInSecondChance)
        {
            warnedUnverifiedReaperDamage = true;
            Debug.LogWarning("[Reaper V1.2] Blocked legacy position-only damage. Use ReaperGhostDamage2D on the actual spawned Reaper prefab.", this);
        }
    }

    public bool TryTakeReaperDamage(int damage, ReaperGhostDamage2D source)
    {
        if (damage <= 0 || isPossessed || !isInSecondChance || isDead ||
            !isActiveAndEnabled || Time.timeScale <= 0f || Time.time < reaperDamageAllowedAt || source == null)
            return false;
        if (!source.CanReach(this, out Vector2 origin, out float distance) ||
            distance > Mathf.Max(0.05f, maximumReaperHitDistance))
            return false;
        reaperDamageAllowedAt = Time.time + Mathf.Max(0.1f, reaperHitImmunitySeconds);
        int before = currentHealth;
        ApplyDamage(damage, origin, true);
        if (source.LogHits) Debug.Log($"[Reaper V1.3] Accepted hit from {source.name} (ID {source.GetInstanceID()}) at {source.transform.position}, body gap {distance:F2}, player {transform.position}: HP {before} -> {currentHealth}.", source);
        return currentHealth < before;
    }

    // Explicit debug-only test path for the EndGoal Inspector context menu.
    internal void DebugKillSecondChanceGhost()
    {
        if (Application.isPlaying && Debug.isDebugBuild && !isPossessed && isInSecondChance && !isDead)
            DieInternal();
    }

    private void ApplyDamage(int damage, Vector2 sourcePosition, bool fromReaper)
    {
        if (isDead || damage <= 0)
            return;
        if (!isPossessed && isInSecondChance && !fromReaper)
            return;

        // Nothing can hurt the skeleton during the Wraith Lunge dash.
        if (isPossessed && abilities != null && abilities.IsInvulnerable)
            return;

        // The Ambrosia Nova barrier absorbs everything:
        // no damage and no knockback.
        if (isPossessed && abilities != null && abilities.TryAbsorbHit())
        {
            Debug.Log("Ambrosia Nova absorbed the attack!");
            return;
        }

        // The normal shield blocks both damage and knockback.
        if (isPossessed && isShielding)
        {
            Debug.Log("Skeleton blocked the attack!");
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        bool fatal = currentHealth <= 0;

        Debug.Log(
            "Skeleton took " + damage +
            " damage. Health: " + currentHealth +
            "/" + GetMaxHealth()
        );

        // Super armor (the Eruption): you still take damage, but you
        // aren't staggered or knocked back out of the attack.
        bool armored =
            !fatal && isPossessed && abilities != null && abilities.HasSuperArmor;

        // Don't play the hit reaction on the killing blow.
        if (!fatal && !armored &&
            animator != null &&
            HasParameter(
                "TakeHit",
                AnimatorControllerParameterType.Trigger))
        {
            animator.SetTrigger(TakeHitHash);
        }

        if (!armored)
            ApplyKnockback(sourcePosition);

        if (fatal)
        {
            // Die() plays the death sound for a fatal hit.
            // This avoids playing the regular damage sound
            // at the same time as the death sound.
            DieInternal();
        }
        else
        {
            // Getting hit cancels an interruptible ambrosia attack.
            if (!armored && abilities != null)
                abilities.InterruptAttack();

            // Play the regular damage sound for non-fatal hits.
            PlaySound(takeDamageSound);
        }
    }

    private void ApplyKnockback(Vector2 sourcePosition)
    {
        if (rb == null || isDead)
            return;

        float difference =
            transform.position.x - sourcePosition.x;

        float direction;

        if (Mathf.Abs(difference) > 0.01f)
        {
            // Push the skeleton away from the attacker.
            direction = Mathf.Sign(difference);
        }
        else
        {
            // If both characters occupy nearly the same X
            // position, use the skeleton's facing direction.
            direction =
                spriteRenderer != null && spriteRenderer.flipX
                ? -1f
                : 1f;
        }

        knockbackVelocityX = direction * knockbackForce;
        knockbackTimer = knockbackDuration;

        // Clear the old horizontal velocity.
        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        Debug.Log(
            "Skeleton received knockback. Direction: " +
            direction + ", force: " + knockbackVelocityX
        );
    }

    // --------------------------------------------------
    // HEALING
    // --------------------------------------------------

    public void Heal(int amount)
    {
        if (isDead || amount <= 0)
            return;

        currentHealth = Mathf.Min(
            GetMaxHealth(),
            currentHealth + amount
        );

        Debug.Log(
            "Skeleton healed. Health: " +
            currentHealth + "/" + GetMaxHealth()
        );
    }

    public int GetCurrentHealth()
    {
        return currentHealth;
    }

    public int GetMaxHealth()
    {
        return Mathf.Max(1, isPossessed ? maxHealth : ghostMaxHealth);
    }

    // --------------------------------------------------
    // DEATH STATUS
    // --------------------------------------------------

    public bool IsDead()
    {
        return isDead;
    }

    // --------------------------------------------------
    // DEATH
    // --------------------------------------------------

    public void Die()
    {
        // Legacy enemy scripts may call Die directly rather than TakeDamage.
        // A halo ghost can only be killed through the Reaper damage path.
        if (!isPossessed && isInSecondChance) return;
        DieInternal();
    }

    private void DieInternal()
    {
        if (isDead) return;

        // Body loss is a temporary death, not Game Over. The controller owns
        // the animation delay; the exit and Reaper spawner cannot skip it.
        if (isPossessed)
        {
            BeginBodyDeath();
            return;
        }

        isDead = true;
        currentHealth = 0;
        isInSecondChance = false;
        horizontalInput = 0f;
        verticalInput = 0f;
        isShielding = false;
        isRunning = false;
        knockbackVelocityX = 0f;
        knockbackTimer = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (abilities != null) abilities.CancelAll();
        if (animator != null)
        {
            if (HasParameter("TakeHit", AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(TakeHitHash);
            if (HasParameter("IsShielding", AnimatorControllerParameterType.Bool))
                animator.SetBool(IsShieldingHash, false);
        }
        UpdateSecondChanceVisual();
        FireTrigger(dieTriggerName);
        PlaySound(dieSound);
        Debug.Log("[SecondChance] Ghost died. Requesting Game Over.", this);
        NotifyDeath(true);
    }

    private void BeginBodyDeath()
    {
        isDead = true;
        bodyDeathPending = true;
        bodyDeathEndsAt = Time.time + Mathf.Max(0f, skeletonDeathAnimationSeconds);
        currentHealth = 0;
        storedSkeletonHealth = 0;
        isInSecondChance = false;
        horizontalInput = verticalInput = 0f;
        isShielding = isRunning = false;
        knockbackTimer = knockbackVelocityX = 0f;
        if (abilities != null) abilities.CancelAll();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (animator != null)
        {
            if (HasParameter("TakeHit", AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(TakeHitHash);
            if (HasParameter("Attack1", AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(Attack1Hash);
            if (HasParameter("Attack2", AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(Attack2Hash);
            if (HasParameter("Jump", AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(JumpHash);
            if (HasParameter("IsShielding", AnimatorControllerParameterType.Bool)) animator.SetBool(IsShieldingHash, false);
            UpdateAnimations();
            if (HasParameter(dieTriggerName, AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(dieTriggerName);
        }
        UpdateSecondChanceVisual();
        FireTrigger(dieTriggerName);
        PlaySound(dieSound);
        Debug.Log($"[SecondChance V1.3] Skeleton death animation for {skeletonDeathAnimationSeconds:F1}s.", this);
    }

    // Older scene callers can still request recovery, but cannot bypass the delay.
    public void RecoverAsGhostAfterBodyDeath()
    {
        if (!isPossessed || !bodyDeathPending || Time.time < bodyDeathEndsAt) return;
        bodyDeathPending = false;
        EnterSecondChanceGhost();
        NotifyDeath(false);
    }

    private void EnterSecondChanceGhost()
    {
        if (abilities != null) abilities.CancelAll();
        isPossessed = false;
        isInSecondChance = true;
        isDead = false;
        currentHealth = GetMaxHealth();
        reaperDamageAllowedAt = Time.time + Mathf.Max(0f, reaperGraceSeconds);
        horizontalInput = 0f;
        verticalInput = 0f;
        isShielding = false;
        isRunning = false;
        isGrounded = false;
        jumpGroundLockTimer = 0f;
        knockbackTimer = 0f;
        knockbackVelocityX = 0f;
        ghostTransformTick = ghostTransformDelay;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
        }
        if (animator != null)
        {
            // Leave the death state even if it has no outgoing transition.
            // Rebind returns to the default state, then the same IsGhost
            // parameter used by a shrine selects the ghost animation.
            animator.Rebind();
            if (HasParameter(dieTriggerName, AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(dieTriggerName);
            if (HasParameter("TakeHit", AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(TakeHitHash);
            if (HasParameter("Attack1", AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(Attack1Hash);
            if (HasParameter("Attack2", AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(Attack2Hash);
            if (HasParameter("Jump", AnimatorControllerParameterType.Trigger))
                animator.ResetTrigger(JumpHash);
            if (HasParameter("IsShielding", AnimatorControllerParameterType.Bool))
                animator.SetBool(IsShieldingHash, false);
            UpdateAnimations();
            UpdateSecondChanceVisual();
            if (!string.IsNullOrWhiteSpace(ghostRecoveryState))
            {
                int state = Animator.StringToHash(ghostRecoveryState);
                if (animator.HasState(0, state)) animator.Play(state, 0, 0f);
                else Debug.LogWarning("[SecondChance V1.3] Ghost Recovery State not found: " + ghostRecoveryState, this);
            }
            animator.Update(0f);
        }
        UpdateSecondChanceVisual();
        Debug.Log($"[SecondChance] Body lost. Live halo ghost HP={currentHealth}/{GetMaxHealth()}; Reapers enabled.", this);
    }

    private void UpdateSecondChanceVisual()
    {
        bool show = !isPossessed && isInSecondChance && !isDead;
        if (animator != null)
        {
            foreach (string parameter in new[] { "IsInSecondChance", "IsSecondChance", "SecondChance" })
                if (HasParameter(parameter, AnimatorControllerParameterType.Bool))
                    animator.SetBool(parameter, show);
        }
        if (show && secondChanceHalo == null && drawFallbackHalo)
            CreateFallbackHalo();
        if (secondChanceHalo != null && secondChanceHalo != gameObject &&
            secondChanceHalo.transform.IsChildOf(transform))
            secondChanceHalo.SetActive(show);
    }

    private void CreateFallbackHalo()
    {
        // A lightweight runtime sprite needs no new prefab, shader or asset.
        const int size = 96;
        fallbackHaloTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        fallbackHaloTexture.filterMode = FilterMode.Bilinear;
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - size * .5f;
                float dy = y + .5f - size * .5f;
                float distance = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 39f);
                float alpha = Mathf.Max(Mathf.Clamp01((2.8f - distance) / 1.2f),
                                        .35f * Mathf.Clamp01((6f - distance) / 4f));
                pixels[y * size + x] = new Color32(255, 222, 120, (byte)(alpha * 255f));
            }
        fallbackHaloTexture.SetPixels32(pixels);
        fallbackHaloTexture.Apply();
        fallbackHaloSprite = Sprite.Create(fallbackHaloTexture,
            new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        GameObject halo = new GameObject("SecondChanceHalo_Runtime");
        halo.transform.SetParent(transform, false);
        SpriteRenderer haloRenderer = halo.AddComponent<SpriteRenderer>();
        haloRenderer.sprite = fallbackHaloSprite;
        if (spriteRenderer != null)
        {
            haloRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
            haloRenderer.sortingOrder = spriteRenderer.sortingOrder + 1;
        }
        Bounds bounds = skeletonCollider != null ? skeletonCollider.bounds : new Bounds(transform.position, Vector3.one);
        halo.transform.localPosition = transform.InverseTransformPoint(bounds.center);
        float diameter = Mathf.Max(.6f, Mathf.Max(bounds.size.x, bounds.size.y)) * 1.65f;
        Vector3 scale = transform.lossyScale;
        halo.transform.localScale = new Vector3(diameter / Mathf.Max(.001f, Mathf.Abs(scale.x)),
            diameter / Mathf.Max(.001f, Mathf.Abs(scale.y)), 1f);
        secondChanceHalo = halo;
    }

    private void OnDestroy()
    {
        if (fallbackHaloSprite != null) Destroy(fallbackHaloSprite);
        if (fallbackHaloTexture != null) Destroy(fallbackHaloTexture);
    }

    // Sets a trigger and warns in the Console if the name is wrong.
    private void FireTrigger(string triggerName)
    {
        if (animator == null)
        {
            Debug.LogWarning("No Animator assigned or found on the skeleton.", this);
            return;
        }

        if (!HasParameter(triggerName, AnimatorControllerParameterType.Trigger))
        {
            Debug.LogWarning(
                $"Animator has no Trigger named '{triggerName}'. " +
                "Check spelling and capitalization.",
                this
            );
            return;
        }

        animator.SetTrigger(triggerName);
    }

    // --------------------------------------------------
    // ANIMATIONS
    // --------------------------------------------------

    private void UpdateAnimations()
    {
        if (animator == null)
            return;

        if (HasParameter(
            "IsGhost",
            AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(IsGhostHash, !isPossessed);
        }

        if (HasParameter(
            "Speed",
            AnimatorControllerParameterType.Float))
        {
            float animationSpeed =
                Mathf.Abs(horizontalInput) *
                (isRunning ? runSpeed : walkSpeed);

            // Reflect actual horizontal motion during knockback
            // so the Speed parameter doesn't report normal
            // walking while the character is being pushed.
            if (knockbackTimer > 0f && rb != null)
                animationSpeed = Mathf.Abs(rb.linearVelocity.x);

            animator.SetFloat(SpeedHash, animationSpeed);
        }

        if (HasParameter(
            "IsGrounded",
            AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(IsGroundedHash, isGrounded);
        }

        if (HasParameter(
            "IsRunning",
            AnimatorControllerParameterType.Bool))
        {
            animator.SetBool(IsRunningHash, isRunning);
        }
    }

    // --------------------------------------------------
    // ANIMATOR PARAMETER VALIDATION
    // --------------------------------------------------

    private bool HasParameter(
        string parameterName,
        AnimatorControllerParameterType parameterType)
    {
        return animatorParams.TryGetValue(parameterName, out var foundType) &&
               foundType == parameterType;
    }

    // --------------------------------------------------
    // GIZMOS
    // --------------------------------------------------

    private void OnDrawGizmosSelected()
    {
        Collider2D col = GetComponent<Collider2D>();

        if (col != null)
        {
            Bounds bounds = col.bounds;

            Vector2 checkPosition = new Vector2(
                bounds.center.x,
                bounds.min.y - 0.02f
            );

            Vector2 checkSize = new Vector2(
                Mathf.Max(0.05f, bounds.size.x * groundCheckWidth),
                groundCheckDistance
            );

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(checkPosition, checkSize);
        }

        Vector2 hitPosition = GetAttackPosition();

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(hitPosition, attackRange);
    }
}
