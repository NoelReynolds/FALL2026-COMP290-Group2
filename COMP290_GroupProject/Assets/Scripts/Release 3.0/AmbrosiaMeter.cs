using System;
using UnityEngine;

public class AmbrosiaMeter : MonoBehaviour
{
    [Header("Meter")]
    [SerializeField] private float maxAmbrosia = 100f;
    [SerializeField] private float startingAmbrosia = 100f;

    [Header("Regeneration")]
    [Tooltip("Ambrosia gained per second while not casting.")]
    [SerializeField] private float regenPerSecond = 8f;

    [Tooltip("Seconds to wait after spending ambrosia before regen starts.")]
    [SerializeField] private float regenDelay = 1.5f;

    public float Current { get; private set; }
    public float Max => maxAmbrosia;
    public float Normalized => maxAmbrosia > 0f ? Current / maxAmbrosia : 0f;
    public bool IsEmpty => Current <= 0.001f;

    public event Action<float, float> OnChanged;

    public event Action OnInsufficient;

    private float lastSpendTime = -999f;

    private void Awake()
    {
        Current = Mathf.Clamp(startingAmbrosia, 0f, maxAmbrosia);
    }

    private void Start()
    {
        OnChanged?.Invoke(Current, maxAmbrosia);
    }

    private void Update()
    {
        if (regenPerSecond <= 0f || Current >= maxAmbrosia) return;
        if (Time.time < lastSpendTime + regenDelay) return;

        SetCurrent(Current + regenPerSecond * Time.deltaTime);
    }

    public bool TrySpend(float amount)
    {
        if (amount <= 0f) return true;

        if (Current < amount)
        {
            OnInsufficient?.Invoke();
            return false;
        }

        lastSpendTime = Time.time;
        SetCurrent(Current - amount);
        return true;
    }

    public bool Drain(float amount)
    {
        if (amount <= 0f) return true;

        lastSpendTime = Time.time;
        bool hadEnough = Current >= amount;
        SetCurrent(Current - amount);
        return hadEnough;
    }

    public void NotifyInsufficient()
    {
        OnInsufficient?.Invoke();
    }

    public void Restore(float amount)
    {
        if (amount <= 0f) return;
        SetCurrent(Current + amount);
    }

    private void SetCurrent(float value)
    {
        float clamped = Mathf.Clamp(value, 0f, maxAmbrosia);
        if (Mathf.Approximately(clamped, Current)) return;

        Current = clamped;
        OnChanged?.Invoke(Current, maxAmbrosia);
    }
}
