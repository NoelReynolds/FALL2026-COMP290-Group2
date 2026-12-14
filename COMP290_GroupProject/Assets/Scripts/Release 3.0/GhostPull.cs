using System.Collections.Generic;
using UnityEngine;

// ghost ability: hold Q (LB on pad) to slowly drag nearby mobs toward you
[RequireComponent(typeof(SkeletonController2D))]
public class GhostPull : MonoBehaviour
{
    [SerializeField] float pullRadius = 6f;
    [SerializeField] float pullSpeed = 1.5f;
    [SerializeField] float stopDistance = 1.2f; // dont drag them right on top of u
    [SerializeField] float volume = 0.5f;

    SkeletonController2D player;
    SkeletonInput input;
    AudioSource loop;
    ParticleSystem swirl;
    bool wasPulling;
    readonly HashSet<Rigidbody2D> seen = new HashSet<Rigidbody2D>();

    void Start()
    {
        player = GetComponent<SkeletonController2D>();
        input = GetComponent<SkeletonInput>();
        BuildFx();
    }

    void FixedUpdate()
    {
        // shield key does nothing as a ghost so we reuse it
        bool pulling = !player.isPossessed && !player.IsDead() && input != null && input.ShieldHeld;
        SetFx(pulling);
        if (!pulling) return;

        seen.Clear();
        foreach (var hit in Physics2D.OverlapCircleAll(transform.position, pullRadius))
        {
            var enemy = hit.GetComponentInParent<EnemyController2D>();
            if (enemy == null) continue;

            var body = enemy.GetComponent<Rigidbody2D>();
            if (body == null || !seen.Add(body)) continue;

            Vector2 toMe = (Vector2)transform.position - body.position;
            if (toMe.magnitude < stopDistance) continue;

            // ground mobs only slide sideways, flying ones come straight at u
            if (body.gravityScale > 0f) toMe.y = 0f;
            body.position += toMe.normalized * pullSpeed * Time.fixedDeltaTime;
        }
    }

    void SetFx(bool on)
    {
        if (on == wasPulling) return;
        wasPulling = on;

        if (on) { swirl.Play(); if (loop.clip != null) loop.Play(); }
        else { swirl.Stop(); loop.Stop(); }
    }

    void BuildFx()
    {
        var go = new GameObject("GhostPullFx");
        go.transform.SetParent(transform, false);

        loop = go.AddComponent<AudioSource>();
        loop.clip = Resources.Load<AudioClip>("GhostFX/pull");
        loop.loop = true;
        loop.playOnAwake = false;
        loop.volume = volume;

        swirl = go.AddComponent<ParticleSystem>();
        swirl.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = swirl.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 0.8f;
        main.startSpeed = -3.5f; // negative = moves inward
        main.startSize = 0.12f;
        main.startColor = new Color(0.6f, 0.9f, 1f, 0.8f);

        var emission = swirl.emission;
        emission.rateOverTime = 30f;

        var shape = swirl.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 3f;
        shape.radiusThickness = 0f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.material = new Material(Shader.Find("Sprites/Default"));
        var sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) { rend.sortingLayerID = sr.sortingLayerID; rend.sortingOrder = sr.sortingOrder + 1; }
    }
}