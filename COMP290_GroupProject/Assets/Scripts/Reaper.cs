using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class Reaper : MonoBehaviour
{
    public bool isHunting = false;
    private GameObject player;
    private Rigidbody2D rb;
    [SerializeField] private float speed = 2.5f;
    private float attackDelayStart = 0.5f;
    private float attackFrame;
    private SpriteRenderer sprite;
    private Animator anim;
    private CircleCollider2D attackTrigger;

    private readonly Color spectral = new Color(1, 1, 1, 0.025f);
    private readonly Color chasing = new Color(1, 1, 1, 1);

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        rb = GetComponent<Rigidbody2D>();
        attackFrame = attackDelayStart;
        sprite = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        attackTrigger = transform.Find("ReaperHitCollider").GetComponent<CircleCollider2D>();
    }

    void FixedUpdate()
    {
        float distToPlayer = Vector2.Distance(rb.position, player.transform.position);

        if (player.transform.position.x < gameObject.transform.position.x) transform.localScale = new Vector3(-3,3,1);
        else transform.localScale = new Vector3(3,3,1);

        if (isHunting) sprite.color = chasing;
        else sprite.color = spectral;

        if ((!isHunting) && distToPlayer > 10)
        {
            Vector2 targetPos = Vector2.MoveTowards(rb.position, player.transform.position, speed * Time.fixedDeltaTime);
            rb.MovePosition(targetPos);
            attackFrame = attackDelayStart;
        }
        else if ((!isHunting) && distToPlayer <= 10)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else if (isHunting && distToPlayer > 1.5f)
        {
            Vector2 targetPos = Vector2.MoveTowards(rb.position, player.transform.position, speed * Time.fixedDeltaTime);
            rb.MovePosition(targetPos);
            attackFrame = attackDelayStart;
        }
        else if (isHunting)
        {
            rb.linearVelocity = Vector2.zero;
            if (attackFrame > 0)
            {
                attackFrame -= Time.fixedDeltaTime;
                attackTrigger.enabled = false;
            }
            else
            {
                anim.SetTrigger("Attack");
                attackTrigger.enabled = true;
                attackFrame = attackDelayStart;
            }
        }
    }
}
