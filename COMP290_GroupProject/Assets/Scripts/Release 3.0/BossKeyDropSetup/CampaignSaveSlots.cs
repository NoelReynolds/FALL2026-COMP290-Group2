using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Seven independent campaign checkpoint files. Existing PlayerPrefs are the
// working copy for the selected slot so old inventory and UI scripts still work.
public static class CampaignSaveSlots
{
    public const int SlotCount = 7;
    private const string ActiveKey = "COMP290.SaveSlots.Active.v1";
    private const string ResumeKey = "COMP290.SaveSlots.Resume.v1";
    private const string BossMaskKey = "COMP290.BossKeys.v1";
    private const int FullMask = (1 << BossKeyProgress.KeyCount) - 1;
    private const int Version = 2;
    private const int LegacyVersion = 1;
    private const string GhostTotalKey = "GhostPoints_Total";
    private const string GhostBalanceKey = "GhostPoints_Balance";
    private const string GhostIdsKey = "GhostPoints_CollectedIds";
    private const string GhostVersionKey = "GhostPoints_SaveVersion";
    private const string AmbrosiaPrefix = "AmbrosiaUnlocked_";
    private const int AmbrosiaMaskLimit = (1 << 5) - 1;
    private static bool workspaceRestored;
    public static event Action Changed;
    private static void NotifyChanged()
    {
        var listeners = Changed;
        if (listeners == null) return;
        foreach (Action listener in listeners.GetInvocationList())
        {
            try { listener(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
    public static int ActiveSlot
    {
        get
        {
            int slot = PlayerPrefs.GetInt(ActiveKey, 0);
            return ValidSlot(slot) ? slot : 0;
        }
    }
    public static string Folder => Path.Combine(Application.persistentDataPath, "CampaignSaves");

    [Serializable]
    public sealed class SaveData
    {
        public int version;
        public int keyMask;
        public int resumeLevel;
        public bool campaignCompleted;
        public float[] bestTimes;
        public string savedUtc;

        // Version 2: exact collected IDs, spendable balance and all five unlocks.
        public int ghostTotal;
        public int ghostBalance;
        public string[] ghostCollectedIds;
        public int ambrosiaMask;
    }
    private const string CompletedKey = "COMP290.SaveSlots.Completed.v1";
    private static bool ValidSlot(int slot) => slot >= 1 && slot <= SlotCount;
    private static string FilePath(int slot) => Path.Combine(Folder, $"slot_{slot:00}.json");
    // Diagnostic only; does not change the active slot or write any data.
    public static string GetSlotFilePath(int slot) => ValidSlot(slot) ? FilePath(slot) : null;
    public static bool Exists(int slot) => ValidSlot(slot) && (File.Exists(FilePath(slot)) || File.Exists(FilePath(slot) + ".bak"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Changed = null;
        workspaceRestored = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RestoreActiveWorkspace() => EnsureWorkspaceRestored();

    // Manager Awake calls this too. The order of BeforeSceneLoad callbacks is
    // not guaranteed, so whichever manager initializes first restores the slot.
    public static void EnsureWorkspaceRestored()
    {
        if (workspaceRestored) return;
        workspaceRestored = true;
        int slot = ActiveSlot;
        if (slot != 0 && TryRead(slot, out SaveData data, out string error))
        {
            Apply(data, slot);
            Debug.Log($"[CampaignSave V2] Restored slot {slot}; keys={CountKeys(data.keyMask)}/{BossKeyProgress.KeyCount}; mask={data.keyMask}.");
            return;
        }

        // A new or unselected campaign must not inherit stale PlayerPrefs.
        // Never modify or delete any existing slot JSON or backup here.
        // Players must explicitly save their progress to a slot to keep it.
        if (slot != 0)
            Debug.LogWarning($"[CampaignSave V2] Slot {slot} unavailable; select a valid file from the save menu.");
        Apply(Blank(), 0);
        Debug.Log("[CampaignSave V2] No valid active slot. Fresh campaign; only stage 1 unlocked.");
    }

    private static int HighestUnlocked(int mask)
    {
        int level = 1;
        while (level <= BossKeyProgress.KeyCount && (mask & (1 << (level - 1))) != 0) level++;
        return level;
    }
    public static int CountKeys(int mask)
    {
        int result = 0;
        for (int i = 0; i < BossKeyProgress.KeyCount; i++) if ((mask & (1 << i)) != 0) result++;
        return result;
    }
    private static SaveData Blank() => new SaveData { version = Version, keyMask = 0, resumeLevel = 1, bestTimes = new float[BossKeyProgress.LevelCount], ghostCollectedIds = new string[0], savedUtc = DateTime.UtcNow.ToString("o") };
    private static SaveData Capture(int resumeOverride = 0)
    {
        SaveData data = Blank();
        data.keyMask = PlayerPrefs.GetInt(BossMaskKey, 0) & FullMask;
        int resume = resumeOverride > 0 ? resumeOverride : PlayerPrefs.GetInt(ResumeKey, HighestUnlocked(data.keyMask));
        data.resumeLevel = Mathf.Clamp(resume, 1, HighestUnlocked(data.keyMask));
        data.campaignCompleted = data.keyMask == FullMask && PlayerPrefs.GetInt(CompletedKey, 0) == 1;
        for (int i = 0; i < data.bestTimes.Length; i++)
            data.bestTimes[i] = PlayerPrefs.GetFloat(BossKeyProgress.SceneForLevel(i + 1) + "_Score", 0f);
        data.ghostTotal = Mathf.Clamp(PlayerPrefs.GetInt(GhostTotalKey, 0), 0, GhostPointsManager.MaxPoints);
        data.ghostBalance = Mathf.Max(0, PlayerPrefs.GetInt(GhostBalanceKey, 0));
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in PlayerPrefs.GetString(GhostIdsKey, "").Split('|'))
            if (!string.IsNullOrEmpty(id)) ids.Add(id);
        data.ghostCollectedIds = new string[ids.Count];
        ids.CopyTo(data.ghostCollectedIds);
        Array.Sort(data.ghostCollectedIds, StringComparer.Ordinal);

        foreach (AmbrosiaMove move in Enum.GetValues(typeof(AmbrosiaMove)))
            if (PlayerPrefs.GetInt(AmbrosiaPrefix + move, 0) == 1)
                data.ambrosiaMask |= 1 << (int)move;
        return data;
    }

    // Old saves keep stages, boss keys and scores. They did not contain ghost
    // data, so they get empty new fields instead of inheriting another slot.
    private static bool TryDecode(string json, out SaveData data)
    {
        data = JsonUtility.FromJson<SaveData>(json);
        if (data == null) return false;
        if (data.version == LegacyVersion)
        {
            data.ghostTotal = 0;
            data.ghostBalance = 0;
            data.ghostCollectedIds = new string[0];
            data.ambrosiaMask = 0;
            data.version = Version;
        }
        return Validate(data);
    }

    private static bool Validate(SaveData data)
    {
        if (data == null || data.version != Version || data.keyMask < 0 || data.keyMask > FullMask ||
            data.resumeLevel < 1 || data.resumeLevel > HighestUnlocked(data.keyMask) ||
            data.bestTimes == null || data.bestTimes.Length != BossKeyProgress.LevelCount ||
            (data.campaignCompleted && data.keyMask != FullMask)) return false;
        foreach (float time in data.bestTimes) if (float.IsNaN(time) || float.IsInfinity(time) || time < 0f) return false;
        if (data.ghostTotal < 0 || data.ghostTotal > GhostPointsManager.MaxPoints ||
            data.ghostBalance < 0 || data.ghostCollectedIds == null ||
            data.ambrosiaMask < 0 || (data.ambrosiaMask & ~AmbrosiaMaskLimit) != 0)
            return false;
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in data.ghostCollectedIds)
            if (string.IsNullOrEmpty(id) || id.IndexOf('|') >= 0 || !seenIds.Add(id)) return false;
        return true;
    }
    public static bool TryRead(int slot, out SaveData data, out string error)
    {
        data = null;
        error = "No save file in this slot.";
        if (!ValidSlot(slot)) { error = "Slot must be 1-7."; return false; }
        foreach (string path in new[] { FilePath(slot), FilePath(slot) + ".bak" })
        {
            if (!File.Exists(path)) continue;
            try
            {
                if (!TryDecode(File.ReadAllText(path), out SaveData loaded)) { error = "Invalid or incompatible save file."; continue; }
                data = loaded;
                error = null;
                return true;
            }
            catch (Exception ex) { error = ex.Message; }
        }
        return false;
    }
    private static bool Write(int slot, SaveData data, out string error)
    {
        error = null;
        if (!ValidSlot(slot) || !Validate(data)) { error = "Invalid save slot or campaign data."; return false; }
        string path = FilePath(slot), temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            data.savedUtc = DateTime.UtcNow.ToString("o");
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            // Preserve the previous version if the replacement is interrupted.
            if (File.Exists(path))
            {
                // Do not overwrite the only valid backup with a corrupt primary.
                // Verify the primary before allowing File.Replace to back it up.
                bool primaryValid = false;
                try
                {
                    primaryValid = TryDecode(File.ReadAllText(path), out _);
                }
                catch (Exception) { }

                if (primaryValid)
                    File.Replace(temp, path, path + ".bak");
                else
                    File.Replace(temp, path, null);
            }
            else File.Move(temp, path);

            Debug.Log($"[CampaignSave V2] WRITE slot {slot:00} -> {path} | ghosts={data.ghostCollectedIds.Length}, total={data.ghostTotal}, balance={data.ghostBalance}, abilities={data.ambrosiaMask}");
            return true;
        }
        catch (Exception ex) { error = ex.Message; Debug.LogError("[CampaignSave] Save failed: " + error); return false; }
        finally { try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { } }
    }
    private static void Apply(SaveData data, int slot)
    {
        PlayerPrefs.SetInt(BossMaskKey, data.keyMask);
        PlayerPrefs.SetInt(ResumeKey, data.resumeLevel);
        PlayerPrefs.SetInt(CompletedKey, data.campaignCompleted ? 1 : 0);
        PlayerPrefs.SetInt(ActiveKey, slot);

        // Replace the entire working copy, including both zero and false values.
        // This is what isolates file 1 from files 2-7.
        PlayerPrefs.SetInt(GhostVersionKey, 3);
        PlayerPrefs.SetInt(GhostTotalKey, data.ghostTotal);
        PlayerPrefs.SetInt(GhostBalanceKey, data.ghostBalance);
        PlayerPrefs.SetString(GhostIdsKey, string.Join("|", data.ghostCollectedIds));
        foreach (AmbrosiaMove move in Enum.GetValues(typeof(AmbrosiaMove)))
            PlayerPrefs.SetInt(AmbrosiaPrefix + move,
                (data.ambrosiaMask & (1 << (int)move)) != 0 ? 1 : 0);

        for (int i = 0; i < data.bestTimes.Length; i++)
            PlayerPrefs.SetFloat(BossKeyProgress.SceneForLevel(i + 1) + "_Score", data.bestTimes[i]);
        PlayerPrefs.Save();
        // Update both live persistent managers before the new scene starts.
        // These methods only read; they do not autosave or clear any other slot.
        GhostPointsManager.Instance?.ReloadFromWorkspace(false);
        AmbrosiaUpgradeManager.Instance?.ReloadFromWorkspace(false);
        // Publish only after BOTH caches have been restored.
        GhostPointsManager.Instance?.NotifyPointsChanged();
        AmbrosiaUpgradeManager.Instance?.NotifyUnlocksChanged();
        BossKeyProgress.RefreshFromSave();
        NotifyChanged();
    }
    // Legacy New Game buttons may call this; no existing JSON is overwritten.
    // The seven-slot menu should instead call LoadOrCreate(selectedSlot).
    public static void StartUnsavedCampaign()
    {
        EnsureWorkspaceRestored();
        Apply(Blank(), 0);
        Debug.Log("[CampaignSave V2] Started a new unsaved campaign; existing files untouched.");
    }

    // Delete only this slot, including its recovery files. If it was active,
    // clear the known campaign workspace and detach autosave before notifying UI.
    public static bool DeleteSlot(int slot, out string error)
    {
        error = null;
        if (!ValidSlot(slot)) { error = "Invalid slot."; return false; }
        if (ActiveSlot == slot && BossKeyProgress.LevelNumber(SceneManager.GetActiveScene().name) > 0)
        {
            error = "Return to the title screen before deleting the active file.";
            return false;
        }
        string path = FilePath(slot);
        try
        {
            // Delete backup first so a deleted primary cannot be resurrected.
            File.Delete(path + ".tmp");
            File.Delete(path + ".bak");
            File.Delete(path);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Debug.LogError("[CampaignSave] Delete failed: " + error);
            return false;
        }
        if (ActiveSlot == slot)
        {
            // Apply blank to working campaign keys/scores only, not other files.
            // Slot zero means no active save; subsequent AutoSave cannot recreate it.
            Apply(Blank(), 0);
        }
        else NotifyChanged();
        Debug.Log($"[CampaignSave] Deleted slot {slot} and its backup.");
        return true;
    }

    // Save current working progress into the selected slot. UI handles overwrite confirmation.
    public static bool SaveCurrentToSlot(int slot, out string error)
    {
        int sceneLevel = BossKeyProgress.LevelNumber(SceneManager.GetActiveScene().name);
        SaveData data = Capture(sceneLevel);
        if (!Write(slot, data, out error)) return false;
        PlayerPrefs.SetInt(ResumeKey, data.resumeLevel);
        PlayerPrefs.SetInt(ActiveKey, slot);
        PlayerPrefs.Save();
        Debug.Log($"[CampaignSave V2] Saved and selected slot {slot}: stage {data.resumeLevel}, {CountKeys(data.keyMask)}/{BossKeyProgress.KeyCount} keys.");
        NotifyChanged();
        return true;
    }
    // Call on entering or completing a stage. Never touches another slot.
    public static void StageStarted(int level)
    {
        if (level < 1 || !BossKeyProgress.IsLevelUnlocked(level)) return;
        PlayerPrefs.SetInt(ResumeKey, level);
        AutoSave();
    }
    public static void StageCompleted(int level)
    {
        if (level < 1 || level > BossKeyProgress.LevelCount) return;
        if (level == BossKeyProgress.LevelCount) PlayerPrefs.SetInt(CompletedKey, 1);
        PlayerPrefs.SetInt(ResumeKey, Mathf.Min(level + 1, BossKeyProgress.LevelCount));
        AutoSave();
    }
    public static void KeysReset()
    {
        PlayerPrefs.SetInt(ResumeKey, 1);
        PlayerPrefs.DeleteKey(CompletedKey);
        AutoSave();
    }
    public static void AutoSave()
    {
        PlayerPrefs.Save();
        int slot = ActiveSlot;
        if (slot == 0 || !Exists(slot)) return;
        if (Write(slot, Capture(), out string error)) NotifyChanged();
        // Write logs the path or error; autosave never switches slots.
    }
    // Load an existing checkpoint or explicitly create a blank campaign in an empty slot.
    public static bool LoadOrCreate(int slot, out string error)
    {
        if (!ValidSlot(slot)) { error = "Invalid slot."; return false; }
        bool exists = Exists(slot);
        SaveData data;
        if (exists) { if (!TryRead(slot, out data, out error)) return false; }
        else data = Blank();
        string scene = BossKeyProgress.SceneForLevel(data.resumeLevel);
        if (!Application.CanStreamedLevelBeLoaded(scene)) { error = "Scene missing from Build Profiles: " + scene; return false; }
        if (!exists && !Write(slot, data, out error)) return false;
        Apply(data, slot);
        Time.timeScale = 1f;
        Debug.Log($"[CampaignSave V2] {(exists ? "Loaded" : "Created")} slot {slot:00}; stage {data.resumeLevel}; ghosts={data.ghostCollectedIds.Length}, total={data.ghostTotal}, balance={data.ghostBalance}, abilities={data.ambrosiaMask}; file={FilePath(slot)}.");
        SceneManager.LoadScene(scene);
        error = null;
        return true;
    }
}
