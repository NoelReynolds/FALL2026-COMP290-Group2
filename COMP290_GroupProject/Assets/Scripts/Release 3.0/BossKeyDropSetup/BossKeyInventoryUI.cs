using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
[DefaultExecutionOrder(10000)]
public class BossKeyInventoryUI : MonoBehaviour
{
    [Tooltip("Assign six DIFFERENT UI Image components containing the key artwork (not the slot background), in key order 1-6.")]
    [SerializeField] private Image[] keyIcons = new Image[BossKeyProgress.KeyCount];
    [SerializeField] private Sprite[] keySprites = new Sprite[BossKeyProgress.KeyCount];
    [SerializeField] private TMP_Text collectedCountText;
    [Header("Key appearance")]
    [SerializeField, Range(0f, 1f)] private float uncollectedOpacity = 0.25f;
    [SerializeField, Range(0f, 1f)] private float collectedOpacity = 1f;
    [Tooltip("Use Unity's standard UI material, which respects transparency. Disable if your custom material supports UI alpha.")]
    [SerializeField] private bool useDefaultUIMaterial = true;
    [SerializeField] private bool logOnEnable = true;

    private void OnEnable()
    {
        BossKeyProgress.Changed += Refresh;
        ApplyAppearance(false, logOnEnable);
    }
    private void OnDisable() { BossKeyProgress.Changed -= Refresh; }
    private void LateUpdate() { Refresh(); }
    public void Refresh() { ApplyAppearance(false, false); }

    private void ApplyAppearance(bool previewMissing, bool log)
    {
        if (log) Debug.Log($"[BossKeys UI V5] Panel={name}; saved={BossKeyProgress.CollectedCount}/6; icon array length={keyIcons?.Length ?? 0}; active={isActiveAndEnabled}.", this);
        for (int i = 0; i < BossKeyProgress.KeyCount; i++)
        {
            if (keyIcons == null || i >= keyIcons.Length || keyIcons[i] == null)
            {
                if (log) Debug.LogWarning($"[BossKeys UI V5] Key {i + 1}: Image NOT ASSIGNED.", this);
                continue;
            }
            Image icon = keyIcons[i];
            if (icon.gameObject == gameObject || transform.IsChildOf(icon.transform))
            {
                if (log) Debug.LogWarning("[BossKeys UI V5] Assign the artwork-only Image, not the panel or its parent.", icon);
                continue;
            }
            bool duplicate = false;
            for (int j = 0; j < i; j++) if (keyIcons[j] == icon) duplicate = true;
            if (duplicate)
            {
                if (log) Debug.LogWarning($"[BossKeys UI V5] Key {i + 1}: duplicate Image '{icon.name}'. Assign a different Image.", icon);
                continue;
            }
            if (keySprites != null && i < keySprites.Length && keySprites[i] != null && icon.sprite != keySprites[i]) icon.sprite = keySprites[i];
            bool owned = !previewMissing && BossKeyProgress.HasKey(i + 1);
            float opacity = Mathf.Clamp01(owned ? collectedOpacity : uncollectedOpacity);
            // Apply opacity once, via CanvasGroup on the actual icon, not the entire menu.
            // Default UI material honors group transparency. Keep the other alpha multipliers at one.
            CanvasGroup group = icon.GetComponent<CanvasGroup>();
            if (group == null)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) group = UnityEditor.Undo.AddComponent<CanvasGroup>(icon.gameObject);
                else
#endif
                    group = icon.gameObject.AddComponent<CanvasGroup>();
            }
            if (!Mathf.Approximately(group.alpha, opacity)) group.alpha = opacity;
            if (useDefaultUIMaterial && icon.material != icon.defaultMaterial) icon.material = null;
            Color tint = icon.color;
            if (!Mathf.Approximately(tint.a, 1f)) { tint.a = 1f; icon.color = tint; }
            if (!Mathf.Approximately(icon.canvasRenderer.GetAlpha(), 1f)) icon.canvasRenderer.SetAlpha(1f);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            if (icon.gameObject != gameObject && !icon.gameObject.activeSelf) icon.gameObject.SetActive(true);
            icon.enabled = icon.sprite != null || icon.overrideSprite != null;
            if (log)
            {
                Debug.Log($"[BossKeys UI V5] Key {i + 1}: {icon.name}; collected={owned}; CanvasGroup alpha={group.alpha:F2}; image alpha={icon.color.a:F2}; active={icon.gameObject.activeInHierarchy}; sprite={(icon.overrideSprite != null || icon.sprite != null)}; material={icon.material.name}.", icon);
                if (icon.transform.childCount > 0) Debug.LogWarning("[BossKeys UI V5] Icon has children; assign the artwork-only Image to avoid fading other UI.", icon);
                if (icon.GetComponent<Animator>() != null) Debug.LogWarning("[BossKeys UI V5] Animator on key icon may override opacity.", icon);
            }
        }
        if (collectedCountText != null)
        {
            string count = $"Boss Keys: {(previewMissing ? 0 : BossKeyProgress.CollectedCount)}/{BossKeyProgress.KeyCount}";
            if (collectedCountText.text != count) collectedCountText.text = count;
        }
    }

    [ContextMenu("Test / Refresh and log key icons")]
    private void LogKeyIcons() { ApplyAppearance(false, true); }
    [ContextMenu("Test / Reset all six saved keys (Play Mode)")]
    private void ResetTestKeys()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[BossKeys UI V5] Enter Play Mode first.", this); return; }
        BossKeyProgress.ResetKeys();
        ApplyAppearance(false, true);
        Debug.Log("[BossKeys UI V5] Saved keys reset. Restart the level if the boss has already died.", this);
    }
    [ContextMenu("Preview / Show all six keys faded (Edit Mode)")]
    private void PreviewMissingKeys()
    {
        if (Application.isPlaying) { Debug.LogWarning("[BossKeys UI V5] Edit Mode preview only.", this); return; }
#if UNITY_EDITOR
        if (keyIcons != null) foreach (Image icon in keyIcons)
        {
            if (icon == null) continue;
            UnityEditor.Undo.RecordObjects(new UnityEngine.Object[] { icon, icon.gameObject }, "Preview boss keys");
            CanvasGroup group = icon.GetComponent<CanvasGroup>();
            if (group != null) UnityEditor.Undo.RecordObject(group, "Preview boss keys");
        }
        if (collectedCountText != null) UnityEditor.Undo.RecordObject(collectedCountText, "Preview boss keys");
#endif
        ApplyAppearance(true, true);
#if UNITY_EDITOR
        if (gameObject.scene.IsValid() && gameObject.scene.isLoaded) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }
}
