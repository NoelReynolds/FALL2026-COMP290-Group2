using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class EndGoalController : MonoBehaviour
{
    public SkeletonController2D player;
    [SerializeField] private GameObject getBodyUI;
    [SerializeField] private GameObject winUI;
    [SerializeField] private TMP_Text levelTimerText;
    [SerializeField] private TMP_Text bestTimeText;
    [SerializeField] private GameObject loseUI;
    [Header("Boss key requirement")]
    [Tooltip("Optional existing or new TMP message; keep separate from getBodyUI.")]
    [SerializeField] private TMP_Text missingKeyText;
    [Header("Victory results and loading")]
    [SerializeField, Min(0f)] private float winTime = 7f;
    [SerializeField, Min(0f)] private float loseTime = 7f;
    [Tooltip("Optional separate TMP text inside Win UI for the results summary.")]
    [SerializeField] private TMP_Text resultsText;
    [Tooltip("Optional TMP text inside Win UI for the next-scene countdown.")]
    [SerializeField] private TMP_Text loadingText;
    [Tooltip("Stops gameplay while the victory screen is shown; countdown uses real time.")]
    [SerializeField] private bool freezeGameplayDuringResults = true;
    [Tooltip("Enable to always use the independent results screen. Otherwise it is used automatically if the assigned Win UI cannot be shown.")]
    [SerializeField] private bool forceStandaloneResultsScreen = true;
    [Header("Classic black and white results")]
    [SerializeField] private TMP_FontAsset screenFont;
    [Tooltip("Optional blank dark background sprite, not a screenshot with text.")]
    [SerializeField] private Sprite screenBackground;
    [Header("Death UI")]
    [SerializeField, Min(0f)] private float ghostDeathAnimationTime = 1.2f;
    [SerializeField] private bool forceStandaloneLoseScreen = true;
    private GameObject standaloneCanvas, bodyCanvas, loseCanvas;
    private bool bodyLostHint, exitNeedsBody;
    private string scoreDisplay;
    private TMP_Text standaloneResults, standaloneBest, standaloneLoading;
    private TMP_Text shownResults, shownBest, shownLoading;
    private bool showingStandalone;
    [Header("Exit diagnostics")]
    [SerializeField] private bool logExitDiagnostics = true;
    [Header("Exit trigger recovery")]
    [Tooltip("Optional. Assign your exit trigger here, even if it is on a child object.")]
    [SerializeField] private Collider2D exitTrigger;
    [Tooltip("Also checks physical overlap with the player in case trigger messages are blocked by layer settings or a child collider.")]
    [SerializeField] private bool checkExitOverlap = true;
    private Collider2D fallbackContact;
    private float nextOverlapCheck;
    private Coroutine previewRoutine;
    private readonly HashSet<Collider2D> loggedContacts = new HashSet<Collider2D>();
    private bool frozeGameplay;
    private float previousTimeScale;
    private float bestTime;
    private float timeLeft;
    private int newTime;
    private bool levelBeat = false;
    private bool levelLost = false;
    private string openScene;
    private int lastMissingKey = -2;
    private const string LoseScene = "GameOver";

    private void OnEnable() { SkeletonController2D.PlayerDied += OnPlayerDied; }
    private void OnPlayerDied(SkeletonController2D source, bool diedAsGhost)
    {
        if (source == null || source.gameObject.scene != gameObject.scene || levelBeat || levelLost) return;
        if (player != null && source != player) return;
        player = source;
        if (diedAsGhost) BeginLoss(true);
        else
        {
            bodyLostHint = true;
            SetBodyHint(true);
        }
    }
    private void Start()
    {
        SetBodyHint(false); HideResults();
        if (loseUI != null && !transform.IsChildOf(loseUI.transform)) SetActive(loseUI, false);
        HideKeyHint();
        openScene = SceneManager.GetActiveScene().name;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (exitTrigger == null)
        {
            foreach (Collider2D collider in GetComponentsInChildren<Collider2D>(true))
                if (collider.isTrigger) { exitTrigger = collider; break; }
        }
        if (logExitDiagnostics)
        {
            bool hasTrigger = exitTrigger != null && exitTrigger.enabled && exitTrigger.isTrigger && exitTrigger.gameObject.activeInHierarchy;
            if (!hasTrigger) Debug.LogWarning("[EndGoal V9] No active exit trigger found. Assign Exit Trigger and enable Is Trigger.", this);
            Debug.Log($"[EndGoal V9] Exit-only mode. Player={(player != null ? player.name : "UNASSIGNED")}; required missing key={BossKeyProgress.FirstMissingKeyForExit(openScene)}; WinUI={(winUI != null ? winUI.name : "UNASSIGNED")}; trigger={hasTrigger}.", this);
        }
        if (winUI == null || transform.IsChildOf(winUI.transform)) Debug.LogWarning("[EndGoal V9] Existing Win UI is missing or contains the controller. The independent results screen will be used.", this);
        CampaignSaveSlots.StageStarted(BossKeyProgress.LevelNumber(openScene));
        timeLeft = (openScene == "Cemetery Crypt Inside v13" || openScene == "Cemetery Outside v14") ? 300f : 500f;
        Debug.Log($"[EndGoal] Level '{openScene}' started. Next scene: '{GetNextScene(openScene)}'");
    }
    private string GetNextScene(string sceneName) => BossKeyProgress.NextScene(sceneName);
    private void OnTriggerEnter2D(Collider2D other) => TryFinishLevel(other);
    private void OnTriggerStay2D(Collider2D other) => TryFinishLevel(other);
    private void TryFinishLevel(Collider2D other)
    {
        if (levelBeat || levelLost || other == null) return;
        // Support child colliders and the original tagged player collider.
        var touchingPlayer = other.GetComponentInParent<SkeletonController2D>();
        if (touchingPlayer == null && other.CompareTag("Player")) touchingPlayer = player;
        if (touchingPlayer == null || touchingPlayer.IsDead()) return;
        player = touchingPlayer;
        if (logExitDiagnostics && loggedContacts.Add(other))
            Debug.Log($"[EndGoal V9] Player entered exit: {other.name}; possessed={player.isPossessed}; missing key={BossKeyProgress.FirstMissingKeyForExit(openScene)}.", this);
        if (!player.isPossessed)
        {
            exitNeedsBody = true; SetBodyHint(true); HideKeyHint(); return;
        }
        exitNeedsBody = false; SetBodyHint(false);
        int missing = BossKeyProgress.FirstMissingKeyForExit(openScene);
        if (missing != 0)
        {
            string message = missing < 0 ? "This level is not configured for boss keys." :
                (missing == BossKeyProgress.LevelNumber(openScene) ? "Defeat the boss and collect Key " + missing + " to proceed." : "Collect missing Boss Key " + missing + " before proceeding.");
            if (missingKeyText != null) { missingKeyText.text = message; SetActive(missingKeyText.gameObject, true); }
            if (lastMissingKey != missing) { Debug.Log($"[EndGoal] {message}", this); lastMissingKey = missing; }
            return;
        }
        HideKeyHint();
        BeatLevel();
    }
    private void BeatLevel()
    {
        if (levelBeat || levelLost) return;
        string nextScene = GetNextScene(openScene);
        if (string.IsNullOrEmpty(nextScene) || !Application.CanStreamedLevelBeLoaded(nextScene))
        {
            // Prevent repeated errors from OnTriggerStay and do not commit an invalid win.
            if (lastMissingKey != -3) Debug.LogError($"[EndGoal] Scene '{nextScene}' is not configured or in Build Profiles.", this);
            lastMissingKey = -3;
            return;
        }
        // UI configuration must never prevent an otherwise valid level completion.
        levelBeat = true;
        if (previewRoutine != null) { StopCoroutine(previewRoutine); previewRoutine = null; }
        bestTime = PlayerPrefs.GetFloat($"{openScene}_Score", 0.0f);
        SetBodyHint(false); HideKeyHint();
        bool newRecord = timeLeft > bestTime;
        scoreDisplay = Mathf.FloorToInt(timeLeft).ToString();
        try { PrepareResultsUI(); ApplyResultsText(); }
        catch (System.Exception ex)
        {
            showingStandalone = true;
            Debug.LogWarning("[EndGoal V9] Results UI could not be created, but level completion will continue: " + ex.Message, this);
        }
        if (newRecord)
        {
            PlayerPrefs.SetFloat($"{openScene}_Score", timeLeft); PlayerPrefs.Save();
        }
        try { if (GhostPointsManager.Instance != null) GhostPointsManager.Instance.LevelCompleted(); }
        catch (System.Exception ex) { Debug.LogWarning("[EndGoal V9] Ghost points completion failed: " + ex.Message, this); }
        CampaignSaveSlots.StageCompleted(BossKeyProgress.LevelNumber(openScene));
        Debug.Log($"[EndGoal] Level beat. Loading '{nextScene}' in {winTime}s.");
        if (freezeGameplayDuringResults)
        {
            previousTimeScale = Time.timeScale;
            frozeGameplay = true;
            Time.timeScale = 0f;
        }
        StartCoroutine(WinScreen(Mathf.Max(0f, winTime), nextScene));
    }
    private void OnTriggerExit2D(Collider2D other)
    {
        loggedContacts.Remove(other);
        if (levelBeat || levelLost) return;
        if (other.GetComponentInParent<SkeletonController2D>() != null || other.CompareTag("Player"))
        { exitNeedsBody = false; SetBodyHint(bodyLostHint); HideKeyHint(); }
    }
    private IEnumerator WinScreen(float time, string sceneName)
    {
        float deadline = Time.realtimeSinceStartup + time;
        int lastSeconds = -1;
        while (Time.realtimeSinceStartup < deadline)
        {
            int seconds = Mathf.CeilToInt(deadline - Time.realtimeSinceStartup);
            // A pause/HUD script may hide the old panel after the first frame.
            if (!showingStandalone && (winUI == null || !winUI.activeInHierarchy || !ExistingWinUIUsable(out _)))
            {
                try { ShowStandalone("Existing Win UI became unavailable during countdown."); ApplyResultsText(); }
                catch (System.Exception ex)
                {
                    showingStandalone = true;
                    Debug.LogWarning("[EndGoal V9] Backup UI failed; continuing scene transition: " + ex.Message, this);
                }
                lastSeconds = -1;
            }
            if (shownLoading != null && seconds != lastSeconds)
                shownLoading.text = "NOW LOADING...";
            lastSeconds = seconds;
            yield return null;
        }
        if (shownLoading != null) shownLoading.text = "NOW LOADING...";
        // Show the final loading message for one rendered frame before scene change.
        yield return null;
        frozeGameplay = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
    private IEnumerator LoseScreen(float time, string sceneName)
    {
        // Results wait uses real time even if gameplay is frozen.
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, time));
        frozeGameplay = false;
        Time.timeScale = 1f;
        if (Application.CanStreamedLevelBeLoaded(sceneName))
            SceneManager.LoadScene(sceneName);
        else
            Debug.LogError("[EndGoal V9] GameOver is missing from Build Profiles.", this);
    }

    private void BeginLoss(bool ghostDeath)
    {
        if (levelBeat || levelLost) return;
        levelLost = true;
        bodyLostHint = false; exitNeedsBody = false;
        if (previewRoutine != null) { StopCoroutine(previewRoutine); previewRoutine = null; }
        try { HideResults(); SetBodyHint(false); HideKeyHint(); }
        catch (System.Exception ex) { Debug.LogWarning("[EndGoal V9] Could not hide prior UI: " + ex.Message, this); }
        try { if (GhostPointsManager.Instance != null) GhostPointsManager.Instance.RestoreLevelStart(); }
        catch (System.Exception ex) { Debug.LogWarning("[EndGoal V9] Ghost points rollback failed: " + ex.Message, this); }
        Debug.Log($"[EndGoal V9] Loss accepted: ghostDeath={ghostDeath}.", this);
        StartCoroutine(ShowLossThenLoad(ghostDeath));
    }

    private IEnumerator ShowLossThenLoad(bool ghostDeath)
    {
        if (ghostDeath) yield return new WaitForSecondsRealtime(ghostDeathAnimationTime);
        if (levelBeat) yield break;
        try
        {
            if (forceStandaloneLoseScreen || !TryShowAssignedPanel(loseUI))
            {
                if (loseUI != null && !transform.IsChildOf(loseUI.transform)) SetActive(loseUI, false);
                if (loseCanvas == null)
                {
                    RectTransform panel = CreateClassicCanvas("EndGoal Lose Canvas (Runtime)", 32759, out loseCanvas);
                    MakeText("Title", panel, new Vector2(.05f, .63f), new Vector2(.95f, .92f), "GAME OVER", 80f, Color.white, ScreenFont());
                    MakeText("Message", panel, new Vector2(.05f, .32f), new Vector2(.95f, .60f), ghostDeath ? "YOUR SOUL HAS FALLEN" : "TIME HAS RUN OUT", 46f, Color.white, ScreenFont());
                    MakeText("Loading", panel, new Vector2(.05f, .10f), new Vector2(.95f, .29f), "NOW LOADING...", 40f, Color.white, ScreenFont());
                }
                SetActive(loseCanvas, true);
            }
        }
        catch (System.Exception ex) { Debug.LogWarning("[EndGoal V9] Lose UI failed: " + ex.Message, this); }
        if (freezeGameplayDuringResults) { previousTimeScale = Time.timeScale; frozeGameplay = true; Time.timeScale = 0f; }
        Debug.Log("[EndGoal V9] Level lost. Loading GameOver.", this);
        float until = Time.realtimeSinceStartup + Mathf.Max(0f, loseTime);
        while (Time.realtimeSinceStartup < until)
        {
            if (loseCanvas != null && !loseCanvas.activeSelf) loseCanvas.SetActive(true);
            else if (loseCanvas == null && loseUI != null && !loseUI.activeInHierarchy)
            {
                try { TryShowAssignedPanel(loseUI); } catch (System.Exception) { }
            }
            yield return null;
        }
        yield return LoseScreen(0f, LoseScene);
        frozeGameplay = false;
    }

    private void Update()
    {
        if (levelBeat || levelLost) return;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (player != null)
        {
            if (player.IsDead())
            {
                if (!player.isPossessed) { BeginLoss(true); return; }
                // The skeleton controller owns the three-second animation.
                // Do not show the shrine hint or force recovery during it.
                if (!player.IsBodyDeathPending)
                    player.RecoverAsGhostAfterBodyDeath();
            }
            else
            {
                if (player.isPossessed) { bodyLostHint = false; exitNeedsBody = false; }
                SetBodyHint(bodyLostHint || exitNeedsBody);
            }
        }
        if (checkExitOverlap && Time.unscaledTime >= nextOverlapCheck && Time.timeScale > 0f)
        {
            nextOverlapCheck = Time.unscaledTime + 0.1f;
            CheckPhysicalExitOverlap();
            if (levelBeat || levelLost) return;
        }
        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            if (levelTimerText != null) levelTimerText.text = "0";
            BeginLoss(false);
            return;
        }
        newTime = (int)timeLeft;
        if (levelTimerText != null) levelTimerText.text = newTime.ToString();
    }

    private bool TryShowAssignedPanel(GameObject target)
    {
        if (target == null || transform.IsChildOf(target.transform)) return false;
        if (target.transform.parent != null && !target.transform.parent.gameObject.activeInHierarchy) return false;
        SetActive(target, true);
        if (!target.activeInHierarchy) return false;
        bool canvasFound = false;
        foreach (Canvas canvas in target.GetComponentsInParent<Canvas>(true))
        {
            if (!canvas.isActiveAndEnabled) return false;
            canvasFound = true;
        }
        if (!canvasFound) return false;
        foreach (CanvasGroup group in target.GetComponentsInParent<CanvasGroup>(true))
            if (group.enabled && group.alpha <= .01f) return false;
        return true;
    }

    private void SetBodyHint(bool visible)
    {
        if (!visible)
        {
            if (getBodyUI != null && !transform.IsChildOf(getBodyUI.transform)) SetActive(getBodyUI, false);
            SetActive(bodyCanvas, false);
            return;
        }
        if (TryShowAssignedPanel(getBodyUI)) { SetActive(bodyCanvas, false); return; }
        if (getBodyUI != null && !transform.IsChildOf(getBodyUI.transform)) SetActive(getBodyUI, false);
        if (bodyCanvas == null)
        {
            bodyCanvas = new GameObject("Get A Body Canvas (Runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas c = bodyCanvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 32758;
            CanvasScaler scaler = bodyCanvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            RectTransform hint = NewPanel("Body lost hint", bodyCanvas.GetComponent<RectTransform>(), new Vector2(.20f, .06f), new Vector2(.80f, .23f), new Color(0, 0, 0, .88f));
            MakeText("Hint", hint, new Vector2(.04f, .06f), new Vector2(.96f, .94f), "GET A BODY\nFind a shrine to possess a body.", 46f, Color.white, ScreenFont());
        }
        SetActive(bodyCanvas, true);
    }

    // A geometry check supplements (rather than replaces) the usual trigger callbacks.
    // It never grants a key or bypasses the possession requirement.
    private void CheckPhysicalExitOverlap()
    {
        if (exitTrigger == null || !exitTrigger.enabled || !exitTrigger.isTrigger ||
            !exitTrigger.gameObject.activeInHierarchy) return;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (player == null || player.IsDead()) return;
        Collider2D touching = null;
        foreach (Collider2D candidate in player.GetComponentsInChildren<Collider2D>())
        {
            if (candidate == exitTrigger || !candidate.enabled || candidate.isTrigger ||
                !candidate.gameObject.activeInHierarchy ||
                !exitTrigger.bounds.Intersects(candidate.bounds)) continue;
            ColliderDistance2D distance = exitTrigger.Distance(candidate);
            if (distance.isValid && distance.distance <= 0f) { touching = candidate; break; }
        }
        if (touching != null)
        {
            if (fallbackContact == null && logExitDiagnostics && !loggedContacts.Contains(touching))
                Debug.Log("[EndGoal V9] Exit overlap detected by geometry check.", this);
            fallbackContact = touching;
            TryFinishLevel(touching);
        }
        else if (fallbackContact != null)
        {
            loggedContacts.Remove(fallbackContact);
            fallbackContact = null;
            exitNeedsBody = false; SetBodyHint(bodyLostHint);
            HideKeyHint();
        }
    }

    [ContextMenu("Test / Preview Win UI (no progress, Play Mode)")]
    private void TestWinUIPreview()
    {
        if (!Application.isPlaying || levelBeat || levelLost) return;
        if (previewRoutine != null) StopCoroutine(previewRoutine);
        previewRoutine = StartCoroutine(PreviewWinUI());
    }
    private IEnumerator PreviewWinUI()
    {
        scoreDisplay = "300";
        PrepareResultsUI();
        ApplyResultsText();
        if (shownLoading != null) shownLoading.text = "NOW LOADING...";
        Debug.Log($"[EndGoal V9] Preview Win UI. Standalone={showingStandalone}. No progress will be changed.", this);
        yield return new WaitForSecondsRealtime(7f);
        if (!levelBeat) HideResults();
        previewRoutine = null;
    }

    [ContextMenu("Test / Finish level now (requires keys and body, Play Mode)")]
    private void TestFinishLevel()
    {
        if (!Application.isPlaying || levelBeat || levelLost) return;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (player == null || player.IsDead() || !player.isPossessed)
        { Debug.LogWarning("[EndGoal V9] Finish test blocked: a living possessed player is required.", this); return; }
        int missing = BossKeyProgress.FirstMissingKeyForExit(openScene);
        if (missing != 0)
        { Debug.LogWarning($"[EndGoal V9] Finish test blocked: missing key={missing} (-1 means scene not configured).", this); return; }
        BeatLevel();
    }

    [ContextMenu("Test / Kill player in current form (Play Mode)")]
    private void TestPlayerDeath()
    {
        if (!Application.isPlaying || levelBeat || levelLost) return;
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (player != null && !player.IsDead())
        {
            if (player.isInSecondChance && !player.isPossessed)
                player.DebugKillSecondChanceGhost();
            else player.Die();
        }
    }

    [ContextMenu("Test / Log exit requirements (Play Mode)")]
    private void LogExitRequirements()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[EndGoal V9] Enter Play Mode first.", this); return; }
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        string next = GetNextScene(openScene);
        Debug.Log($"[EndGoal V9] Scene={openScene}; keys={BossKeyProgress.CollectedCount}/6; missing key={BossKeyProgress.FirstMissingKeyForExit(openScene)}; possessed={(player != null && player.isPossessed)}; next={next}; loadable={!string.IsNullOrEmpty(next) && Application.CanStreamedLevelBeLoaded(next)}; WinUI={(winUI != null ? winUI.name : "UNASSIGNED")}; controller active={isActiveAndEnabled}.", this);
    }
    // The original UI is used only when it has a renderable Canvas and an active hierarchy.
    private bool ExistingWinUIUsable(out string reason)
    {
        if (winUI == null) { reason = "Win UI is not assigned."; return false; }
        if (transform.IsChildOf(winUI.transform)) { reason = "Win UI contains the EndGoal controller."; return false; }
        if (resultsText == null || loadingText == null || bestTimeText == null)
        { reason = "Results, best-time or loading text is not assigned."; return false; }
        if (!resultsText.transform.IsChildOf(winUI.transform) || !loadingText.transform.IsChildOf(winUI.transform) || !bestTimeText.transform.IsChildOf(winUI.transform))
        { reason = "One or more results labels are outside Win UI."; return false; }
        for (Transform p = winUI.transform.parent; p != null; p = p.parent)
        {
            if (!p.gameObject.activeSelf) { reason = "Inactive parent: " + p.name; return false; }
        }
        bool hasCanvas = false;
        foreach (Canvas c in winUI.GetComponentsInParent<Canvas>(true))
        {
            if (c.enabled && (c.gameObject == winUI || c.gameObject.activeInHierarchy))
                hasCanvas = true;
            else { reason = "Disabled Canvas: " + c.name; return false; }
        }
        if (!hasCanvas) { reason = "No active Canvas above Win UI."; return false; }
        foreach (CanvasGroup g in winUI.GetComponentsInParent<CanvasGroup>(true))
        {
            if (g.enabled && g.alpha <= 0.01f) { reason = "Invisible CanvasGroup: " + g.name; return false; }
        }
        reason = "";
        return true;
    }

    private void PrepareResultsUI()
    {
        HideResults();
        if (forceStandaloneResultsScreen) { ShowStandalone("Standalone results enabled in Inspector."); return; }
        if (!ExistingWinUIUsable(out string reason)) { ShowStandalone(reason); return; }
        SetActive(winUI, true);
        winUI.transform.SetAsLastSibling();
        if (!winUI.activeInHierarchy) { ShowStandalone("Win UI failed to activate."); return; }
        showingStandalone = false;
        shownResults = resultsText;
        shownBest = bestTimeText;
        shownLoading = loadingText;
        Debug.Log("[EndGoal V9] Showing assigned Win UI: " + winUI.name, this);
    }

    private void ApplyResultsText()
    {
        if (shownResults != null) shownResults.text = showingStandalone ? "TIME SCORE:" : "LEVEL COMPLETE";
        if (shownBest != null) shownBest.text = showingStandalone ? scoreDisplay : "TIME SCORE:\n" + scoreDisplay;
        if (shownLoading != null) shownLoading.text = "NOW LOADING...";
    }

    private void ShowStandalone(string reason)
    {
        if (winUI != null && !transform.IsChildOf(winUI.transform)) SetActive(winUI, false);
        if (standaloneCanvas == null) BuildStandalone();
        SetActive(standaloneCanvas, true);
        showingStandalone = true;
        shownResults = standaloneResults;
        shownBest = standaloneBest;
        shownLoading = standaloneLoading;
        Debug.Log("[EndGoal V9] Showing independent victory screen. Reason: " + reason, this);
    }

    private TMP_FontAsset ScreenFont()
    {
        if (screenFont != null) return screenFont;
        if (bestTimeText != null && bestTimeText.font != null) return bestTimeText.font;
        if (resultsText != null && resultsText.font != null) return resultsText.font;
        if (levelTimerText != null && levelTimerText.font != null) return levelTimerText.font;
        return TMP_Settings.defaultFontAsset;
    }

    private RectTransform CreateClassicCanvas(string name, int order, out GameObject rootObject)
    {
        rootObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = rootObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        CanvasScaler scaler = rootObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        RectTransform panel = NewPanel("Black background", rootObject.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Color(.025f, .025f, .025f, 1f));
        if (screenBackground != null) { Image image = panel.GetComponent<Image>(); image.sprite = screenBackground; image.color = Color.white; }
        // Thin charcoal border, matching the supplied monochrome reference.
        Color border = new Color(.14f, .14f, .14f, 1f);
        NewPanel("Top edge", panel, new Vector2(0, .997f), Vector2.one, border);
        NewPanel("Bottom edge", panel, Vector2.zero, new Vector2(1, .003f), border);
        NewPanel("Left edge", panel, Vector2.zero, new Vector2(.002f, 1), border);
        NewPanel("Right edge", panel, new Vector2(.998f, 0), Vector2.one, border);
        return panel;
    }

    private void BuildStandalone()
    {
        RectTransform panel = CreateClassicCanvas("EndGoal Victory Canvas (Runtime)", 32760, out standaloneCanvas);
        TMP_FontAsset font = ScreenFont();
        MakeText("Title", panel, new Vector2(.08f, .69f), new Vector2(.92f, .89f), "LEVEL COMPLETE", 100f, Color.white, font);
        standaloneLoading = MakeText("Loading", panel, new Vector2(.08f, .43f), new Vector2(.92f, .60f), "NOW LOADING...", 72f, Color.white, font);
        standaloneResults = MakeText("Time score label", panel, new Vector2(.08f, .25f), new Vector2(.92f, .36f), "TIME SCORE:", 57f, Color.white, font);
        standaloneBest = MakeText("Time score", panel, new Vector2(.08f, .15f), new Vector2(.92f, .25f), "", 56f, Color.white, font);
    }

    private static RectTransform NewPanel(string objectName, RectTransform parent, Vector2 min, Vector2 max, Color color)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = color;
        return rt;
    }

    private static TMP_Text MakeText(string objectName, RectTransform parent, Vector2 min, Vector2 max, string value, float size, Color color, TMP_FontAsset font)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = value; label.color = color; label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true; label.fontSize = size; label.fontSizeMin = 16f; label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }

    private void HideResults()
    {
        if (winUI != null && !transform.IsChildOf(winUI.transform)) SetActive(winUI, false);
        SetActive(standaloneCanvas, false);
    }

    private void OnDestroy()
    {
        if (standaloneCanvas != null) Destroy(standaloneCanvas);
        if (bodyCanvas != null) Destroy(bodyCanvas);
        if (loseCanvas != null) Destroy(loseCanvas);
    }

    private void OnDisable()
    {
        SkeletonController2D.PlayerDied -= OnPlayerDied;
        // Avoid leaving the entire game frozen if this component is disabled.
        if (frozeGameplay)
        {
            frozeGameplay = false;
            Time.timeScale = previousTimeScale;
        }
    }
    private void HideKeyHint()
    {
        if (missingKeyText != null) SetActive(missingKeyText.gameObject, false);
        if (lastMissingKey != -3 && lastMissingKey != -4) lastMissingKey = -2;
    }
    private static void SetActive(GameObject target, bool value) { if (target != null && target.activeSelf != value) target.SetActive(value); }
}
