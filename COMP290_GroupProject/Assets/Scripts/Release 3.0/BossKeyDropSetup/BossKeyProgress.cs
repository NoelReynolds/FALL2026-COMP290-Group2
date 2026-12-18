using System;
using UnityEngine;

// One persistent save for the six boss keys; no scene manager object required.
public static class BossKeyProgress
{
    public const int KeyCount = 6;
    public const int LevelCount = 7;
    private const string SaveKey = "COMP290.BossKeys.v1";
    private const int AllKeysMask = (1 << KeyCount) - 1;
    private static readonly string[] Scenes = {
        "Cemetery Crypt Inside v13", "Cemetery Outside v14",
        "Gothic Town v13", "Cemetery Church Inside v13",
        "Gothic ForestSwamp v10", "Gothic Wasteland v8",
        "Gothic LivingTissue v8"
    };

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
    private static int Mask => PlayerPrefs.GetInt(SaveKey, 0) & AllKeysMask;
    public static bool IsValidKey(int key) => key >= 1 && key <= KeyCount;
    public static bool HasKey(int key) => IsValidKey(key) && (Mask & (1 << (key - 1))) != 0;
    public static int CollectedCount
    {
        get { int count = 0; int mask = Mask; for (int i = 0; i < KeyCount; i++) if ((mask & (1 << i)) != 0) count++; return count; }
    }
    public static int LevelNumber(string sceneName)
    {
        int index = Array.IndexOf(Scenes, sceneName);
        return index < 0 ? 0 : index + 1;
    }
    public static string SceneForLevel(int level) => level >= 1 && level <= LevelCount ? Scenes[level - 1] : null;
    public static string NextScene(string current)
    {
        int level = LevelNumber(current);
        return level == LevelCount ? "EndScreen" : level > 0 ? SceneForLevel(level + 1) : null;
    }
    public static bool IsLevelUnlocked(int level)
    {
        if (level < 1 || level > LevelCount) return false;
        int required = (1 << (level - 1)) - 1;
        return (Mask & required) == required;
    }
    public static int FirstMissingKeyForExit(string sceneName)
    {
        int level = LevelNumber(sceneName);
        if (level == 0) return -1;
        int needed = Mathf.Min(level, KeyCount);
        for (int key = 1; key <= needed; key++) if (!HasKey(key)) return key;
        return 0;
    }
    public static bool TryCollectKey(int key)
    {
        if (!IsValidKey(key) || HasKey(key)) return false;
        PlayerPrefs.SetInt(SaveKey, Mask | (1 << (key - 1)));
        PlayerPrefs.Save();
        Debug.Log($"[BossKeys] Key {key} collected. {CollectedCount}/{KeyCount} saved.");
        CampaignSaveSlots.AutoSave();
        NotifyChanged();
        return true;
    }
    public static void ResetKeys()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        CampaignSaveSlots.KeysReset();
        PlayerPrefs.Save();
        NotifyChanged();
        Debug.Log("[BossKeys] Key progress reset. Only level 1 is unlocked.");
    }
    public static void RefreshFromSave() => NotifyChanged();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents() { Changed = null; }
}
