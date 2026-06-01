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

        [Header("Panel Prefabs")]
        [SerializeField] private WorldMapPanel2D worldMapPanelPrefab;
        [SerializeField] private UIMapPanel2D tableMapPanelPrefab;
        [SerializeField] private UIInformationBanner2D informationBannerPrefab;
        [SerializeField] private UILocationConfirmPanel2D locationConfirmPanelPrefab;
        [SerializeField] private GameObject stationButtonPrefab;
        [SerializeField] private GameObject stationPanelPrefab;
        [Header("Travel")]
        [SerializeField] private GroundChunkContentController2D groundContentController;

        public event Action<BottomPage> PageSelected;

        private UIMainBottomView2D view;
        private Canvas ownerCanvas;
        private UIRoot2D uiRoot;
        private UIOverlayManager2D overlayManager;
        private UIOverlayPresenter2D overlayPresenter;
        private UIRuntimePanelRegistry2D runtimePanelRegistry;
        private UIMainBottomChrome2D chrome;
        private UIWorldMapWindow2D mapWindow;
        private UIMapPanel2D tableMapPanel;
        private CanvasGroup tableMapCanvasGroup;
        private Tween tableMapTween;
        private UIBottomNavigation2D bottomNavigation;
        private UIPilotPanelLauncher2D pilotPanelLauncher;
        private UIStationDockController2D stationDock;
        private TrainRuntimeController2D trainController;
        private UITableBoardPanel2D tableBoardPanel;
        private Transform bottomBarRoot;
        private Tween pilotButtonTween;
        private Tween viewButtonTween;
        private bool pilotOpen;
        private bool mapOpen;
        private bool stationOpen;
        private bool initialized;
        private bool subscribedToObservationState;
        private bool subscribedToTravelState;
        private bool subscribedToTrainState;
        private bool subscribedToTileLanded;
        private BottomPage currentPage;

        public BottomPage CurrentPage => currentPage;

        private void Reset()
        {
        }

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            if (!initialized)
            {
                Initialize();
                return;
            }

            RefreshRuntimeBindings();
        }

        private void OnEnable()
        {
            if (initialized)
            {
                RefreshRuntimeBindings();
                BindBottomNavigation();
                SetSelectedPage(currentPage, animate: false, notify: false);
            }
        }

        private void OnValidate()
        {
        }

        private void OnDestroy()
        {
            pilotButtonTween?.Kill();
            viewButtonTween?.Kill();
            tableMapTween?.Kill();
            if (tableMapPanel != null)
            {
                tableMapPanel.Closed -= HandleTableMapClosed;
            }

            if (bottomNavigation != null)
            {
                bottomNavigation.PageClicked -= HandleBottomItemClicked;
                bottomNavigation.PageSelected -= RaisePageSelected;
                bottomNavigation.Dispose();
            }

            UnsubscribeObservationState();
            UnsubscribeTravelState();
            UnsubscribeTrainState();
            UnsubscribeTileLanded();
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
            uiRoot = UIRoot2D.GetOrCreate(ownerCanvas);
            EnsureUiManagers();
            ResolveRuntimeReferences();

            PrepareView();
            EnsureFeatureControllers();
            MoveBottomBarToNavigationLayer();
            BindButtons();
            BindBottomNavigation();
            SubscribeObservationState();
            SubscribeTravelState();
            SubscribeTrainState();
            SubscribeTileLanded();
            RefreshViewButtonVisualState();
            SetSelectedPage(defaultPage, animate: false, notify: true);
            HideStationUi(instant: true, destroyButton: true);

            initialized = true;
        }

        private void RefreshRuntimeBindings()
        {
            ResolveRuntimeReferences();
            SubscribeObservationState();
            SubscribeTravelState();
            SubscribeTrainState();
            SubscribeTileLanded();
            RefreshViewButtonVisualState();
        }

        private void PrepareView()
        {
            if (view == null)
            {
                return;
            }

            UITransitionUtility2D.SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
            UITransitionUtility2D.SetCanvasGroupVisible(view.ViewButtonCanvasGroup, true);

            if (view.PilotExpandablePanel != null)
            {
                view.PilotExpandablePanel.gameObject.SetActive(false);
            }

            if (view.MapCanvasGroup != null)
            {
                view.MapCanvasGroup.alpha = 0f;
                view.MapCanvasGroup.interactable = false;
                view.MapCanvasGroup.blocksRaycasts = false;
            }

            if (view.WorldMapPanelView != null)
            {
                view.WorldMapPanelView.gameObject.SetActive(false);
            }

            if (worldMapPanelPrefab == null)
            {
                worldMapPanelPrefab = view.WorldMapPanelView;
            }

            tableMapPanelPrefab ??= LoadOptionalComponentPrefab<UIMapPanel2D>("Assets/Prefab/UI/UIMapPanel.prefab");

            if (view.BackdropButton != null)
            {
                view.BackdropButton.gameObject.SetActive(false);
            }

            stationButtonPrefab ??= LoadOptionalPrefab("Assets/Prefab/UI/UIBtnBubble.prefab");
            stationPanelPrefab ??= LoadOptionalPrefab("Assets/Prefab/UI/UIStationPanel.prefab");
        }

        private void EnsureUiManagers()
        {
            if (uiRoot == null)
            {
                return;
            }

            overlayManager = uiRoot.GetComponent<UIOverlayManager2D>();
            if (overlayManager == null)
            {
                overlayManager = uiRoot.gameObject.AddComponent<UIOverlayManager2D>();
            }

            runtimePanelRegistry = uiRoot.GetComponent<UIRuntimePanelRegistry2D>();
            if (runtimePanelRegistry == null)
            {
                runtimePanelRegistry = uiRoot.gameObject.AddComponent<UIRuntimePanelRegistry2D>();
            }

            runtimePanelRegistry.Configure(uiRoot);
        }

        private void EnsureFeatureControllers()
        {
            overlayPresenter ??= uiRoot != null ? uiRoot.GetComponent<UIOverlayPresenter2D>() : null;
            if (overlayPresenter == null && uiRoot != null)
            {
                overlayPresenter = uiRoot.gameObject.AddComponent<UIOverlayPresenter2D>();
            }

            if (overlayPresenter != null)
            {
                overlayPresenter.Configure(
                    informationBannerPrefab,
                    locationConfirmPanelPrefab,
                    ownerCanvas,
                    uiRoot,
                    overlayManager);
                overlayPresenter.EnsureAll();
            }

            mapWindow ??= GetComponent<UIWorldMapWindow2D>();
            if (mapWindow == null)
            {
                mapWindow = gameObject.AddComponent<UIWorldMapWindow2D>();
            }

            mapWindow.SetPrefab(worldMapPanelPrefab != null ? worldMapPanelPrefab : view?.WorldMapPanelView);
            mapWindow.SetFadeDuration(mapFadeDuration);
            mapWindow.SetOverlayPresenter(overlayPresenter);
            mapWindow.SetPanelRegistry(runtimePanelRegistry);

            pilotPanelLauncher ??= GetComponent<UIPilotPanelLauncher2D>();
            if (pilotPanelLauncher == null)
            {
                pilotPanelLauncher = gameObject.AddComponent<UIPilotPanelLauncher2D>();
            }

            pilotPanelLauncher.Configure(
                view?.PilotPanelPrefab,
                view?.PilotPanelView,
                pilotPanelOffset,
                panelOpenDuration,
                panelCloseDuration,
                HandleMapClicked);
            pilotPanelLauncher.SetPanelRegistry(runtimePanelRegistry);

            stationDock ??= GetComponent<UIStationDockController2D>();
            if (stationDock == null)
            {
                stationDock = gameObject.AddComponent<UIStationDockController2D>();
            }

            stationDock.Configure(
                stationButtonPrefab,
                stationPanelPrefab,
                ResolveNavigationLayerHost(),
                HandleStationOpenChanged);

            chrome ??= GetComponent<UIMainBottomChrome2D>();
            if (chrome == null)
            {
                chrome = gameObject.AddComponent<UIMainBottomChrome2D>();
            }

            chrome.Configure(view, stationDock);
        }

        private void BindBottomNavigation()
        {
            bottomNavigation ??= GetComponent<UIBottomNavigation2D>();
            if (bottomNavigation == null)
            {
                bottomNavigation = gameObject.AddComponent<UIBottomNavigation2D>();
            }

            bottomNavigation.Configure(selectionFadeDuration, selectionFadeEase);
            bottomNavigation.PageClicked -= HandleBottomItemClicked;
            bottomNavigation.PageSelected -= RaisePageSelected;
            bottomNavigation.PageClicked += HandleBottomItemClicked;
            bottomNavigation.PageSelected += RaisePageSelected;
            bottomNavigation.Bind(ResolveBottomBarRoot());
        }

        private void BindButtons()
        {
            if (view == null)
            {
                return;
            }

            RebindButton(view.PilotButton, HandlePilotButtonClicked);
            RebindButton(view.ViewButton, HandleViewButtonClicked);
            RebindButton(view.MapButton, HandleMapClicked);
            RebindButton(view.BackdropButton, HandleBackdropClicked);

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

        private void SubscribeTravelState()
        {
            if (subscribedToTravelState || groundContentController == null)
            {
                return;
            }

            groundContentController.TravelStateChanged += HandleTravelStateChanged;
            subscribedToTravelState = true;
        }

        private void UnsubscribeTravelState()
        {
            if (!subscribedToTravelState || groundContentController == null)
            {
                return;
            }

            groundContentController.TravelStateChanged -= HandleTravelStateChanged;
            subscribedToTravelState = false;
        }

        private void SubscribeTrainState()
        {
            ResolveRuntimeReferences();
            if (subscribedToTrainState || trainController == null)
            {
                return;
            }

            trainController.TravelStarted += HandleTrainTravelStarted;
            trainController.DestinationArrivalCompleted += HandleDestinationArrivalCompleted;
            subscribedToTrainState = true;
        }

        private void UnsubscribeTrainState()
        {
            if (!subscribedToTrainState || trainController == null)
            {
                return;
            }

            trainController.TravelStarted -= HandleTrainTravelStarted;
            trainController.DestinationArrivalCompleted -= HandleDestinationArrivalCompleted;
            subscribedToTrainState = false;
        }

        private void SubscribeTileLanded()
        {
            tableBoardPanel ??= FindObjectOfType<UITableBoardPanel2D>(true);
            if (subscribedToTileLanded || tableBoardPanel == null)
            {
                return;
            }

            tableBoardPanel.TileLanded += HandleTileLanded;
            tableBoardPanel.LeverPulled += HandleLeverPulled;
            subscribedToTileLanded = true;
        }

        private void UnsubscribeTileLanded()
        {
            if (!subscribedToTileLanded || tableBoardPanel == null)
            {
                return;
            }

            tableBoardPanel.TileLanded -= HandleTileLanded;
            tableBoardPanel.LeverPulled -= HandleLeverPulled;
            subscribedToTileLanded = false;
        }

        private void HandleLeverPulled()
        {
            stationDock?.HideButtonAnimated();
            stationOpen = false;
            RefreshChromeState();
        }

        private void HandleTileLanded(int index, RectTransform _)
        {
            if (tableBoardPanel == null) return;
            MapCellDefinition definition = tableBoardPanel.GetCellDefinitionAt(index);
            StationType2D stationType = MapCellTypeToStationType(definition?.TypeKey);
            if (stationType == StationType2D.None)
            {
                HideStationUi(instant: true, destroyButton: false);
                return;
            }

            EnsureFeatureControllers();
            stationDock?.ShowButtonForType(stationType);
            stationOpen = stationDock != null && stationDock.IsOpen;
            RefreshChromeState();
        }

        // CSV "type" field → station bubble category.
        // Only camp/shelter spawn the bubble; wilderness and unknown types stay hidden.
        private static StationType2D MapCellTypeToStationType(string typeKey)
        {
            if (string.IsNullOrWhiteSpace(typeKey)) return StationType2D.None;
            return typeKey.Trim().ToLowerInvariant() switch
            {
                "camp" => StationType2D.Camp,
                "shelter" => StationType2D.City,
                _ => StationType2D.None
            };
        }

        private void HandleTravelStateChanged()
        {
            RefreshMapLocations();
        }

        private void HandleTrainTravelStarted()
        {
            HideStationUi(instant: true, destroyButton: true);
        }

        private void HandleDestinationArrivalCompleted()
        {
            if (!initialized)
            {
                Initialize();
            }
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

            if (stationOpen)
            {
                CloseStationPanel(instant: false);
                return;
            }

            if (pilotOpen)
            {
                ClosePilotPanel(instant: false);
            }
        }

        private void HandleMapClicked()
        {
            if (mapOpen)
            {
                CloseMapPanel(instant: false);
                return;
            }

            ClosePilotPanel(instant: true);
            CloseStationPanel(instant: true);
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
            EnsureFeatureControllers();
            if (pilotPanelLauncher == null || view?.PilotButton == null)
            {
                return;
            }

            CloseMapPanel(instant: true);
            trainController?.ExitObservation();
            CloseStationPanel(instant: true);

            pilotPanelLauncher.Open(
                view.PilotButton.transform as RectTransform,
                ownerCanvas,
                view.PanelHost != null ? view.PanelHost : transform as RectTransform);

            UITransitionUtility2D.SetCanvasGroupVisible(view.PilotButtonCanvasGroup, false);
            pilotOpen = true;
            RefreshChromeState();
            RefreshViewButtonVisualState();
        }

        private void ClosePilotPanel(bool instant)
        {
            if (pilotPanelLauncher == null || !pilotPanelLauncher.IsOpen)
            {
                pilotOpen = false;
                RefreshChromeState();
                return;
            }

            pilotPanelLauncher.Close(instant, () =>
            {
                UITransitionUtility2D.SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
            });

            if (instant)
            {
                UITransitionUtility2D.SetCanvasGroupVisible(view.PilotButtonCanvasGroup, true);
            }

            pilotOpen = false;
            RefreshChromeState();
        }

        private void CloseStationPanel(bool instant)
        {
            stationDock?.ClosePanel();
            stationOpen = false;
            RefreshChromeState();
        }

        private void HideStationUi(bool instant, bool destroyButton)
        {
            stationDock?.HideAll();
            stationOpen = false;
            RefreshChromeState();
        }

        private void HandleStationOpenChanged()
        {
            stationOpen = stationDock != null && stationDock.IsOpen;
            RefreshChromeState();
        }

        private void OpenMapPanel()
        {
            EnsureFeatureControllers();
            if (tableMapPanelPrefab != null)
            {
                EnsureTableMapPanel();
                if (tableMapPanel == null)
                {
                    return;
                }

                tableBoardPanel ??= FindObjectOfType<UITableBoardPanel2D>(true);
                tableMapPanel.Open(tableBoardPanel);
                mapOpen = true;
                RefreshChromeState();
                return;
            }

            if (mapWindow == null)
            {
                return;
            }

            mapWindow.Open(
                ResolveScreenLayerHost(),
                groundContentController,
                trainController);
            mapOpen = true;
            RefreshChromeState();
        }

        private void CloseMapPanel(bool instant)
        {
            if (tableMapPanel != null && tableMapPanel.IsOpen)
            {
                tableMapPanel.Close(instant);
                mapOpen = false;
                RefreshChromeState();
                return;
            }

            if (mapWindow == null || !mapWindow.IsOpen)
            {
                mapOpen = false;
                RefreshChromeState();
                return;
            }

            mapWindow.Close(instant);
            mapOpen = false;
            RefreshChromeState();
        }

        private void EnsureTableMapPanel()
        {
            if (tableMapPanel != null || tableMapPanelPrefab == null)
            {
                return;
            }

            tableMapPanel = runtimePanelRegistry != null
                ? runtimePanelRegistry.GetOrCreate("window:table-map", tableMapPanelPrefab, UILayer2D.Screen, "UIMapPanel_Runtime")
                : Instantiate(tableMapPanelPrefab, ResolveScreenLayerHost());

            if (tableMapPanel == null)
            {
                return;
            }

            tableMapPanel.Closed -= HandleTableMapClosed;
            tableMapPanel.Closed += HandleTableMapClosed;

            tableMapCanvasGroup = tableMapPanel.GetComponent<CanvasGroup>();
            if (tableMapCanvasGroup == null)
            {
                tableMapCanvasGroup = tableMapPanel.gameObject.AddComponent<CanvasGroup>();
            }

            tableMapPanel.gameObject.SetActive(false);
            UITransitionUtility2D.SetCanvasGroupVisible(tableMapCanvasGroup, false);
        }

        private void HandleTableMapClosed()
        {
            mapOpen = false;
            RefreshChromeState();
        }

        private void SetSelectedPage(BottomPage page, bool animate, bool notify)
        {
            currentPage = page;
            bottomNavigation?.SetSelectedPage(page, animate, notify);
        }

        private void RaisePageSelected(BottomPage page)
        {
            PageSelected?.Invoke(page);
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

        private void RefreshMapLocations()
        {
            if (mapWindow == null || mapWindow.Panel == null)
            {
                return;
            }

            ResolveRuntimeReferences();
            if (!subscribedToTravelState)
            {
                SubscribeTravelState();
            }

            mapWindow.Refresh(
                groundContentController,
                trainController);
        }

        private void ResolveRuntimeReferences()
        {
            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            if (sceneRefs == null)
            {
                return;
            }

            trainController ??= sceneRefs.TrainController;
            groundContentController ??= sceneRefs.GroundContentController;
            uiRoot ??= sceneRefs.UIRoot;
        }

        private void RefreshChromeState()
        {
            chrome?.SetRootButtonsVisible(!mapOpen, pilotOpen);
            chrome?.SetBackdropVisible(mapOpen || pilotOpen || stationOpen);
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

        private Transform ResolveBottomBarRoot()
        {
            if (bottomBarRoot != null)
            {
                return bottomBarRoot;
            }

            if (uiRoot != null && uiRoot.NavigationLayer != null)
            {
                bottomBarRoot = uiRoot.NavigationLayer.Find("UIBottomBar");
                if (bottomBarRoot != null)
                {
                    return bottomBarRoot;
                }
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

        private void MoveBottomBarToNavigationLayer()
        {
            if (uiRoot == null)
            {
                return;
            }

            Transform bottomBar = ResolveBottomBarRoot();
            RectTransform navigationLayer = uiRoot.NavigationLayer;
            if (bottomBar != null && navigationLayer != null && bottomBar.parent != navigationLayer)
            {
                bottomBar.SetParent(navigationLayer, false);
                bottomBar.SetAsLastSibling();
            }
        }

        private RectTransform ResolveScreenLayerHost()
        {
            if (uiRoot != null)
            {
                return uiRoot.ScreenLayer;
            }

            return ResolveMapPanelHost();
        }

        private RectTransform ResolveNavigationLayerHost()
        {
            if (uiRoot != null)
            {
                return uiRoot.NavigationLayer;
            }

            return ResolveMapPanelHost();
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

        private static void RebindButton(Button button, UnityAction action)
        {
            if (button == null || action == null)
            {
                return;
            }

            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private static GameObject LoadOptionalPrefab(string assetPath)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
#else
            return null;
#endif
        }

        private static T LoadOptionalComponentPrefab<T>(string assetPath) where T : Component
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            return prefab != null ? prefab.GetComponent<T>() : null;
#else
            return null;
#endif
        }
    }
}
