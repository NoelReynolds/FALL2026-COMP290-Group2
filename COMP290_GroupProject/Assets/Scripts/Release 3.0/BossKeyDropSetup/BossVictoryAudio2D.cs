using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// Independent of key drops, so the final boss and replayed bosses work too.
[DisallowMultipleComponent]
public class BossVictoryAudio2D : MonoBehaviour
{
    [Header("Victory music")]
    [SerializeField] private AudioClip victorySong;
    [SerializeField, Min(0.1f)] private float victoryDuration = 5f;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField] private AudioMixerGroup outputMixer;
    [Header("Boss detection")]
    [Tooltip("Drag the same boss controller used by BossKeyDrop2D. Any MonoBehaviour is accepted.")]
    [SerializeField] private MonoBehaviour boss;
    [SerializeField] private bool autoDetectDefeat = true;
    private bool played;
    private Func<bool> readDead;
    private EventInfo defeatEvent;
    private MonoBehaviour subscribedBoss;
    private Action handler;
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private void OnEnable()
    {
        if (!Application.isPlaying || !autoDetectDefeat || played) return;
        if (boss == null)
        {
            foreach (var candidate in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (candidate == null || candidate == this || candidate.GetType().Name.IndexOf("boss", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (BuildReader(candidate) != null || FindEvent(candidate) != null)
                { boss = candidate; break; }
            }
        }
        if (boss == null)
        {
            Debug.LogWarning("[BossVictory] Assign the boss controller or call PlayVictory() directly from its death method.", this);
            return;
        }
        readDead = BuildReader(boss);
        defeatEvent = FindEvent(boss);
        if (defeatEvent != null)
        {
            try
            {
                handler = PlayVictory;
                defeatEvent.AddEventHandler(boss, handler);
                subscribedBoss = boss;
            }
            catch (Exception ex) { Debug.LogWarning("[BossVictory] Event hookup: " + ex.Message, this); }
        }
        if (readDead == null && subscribedBoss == null)
            Debug.LogWarning("[BossVictory] No supported death API. Call PlayVictory() directly from the boss death method.", this);
    }
    private static EventInfo FindEvent(MonoBehaviour target)
    {
        var ev = target.GetType().GetEvent("Defeated", BindingFlags.Instance | BindingFlags.Public);
        return ev != null && ev.EventHandlerType == typeof(Action) ? ev : null;
    }
    private static Func<bool> BuildReader(MonoBehaviour target)
    {
        Type t = target.GetType();
        var method = t.GetMethod("IsDead", Members, null, Type.EmptyTypes, null);
        if (method != null && method.ReturnType == typeof(bool)) return () => (bool)method.Invoke(target, null);
        foreach (string name in new[] { "IsDead", "isDead", "IsDefeated", "isDefeated" })
        {
            var property = t.GetProperty(name, Members);
            if (property != null && property.PropertyType == typeof(bool) && property.GetIndexParameters().Length == 0 && property.GetGetMethod(true) != null)
                return () => (bool)property.GetValue(target, null);
            var field = t.GetField(name, Members);
            if (field != null && field.FieldType == typeof(bool)) return () => (bool)field.GetValue(target);
        }
        return null;
    }
    private void LateUpdate()
    {
        if (played || !autoDetectDefeat || boss == null || readDead == null) return;
        try { if (readDead()) PlayVictory(); }
        catch (Exception ex)
        {
            readDead = null;
            Debug.LogWarning("[BossVictory] Death check failed; use direct callback. " + ex.Message, this);
        }
    }
    private void OnDisable()
    {
        if (defeatEvent != null && subscribedBoss != null && handler != null)
        {
            try { defeatEvent.RemoveEventHandler(subscribedBoss, handler); }
            catch (Exception ex) { Debug.LogWarning("[BossVictory] Event cleanup: " + ex.Message, this); }
        }
        defeatEvent = null; subscribedBoss = null; handler = null; readDead = null;
    }
    public void PlayVictory()
    {
        if (played || !Application.isPlaying) return;
        if (victorySong == null)
        {
            played = true;
            Debug.LogWarning("[BossVictory] Assign Victory Song in the Inspector.", this);
            return;
        }
        if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) return;
        played = true;
        // Scene-owned independent object, not destroyed with boss corpse.
        var audioObject = new GameObject("BossVictoryAudio_Runtime");
        SceneManager.MoveGameObjectToScene(audioObject, gameObject.scene);
        var source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.loop = false;
        source.outputAudioMixerGroup = outputMixer;
        source.clip = victorySong;
        // DSP clock is independent of Time.timeScale. A short clip plays once.
        double start = AudioSettings.dspTime + 0.05;
        float seconds = Mathf.Min(Mathf.Max(0.1f, victoryDuration), victorySong.length);
        source.PlayScheduled(start);
        source.SetScheduledEndTime(start + seconds);
        // Cleanup after playback (or on scene unload if gameplay is paused).
        Destroy(audioObject, seconds + 1f);
        Debug.Log($"[BossVictory] Playing '{victorySong.name}' for {seconds:F1}s.", this);
    }
    [ContextMenu("Test / Play victory song (Play Mode)")]
    private void TestVictory()
    {
        if (!Application.isPlaying) return;
        played = false;
        PlayVictory();
        // Testing does not consume the actual victory trigger.
        played = false;
    }
}
