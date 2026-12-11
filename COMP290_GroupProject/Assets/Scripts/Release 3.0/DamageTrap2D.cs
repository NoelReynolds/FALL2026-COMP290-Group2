using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public class DamageTrap2D : MonoBehaviour
{
    [Header("Trap Damage")]
    [SerializeField, Min(1)] private int damage = 30;
    [SerializeField, Min(0.1f)] private float damageInterval = 3f;

    [Header("Debugging")]
    [SerializeField] private bool debugLogs = false;

    private class TrapContact
    {
        public readonly HashSet<Collider2D> colliders = new HashSet<Collider2D>();
        public float nextDamageTime;
    }

    private readonly Dictionary<SkeletonController2D, TrapContact> contacts =
        new Dictionary<SkeletonController2D, TrapContact>();

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryDamage(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        TryDamage(other);
    }

    private void TryDamage(Collider2D other)
    {
        if (!isActiveAndEnabled) return;

        SkeletonController2D skeleton = other.GetComponentInParent<SkeletonController2D>();
        if (skeleton == null || skeleton.IsDead()) return;

        if (!contacts.TryGetValue(skeleton, out TrapContact contact))
        {
            contact = new TrapContact();
            contact.nextDamageTime = Time.time;
            contacts.Add(skeleton, contact);
        }

        contact.colliders.Add(other);
        if (Time.time < contact.nextDamageTime) return;

        // Schedule first so multiple colliders cannot cause duplicate hits.
        contact.nextDamageTime = Time.time + Mathf.Max(0.1f, damageInterval);
        int healthBefore = skeleton.GetCurrentHealth();
        skeleton.TakeDamage(Mathf.Max(1, damage), transform.position);

        if (debugLogs)
        {
            Debug.Log($"{name}: Trap damage applied: {healthBefore - skeleton.GetCurrentHealth()}. " +
                      $"Skeleton health: {skeleton.GetCurrentHealth()}/{skeleton.GetMaxHealth()}", this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        SkeletonController2D skeleton = other.GetComponentInParent<SkeletonController2D>();
        if (skeleton == null || !contacts.TryGetValue(skeleton, out TrapContact contact)) return;

        contact.colliders.Remove(other);
        if (contact.colliders.Count == 0)
            contacts.Remove(skeleton);
    }

    private void OnDisable()
    {
        contacts.Clear();
    }
}
