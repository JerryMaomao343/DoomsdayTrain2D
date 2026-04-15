using UnityEngine;

[DisallowMultipleComponent]
public sealed class PooledCombatInstance : MonoBehaviour
{
    private CombatObjectPool ownerPool;
    private GameObject sourcePrefab;
    private ICombatPoolCallbacks[] callbacks = new ICombatPoolCallbacks[0];
    private Vector3 defaultLocalScale = Vector3.one;
    private bool isInPool;

    public CombatObjectPool OwnerPool => ownerPool;
    public GameObject SourcePrefab => sourcePrefab;
    public bool IsInPool => isInPool;

    public void Configure(CombatObjectPool pool, GameObject prefab)
    {
        ownerPool = pool;
        sourcePrefab = prefab;
        defaultLocalScale = transform.localScale;
        RefreshCallbacks();
    }

    public void RefreshCallbacks()
    {
        MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
        int callbackCount = 0;
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is ICombatPoolCallbacks)
                callbackCount++;
        }

        callbacks = new ICombatPoolCallbacks[callbackCount];
        int index = 0;
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is ICombatPoolCallbacks callback)
                callbacks[index++] = callback;
        }
    }

    public void NotifySpawned()
    {
        isInPool = false;
        transform.localScale = defaultLocalScale;

        for (int i = 0; i < callbacks.Length; i++)
            callbacks[i]?.OnSpawnedFromPool();
    }

    public void NotifyReturned()
    {
        for (int i = 0; i < callbacks.Length; i++)
            callbacks[i]?.OnReturnedToPool();

        transform.localScale = defaultLocalScale;
        isInPool = true;
    }
}
