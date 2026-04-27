using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Reflection;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIMainBottomController2D : MonoBehaviour
    {
        private const string PilotPanelPrefabPath = "Assets/Prefab/UI/UIPilotListPanel.prefab";
        private const string MapPanelPrefabPath = "Assets/Prefab/UI/UIMapPanel.prefab";
        private const string PilotPanelAnchorName = "ExtendCenterPoint";
        private const string ObserveLabel = "观察";
        private const string OverviewLabel = "总览";
        private const string DefaultViewIconPath = "Assets/Sprites/UI/Search.png";
        private const string OverviewIconPath = "Assets/Sprites/UI/Eye.png";

        [Header("Root Buttons")]
        [SerializeField] private Button pilotButton;
        [SerializeField] private Button viewButton;

        [Header("Panel Prefabs")]
        [SerializeField] private GameObject pilotPanelPrefab;
        [SerializeField] private GameObject mapPanelPrefab;

        [Header("Layout")]
        [SerializeField] private Vector2 pilotPanelOffset = Vector2.zero;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float panelOpenDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float panelCloseDuration = 0.16f;
        [SerializeField, Min(0.01f)] private float mapFadeDuration = 0.18f;
        [SerializeField, Min(1f)] private float buttonBounceScale = 1.12f;
        [SerializeField, Min(0.01f)] private float buttonBounceUpDuration = 0.08f;
        [SerializeField, Min(0.01f)] private float buttonBounceDownDuration = 0.14f;

        private RectTransform rootRect;
        private Canvas ownerCanvas;
        private TrainRuntimeController2D trainController;

        private RectTransform pilotPanelRoot;
        private RectTransform mapPanelRoot;
        private PilotListPanelView2D pilotPanelView;
        private MapPanelView2D mapPanelView;
        private RectTransform pilotPanelAnchor;
        private float pilotPanelCollapsedWidth;
        private float pilotPanelExpandedWidth;
        private float pilotPanelHeight;

        private GameObject backdrop;
        private CanvasGroup mapCanvasGroup;
        private CanvasGroup pilotButtonCanvasGroup;
        private CanvasGroup viewButtonCanvasGroup;
        private Image viewButtonIcon;
        private Component viewButtonText;
        private Sprite defaultViewIconSprite;
        private Sprite overviewViewIconSprite;
        private string defaultViewText = ObserveLabel;

        private Tween pilotTween;
        private Tween mapTween;
        private Tween pilotButtonTween;
        private Tween viewButtonTween;

        private bool pilotOpen;
        private bool mapOpen;
        private bool initialized;
        private bool subscribedToObservationState;

        private void Awake()
        {
            Initialize();
        }

        private void Start()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            pilotTween?.Kill();
            mapTween?.Kill();
            pilotButtonTween?.Kill();
            viewButtonTween?.Kill();
            UnsubscribeObservationState();
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            CacheReferences();
            EnsurePanelPrefabs();
            CreateBackdrop();
            InstantiatePanels();
            BindRootButtons();
            BindPanelButtons();
            CacheViewButtonVisuals();
            SubscribeObservationState();
            RefreshViewButtonVisualState();
            SetRootButtonsVisible(true);
            initialized = true;
        }

        private void CacheReferences()
        {
            rootRect = transform as RectTransform;
            ownerCanvas = GetComponentInParent<Canvas>();
            trainController = UnityEngine.Object.FindObjectOfType<TrainRuntimeController2D>(true);

            pilotButton = FindButton(pilotButton, "PilotBtn");
            viewButton = FindButton(viewButton, "ViewBtn");
            if (viewButton == null)
            {
                viewButton = FindButton(null, "TrainBtn");
            }

            pilotButtonCanvasGroup = EnsureCanvasGroup(pilotButton);
            viewButtonCanvasGroup = EnsureCanvasGroup(viewButton);
        }

        private void EnsurePanelPrefabs()
        {
#if UNITY_EDITOR
            if (pilotPanelPrefab == null)
            {
                pilotPanelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PilotPanelPrefabPath);
            }

            if (mapPanelPrefab == null)
            {
                mapPanelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPanelPrefabPath);
            }
#endif
        }

        private void CreateBackdrop()
        {
            if (backdrop != null)
            {
                return;
            }

            backdrop = new GameObject("PanelBackdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            backdrop.transform.SetParent(transform, false);

            RectTransform backdropRect = backdrop.GetComponent<RectTransform>();
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;
            backdropRect.SetAsFirstSibling();

            Image backdropImage = backdrop.GetComponent<Image>();
            backdropImage.color = Color.clear;
            backdropImage.raycastTarget = true;

            Button backdropButton = backdrop.GetComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            RebindButton(backdropButton, HandleBackdropClicked);

            backdrop.SetActive(false);
        }

        private void InstantiatePanels()
        {
            pilotPanelRoot = InstantiatePanel(pilotPanelRoot, pilotPanelPrefab, typeof(PilotListPanelView2D), out Component pilotViewComponent);
            pilotPanelView = pilotViewComponent as PilotListPanelView2D;

            mapPanelRoot = InstantiatePanel(mapPanelRoot, mapPanelPrefab, typeof(MapPanelView2D), out Component mapViewComponent);
            mapPanelView = mapViewComponent as MapPanelView2D;

            if (pilotPanelRoot != null)
            {
                pilotPanelRoot.anchorMin = new Vector2(0.5f, 0.5f);
                pilotPanelRoot.anchorMax = new Vector2(0.5f, 0.5f);
                ConfigurePilotPanelExpansion();
            }

            if (mapPanelRoot != null)
            {
                mapPanelRoot.anchorMin = Vector2.zero;
                mapPanelRoot.anchorMax = Vector2.one;
                mapPanelRoot.offsetMin = Vector2.zero;
                mapPanelRoot.offsetMax = Vector2.zero;
                mapPanelRoot.localScale = Vector3.one;
                mapCanvasGroup = mapPanelRoot.GetComponent<CanvasGroup>();
                if (mapCanvasGroup == null)
                {
                    mapCanvasGroup = mapPanelRoot.gameObject.AddComponent<CanvasGroup>();
                }

                mapCanvasGroup.alpha = 0f;
                mapCanvasGroup.interactable = false;
                mapCanvasGroup.blocksRaycasts = false;
                mapPanelView?.SetLocationsInteractable(false);
            }
        }

        private RectTransform InstantiatePanel(RectTransform existingRoot, GameObject prefab, System.Type viewType, out Component view)
        {
            view = null;
            if (existingRoot != null || prefab == null)
            {
                if (existingRoot != null)
                {
                    view = existingRoot.GetComponent(viewType);
                }

                return existingRoot;
            }

            GameObject sourcePrefab = ResolvePrefabSource(prefab);
            if (sourcePrefab == null)
            {
                return null;
            }

            UnityEngine.Object instanceObject = UnityEngine.Object.Instantiate((UnityEngine.Object)sourcePrefab);
            GameObject instance = instanceObject as GameObject;
            if (instance == null)
            {
                return null;
            }

            instance.transform.SetParent(transform, false);
            instance.name = sourcePrefab.name;
            instance.SetActive(false);

            RectTransform rectTransform = instance.GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                rectTransform.localScale = Vector3.one;
            }

            view = instance.GetComponent(viewType);
            if (view == null)
            {
                view = instance.AddComponent(viewType);
            }

            return rectTransform;
        }

        private GameObject ResolvePrefabSource(GameObject prefab)
        {
            if (prefab == null)
            {
                return null;
            }

#if UNITY_EDITOR
            string assetPath = AssetDatabase.GetAssetPath(prefab);
            if (!string.IsNullOrEmpty(assetPath))
            {
                GameObject loadedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (loadedPrefab != null)
                {
                    return loadedPrefab;
                }
            }
#endif

            return prefab;
        }

        private void BindRootButtons()
        {
            RebindButton(pilotButton, HandlePilotButtonClicked);
            RebindButton(viewButton, HandleViewButtonClicked);
        }

        private void CacheViewButtonVisuals()
        {
            if (viewButton == null)
            {
                return;
            }

            if (viewButtonIcon == null)
            {
                Transform iconTransform = FindChildRecursive(viewButton.transform, "Image");
                if (iconTransform != null)
                {
                    viewButtonIcon = iconTransform.GetComponent<Image>();
                }
            }

            if (viewButtonText == null)
            {
                Transform textTransform = FindChildRecursive(viewButton.transform, "Text (TMP)");
                if (textTransform != null)
                {
                    viewButtonText = FindTextComponent(textTransform);
                }
            }

            if (viewButtonIcon != null && defaultViewIconSprite == null)
            {
                defaultViewIconSprite = viewButtonIcon.sprite;
            }

            if (viewButtonText != null)
            {
                string currentText = GetTextValue(viewButtonText);
                if (!string.IsNullOrEmpty(currentText) && !string.Equals(currentText, OverviewLabel, System.StringComparison.Ordinal))
                {
                    defaultViewText = currentText;
                }
            }

#if UNITY_EDITOR
            if (overviewViewIconSprite == null)
            {
                overviewViewIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(OverviewIconPath);
            }

            if (defaultViewIconSprite == null)
            {
                defaultViewIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultViewIconPath);
            }
#endif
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

        private void HandleObservationStateChanged(bool isObserving)
        {
            RefreshViewButtonVisualState(isObserving);
        }

        private void RefreshViewButtonVisualState()
        {
            RefreshViewButtonVisualState(trainController != null && trainController.IsObserving);
        }

        private void RefreshViewButtonVisualState(bool isObserving)
        {
            CacheViewButtonVisuals();

            if (viewButtonIcon != null)
            {
                viewButtonIcon.sprite = isObserving && overviewViewIconSprite != null
                    ? overviewViewIconSprite
                    : defaultViewIconSprite;
            }

            if (viewButtonText != null)
            {
                SetTextValue(viewButtonText, isObserving ? OverviewLabel : defaultViewText);
            }
        }

        private void BindPanelButtons()
        {
            if (pilotPanelView != null)
            {
                RebindButton(pilotPanelView.BrakeButton, HandleBrakeClicked);
                RebindButton(pilotPanelView.ContinueButton, HandleContinueClicked);
                RebindButton(pilotPanelView.MapButton, HandleMapClicked);
            }

            if (mapPanelView != null)
            {
                RebindButton(mapPanelView.CloseButton, CloseMapPanel);
            }
        }

        private void HandlePilotButtonClicked()
        {
            if (mapOpen)
            {
                return;
            }

            if (pilotOpen)
            {
                ClosePilotPanel();
                return;
            }

            PlayButtonBounce(pilotButton, ref pilotButtonTween, OpenPilotPanel);
        }

        private void HandleViewButtonClicked()
        {
            if (mapOpen)
            {
                return;
            }

            ClosePilotPanel(true);
            trainController?.ToggleObservation();
            RefreshViewButtonVisualState();
            PlayButtonBounce(viewButton, ref viewButtonTween);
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
            if (trainController == null || !trainController.IsMoving)
            {
                return;
            }

            OpenMapPanel();
        }

        private void HandleBackdropClicked()
        {
            if (mapOpen)
            {
                CloseMapPanel();
                return;
            }

            ClosePilotPanel(true);
        }

        private void OpenPilotPanel()
        {
            if (pilotPanelRoot == null || pilotButton == null)
            {
                return;
            }

            pilotOpen = true;
            ShowBackdrop();
            SetPilotPanelWidth(pilotPanelCollapsedWidth);
            pilotPanelRoot.gameObject.SetActive(true);
            pilotPanelRoot.SetAsLastSibling();
            PositionPanelRelativeToButton(pilotPanelRoot, pilotButton, pilotPanelOffset);
            SetButtonVisible(pilotButton, pilotButtonCanvasGroup, false);
            pilotTween?.Kill();
            pilotTween = DOTween.To(
                    GetPilotPanelWidth,
                    SetPilotPanelWidth,
                    pilotPanelExpandedWidth,
                    panelOpenDuration)
                .SetEase(Ease.OutCubic);
        }

        private void ClosePilotPanel(bool instant = false)
        {
            if (!pilotOpen)
            {
                return;
            }

            pilotOpen = false;
            if (pilotPanelRoot == null)
            {
                return;
            }

            pilotTween?.Kill();
            if (instant)
            {
                SetPilotPanelWidth(pilotPanelCollapsedWidth);
                pilotPanelRoot.gameObject.SetActive(false);
                SetButtonVisible(pilotButton, pilotButtonCanvasGroup, true);
                HideBackdropIfPossible();
                return;
            }

            pilotTween = DOTween.To(
                    GetPilotPanelWidth,
                    SetPilotPanelWidth,
                    pilotPanelCollapsedWidth,
                    panelCloseDuration)
                .SetEase(Ease.InCubic)
                .OnComplete(() =>
                {
                    pilotPanelRoot.gameObject.SetActive(false);
                    SetButtonVisible(pilotButton, pilotButtonCanvasGroup, true);
                    HideBackdropIfPossible();
                });
        }

        private void OpenMapPanel()
        {
            if (mapOpen || mapPanelRoot == null)
            {
                return;
            }

            trainController?.ExitObservation();
            ClosePilotPanel(true);

            mapOpen = true;
            ShowBackdrop();
            SetRootButtonsVisible(false);
            mapPanelRoot.gameObject.SetActive(true);
            mapPanelRoot.SetAsLastSibling();
            mapCanvasGroup.alpha = 0f;
            mapCanvasGroup.interactable = false;
            mapCanvasGroup.blocksRaycasts = false;
            mapTween?.Kill();
            mapTween = DOTween.To(
                    () => mapCanvasGroup.alpha,
                    value => mapCanvasGroup.alpha = value,
                    1f,
                    mapFadeDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    mapCanvasGroup.interactable = true;
                    mapCanvasGroup.blocksRaycasts = true;
                });
        }

        private void CloseMapPanel()
        {
            if (!mapOpen || mapPanelRoot == null)
            {
                return;
            }

            mapOpen = false;
            mapTween?.Kill();
            mapCanvasGroup.interactable = false;
            mapCanvasGroup.blocksRaycasts = false;
            mapTween = DOTween.To(
                    () => mapCanvasGroup.alpha,
                    value => mapCanvasGroup.alpha = value,
                    0f,
                    mapFadeDuration)
                .SetEase(Ease.InQuad)
                .OnComplete(() =>
                {
                    mapPanelRoot.gameObject.SetActive(false);
                    SetRootButtonsVisible(true);
                    HideBackdropIfPossible();
                });
        }

        private void ShowBackdrop()
        {
            if (backdrop != null)
            {
                backdrop.SetActive(true);
                backdrop.transform.SetAsFirstSibling();
            }
        }

        private void HideBackdropIfPossible()
        {
            if (backdrop != null && !pilotOpen && !mapOpen)
            {
                backdrop.SetActive(false);
            }
        }

        private void SetRootButtonsVisible(bool visible)
        {
            SetButtonVisible(pilotButton, pilotButtonCanvasGroup, visible);
            SetButtonVisible(viewButton, viewButtonCanvasGroup, visible);
        }

        private static void SetButtonInteractable(Button button, bool interactable)
        {
            if (button != null)
            {
                button.interactable = interactable;
            }
        }

        private static void SetButtonVisible(Button button, CanvasGroup canvasGroup, bool visible)
        {
            if (button == null || canvasGroup == null)
            {
                return;
            }

            button.gameObject.SetActive(true);
            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.interactable = visible;
            canvasGroup.blocksRaycasts = visible;
        }

        private void PositionPanelRelativeToButton(RectTransform panelRect, Button button, Vector2 offset)
        {
            if (panelRect == null || button == null || rootRect == null)
            {
                return;
            }

            RectTransform buttonRect = button.transform as RectTransform;
            if (buttonRect == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            RectTransform parentRect = panelRect.parent as RectTransform;
            if (parentRect == null)
            {
                return;
            }

            Vector3 buttonAnchorWorldPoint = buttonRect.TransformPoint(buttonRect.rect.center);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                RectTransformUtility.WorldToScreenPoint(ownerCanvas != null ? ownerCanvas.worldCamera : null, buttonAnchorWorldPoint),
                ownerCanvas != null ? ownerCanvas.worldCamera : null,
                out Vector2 localPoint);

            RectTransform anchorRect = panelRect == pilotPanelRoot
                ? pilotPanelAnchor
                : FindChildRecursive(panelRect, PilotPanelAnchorName) as RectTransform;
            if (anchorRect == null)
            {
                panelRect.anchoredPosition = localPoint + offset;
                return;
            }

            Vector2 panelAnchorLocalPoint = (Vector2)panelRect.InverseTransformPoint(anchorRect.TransformPoint(anchorRect.rect.center));
            panelRect.anchoredPosition = localPoint - panelAnchorLocalPoint + offset;
        }

        private void ConfigurePilotPanelExpansion()
        {
            if (pilotPanelRoot == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();

            RectMask2D mask = pilotPanelRoot.GetComponent<RectMask2D>();
            if (mask == null)
            {
                pilotPanelRoot.gameObject.AddComponent<RectMask2D>();
            }

            pilotPanelExpandedWidth = Mathf.Max(1f, pilotPanelRoot.rect.width > 0f ? pilotPanelRoot.rect.width : pilotPanelRoot.sizeDelta.x);
            pilotPanelHeight = Mathf.Max(1f, pilotPanelRoot.rect.height > 0f ? pilotPanelRoot.rect.height : pilotPanelRoot.sizeDelta.y);
            pilotPanelRoot.pivot = new Vector2(0f, 0.5f);

            pilotPanelAnchor = FindChildRecursive(pilotPanelRoot, PilotPanelAnchorName) as RectTransform;
            if (pilotPanelAnchor != null)
            {
                float anchorOffsetFromLeft = (pilotPanelExpandedWidth * 0.5f) + pilotPanelAnchor.anchoredPosition.x;
                pilotPanelAnchor.anchorMin = new Vector2(0f, 0.5f);
                pilotPanelAnchor.anchorMax = new Vector2(0f, 0.5f);
                pilotPanelAnchor.pivot = new Vector2(0.5f, 0.5f);
                pilotPanelAnchor.anchoredPosition = new Vector2(anchorOffsetFromLeft, pilotPanelAnchor.anchoredPosition.y);
            }

            RectTransform brakeButtonRect = pilotPanelView != null && pilotPanelView.BrakeButton != null
                ? pilotPanelView.BrakeButton.transform as RectTransform
                : FindChildRecursive(pilotPanelRoot, "BreakBtn") as RectTransform;

            float collapsedWidth = pilotPanelExpandedWidth * 0.33f;
            if (brakeButtonRect != null)
            {
                float brakeRightEdge = brakeButtonRect.anchoredPosition.x + (brakeButtonRect.rect.width * (1f - brakeButtonRect.pivot.x));
                collapsedWidth = brakeRightEdge + 24f;
            }

            pilotPanelCollapsedWidth = Mathf.Clamp(collapsedWidth, 1f, pilotPanelExpandedWidth);
            SetPilotPanelWidth(pilotPanelCollapsedWidth);
        }

        private float GetPilotPanelWidth()
        {
            return pilotPanelRoot != null ? pilotPanelRoot.sizeDelta.x : 0f;
        }

        private void SetPilotPanelWidth(float width)
        {
            if (pilotPanelRoot == null)
            {
                return;
            }

            pilotPanelRoot.sizeDelta = new Vector2(width, pilotPanelHeight);
        }

        private static CanvasGroup EnsureCanvasGroup(Button button)
        {
            if (button == null)
            {
                return null;
            }

            CanvasGroup canvasGroup = button.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = button.gameObject.AddComponent<CanvasGroup>();
            }

            return canvasGroup;
        }

        private Button FindButton(Button existingButton, string childName)
        {
            if (existingButton != null)
            {
                return existingButton;
            }

            Transform child = FindChildRecursive(transform, childName);
            return child != null ? child.GetComponent<Button>() : null;
        }

        private static Transform FindChildRecursive(Transform root, string childName)
        {
            if (root == null)
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name.Equals(childName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                Transform nested = FindChildRecursive(child, childName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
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

        private void PlayButtonBounce(Button button, ref Tween tween, UnityAction onPeak = null)
        {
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

        private static string GetTextValue(Component textComponent)
        {
            if (textComponent == null)
            {
                return string.Empty;
            }

            PropertyInfo textProperty = textComponent.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
            if (textProperty == null)
            {
                return string.Empty;
            }

            return textProperty.GetValue(textComponent) as string ?? string.Empty;
        }

        private static void SetTextValue(Component textComponent, string value)
        {
            if (textComponent == null)
            {
                return;
            }

            PropertyInfo textProperty = textComponent.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
            if (textProperty == null)
            {
                return;
            }

            textProperty.SetValue(textComponent, value);
        }

        private static Component FindTextComponent(Transform root)
        {
            if (root == null)
            {
                return null;
            }

            Component[] components = root.GetComponents<Component>();
            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null)
                {
                    continue;
                }

                PropertyInfo textProperty = component.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                if (textProperty != null && textProperty.PropertyType == typeof(string))
                {
                    return component;
                }
            }

            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            UIMainBottomController2D existing = UnityEngine.Object.FindObjectOfType<UIMainBottomController2D>(true);
            if (existing != null)
            {
                return;
            }

            Transform uiRoot = FindUIMainBottom(SceneManager.GetActiveScene());
            if (uiRoot == null)
            {
                return;
            }

            uiRoot.gameObject.AddComponent<UIMainBottomController2D>();
        }

        private static Transform FindUIMainBottom(Scene scene)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform match = FindChildRecursive(roots[i].transform, "UIMainBottom");
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }
    }
}
