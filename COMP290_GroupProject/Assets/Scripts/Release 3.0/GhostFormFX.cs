using UnityEngine;

// US-19: sound + particle burst whenever the player swaps forms (shrine or reaper)
[RequireComponent(typeof(SkeletonController2D))]
public class GhostFormFX : MonoBehaviour
{
    [SerializeField] Color ghostColor = new Color(0.6f, 0.9f, 1f);
    [SerializeField] Color skeletonColor = new Color(1f, 0.9f, 0.6f);
    [SerializeField] int burstCount = 35;
    [SerializeField] float volume = 0.8f;

    SkeletonController2D player;
    AudioSource source;
    AudioClip toGhost, toSkeleton;
    ParticleSystem burst;
    bool wasGhost;

    void Start()
    {
        player = GetComponent<SkeletonController2D>();
        wasGhost = !player.isPossessed; // no burst on level load
        toGhost = Resources.Load<AudioClip>("GhostFX/to_ghost");
        toSkeleton = Resources.Load<AudioClip>("GhostFX/to_skeleton");
        BuildBurst();
    }

    void Update()
    {
        bool ghost = !player.isPossessed;
        if (ghost == wasGhost) return;
        wasGhost = ghost;

        var p = new ParticleSystem.EmitParams { startColor = ghost ? ghostColor : skeletonColor };
        burst.Emit(p, burstCount);

        AudioClip clip = ghost ? toGhost : toSkeleton;
        if (clip != null) source.PlayOneShot(clip, volume);
    }

    // ring of squares that pops outward and fades
    void BuildBurst()
    {
        var go = new GameObject("FormSwapFx");
        go.transform.SetParent(transform, false);

        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;

        burst = go.AddComponent<ParticleSystem>();
        burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = burst.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = 0.6f;
        main.startSpeed = 4f;
        main.startSize = 0.18f;
        main.gravityModifier = -0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = burst.emission;
        emission.enabled = false;

        var shape = burst.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.4f;

        var fade = burst.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.material = new Material(Shader.Find("Sprites/Default"));
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) { rend.sortingLayerID = sr.sortingLayerID; rend.sortingOrder = sr.sortingOrder + 1; }
    }
}