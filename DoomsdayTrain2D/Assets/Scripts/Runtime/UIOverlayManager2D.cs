using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIOverlayManager2D : MonoBehaviour
    {
        [SerializeField] private UIRoot2D uiRoot;

        private void Awake()
        {
            uiRoot ??= UIRoot2D.GetOrCreate(GetComponentInParent<Canvas>());
        }

        public T SpawnOverlay<T>(T prefab, UILayer2D layer = UILayer2D.Overlay, bool asLastSibling = true) where T : Component
        {
            if (prefab == null)
            {
                return null;
            }

            RectTransform parent = ResolveLayer(layer);
            T instance = Instantiate(prefab, parent != null ? parent : transform);
            if (asLastSibling)
            {
                instance.transform.SetAsLastSibling();
            }

            return instance;
        }

        public GameObject SpawnOverlay(GameObject prefab, UILayer2D layer = UILayer2D.Overlay, bool asLastSibling = true)
        {
            if (prefab == null)
            {
                return null;
            }

            RectTransform parent = ResolveLayer(layer);
            GameObject instance = Instantiate(prefab, parent != null ? parent : transform);
            if (asLastSibling)
            {
                instance.transform.SetAsLastSibling();
            }

            return instance;
        }

        public RectTransform ResolveLayer(UILayer2D layer)
        {
            uiRoot ??= UIRoot2D.GetOrCreate(GetComponentInParent<Canvas>());
            uiRoot?.RefreshLayerOrder();
            return uiRoot != null ? uiRoot.GetLayer(layer) : null;
        }
    }
}
