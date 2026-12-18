using UnityEngine;

// Attach to the moving Reaper prefab root, not the stationary spawner.
[DisallowMultipleComponent]
public class ReaperGhostDamage2D : MonoBehaviour
{
    [SerializeField, Min(1)] private int damage = 10;
    [SerializeField, Min(.1f)] private float hitInterval = .9f;
    [Tooltip("Maximum gap between body colliders, not between pivots.")]
    [SerializeField, Min(.05f)] private float attackRange = .5f;
    [Tooltip("Optional child attack point for hit direction. Does not extend reach.")]
    [SerializeField] private Transform attackPoint;
    [Tooltip("Optional actual body collider on this Reaper or its child. Never assign a large detection trigger.")]
    [SerializeField] private Collider2D bodyCollider;
    [SerializeField] private bool autoDamageInRange = true;
    [SerializeField] private bool onlySecondChance = true; // Kept for existing prefab data.
    [SerializeField] private LayerMask blockingLayers;
    [SerializeField] private bool logHits = true;
    public bool LogHits => logHits;
    private SkeletonController2D target;
    private float nextHitTime, nextSearchTime;

    private void OnEnable()
    {
        nextHitTime = Time.time;
        nextSearchTime = 0f;
        if (!IsOwnCollider(bodyCollider)) bodyCollider = null;
        if (bodyCollider == null)
        {
            // Ignore detection/aggro triggers; automatically select a solid body.
            foreach (Collider2D col in GetComponentsInChildren<Collider2D>(true))
            {
                if (!col.isTrigger && col.enabled && col.gameObject.activeInHierarchy)
                { bodyCollider = col; break; }
            }
        }
    }

    private bool IsOwnCollider(Collider2D col) => col != null &&
        (col.transform == transform || col.transform.IsChildOf(transform));

    private void Update() { if (autoDamageInRange) DealDamageNow(); }

    public void DealDamageNow()
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0f || Time.time < nextHitTime) return;
        if (target == null && Time.time >= nextSearchTime)
        {
            nextSearchTime = Time.time + .25f;
            target = FindFirstObjectByType<SkeletonController2D>();
        }
        // The player independently invokes CanReach and checks its own cooldown.
        if (target != null && target.TryTakeReaperDamage(Mathf.Max(1, damage), this))
            nextHitTime = Time.time + Mathf.Max(.1f, hitInterval);
    }

    public bool CanReach(SkeletonController2D player, out Vector2 origin, out float distance)
    {
        origin = transform.position;
        distance = float.PositiveInfinity;
        if (!isActiveAndEnabled || player == null || !player.isActiveAndEnabled ||
            player.gameObject.scene != gameObject.scene || player.IsDead() ||
            player.isPossessed || !player.isInSecondChance ||
            transform == player.transform || transform.IsChildOf(player.transform)) return false;

        Collider2D playerBody = player.GetComponent<Collider2D>();
        bool validPlayerBody = playerBody != null && playerBody.enabled && playerBody.gameObject.activeInHierarchy;
        bool validReaperBody = IsOwnCollider(bodyCollider) && bodyCollider.enabled && bodyCollider.gameObject.activeInHierarchy;
        Vector2 destination = player.transform.position;
        // Use surface-to-surface distance, including overlapping colliders.
        // Without solid colliders, fall back to the actual moving Reaper pivot,
        // never an arbitrary position supplied by an enemy script.
        if (validReaperBody && validPlayerBody)
        {
            ColliderDistance2D separation = bodyCollider.Distance(playerBody);
            if (separation.isValid)
            {
                distance = Mathf.Max(0f, separation.distance);
                origin = separation.pointA;
                destination = separation.pointB;
            }
        }
        if (float.IsPositiveInfinity(distance))
        {
            origin = transform.position;
            destination = player.transform.position;
            if (validReaperBody) origin = bodyCollider.ClosestPoint(destination);
            if (validPlayerBody) destination = playerBody.ClosestPoint(origin);
            distance = Vector2.Distance(origin, destination);
        }
        if (distance > Mathf.Max(.05f, attackRange)) return false;
        if (blockingLayers.value != 0 && Physics2D.Linecast(origin, destination, blockingLayers).collider != null)
            return false;
        // Use a child attack point only for knockback direction, after reach passes.
        if (attackPoint != null && (attackPoint == transform || attackPoint.IsChildOf(transform)))
            origin = attackPoint.position;
        else origin = transform.position;
        return true;
    }

    [ContextMenu("Test / Log current ghost reach (Play Mode)")]
    private void LogCurrentReach()
    {
        if (!Application.isPlaying) return;
        var player = FindFirstObjectByType<SkeletonController2D>();
        bool reach = CanReach(player, out _, out float gap);
        Debug.Log($"[Reaper V1.3] {name}: reachable={reach}; gap={gap:F2}; range={attackRange:F2}; body={(bodyCollider != null ? bodyCollider.name : "pivot fallback")}; auto={autoDamageInRange}; secondChance={(player != null && player.isInSecondChance)}.", this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (bodyCollider != null)
        {
            Bounds bounds = bodyCollider.bounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size + new Vector3(attackRange * 2f, attackRange * 2f, 0f));
        }
        else Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
