using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif


[DefaultExecutionOrder(-100)]
public class LivingTissueBossEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private BossController2D boss;
    [SerializeField] private SkeletonController2D player;
    [Min(0.1f)] [SerializeField] private float triggerDistance = 4f;
    [Min(0.1f)] [SerializeField] private float verticalTolerance = 2f;
    [Tooltip("Optional extra player scripts to suspend during conversations (not camera, health UI or input).")]
    [SerializeField] private Behaviour[] additionalPlayerScripts;

    [Header("Dialogue appearance")]
    [SerializeField] private string speakerName = "THE BLACK KNIGHT";
    [SerializeField] private Sprite bossPortrait;
    [Tooltip("Optional font. Defaults to Unity's built-in runtime font.")]
    [SerializeField] private Font dialogueFont;
    [SerializeField] private int canvasSortingOrder = 500;
    [Header("Before the battle")]
    [TextArea(2, 5)] [SerializeField] private string[] introDialogue =
    {
        "Another soul wandering through this wretched beast...",
        "Look around you. Every skull, every shattered bone... they once belonged to someone who believed they could escape.",
        "I was once a warrior, too. Now my blade serves the very creature that swallowed me.",
        "But you... you have walked among the dead and refused to join them.",
        "Come, little skeleton. Break these chains, if you can."
    };
    [Header("After the battle")]
    [TextArea(2, 5)] [SerializeField] private string[] defeatDialogue =
    {
        "So... the beating finally stops.",
        "For so long, I could hear this creature's heart... even after my own had fallen silent.",
        "The bones around us can finally rest.",
        "Go, little skeleton. You have earned what none of us could find...",
        "Freedom."
    };
    [Min(0f)] [SerializeField] private float deathDialogueDelay = 1.2f;
    [Header("Music (not sound effects)")]
    [SerializeField] private AudioSource levelMusicSource;
    [Tooltip("Optional: disable the existing music controller so it cannot restart level music. Do not assign the encounter script.")]
    [SerializeField] private Behaviour levelMusicController;
    [SerializeField] private AudioClip bossMusic;
    [SerializeField] private AudioClip victoryMusic;
    [Range(0f, 1f)] [SerializeField] private float bossMusicVolume = 0.65f;
    [Range(0f, 1f)] [SerializeField] private float victoryMusicVolume = 0.65f;
    [Min(0f)] [SerializeField] private float victoryMusicDelay = 7.5f;
    [SerializeField] private bool loopVictoryMusic = false;

    private enum Stage { Waiting, Introduction, Fighting, DeathPause, Farewell, Complete }
    private Stage stage;
    private BossController2D subscribedBoss;
    private AudioSource music;
    private GameObject canvasObject;
    private Text dialogueText, progressText, continueText;
    private string[] lines;
    private int lineIndex;
    private int lastAdvanceFrame = -1;
    private bool playerLocked;
    private bool controllerWasEnabled, abilitiesWereEnabled;
    private SkeletonController2D lockedPlayer;
    private SkeletonAmbrosiaAbilities lockedAbilities;
    private Rigidbody2D lockedBody;
    private RigidbodyConstraints2D oldConstraints;
    private bool[] additionalWasEnabled;

    private void Awake()
    {
        if (boss == null)
        {
            Debug.LogError("Living Tissue Encounter: assign the Black Knight boss in the Inspector.", this);
            enabled = false;
            return;
        }
        // No combat can start before the introduction, even with Start Engaged enabled.
        boss.SetEncounterLocked(true);
        subscribedBoss = boss;
        subscribedBoss.Defeated += OnBossDefeated;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.loop = false;
        BuildDialogueUI();
    }

    private void Update()
    {
        if (stage == Stage.Waiting)
        {
            if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
            if (player == null || boss == null || player.IsDead() || !player.isPossessed) return;
            Vector2 delta = player.transform.position - boss.transform.position;
            if (Mathf.Abs(delta.y) <= verticalTolerance && delta.magnitude <= triggerDistance)
                BeginIntroduction();
            return;
        }
        if ((stage == Stage.Introduction || stage == Stage.Farewell) && ContinuePressed())
            AdvanceDialogue();
    }

    // Can also be called by another arena/cutscene script if desired.
    public void BeginIntroduction()
    {
        if (stage != Stage.Waiting || boss == null || player == null || player.IsDead()) return;
        stage = Stage.Introduction;
        LockPlayer();
        ShowDialogue(introDialogue);
    }

    private void StartBattle()
    {
        stage = Stage.Fighting;
        if (canvasObject != null) canvasObject.SetActive(false);
        if (levelMusicController != null && levelMusicController != this)
            levelMusicController.enabled = false;
        if (levelMusicSource != null) levelMusicSource.Stop();
        PlayMusic(bossMusic, bossMusicVolume, true);
        if (boss != null)
        {
            boss.SetEncounterLocked(false);
            boss.Engage();
        }
        StartCoroutine(ReleasePlayerNextFrame());
        Debug.Log("Living Tissue: final battle started.", this);
    }

    private void OnBossDefeated()
    {
        if (stage != Stage.Fighting) return;
        stage = Stage.DeathPause;
        music.Stop(); // separate from the boss's death sound AudioSource
        LockPlayer();
        StartCoroutine(ShowFarewellAfterDelay());
        StartCoroutine(PlayVictoryAfterDelay());
    }

    private IEnumerator ShowFarewellAfterDelay()
    {
        yield return new WaitForSecondsRealtime(deathDialogueDelay);
        stage = Stage.Farewell;
        ShowDialogue(defeatDialogue);
    }

    private IEnumerator PlayVictoryAfterDelay()
    {
        yield return new WaitForSecondsRealtime(victoryMusicDelay);
        PlayMusic(victoryMusic, victoryMusicVolume, loopVictoryMusic);
        Debug.Log("Living Tissue: victory music cue.", this);
    }

    private void FinishFarewell()
    {
        stage = Stage.Complete;
        if (canvasObject != null) canvasObject.SetActive(false);
        StartCoroutine(ReleasePlayerNextFrame());
        Debug.Log("Living Tissue: final dialogue complete.", this);
    }

    private void PlayMusic(AudioClip clip, float volume, bool loop)
    {
        if (music == null) return;
        music.Stop();
        music.clip = clip;
        music.volume = volume;
        music.loop = loop;
        if (clip != null) music.Play();
        else Debug.LogWarning("Living Tissue: a music clip has not been assigned.", this);
    }

    private void ShowDialogue(string[] dialogue)
    {
        lines = dialogue;
        lineIndex = 0;
        lastAdvanceFrame = Time.frameCount;
        if (lines == null || lines.Length == 0)
        {
            EndDialogue();
            return;
        }
        canvasObject.SetActive(true);
        DisplayLine();
    }

    private void DisplayLine()
    {
        dialogueText.text = lines[lineIndex] ?? string.Empty;
        progressText.text = (lineIndex + 1) + " / " + lines.Length;
        continueText.text = lineIndex == lines.Length - 1
            ? (stage == Stage.Introduction ? "BEGIN BATTLE" : "FAREWELL")
            : "CONTINUE";
    }

    public void AdvanceDialogue()
    {
        if (stage != Stage.Introduction && stage != Stage.Farewell) return;
        if (lastAdvanceFrame == Time.frameCount) return;
        lastAdvanceFrame = Time.frameCount;
        lineIndex++;
        if (lines == null || lineIndex >= lines.Length) EndDialogue();
        else DisplayLine();
    }

    private void EndDialogue()
    {
        if (stage == Stage.Introduction) StartBattle();
        else if (stage == Stage.Farewell) FinishFarewell();
    }

    private static bool ContinuePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        var pad = Gamepad.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) return true;
        if (pad != null && pad.buttonSouth.wasPressedThisFrame) return true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.JoystickButton0)) return true;
#endif
        return false;
    }

    private void LockPlayer()
    {
        if (playerLocked || player == null || player.IsDead()) return;
        lockedPlayer = player;
        playerLocked = true;
        controllerWasEnabled = player.enabled;
        lockedAbilities = player.GetComponent<SkeletonAmbrosiaAbilities>();
        if (lockedAbilities != null)
        {
            abilitiesWereEnabled = lockedAbilities.enabled;
            lockedAbilities.CancelAll();
            lockedAbilities.enabled = false;
        }
        if (additionalPlayerScripts != null)
        {
            additionalWasEnabled = new bool[additionalPlayerScripts.Length];
            for (int i = 0; i < additionalPlayerScripts.Length; i++)
            {
                Behaviour script = additionalPlayerScripts[i];
                if (script == null || script == this || script == player || script == lockedAbilities) continue;
                additionalWasEnabled[i] = script.enabled;
                script.enabled = false;
            }
        }
        player.enabled = false;
        lockedBody = player.GetComponent<Rigidbody2D>();
        if (lockedBody != null)
        {
            oldConstraints = lockedBody.constraints;
            lockedBody.linearVelocity = Vector2.zero;
            lockedBody.constraints |= RigidbodyConstraints2D.FreezePositionX;
        }
        Animator a = player.GetComponentInChildren<Animator>();
        if (a != null && a.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Float && p.name == "Speed") a.SetFloat(p.nameHash, 0f);
                if (p.type == AnimatorControllerParameterType.Bool && (p.name == "IsRunning" || p.name == "IsShielding")) a.SetBool(p.nameHash, false);
                if (p.type == AnimatorControllerParameterType.Trigger && (p.name == "Attack1" || p.name == "Attack2" || p.name == "Jump")) a.ResetTrigger(p.nameHash);
            }
        }
    }

    private IEnumerator ReleasePlayerNextFrame()
    {
        yield return null;
        // Avoid feeding the dialogue confirmation button into the player's jump/attack input.
        if (stage == Stage.Fighting || stage == Stage.Complete) UnlockPlayer();
    }

    private void UnlockPlayer()
    {
        if (!playerLocked) return;
        playerLocked = false;
        if (lockedBody != null) lockedBody.constraints = oldConstraints;
        if (lockedPlayer != null) lockedPlayer.enabled = controllerWasEnabled;
        if (lockedAbilities != null) lockedAbilities.enabled = abilitiesWereEnabled;
        if (additionalPlayerScripts != null && additionalWasEnabled != null)
        {
            for (int i = 0; i < Mathf.Min(additionalPlayerScripts.Length, additionalWasEnabled.Length); i++)
            {
                Behaviour script = additionalPlayerScripts[i];
                if (script != null && script != this && script != lockedPlayer && script != lockedAbilities)
                    script.enabled = additionalWasEnabled[i];
            }
        }
    }

    private void OnDestroy()
    {
        // ReferenceEquals allows unsubscribing even when Unity's native boss object has been destroyed.
        if (!ReferenceEquals(subscribedBoss, null)) subscribedBoss.Defeated -= OnBossDefeated;
        UnlockPlayer();
        if (canvasObject != null) Destroy(canvasObject);
    }

    private void BuildDialogueUI()
    {
        Font font = dialogueFont != null ? dialogueFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvasObject = new GameObject("Living Tissue Dialogue Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = canvasSortingOrder;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = canvasObject.GetComponent<RectTransform>();
        Color gold = new Color32(211, 177, 114, 255);
        Color cream = new Color32(241, 233, 215, 255);
        RectTransform border = MakeRect("Gold border", root, new Vector2(0.06f, 0.055f), new Vector2(0.94f, 0.39f));
        AddImage(border, new Color32(132, 99, 63, 255), true);
        RectTransform panel = MakeRect("Dialogue panel", border, Vector2.zero, Vector2.one);
        panel.offsetMin = new Vector2(3, 3); panel.offsetMax = new Vector2(-3, -3);
        AddImage(panel, new Color32(24, 17, 22, 250), true);
        RectTransform portraitFrame = MakeRect("Portrait frame", panel, new Vector2(0.02f, 0.09f), new Vector2(0.23f, 0.91f));
        AddImage(portraitFrame, new Color32(66, 44, 47, 255), false);
        RectTransform portraitRect = MakeRect("Boss portrait", portraitFrame, new Vector2(0.025f, 0.025f), new Vector2(0.975f, 0.975f));
        Image portrait = AddImage(portraitRect, Color.white, false);
        portrait.sprite = bossPortrait;
        portrait.preserveAspect = true;
        portrait.enabled = bossPortrait != null;
        if (bossPortrait == null)
            MakeText("Portrait placeholder", portraitRect, Vector2.zero, Vector2.one, "BLACK\nKNIGHT", font, 25, gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        MakeText("Speaker", panel, new Vector2(0.26f, 0.72f), new Vector2(0.96f, 0.94f), speakerName, font, 30, gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        dialogueText = MakeText("Dialogue", panel, new Vector2(0.26f, 0.26f), new Vector2(0.96f, 0.72f), "", font, 28, cream, TextAnchor.UpperLeft, FontStyle.Normal);
        progressText = MakeText("Progress", panel, new Vector2(0.26f, 0.055f), new Vector2(0.34f, 0.23f), "", font, 19, gold, TextAnchor.MiddleLeft, FontStyle.Normal);
        MakeText("Input hint", panel, new Vector2(0.35f, 0.055f), new Vector2(0.70f, 0.23f), "Enter / A to continue", font, 19, cream, TextAnchor.MiddleLeft, FontStyle.Normal);
        RectTransform buttonRect = MakeRect("Continue button", panel, new Vector2(0.72f, 0.055f), new Vector2(0.97f, 0.23f));
        Image buttonImage = AddImage(buttonRect, new Color32(91, 46, 48, 255), true);
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var navigation = button.navigation; navigation.mode = Navigation.Mode.None; button.navigation = navigation;
        button.onClick.AddListener(AdvanceDialogue);
        continueText = MakeText("Button label", buttonRect, Vector2.zero, Vector2.one, "CONTINUE", font, 20, cream, TextAnchor.MiddleCenter, FontStyle.Bold);
        canvasObject.SetActive(false);
    }

    private static RectTransform MakeRect(string objectName, Transform parent, Vector2 min, Vector2 max)
    {
        RectTransform rt = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return rt;
    }
    private static Image AddImage(RectTransform rt, Color color, bool raycast)
    {
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = raycast;
        return image;
    }
    private static Text MakeText(string objectName, Transform parent, Vector2 min, Vector2 max, string value, Font font, int size, Color color, TextAnchor anchor, FontStyle style)
    {
        RectTransform rt = MakeRect(objectName, parent, min, max);
        Text t = rt.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.color = color; t.alignment = anchor; t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
        t.raycastTarget = false; t.supportRichText = false; t.text = value;
        return t;
    }
}
