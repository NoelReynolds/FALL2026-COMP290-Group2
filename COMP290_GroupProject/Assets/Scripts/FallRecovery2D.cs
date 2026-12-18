using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Rigidbody2D))]
public class FallRecovery2D : MonoBehaviour
{
    [Serializable]
    public class LevelFallSettings
    {
        [Tooltip("Exact Unity scene name, without .unity.")]
        public string sceneName;

        [Tooltip("World-space Y coordinate that triggers fall recovery.")]
        public float fallY = -10f;
    }

    [Header("Fall Recovery")]
    [Tooltip("Default world-space Y boundary when a scene has no override.")]
    [SerializeField] private float defaultFallY = -10f;

    [Tooltip("Optional different Y boundaries for individual levels.")]
    [SerializeField] private LevelFallSettings[] levelFallSettings;

    [Header("Fall Damage")]
    [Min(0)]
    [SerializeField] private int fallDamage = 20;

    private Rigidbody2D rb;
    private SkeletonController2D player;
    private float activeFallY;
    private Vector2 fallStartPosition;
    private bool isFalling;
    private bool recoveryBlocked;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        player = GetComponent<SkeletonController2D>();

        if (player == null)
        {
            Debug.LogWarning(
                "FallRecovery2D must be on the same GameObject as SkeletonController2D.",
                this
            );
            enabled = false;
        }
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        UpdateFallLimit(SceneManager.GetActiveScene());
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        ResetFall();
        recoveryBlocked = false;
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        UpdateFallLimit(current);
    }

    private void UpdateFallLimit(Scene scene)
    {
        activeFallY = defaultFallY;

        if (levelFallSettings != null)
        {
            foreach (LevelFallSettings settings in levelFallSettings)
            {
                if (settings != null && settings.sceneName == scene.name)
                {
                    activeFallY = settings.fallY;
                    break;
                }
            }
        }

        ResetFall();
        recoveryBlocked = false;
    }

    private bool IsLivingSkeleton()
    {
        return player != null &&
               player.isPossessed &&
               !player.IsDead();
    }

    private void FixedUpdate()
    {
        // Ghosts and dead players are completely exempt from fall recovery.
        if (!IsLivingSkeleton())
        {
            ResetFall();
            recoveryBlocked = false;
            return;
        }

        // Track where a descent began to select a nearby respawn point.
        if (rb.linearVelocity.y < -0.1f && !player.IsGrounded)
        {
            if (!isFalling)
            {
                isFalling = true;
                fallStartPosition = rb.position;
            }
        }

        // The only recovery trigger is crossing the scene's world Y limit.
        if (rb.position.y <= activeFallY)
        {
            if (recoveryBlocked)
                return;

            if (!isFalling)
                fallStartPosition = rb.position;

            RecoverFromFall();
            return;
        }

        recoveryBlocked = false;

        if (player.IsGrounded || rb.linearVelocity.y >= -0.1f)
            ResetFall();
    }

    private void RecoverFromFall()
    {
        if (!IsLivingSkeleton())
        {
            ResetFall();
            return;
        }

        RespawnPoint2D[] respawnPoints =
            FindObjectsByType<RespawnPoint2D>(
                FindObjectsSortMode.None
            );

        RespawnPoint2D closestPoint = null;
        float closestDistance = Mathf.Infinity;

        foreach (RespawnPoint2D point in respawnPoints)
        {
            // Never recover to a point which is itself below the fall limit.
            if (point == null ||
                point.transform.position.y <= activeFallY)
                continue;

            float distance =
                ((Vector2)point.transform.position - fallStartPosition)
                .sqrMagnitude;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestPoint = point;
            }
        }

        if (closestPoint == null)
        {
            Debug.LogWarning(
                "FallRecovery2D: No active respawn point above the fall boundary.",
                this
            );
            recoveryBlocked = true;
            ResetFall();
            return;
        }

        Vector2 respawnPosition = closestPoint.transform.position;
        rb.position = respawnPosition;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        ResetFall();

        Debug.Log(
            "Skeleton recovered at " + closestPoint.name +
            " after crossing Y = " + activeFallY,
            this
        );

        if (IsLivingSkeleton() && fallDamage > 0)
            player.TakeDamage(fallDamage);
    }

    private void ResetFall()
    {
        isFalling = false;
    }
}
