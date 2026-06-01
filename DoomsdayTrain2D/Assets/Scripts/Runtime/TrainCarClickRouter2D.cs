using UnityEngine;
using UnityEngine.EventSystems;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCarClickRouter2D : MonoBehaviour
    {
        [SerializeField] private UITrainContainer2D containerPrefab;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private LayerMask carMask = ~0;

        private UITrainContainer2D containerInstance;
        private UIRoot2D uiRoot;
        private UIRuntimePanelRegistry2D registry;

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
        }

        private void Update()
        {
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null) return;

            Vector3 world = worldCamera.ScreenToWorldPoint(Input.mousePosition);
            Vector2 point = new(world.x, world.y);
            Collider2D hit = Physics2D.OverlapPoint(point, carMask);
            if (hit == null) return;

            TrainCarStorage2D storage = hit.GetComponentInParent<TrainCarStorage2D>();
            if (storage == null) return;

            OpenContainerFor(storage);
        }

        private void OpenContainerFor(TrainCarStorage2D storage)
        {
            if (containerPrefab == null)
            {
                Debug.LogWarning("[TrainCarClickRouter2D] containerPrefab not assigned.");
                return;
            }

            if (containerInstance == null)
            {
                EnsureUiRefs();
                containerInstance = registry != null
                    ? registry.GetOrCreate("window:train-container", containerPrefab, UILayer2D.Screen, "UITrainContainer_Runtime")
                    : Instantiate(containerPrefab, ResolveHost());
                if (containerInstance == null) return;
            }

            containerInstance.Open();
        }

        private void EnsureUiRefs()
        {
            if (uiRoot == null) uiRoot = UIRoot2D.GetOrCreate();
            if (uiRoot == null) return;
            registry = uiRoot.GetComponent<UIRuntimePanelRegistry2D>();
            if (registry == null) registry = uiRoot.gameObject.AddComponent<UIRuntimePanelRegistry2D>();
            registry.Configure(uiRoot);
        }

        private RectTransform ResolveHost()
        {
            return uiRoot != null ? uiRoot.ScreenLayer : transform as RectTransform;
        }
    }
}
