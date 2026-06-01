using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    /// <summary>
    /// Spawns a station bubble button at the current station and toggles a station
    /// panel popup on click. MVP — no animations beyond active toggling, no theming.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIStationDockController2D : MonoBehaviour
    {
        [SerializeField] private GameObject stationButtonPrefab;
        [SerializeField] private GameObject stationPanelPrefab;

        [Header("Bubble Animation")]
        [SerializeField, Min(0.01f)] private float popDuration = 0.28f;
        [SerializeField, Min(0.01f)] private float exitDuration = 0.18f;
        [SerializeField, Min(0.01f)] private float idleHoverDuration = 1.6f;
        [SerializeField, Min(0f)] private float idleHoverOffsetY = 6f;
        [SerializeField, Min(0f)] private float idleScaleAmplitude = 0.04f;

        [Header("Panel Animation")]
        [SerializeField, Min(0.01f)] private float panelOpenDuration = 0.32f;
        [SerializeField, Min(0.01f)] private float panelCloseDuration = 0.2f;
        [SerializeField] private Vector3 panelHiddenScale = new(0.82f, 0.82f, 1f);
        [SerializeField] private float panelHiddenOffsetY = 28f;
        [SerializeField] private Ease panelOpenScaleEase = Ease.OutBack;
        [SerializeField] private Ease panelOpenMoveEase = Ease.OutCubic;
        [SerializeField] private Ease panelCloseEase = Ease.InCubic;

        [Header("Panel Icons")]
        [Tooltip("Icon shown in the panel header for Camp. Falls back to Resources/Sprites/Icon/Camp.")]
        [SerializeField] private Sprite campIcon;
        [Tooltip("Icon shown in the panel header for City/Shelter. Falls back to Resources/Sprites/Icon/ShelterCity.")]
        [SerializeField] private Sprite cityIcon;

        [Header("Service List")]
        [Tooltip("UIServiceItem prefab spawned into the panel's service list.")]
        [SerializeField] private UIServiceItem2D serviceItemPrefab;
        [SerializeField] private string servicesTablePath = "Tables/Services.csv";
        [SerializeField] private string stationServicesTablePath = "Tables/StationServices.csv";

        private RectTransform host;
        private UnityAction openChanged;

        private GameObject buttonObject;
        private RectTransform buttonRect;
        private TMP_Text buttonLabel;
        private Button button;
        private Vector2 buttonRestPosition;
        private bool buttonRestCached;
        private Tween popTween;
        private Sequence idleSequence;

        private GameObject panelObject;
        private CanvasGroup panelCanvasGroup;
        private RectTransform panelRootRect;
        private TMP_Text panelTitleText;
        private Image panelIconImage;
        private Button panelBackdropButton;
        private Button panelCloseButton;
        private RectTransform serviceListContent;
        private readonly List<UIServiceItem2D> spawnedServiceItems = new();
        private ServiceCatalog serviceCatalog;
        private Vector2 panelRootRestPosition;
        private bool panelRootRestCached;
        private Sequence panelSequence;
        private bool panelOpen;
        private StationType2D currentStationType = StationType2D.None;

        public bool IsAvailable { get; private set; }
        public bool IsOpen => panelOpen;

        public void Configure(
            GameObject buttonPrefab,
            GameObject panelPrefab,
            RectTransform parent,
            UnityAction onOpenChanged)
        {
            stationButtonPrefab = buttonPrefab;
            stationPanelPrefab = panelPrefab;
            host = parent;
            openChanged = onOpenChanged;
        }

        public void ShowButtonForType(StationType2D stationType)
        {
            if (stationType == StationType2D.None)
            {
                HideAll();
                return;
            }

            currentStationType = stationType;
            EnsureButton();
            if (buttonObject == null) return;

            if (buttonLabel != null) buttonLabel.text = GetTypeLabel(stationType);
            buttonObject.SetActive(true);
            IsAvailable = true;
            PlayBubbleIntro();
        }

        public void HideAll()
        {
            ClosePanel();
            KillBubbleAnimations();
            if (buttonObject != null) buttonObject.SetActive(false);
            IsAvailable = false;
            openChanged?.Invoke();
        }

        // Plays a scale-out exit on the bubble before disabling it. Panel still
        // closes immediately so a lever pull while the panel is open feels snappy.
        public void HideButtonAnimated()
        {
            ClosePanel();
            if (!IsAvailable || buttonObject == null || buttonRect == null)
            {
                HideAll();
                return;
            }

            IsAvailable = false;
            popTween?.Kill();
            idleSequence?.Kill();
            idleSequence = null;

            popTween = buttonRect
                .DOScale(Vector3.zero, exitDuration)
                .SetEase(Ease.InBack)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (buttonObject != null) buttonObject.SetActive(false);
                    if (buttonRect != null)
                    {
                        buttonRect.anchoredPosition = buttonRestPosition;
                        buttonRect.localScale = Vector3.one;
                    }
                })
                .OnKill(() => popTween = null);

            openChanged?.Invoke();
        }

        public void ClosePanel()
        {
            if (panelObject == null)
            {
                if (panelOpen)
                {
                    panelOpen = false;
                    openChanged?.Invoke();
                }
                return;
            }

            PlayPanelClose();
            if (panelOpen)
            {
                panelOpen = false;
                openChanged?.Invoke();
            }
        }

        private void OpenPanel()
        {
            if (!IsAvailable) return;
            EnsurePanel();
            if (panelObject == null) return;

            if (panelTitleText != null) panelTitleText.text = GetTypeLabel(currentStationType);
            if (panelIconImage != null)
            {
                Sprite sprite = ResolveStationIcon(currentStationType);
                if (sprite != null)
                {
                    panelIconImage.sprite = sprite;
                    panelIconImage.enabled = true;
                }
                else
                {
                    panelIconImage.enabled = false;
                }
            }

            PopulateServices(currentStationType);

            panelObject.transform.SetAsLastSibling();
            PlayPanelOpen();
            panelOpen = true;
            openChanged?.Invoke();
        }

        private void PopulateServices(StationType2D stationType)
        {
            ClearSpawnedServices();
            EnsureServiceItemPrefab();
            if (serviceListContent == null || serviceItemPrefab == null) return;
            if (serviceCatalog == null)
            {
                serviceCatalog = ServiceCatalog.LoadFromStreamingAssets(servicesTablePath, stationServicesTablePath);
            }

            string stationKey = StationTypeKey(stationType);
            IReadOnlyList<ServiceDefinition> services = serviceCatalog.GetServicesForStation(stationKey);
            for (int i = 0; i < services.Count; i++)
            {
                ServiceDefinition definition = services[i];
                if (definition == null) continue;
                UIServiceItem2D item = Instantiate(serviceItemPrefab, serviceListContent);
                item.gameObject.name = $"UIServiceItem_{definition.Id}";
                Sprite icon = ResolveServiceIcon(definition.IconName);
                string capturedId = definition.Id;
                item.Bind(definition, icon, () => Debug.Log($"UIStationDockController2D: tapped service '{capturedId}'."));
                spawnedServiceItems.Add(item);
            }
        }

        private void EnsureServiceItemPrefab()
        {
            if (serviceItemPrefab != null) return;
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/UI/UIServiceItem.prefab");
            if (prefab != null) serviceItemPrefab = prefab.GetComponent<UIServiceItem2D>();
#endif
        }

        private void ClearSpawnedServices()
        {
            for (int i = 0; i < spawnedServiceItems.Count; i++)
            {
                UIServiceItem2D item = spawnedServiceItems[i];
                if (item == null) continue;
                Destroy(item.gameObject);
            }

            spawnedServiceItems.Clear();
        }

        // Sprite lookup for service icons. CSV iconName is a Resources path under
        // Sprites/Icon (no extension), e.g. "Camp", "ShelterCity".
        private static Sprite ResolveServiceIcon(string iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName)) return null;
            return Resources.Load<Sprite>($"Sprites/Icon/{iconName.Trim()}");
        }

        private static string StationTypeKey(StationType2D type)
        {
            return type switch
            {
                StationType2D.Camp => "camp",
                StationType2D.City => "shelter",
                _ => string.Empty
            };
        }

        private Sprite ResolveStationIcon(StationType2D stationType)
        {
            switch (stationType)
            {
                case StationType2D.Camp:
                    if (campIcon == null) campIcon = Resources.Load<Sprite>("Sprites/Icon/Camp");
                    return campIcon;
                case StationType2D.City:
                    if (cityIcon == null) cityIcon = Resources.Load<Sprite>("Sprites/Icon/ShelterCity");
                    return cityIcon;
                default:
                    return null;
            }
        }

        private void TogglePanel()
        {
            if (panelOpen) ClosePanel();
            else OpenPanel();
        }

        private void EnsureButton()
        {
            if (buttonObject != null || stationButtonPrefab == null || host == null) return;

            buttonObject = Instantiate(stationButtonPrefab, host);
            buttonObject.name = "UIStationEntryBubble_Runtime";
            buttonRect = buttonObject.transform as RectTransform;
            button = buttonObject.GetComponent<Button>() ?? buttonObject.GetComponentInChildren<Button>(true);
            buttonLabel = buttonObject.GetComponentInChildren<TMP_Text>(true);
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClicked);
                button.onClick.AddListener(HandleClicked);
            }

            if (buttonRect != null && !buttonRestCached)
            {
                buttonRestPosition = buttonRect.anchoredPosition;
                buttonRestCached = true;
            }
        }

        private void PlayBubbleIntro()
        {
            if (buttonRect == null) return;
            KillBubbleAnimations();

            buttonRect.anchoredPosition = buttonRestPosition;
            buttonRect.localScale = Vector3.zero;
            popTween = buttonRect
                .DOScale(Vector3.one, popDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .OnComplete(StartIdleHover)
                .OnKill(() => popTween = null);
        }

        // Loops a soft Y bob plus subtle scale breathing while idle, killed on hide.
        private void StartIdleHover()
        {
            if (buttonRect == null) return;
            idleSequence?.Kill();
            buttonRect.localScale = Vector3.one;
            buttonRect.anchoredPosition = buttonRestPosition;

            float halfDuration = Mathf.Max(0.05f, idleHoverDuration * 0.5f);
            Vector2 raised = buttonRestPosition + new Vector2(0f, idleHoverOffsetY);
            Vector3 puffed = Vector3.one * (1f + idleScaleAmplitude);

            idleSequence = DOTween.Sequence()
                .SetUpdate(true)
                .SetLoops(-1, LoopType.Yoyo);
            idleSequence.Join(DOTween.To(
                    () => buttonRect.anchoredPosition,
                    value => { if (buttonRect != null) buttonRect.anchoredPosition = value; },
                    raised,
                    halfDuration)
                .SetEase(Ease.InOutSine));
            idleSequence.Join(buttonRect.DOScale(puffed, halfDuration).SetEase(Ease.InOutSine));
            idleSequence.OnKill(() => idleSequence = null);
        }

        private void KillBubbleAnimations()
        {
            popTween?.Kill();
            popTween = null;
            idleSequence?.Kill();
            idleSequence = null;
            if (buttonRect != null)
            {
                buttonRect.anchoredPosition = buttonRestPosition;
                buttonRect.localScale = Vector3.one;
            }
        }

        private void EnsurePanel()
        {
            if (panelObject != null || stationPanelPrefab == null || host == null) return;
            panelObject = Instantiate(stationPanelPrefab, host);
            panelObject.name = "UIStationPanel_Runtime";

            // The prefab has a templated controller (UIStationLocationPanel2D) that
            // auto-hides itself on Awake. We're not using its theming yet, so disable
            // it and drive the CanvasGroup directly.
            UIStationLocationPanel2D legacyPanel = panelObject.GetComponent<UIStationLocationPanel2D>();
            if (legacyPanel != null) legacyPanel.enabled = false;

            panelCanvasGroup = panelObject.GetComponent<CanvasGroup>();
            if (panelCanvasGroup == null) panelCanvasGroup = panelObject.AddComponent<CanvasGroup>();

            Transform panelRootTransform = FindChildTransform(panelObject.transform, "PanelRoot");
            panelRootRect = panelRootTransform != null ? panelRootTransform as RectTransform : null;
            if (panelRootRect != null)
            {
                panelRootRestPosition = panelRootRect.anchoredPosition;
                panelRootRestCached = true;
            }

            // Title and Icon live under PanelRoot/Header. Scoped lookup so we don't
            // pick up the matching nodes inside the prefab's Templates/ subtree.
            Transform headerTransform = panelRootTransform != null ? FindChildTransform(panelRootTransform, "Header") : null;
            Transform titleScope = headerTransform != null ? headerTransform : panelObject.transform;
            panelTitleText = FindChildTMP(titleScope, "Title");
            panelIconImage = FindChildImage(titleScope, "Icon");
            panelBackdropButton = FindChildButton(panelObject.transform, "Backdrop");
            panelCloseButton = FindChildButton(panelObject.transform, "CloseButton");

            // Service list root: name the prefab node "ContentList" (preferred) or
            // fall back to "Content"/"ActionList" so the dock can find it.
            Transform contentTransform = FindChildTransform(panelObject.transform, "ContentList");
            if (contentTransform == null) contentTransform = FindChildTransform(panelObject.transform, "Content");
            if (contentTransform == null) contentTransform = FindChildTransform(panelObject.transform, "ActionList");
            serviceListContent = contentTransform as RectTransform;
            if (panelBackdropButton != null)
            {
                panelBackdropButton.onClick.RemoveListener(HandleCloseClicked);
                panelBackdropButton.onClick.AddListener(HandleCloseClicked);
            }
            if (panelCloseButton != null)
            {
                panelCloseButton.onClick.RemoveListener(HandleCloseClicked);
                panelCloseButton.onClick.AddListener(HandleCloseClicked);
            }

            ApplyPanelHiddenState();
        }

        private void ApplyPanelHiddenState()
        {
            if (panelObject == null) return;
            panelObject.SetActive(false);
            if (panelCanvasGroup != null)
            {
                panelCanvasGroup.alpha = 0f;
                panelCanvasGroup.interactable = false;
                panelCanvasGroup.blocksRaycasts = false;
            }
            if (panelRootRect != null && panelRootRestCached)
            {
                panelRootRect.localScale = panelHiddenScale;
                panelRootRect.anchoredPosition = panelRootRestPosition + new Vector2(0f, panelHiddenOffsetY);
            }
        }

        // Balatro-style entrance: backdrop fades in fast, panel pops scale + rises slightly.
        private void PlayPanelOpen()
        {
            if (panelObject == null) return;
            panelSequence?.Kill();
            panelObject.SetActive(true);
            if (panelCanvasGroup != null)
            {
                panelCanvasGroup.alpha = 0f;
                panelCanvasGroup.interactable = true;
                panelCanvasGroup.blocksRaycasts = true;
            }
            if (panelRootRect != null && panelRootRestCached)
            {
                panelRootRect.localScale = panelHiddenScale;
                panelRootRect.anchoredPosition = panelRootRestPosition + new Vector2(0f, panelHiddenOffsetY);
            }

            panelSequence = DOTween.Sequence().SetUpdate(true);
            if (panelCanvasGroup != null)
            {
                panelSequence.Join(DOTween.To(
                    () => panelCanvasGroup.alpha,
                    value => { if (panelCanvasGroup != null) panelCanvasGroup.alpha = value; },
                    1f,
                    panelOpenDuration));
            }
            if (panelRootRect != null && panelRootRestCached)
            {
                panelSequence.Join(panelRootRect.DOScale(Vector3.one, panelOpenDuration).SetEase(panelOpenScaleEase));
                panelSequence.Join(DOTween.To(
                        () => panelRootRect.anchoredPosition,
                        value => { if (panelRootRect != null) panelRootRect.anchoredPosition = value; },
                        panelRootRestPosition,
                        panelOpenDuration)
                    .SetEase(panelOpenMoveEase));
            }
            panelSequence.OnKill(() => panelSequence = null);
        }

        private void PlayPanelClose()
        {
            if (panelObject == null) return;
            panelSequence?.Kill();
            if (panelCanvasGroup != null)
            {
                panelCanvasGroup.interactable = false;
                panelCanvasGroup.blocksRaycasts = false;
            }

            panelSequence = DOTween.Sequence().SetUpdate(true);
            if (panelCanvasGroup != null)
            {
                panelSequence.Join(DOTween.To(
                    () => panelCanvasGroup.alpha,
                    value => { if (panelCanvasGroup != null) panelCanvasGroup.alpha = value; },
                    0f,
                    panelCloseDuration));
            }
            if (panelRootRect != null && panelRootRestCached)
            {
                panelSequence.Join(panelRootRect.DOScale(panelHiddenScale, panelCloseDuration).SetEase(panelCloseEase));
                Vector2 sinkTarget = panelRootRestPosition + new Vector2(0f, panelHiddenOffsetY);
                panelSequence.Join(DOTween.To(
                        () => panelRootRect.anchoredPosition,
                        value => { if (panelRootRect != null) panelRootRect.anchoredPosition = value; },
                        sinkTarget,
                        panelCloseDuration)
                    .SetEase(panelCloseEase));
            }
            panelSequence.OnComplete(() =>
            {
                ApplyPanelHiddenState();
                ClearSpawnedServices();
            });
            panelSequence.OnKill(() => panelSequence = null);
        }

        private void HandleClicked()
        {
            RuntimeAudioSystem2D.PlayUiClick();
            TogglePanel();
        }

        private void HandleCloseClicked()
        {
            RuntimeAudioSystem2D.PlayUiClick();
            ClosePanel();
        }

        private static string GetTypeLabel(StationType2D type)
        {
            return type switch
            {
                StationType2D.Camp => "营地",
                StationType2D.City => "城市",
                _ => string.Empty
            };
        }

        private static Button FindChildButton(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != targetName) continue;
                Button btn = all[i].GetComponent<Button>();
                if (btn != null) return btn;
            }
            return null;
        }

        private static Transform FindChildTransform(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == targetName) return all[i];
            }
            return null;
        }

        private static TMP_Text FindChildTMP(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != targetName) continue;
                TMP_Text text = all[i].GetComponent<TMP_Text>();
                if (text != null) return text;
            }
            return null;
        }

        private static Image FindChildImage(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].name != targetName) continue;
                Image image = all[i].GetComponent<Image>();
                if (image != null) return image;
            }
            return null;
        }

        private void OnDestroy()
        {
            KillBubbleAnimations();
            panelSequence?.Kill();
            panelSequence = null;
            if (button != null) button.onClick.RemoveListener(HandleClicked);
            if (panelBackdropButton != null) panelBackdropButton.onClick.RemoveListener(HandleCloseClicked);
            if (panelCloseButton != null) panelCloseButton.onClick.RemoveListener(HandleCloseClicked);
        }
    }
}
