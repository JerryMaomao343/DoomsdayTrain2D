using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class UIManager : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button pilotButton;
    [SerializeField] private Button trainButton;

    [Header("Bottom UI")]
    [SerializeField] private RectTransform uiCenterPanelRoot;

    [Header("Panel Prefabs")]
    [SerializeField] private GameObject pilotPanelPrefab;
    [SerializeField] private GameObject trainPanelPrefab;
    [SerializeField] private GameObject characterPanelPrefab;
    [SerializeField] private GameObject mapPanelPrefab;
    [SerializeField] private GameObject trainInfoBubblePrefab;

    [Header("Train Info Bubbles")]
    [SerializeField] private RectTransform trainInfoBubbleRoot;

    [Header("Panel Offsets")]
    [SerializeField] private Vector2 pilotPanelOffset;
    [SerializeField] private Vector2 trainPanelOffset;

    [Header("Animation")]
    [SerializeField] private float expandDuration = 0.35f;
    [SerializeField] private float collapseDuration = 0.25f;
    [SerializeField] private float rootButtonFadeDuration = 0.18f;

    [Header("Character Panel Layout")]
    [SerializeField] private float characterPanelSlideDistance = 96f;

    [Header("Audio")]
    [SerializeField] private UIAudioRouter uiAudioRouter;

    [Header("Travel")]
    [SerializeField] private GroundBiomeTravelController biomeTravelController;

    [Header("Character Tabs Placeholder Data")]
    [SerializeField] private System.Collections.Generic.List<SkillDefinition> placeholderSkills = new System.Collections.Generic.List<SkillDefinition>();

    private readonly System.Collections.Generic.List<CharacterJobOption> runtimeJobs = new System.Collections.Generic.List<CharacterJobOption>();

    private RectTransform pilotPanelRoot;
    private RectTransform trainPanelRoot;
    private RectTransform characterPanelRoot;
    private RectTransform mapPanelRoot;
    private CanvasGroup characterPanelCanvasGroup;
    private Vector2 characterPanelShownPosition;
    private Vector2 characterPanelHiddenPosition;
    private UICharacterInfoView characterPanelView;
    private UIMapPanelView mapPanelView;
    private UICenterPanelView centerPanelView;
    private PilotPanelView pilotPanelView;
    private TrainPanelView trainPanelView;
    private bool pilotOpen;
    private bool trainOpen;
    private bool characterOpen;
    private bool mapOpen;
    private Tween pilotTween;
    private Tween trainTween;
    private Tween characterTween;
    private CanvasGroup pilotButtonCanvasGroup;
    private CanvasGroup trainButtonCanvasGroup;
    private Tween pilotButtonFadeTween;
    private Tween trainButtonFadeTween;
    private GameObject backdrop;
    private Canvas ownerCanvas;
    [SerializeField] private GameInputRouter inputRouter;

    private TrainInfoBubbleController dataBubblesController;
    private EquipmentCollectionSystem equipmentCollectionSystem;

    public bool HasBlockingMenuOpen => pilotOpen || trainOpen || mapOpen;
    public bool HasCharacterPanelOpen => characterOpen;
    public bool IsAnyPanelOpen => HasBlockingMenuOpen || HasCharacterPanelOpen;

    void Awake()
    {
        CacheReferences();
    }

    void Start()
    {
        CacheReferences();
        CreateBackdrop();
        EnsureDataBubblesController();
        EnsureEquipmentCollectionSystem();
        BindButton(pilotButton, OnPilotBtnClick, UISfxCue.PanelToggle);
        BindButton(trainButton, OnTrainBtnClick, UISfxCue.PanelToggle);

        pilotPanelRoot = InstantiatePanel<PilotPanelView>(pilotPanelPrefab, pilotButton, true, pilotPanelOffset, out pilotPanelView);
        trainPanelRoot = InstantiatePanel<TrainPanelView>(trainPanelPrefab, trainButton, false, trainPanelOffset, out trainPanelView);
        characterPanelRoot = InstantiateCharacterPanel(characterPanelPrefab);
        mapPanelRoot = InstantiateMapPanel(mapPanelPrefab);
        centerPanelView?.InitializeTravelPanel(biomeTravelController, mapPanelView);

        WirePilotPanel();
        WireTrainPanel();
        uiAudioRouter?.RegisterAllButtons(transform, UISfxCue.DefaultAction);
        RefreshRootButtonsVisibility();
    }

    void CacheReferences()
    {
        if (uiAudioRouter == null)
            uiAudioRouter = GetComponent<UIAudioRouter>();

        if (uiCenterPanelRoot == null)
        {
            Transform statusPanel = transform.Find("UICenterPanel");
            if (statusPanel == null)
                statusPanel = transform.Find("UIMain/UICenterPanel");
            if (statusPanel == null)
                statusPanel = transform.Find("Bottom/UIMain/UICenterPanel");
            if (statusPanel == null)
                statusPanel = transform.Find("UIStatusPanel");
            if (statusPanel == null)
                statusPanel = transform.Find("UIMain/UIStatusPanel");
            if (statusPanel == null)
                statusPanel = transform.Find("Bottom/UIMain/UIStatusPanel");

            if (statusPanel != null)
                uiCenterPanelRoot = statusPanel as RectTransform;
        }

        if (uiCenterPanelRoot != null)
        {
            centerPanelView = uiCenterPanelRoot.GetComponent<UICenterPanelView>();
            if (centerPanelView == null)
                centerPanelView = uiCenterPanelRoot.gameObject.AddComponent<UICenterPanelView>();
        }

        if (ownerCanvas == null)
            ownerCanvas = GetComponentInParent<Canvas>();

        DoomsdayTrainSceneReferences references = DoomsdayTrainSceneReferences.Active;
        if (references != null)
        {
            if (ownerCanvas == null)
                ownerCanvas = references.MainCanvas;

            if (biomeTravelController == null)
                biomeTravelController = references.BiomeTravelController;

            if (inputRouter == null)
                inputRouter = references.InputRouter;
        }

#if UNITY_EDITOR
        if (mapPanelPrefab == null)
            mapPanelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/UI/UIMapPanel.prefab");
        if (trainInfoBubblePrefab == null)
            trainInfoBubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/UI/UITrainInfo.prefab");
#endif

        pilotButtonCanvasGroup = EnsureCanvasGroup(pilotButton, pilotButtonCanvasGroup);
        trainButtonCanvasGroup = EnsureCanvasGroup(trainButton, trainButtonCanvasGroup);
    }

    void CreateBackdrop()
    {
        backdrop = new GameObject("PanelBackdrop");
        backdrop.transform.SetParent(transform, false);

        RectTransform backdropRect = backdrop.AddComponent<RectTransform>();
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = Vector2.zero;
        backdropRect.offsetMax = Vector2.zero;

        Image backdropImage = backdrop.AddComponent<Image>();
        backdropImage.color = Color.clear;
        backdropImage.raycastTarget = true;

        Button backdropButton = backdrop.AddComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;
        BindButton(backdropButton, CloseAll, UISfxCue.PanelToggle);

        backdrop.SetActive(false);
    }

    RectTransform InstantiatePanel<TView>(GameObject prefab, Button button, bool isLeftAligned, Vector2 offset, out TView panelView)
        where TView : Component
    {
        panelView = null;
        if (prefab == null || button == null)
            return null;

        GameObject panelObject = Instantiate(prefab, transform);
        panelView = panelObject.GetComponent<TView>();
        if (panelView == null)
            return null;

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        if (panelRect == null)
            return null;

        panelRect.pivot = new Vector2(isLeftAligned ? 0f : 1f, 0.5f);
        PositionPanelRelativeToButton(panelRect, button, offset);
        panelRect.localScale = Vector3.zero;
        panelObject.SetActive(false);
        return panelRect;
    }

    void PositionPanelRelativeToButton(RectTransform panelRect, Button button, Vector2 offset)
    {
        if (panelRect == null || button == null)
            return;

        RectTransform buttonRect = button.transform as RectTransform;
        RectTransform parentRect = panelRect.parent as RectTransform;
        if (buttonRect == null || parentRect == null)
            return;

        Canvas.ForceUpdateCanvases();

        Vector3 buttonWorldCenter = buttonRect.TransformPoint(buttonRect.rect.center);
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            RectTransformUtility.WorldToScreenPoint(null, buttonWorldCenter),
            null,
            out localPoint);

        panelRect.anchoredPosition = localPoint + offset;
    }

    RectTransform InstantiateCharacterPanel(GameObject prefab)
    {
        if (prefab == null)
            return null;

        GameObject panelObject = Instantiate(prefab, transform);
        characterPanelView = panelObject.GetComponent<UICharacterInfoView>();
        if (characterPanelView == null)
            characterPanelView = panelObject.AddComponent<UICharacterInfoView>();

        characterPanelView.OnJobExecuted -= HandleCharacterJobExecuted;
        characterPanelView.OnJobExecuted += HandleCharacterJobExecuted;
        characterPanelView.OnTabChanged -= HandleCharacterInfoTabChanged;
        characterPanelView.OnTabChanged += HandleCharacterInfoTabChanged;

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        if (panelRect == null)
            return null;

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);

        characterPanelShownPosition = panelRect.anchoredPosition;
        float slideWidth = Mathf.Max(panelRect.rect.width, Mathf.Abs(panelRect.sizeDelta.x), 1f);
        characterPanelHiddenPosition = characterPanelShownPosition + Vector2.right * (slideWidth + characterPanelSlideDistance);
        panelRect.anchoredPosition = characterPanelHiddenPosition;

        characterPanelCanvasGroup = panelObject.GetComponent<CanvasGroup>();
        if (characterPanelCanvasGroup == null)
            characterPanelCanvasGroup = panelObject.AddComponent<CanvasGroup>();

        characterPanelCanvasGroup.alpha = 0f;
        characterPanelCanvasGroup.interactable = false;
        characterPanelCanvasGroup.blocksRaycasts = false;

        panelObject.SetActive(false);
        return panelRect;
    }

    RectTransform InstantiateMapPanel(GameObject prefab)
    {
        if (prefab == null)
            return null;

        GameObject panelObject = Instantiate(prefab, transform);
        mapPanelView = panelObject.GetComponent<UIMapPanelView>();
        if (mapPanelView == null)
            mapPanelView = panelObject.AddComponent<UIMapPanelView>();

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        if (panelRect == null)
            return null;

        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        panelRect.localScale = Vector3.one;
        panelObject.SetActive(false);

        mapPanelView.Initialize(biomeTravelController, CloseMapPanel, uiAudioRouter);
        return panelRect;
    }

    void WirePilotPanel()
    {
        if (pilotPanelView == null)
            return;

        BindButton(pilotPanelView.BrakeButton, () => TrainController.Instance?.Brake(), UISfxCue.DefaultAction);
        BindButton(pilotPanelView.MapButton, OpenMapPanel, UISfxCue.DefaultAction);
        BindButton(pilotPanelView.ContinueButton, () =>
        {
            TrainController.Instance?.Resume();
            CloseAll();
        }, UISfxCue.DefaultAction);
    }

    void WireTrainPanel()
    {
        if (trainPanelView == null)
            return;

        BindButton(trainPanelView.ViewButton, HandleViewButton, UISfxCue.DefaultAction);
        BindButton(trainPanelView.EditButton, null, UISfxCue.DefaultAction);
        BindButton(trainPanelView.OverviewButton, null, UISfxCue.DefaultAction);
        BindButton(trainPanelView.CrewButton, null, UISfxCue.DefaultAction);
        BindButton(trainPanelView.DataButton, HandleDataButton, UISfxCue.DefaultAction);
    }

    void EnsureDataBubblesController()
    {
        if (dataBubblesController != null)
            return;

        dataBubblesController = GetComponent<TrainInfoBubbleController>();
        if (dataBubblesController == null)
            dataBubblesController = gameObject.AddComponent<TrainInfoBubbleController>();

        dataBubblesController.Configure(trainInfoBubblePrefab, trainInfoBubbleRoot, ownerCanvas);
    }

    void EnsureEquipmentCollectionSystem()
    {
        if (equipmentCollectionSystem != null)
            return;

        equipmentCollectionSystem = GetComponent<EquipmentCollectionSystem>();
        if (equipmentCollectionSystem == null)
            equipmentCollectionSystem = gameObject.AddComponent<EquipmentCollectionSystem>();
    }

    void HandleViewButton()
    {
        if (dataBubblesController != null && dataBubblesController.IsVisible)
            dataBubblesController.Hide();
        TrainController.Instance?.ToggleObservation();
    }

    void HandleDataButton()
    {
        TrainController train = TrainController.Instance;
        if (train != null && train.IsObserving)
            train.ToggleObservation();
        EnsureDataBubblesController();
        dataBubblesController?.Toggle();
    }

    void BindButton(Button button, UnityAction action, UISfxCue cue)
    {
        if (button == null)
            return;

        if (action != null)
            button.onClick.AddListener(action);

        uiAudioRouter?.RegisterButton(button, cue);
    }

    void CloseAll()
    {
        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);

        if (mapOpen)
            CloseMapPanel();

        RestoreBottomUiState();

        CharacterSelection.DeselectCurrent();
        HideCharacterPanel(false);
    }

    void ShowBackdrop()
    {
        if (backdrop == null)
            return;

        backdrop.SetActive(true);
        backdrop.transform.SetAsLastSibling();
    }

    void HideBackdrop()
    {
        if (backdrop != null && !pilotOpen && !trainOpen && !characterOpen && !mapOpen)
            backdrop.SetActive(false);
    }

    void RefreshRootButtonsVisibility()
    {
        if (mapOpen)
        {
            SetButtonHiddenInstant(pilotButton, pilotButtonCanvasGroup, ref pilotButtonFadeTween);
            SetButtonHiddenInstant(trainButton, trainButtonCanvasGroup, ref trainButtonFadeTween);
            return;
        }

        if (pilotOpen)
        {
            SetButtonHiddenInstant(pilotButton, pilotButtonCanvasGroup, ref pilotButtonFadeTween);
            SetButtonVisible(trainButton, trainButtonCanvasGroup, false, ref trainButtonFadeTween);
            return;
        }

        if (trainOpen)
        {
            SetButtonVisible(pilotButton, pilotButtonCanvasGroup, false, ref pilotButtonFadeTween);
            SetButtonHiddenInstant(trainButton, trainButtonCanvasGroup, ref trainButtonFadeTween);
            return;
        }

        SetButtonShownInstant(pilotButton, pilotButtonCanvasGroup, ref pilotButtonFadeTween);
        SetButtonShownInstant(trainButton, trainButtonCanvasGroup, ref trainButtonFadeTween);
    }

    CanvasGroup EnsureCanvasGroup(Button button, CanvasGroup existingGroup)
    {
        if (button == null)
            return null;

        if (existingGroup != null)
            return existingGroup;

        CanvasGroup group = button.GetComponent<CanvasGroup>();
        if (group == null)
            group = button.gameObject.AddComponent<CanvasGroup>();

        return group;
    }

    void SetButtonVisible(Button button, CanvasGroup canvasGroup, bool visible, ref Tween tween)
    {
        if (button == null || canvasGroup == null)
            return;

        button.gameObject.SetActive(true);
        tween?.Kill();

        canvasGroup.interactable = visible;
        canvasGroup.blocksRaycasts = visible;

        tween = canvasGroup.DOFade(visible ? 1f : 0f, rootButtonFadeDuration)
            .SetEase(visible ? Ease.OutQuad : Ease.InQuad)
            .SetUpdate(true);
    }

    void SetButtonHiddenInstant(Button button, CanvasGroup canvasGroup, ref Tween tween)
    {
        if (button == null || canvasGroup == null)
            return;

        tween?.Kill();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        button.gameObject.SetActive(false);
    }

    void SetButtonShownInstant(Button button, CanvasGroup canvasGroup, ref Tween tween)
    {
        if (button == null || canvasGroup == null)
            return;

        tween?.Kill();
        button.gameObject.SetActive(true);
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }

    public void ShowCharacterPanel(CharacterSelection character, bool playSound = true)
    {
        if (character == null || characterPanelRoot == null)
            return;

        characterPanelView?.Bind(character.ProfileData);
        if (characterPanelView != null)
        {
            RebuildRuntimeJobs();
            characterPanelView.SetJobs(runtimeJobs, IsJobAvailable);
            characterPanelView.SetSkills(placeholderSkills);
            characterPanelView.ShowTab(UICharacterInfoView.Tab.Info);
        }
        Vector2 playerViewport = GetCharacterPlayerViewport();

        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);

        if (mapOpen)
            CloseMapPanel();

        TrainController.Instance?.FocusOnCharacter(character, playerViewport);

        if (playSound)
            uiAudioRouter?.PlayPanel();

        ShowBackdrop();
        characterPanelRoot.gameObject.SetActive(true);
        characterPanelRoot.SetAsLastSibling();

        if (characterOpen)
        {
            characterTween?.Kill();
            characterPanelRoot.anchoredPosition = characterPanelShownPosition;
            if (characterPanelCanvasGroup != null)
            {
                characterPanelCanvasGroup.alpha = 1f;
                characterPanelCanvasGroup.interactable = true;
                characterPanelCanvasGroup.blocksRaycasts = true;
            }
            return;
        }

        characterOpen = true;
        characterTween?.Kill();
        characterPanelRoot.anchoredPosition = characterPanelHiddenPosition;

        if (characterPanelCanvasGroup != null)
        {
            characterPanelCanvasGroup.alpha = 0f;
            characterPanelCanvasGroup.interactable = false;
            characterPanelCanvasGroup.blocksRaycasts = false;
        }

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Join(characterPanelRoot.DOAnchorPos(characterPanelShownPosition, expandDuration).SetEase(Ease.OutCubic));
        if (characterPanelCanvasGroup != null)
            sequence.Join(characterPanelCanvasGroup.DOFade(1f, expandDuration).SetEase(Ease.OutQuad));

        sequence.OnComplete(() =>
        {
            if (characterPanelCanvasGroup != null)
            {
                characterPanelCanvasGroup.interactable = true;
                characterPanelCanvasGroup.blocksRaycasts = true;
            }
        });

        characterTween = sequence;
    }

    Vector2 GetCharacterPlayerViewport()
    {
        if (characterPanelRoot == null || characterPanelView == null)
            return new Vector2(0.2f, 0.5f);

        bool wasActive = characterPanelRoot.gameObject.activeSelf;
        Vector2 originalPosition = characterPanelRoot.anchoredPosition;

        characterPanelRoot.gameObject.SetActive(true);
        characterPanelRoot.anchoredPosition = characterPanelShownPosition;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(characterPanelRoot);

        Vector2 viewport = new Vector2(0.2f, 0.5f);
        characterPanelView.TryGetPlayerViewportPosition(ownerCanvas, out viewport);

        characterPanelRoot.anchoredPosition = originalPosition;
        if (!wasActive)
            characterPanelRoot.gameObject.SetActive(false);

        return viewport;
    }

    void HandleCharacterJobExecuted(CharacterJobOption job, UIJobItemView item)
    {
        if (job == null)
            return;

        Equipment equipment = job.Equipment;
        if (equipment == null || !equipment.IsJobConfigured)
        {
            Debug.LogWarning($"[UIManager] Job '{job.DisplayName}' has no scene equipment instance.");
            return;
        }

        if (!equipment.IsAvailable)
        {
            Debug.LogWarning($"[UIManager] Equipment '{equipment.name}' is already occupied for job '{job.DisplayName}'.");
            return;
        }

        CharacterSelection selected = CharacterSelection.CurrentSelected;
        ICharacterWorkController worker = ResolveWorkController(selected);
        if (worker == null)
        {
            Debug.LogWarning($"[UIManager] No work controller on selected character for job '{job.DisplayName}'.");
            return;
        }

        if (!worker.AssignWork(equipment))
        {
            Debug.LogWarning($"[UIManager] Failed to assign worker '{selected.name}' to equipment '{equipment.name}' for job '{job.DisplayName}'.");
            RebuildRuntimeJobs();
            characterPanelView?.SetJobs(runtimeJobs, IsJobAvailable);
            return;
        }

        item?.SetOccupied();
    }

    void HandleCharacterInfoTabChanged(UICharacterInfoView.Tab tab)
    {
        if (tab != UICharacterInfoView.Tab.Job || characterPanelView == null)
            return;

        RebuildRuntimeJobs();
        characterPanelView.SetJobs(runtimeJobs, IsJobAvailable);
    }

    bool IsJobAvailable(CharacterJobOption job)
    {
        return job != null && job.IsAvailable;
    }

    void RebuildRuntimeJobs()
    {
        runtimeJobs.Clear();

        System.Collections.Generic.IReadOnlyList<Equipment> equipmentItems = EquipmentRegistry.GetRegisteredEquipment();
        if (equipmentItems.Count == 0)
            equipmentItems = EquipmentRegistry.GetEquipmentInScene();

        for (int i = 0; i < equipmentItems.Count; i++)
        {
            Equipment equipment = equipmentItems[i];
            if (equipment == null || !equipment.IsJobConfigured)
                continue;

            runtimeJobs.Add(new CharacterJobOption(equipment));
        }
    }

    static ICharacterWorkController ResolveWorkController(CharacterSelection selected)
    {
        if (selected == null)
            return null;

        CharacterActionController actionController = selected.GetComponentInChildren<CharacterActionController>(true);
        if (actionController != null)
            return actionController;

        MonoBehaviour[] components = selected.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < components.Length; i++)
        {
            ICharacterWorkController controller = components[i] as ICharacterWorkController;
            if (controller != null)
                return controller;
        }

        return null;
    }

    public void HideCharacterPanel(bool playSound = true)
    {
        if (!characterOpen)
        {
            TrainController.Instance?.ClearCharacterFocus();
            return;
        }

        if (playSound)
            uiAudioRouter?.PlayPanel();

        TrainController.Instance?.ClearCharacterFocus();

        characterOpen = false;
        characterTween?.Kill();

        if (characterPanelCanvasGroup != null)
        {
            characterPanelCanvasGroup.interactable = false;
            characterPanelCanvasGroup.blocksRaycasts = false;
        }

        Sequence sequence = DOTween.Sequence().SetUpdate(true);
        sequence.Join(characterPanelRoot.DOAnchorPos(characterPanelHiddenPosition, collapseDuration).SetEase(Ease.InCubic));
        if (characterPanelCanvasGroup != null)
            sequence.Join(characterPanelCanvasGroup.DOFade(0f, collapseDuration).SetEase(Ease.OutQuad));

        sequence.OnComplete(() =>
        {
            if (characterPanelRoot != null)
            {
                characterPanelRoot.gameObject.SetActive(false);
                characterPanelRoot.anchoredPosition = characterPanelHiddenPosition;
            }

            HideBackdrop();
        });

        characterTween = sequence;
    }

    void ShowStatusPanel()
    {
        if (uiCenterPanelRoot != null)
            uiCenterPanelRoot.gameObject.SetActive(true);
    }

    void HideStatusPanel()
    {
        if (centerPanelView != null && centerPanelView.HasActiveTravelPanel())
            return;

        if (uiCenterPanelRoot != null)
            uiCenterPanelRoot.gameObject.SetActive(false);
    }

    void RestoreBottomUiState()
    {
        if (!pilotOpen && !trainOpen && !mapOpen)
            ShowStatusPanel();
    }

    void OnPilotBtnClick()
    {
        if (characterOpen)
        {
            CharacterSelection.DeselectCurrent();
            HideCharacterPanel(false);
        }

        if (pilotOpen)
        {
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);
            return;
        }

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);

        Expand(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);
    }

    void OnTrainBtnClick()
    {
        if (characterOpen)
        {
            CharacterSelection.DeselectCurrent();
            HideCharacterPanel(false);
        }

        if (trainOpen)
        {
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);
            return;
        }

        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        Expand(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);
    }

    public void OpenMapPanel()
    {
        if (mapPanelRoot == null || mapPanelView == null)
            return;

        TrainController trainController = TrainController.Instance;
        if (trainController == null || trainController.CurrentState != TrainCycleState.Moving)
            return;

        if (mapOpen)
            return;

        if (characterOpen)
        {
            CharacterSelection.DeselectCurrent();
            HideCharacterPanel(false);
        }

        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);

        mapOpen = true;
        RefreshRootButtonsVisibility();
        ShowBackdrop();
        HideStatusPanel();
        mapPanelRoot.gameObject.SetActive(true);
        mapPanelRoot.SetAsLastSibling();
        mapPanelView.Initialize(biomeTravelController, CloseMapPanel, uiAudioRouter);
        centerPanelView?.InitializeTravelPanel(biomeTravelController, mapPanelView);
        mapPanelView.PlayOpen();
    }

    public void CloseMapPanel()
    {
        if (!mapOpen || mapPanelRoot == null || mapPanelView == null)
            return;

        mapOpen = false;
        mapPanelView.PlayClose(() =>
        {
            RefreshRootButtonsVisibility();
            RestoreBottomUiState();
            HideBackdrop();
        });
    }

    void Update()
    {
        if (mapOpen && inputRouter != null && inputRouter.WasMapClosePressed())
            CloseMapPanel();
    }

    void Expand(RectTransform panel, Button button, ref bool isOpen, ref Tween tween)
    {
        if (panel == null || button == null)
            return;

        isOpen = true;
        RefreshRootButtonsVisibility();
        ShowBackdrop();
        HideStatusPanel();
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        PositionPanelRelativeToButton(panel, button, button == pilotButton ? pilotPanelOffset : trainPanelOffset);
        panel.localScale = Vector3.zero;
        tween?.Kill();
        tween = panel.DOScale(Vector3.one, expandDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);
    }

    void Collapse(RectTransform panel, Button button, ref bool isOpen, ref Tween tween)
    {
        if (panel == null || button == null)
            return;

        isOpen = false;
        tween?.Kill();
        tween = panel.DOScale(Vector3.zero, collapseDuration)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                panel.gameObject.SetActive(false);
                if (!mapOpen)
                {
                    RefreshRootButtonsVisibility();
                    RestoreBottomUiState();
                    HideBackdrop();
                }
            });
    }

    void OnDestroy()
    {
        pilotTween?.Kill();
        trainTween?.Kill();
        characterTween?.Kill();
        pilotButtonFadeTween?.Kill();
        trainButtonFadeTween?.Kill();
    }
}
