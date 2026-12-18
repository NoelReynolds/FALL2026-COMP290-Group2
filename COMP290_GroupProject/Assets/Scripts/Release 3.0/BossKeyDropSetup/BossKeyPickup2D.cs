using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public class BossKeyPickup2D : MonoBehaviour
{
    [SerializeField, Range(1, 6)] private int keyNumber = 1;
    [SerializeField] private AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 1f;
    [SerializeField] private bool requirePossessedBody = false;
    [SerializeField] private Transform visual;
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float bobSpeed = 3f;
    private bool collected;
    private Vector3 visualOrigin;

    public void Configure(int key, AudioClip sound, float volume, bool possessedOnly, Transform visualTransform)
    {
        keyNumber = key; pickupSound = sound; pickupVolume = volume;
        requirePossessedBody = possessedOnly; visual = visualTransform;
        if (visual != null) visualOrigin = visual.localPosition;
    }
    private void Start()
    {
        if (visual != null) visualOrigin = visual.localPosition;
        if (BossKeyProgress.HasKey(keyNumber)) Destroy(gameObject);
    }
    private void Update()
    {
        if (visual != null) visual.localPosition = visualOrigin + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
    }
    private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
    private void OnTriggerStay2D(Collider2D other) => TryCollect(other);
    private void TryCollect(Collider2D other)
    {
        if (collected || !isActiveAndEnabled || Time.timeScale <= 0f) return;
        var player = other.GetComponentInParent<SkeletonController2D>();
        if (player == null || player.IsDead() || (requirePossessedBody && !player.isPossessed)) return;
        if (BossKeyProgress.LevelNumber(gameObject.scene.name) != keyNumber) return;
        if (BossKeyProgress.HasKey(keyNumber)) { collected = true; Destroy(gameObject); return; }
        collected = true;
        if (!BossKeyProgress.TryCollectKey(keyNumber)) { collected = false; return; }
        // Detached 2D audio source survives destruction of the pickup.
        if (pickupSound != null)
        {
            var soundObject = new GameObject($"Key{keyNumber}_PickupAudio");
            SceneManager.MoveGameObjectToScene(soundObject, gameObject.scene);
            var source = soundObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = pickupVolume;
            source.clip = pickupSound;
            source.Play();
            Destroy(soundObject, pickupSound.length + 0.25f);
        }
        Destroy(gameObject);
    }
}
