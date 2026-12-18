using UnityEngine;

public class SpriteSheetEffect : MonoBehaviour
{
    private SpriteRenderer sr;
    private Sprite[] frames;
    private float fps;
    private float timer;

    private bool isGhost;
    private float life;
    private Color ghostColor;

    public static SpriteSheetEffect Play(Sprite[] frames, float fps, Vector3 position, bool flipX,
                                         SpriteRenderer reference, int sortingOffset, float scale)
    {
        if (frames == null || frames.Length == 0) return null;

        var go = new GameObject("AmbrosiaEffect");

        if (reference != null)
            position.z = reference.transform.position.z;

        go.transform.position = position;
        go.transform.localScale = new Vector3(scale, scale, 1f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.flipX = flipX;

        if (reference != null)
        {
            renderer.sortingLayerID = reference.sortingLayerID;
            renderer.sortingOrder = reference.sortingOrder + sortingOffset;
        }

        var fx = go.AddComponent<SpriteSheetEffect>();
        fx.sr = renderer;
        fx.frames = frames;
        fx.fps = Mathf.Max(1f, fps);
        return fx;
    }

    public static SpriteSheetEffect Ghost(SpriteRenderer source, Color color, float life)
    {
        if (source == null || source.sprite == null) return null;

        var go = new GameObject("AmbrosiaAfterimage");
        go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        go.transform.localScale = source.transform.lossyScale;

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = source.sprite;
        renderer.flipX = source.flipX;
        renderer.flipY = source.flipY;
        renderer.color = color;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder - 1;

        var fx = go.AddComponent<SpriteSheetEffect>();
        fx.sr = renderer;
        fx.isGhost = true;
        fx.life = Mathf.Max(0.05f, life);
        fx.ghostColor = color;
        return fx;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (isGhost)
        {
            float k = 1f - timer / life;
            if (k <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Color c = ghostColor;
            c.a = ghostColor.a * k;
            sr.color = c;
            return;
        }

        int index = Mathf.FloorToInt(timer * fps);
        if (index >= frames.Length)
        {
            Destroy(gameObject);
            return;
        }

        sr.sprite = frames[index];
    }
}
