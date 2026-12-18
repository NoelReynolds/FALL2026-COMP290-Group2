using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>Attach to the root of a BossController2D or EnemyController2D.</summary>
[DisallowMultipleComponent]
public class FloatingEnemyHealthBar2D : MonoBehaviour
{
    [Header("Target (automatic if left empty)")]
    [SerializeField] private Collider2D targetCollider;
    [Header("Placement (world units)")]
    [SerializeField, Min(0.1f)] private float barWidth = 1.8f;
    [SerializeField, Min(0.02f)] private float barHeight = 0.18f;
    [SerializeField] private float verticalOffset = 0.25f;
    [SerializeField] private float horizontalOffset = 0f;
    [SerializeField] private float depthOffset = -0.05f;
    [Header("Appearance")]
    [SerializeField] private Color healthColor = new Color32(190, 39, 48, 255);
    [SerializeField] private Color lostHealthColor = new Color32(233, 171, 72, 255);
    [SerializeField] private Color backgroundColor = new Color32(38, 24, 29, 245);
    [SerializeField] private Color borderColor = new Color32(155, 116, 62, 255);
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private bool showHealthNumbers = true;
    [SerializeField] private bool showName = false;
    [SerializeField] private string displayName = "";
    [SerializeField] private Font labelFont;
    [SerializeField, Min(0f)] private float damageTrailSpeed = 0.9f;
    [Header("Visibility")]
    [SerializeField] private bool hideUntilDamaged = false;
    [SerializeField] private bool hideOnDeath = true;
    [SerializeField] private string sortingLayer = "Default";
    [SerializeField] private int sortingOrder = 100;

    private BossController2D boss;
    private EnemyController2D enemy;
    private Transform target;
    private GameObject barObject;
    private RectTransform barRect, healthRect, trailRect;
    private Text healthText, nameText;
    private float trailFraction;
    private int previousHealth = -1, previousMax = -1;
    private bool hasTakenDamage;
    private bool initialized;
    private const float DesignWidth = 240f;
    private const float DesignHeight = 26f;

    private void Start()
    {
        // Start runs after both controllers have initialized health in Awake.
        boss = GetComponentInParent<BossController2D>();
        if (boss == null) enemy = GetComponentInParent<EnemyController2D>();
        if (boss == null && enemy == null)
        {
            Debug.LogWarning("FloatingEnemyHealthBar2D: no boss or enemy controller found on this object or a parent.", this);
            enabled = false;
            return;
        }
        target = boss != null ? boss.transform : enemy.transform;
        if (targetCollider == null)
        {
            targetCollider = target.GetComponent<BoxCollider2D>();
            if (targetCollider == null) targetCollider = target.GetComponent<Collider2D>();
            if (targetCollider == null) targetCollider = target.GetComponentInChildren<Collider2D>();
        }
        if (targetCollider == null)
        {
            Debug.LogWarning("FloatingEnemyHealthBar2D: no collider found; using sprite bounds instead.", this);
        }
        CreateBar();
        initialized = true;
        Refresh(true);
    }

    private void LateUpdate()
    {
        if (initialized) Refresh(false);
    }

    private void Refresh(bool instant)
    {
        if (barObject == null) return;
        if (target == null || (boss == null && enemy == null))
        {
            barObject.SetActive(false);
            return;
        }
        int maximum = Mathf.Max(1, boss != null ? boss.GetMaxHealth() : enemy.GetMaxHealth());
        int current = Mathf.Clamp(boss != null ? boss.GetCurrentHealth() : enemy.GetCurrentHealth(), 0, maximum);
        bool dead = boss != null ? boss.IsDead() : enemy.IsDead();
        if (current < maximum) hasTakenDamage = true;
        bool visible = target.gameObject.activeInHierarchy && (!hideOnDeath || (!dead && current > 0)) && (!hideUntilDamaged || hasTakenDamage);
        if (barObject.activeSelf != visible) barObject.SetActive(visible);

        // Independent scene object: no inherited negative scale or sprite flipping.
        Bounds b = new Bounds(target.position, Vector3.zero);
        if (targetCollider != null && targetCollider.enabled && targetCollider.gameObject.activeInHierarchy)
            b = targetCollider.bounds;
        else
        {
            SpriteRenderer sprite = target.GetComponentInChildren<SpriteRenderer>();
            if (sprite != null) b = sprite.bounds;
        }
        barRect.position = new Vector3(b.center.x + horizontalOffset,
            b.max.y + verticalOffset + Mathf.Max(0.02f, barHeight) * 0.5f,
            target.position.z + depthOffset);
        barRect.rotation = Quaternion.identity;
        barRect.localScale = new Vector3(Mathf.Max(0.1f, barWidth) / DesignWidth,
            Mathf.Max(0.02f, barHeight) / DesignHeight, 1f);

        float fraction = current / (float)maximum;
        if (instant || damageTrailSpeed <= 0f || fraction >= trailFraction)
            trailFraction = fraction;
        else
            trailFraction = Mathf.MoveTowards(trailFraction, fraction, damageTrailSpeed * Time.deltaTime);
        SetFill(healthRect, fraction);
        SetFill(trailRect, trailFraction);
        if (healthText != null && (current != previousHealth || maximum != previousMax))
            healthText.text = current + " / " + maximum;
        previousHealth = current;
        previousMax = maximum;
    }

    private void CreateBar()
    {
        barObject = new GameObject(target.name + " - Floating Health Bar", typeof(RectTransform), typeof(Canvas));
        // Keep the canvas in the same scene so unloading the level cleans it up.
        if (gameObject.scene.IsValid() && gameObject.scene.isLoaded && barObject.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(barObject, gameObject.scene);
        barRect = barObject.GetComponent<RectTransform>();
        barRect.sizeDelta = new Vector2(DesignWidth, DesignHeight);
        barRect.pivot = new Vector2(0.5f, 0.5f);
        Canvas canvas = barObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingLayerName = sortingLayer;
        canvas.sortingOrder = sortingOrder;
        // No GraphicRaycaster: the health bar never intercepts clicks.
        AddPanel("Border", barRect, borderColor, 0f);
        RectTransform inside = AddPanel("Background", barRect, backgroundColor, 3f);
        trailRect = AddPanel("Damage Trail", inside, lostHealthColor, 0f);
        healthRect = AddPanel("Health Fill", inside, healthColor, 0f);
        if (showHealthNumbers)
            healthText = MakeLabel("Health Numbers", barRect, "", 19);
        if (showName)
        {
            nameText = MakeLabel("Enemy Name", barRect,
                string.IsNullOrWhiteSpace(displayName) ? target.name : displayName, 20);
            RectTransform rt = nameText.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, 27f);
            rt.anchoredPosition = new Vector2(0f, 2f);
        }
    }

    private static RectTransform AddPanel(string objectName, RectTransform parent, Color color, float inset)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private Text MakeLabel(string objectName, RectTransform parent, string value, int size)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Text text = go.GetComponent<Text>();
        text.font = labelFont != null ? labelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = textColor;
        text.text = value;
        text.raycastTarget = false;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 9;
        text.resizeTextMaxSize = size;
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1f, -1f);
        return text;
    }

    private static void SetFill(RectTransform rect, float fraction)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void OnDisable()
    {
        if (barObject != null) barObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (initialized) Refresh(true);
    }

    private void OnDestroy()
    {
        if (barObject != null) Destroy(barObject);
    }
}
