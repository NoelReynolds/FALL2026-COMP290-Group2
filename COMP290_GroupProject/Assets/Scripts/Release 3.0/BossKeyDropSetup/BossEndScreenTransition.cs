using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class BossEndScreenTransition : MonoBehaviour
{
    private static BossEndScreenTransition activeTransition;
    private bool dialogueFinished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeTransition = null;
    }

    public static void Begin(
        Scene ownerScene,
        string sceneName,
        float delay,
        GameObject dialoguePanel,
        bool waitForDialogueCallback)
    {
        if (activeTransition != null)
            return;

        if (string.IsNullOrWhiteSpace(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "[BossEndScreen] Scene '" + sceneName +
                "' is not enabled in the Build Profiles scene list.");
            return;
        }

        GameObject host = new GameObject("Boss EndScreen Transition (Runtime)");

        if (ownerScene.IsValid() && ownerScene.isLoaded)
            SceneManager.MoveGameObjectToScene(host, ownerScene);

        BossEndScreenTransition transition =
            host.AddComponent<BossEndScreenTransition>();

        activeTransition = transition;

        transition.StartCoroutine(transition.WaitAndLoad(
            sceneName,
            Mathf.Max(0f, delay),
            dialoguePanel,
            waitForDialogueCallback));
    }

    // Optional hook for a dialogue manager that does not hide its panel.
    // Call this only when the final post-boss dialogue has finished.
    public static void NotifyDialogueFinished()
    {
        if (activeTransition != null)
        {
            activeTransition.dialogueFinished = true;
            Debug.Log("[BossEndScreen] Dialogue completion received.");
        }
    }

    // Retains compatibility with an existing UnityEvent pointing at
    // an older, scene-attached BossEndScreenTransition component.
    public void OnDialogueFinished()
    {
        NotifyDialogueFinished();
    }

    private IEnumerator WaitAndLoad(
        string sceneName,
        float delay,
        GameObject dialoguePanel,
        bool waitForDialogueCallback)
    {
        bool hasPanel = dialoguePanel != null;
        bool dialogWasShown = IsDialogueVisible(dialoguePanel);

        // Begin() is called before Defeated listeners run. Wait at least
        // one frame so an existing listener can show its dialogue.
        yield return null;

        if (waitForDialogueCallback)
        {
            Debug.Log("[BossEndScreen] Waiting for final dialogue callback.");

            while (!dialogueFinished)
                yield return null;
        }
        else if (hasPanel)
        {
            Debug.Log("[BossEndScreen] Waiting for dialogue panel to open and close.");

            while (!dialogueFinished)
            {
                bool visible = IsDialogueVisible(dialoguePanel);

                if (visible)
                    dialogWasShown = true;
                else if (dialogWasShown)
                    break;

                if (dialoguePanel == null)
                {
                    Debug.LogWarning(
                        "[BossEndScreen] Dialogue panel was destroyed before " +
                        "it was observed open. Waiting for completion callback.");
                    while (!dialogueFinished)
                        yield return null;
                    break;
                }

                yield return null;
            }
        }
        else
        {
            Debug.Log("[BossEndScreen] No panel assigned; waiting from boss defeat.");
        }

        Debug.Log("[BossEndScreen] Loading " + sceneName + " in " + delay + " seconds.");

        yield return new WaitForSecondsRealtime(delay);

        // Resume normal time if the dialogue paused the game.
        Time.timeScale = 1f;
        Debug.Log("[BossEndScreen] Loading scene: " + sceneName);
        SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
    }

    private static bool IsDialogueVisible(GameObject panel)
    {
        if (panel == null || !panel.activeInHierarchy)
            return false;

        // Support panels hidden by a CanvasGroup as well as SetActive.
        CanvasGroup group = panel.GetComponent<CanvasGroup>();

        return group == null || group.alpha > 0.01f;
    }

    private void OnDestroy()
    {
        if (activeTransition == this)
            activeTransition = null;
    }
}
