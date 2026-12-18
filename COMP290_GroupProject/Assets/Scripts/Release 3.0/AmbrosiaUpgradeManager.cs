using System;
using System.Collections.Generic;
using UnityEngine;

public enum AmbrosiaMove
{
    Slash,
    WraithLunge,
    BansheeShriek,
    Eruption,
    Nova
}

public class AmbrosiaUpgradeManager : MonoBehaviour
{
    public static AmbrosiaUpgradeManager Instance { get; private set; }
    private const string KeyPrefix = "AmbrosiaUnlocked_";

    private readonly HashSet<AmbrosiaMove> unlocked = new HashSet<AmbrosiaMove>();

    public event Action<AmbrosiaMove> OnUnlocked;
    public event Action<AmbrosiaMove> OnLockedMoveAttempt;
    // Optional event for UI which persists across scene loads.
    public event Action OnUnlocksChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance == null)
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

        // The selected save owns the unlocks; never reset them on game launch.
        CampaignSaveSlots.EnsureWorkspaceRestored();
        ReloadFromWorkspace();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void ReloadFromWorkspace(bool notify = true)
    {
        unlocked.Clear();
        foreach (AmbrosiaMove move in Enum.GetValues(typeof(AmbrosiaMove)))
            if (PlayerPrefs.GetInt(KeyPrefix + move, 0) == 1)
                unlocked.Add(move);

        if (notify) NotifyUnlocksChanged();
        Debug.Log($"[Ambrosia] Active slot={CampaignSaveSlots.ActiveSlot}; unlocked abilities={unlocked.Count}");
    }

    public bool IsUnlocked(AmbrosiaMove move) => unlocked.Contains(move);

    public bool TryPurchase(AmbrosiaMove move, int cost)
    {
        if (!Enum.IsDefined(typeof(AmbrosiaMove), move) || IsUnlocked(move) || cost < 0)
            return false;

        var points = GhostPointsManager.Instance;
        if (points == null || !points.TrySpendForUpgrade(cost))
            return false;

        // One campaign snapshot contains BOTH the deducted balance and the
        // unlock, avoiding an intermediate save of a purchase without its move.
        unlocked.Add(move);
        PlayerPrefs.SetInt(KeyPrefix + move, 1);
        CampaignSaveSlots.AutoSave();

        points.NotifyPointsChanged();
        NotifyUnlocked(move);
        return true;
    }

    public void Unlock(AmbrosiaMove move)
    {
        if (!Enum.IsDefined(typeof(AmbrosiaMove), move) || !unlocked.Add(move))
            return;

        PlayerPrefs.SetInt(KeyPrefix + move, 1);
        CampaignSaveSlots.AutoSave();
        NotifyUnlocked(move);
    }

    public void NotifyLocked(AmbrosiaMove move)
    {
        var listeners = OnLockedMoveAttempt;
        if (listeners == null) return;
        foreach (Action<AmbrosiaMove> listener in listeners.GetInvocationList())
        {
            try { listener(move); }
            catch (Exception ex) { Debug.LogException(ex, this); }
        }
    }

    [ContextMenu("Unlock All Moves (testing)")]
    public void UnlockAll()
    {
        foreach (AmbrosiaMove move in Enum.GetValues(typeof(AmbrosiaMove)))
            Unlock(move);
    }

    [ContextMenu("Reset Unlocks (current campaign only)")]
    public void ResetAll()
    {
        // Explicit debug/manual reset only, never called automatically at launch.
        unlocked.Clear();
        foreach (AmbrosiaMove move in Enum.GetValues(typeof(AmbrosiaMove)))
            PlayerPrefs.SetInt(KeyPrefix + move, 0);

        CampaignSaveSlots.AutoSave();
        NotifyUnlocksChanged();
        Debug.Log("[Ambrosia] All abilities are now locked in this campaign.");
    }

    private void NotifyUnlocked(AmbrosiaMove move)
    {
        var listeners = OnUnlocked;
        if (listeners != null)
        {
            foreach (Action<AmbrosiaMove> listener in listeners.GetInvocationList())
            {
                try { listener(move); }
                catch (Exception ex) { Debug.LogException(ex, this); }
            }
        }
        NotifyUnlocksChanged();
        Debug.Log("[Ambrosia] Unlocked: " + move);
    }

    internal void NotifyUnlocksChanged()
    {
        var listeners = OnUnlocksChanged;
        if (listeners == null) return;
        foreach (Action listener in listeners.GetInvocationList())
        {
            try { listener(); }
            catch (Exception ex) { Debug.LogException(ex, this); }
        }
    }
}
