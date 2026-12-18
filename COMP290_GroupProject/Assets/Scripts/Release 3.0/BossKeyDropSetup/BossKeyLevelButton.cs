using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public class BossKeyLevelButton : MonoBehaviour
{
    [SerializeField, Range(1, 7)] private int levelNumber = 1;
    [Tooltip("Optional child lock icon/overlay. Do not assign the button itself.")]
    [SerializeField] private GameObject lockedOverlay;
    [SerializeField] private TMP_Text lockText;
    [SerializeField] private bool loadSceneOnClick = true;
    [Header("Unlocked Appearance")]
    [Tooltip("Child GameObject containing the normal stage title. Keep it separate from the lock overlay and lock text. Do not assign the button itself.")]
    [SerializeField] private GameObject unlockedContent;
    private Button button;
    private void Awake() { button = GetComponent<Button>(); }
    private void OnEnable()
    {
        if (button == null) button = GetComponent<Button>();
        BossKeyProgress.Changed += Refresh;
        button.onClick.RemoveListener(LoadLevel);
        if (loadSceneOnClick) button.onClick.AddListener(LoadLevel);
        Refresh();
    }
    private void OnDisable()
    {
        BossKeyProgress.Changed -= Refresh;
        if (button != null) button.onClick.RemoveListener(LoadLevel);
    }
    public void Refresh()
    {
        bool unlocked = BossKeyProgress.IsLevelUnlocked(levelNumber);
        if (button != null) button.interactable = unlocked;
        SetVisualActive(lockedOverlay, !unlocked);
        if (lockText != null)
        {
            lockText.text = unlocked ? "" : $"Stage {levelNumber} - Locked";
            lockText.enabled = !unlocked;
            if (lockText.gameObject != lockedOverlay)
                SetVisualActive(lockText.gameObject, !unlocked);
        }
        SetVisualActive(unlockedContent, unlocked);
    }

    private void SetVisualActive(GameObject visual, bool visible)
    {
        if (visual == null) return;
        // Never disable the button, this script or an ancestor of either.
        if (visual == gameObject || transform.IsChildOf(visual.transform)) return;
        if (visual.activeSelf != visible) visual.SetActive(visible);
    }
    public void LoadLevel()
    {
        if (!BossKeyProgress.IsLevelUnlocked(levelNumber)) return;
        string scene = BossKeyProgress.SceneForLevel(levelNumber);
        if (string.IsNullOrEmpty(scene) || !Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"[BossKeys] Scene '{scene}' is not in the build scene list.", this);
            return;
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }
    // Optional new-game button. Only resets boss keys, not scores or ghost points.
    public void ResetKeyProgress() => BossKeyProgress.ResetKeys();
}
