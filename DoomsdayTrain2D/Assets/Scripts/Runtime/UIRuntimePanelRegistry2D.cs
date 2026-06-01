using System.Collections.Generic;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIRuntimePanelRegistry2D : MonoBehaviour
    {
        [SerializeField] private UIRoot2D uiRoot;

        private readonly Dictionary<string, GameObject> instancesByKey = new();

        private void Awake()
        {
            uiRoot ??= GetComponent<UIRoot2D>();
        }

        private void OnDestroy()
        {
            instancesByKey.Clear();
        }

        public void Configure(UIRoot2D root)
        {
            if (root != null)
            {
                uiRoot = root;
            }
        }

        public T GetOrCreate<T>(
            string key,
            T prefab,
            UILayer2D layer,
            string runtimeName = null,
            bool asLastSibling = true) where T : Component
        {
            if (prefab == null || string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            GameObject instanceObject = GetOrCreateInternal(key, prefab.gameObject, layer, runtimeName, asLastSibling);
            return instanceObject != null ? instanceObject.GetComponent<T>() : null;
        }

        public GameObject GetOrCreate(
            string key,
            GameObject prefab,
            UILayer2D layer,
            string runtimeName = null,
            bool asLastSibling = true)
        {
            if (prefab == null || string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            return GetOrCreateInternal(key, prefab, layer, runtimeName, asLastSibling);
        }

        public void Release(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || !instancesByKey.Remove(key, out GameObject instanceObject))
            {
                return;
            }

            if (instanceObject == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(instanceObject);
            }
            else
            {
                DestroyImmediate(instanceObject);
            }
        }

        public RectTransform ResolveLayer(UILayer2D layer)
        {
            EnsureRoot();
            uiRoot?.RefreshLayerOrder();
            return uiRoot != null ? uiRoot.GetLayer(layer) : null;
        }

        public void MoveToLayer(Transform target, UILayer2D layer, bool asLastSibling = true)
        {
            if (target == null)
            {
                return;
            }

            RectTransform layerRoot = ResolveLayer(layer);
            if (layerRoot != null && target.parent != layerRoot)
            {
                target.SetParent(layerRoot, false);
            }

            if (asLastSibling)
            {
                target.SetAsLastSibling();
            }
        }

        private GameObject GetOrCreateInternal(
            string key,
            GameObject prefab,
            UILayer2D layer,
            string runtimeName,
            bool asLastSibling)
        {
            if (instancesByKey.TryGetValue(key, out GameObject existingInstance) && existingInstance != null)
            {
                MoveToLayer(existingInstance.transform, layer, asLastSibling);
                return existingInstance;
            }

            RectTransform parent = ResolveLayer(layer);
            GameObject instanceObject = Instantiate(prefab, parent != null ? parent : transform);
            if (!string.IsNullOrWhiteSpace(runtimeName))
            {
                instanceObject.name = runtimeName;
            }

            MoveToLayer(instanceObject.transform, layer, asLastSibling);
            instancesByKey[key] = instanceObject;
            return instanceObject;
        }

        private void EnsureRoot()
        {
            if (uiRoot != null)
            {
                return;
            }

            uiRoot = GetComponent<UIRoot2D>();
            if (uiRoot != null)
            {
                return;
            }

            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            uiRoot = sceneRefs != null ? sceneRefs.UIRoot : null;
        }
    }
}
