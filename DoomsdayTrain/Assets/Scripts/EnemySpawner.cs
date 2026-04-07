using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("刷怪设置")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField] private float delayAfterBrake = 2f;

    private Transform[] spawnPoints;
    private float brakeTime;
    private bool spawning;
    private float nextSpawnTime;

    void Start()
    {
        // 收集所有子物体作为刷怪点
        spawnPoints = new Transform[transform.childCount];
        for (int i = 0; i < transform.childCount; i++)
            spawnPoints[i] = transform.GetChild(i);
    }

    void Update()
    {
        var tc = TrainController.Instance;
        if (tc == null) return;

        if (tc.IsBraked && !tc.IsDeparting)
        {
            if (!spawning)
            {
                brakeTime += Time.deltaTime;
                if (brakeTime >= delayAfterBrake)
                {
                    spawning = true;
                    nextSpawnTime = Time.time;
                }
            }
            else if (Time.time >= nextSpawnTime)
            {
                SpawnWave();
                nextSpawnTime = Time.time + spawnInterval;
            }
        }
        else
        {
            spawning = false;
            brakeTime = 0f;
        }
    }

    void SpawnWave()
    {
        if (enemyPrefab == null || spawnPoints.Length == 0) return;

        int index = Random.Range(0, spawnPoints.Length);
        Instantiate(enemyPrefab, spawnPoints[index].position, Quaternion.identity);
    }
}
