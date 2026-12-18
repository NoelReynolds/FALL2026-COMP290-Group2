using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class AmbrosiaBarUI : MonoBehaviour
{
    [Header("What to show")]
    [Tooltip("Leave empty to find the skeleton's meter automatically (the Player tag is checked first).")]
    [SerializeField] private AmbrosiaMeter meter;

    [Tooltip("Optional text, e.g. 'Ambrosia 80 / 100'.")]
    [SerializeField] private TMP_Text label;
    [SerializeField] private string labelFormat = "Ambrosia {0} / {1}";

    [Header("Bar (a Slider on this object, OR an Image below)")]
    [Tooltip("Optional: an Image used instead of a Slider. It is switched to Image Type = Filled for you.")]
    [SerializeField] private Image fillBar;
    [SerializeField] private float smoothSpeed = 8f;

    [Header("Not Enough Ambrosia Flash")]
    [Tooltip("The Slider's Fill image. Leave empty to find it automatically.")]
    [SerializeField] private Image fillImage;
    [SerializeField] private Color flashColor = new Color(1f, 0.2f, 0.2f);
    [SerializeField] private float flashDuration = 0.3f;

    [Header("Troubleshooting")]
    [Tooltip("Writes which meter the bar attached to in the Console.")]
    [SerializeField] private bool logBinding = true;

    private Slider slider;
    private Image colorTarget;
    private Color normalColor = Color.white;
    private float shown;
    private float flashTimer;
    private float nextSearchTime;
    private int lastLabelValue = int.MinValue;

    private void Awake()
    {
        slider = GetComponent<Slider>();

        if (slider != null)
        {
          
            slider.interactable = false;
            slider.wholeNumbers = false;                  
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.direction = Slider.Direction.LeftToRight;

            if (slider.fillRect == null)
            {
                Debug.LogWarning("The Slider's Fill Rect is empty, so the bar can't show anything. " +
                                 "Drag the 'Fill' child into the Slider's Fill Rect slot.", this);
            }
            else if (fillImage == null)
            {
                fillImage = slider.fillRect.GetComponent<Image>();
            }
        }

        if (fillBar != null)
        {
            fillBar.type = Image.Type.Filled;
            fillBar.fillMethod = Image.FillMethod.Horizontal;
            fillBar.fillOrigin = (int)Image.OriginHorizontal.Left;
        }

        if (slider == null && fillBar == null)
        {
            Debug.LogWarning("AmbrosiaBarUI needs a Slider on the same object, or an Image in the Fill Bar slot.", this);
        }

        colorTarget = fillBar != null ? fillBar : fillImage;
        if (colorTarget != null) normalColor = colorTarget.color;
    }

    private void Start()
    {
        if (meter != null) Bind(meter);
    }

    private void OnDestroy()
    {
        if (meter != null) meter.OnInsufficient -= Flash;
    }

    private void Update()
    {

        if (meter == null)
        {
            TryFindMeter();
            if (meter == null) return;
        }

        shown = Mathf.MoveTowards(shown, meter.Normalized, smoothSpeed * Time.unscaledDeltaTime);
        ApplyBar(shown);
        UpdateLabel();
        UpdateFlash();
    }

    private void ApplyBar(float value)
    {
        if (fillBar != null)
            fillBar.fillAmount = value;
        else if (slider != null)
            slider.value = value;
    }

    private void UpdateLabel()
    {
        if (label == null) return;

        int current = Mathf.CeilToInt(meter.Current);
        if (current == lastLabelValue) return;

        lastLabelValue = current;
        label.text = string.Format(labelFormat, current, Mathf.RoundToInt(meter.Max));
    }

    private void UpdateFlash()
    {
        if (colorTarget == null || flashTimer <= 0f) return;

        flashTimer -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
        colorTarget.color = flashTimer <= 0f ? normalColor : Color.Lerp(normalColor, flashColor, k);
    }

    private void Flash()
    {
        flashTimer = flashDuration;
    }

    // ------------------------------------------------------------------
    // FINDING THE METER
    // ------------------------------------------------------------------

    private void TryFindMeter()
    {
        if (Time.unscaledTime < nextSearchTime) return;
        nextSearchTime = Time.unscaledTime + 0.5f;

        AmbrosiaMeter found = null;

        GameObject player = GameObject.FindWithTag("Player");
        if (player != null)
            found = player.GetComponentInChildren<AmbrosiaMeter>();

        if (found == null)
            found = FindFirstObjectByType<AmbrosiaMeter>();

        if (found != null)
            Bind(found);
    }

    private void Bind(AmbrosiaMeter newMeter)
    {
        if (meter != null) meter.OnInsufficient -= Flash;

        meter = newMeter;
        meter.OnInsufficient += Flash;

        shown = meter.Normalized; 
        lastLabelValue = int.MinValue;

        if (!logBinding) return;

        Debug.Log("AmbrosiaBarUI is showing the meter on '" + meter.gameObject.name +
                  "' (currently " + Mathf.RoundToInt(meter.Current) + " / " + Mathf.RoundToInt(meter.Max) + ").", this);

        AmbrosiaMeter[] all = FindObjectsByType<AmbrosiaMeter>(FindObjectsSortMode.None);
        if (all.Length > 1)
        {
            string names = "";
            foreach (AmbrosiaMeter m in all) names += "'" + m.gameObject.name + "' ";

            Debug.LogWarning("There are " + all.Length + " Ambrosia Meters in the scene: " + names +
                             ". The bar can only show one. Drag the skeleton's into the Meter slot.", this);
        }
    }
}
