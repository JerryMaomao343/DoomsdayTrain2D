using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DefaultExecutionOrder(-2800)]
    [DisallowMultipleComponent]
    public sealed class UIRoot2D : MonoBehaviour
    {
        private static UIRoot2D instance;

        [SerializeField] private RectTransform screenLayer;
        [SerializeField] private RectTransform navigationLayer;
        [SerializeField] private RectTransform popupLayer;
        [SerializeField] private RectTransform overlayLayer;
        [SerializeField] private RectTransform worldHudLayer;

        public static UIRoot2D Instance
        {
            get
            {
                if (instance == null)
                {
                    RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
                    instance = refs != null ? refs.UIRoot : null;
                }

                return instance;
            }
        }

        public RectTransform ScreenLayer => screenLayer != null ? screenLayer : EnsureLayer(ref screenLayer, "ScreenLayer");
        public RectTransform NavigationLayer => navigationLayer != null ? navigationLayer : EnsureLayer(ref navigationLayer, "NavigationLayer");
        public RectTransform PopupLayer => popupLayer != null ? popupLayer : EnsureLayer(ref popupLayer, "PopupLayer");
        public RectTransform OverlayLayer => overlayLayer != null ? overlayLayer : EnsureLayer(ref overlayLayer, "OverlayLayer");
        public RectTransform WorldHudLayer => worldHudLayer != null ? worldHudLayer : EnsureLayer(ref worldHudLayer, "WorldHudLayer");

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
            }

            RuntimeSceneRefs2D.Register(this);
            EnsureLayers();
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            EnsureLayers();
        }

        public static UIRoot2D GetOrCreate(Canvas canvas = null)
        {
            if (Instance != null)
            {
                return instance;
            }

            if (canvas == null)
            {
                return null;
            }

            UIRoot2D root = canvas.GetComponentInChildren<UIRoot2D>(true);
            if (root == null)
            {
                GameObject rootObject = new("UIRoot_Runtime");
                RectTransform rootRect = rootObject.AddComponent<RectTransform>();
                rootRect.SetParent(canvas.transform, false);
                StretchToParent(rootRect);
                root = rootObject.AddComponent<UIRoot2D>();
            }

            instance = root;
            root.EnsureLayers();
            return root;
        }

        public RectTransform GetLayer(UILayer2D layer)
        {
            EnsureLayers();
            return layer switch
            {
                UILayer2D.Screen => ScreenLayer,
                UILayer2D.Navigation => NavigationLayer,
                UILayer2D.Popup => PopupLayer,
                UILayer2D.Overlay => OverlayLayer,
                UILayer2D.WorldHud => WorldHudLayer,
                _ => ScreenLayer
            };
        }

        public void RefreshLayerOrder()
        {
            EnsureLayers();
        }

        private void EnsureLayers()
        {
            EnsureLayer(ref worldHudLayer, "WorldHudLayer");
            EnsureLayer(ref screenLayer, "ScreenLayer");
            EnsureLayer(ref navigationLayer, "NavigationLayer");
            EnsureLayer(ref popupLayer, "PopupLayer");
            EnsureLayer(ref overlayLayer, "OverlayLayer");

            worldHudLayer.SetAsFirstSibling();
            screenLayer.SetSiblingIndex(Mathf.Min(worldHudLayer.GetSiblingIndex() + 1, transform.childCount - 1));
            navigationLayer.SetSiblingIndex(Mathf.Min(screenLayer.GetSiblingIndex() + 1, transform.childCount - 1));
            popupLayer.SetSiblingIndex(Mathf.Min(navigationLayer.GetSiblingIndex() + 1, transform.childCount - 1));
            overlayLayer.SetAsLastSibling();
        }

        private RectTransform EnsureLayer(ref RectTransform layer, string layerName)
        {
            if (layer != null)
            {
                return layer;
            }

            Transform existing = transform.Find(layerName);
            if (existing != null)
            {
                layer = existing as RectTransform;
                if (layer != null)
                {
                    return layer;
                }
            }

            GameObject layerObject = new(layerName);
            layer = layerObject.AddComponent<RectTransform>();
            layer.SetParent(transform, false);
            StretchToParent(layer);

            CanvasGroup canvasGroup = layerObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            return layer;
        }

        private static void StretchToParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.localScale = Vector3.one;
        }
    }

    public enum UILayer2D
    {
        Screen,
        Navigation,
        Popup,
        Overlay,
        WorldHud
    }
}
