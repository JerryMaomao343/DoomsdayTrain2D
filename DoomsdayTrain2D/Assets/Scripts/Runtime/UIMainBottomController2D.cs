using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIMainBottomController2D : MonoBehaviour
    {
        public enum BottomPage
        {
            Warehouse,
            Character,
            Journey,
            Home,
            Map
        }

        [Serializable]
        private sealed class BottomItem
        {
            public BottomPage page;
            public Button button;
            public Graphic selectedBackground;
            [NonSerialized] public Tween tween;
        }

        [Header("Layout")]
        [SerializeField] private Vector2 pilotPanelOffset = Vector2.zero;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float panelOpenDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float panelCloseDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float mapFadeDuration = 0.18f;
        [SerializeField, Min(1f)] private float buttonBounceScale = 1.12f;
        [SerializeField, Min(0.01f)] private float buttonBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float buttonBounceDownDuration = 0.14f;

        [Header("Bottom Navigation")]
        [SerializeField] private BottomPage defaultPage = BottomPage.Journey;
        [SerializeField, Min(0.01f)] private float selectionFadeDuration = 0.16f;
        [SerializeField] private Ease selectionFadeEase = Ease.OutCubic;
        [SerializeField] private BottomItem[] bottomItems = Array.Empty<BottomItem>();

        [Header("Panel Prefabs")]
        [SerializeField] private MapPanelView2D mapPanelPrefab;

        public event Action<BottomPage> PageSelected;

        private UIMainBottomView2D view;
        private Canvas ownerCanvas;
        private TrainRuntimeController2D trainController;
        private PilotListPanelView2D runtimePilotPanelView;
        private ExpandableButtonPanel2D runtimePilotExpandablePanel;
        private MapPanelView2D runtimeMapPanelView;
        private CanvasGroup runtimeMapCanvasGroup;
        private Transform bottomBarRoot;
        private Tween pilotPanelTween;
        private Tween mapTween;
        private Tween pilotButtonTween;
        private Tween viewButtonTween;
        private bool pilotOpen;
        private bool mapOpen;
        private bool initialized;
        private bool subscribedToObservationState;
        private BottomPage currentPage;

        public BottomPage CurrentPage => currentPage;

        private void Reset()
        {
            AutoBindBottomItems();
        }

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            Initialize();
        }

        private void OnEnable()
        {
            if (initialized)
            {
                AutoBindBottomItems();
                SetSelectedPage(currentPage, animate: false, notify: false);
            }
        }

        private void OnValidate()
        {
            AutoBindBottomItems();
        }

        private void OnDestroy()
        {
            pilotPanelTween?.Kill();
            mapTween?.Kill();
            pilotButtonTween?.Kill();
            viewButtonTween?.Kill();
            KillBottomTweens();
            UnsubscribeObservationState();
            UnbindBottomItems();
        }

        public void SelectWarehouse()
        {
            SelectPage(BottomPage.Warehouse);
        }

        public void SelectCharacter()
        {
            SelectPage(BottomPage.Character);
        }

        public void SelectJourney()
        {
            SelectPage(BottomPage.Journey);
        }

        public void SelectHome()
        {
            SelectPage(BottomPage.Home);
        }

        public void SelectMap()
        {
            Initialize();
            HandleBottomItemClicked(BottomPage.Map);
        }

        public void SelectPage(BottomPage page)
        {
            Initialize();
            HandleBottomItemClicked(page);
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            view = GetComponent<UIMainBottomView2D>();
            ownerCanvas = GetComponentInParent<Canvas>();
            trainController = FindObjectOfType<TrainRuntimeController2D>(true);

            PrepareView();
            BindButtons();
            BindBottomItems();
            SubscribeObservationState();
            RefreshViewButtonVisualState();
            SetSelectedPage(defaultPage, animate: false, notify: true);

            initialized = true;
        }

        private void PrepareView()
        {
            if (view == null)
            {
                return;
            }

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
            SetCanvasGroupVisible(view.ViewButtonCanvasGroup, true);

            if (view.PilotExpandablePanel != null && runtimePilotExpandablePanel != view.PilotExpandablePanel)
            {
                view.PilotExpandablePanel.gameObject.SetActive(false);
            }

            if (view.MapCanvasGroup != null)
            {
                view.MapCanvasGroup.alpha = 0f;
                view.MapCanvasGroup.interactable = false;
                view.MapCanvasGroup.blocksRaycasts = false;
            }

            if (view.MapPanelView != null)
            {
                view.MapPanelView.gameObject.SetActive(false);
                view.MapPanelView.SetLocationsInteractable(false);
            }

            if (mapPanelPrefab == null)
            {
                mapPanelPrefab = view.MapPanelView;
            }

            if (view.BackdropButton != null)
            {
                view.BackdropButton.gameObject.SetActive(false);
            }
        }

        private void BindButtons()
        {
            if (view == null)
            {
                return;
            }

            RebindButton(view.PilotButton, HandlePilotButtonClicked);
            RebindButton(view.ViewButton, HandleViewButtonClicked);
            RebindButton(view.BackdropButton, HandleBackdropClicked);

            if (view.MapPanelView != null)
            {
                RebindButton(view.MapPanelView.CloseButton, HandleMapCloseClicked);
            }
        }

        private void BindBottomItems()
        {
            AutoBindBottomItems();
            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item?.button == null)
                {
                    continue;
                }

                BottomPage page = item.page;
                item.button.onClick.RemoveListener(() => HandleBottomItemClicked(page));
                item.button.onClick.AddListener(() => HandleBottomItemClicked(page));
            }
        }

        private void UnbindBottomItems()
        {
            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item?.button != null)
                {
                    item.button.onClick.RemoveAllListeners();
                }
            }
        }

        private void SubscribeObservationState()
        {
            if (subscribedToObservationState || trainController == null)
            {
                return;
            }

            trainController.ObservationStateChanged += HandleObservationStateChanged;
            subscribedToObservationState = true;
        }

        private void UnsubscribeObservationState()
        {
            if (!subscribedToObservationState || trainController == null)
            {
                return;
            }

            trainController.ObservationStateChanged -= HandleObservationStateChanged;
            subscribedToObservationState = false;
        }

        private void HandleObservationStateChanged(bool _)
        {
            RefreshViewButtonVisualState();
        }

        private void HandleBottomItemClicked(BottomPage page)
        {
            RuntimeAudioSystem2D.PlayUiClick();
            if (page == BottomPage.Map)
            {
                SetSelectedPage(page, animate: true, notify: true);
                HandleMapClicked();
                return;
            }

            CloseMapPanel(instant: true);
            SetSelectedPage(page, animate: true, notify: true);
        }

        private void HandlePilotButtonClicked()
        {
            PlayButtonBounce(view?.PilotButton, ref pilotButtonTween, TogglePilotPanel);
        }

        private void HandleViewButtonClicked()
        {
            PlayButtonBounce(view?.ViewButton, ref viewButtonTween, () =>
            {
                ClosePilotPanel(instant: true);
                CloseMapPanel(instant: true);
                trainController?.ToggleObservation();
                RefreshViewButtonVisualState();
            });
        }

        private void HandleBackdropClicked()
        {
            if (mapOpen)
            {
                CloseMapPanel(instant: false);
                return;
            }

            if (pilotOpen)
            {
                ClosePilotPanel(instant: false);
            }
        }

        private void HandleBrakeClicked()
        {
            trainController?.Brake();
        }

        private void HandleContinueClicked()
        {
            trainController?.Resume();
        }

        private void HandleMapClicked()
        {
            ClosePilotPanel(instant: true);
            trainController?.ExitObservation();
            OpenMapPanel();
        }

        private void HandleMapCloseClicked()
        {
            CloseMapPanel(instant: false);
        }

        private void TogglePilotPanel()
        {
            if (pilotOpen)
            {
                ClosePilotPanel(instant: false);
            }
            else
            {
                OpenPilotPanel();
            }
        }

        private void OpenPilotPanel()
        {
            EnsurePilotPanelInstance();
            if (runtimePilotExpandablePanel == null || view?.PilotButton == null)
            {
                return;
            }

            CloseMapPanel(instant: true);
            trainController?.ExitObservation();

            pilotPanelTween?.Kill();
            runtimePilotExpandablePanel.gameObject.SetActive(true);
            pilotPanelTween = runtimePilotExpandablePanel.OpenFrom(
                view.PilotButton.transform as RectTransform,
                ownerCanvas,
                pilotPanelOffset,
                panelOpenDuration,
                GetSourcePilotPanelWidth());

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, false);
            SetBackdropVisible(true);
            pilotOpen = true;
            RefreshViewButtonVisualState();
        }

        private void ClosePilotPanel(bool instant)
        {
            if (runtimePilotExpandablePanel == null)
            {
                pilotOpen = false;
                SetBackdropVisible(mapOpen);
                return;
            }

            pilotPanelTween?.Kill();
            pilotPanelTween = runtimePilotExpandablePanel.Close(instant, panelCloseDuration, () =>
            {
                SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
                DestroyRuntimePilotPanel();
            });

            if (instant)
            {
                SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
                DestroyRuntimePilotPanel();
            }

            pilotOpen = false;
            SetBackdropVisible(mapOpen);
        }

        private void OpenMapPanel()
        {
            EnsureMapPanelInstance();
            if (runtimeMapPanelView == null || runtimeMapCanvasGroup == null)
            {
                return;
            }

            mapTween?.Kill();
            runtimeMapPanelView.gameObject.SetActive(true);
            runtimeMapCanvasGroup.alpha = 0f;
            runtimeMapCanvasGroup.interactable = true;
            runtimeMapCanvasGroup.blocksRaycasts = true;
            SetRootButtonsVisible(false);
            SetBackdropVisible(true);

            mapTween = DOTween.To(
                    () => runtimeMapCanvasGroup.alpha,
                    value => runtimeMapCanvasGroup.alpha = value,
                    1f,
                    mapFadeDuration)
                .SetEase(Ease.OutCubic);

            mapOpen = true;
        }

        private void CloseMapPanel(bool instant)
        {
            if (runtimeMapPanelView == null || runtimeMapCanvasGroup == null)
            {
                mapOpen = false;
                SetRootButtonsVisible(true);
                SetBackdropVisible(pilotOpen);
                return;
            }

            mapTween?.Kill();
            if (instant)
            {
                runtimeMapCanvasGroup.alpha = 0f;
                runtimeMapCanvasGroup.interactable = false;
                runtimeMapCanvasGroup.blocksRaycasts = false;
                runtimeMapPanelView.gameObject.SetActive(false);
                SetRootButtonsVisible(true);
                mapOpen = false;
                SetBackdropVisible(pilotOpen);
                return;
            }

            mapTween = DOTween.To(
                    () => runtimeMapCanvasGroup.alpha,
                    value => runtimeMapCanvasGroup.alpha = value,
                    0f,
                    mapFadeDuration)
                .SetEase(Ease.InCubic)
                .OnComplete(() =>
                {
                    if (runtimeMapCanvasGroup == null || runtimeMapPanelView == null)
                    {
                        return;
                    }

                    runtimeMapCanvasGroup.interactable = false;
                    runtimeMapCanvasGroup.blocksRaycasts = false;
                    runtimeMapPanelView.gameObject.SetActive(false);
                    SetRootButtonsVisible(true);
                    SetBackdropVisible(pilotOpen);
                });

            mapOpen = false;
        }

        private void SetSelectedPage(BottomPage page, bool animate, bool notify)
        {
            currentPage = page;

            for (int i = 0; i < bottomItems.Length; i++)
            {
                BottomItem item = bottomItems[i];
                if (item == null)
                {
                    continue;
                }

                SetItemSelected(item, item.page == currentPage, animate);
            }

            if (notify)
            {
                PageSelected?.Invoke(currentPage);
            }
        }

        private void SetItemSelected(BottomItem item, bool selected, bool animate)
        {
            if (item.selectedBackground == null)
            {
                return;
            }

            item.tween?.Kill();
            float targetAlpha = selected ? 1f : 0f;
            if (!animate || !Application.isPlaying)
            {
                SetGraphicAlpha(item.selectedBackground, targetAlpha);
                return;
            }

            Graphic selectedBackground = item.selectedBackground;
            item.tween = DOTween
                .To(
                    () => selectedBackground.color.a,
                    value => SetGraphicAlpha(selectedBackground, value),
                    targetAlpha,
                    selectionFadeDuration)
                .SetEase(selectionFadeEase);
        }

        private void RefreshViewButtonVisualState()
        {
            if (view == null)
            {
                return;
            }

            bool isObserving = trainController != null && trainController.IsObserving;
            if (view.ViewButtonIcon != null)
            {
                Sprite sprite = isObserving && view.OverviewViewIcon != null
                    ? view.OverviewViewIcon
                    : view.DefaultViewIcon;
                if (sprite != null)
                {
                    view.ViewButtonIcon.sprite = sprite;
                }
            }

            if (view.ViewButtonText != null)
            {
                view.ViewButtonText.text = isObserving ? view.OverviewLabel : view.ObserveLabel;
            }
        }

        private void EnsurePilotPanelInstance()
        {
            if (runtimePilotPanelView != null && runtimePilotExpandablePanel != null)
            {
                return;
            }

            PilotListPanelView2D sourcePanel = view != null && view.PilotPanelPrefab != null
                ? view.PilotPanelPrefab
                : view?.PilotPanelView;

            if (sourcePanel == null)
            {
                runtimePilotPanelView = null;
                runtimePilotExpandablePanel = null;
                return;
            }

            RectTransform host = view.PanelHost != null ? view.PanelHost : transform as RectTransform;
            runtimePilotPanelView = Instantiate(sourcePanel, host);
            runtimePilotPanelView.name = "UIPilotListPanel_Runtime";

            runtimePilotExpandablePanel = runtimePilotPanelView.GetComponent<ExpandableButtonPanel2D>();
            runtimePilotPanelView.gameObject.SetActive(false);
            if (view.PilotPanelView != null)
            {
                view.PilotPanelView.gameObject.SetActive(false);
            }

            RebindButton(runtimePilotPanelView.BrakeButton, HandleBrakeClicked);
            RebindButton(runtimePilotPanelView.ContinueButton, HandleContinueClicked);
            RebindButton(runtimePilotPanelView.MapButton, HandleMapClicked);
        }

        private void EnsureMapPanelInstance()
        {
            if (runtimeMapPanelView != null && runtimeMapCanvasGroup != null)
            {
                return;
            }

            MapPanelView2D sourcePanel = mapPanelPrefab != null
                ? mapPanelPrefab
                : view?.MapPanelView;

            if (sourcePanel == null)
            {
                runtimeMapPanelView = null;
                runtimeMapCanvasGroup = null;
                return;
            }

            RectTransform host = ResolveMapPanelHost();
            runtimeMapPanelView = Instantiate(sourcePanel, host);
            runtimeMapPanelView.name = "UIMapPanel_Runtime";
            PlaceMapPanelBelowBottomBar();
            runtimeMapCanvasGroup = runtimeMapPanelView.GetComponent<CanvasGroup>();
            if (runtimeMapCanvasGroup == null)
            {
                runtimeMapCanvasGroup = runtimeMapPanelView.gameObject.AddComponent<CanvasGroup>();
            }

            runtimeMapPanelView.gameObject.SetActive(false);
            runtimeMapCanvasGroup.alpha = 0f;
            runtimeMapCanvasGroup.interactable = false;
            runtimeMapCanvasGroup.blocksRaycasts = false;
            runtimeMapPanelView.SetLocationsInteractable(false);
            if (runtimeMapPanelView.CloseButton != null)
            {
                RebindButton(runtimeMapPanelView.CloseButton, HandleMapCloseClicked);
            }
        }

        private void DestroyRuntimePilotPanel()
        {
            if (runtimePilotPanelView != null)
            {
                Destroy(runtimePilotPanelView.gameObject);
            }

            runtimePilotPanelView = null;
            runtimePilotExpandablePanel = null;
        }

        private float GetSourcePilotPanelWidth()
        {
            RectTransform sourceRect = null;
            if (view?.PilotPanelPrefab != null)
            {
                sourceRect = view.PilotPanelPrefab.transform as RectTransform;
            }
            else if (view?.PilotPanelView != null)
            {
                sourceRect = view.PilotPanelView.transform as RectTransform;
            }

            if (sourceRect == null)
            {
                return -1f;
            }

            return sourceRect.rect.width > 0f ? sourceRect.rect.width : sourceRect.sizeDelta.x;
        }

        private void SetRootButtonsVisible(bool visible)
        {
            if (view == null)
            {
                return;
            }

            SetCanvasGroupVisible(view.PilotButtonCanvasGroup, visible && !pilotOpen);
            SetCanvasGroupVisible(view.ViewButtonCanvasGroup, visible);
        }

        private void SetBackdropVisible(bool visible)
        {
            if (view?.BackdropButton == null)
            {
                return;
            }

            view.BackdropButton.gameObject.SetActive(visible);
            if (visible)
            {
                view.BackdropButton.transform.SetAsFirstSibling();
            }
        }

        private void PlayButtonBounce(Button button, ref Tween tween, UnityAction onPeak)
        {
            RuntimeAudioSystem2D.PlayUiClick();
            if (button == null)
            {
                onPeak?.Invoke();
                return;
            }

            RectTransform rectTransform = button.transform as RectTransform;
            if (rectTransform == null)
            {
                onPeak?.Invoke();
                return;
            }

            tween?.Kill();
            rectTransform.localScale = Vector3.one;
            tween = DOTween.Sequence()
                .Append(rectTransform.DOScale(buttonBounceScale, buttonBounceUpDuration).SetEase(Ease.OutBack))
                .AppendCallback(() => onPeak?.Invoke())
                .Append(rectTransform.DOScale(1f, buttonBounceDownDuration).SetEase(Ease.OutCubic));
        }

        private void AutoBindBottomItems()
        {
            Transform bottomBar = ResolveBottomBarRoot();
            if (bottomBar == null)
            {
                return;
            }

            bottomItems = new[]
            {
                CreateBottomItem(bottomBar, BottomPage.Warehouse, "BottomItemBtn_Warehouse"),
                CreateBottomItem(bottomBar, BottomPage.Character, "BottomItemBtn_Character"),
                CreateBottomItem(bottomBar, BottomPage.Journey, "BottomItemBtn_Journey"),
                CreateBottomItem(bottomBar, BottomPage.Home, "BottomItemBtn_Home"),
                CreateBottomItem(bottomBar, BottomPage.Map, "BottomItemBtn_Map")
            };
        }

        private BottomItem CreateBottomItem(Transform bottomBar, BottomPage page, string childName)
        {
            Transform child = bottomBar.Find(childName);
            if (child == null)
            {
                return new BottomItem { page = page };
            }

            return new BottomItem
            {
                page = page,
                button = child.GetComponent<Button>(),
                selectedBackground = ResolveSelectionGraphic(child)
            };
        }

        private static Graphic ResolveSelectionGraphic(Transform itemRoot)
        {
            Transform selectionTransform = itemRoot.Find("SelectedBackground");
            if (selectionTransform != null && selectionTransform.TryGetComponent(out Graphic selectionGraphic))
            {
                return selectionGraphic;
            }

            return itemRoot.GetComponent<Graphic>();
        }

        private void KillBottomTweens()
        {
            for (int i = 0; i < bottomItems.Length; i++)
            {
                bottomItems[i]?.tween?.Kill();
            }
        }

        private Transform ResolveBottomBarRoot()
        {
            if (bottomBarRoot != null)
            {
                return bottomBarRoot;
            }

            bottomBarRoot = transform.Find("UIBottomBar");
            if (bottomBarRoot != null)
            {
                return bottomBarRoot;
            }

            if (transform.parent != null)
            {
                bottomBarRoot = transform.parent.Find("UIBottomBar");
            }

            return bottomBarRoot;
        }

        private RectTransform ResolveMapPanelHost()
        {
            RectTransform parentRect = transform.parent as RectTransform;
            if (parentRect != null)
            {
                return parentRect;
            }

            if (view != null && view.PanelHost != null)
            {
                return view.PanelHost;
            }

            return transform as RectTransform;
        }

        private void PlaceMapPanelBelowBottomBar()
        {
            if (runtimeMapPanelView == null)
            {
                return;
            }

            Transform mapTransform = runtimeMapPanelView.transform;
            Transform bottomBar = ResolveBottomBarRoot();
            if (bottomBar != null && bottomBar.parent == mapTransform.parent)
            {
                mapTransform.SetSiblingIndex(bottomBar.GetSiblingIndex());
                return;
            }

            mapTransform.SetAsLastSibling();
        }

        private static void SetCanvasGroupVisible(CanvasGroup canvasGroup, bool visible)
        {
            if (canvasGroup == null)
            {
                return;
            }

            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        private static void SetGraphicAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private static void RebindButton(Button button, UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }
    }
}
