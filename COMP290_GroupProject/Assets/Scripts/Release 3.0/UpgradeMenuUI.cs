using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class UpgradeMenuUI : MonoBehaviour
{
    [System.Serializable]
    public class UpgradeEntry
    {
        public AmbrosiaMove move;
        public string displayName = "Move";
        [TextArea(2, 4)] public string description = "";
        [Tooltip("Shown on the card, e.g. 'E  |  RB + X'.")]
        public string controls = "";
        [Tooltip("Ghost points needed to unlock.")]
        public int cost = 10;
        [Tooltip("The move's icon image (Art/UI folder).")]
        public Sprite icon;
    }

    [Header("Open / Close")]
    [SerializeField] private KeyCode openKey = KeyCode.Tab;
    [SerializeField] private KeyCode openButton = KeyCode.JoystickButton7;   // Start
    [Tooltip("Freeze the game while the menu is open.")]
    [SerializeField] private bool pauseGameWhileOpen = true;

    [Header("Upgrades (set icons and prices here)")]
    [SerializeField] private List<UpgradeEntry> upgrades = new List<UpgradeEntry>
    {
        new UpgradeEntry
        {
            move = AmbrosiaMove.Slash, displayName = "Ambrosia Slash", cost = 25,
            controls = "E   |   RB + X",
            description = "A quick, cheap rake of violet claws. Your reliable opener."
        },
        new UpgradeEntry
        {
            move = AmbrosiaMove.Nova, displayName = "Ambrosia Nova", cost = 40,
            controls = "Ctrl   |   LB + RB (hold)",
            description = "A spectral barrier. Walk while it blocks everything and burns nearby enemies. Drains ambrosia."
        },
        new UpgradeEntry
        {
            move = AmbrosiaMove.WraithLunge, displayName = "Wraith Lunge", cost = 50,
            controls = "R   |   RB + Y",
            description = "Dash through enemies as a shadow. Nothing can touch you mid-lunge."
        },
        new UpgradeEntry
        {
            move = AmbrosiaMove.BansheeShriek, displayName = "Banshee Shriek", cost = 60,
            controls = "F   |   RB + B",
            description = "A screaming skull and waves of sound tear forward, hitting everything in reach."
        },
        new UpgradeEntry
        {
            move = AmbrosiaMove.Eruption, displayName = "Ambrosia Eruption", cost = 75,
            controls = "C   |   RB + A",
            description = "Barbed tendrils claw up from the grave. Multi-hit, and nothing can stagger you."
        }
    };

    [Header("Images")]
    [Tooltip("Icon_Lock.png from the Art/UI folder.")]
    [SerializeField] private Sprite lockIcon;

    [Header("Text")]
    [SerializeField] private string title = "SOUL ALTAR";
    [SerializeField] private string subtitle = "Spend ghost points to unlock ambrosia moves";

    [Header("Colors")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.78f);
    [SerializeField] private Color windowColor = new Color(0.07f, 0.03f, 0.12f, 0.97f);
    [SerializeField] private Color cardColor = new Color(0.13f, 0.055f, 0.20f, 1f);
    [SerializeField] private Color cardUnlockedColor = new Color(0.20f, 0.09f, 0.32f, 1f);
    [SerializeField] private Color accentColor = new Color(0.70f, 0.43f, 1f, 1f);
    [SerializeField] private Color textColor = new Color(0.90f, 0.84f, 1f, 1f);
    [SerializeField] private Color descriptionColor = new Color(0.74f, 0.67f, 0.84f, 1f);
    [SerializeField] private Color needColor = new Color(1f, 0.47f, 0.55f, 1f);
    [SerializeField] private Color lockedIconTint = new Color(0.28f, 0.22f, 0.36f, 1f);
    [SerializeField] private Color buttonNormal = new Color(0.31f, 0.14f, 0.51f, 1f);
    [SerializeField] private Color buttonHover = new Color(0.55f, 0.27f, 0.84f, 1f);
    [SerializeField] private Color buttonPressed = new Color(0.23f, 0.10f, 0.39f, 1f);
    [SerializeField] private Color buttonDisabled = new Color(0.17f, 0.13f, 0.23f, 1f);

    [Header("Audio (optional)")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip buySound;
    [SerializeField] private AudioClip errorSound;
    [Range(0f, 1f)] [SerializeField] private float soundVolume = 1f;

    [Header("Testing")]
    [Tooltip("In the editor only: free ghost points given once when you press Play, " +
             "so you can try buying. Leave at 0 to test with real collectables.")]
    [SerializeField] private int editorTestPoints = 0;

    private class Card
    {
        public UpgradeEntry entry;
        public Image cardImage;
        public Image icon;
        public Image lockImage;
        public Button button;
        public TMP_Text nameText;
        public TMP_Text buttonLabel;
    }

    private readonly List<Card> cards = new List<Card>();
    private GameObject panel;
    private TMP_Text balanceText;
    private TMP_Text toastText;
    private Coroutine toastRoutine;
    private AudioSource audioSource;
    private bool isOpen;
    private float previousTimeScale = 1f;

    private static bool testPointsGiven;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { testPointsGiven = false; }

    // ------------------------------------------------------------------
    // SETUP
    // ------------------------------------------------------------------

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        BuildUI();
        panel.SetActive(false);
    }

    private void Start()
    {
        if (AmbrosiaUpgradeManager.Instance != null)
            AmbrosiaUpgradeManager.Instance.OnLockedMoveAttempt += OnLockedMoveAttempt;

        if (GhostPointsManager.Instance != null)
            GhostPointsManager.Instance.OnPointsChanged += OnPointsChanged;

#if UNITY_EDITOR
        if (editorTestPoints > 0 && !testPointsGiven && GhostPointsManager.Instance != null)
        {
            testPointsGiven = true;
            GhostPointsManager.Instance.AddBonus(editorTestPoints);
        }
#endif
    }

    private void OnDestroy()
    {
        if (isOpen) Close();

        if (AmbrosiaUpgradeManager.Instance != null)
            AmbrosiaUpgradeManager.Instance.OnLockedMoveAttempt -= OnLockedMoveAttempt;

        if (GhostPointsManager.Instance != null)
            GhostPointsManager.Instance.OnPointsChanged -= OnPointsChanged;
    }

    // ------------------------------------------------------------------
    // OPEN / CLOSE
    // ------------------------------------------------------------------

    private void Update()
    {
        if (Input.GetKeyDown(openKey) || Input.GetKeyDown(openButton))
        {
            if (isOpen) Close(); else Open();
        }
        else if (isOpen && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)))
        {
            Close();
        }
    }

    public void Open()
    {
        if (isOpen) return;
        isOpen = true;

        RefreshAll();
        panel.SetActive(true);

        SkeletonInput.Locked = true;

        if (pauseGameWhileOpen)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        PlaySound(openSound);
        StartCoroutine(SelectFirstButton());
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;

        panel.SetActive(false);
        SkeletonInput.Locked = false;

        if (pauseGameWhileOpen)
            Time.timeScale = previousTimeScale;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private IEnumerator SelectFirstButton()
    {
        yield return null;

        if (EventSystem.current == null) yield break;

        EventSystem.current.SetSelectedGameObject(null);

        foreach (Card c in cards)
        {
            if (c.button.interactable)
            {
                EventSystem.current.SetSelectedGameObject(c.button.gameObject);
                yield break;
            }
        }
    }

    // ------------------------------------------------------------------
    // BUYING
    // ------------------------------------------------------------------

    private void OnBuyClicked(Card card)
    {
        var unlocks = AmbrosiaUpgradeManager.Instance;
        var points = GhostPointsManager.Instance;
        if (unlocks == null || points == null) return;
        if (unlocks.IsUnlocked(card.entry.move)) return;

        if (points.Balance < card.entry.cost)
        {
            int missing = card.entry.cost - points.Balance;
            ShowToast("Not enough ghost points. You need " + missing + " more.");
            PlaySound(errorSound);
            return;
        }

        if (unlocks.TryPurchase(card.entry.move, card.entry.cost))
        {
            ShowToast(card.entry.displayName + " unlocked!");
            PlaySound(buySound);
            RefreshAll();
            StartCoroutine(SelectFirstButton());
        }
    }

    private void OnPointsChanged(int balance)
    {
        if (isOpen) RefreshAll();
    }

    private void OnLockedMoveAttempt(AmbrosiaMove move)
    {
        ShowToast(NameOf(move) + " is locked. Press " + openKey + " (Start) to open the Soul Altar.");
    }

    private string NameOf(AmbrosiaMove move)
    {
        foreach (UpgradeEntry e in upgrades)
            if (e.move == move) return e.displayName;

        return move.ToString();
    }

    // ------------------------------------------------------------------
    // REFRESH
    // ------------------------------------------------------------------

    private void RefreshAll()
    {
        var points = GhostPointsManager.Instance;
        var manager = AmbrosiaUpgradeManager.Instance;
        int balance = points != null ? points.Balance : 0;

        balanceText.text = "Ghost Points: " + balance;

        foreach (Card c in cards)
        {
            bool unlocked = manager != null && manager.IsUnlocked(c.entry.move);
            bool canAfford = balance >= c.entry.cost;

            c.icon.color = unlocked ? Color.white : lockedIconTint;
            c.lockImage.gameObject.SetActive(!unlocked && lockIcon != null);
            c.cardImage.color = unlocked ? cardUnlockedColor : cardColor;
            c.nameText.color = unlocked ? accentColor : textColor;

            c.button.interactable = !unlocked;

            if (unlocked)
            {
                c.buttonLabel.text = "UNLOCKED";
                c.buttonLabel.color = accentColor;
            }
            else if (canAfford)
            {
                c.buttonLabel.text = "UNLOCK  (" + c.entry.cost + ")";
                c.buttonLabel.color = Color.white;
            }
            else
            {
                c.buttonLabel.text = "NEED " + c.entry.cost;
                c.buttonLabel.color = needColor;
            }
        }
    }

    // ------------------------------------------------------------------
    // TOAST MESSAGE (shows even when the menu is closed)
    // ------------------------------------------------------------------

    private void ShowToast(string message)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    private IEnumerator ToastRoutine(string message)
    {
        toastText.text = message;
        toastText.alpha = 1f;

        yield return new WaitForSecondsRealtime(2.5f);

        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            toastText.alpha = 1f - t / 0.6f;
            yield return null;
        }

        toastText.alpha = 0f;
        toastRoutine = null;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip, soundVolume);
    }

    // ------------------------------------------------------------------
    // TESTING HELPERS (right-click the component header in play mode)
    // ------------------------------------------------------------------

    [ContextMenu("Test: Give 100 Ghost Points")]
    private void TestGivePoints()
    {
        if (GhostPointsManager.Instance != null)
            GhostPointsManager.Instance.AddBonus(100);
    }

    [ContextMenu("Test: Unlock Everything")]
    private void TestUnlockAll()
    {
        if (AmbrosiaUpgradeManager.Instance != null)
            AmbrosiaUpgradeManager.Instance.UnlockAll();

        RefreshAll();
    }

    [ContextMenu("Test: Reset Unlocks")]
    private void TestResetUnlocks()
    {
        if (AmbrosiaUpgradeManager.Instance != null)
            AmbrosiaUpgradeManager.Instance.ResetAll();

        RefreshAll();
    }

    // ------------------------------------------------------------------
    // UI BUILDING
    // ------------------------------------------------------------------

    private void BuildUI()
    {
        EnsureEventSystem();

        var canvasObject = new GameObject("UpgradeMenuCanvas");
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        RectTransform root = canvasObject.GetComponent<RectTransform>();

        RectTransform panelRect = NewRect("Panel", root);
        Stretch(panelRect);
        panel = panelRect.gameObject;
        panel.AddComponent<Image>().color = dimColor;

        // --- Window ---
        RectTransform window = NewRect("Window", panelRect);
        Anchor(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        window.sizeDelta = new Vector2(1560f, 820f);
        window.anchoredPosition = Vector2.zero;

        var windowImage = window.gameObject.AddComponent<Image>();
        windowImage.color = windowColor;

        var outline = window.gameObject.AddComponent<Outline>();
        outline.effectColor = accentColor;
        outline.effectDistance = new Vector2(3f, -3f);

        // --- Title, subtitle, balance ---
        RectTransform titleRect = NewRect("Title", window);
        Anchor(titleRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        titleRect.sizeDelta = new Vector2(900f, 80f);
        titleRect.anchoredPosition = new Vector2(0f, -28f);
        AddText(titleRect, title, 62f, accentColor, TextAlignmentOptions.Center, FontStyles.Bold);

        RectTransform subtitleRect = NewRect("Subtitle", window);
        Anchor(subtitleRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        subtitleRect.sizeDelta = new Vector2(1100f, 40f);
        subtitleRect.anchoredPosition = new Vector2(0f, -104f);
        AddText(subtitleRect, subtitle, 25f, descriptionColor, TextAlignmentOptions.Center, FontStyles.Italic);

        RectTransform balanceRect = NewRect("Balance", window);
        Anchor(balanceRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
        balanceRect.sizeDelta = new Vector2(520f, 50f);
        balanceRect.anchoredPosition = new Vector2(-40f, -36f);
        balanceText = AddText(balanceRect, "Ghost Points: 0", 34f, textColor,
                              TextAlignmentOptions.Right, FontStyles.Bold);

        // --- Cards row ---
        RectTransform row = NewRect("Cards", window);
        Anchor(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        row.sizeDelta = new Vector2(1480f, 500f);
        row.anchoredPosition = new Vector2(0f, -22f);

        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 24f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        foreach (UpgradeEntry entry in upgrades)
            cards.Add(BuildCard(row, entry));

        // --- Footer hint ---
        RectTransform footer = NewRect("Footer", window);
        Anchor(footer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        footer.sizeDelta = new Vector2(1450f, 40f);
        footer.anchoredPosition = new Vector2(0f, 24f);
        AddText(footer,
                openKey + " / Start: close     Click or A / Enter: unlock     Mouse or left stick: choose",
                22f, descriptionColor, TextAlignmentOptions.Center, FontStyles.Normal);

        // --- Toast (created last so it draws on top) ---
        RectTransform toast = NewRect("Toast", root);
        Anchor(toast, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        toast.sizeDelta = new Vector2(1500f, 60f);
        toast.anchoredPosition = new Vector2(0f, 70f);
        toastText = AddText(toast, "", 32f, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
        toastText.alpha = 0f;
    }

    private Card BuildCard(RectTransform parent, UpgradeEntry entry)
    {
        var card = new Card { entry = entry };

        RectTransform cardRect = NewRect("Card_" + entry.move, parent);
        cardRect.sizeDelta = new Vector2(270f, 480f);
        card.cardImage = cardRect.gameObject.AddComponent<Image>();
        card.cardImage.color = cardColor;

        var cardOutline = cardRect.gameObject.AddComponent<Outline>();
        cardOutline.effectColor = new Color(accentColor.r, accentColor.g, accentColor.b, 0.35f);
        cardOutline.effectDistance = new Vector2(2f, -2f);

        // Icon
        RectTransform iconRect = NewRect("Icon", cardRect);
        Anchor(iconRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        iconRect.sizeDelta = new Vector2(190f, 190f);
        iconRect.anchoredPosition = new Vector2(0f, -18f);
        card.icon = iconRect.gameObject.AddComponent<Image>();
        card.icon.sprite = entry.icon;
        card.icon.preserveAspect = true;
        card.icon.raycastTarget = false;

        // Lock overlay
        RectTransform lockRect = NewRect("Lock", iconRect);
        Anchor(lockRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        lockRect.sizeDelta = new Vector2(76f, 76f);
        lockRect.anchoredPosition = Vector2.zero;
        card.lockImage = lockRect.gameObject.AddComponent<Image>();
        card.lockImage.sprite = lockIcon;
        card.lockImage.preserveAspect = true;
        card.lockImage.raycastTarget = false;

        // Name
        RectTransform nameRect = NewRect("Name", cardRect);
        Anchor(nameRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        nameRect.sizeDelta = new Vector2(250f, 40f);
        nameRect.anchoredPosition = new Vector2(0f, -218f);
        card.nameText = AddText(nameRect, entry.displayName, 27f, textColor,
                                TextAlignmentOptions.Center, FontStyles.Bold);

        // Description
        RectTransform descRect = NewRect("Description", cardRect);
        Anchor(descRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        descRect.sizeDelta = new Vector2(240f, 118f);
        descRect.anchoredPosition = new Vector2(0f, -262f);
        AddText(descRect, entry.description, 18f, descriptionColor,
                TextAlignmentOptions.Top, FontStyles.Normal);

        // Controls hint
        RectTransform controlsRect = NewRect("Controls", cardRect);
        Anchor(controlsRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
        controlsRect.sizeDelta = new Vector2(255f, 30f);
        controlsRect.anchoredPosition = new Vector2(0f, -384f);
        AddText(controlsRect, entry.controls, 16f, accentColor, TextAlignmentOptions.Center, FontStyles.Bold);

        // Buy button
        RectTransform buttonRect = NewRect("BuyButton", cardRect);
        Anchor(buttonRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
        buttonRect.sizeDelta = new Vector2(230f, 52f);
        buttonRect.anchoredPosition = new Vector2(0f, 18f);

        var buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = Color.white;

        card.button = buttonRect.gameObject.AddComponent<Button>();
        card.button.targetGraphic = buttonImage;

        ColorBlock colors = card.button.colors;
        colors.normalColor = buttonNormal;
        colors.highlightedColor = buttonHover;
        colors.selectedColor = buttonHover;
        colors.pressedColor = buttonPressed;
        colors.disabledColor = buttonDisabled;
        colors.colorMultiplier = 1f;
        card.button.colors = colors;

        RectTransform labelRect = NewRect("Label", buttonRect);
        Stretch(labelRect);
        card.buttonLabel = AddText(labelRect, "", 22f, Color.white,
                                   TextAlignmentOptions.Center, FontStyles.Bold);

        card.button.onClick.AddListener(() => OnBuyClicked(card));
        return card;
    }

    // --- UI helpers ---

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;

        var eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<StandaloneInputModule>();
    }

    private static RectTransform NewRect(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 pivot)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
    }

#pragma warning disable 618  
    private static TMP_Text AddText(RectTransform rect, string content, float size, Color color,
                                    TextAlignmentOptions alignment, FontStyles style)
    {
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.fontStyle = style;
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }
#pragma warning restore 618
}
