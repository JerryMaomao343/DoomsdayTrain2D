using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIOverlayPresenter2D : MonoBehaviour
    {
        [SerializeField] private UIInformationBanner2D informationBannerPrefab;
        [SerializeField] private UILocationConfirmPanel2D locationConfirmPanelPrefab;
        [SerializeField] private UILayer2D informationBannerLayer = UILayer2D.Overlay;
        [SerializeField] private UILayer2D locationConfirmLayer = UILayer2D.Popup;

        private Canvas ownerCanvas;
        private UIRoot2D uiRoot;
        private UIOverlayManager2D overlayManager;
        private UIInformationBanner2D informationBanner;
        private UILocationConfirmPanel2D locationConfirmPanel;

        public UIInformationBanner2D InformationBanner => EnsureInformationBanner();
        public UILocationConfirmPanel2D LocationConfirmPanel => EnsureLocationConfirmPanel();

        public void Configure(
            UIInformationBanner2D bannerPrefab,
            UILocationConfirmPanel2D confirmPanelPrefab,
            Canvas canvas,
            UIRoot2D root,
            UIOverlayManager2D manager)
        {
            informationBannerPrefab = bannerPrefab;
            locationConfirmPanelPrefab = confirmPanelPrefab;
            ownerCanvas = canvas;
            uiRoot = root;
            overlayManager = manager;
            EnsureManager();
        }

        public void EnsureAll()
        {
            EnsureInformationBanner();
            EnsureLocationConfirmPanel();
        }

        public void HideLocationConfirm()
        {
            if (locationConfirmPanel != null)
            {
                locationConfirmPanel.Hide();
            }
        }

        private UIInformationBanner2D EnsureInformationBanner()
        {
            if (informationBanner != null)
            {
                return informationBanner;
            }

            informationBanner = FindExistingInLayer<UIInformationBanner2D>(informationBannerLayer);
            if (informationBanner != null)
            {
                return informationBanner;
            }

            EnsureManager();
            if (overlayManager == null || informationBannerPrefab == null)
            {
                return null;
            }

            informationBanner = overlayManager.SpawnOverlay(informationBannerPrefab, informationBannerLayer);
            if (informationBanner != null)
            {
                informationBanner.name = "UIInformationBanner_Runtime";
            }

            return informationBanner;
        }

        private UILocationConfirmPanel2D EnsureLocationConfirmPanel()
        {
            if (locationConfirmPanel != null)
            {
                return locationConfirmPanel;
            }

            locationConfirmPanel = FindExistingInLayer<UILocationConfirmPanel2D>(locationConfirmLayer);
            if (locationConfirmPanel != null)
            {
                return locationConfirmPanel;
            }

            EnsureManager();
            if (overlayManager == null || locationConfirmPanelPrefab == null)
            {
                return null;
            }

            locationConfirmPanel = overlayManager.SpawnOverlay(locationConfirmPanelPrefab, locationConfirmLayer);
            if (locationConfirmPanel != null)
            {
                locationConfirmPanel.name = "UILocationConfirmPanel_Runtime";
                locationConfirmPanel.gameObject.SetActive(false);
            }

            return locationConfirmPanel;
        }

        private T FindExistingInLayer<T>(UILayer2D layer) where T : Component
        {
            EnsureManager();
            RectTransform layerRoot = overlayManager != null ? overlayManager.ResolveLayer(layer) : null;
            return layerRoot != null ? layerRoot.GetComponentInChildren<T>(true) : null;
        }

        private void EnsureManager()
        {
            if (overlayManager != null)
            {
                return;
            }

            uiRoot ??= UIRoot2D.GetOrCreate(ownerCanvas);
            if (uiRoot == null)
            {
                return;
            }

            overlayManager = uiRoot.GetComponent<UIOverlayManager2D>();
            if (overlayManager == null)
            {
                overlayManager = uiRoot.gameObject.AddComponent<UIOverlayManager2D>();
            }
        }
    }
}
