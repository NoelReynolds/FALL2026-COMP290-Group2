using System;
using System.Collections.Generic;
using UnityEngine;

public enum AmbrosiaMove { Slash, WraithLunge, BansheeShriek, Eruption, Nova }

public class AmbrosiaUpgradeManager : MonoBehaviour
{
    public static AmbrosiaUpgradeManager Instance { get; private set; }


    const bool ResetOnEditorPlay = true;

    const string KeyPrefix = "AmbrosiaUnlocked_";

    private readonly HashSet<AmbrosiaMove> unlocked = new HashSet<AmbrosiaMove>();

    public event Action<AmbrosiaMove> OnUnlocked;

    public event Action<AmbrosiaMove> OnLockedMoveAttempt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        new GameObject("AmbrosiaUpgradeManager").AddComponent<AmbrosiaUpgradeManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

#if UNITY_EDITOR
        if (ResetOnEditorPlay)
            foreach (AmbrosiaMove m in Enum.GetValues(typeof(AmbrosiaMove)))
                PlayerPrefs.DeleteKey(KeyPrefix + m);
#endif

        foreach (AmbrosiaMove m in Enum.GetValues(typeof(AmbrosiaMove)))
            if (PlayerPrefs.GetInt(KeyPrefix + m, 0) == 1)
                unlocked.Add(m);
    }

    public bool IsUnlocked(AmbrosiaMove move)
    {
        return unlocked.Contains(move);
    }

    public bool TryPurchase(AmbrosiaMove move, int cost)
    {
        if (IsUnlocked(move)) return false;

        var points = GhostPointsManager.Instance;
        if (points == null || !points.TrySpend(cost)) return false;

        Unlock(move);
        return true;
    }

    public void Unlock(AmbrosiaMove move)
    {
        if (!unlocked.Add(move)) return;

        PlayerPrefs.SetInt(KeyPrefix + move, 1);
        PlayerPrefs.Save();
        OnUnlocked?.Invoke(move);
    }

    public void NotifyLocked(AmbrosiaMove move)
    {
        OnLockedMoveAttempt?.Invoke(move);
    }

    [ContextMenu("Unlock All Moves (testing)")]
    public void UnlockAll()
    {
        foreach (AmbrosiaMove m in Enum.GetValues(typeof(AmbrosiaMove)))
            Unlock(m);
    }

    [ContextMenu("Reset Unlocks")]
    public void ResetAll()
    {
        foreach (AmbrosiaMove m in Enum.GetValues(typeof(AmbrosiaMove)))
            PlayerPrefs.DeleteKey(KeyPrefix + m);

        PlayerPrefs.Save();
        unlocked.Clear();
    }
}
