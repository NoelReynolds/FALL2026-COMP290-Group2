using TMPro;
using UnityEngine;

// ghost upgrade: left click (X on pad) as a ghost fires a spirit bolt that shoves mobs back
// awakens from souls found and gets stronger the more u find
[RequireComponent(typeof(SkeletonController2D))]
public class GhostBolt : MonoBehaviour
{
    [Header("Unlock (total souls found)")]
    [SerializeField] int unlockPoints = 3;
    [SerializeField] int strongPoints = 30;

    [Header("Bolt")]
    [SerializeField] float cooldown = 0.6f;
    [SerializeField] float speed = 12f;
    [SerializeField] float range = 9f;
    [SerializeField] float pushDistance = 2.5f;
    [SerializeField] float strongPushDistance = 4.5f;
    [SerializeField] float volume = 0.7f;

    SkeletonController2D player;
    SkeletonInput input;
    SpriteRenderer sr;
    AudioSource source;
    AudioClip fireClip, hitClip, unlockClip;
    float nextFire;
    bool announced;

    int Points => GhostPointsManager.Instance != null ? GhostPointsManager.Instance.TotalPoints : 0;
    bool Unlocked => Points >= unlockPoints;

    void Start()
    {
        player = GetComponent<SkeletonController2D>();
        input = GetComponent<SkeletonInput>();
        sr = GetComponentInChildren<SpriteRenderer>();

        var go = new GameObject("GhostBoltAudio");
        go.transform.SetParent(transform, false);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;

        fireClip = Resources.Load<AudioClip>("GhostFX/bolt_fire");
        hitClip = Resources.Load<AudioClip>("GhostFX/bolt_hit");
        unlockClip = Resources.Load<AudioClip>("GhostFX/bolt_unlock");

        announced = Unlocked;
    }

    void Update()
    {
        // tell the player the moment they earn it
        if (!announced && Unlocked)
        {
            announced = true;
            Say("Spirit Bolt awakened!\nLeft click as a ghost");
            if (unlockClip != null) source.PlayOneShot(unlockClip, volume);
        }

        // attacks are off as a ghost so the click is free to use
        if (player.isPossessed || player.IsDead() || input == null || !input.Attack1Down) return;
        if (Time.time < nextFire) return;

        if (!Unlocked)
        {
            Say("Find " + (unlockPoints - Points) + " more souls to awaken Spirit Bolt");
            nextFire = Time.time + 1.5f;
            return;
        }

        nextFire = Time.time + cooldown;
        Fire();
    }

    void Fire()
    {
        float dir = sr != null && sr.flipX ? -1f : 1f;
        float push = Points >= strongPoints ? strongPushDistance : pushDistance;

        var go = new GameObject("SpiritBolt");
        go.transform.position = transform.position + new Vector3(dir * 0.6f, 0f, 0f);
        go.AddComponent<SpiritBoltShot>().Launch(new Vector2(dir, 0f), speed, range, push, sr, hitClip, volume);

        if (fireClip != null) source.PlayOneShot(fireClip, volume);
    }

    void Say(string msg)
    {
        var go = new GameObject("GhostBoltText");
        go.transform.SetParent(transform, false);
        go.transform.position = transform.position + new Vector3(0f, 2.4f, 0f);
        Vector3 s = transform.lossyScale;
        go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f);

        var text = go.AddComponent<TextMeshPro>();
        text.text = msg;
        text.fontSize = 4f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.6f, 0.95f, 1f);
        text.GetComponent<MeshRenderer>().sortingOrder = 500;

        Destroy(go, 2.5f);
    }
}

public class SpiritBoltShot : MonoBehaviour
{
    static Sprite square;

    Vector2 dir;
    float speed, left, push, volume;
    AudioClip hitClip;

    public void Launch(Vector2 d, float s, float range, float pushDist, SpriteRenderer like, AudioClip hit, float vol)
    {
        dir = d; speed = s; left = range; push = pushDist; hitClip = hit; volume = vol;

        // made in code so theres no new art
        if (square == null)
            square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

        var r = gameObject.AddComponent<SpriteRenderer>();
        r.sprite = square;
        r.color = new Color(0.6f, 0.95f, 1f, 0.9f);
        if (like != null) { r.sortingLayerID = like.sortingLayerID; r.sortingOrder = like.sortingOrder + 1; }
        transform.localScale = Vector3.one * 0.35f;
    }

    void Update()
    {
        float step = speed * Time.deltaTime;
        transform.position += (Vector3)(dir * step);
        transform.Rotate(0f, 0f, 720f * Time.deltaTime);
        left -= step;

        foreach (var hit in Physics2D.OverlapCircleAll(transform.position, 0.4f))
        {
            var enemy = hit.GetComponentInParent<EnemyController2D>();
            if (enemy == null || enemy.IsDead()) continue;

            var shove = enemy.GetComponent<GhostShove>();
            if (shove == null) shove = enemy.gameObject.AddComponent<GhostShove>();
            shove.Push(dir, push);

            if (hitClip != null)
            {
                Vector3 at = Camera.main != null ? Camera.main.transform.position : transform.position;
                AudioSource.PlayClipAtPoint(hitClip, at, volume);
            }

            Destroy(gameObject);
            return;
        }

        if (left <= 0f) Destroy(gameObject);
    }
}

public class GhostShove : MonoBehaviour
{
    const float Duration = 0.3f;

    Rigidbody2D body;
    Vector2 dir;
    float left, speed;

    public void Push(Vector2 d, float distance)
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
        dir = d;
        left = distance;
        speed = distance / Duration;
        enabled = true;
    }

    void FixedUpdate()
    {
        if (body == null || left <= 0f) { enabled = false; return; }

        float step = Mathf.Min(speed * Time.fixedDeltaTime, left);
        body.position += dir * step;
        left -= step;
    }
}