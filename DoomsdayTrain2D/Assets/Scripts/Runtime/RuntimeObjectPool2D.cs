using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    public interface IPooledRuntimeObject2D
    {
        void OnBeforeReturnToPool();
        void OnAfterTakeFromPool();
    }

    public sealed class RuntimeObjectPool2D : MonoBehaviour
    {
        private sealed class Pool
        {
            public readonly Stack<GameObject> inactive = new();
        }

        private static RuntimeObjectPool2D instance;
        private readonly Dictionary<GameObject, Pool> pools = new();
        private readonly Dictionary<GameObject, GameObject> prefabByInstance = new();
        private readonly HashSet<GameObject> inactiveInstances = new();

        private static RuntimeObjectPool2D Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject root = new("RuntimeObjectPool2D");
                    instance = root.AddComponent<RuntimeObjectPool2D>();
                }

                return instance;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        public static T Get<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject instanceObject = Get(prefab.gameObject, position, rotation, parent);
            return instanceObject != null ? instanceObject.GetComponent<T>() : null;
        }

        public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            return Get(prefab, position, rotation, parent);
        }

        public static GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null)
            {
                return null;
            }

            return Instance.Take(prefab, position, rotation, parent);
        }

        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            return Get(prefab, position, rotation, parent);
        }

        public static T SpawnUI<T>(T prefab, Transform parent) where T : Component
        {
            if (prefab == null)
            {
                return null;
            }

            return Get(prefab, Vector3.zero, Quaternion.identity, parent);
        }

        public static bool Release(Component component)
        {
            return component != null && Release(component.gameObject);
        }

        public static bool Release(GameObject instanceObject)
        {
            return Instance.Return(instanceObject);
        }

        private GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (!pools.TryGetValue(prefab, out Pool pool))
            {
                pool = new Pool();
                pools.Add(prefab, pool);
            }

            GameObject instanceObject = null;
            while (pool.inactive.Count > 0 && instanceObject == null)
            {
                instanceObject = pool.inactive.Pop();
                if (instanceObject != null)
                {
                    inactiveInstances.Remove(instanceObject);
                }
            }

            if (instanceObject == null)
            {
                instanceObject = Instantiate(prefab);
                prefabByInstance[instanceObject] = prefab;
            }

            instanceObject.transform.SetParent(parent, false);
            if (instanceObject.transform is RectTransform rectTransform && parent is RectTransform)
            {
                rectTransform.localScale = Vector3.one;
                rectTransform.localRotation = Quaternion.identity;
                rectTransform.anchoredPosition3D = Vector3.zero;
            }
            else
            {
                instanceObject.transform.SetPositionAndRotation(position, rotation);
                instanceObject.transform.localScale = prefab.transform.localScale;
            }

            instanceObject.SetActive(true);
            NotifyTake(instanceObject);
            return instanceObject;
        }

        private bool Return(GameObject instanceObject)
        {
            if (instanceObject == null || !prefabByInstance.TryGetValue(instanceObject, out GameObject prefab))
            {
                return false;
            }

            if (inactiveInstances.Contains(instanceObject))
            {
                return true;
            }

            if (!pools.TryGetValue(prefab, out Pool pool))
            {
                pool = new Pool();
                pools.Add(prefab, pool);
            }

            NotifyReturn(instanceObject);
            instanceObject.SetActive(false);
            instanceObject.transform.SetParent(transform, false);
            inactiveInstances.Add(instanceObject);
            pool.inactive.Push(instanceObject);
            return true;
        }

        private static void NotifyTake(GameObject instanceObject)
        {
            IPooledRuntimeObject2D[] hooks = instanceObject.GetComponentsInChildren<IPooledRuntimeObject2D>(true);
            for (int i = 0; i < hooks.Length; i++)
            {
                hooks[i]?.OnAfterTakeFromPool();
            }
        }

        private static void NotifyReturn(GameObject instanceObject)
        {
            IPooledRuntimeObject2D[] hooks = instanceObject.GetComponentsInChildren<IPooledRuntimeObject2D>(true);
            for (int i = 0; i < hooks.Length; i++)
            {
                hooks[i]?.OnBeforeReturnToPool();
            }
        }
    }
}
