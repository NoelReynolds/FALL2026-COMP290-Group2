using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class BossKeyDrop2D : MonoBehaviour
{
    [Header("Key identity")]
    [Tooltip("Use 0 to automatically select the key by scene, or explicitly set 1-6.")]
    [SerializeField, Range(0, 6)] private int keyNumber = 0;
    [SerializeField] private Sprite keySprite;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 1f;

    [Header("Boss reference")]
    [Tooltip("Drag the actual boss controller component here. Any MonoBehaviour can be assigned.")]
    [SerializeField] private MonoBehaviour boss;
    [Tooltip("Automatically checks IsDead() or IsDead/isDead and subscribes to a public Action Defeated event if available. Otherwise call DropKey from the death method.")]
    [SerializeField] private bool watchBossHealth = true;

    [Header("World pickup")]
    [SerializeField] private Transform dropPoint;
    [SerializeField] private Vector2 dropOffset = new Vector2(0f, 0.5f);
    [SerializeField, Min(0.05f)] private float worldSize = 0.65f;
    [SerializeField, Min(0.05f)] private float pickupRadius = 0.45f;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 30;
    [SerializeField] private bool requirePossessedBody = false;
    [SerializeField] private bool usePickupLayer = false;
    [SerializeField, Range(0, 31)] private int pickupLayer = 0;
    private bool dropped;
    private bool warnedRead;
    private Func<bool> readDead;
    private EventInfo defeatEvent;
    private MonoBehaviour subscribedBoss;
    private Action defeatHandler;
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private void Awake()
    {
        int level = BossKeyProgress.LevelNumber(gameObject.scene.name);
        int id = keyNumber == 0 ? level : keyNumber;
        if (!BossKeyProgress.IsValidKey(id) || id != level)
            Debug.LogWarning($"[BossKeys] Scene '{gameObject.scene.name}' maps to level {level}; configured key {id} cannot drop. Check the scene mapping in BossKeyProgress.", this);
        else if (BossKeyProgress.HasKey(id))
            Debug.Log($"[BossKeys] Key {id} already saved; no duplicate drop will spawn.", this);
        if (keySprite == null)
            Debug.LogWarning("[BossKeys] Key Sprite is missing. Assign the actual Sprite asset.", this);
    }

    private void OnEnable()
    {
        if (!watchBossHealth) return;
        if (boss == null)
        {
            // Only search the boss hierarchy, never the whole scene.
            foreach (var candidate in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (candidate == null || candidate == this || candidate is SkeletonController2D) continue;
                if (candidate.GetType().Name.IndexOf("boss", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (BuildReader(candidate) != null || FindDefeatEvent(candidate) != null)
                { boss = candidate; break; }
            }
            if (boss == null)
            {
                foreach (var candidate in GetComponentsInParent<MonoBehaviour>(true))
                {
                    if (candidate == null || candidate == this || candidate is SkeletonController2D) continue;
                    if (candidate.GetType().Name.IndexOf("boss", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (BuildReader(candidate) != null || FindDefeatEvent(candidate) != null)
                    { boss = candidate; break; }
                }
            }
        }
        if (boss == null)
        {
            Debug.LogWarning("[BossKeys] Assign the actual boss controller or connect its death callback to DropKey().", this);
            return;
        }
        readDead = BuildReader(boss);
        defeatEvent = FindDefeatEvent(boss);
        if (defeatEvent != null)
        {
            try
            {
                defeatHandler = DropKey;
                defeatEvent.AddEventHandler(boss, defeatHandler);
                subscribedBoss = boss;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[BossKeys] Could not subscribe to Defeated: " + ex.Message, this);
                defeatEvent = null;
            }
        }
        Debug.Log($"[BossKeys] Watching {boss.GetType().Name}; death check={readDead != null}, Defeated event={subscribedBoss != null}.", this);
        if (readDead == null && subscribedBoss == null)
            Debug.LogWarning("[BossKeys] This controller has no recognized death API. Call DropKey() directly from its death method/event.", this);
    }

    private static EventInfo FindDefeatEvent(MonoBehaviour target)
    {
        var ev = target.GetType().GetEvent("Defeated", BindingFlags.Instance | BindingFlags.Public);
        return ev != null && ev.EventHandlerType == typeof(Action) ? ev : null;
    }

    private static Func<bool> BuildReader(MonoBehaviour target)
    {
        Type type = target.GetType();
        var method = type.GetMethod("IsDead", Members, null, Type.EmptyTypes, null);
        if (method != null && method.ReturnType == typeof(bool))
            return () => (bool)method.Invoke(target, null);
        foreach (string name in new[] { "IsDead", "isDead", "IsDefeated", "isDefeated" })
        {
            var property = type.GetProperty(name, Members);
            if (property != null && property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0 && property.GetGetMethod(true) != null)
                return () => (bool)property.GetValue(target, null);
            var field = type.GetField(name, Members);
            if (field != null && field.FieldType == typeof(bool))
                return () => (bool)field.GetValue(target);
        }
        return null;
    }

    private void LateUpdate()
    {
        if (dropped || !watchBossHealth || boss == null || readDead == null) return;
        try { if (readDead()) DropKey(); }
        catch (Exception ex)
        {
            if (!warnedRead) Debug.LogWarning("[BossKeys] Death check failed: " + ex.Message + ". Use the explicit death callback.", this);
            warnedRead = true;
            readDead = null;
        }
    }

    private void OnDisable()
    {
        if (defeatEvent != null && subscribedBoss != null && defeatHandler != null)
        {
            try { defeatEvent.RemoveEventHandler(subscribedBoss, defeatHandler); }
            catch (Exception ex) { Debug.LogWarning("[BossKeys] Unsubscribe: " + ex.Message, this); }
        }
        defeatEvent = null;
        defeatHandler = null;
        subscribedBoss = null;
        readDead = null;
    }

    [ContextMenu("Test / Spawn key (Play Mode)")]
    private void TestDrop()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[BossKeys] Enter Play Mode to test a drop.", this); return; }
        Debug.LogWarning("[BossKeys] Manual test drop: collecting this key saves real progression.", this);
        DropKey();
    }
    // Wire the boss's defeat UnityEvent to this method for immediate drops,
    // particularly if the boss destroys or disables itself in the death method.
    public void DropKey()
    {
        if (dropped || !Application.isPlaying || !gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;
        int level = BossKeyProgress.LevelNumber(gameObject.scene.name);
        int id = keyNumber == 0 ? level : keyNumber;
        if (!BossKeyProgress.IsValidKey(id) || id != level)
        {
            Debug.LogWarning($"[BossKeys] Invalid key {id} for scene '{gameObject.scene.name}'. Assign its correct key number.", this);
            return;
        }
        if (BossKeyProgress.HasKey(id)) { dropped = true; Debug.Log($"[BossKeys] Key {id} already collected; skipping duplicate.", this); return; }
        if (keySprite == null)
        {
            Debug.LogError("[BossKeys] Assign Key Sprite on BossKeyDrop2D. No pickup was created.", this);
            return;
        }
        Vector3 position = dropPoint != null ? dropPoint.position : transform.position + (Vector3)dropOffset;
        GameObject pickup = new GameObject($"BossKey_{id}");
        SceneManager.MoveGameObjectToScene(pickup, gameObject.scene);
        pickup.transform.position = position;
        pickup.layer = usePickupLayer ? pickupLayer : 0;
        var collider = pickup.AddComponent<CircleCollider2D>();
        collider.radius = pickupRadius;
        collider.isTrigger = true;
        var rb = pickup.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.useFullKinematicContacts = true;
        var visual = new GameObject("KeyVisual");
        visual.transform.SetParent(pickup.transform, false);
        visual.layer = pickup.layer;
        var renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = keySprite;
        renderer.sortingLayerName = sortingLayerName;
        renderer.color = Color.white;
        renderer.sortingOrder = sortingOrder;
        float size = Mathf.Max(keySprite.bounds.size.x, keySprite.bounds.size.y);
        visual.transform.localScale = Vector3.one * (worldSize / Mathf.Max(0.001f, size));
        var script = pickup.AddComponent<BossKeyPickup2D>();
        script.Configure(id, pickupSound, pickupVolume, requirePossessedBody, visual.transform);
        dropped = true;
        Debug.Log($"[BossKeys] Boss dropped Key {id} at {position}.", this);
    }
}
