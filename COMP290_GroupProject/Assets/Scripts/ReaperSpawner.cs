using System.Collections.Generic;
using UnityEngine;

public class ReaperSpawner : MonoBehaviour
{
    [SerializeField] private GameObject reaperPrefab;
    public int maxReaperCount = 3;
    private int timesDowned;
    [SerializeField] private GameObject player;
    private SkeletonController2D playerScript;
    [SerializeField] private List<GameObject> reapers = new List<GameObject>();

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerScript = player.GetComponent<SkeletonController2D>();
        }
    }

    void FixedUpdate()
    {
        if (playerScript == null) return;

        UpdateReaperAI();

        if (reapers.Count < maxReaperCount)
        {
            float spawnXOffset = Random.Range(3, 7);
            float spawnYOffset = Random.Range(3, 7);
            if (Random.Range(0, 1) == 1) spawnXOffset *= -1;
            if (Random.Range(0, 1) == 1) spawnYOffset *= -1;
            Vector3 spawnPos = new Vector3(spawnXOffset, spawnYOffset, 0);

            GameObject _reaper = GameObject.Instantiate(reaperPrefab, spawnPos, Quaternion.identity);
            reapers.Add(_reaper);
        }
    }

    private void UpdateReaperAI()
    {
        if (reapers.Count < 1) return;
        else
        {
            if (playerScript.isInSecondChance)
            {
                foreach (var reaper in reapers)
                {
                    Reaper _r = reaper.GetComponent<Reaper>();
                    if (_r == null) continue;
                    _r.isHunting = true;
                }
            }
            if (!playerScript.isInSecondChance)
            {
                foreach (var reaper in reapers)
                {
                    Reaper _r = reaper.GetComponent<Reaper>();
                    if (_r == null) continue;
                    _r.isHunting = false;
                }
            }
        }
    }
}
