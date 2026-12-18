using System.Collections.Generic;
using UnityEngine;

public class ReaperSpawner : MonoBehaviour
{
    [SerializeField] private GameObject reaperPrefab;
    public int maxReaperCount = 3;
    [SerializeField] private GameObject player;
    private SkeletonController2D playerScript;
    [SerializeField] private List<GameObject> reapers = new List<GameObject>();

    [Header("Player-relative spawn")]
    [SerializeField, Min(0.1f)] private float minSpawnDistance = 3f;
    [SerializeField, Min(0.1f)] private float maxSpawnDistance = 7f;
    [SerializeField, Min(0f)] private float initialSpawnDelay = 0.35f;
    [SerializeField, Min(0.02f)] private float spawnInterval = 0.15f;
    [SerializeField] private float spawnZOffset = 0f;

    [Header("Optional spawn obstruction check")]
    [SerializeField] private LayerMask blockingLayers;
    [SerializeField, Min(0.01f)] private float clearanceRadius = 0.35f;
    [SerializeField, Min(1)] private int positionAttempts = 12;

    private float nextSpawnTime;
    private float nextPlayerSearchTime;
    private bool warnedNoPrefab;
    private bool warnedBlocked;

    private void Awake()
    {
        ResolvePlayer();
    }

    private void OnValidate()
    {
        maxReaperCount = Mathf.Max(0, maxReaperCount);
        minSpawnDistance = Mathf.Max(0.1f, minSpawnDistance);
        maxSpawnDistance = Mathf.Max(minSpawnDistance, maxSpawnDistance);
        initialSpawnDelay = Mathf.Max(0f, initialSpawnDelay);
        spawnInterval = Mathf.Max(0.02f, spawnInterval);
        positionAttempts = Mathf.Max(1, positionAttempts);
    }

    private bool ResolvePlayer()
    {
        if (playerScript != null)
            return true;

        if (Time.time < nextPlayerSearchTime)
            return false;

        nextPlayerSearchTime = Time.time + 0.25f;

        // Honour an Inspector reference when valid; otherwise find the
        // skeleton in this level, even if it is instantiated after Awake.
        if (player != null)
            playerScript = player.GetComponent<SkeletonController2D>();

        if (playerScript == null)
        {
            // A ghost or a UI helper can share the Player tag in some scenes.
            // Prefer a tagged object with the actual skeleton controller.
            foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Player"))
            {
                SkeletonController2D controller = candidate.GetComponent<SkeletonController2D>();
                if (controller == null) continue;

                if (playerScript == null || candidate.scene == gameObject.scene)
                {
                    player = candidate;
                    playerScript = controller;
                }
                if (candidate.scene == gameObject.scene) break;
            }
        }

        if (playerScript == null)
            return false;

        nextSpawnTime = Time.time + initialSpawnDelay;

        Debug.Log("[ReaperSpawner] Found skeleton at " +
                  playerScript.transform.position +
                  " in " + playerScript.gameObject.scene.name, this);
        return true;
    }

    private void FixedUpdate()
    {
        // Destroyed instances must not continue counting against the limit.
        reapers.RemoveAll(reaper => reaper == null);

        if (!ResolvePlayer())
            return;

        UpdateReaperAI();

        if (reapers.Count >= maxReaperCount || Time.time < nextSpawnTime)
            return;

        if (reaperPrefab == null)
        {
            if (!warnedNoPrefab)
            {
                Debug.LogWarning("[ReaperSpawner] Assign the Reaper Prefab.", this);
                warnedNoPrefab = true;
            }
            return;
        }

        nextSpawnTime = Time.time + spawnInterval;

        if (!TryGetSpawnPosition(out Vector3 spawnPosition))
        {
            if (!warnedBlocked)
            {
                Debug.LogWarning("[ReaperSpawner] No clear position near skeleton. " +
                    "Check Blocking Layers or increase the spawn distances.", this);
                warnedBlocked = true;
            }
            return;
        }

        warnedBlocked = false;

        GameObject instance = Instantiate(
            reaperPrefab, spawnPosition, Quaternion.identity);

        reapers.Add(instance);
        SetHunting(instance, playerScript.isInSecondChance);

        Debug.Log("[ReaperSpawner] Spawned near skeleton: player=" +
                  playerScript.transform.position +
                  ", reaper=" + spawnPosition, this);
    }

    private bool TryGetSpawnPosition(out Vector3 spawnPosition)
    {
        // Important: use the CURRENT world position of the skeleton, NOT (0,0,0).
        Vector3 center = playerScript.transform.position;

        for (int i = 0; i < positionAttempts; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(minSpawnDistance, maxSpawnDistance);
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;

            spawnPosition = new Vector3(
                center.x + offset.x,
                center.y + offset.y,
                center.z + spawnZOffset);

            // Nothing selected = old no-obstruction-check behaviour.
            // Reapers may fly; only enable this for layers they must avoid.
            if (blockingLayers.value == 0 ||
                Physics2D.OverlapCircle(
                    new Vector2(spawnPosition.x, spawnPosition.y),
                    clearanceRadius, blockingLayers) == null)
            {
                return true;
            }
        }

        spawnPosition = default;
        return false;
    }

    private void UpdateReaperAI()
    {
        bool hunting = playerScript.isInSecondChance;

        foreach (GameObject reaper in reapers)
        {
            SetHunting(reaper, hunting);
        }
    }

    private static void SetHunting(GameObject reaper, bool hunting)
    {
        if (reaper == null) return;

        Reaper ai = reaper.GetComponent<Reaper>();
        if (ai != null) ai.isHunting = hunting;
    }
}
