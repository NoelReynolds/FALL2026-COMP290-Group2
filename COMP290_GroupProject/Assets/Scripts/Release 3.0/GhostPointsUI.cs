using TMPro;
using UnityEngine;

[RequireComponent(typeof(TMP_Text))]
public class GhostPointsUI : MonoBehaviour
{
    [SerializeField] string format = "Ghost Points: {0}   (found {1} / {2})";

    TMP_Text label;

    void Awake()
    {
        label = GetComponent<TMP_Text>();
    }

    void OnEnable()
    {
        var manager = GhostPointsManager.Instance;
        if (manager == null) return;

        manager.OnPointsChanged += Refresh;
        Refresh(manager.Balance);
    }

    void OnDisable()
    {
        if (GhostPointsManager.Instance != null)
            GhostPointsManager.Instance.OnPointsChanged -= Refresh;
    }

    void Refresh(int balance)
    {
        var manager = GhostPointsManager.Instance;
        label.text = string.Format(format, balance, manager.TotalPoints, GhostPointsManager.MaxPoints);
    }
}
