using UnityEngine;

[RequireComponent(typeof(SkeletonController2D))]
public class GhostPhase : MonoBehaviour
{
    SkeletonController2D player;
    Rigidbody2D rb;
    LayerMask baseExclude;
    LayerMask ghostWalls;
    bool wasGhost;

    void Awake()
    {
        player = GetComponent<SkeletonController2D>();
        rb = GetComponent<Rigidbody2D>();
        baseExclude = rb.excludeLayers;
        ghostWalls = LayerMask.GetMask("GhostIgnore");
    }

    void FixedUpdate()
    {
        // checking every step so it works for the shrine and the reaper
        bool ghost = !player.isPossessed;
        if (ghost == wasGhost) return;
        wasGhost = ghost;
        rb.excludeLayers = ghost ? (baseExclude | ghostWalls) : baseExclude;
    }
}