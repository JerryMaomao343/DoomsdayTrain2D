using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("Spawn")]
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private float spawnInterval = 2f;
    [SerializeField] private float delayAfterBrake = 2f;
    [SerializeField] private Transform[] spawnPoints;

    private TrainController trainController;
    private GroundScroller groundScroller;
    private bool isSpawning;
    private float nextSpawnTime;

    void Reset()
    {
        CacheSpawnPoints();
    }

    void OnValidate()
    {
        CacheSpawnPoints();
    }

    void Awake()
    {
        CacheSpawnPoints();
    }

    void Update()
    {
        if (!isSpawning || enemyPrefab == null)
            return;

        if (Time.time < nextSpawnTime)
            return;

        SpawnEnemy();
        nextSpawnTime = Time.time + spawnInterval;
    }

    public void Configure(TrainController controller, GroundScroller scroller)
    {
        trainController = controller;
        groundScroller = scroller;
    }

    public void BeginSpawning()
    {
        if (isSpawning)
            return;

        isSpawning = true;
        nextSpawnTime = Time.time + delayAfterBrake;
    }

    public void StopSpawning()
    {
        isSpawning = false;
    }

    void SpawnEnemy()
    {
        Transform spawnPoint = GetRandomSpawnPoint();
        if (spawnPoint == null)
            return;

        GameObject enemyObject = Instantiate(enemyPrefab, spawnPoint.position, Quaternion.identity);
        Enemy enemy = enemyObject.GetComponent<Enemy>();
        if (enemy != null)
            enemy.Initialize(trainController, groundScroller);
    }

    Transform GetRandomSpawnPoint()
    {
        CacheSpawnPoints();

        if (spawnPoints == null || spawnPoints.Length == 0)
            return transform;

        int index = Random.Range(0, spawnPoints.Length);
        return spawnPoints[index];
    }

    void CacheSpawnPoints()
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
            return;

        spawnPoints = new Transform[transform.childCount];
        for (int i = 0; i < transform.childCount; i++)
            spawnPoints[i] = transform.GetChild(i);
    }
}
