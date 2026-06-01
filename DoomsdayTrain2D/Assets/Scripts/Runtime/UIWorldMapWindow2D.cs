using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIWorldMapWindow2D : MonoBehaviour
    {
        [SerializeField] private WorldMapPanel2D panelPrefab;
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.18f;
        [SerializeField] private Ease openEase = Ease.OutCubic;
        [SerializeField] private Ease closeEase = Ease.InCubic;

        private WorldMapPanel2D panel;
        private CanvasGroup canvasGroup;
        private UIOverlayPresenter2D overlayPresenter;
        private UIRuntimePanelRegistry2D panelRegistry;
        private Tween tween;

        public bool IsOpen { get; private set; }
        public WorldMapPanel2D Panel => panel;

        private void OnDestroy()
        {
            tween?.Kill();
        }

        public void SetPrefab(WorldMapPanel2D prefab)
        {
            panelPrefab = prefab;
        }

        public void SetFadeDuration(float duration)
        {
            fadeDuration = Mathf.Max(0.01f, duration);
        }

        public void SetOverlayPresenter(UIOverlayPresenter2D presenter)
        {
            overlayPresenter = presenter;
        }

        public void SetPanelRegistry(UIRuntimePanelRegistry2D registry)
        {
            panelRegistry = registry;
        }

        public void Open(
            RectTransform host,
            GroundChunkContentController2D groundController,
            TrainRuntimeController2D trainController)
        {
            EnsurePanel(host);
            if (panel == null || canvasGroup == null)
            {
                return;
            }

            ConfigurePanel(groundController, trainController);
            panel.gameObject.SetActive(true);
            panel.Refresh();

            tween?.Kill();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
            tween = UITransitionUtility2D
                .FadeCanvasGroup(canvasGroup, true, fadeDuration, openEase)
                .OnKill(() => tween = null);
            IsOpen = true;
        }

        public void Close(bool instant)
        {
            if (panel == null || canvasGroup == null)
            {
                IsOpen = false;
                return;
            }

            tween?.Kill();
            if (instant)
            {
                UITransitionUtility2D.SetCanvasGroupVisible(canvasGroup, false);
                panel.gameObject.SetActive(false);
                IsOpen = false;
                return;
            }

            tween = UITransitionUtility2D
                .FadeCanvasGroup(canvasGroup, false, fadeDuration, closeEase)
                .OnComplete(() =>
                {
                    if (panel != null)
                    {
                        panel.gameObject.SetActive(false);
                    }
                })
                .OnKill(() => tween = null);
            IsOpen = false;
        }

        public void Refresh(
            GroundChunkContentController2D groundController,
            TrainRuntimeController2D trainController)
        {
            if (panel == null)
            {
                return;
            }

            ConfigurePanel(groundController, trainController);
            panel.Refresh();
        }

        private void EnsurePanel(RectTransform host)
        {
            if (panel != null && canvasGroup != null)
            {
                return;
            }

            WorldMapPanel2D sourcePanel = panelPrefab;
            if (sourcePanel == null || host == null)
            {
                panel = null;
                canvasGroup = null;
                return;
            }

            panel = panelRegistry != null
                ? panelRegistry.GetOrCreate("window:world-map", sourcePanel, UILayer2D.Screen, "UIWorldMapPanel_Runtime")
                : Instantiate(sourcePanel, host);

            if (panel == null)
            {
                canvasGroup = null;
                return;
            }

            if (panelRegistry == null)
            {
                panel.name = "UIWorldMapPanel_Runtime";
            }

            canvasGroup = panel.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }

            panel.gameObject.SetActive(false);
            UITransitionUtility2D.SetCanvasGroupVisible(canvasGroup, false);
        }

        private void ConfigurePanel(
            GroundChunkContentController2D groundController,
            TrainRuntimeController2D trainController)
        {
            if (panel == null)
            {
                return;
            }

            panel.SetTravelController(groundController);
            panel.SetTrainController(trainController);
            panel.SetInformationBanner(overlayPresenter != null ? overlayPresenter.InformationBanner : null);
            panel.SetLocationConfirmPanel(overlayPresenter != null ? overlayPresenter.LocationConfirmPanel : null);
        }

    }
}
