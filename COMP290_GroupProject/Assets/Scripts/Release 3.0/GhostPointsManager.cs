using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps track of ghost points across all levels (up to MaxPoints). Survives scene loads
/// (DontDestroyOnLoad) and saves to PlayerPrefs. Creates itself automatically.
///
///   TotalPoints = every ghost point you have FOUND (max 100). Never goes down.
///   Balance     = ghost points you can still SPEND at the upgrade menu.
/// </summary>
public class GhostPointsManager : MonoBehaviour
{
    public static GhostPointsManager Instance { get; private set; }

    public const int MaxPoints = 250;


    const bool ResetOnEditorPlay = true;

    const string TotalKey = "GhostPoints_Total";
    const string BalanceKey = "GhostPoints_Balance";
    const string CollectedKey = "GhostPoints_CollectedIds";

    readonly HashSet<string> collectedIds = new HashSet<string>();

    public int TotalPoints { get; private set; }

    public int Balance { get; private set; }

    public event Action<int> OnPointsChanged;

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

#if UNITY_EDITOR
        if (ResetOnEditorPlay)
        {
            PlayerPrefs.DeleteKey(TotalKey);
            PlayerPrefs.DeleteKey(BalanceKey);
            PlayerPrefs.DeleteKey(CollectedKey);
        }
#endif

        TotalPoints = PlayerPrefs.GetInt(TotalKey, 0);

        Balance = PlayerPrefs.GetInt(BalanceKey, TotalPoints);

        string saved = PlayerPrefs.GetString(CollectedKey, "");
        if (!string.IsNullOrEmpty(saved))
            foreach (string id in saved.Split('|'))
                collectedIds.Add(id);
    }

    public bool IsCollected(string ghostId)
    {
        return collectedIds.Contains(ghostId);
    }

    public bool AddPoints(string ghostId, int points)
    {
        if (!collectedIds.Add(ghostId)) return false;

        int gained = Mathf.Clamp(points, 0, MaxPoints - TotalPoints);
        TotalPoints += gained;
        Balance += gained;

        Save();
        OnPointsChanged?.Invoke(Balance);
        return true;
    }


    public bool TrySpend(int cost)
    {
        if (cost <= 0) return true;
        if (Balance < cost) return false;

        Balance -= cost;
        Save();
        OnPointsChanged?.Invoke(Balance);
        return true;
    }

    public void AddBonus(int points)
    {
        if (points <= 0) return;

        Balance += points;
        Save();
        OnPointsChanged?.Invoke(Balance);
    }

    public bool AllCollected => TotalPoints >= MaxPoints;

    void Save()
    {
        PlayerPrefs.SetInt(TotalKey, TotalPoints);
        PlayerPrefs.SetInt(BalanceKey, Balance);
        PlayerPrefs.SetString(CollectedKey, string.Join("|", collectedIds));
        PlayerPrefs.Save();
    }

    [ContextMenu("Reset Ghost Progress")]
    public void ResetProgress()
    {
        collectedIds.Clear();
        PlayerPrefs.DeleteKey(TotalKey);
        PlayerPrefs.DeleteKey(BalanceKey);
        PlayerPrefs.DeleteKey(CollectedKey);
        PlayerPrefs.Save();

        TotalPoints = 0;
        Balance = 0;
        OnPointsChanged?.Invoke(Balance);
    }
}
