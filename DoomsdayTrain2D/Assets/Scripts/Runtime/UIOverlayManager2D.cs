using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIOverlayManager2D : MonoBehaviour
    {
        [SerializeField] private UIRoot2D uiRoot;
        [SerializeField] private UIRuntimePanelRegistry2D panelRegistry;

        private void Awake()
        {
            uiRoot ??= UIRoot2D.GetOrCreate(GetComponentInParent<Canvas>());
            panelRegistry ??= GetComponent<UIRuntimePanelRegistry2D>();
            if (panelRegistry == null)
            {
                panelRegistry = gameObject.AddComponent<UIRuntimePanelRegistry2D>();
            }

            panelRegistry.Configure(uiRoot);
        }

        public T SpawnOverlay<T>(T prefab, UILayer2D layer = UILayer2D.Overlay, bool asLastSibling = true) where T : Component
        {
            if (prefab == null)
            {
                return null;
            }

            EnsureRegistry();
            string key = $"overlay:{prefab.GetType().Name}:{prefab.name}";
            return panelRegistry != null
                ? panelRegistry.GetOrCreate(key, prefab, layer, $"{prefab.name}_Runtime", asLastSibling)
                : null;
        }

        public GameObject SpawnOverlay(GameObject prefab, UILayer2D layer = UILayer2D.Overlay, bool asLastSibling = true)
        {
            if (prefab == null)
            {
                return null;
            }

            EnsureRegistry();
            string key = $"overlay:{prefab.name}";
            return panelRegistry != null
                ? panelRegistry.GetOrCreate(key, prefab, layer, $"{prefab.name}_Runtime", asLastSibling)
                : null;
        }

        public RectTransform ResolveLayer(UILayer2D layer)
        {
            uiRoot ??= UIRoot2D.GetOrCreate(GetComponentInParent<Canvas>());
            uiRoot?.RefreshLayerOrder();
            return uiRoot != null ? uiRoot.GetLayer(layer) : null;
        }

        private void EnsureRegistry()
        {
            if (panelRegistry != null)
            {
                return;
            }

            panelRegistry = GetComponent<UIRuntimePanelRegistry2D>();
            if (panelRegistry == null)
            {
                panelRegistry = gameObject.AddComponent<UIRuntimePanelRegistry2D>();
            }

            panelRegistry.Configure(uiRoot);
        }
    }
}
