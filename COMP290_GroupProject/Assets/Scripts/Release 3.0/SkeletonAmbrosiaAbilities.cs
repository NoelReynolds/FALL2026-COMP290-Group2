using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum HitShape { Circle, Box }

[DisallowMultipleComponent]
[RequireComponent(typeof(SkeletonController2D))]
[RequireComponent(typeof(AmbrosiaMeter))]
public class SkeletonAmbrosiaAbilities : MonoBehaviour
{
    // ------------------------------------------------------------------
    // SETTINGS CLASSES (these show up as foldouts in the Inspector)
    // ------------------------------------------------------------------

    [System.Serializable]
    public class AbilityEffect
    {
        [Tooltip("The effect sheet from Art/Effects. Do NOT slice it. Just drag the image in.")]
        public Texture2D sheet;

        [Tooltip("Width of ONE frame in pixels.")]
        public int frameWidth = 128;

        [Tooltip("Height of the sheet in pixels.")]
        public int frameHeight = 100;

        public float fps = 12f;

        [Tooltip("Seconds after pressing the key before the effect appears.")]
        public float spawnDelay = 0.25f;

        [Tooltip("Nudge in pixels. X = further forward, Y = up.")]
        public Vector2 offsetPixels = Vector2.zero;

        [Tooltip("Draw order relative to the skeleton. 1 = in front of it.")]
        public int sortingOffset = 1;

        [HideInInspector] public Sprite[] frames;
        [HideInInspector] public float framesPpu;
    }

    [System.Serializable]
    public class AttackAbility
    {
        public string abilityName = "Attack";
        [Tooltip("Which upgrade unlocks this move.")]
        public AmbrosiaMove move = AmbrosiaMove.Slash;
        [Tooltip("Which key (or RB + face button) triggers it.")]
        public AbilitySlot slot = AbilitySlot.E;

        [Tooltip("Name of the TRIGGER parameter in the Animator (case-sensitive).")]
        public string animatorTrigger = "AmbrosiaSlash";

        [Header("Ambrosia")]
        [Tooltip("Ambrosia spent each time you use this attack.")]
        public float ambrosiaCost = 15f;

        [Header("Damage")]
        [Tooltip("Damage dealt by each hit.")]
        public int damagePerHit = 30;

        [Tooltip("How many times the attack hits. Total damage = Damage Per Hit x Hits.")]
        [Min(1)] public int hits = 1;

        [Tooltip("Seconds after pressing the key until the FIRST hit lands. Match this to the animation.")]
        public float firstHitDelay = 0.33f;

        [Tooltip("Seconds between hits (only matters if Hits is more than 1).")]
        public float timeBetweenHits = 0.17f;

        [Header("Timing")]
        [Tooltip("How long the animation plays (frames / sample rate). 8 frames at 12 = 0.67")]
        public float castDuration = 0.67f;

        [Tooltip("Extra seconds before you can use this attack again.")]
        public float cooldown = 0.3f;

        [Tooltip("Movement speed while casting. 0 = rooted in place, 1 = full speed.")]
        [Range(0f, 1f)] public float moveSpeedMultiplier = 0f;

        [Tooltip("If ON, getting hit cancels the attack. If OFF the skeleton has super armor: " +
                 "it still takes damage but isn't knocked back or interrupted.")]
        public bool interruptible = true;

        [Header("Lunge (dash forward while attacking)")]
        public bool lunges = false;
        [Tooltip("Seconds after pressing the key before the dash starts.")]
        public float lungeDelay = 0.08f;
        [Tooltip("How long the dash takes.")]
        public float lungeDuration = 0.15f;
        [Tooltip("How far the skeleton travels, in world units. It ends up exactly this far " +
                 "from where it started (unless a wall stops it).")]
        public float lungeDistance = 1.75f;
        [Tooltip("Enemies can't hurt you while the dash is happening.")]
        public bool invulnerableDuringLunge = true;
        [Tooltip("Leave fading ghost copies of the skeleton behind during the dash.")]
        public bool afterimages = false;
        public float afterimageInterval = 0.03f;
        public float afterimageLife = 0.3f;
        public Color afterimageColor = new Color(0.45f, 0.35f, 1f, 0.6f);

        [Header("Hit Area")]
        public HitShape shape = HitShape.Circle;
        [Tooltip("Offset from the skeleton. X flips automatically when facing left.")]
        public Vector2 hitOffset = new Vector2(0.9f, 0.2f);
        public float hitRadius = 1.2f;
        public Vector2 hitBoxSize = new Vector2(3.8f, 2f);

        [Header("Effect (plays in front of the skeleton)")]
        public AbilityEffect effect = new AbilityEffect();

        [Tooltip("ON = the damage area automatically matches the effect image, so what you see " +
                 "is what hurts. The Hit Area settings above are then ignored.")]
        public bool hitAreaFromEffect = false;

        [Tooltip("Shrink or grow the damage area compared with the effect image.")]
        public Vector2 effectHitScale = Vector2.one;

        [Header("Audio (optional)")]
        public AudioClip castSound;
        public AudioClip hitSound;

        [HideInInspector] public float readyTime;
    }

    [System.Serializable]
    public class BarrierAbility
    {
        public string abilityName = "Ambrosia Nova";

        [Tooltip("Name of the BOOL parameter in the Animator (case-sensitive).")]
        public string animatorBool = "IsCasting2";

        [Header("Ambrosia")]
        [Tooltip("Ambrosia drained every second while the barrier is up.")]
        public float drainPerSecond = 15f;

        [Tooltip("Meter must have at least this much to raise the barrier.")]
        public float minAmbrosiaToStart = 10f;

        [Tooltip("Extra ambrosia lost each time the barrier absorbs a hit. " +
                 "If you can't afford it, the barrier shatters.")]
        public float drainPerBlockedHit = 3f;

        [Header("Barrier")]
        [Tooltip("Movement speed while the barrier is up. The normal Q shield is 0 (can't move).")]
        [Range(0f, 1f)] public float moveSpeedMultiplier = 0.5f;

        [Header("Aura Damage (hurts enemies near you)")]
        [Tooltip("Damage per second to every enemy inside the aura.")]
        public float auraDamagePerSecond = 20f;
        public float auraTickInterval = 0.25f;
        public Vector2 auraOffset = new Vector2(0f, 0.3f);
        public float auraRadius = 2.2f;

        [Header("Audio (optional)")]
        public AudioClip startSound;
        public AudioClip loopSound;
        public AudioClip blockSound;

        [HideInInspector] public float tickTimer;
        [HideInInspector] public float damageBuffer;
    }

    // ------------------------------------------------------------------
    // INSPECTOR FIELDS
    // ------------------------------------------------------------------

    [Header("Unlocking")]
    [Tooltip("ON = moves must be bought in the upgrade menu first. " +
             "Turn OFF to test every move without buying.")]
    [SerializeField] private bool requireUnlock = true;

    [Header("Attacks")]
    [SerializeField]
    private AttackAbility ambrosiaSlash = new AttackAbility
    {
        abilityName = "Ambrosia Slash",
        move = AmbrosiaMove.Slash,
        slot = AbilitySlot.E,
        animatorTrigger = "AmbrosiaSlash",
        ambrosiaCost = 15f,
        damagePerHit = 30,
        hits = 1,
        firstHitDelay = 0.33f,
        castDuration = 0.67f,
        cooldown = 0.3f,
        moveSpeedMultiplier = 0f,
        interruptible = true,
        shape = HitShape.Circle,
        hitOffset = new Vector2(0.9f, 0.2f),
        hitRadius = 1.2f
    };

    [SerializeField]
    private AttackAbility wraithLunge = new AttackAbility
    {
        abilityName = "Wraith Lunge",
        move = AmbrosiaMove.WraithLunge,
        slot = AbilitySlot.R,
        animatorTrigger = "WraithLunge",
        ambrosiaCost = 20f,
        damagePerHit = 28,
        hits = 2,
        firstHitDelay = 0.12f,
        timeBetweenHits = 0.1f,
        castDuration = 0.33f,
        cooldown = 1.0f,
        moveSpeedMultiplier = 0f,
        interruptible = false,
        lunges = true,
        lungeDelay = 0.08f,
        lungeDuration = 0.15f,
        lungeDistance = 1.75f,
        invulnerableDuringLunge = true,
        afterimages = true,
        shape = HitShape.Circle,
        hitOffset = new Vector2(0.8f, 0.3f),
        hitRadius = 1.3f
    };

    [SerializeField]
    private AttackAbility bansheeShriek = new AttackAbility
    {
        abilityName = "Banshee Shriek",
        move = AmbrosiaMove.BansheeShriek,
        slot = AbilitySlot.F,
        animatorTrigger = "BansheeShriek",
        ambrosiaCost = 25f,
        damagePerHit = 18,
        hits = 3,
        firstHitDelay = 0.25f,
        timeBetweenHits = 0.09f,
        castDuration = 0.67f,
        cooldown = 1.5f,
        moveSpeedMultiplier = 0f,
        interruptible = true,
        shape = HitShape.Box,
        hitOffset = new Vector2(3.2f, 0.8f),
        hitBoxSize = new Vector2(4.8f, 2.4f),
        effect = new AbilityEffect { frameWidth = 150, frameHeight = 140, fps = 12f, spawnDelay = 0.17f },
        hitAreaFromEffect = true,
        effectHitScale = new Vector2(0.9f, 0.8f)
    };

    [SerializeField]
    private AttackAbility ambrosiaEruption = new AttackAbility
    {
        abilityName = "Ambrosia Eruption",
        move = AmbrosiaMove.Eruption,
        slot = AbilitySlot.C,
        animatorTrigger = "AmbrosiaEruption",
        ambrosiaCost = 40f,
        damagePerHit = 25,
        hits = 3,
        firstHitDelay = 0.33f,
        timeBetweenHits = 0.14f,
        castDuration = 0.85f,
        cooldown = 2.0f,
        moveSpeedMultiplier = 0f,
        interruptible = false,
        shape = HitShape.Box,
        hitOffset = new Vector2(2.3f, 0.9f),
        hitBoxSize = new Vector2(3.8f, 2.0f),
        effect = new AbilityEffect { frameWidth = 128, frameHeight = 100, fps = 12f, spawnDelay = 0.25f },
        hitAreaFromEffect = true,
        effectHitScale = new Vector2(1f, 0.9f)
    };

    [Header("Special Shield (Ctrl / LB + RB)")]
    [SerializeField] private BarrierAbility ambrosiaNova = new BarrierAbility();

    [Header("Targets")]
    [SerializeField] private LayerMask enemyLayer;

    [Range(0f, 1f)]
    [SerializeField] private float soundVolume = 1f;

    // ------------------------------------------------------------------
    // PUBLIC API (used by SkeletonController2D)
    // ------------------------------------------------------------------

    public bool IsBusy => currentAttack != null || barrierActive;

    public bool BarrierActive => barrierActive;

    public bool HasSuperArmor => currentAttack != null && !currentAttack.interruptible;

    public bool IsInvulnerable => InLungeWindow() && currentAttack.invulnerableDuringLunge;

    public float CurrentMoveMultiplier
    {
        get
        {
            if (currentAttack != null) return currentAttack.moveSpeedMultiplier;
            if (barrierActive) return ambrosiaNova.moveSpeedMultiplier;
            return 1f;
        }
    }

    public bool TryGetLungeVelocity(out float velocityX)
    {
        velocityX = 0f;
        if (!InLungeWindow()) return false;

        if (!lungeStarted)
        {
            lungeStarted = true;
            lungeStartX = transform.position.x;
            lungeDirection = controller.IsFacingLeft ? -1f : 1f;
        }

        float remaining = currentAttack.lungeDistance - Mathf.Abs(transform.position.x - lungeStartX);

        if (remaining <= 0.001f) return true;

        float speed = currentAttack.lungeDistance / Mathf.Max(0.05f, currentAttack.lungeDuration) * 1.25f;
        float maxStep = remaining / Mathf.Max(0.001f, Time.fixedDeltaTime);

        velocityX = lungeDirection * Mathf.Min(speed, maxStep);
        return true;
    }

    // ------------------------------------------------------------------
    // PRIVATE STATE
    // ------------------------------------------------------------------

    private SkeletonController2D controller;
    private SkeletonInput input;
    private AmbrosiaMeter meter;
    private Animator animator;
    private AudioSource sfxSource;
    private AudioSource loopSource;

    private readonly Dictionary<string, AnimatorControllerParameterType> animatorParams =
        new Dictionary<string, AnimatorControllerParameterType>();
    private readonly HashSet<string> warnedParams = new HashSet<string>();

    private AttackAbility[] attacks;
    private AttackAbility currentAttack;
    private Coroutine attackRoutine;
    private float attackTime;
    private bool barrierActive;

    private SpriteRenderer bodyRenderer;
    private bool lungeStarted;
    private float lungeStartX;
    private float lungeDirection = 1f;

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------

    private void Awake()
    {
        controller = GetComponent<SkeletonController2D>();
        meter = GetComponent<AmbrosiaMeter>();
        animator = GetComponentInChildren<Animator>();
        bodyRenderer = GetComponentInChildren<SpriteRenderer>();

        input = GetComponent<SkeletonInput>();
        if (input == null) input = gameObject.AddComponent<SkeletonInput>();

        attacks = new[] { ambrosiaSlash, wraithLunge, bansheeShriek, ambrosiaEruption };

        // Own audio sources on a child so we never fight the controller's.
        var audioHolder = new GameObject("AmbrosiaAudio");
        audioHolder.transform.SetParent(transform, false);

        sfxSource = audioHolder.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;

        loopSource = audioHolder.AddComponent<AudioSource>();
        loopSource.playOnAwake = false;
        loopSource.spatialBlend = 0f;
        loopSource.loop = true;

        if (animator != null)
            foreach (var p in animator.parameters)
                animatorParams[p.name] = p.type;
    }

    private void OnDisable()
    {
        CancelAll();
    }

    // ------------------------------------------------------------------
    // UPDATE / INPUT
    // ------------------------------------------------------------------

    private void Update()
    {
        // Moves are for the possessed skeleton only.
        if (controller.IsDead() || !controller.isPossessed)
        {
            CancelAll();
            return;
        }

        if (barrierActive)
        {
            if (!input.NovaHeld) StopBarrier();
            else ChannelBarrier();
            return;
        }

        if (currentAttack != null) return;   // mid-attack: ignore other keys

        if (input.NovaDown)
        {
            TryStartBarrier();
            return;
        }

        foreach (AttackAbility a in attacks)
        {
            if (input.AbilityDown(a.slot))
            {
                TryStartAttack(a);
                break;
            }
        }
    }

    // True if the player may use this move (bought it, or unlocking is switched off).
    private bool IsAllowed(AmbrosiaMove move)
    {
        if (!requireUnlock) return true;

        var upgrades = AmbrosiaUpgradeManager.Instance;
        if (upgrades == null || upgrades.IsUnlocked(move)) return true;

        upgrades.NotifyLocked(move);   // the menu shows a "locked" message
        return false;
    }

    // ------------------------------------------------------------------
    // ATTACKS: set cost per use
    // ------------------------------------------------------------------

    private void TryStartAttack(AttackAbility a)
    {
        if (!IsAllowed(a.move)) return;
        if (Time.time < a.readyTime) return;
        if (!meter.TrySpend(a.ambrosiaCost)) return;

        currentAttack = a;
        attackRoutine = StartCoroutine(AttackRoutine(a));
    }

    private IEnumerator AttackRoutine(AttackAbility a)
    {
        SetTrigger(a.animatorTrigger);
        PlaySound(a.castSound);

        float hitGap = Mathf.Max(0.02f, a.timeBetweenHits);
        float lastHitTime = a.firstHitDelay + (Mathf.Max(1, a.hits) - 1) * hitGap;
        float endTime = Mathf.Max(a.castDuration, lastHitTime + 0.05f);

        attackTime = 0f;
        lungeStarted = false;
        float nextHit = a.firstHitDelay;
        int hitsDone = 0;
        bool effectSpawned = false;
        float nextGhost = 0f;

        if (a.hitAreaFromEffect && (a.effect == null || a.effect.sheet == null))
            WarnOnce(a.abilityName + ": no effect sheet assigned, so the Hit Area settings are used instead.");

        while (attackTime < endTime)
        {
            // The effect appears in front of the skeleton at its spawn time.
            if (!effectSpawned && a.effect != null && a.effect.sheet != null &&
                attackTime >= a.effect.spawnDelay)
            {
                effectSpawned = true;
                SpawnEffect(a);
            }

            // Fading ghost copies while dashing.
            if (a.afterimages && InLungeWindow() && attackTime >= nextGhost)
            {
                SpriteSheetEffect.Ghost(bodyRenderer, a.afterimageColor, a.afterimageLife);
                nextGhost = attackTime + Mathf.Max(0.01f, a.afterimageInterval);
            }

            while (hitsDone < a.hits && attackTime >= nextHit)
            {
                if (DealAttackHit(a) > 0)
                    PlaySound(a.hitSound);

                hitsDone++;
                nextHit += hitGap;
            }

            attackTime += Time.deltaTime;
            yield return null;
        }

        a.readyTime = Time.time + a.cooldown;
        currentAttack = null;
        attackRoutine = null;
    }

    private bool InLungeWindow()
    {
        return currentAttack != null &&
               currentAttack.lunges &&
               attackTime >= currentAttack.lungeDelay &&
               attackTime <= currentAttack.lungeDelay + currentAttack.lungeDuration;
    }

    private int DealAttackHit(AttackAbility a)
    {
        Collider2D[] found;

        if (TryGetEffectBox(a, out Vector2 effectCenter, out Vector2 effectSize))
        {
            // Damage area = the effect image, so what you see is what hurts.
            found = Physics2D.OverlapBoxAll(effectCenter, effectSize, 0f, enemyLayer);
        }
        else
        {
            Vector2 center = GetWorldPoint(a.hitOffset);

            found = a.shape == HitShape.Circle
                ? Physics2D.OverlapCircleAll(center, a.hitRadius, enemyLayer)
                : Physics2D.OverlapBoxAll(center, a.hitBoxSize, 0f, enemyLayer);
        }

        return DamageEnemies(found, a.damagePerHit);
    }

    public void InterruptAttack()
    {
        if (currentAttack == null || !currentAttack.interruptible) return;
        EndAttackEarly();
    }

    private void EndAttackEarly()
    {
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = null;

        if (currentAttack != null)
        {
            ResetTrigger(currentAttack.animatorTrigger);
            currentAttack.readyTime = Time.time + currentAttack.cooldown;
            currentAttack = null;
        }
    }

    // ------------------------------------------------------------------
    // BARRIER (Nova): drains over time while held
    // ------------------------------------------------------------------

    private void TryStartBarrier()
    {
        if (!IsAllowed(AmbrosiaMove.Nova)) return;

        var n = ambrosiaNova;

        if (meter.Current < n.minAmbrosiaToStart || meter.IsEmpty)
        {
            meter.NotifyInsufficient();
            return;
        }

        barrierActive = true;
        n.tickTimer = 0f;
        n.damageBuffer = 0f;

        SetBool(n.animatorBool, true);
        PlaySound(n.startSound);

        if (n.loopSound != null)
        {
            loopSource.clip = n.loopSound;
            loopSource.volume = soundVolume;
            loopSource.Play();
        }
    }

    private void ChannelBarrier()
    {
        var n = ambrosiaNova;
        float dt = Time.deltaTime;

        bool paid = meter.Drain(n.drainPerSecond * dt);

        // Aura damage in ticks.
        float interval = Mathf.Max(0.05f, n.auraTickInterval);
        n.tickTimer += dt;

        while (n.tickTimer >= interval)
        {
            n.tickTimer -= interval;

            // Carry fractions over so 10 DPS at 0.25s ticks still averages 10/sec.
            n.damageBuffer += n.auraDamagePerSecond * interval;
            int damage = Mathf.FloorToInt(n.damageBuffer);
            if (damage <= 0) continue;
            n.damageBuffer -= damage;

            Collider2D[] found = Physics2D.OverlapCircleAll(
                GetWorldPoint(n.auraOffset), n.auraRadius, enemyLayer);

            DamageEnemies(found, damage);
        }

        if (!paid || meter.IsEmpty)
            StopBarrier();   // out of ambrosia: the barrier drops
    }

    public bool TryAbsorbHit()
    {
        if (!barrierActive) return false;

        PlaySound(ambrosiaNova.blockSound);

        // Each absorbed hit costs a little ambrosia; if you can't pay, it shatters.
        if (ambrosiaNova.drainPerBlockedHit > 0f &&
            !meter.Drain(ambrosiaNova.drainPerBlockedHit))
        {
            StopBarrier();
        }

        return true;
    }

    private void StopBarrier()
    {
        if (!barrierActive) return;

        barrierActive = false;
        SetBool(ambrosiaNova.animatorBool, false);
        loopSource.Stop();
    }

    // ------------------------------------------------------------------
    // CANCEL EVERYTHING (death, ghost form, disabled)
    // ------------------------------------------------------------------

    public void CancelAll()
    {
        EndAttackEarly();
        StopBarrier();

        if (attacks != null)
            foreach (AttackAbility a in attacks)
                ResetTrigger(a.animatorTrigger);
    }

    // ------------------------------------------------------------------
    // EFFECTS (played in front of the skeleton as their own sprites)
    // ------------------------------------------------------------------

    private SpriteRenderer Body
    {
        get
        {
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            return bodyRenderer;
        }
    }

    private bool FacingLeft => controller != null && controller.IsFacingLeft;

    // Pixels per unit of the skeleton's own sprite, so effects match its size.
    private float SkeletonPpu()
    {
        SpriteRenderer body = Body;
        return body != null && body.sprite != null ? body.sprite.pixelsPerUnit : 100f;
    }

    // World size of one sprite pixel (also respects the skeleton's scale).
    private float PixelSize()
    {
        SpriteRenderer body = Body;
        float scale = body != null ? Mathf.Abs(body.transform.lossyScale.y) : 1f;
        return scale / SkeletonPpu();
    }

    // The point on the ground just in front of the skeleton's collider.
    private Vector2 GetFrontAnchor()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return transform.position;

        float facing = FacingLeft ? -1f : 1f;
        Bounds b = col.bounds;
        return new Vector2(b.center.x + facing * b.extents.x, b.min.y);
    }

    private Vector2 GetEffectAnchor(AbilityEffect fx)
    {
        float facing = FacingLeft ? -1f : 1f;
        return GetFrontAnchor() + new Vector2(fx.offsetPixels.x * facing, fx.offsetPixels.y) * PixelSize();
    }

    private bool EnsureFrames(AbilityEffect fx)
    {
        if (fx == null || fx.sheet == null || fx.frameWidth <= 0 || fx.frameHeight <= 0)
            return false;

        float ppu = SkeletonPpu();

        if (fx.frames != null && fx.frames.Length > 0 && Mathf.Approximately(fx.framesPpu, ppu))
            return true;

        int count = fx.sheet.width / fx.frameWidth;
        if (count < 1)
        {
            WarnOnce("Effect sheet '" + fx.sheet.name + "' is narrower than one frame. Check Frame Width.");
            return false;
        }

        int height = Mathf.Min(fx.frameHeight, fx.sheet.height);
        fx.frames = new Sprite[count];

        for (int i = 0; i < count; i++)
        {
            // Pivot at the bottom-left corner so the effect starts exactly at the anchor.
            fx.frames[i] = Sprite.Create(
                fx.sheet,
                new Rect(i * fx.frameWidth, 0, fx.frameWidth, height),
                Vector2.zero,
                ppu,
                0,
                SpriteMeshType.FullRect);
        }

        fx.framesPpu = ppu;
        return true;
    }

    private void SpawnEffect(AttackAbility a)
    {
        AbilityEffect fx = a.effect;
        if (!EnsureFrames(fx)) return;

        SpriteSheetEffect.Play(
            fx.frames,
            fx.fps,
            GetEffectAnchor(fx),
            FacingLeft,
            Body,
            fx.sortingOffset,
            Body != null ? Mathf.Abs(Body.transform.lossyScale.y) : 1f);
    }

    // The damage box that matches the effect image (if the attack uses one).
    private bool TryGetEffectBox(AttackAbility a, out Vector2 center, out Vector2 size)
    {
        center = Vector2.zero;
        size = Vector2.zero;

        AbilityEffect fx = a.effect;
        if (!a.hitAreaFromEffect || fx == null || fx.sheet == null ||
            fx.frameWidth <= 0 || fx.frameHeight <= 0)
            return false;

        float facing = FacingLeft ? -1f : 1f;
        float pixel = PixelSize();

        float width = fx.frameWidth * pixel * a.effectHitScale.x;
        float height = Mathf.Min(fx.frameHeight, fx.sheet.height) * pixel * a.effectHitScale.y;

        Vector2 anchor = GetEffectAnchor(fx);
        center = anchor + new Vector2(facing * width * 0.5f, height * 0.5f);
        size = new Vector2(width, height);
        return true;
    }

    private void WarnOnce(string message)
    {
        if (warnedParams.Add(message))
            Debug.LogWarning(message, this);
    }

    // ------------------------------------------------------------------
    // SHARED HELPERS
    // ------------------------------------------------------------------

    private int DamageEnemies(Collider2D[] found, int damage)
    {
        if (damage <= 0 || found == null) return 0;

        var damaged = new HashSet<EnemyController2D>();
        var checkedBosses = new HashSet<BossController2D>();
        int bossesDamaged = 0;

        foreach (Collider2D hit in found)
        {
            if (hit == null) continue;

            // Check the final boss first. Multiple colliders on the same
            // boss must not multiply the damage from one hit or aura tick.
            BossController2D boss = hit.GetComponentInParent<BossController2D>();
            if (boss != null)
            {
                if (boss.IsDead() || !checkedBosses.Add(boss)) continue;

                int before = boss.GetCurrentHealth();
                boss.TakeDamage(damage);
                int applied = before - boss.GetCurrentHealth();

                // The boss controller still decides whether damage is allowed
                // (including dialogue lock, roll and phase invulnerability).
                if (applied > 0)
                {
                    bossesDamaged++;
                    Debug.Log("Ambrosia hit " + boss.name + " for " + applied +
                              " damage. Health: " + boss.GetCurrentHealth() +
                              "/" + boss.GetMaxHealth(), boss);
                }
                else
                {
                    Debug.Log("Ambrosia hit " + boss.name +
                              " but no damage was applied (boss damage protection).", boss);
                }
                continue;
            }

            // Preserve the existing regular enemy behavior.
            EnemyController2D enemy = hit.GetComponentInParent<EnemyController2D>();
            if (enemy == null || enemy.IsDead() || !damaged.Add(enemy)) continue;

            enemy.TakeDamage(damage);
        }

        // AttackRoutine uses this count to decide whether to play hit audio.
        return damaged.Count + bossesDamaged;
    }

    private Vector2 GetWorldPoint(Vector2 offset)
    {
        float facing = controller != null && controller.IsFacingLeft ? -1f : 1f;
        return (Vector2)transform.position + new Vector2(offset.x * facing, offset.y);
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null && sfxSource != null)
            sfxSource.PlayOneShot(clip, soundVolume);
    }

    // --- Animator helpers (warn once if a parameter name is wrong) ---

    private bool HasParam(string paramName, AnimatorControllerParameterType type)
    {
        if (animator == null) return false;

        if (animatorParams.TryGetValue(paramName, out var found) && found == type)
            return true;

        if (warnedParams.Add(paramName))
        {
            Debug.LogWarning($"Animator has no {type} parameter named '{paramName}'. " +
                             "Check the spelling/capitalization in the Animator window.", this);
        }

        return false;
    }

    private void SetTrigger(string paramName)
    {
        if (HasParam(paramName, AnimatorControllerParameterType.Trigger))
            animator.SetTrigger(paramName);
    }

    private void ResetTrigger(string paramName)
    {
        if (HasParam(paramName, AnimatorControllerParameterType.Trigger))
            animator.ResetTrigger(paramName);
    }

    private void SetBool(string paramName, bool value)
    {
        if (HasParam(paramName, AnimatorControllerParameterType.Bool))
            animator.SetBool(paramName, value);
    }

    // ------------------------------------------------------------------
    // GIZMOS (select the skeleton to see the hit areas)
    // ------------------------------------------------------------------

    private void OnDrawGizmosSelected()
    {
        DrawAttackGizmo(ambrosiaSlash, new Color(0.65f, 0.4f, 1f));
        DrawAttackGizmo(wraithLunge, new Color(0.4f, 0.4f, 1f));
        DrawAttackGizmo(bansheeShriek, new Color(1f, 0.5f, 0.9f));
        DrawAttackGizmo(ambrosiaEruption, new Color(0.8f, 0.25f, 0.7f));

        Gizmos.color = new Color(0.85f, 0.8f, 1f);
        Gizmos.DrawWireSphere(GetWorldPoint(ambrosiaNova.auraOffset), ambrosiaNova.auraRadius);
    }

    private void DrawAttackGizmo(AttackAbility a, Color color)
    {
        if (a == null) return;

        Gizmos.color = color;

        if (TryGetEffectBox(a, out Vector2 effectCenter, out Vector2 effectSize))
        {
            Gizmos.DrawWireCube(effectCenter, effectSize);
            return;
        }

        Vector2 center = GetWorldPoint(a.hitOffset);

        if (a.shape == HitShape.Circle)
            Gizmos.DrawWireSphere(center, a.hitRadius);
        else
            Gizmos.DrawWireCube(center, a.hitBoxSize);
    }
}
