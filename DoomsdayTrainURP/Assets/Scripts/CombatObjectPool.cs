using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-1000)]
[DisallowMultipleComponent]
public sealed class CombatObjectPool : MonoBehaviour
{
    private sealed class PoolBucket
    {
        public GameObject Prefab;
        public Transform Root;
        public readonly Queue<PooledCombatInstance> AvailableInstances = new Queue<PooledCombatInstance>();
    }

    private static CombatObjectPool instance;
    private readonly Dictionary<int, PoolBucket> buckets = new Dictionary<int, PoolBucket>();

    public static CombatObjectPool Instance => GetOrCreateInstance();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        return Instance.SpawnInternal(prefab, position, rotation, parent);
    }

    public static void Release(GameObject instanceObject)
    {
        if (instanceObject == null)
            return;

        Instance.ReleaseInternal(instanceObject);
    }

    public static void Prewarm(GameObject prefab, int count)
    {
        if (prefab == null || count <= 0)
            return;

        Instance.PrewarmInternal(prefab, count);
    }

    private static CombatObjectPool GetOrCreateInstance()
    {
        if (instance != null)
            return instance;

        instance = FindObjectOfType<CombatObjectPool>();
        if (instance != null)
            return instance;

        GameObject poolObject = new GameObject("CombatObjectPool");
        instance = poolObject.AddComponent<CombatObjectPool>();
        return instance;
    }

    private GameObject SpawnInternal(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        if (prefab == null)
            return null;

        PoolBucket bucket = GetOrCreateBucket(prefab);
        PooledCombatInstance pooledInstance = GetAvailableInstance(bucket);
        if (pooledInstance == null)
            pooledInstance = CreateInstance(bucket);

        Transform instanceTransform = pooledInstance.transform;
        instanceTransform.SetParent(parent, false);
        instanceTransform.SetPositionAndRotation(position, rotation);

        pooledInstance.RefreshCallbacks();
        pooledInstance.gameObject.SetActive(true);
        pooledInstance.NotifySpawned();
        return pooledInstance.gameObject;
    }

    private void ReleaseInternal(GameObject instanceObject)
    {
        PooledCombatInstance pooledInstance = instanceObject.GetComponent<PooledCombatInstance>();
        if (pooledInstance == null || pooledInstance.OwnerPool != this || pooledInstance.SourcePrefab == null)
        {
            Destroy(instanceObject);
            return;
        }

        if (pooledInstance.IsInPool)
            return;

        PoolBucket bucket = GetOrCreateBucket(pooledInstance.SourcePrefab);
        pooledInstance.NotifyReturned();
        pooledInstance.transform.SetParent(bucket.Root, false);
        pooledInstance.gameObject.SetActive(false);
        bucket.AvailableInstances.Enqueue(pooledInstance);
    }

    private void PrewarmInternal(GameObject prefab, int count)
    {
        PoolBucket bucket = GetOrCreateBucket(prefab);
        while (bucket.AvailableInstances.Count < count)
        {
            PooledCombatInstance pooledInstance = CreateInstance(bucket);
            pooledInstance.NotifyReturned();
            pooledInstance.transform.SetParent(bucket.Root, false);
            pooledInstance.gameObject.SetActive(false);
            bucket.AvailableInstances.Enqueue(pooledInstance);
        }
    }

    private PoolBucket GetOrCreateBucket(GameObject prefab)
    {
        int key = prefab.GetInstanceID();
        if (buckets.TryGetValue(key, out PoolBucket bucket))
            return bucket;

        GameObject bucketRootObject = new GameObject(prefab.name + "_Pool");
        bucketRootObject.transform.SetParent(transform, false);

        bucket = new PoolBucket
        {
            Prefab = prefab,
            Root = bucketRootObject.transform,
        };

        buckets.Add(key, bucket);
        return bucket;
    }

    private PooledCombatInstance GetAvailableInstance(PoolBucket bucket)
    {
        while (bucket.AvailableInstances.Count > 0)
        {
            PooledCombatInstance pooledInstance = bucket.AvailableInstances.Dequeue();
            if (pooledInstance != null)
                return pooledInstance;
        }

        return null;
    }

    private PooledCombatInstance CreateInstance(PoolBucket bucket)
    {
        GameObject instanceObject = Instantiate(bucket.Prefab, bucket.Root);
        PooledCombatInstance pooledInstance = instanceObject.GetComponent<PooledCombatInstance>();
        if (pooledInstance == null)
            pooledInstance = instanceObject.AddComponent<PooledCombatInstance>();

        pooledInstance.Configure(this, bucket.Prefab);
        return pooledInstance;
    }
}
