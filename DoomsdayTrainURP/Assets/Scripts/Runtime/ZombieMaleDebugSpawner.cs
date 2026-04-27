using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class ZombieMaleDebugSpawner : MonoBehaviour
{
    [SerializeField] private ZombieClimbPointRegistry climbRegistry;
    [SerializeField] private GameObject zombieMalePrefab;
    [SerializeField] private int spawnCount = 10;
    [SerializeField] private int poolPrewarmCount = 10;
    [SerializeField] private Transform[] spawnPoints;

    private readonly List<ZombieMaleClimbController> spawnedZombies = new List<ZombieMaleClimbController>();

    void Reset()
    {
        AutoResolveReferences();
    }

    void OnValidate()
    {
        spawnCount = Mathf.Max(1, spawnCount);
        poolPrewarmCount = Mathf.Max(0, poolPrewarmCount);
        AutoResolveReferences();
    }

    void Awake()
    {
        AutoResolveReferences();
        if (zombieMalePrefab != null)
            CombatObjectPool.Prewarm(zombieMalePrefab, poolPrewarmCount);
    }

    public void SpawnZombieWave()
    {
        AutoResolveReferences();
        if (zombieMalePrefab == null)
        {
            Debug.LogWarning("ZombieMaleDebugSpawner is missing ZombieMale prefab.", this);
            return;
        }

        if (climbRegistry == null)
        {
            Debug.LogWarning("ZombieMaleDebugSpawner could not resolve ZombieClimbPointRegistry.", this);
            return;
        }

        climbRegistry.RefreshPoints();

        for (int i = 0; i < spawnCount; i++)
        {
            Transform spawnPoint = GetRandomSpawnPoint();
            if (spawnPoint == null)
                break;

            GameObject zombieObject = CombatObjectPool.Spawn(zombieMalePrefab, spawnPoint.position, spawnPoint.rotation);
            ZombieMaleClimbController zombie = zombieObject != null ? zombieObject.GetComponent<ZombieMaleClimbController>() : null;
            if (zombie == null)
            {
                Debug.LogWarning("Spawned ZombieMale is missing ZombieMaleClimbController.", zombieObject);
                continue;
            }

            spawnedZombies.Add(zombie);

            if (climbRegistry.TryReserveNearest(spawnPoint.position, zombie, out Transform point))
                zombie.AssignClimbPoint(point);
            else
                zombie.ClearAssignment(false);
        }
    }

    void AutoResolveReferences()
    {
        if (climbRegistry == null)
            climbRegistry = FindObjectOfType<ZombieClimbPointRegistry>(true);

        if (zombieMalePrefab == null)
            zombieMalePrefab = Resources.Load<GameObject>("ZombieMale");

        if (zombieMalePrefab == null)
            zombieMalePrefab = LoadPrefabAtPath("Assets/Prefab/ZombieMale.prefab");

        if (spawnPoints == null || spawnPoints.Length == 0)
            spawnPoints = FindEnemySpawnPoints();
    }

    Transform GetRandomSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
            return null;

        int index = Random.Range(0, spawnPoints.Length);
        return spawnPoints[index];
    }

    Transform[] FindEnemySpawnPoints()
    {
        EnemySpawner[] spawners = FindObjectsOfType<EnemySpawner>(true);
        for (int i = 0; i < spawners.Length; i++)
        {
            Transform[] points = CollectSpawnPointChildren(spawners[i].transform);
            if (points != null && points.Length > 0)
                return points;
        }

        return null;
    }

    static Transform[] CollectSpawnPointChildren(Transform root)
    {
        if (root == null)
            return null;

        int childCount = root.childCount;
        if (childCount == 0)
            return null;

        Transform[] points = new Transform[childCount];
        for (int i = 0; i < childCount; i++)
            points[i] = root.GetChild(i);

        return points;
    }

    static GameObject LoadPrefabAtPath(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
        return null;
#endif
    }
}
