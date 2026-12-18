using System.Globalization;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class GhostCollectable : MonoBehaviour
{
    [Header("Points")]
    [SerializeField] int pointsPerPickup = 1;

    [Header("Save ID (leave blank = automatic)")]
    [Tooltip("Unique ID within this scene. Blank = scene + object name + starting position (2 decimals). Keep the ID and scene name stable after shipping. Do not use '|'.")]
    [SerializeField] string ghostId = "";

    [Header("Pickup sound")]
    [SerializeField] AudioClip pickupSound;
    [Range(0f, 1f)][SerializeField] float pickupVolume = 1f;

    [Header("Player")]
    [SerializeField] string playerTag = "Player";

    string id;
    bool collected;
    bool invalidId;

    void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    void EnsureId()
    {
        if (id != null) return;

        // Use the pickup's own scene and invariant numbers so changing the
        // system language or loading an additive scene will not change its ID.
        string scene = gameObject.scene.name;
        if (string.IsNullOrWhiteSpace(ghostId))
        {
            Vector3 position = transform.position;
            id = scene + "_" + gameObject.name + "_" +
                position.x.ToString("F2", CultureInfo.InvariantCulture) + "_" +
                position.y.ToString("F2", CultureInfo.InvariantCulture);
        }
        else
        {
            // Namespacing allows File A to collect ghost 01 in one scene
            // without hiding ghost 01 in a different scene.
            id = scene + "::" + ghostId.Trim();
        }

        invalidId = string.IsNullOrWhiteSpace(id) || id.Contains("|");
        if (invalidId)
            Debug.LogError("[GhostCollectable] Invalid ID: " + id, this);
    }

    void Start()
    {
        EnsureId();
        var manager = GhostPointsManager.Instance;
        if (!invalidId && manager != null && manager.IsCollected(id))
            HideCollected();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        EnsureId();
        if (invalidId || collected || !other.CompareTag(playerTag)) return;
        Collect();
    }

    void Collect()
    {
        var manager = GhostPointsManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[GhostCollectable] No GhostPointsManager. Pickup not consumed.", this);
            return;
        }

        if (!manager.AddPoints(id, pointsPerPickup))
        {
            if (manager.IsCollected(id))
            {
                Debug.LogWarning($"[GhostCollectable] '{name}' has already-used ID '{id}'. Check for duplicate IDs.", this);
                HideCollected();
            }
            return;
        }

        collected = true;
        PlaySound();
        HideCollected();
    }

    void HideCollected()
    {
        collected = true;
        // Disable immediately; Destroy is deferred until end of frame.
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>(true))
            col.enabled = false;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void PlaySound()
    {
        if (pickupSound == null) return;

        var temp = new GameObject("GhostPickupSound");
        var source = temp.AddComponent<AudioSource>();
        source.clip = pickupSound;
        source.volume = pickupVolume;
        source.spatialBlend = 0f;
        source.Play();
        Destroy(temp, pickupSound.length + 0.1f);
    }
}
