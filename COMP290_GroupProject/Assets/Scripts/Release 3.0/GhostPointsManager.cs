using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GhostPointsManager : MonoBehaviour
{
    public static GhostPointsManager Instance { get; private set; }

    public const int MaxPoints = 250;

    // Kept for source compatibility. CampaignSaveSlots now owns startup.
    public static bool ResetOnLaunch = false;

    // Persistent collectibles should not reappear on death/restart.
    // Opt in to the old attempt-rollback behaviour only if specifically desired.
    public static bool RestoreOnLevelRestart = false;

    const int SaveVersion = 3;
    const string VersionKey = "GhostPoints_SaveVersion";
    const string TotalKey = "GhostPoints_Total";
    const string BalanceKey = "GhostPoints_Balance";
    const string CollectedKey = "GhostPoints_CollectedIds";

    readonly HashSet<string> collectedIds = new HashSet<string>(StringComparer.Ordinal);
    readonly HashSet<string> levelStartIds = new HashSet<string>(StringComparer.Ordinal);
    int levelStartTotal;
    string lastSceneName = "";

    public int TotalPoints { get; private set; }
    public int Balance { get; private set; }
    public event Action<int> OnPointsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        ResetOnLaunch = false;
        RestoreOnLevelRestart = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoCreate()
    {
        if (Instance != null) return;
        new GameObject("GhostPointsManager").AddComponent<GhostPointsManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Never erase a selected save at launch.
        CampaignSaveSlots.EnsureWorkspaceRestored();
        ReloadFromWorkspace();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // Called synchronously when a file is loaded, created or detached.
    // In-memory state MUST change as well as the PlayerPrefs working copy.
    public void ReloadFromWorkspace(bool notify = true)
    {
        TotalPoints = Mathf.Clamp(PlayerPrefs.GetInt(TotalKey, 0), 0, MaxPoints);
        Balance = Mathf.Max(0, PlayerPrefs.GetInt(BalanceKey, 0));
        collectedIds.Clear();
        foreach (string id in PlayerPrefs.GetString(CollectedKey, "").Split('|'))
            if (!string.IsNullOrEmpty(id)) collectedIds.Add(id);

        // Loading another slot into the same scene is not a level restart.
        lastSceneName = "";
        TakeLevelSnapshot();
        if (notify) NotifyPointsChanged();
        Debug.Log($"[Ghost] Active slot={CampaignSaveSlots.ActiveSlot}, total={TotalPoints}, balance={Balance}, collected={collectedIds.Count}");
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        if (RestoreOnLevelRestart && scene.name == lastSceneName)
            RestoreLevelStart();
        else
            TakeLevelSnapshot();
        lastSceneName = scene.name;
    }

    void TakeLevelSnapshot()
    {
        levelStartTotal = TotalPoints;
        levelStartIds.Clear();
        foreach (string id in collectedIds) levelStartIds.Add(id);
    }

    public void LevelCompleted()
    {
        TakeLevelSnapshot();
        Save();
    }

    // Kept for callers of the old API. The persistent default never rolls
    // back collected ghosts, including when a Quit to Menu button calls this.
    public void RestoreLevelStart()
    {
        if (!RestoreOnLevelRestart) return;
        if (TotalPoints == levelStartTotal && collectedIds.SetEquals(levelStartIds)) return;

        int gainedThisAttempt = Mathf.Max(0, TotalPoints - levelStartTotal);
        collectedIds.Clear();
        foreach (string id in levelStartIds) collectedIds.Add(id);
        TotalPoints = levelStartTotal;
        Balance = Mathf.Max(0, Balance - gainedThisAttempt);
        Save();
        NotifyPointsChanged();
    }

    public bool IsCollected(string ghostId) =>
        !string.IsNullOrEmpty(ghostId) && collectedIds.Contains(ghostId);

    public bool AddPoints(string ghostId, int points)
    {
        // Existing PlayerPrefs working-copy format uses '|'; keep IDs safe.
        if (string.IsNullOrWhiteSpace(ghostId) || ghostId.Contains("|"))
        {
            Debug.LogError("[Ghost] Invalid collectible ID; use a unique non-empty ID without '|'.");
            return false;
        }
        if (!collectedIds.Add(ghostId)) return false;

        int gained = Mathf.Clamp(points, 0, MaxPoints - TotalPoints);
        TotalPoints += gained;
        Balance = (int)Math.Min(int.MaxValue, (long)Balance + gained);
        Save();
        NotifyPointsChanged();
        return true;
    }

    public bool TrySpend(int cost)
    {
        if (!TrySpendForUpgrade(cost)) return false;
        CampaignSaveSlots.AutoSave();
        NotifyPointsChanged();
        return true;
    }

    // Stages a deduction without writing the slot or notifying UI.
    // AmbrosiaUpgradeManager commits the deduction and unlock together.
    internal bool TrySpendForUpgrade(int cost)
    {
        if (cost < 0 || Balance < cost) return false;
        Balance -= cost;
        WriteWorkspace();
        return true;
    }

    internal void NotifyPointsChanged()
    {
        var listeners = OnPointsChanged;
        if (listeners == null) return;
        foreach (Action<int> listener in listeners.GetInvocationList())
        {
            try { listener(Balance); }
            catch (Exception ex) { Debug.LogException(ex, this); }
        }
    }

    public void AddBonus(int points)
    {
        if (points <= 0) return;
        Balance = (int)Math.Min(int.MaxValue, (long)Balance + points);
        Save();
        NotifyPointsChanged();
    }

    public bool AllCollected => TotalPoints >= MaxPoints;

    void WriteWorkspace()
    {
        PlayerPrefs.SetInt(VersionKey, SaveVersion);
        PlayerPrefs.SetInt(TotalKey, TotalPoints);
        PlayerPrefs.SetInt(BalanceKey, Balance);
        var ids = new List<string>(collectedIds);
        ids.Sort(StringComparer.Ordinal);
        PlayerPrefs.SetString(CollectedKey, string.Join("|", ids));
    }

    void Save()
    {
        WriteWorkspace();
        // Saves only the selected existing checkpoint. If no file is selected,
        // the working copy can still be explicitly saved through any File row.
        CampaignSaveSlots.AutoSave();
    }

    public void NewGame()
    {
        // Legacy button: detach before clearing, so another file stays intact.
        CampaignSaveSlots.StartUnsavedCampaign();
    }

    public void GameOver()
    {
        // Game over must never erase saved collections, purchases or abilities.
        // The player can select a new game or explicitly delete a file instead.
        Debug.Log("[Ghost] Game over: retaining campaign progression.");
    }

    [ContextMenu("Reset Ghost Progress (current campaign only)")]
    public void ResetProgress()
    {
        // Explicit debug/manual reset; not invoked on launch or game over.
        collectedIds.Clear();
        TotalPoints = 0;
        Balance = 0;
        TakeLevelSnapshot();
        Save();
        NotifyPointsChanged();
    }
}
