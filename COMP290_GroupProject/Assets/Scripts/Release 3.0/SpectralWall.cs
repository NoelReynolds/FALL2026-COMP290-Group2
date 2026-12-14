using UnityEngine;

// fades out when ur a ghost so u can tell u can pass it
[RequireComponent(typeof(SpriteRenderer))]
public class SpectralWall : MonoBehaviour
{
    [SerializeField] float solidAlpha = 0.85f;
    [SerializeField] float ghostAlpha = 0.3f;

    SpriteRenderer sr;
    SkeletonController2D player;

    void Awake() { sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        if (player == null) player = FindFirstObjectByType<SkeletonController2D>();
        if (player == null) return;

        Color c = sr.color;
        c.a = Mathf.MoveTowards(c.a, player.isPossessed ? solidAlpha : ghostAlpha, Time.deltaTime * 3f);
        sr.color = c;
    }
}