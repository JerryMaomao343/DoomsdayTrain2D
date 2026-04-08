using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private RectTransform pilotBtn;
    [SerializeField] private RectTransform trainBtn;

    [Header("Panel Prefabs")]
    [SerializeField] private GameObject pilotPanelPrefab;
    [SerializeField] private GameObject trainPanelPrefab;

    [Header("Panel Offsets")]
    [SerializeField] private Vector2 pilotPanelOffset;
    [SerializeField] private Vector2 trainPanelOffset;

    [Header("Animation")]
    [SerializeField] private float expandDuration = 0.35f;
    [SerializeField] private float collapseDuration = 0.25f;

    private RectTransform pilotPanelRoot;
    private RectTransform trainPanelRoot;
    private PilotPanelView pilotPanelView;
    private TrainPanelView trainPanelView;
    private bool pilotOpen;
    private bool trainOpen;
    private Tween pilotTween;
    private Tween trainTween;
    private GameObject backdrop;

    public bool IsAnyPanelOpen => pilotOpen || trainOpen;

    void Start()
    {
        CreateBackdrop();
        EnsureButton(pilotBtn, OnPilotBtnClick);
        EnsureButton(trainBtn, OnTrainBtnClick);

        pilotPanelRoot = InstantiatePanel<PilotPanelView>(pilotPanelPrefab, pilotBtn, true, pilotPanelOffset, out pilotPanelView);
        trainPanelRoot = InstantiatePanel<TrainPanelView>(trainPanelPrefab, trainBtn, false, trainPanelOffset, out trainPanelView);

        WirePilotPanel();
        WireTrainPanel();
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
        backdropButton.onClick.AddListener(CloseAll);

        backdrop.SetActive(false);
    }

    RectTransform InstantiatePanel<TView>(GameObject prefab, RectTransform buttonRoot, bool isLeftAligned, Vector2 offset, out TView panelView)
        where TView : Component
    {
        panelView = null;
        if (prefab == null || buttonRoot == null)
            return null;

        GameObject panelObject = Instantiate(prefab, transform);
        panelView = panelObject.GetComponent<TView>();
        if (panelView == null)
        {
            panelView = panelObject.AddComponent<TView>();
            Debug.LogWarning($"{prefab.name} was missing {typeof(TView).Name}. Added it at runtime.", panelObject);
        }

        RectTransform panelRect = panelObject.GetComponent<RectTransform>();
        if (panelRect == null)
            return null;

        panelRect.pivot = new Vector2(isLeftAligned ? 0f : 1f, 0.5f);
        panelRect.anchoredPosition = buttonRoot.anchoredPosition + offset;
        panelRect.localScale = Vector3.zero;
        panelObject.SetActive(false);
        return panelRect;
    }

    void WirePilotPanel()
    {
        if (pilotPanelView == null)
            return;

        EnsureButton(pilotPanelView.BrakeButton, () => TrainController.Instance?.Brake());
        EnsureButton(pilotPanelView.MapButton, null);
        EnsureButton(pilotPanelView.ContinueButton, () =>
        {
            TrainController.Instance?.Resume();
            CloseAll();
        });
    }

    void WireTrainPanel()
    {
        if (trainPanelView == null)
            return;

        EnsureButton(trainPanelView.ViewButton, () => TrainController.Instance?.ToggleObservation());
        EnsureButton(trainPanelView.EditButton, null);
        EnsureButton(trainPanelView.OverviewButton, null);
        EnsureButton(trainPanelView.CrewButton, null);
    }

    void EnsureButton(Component target, UnityEngine.Events.UnityAction action)
    {
        if (target == null)
            return;

        Button button = target.GetComponent<Button>();
        if (button == null)
            button = target.gameObject.AddComponent<Button>();

        if (action != null)
            button.onClick.AddListener(action);
    }

    void CloseAll()
    {
        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotBtn, ref pilotOpen, ref pilotTween);

        if (trainOpen)
            Collapse(trainPanelRoot, trainBtn, ref trainOpen, ref trainTween);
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
        if (backdrop != null && !pilotOpen && !trainOpen)
            backdrop.SetActive(false);
    }

    void OnPilotBtnClick()
    {
        if (pilotOpen)
        {
            Collapse(pilotPanelRoot, pilotBtn, ref pilotOpen, ref pilotTween);
            return;
        }

        if (trainOpen)
            Collapse(trainPanelRoot, trainBtn, ref trainOpen, ref trainTween);

        Expand(pilotPanelRoot, pilotBtn, ref pilotOpen, ref pilotTween);
    }

    void OnTrainBtnClick()
    {
        if (trainOpen)
        {
            Collapse(trainPanelRoot, trainBtn, ref trainOpen, ref trainTween);
            return;
        }

        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotBtn, ref pilotOpen, ref pilotTween);

        Expand(trainPanelRoot, trainBtn, ref trainOpen, ref trainTween);
    }

    void Expand(RectTransform panel, RectTransform button, ref bool isOpen, ref Tween tween)
    {
        if (panel == null || button == null)
            return;

        isOpen = true;
        button.gameObject.SetActive(false);
        ShowBackdrop();
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        panel.localScale = Vector3.zero;
        tween?.Kill();
        tween = panel.DOScale(Vector3.one, expandDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);
    }

    void Collapse(RectTransform panel, RectTransform button, ref bool isOpen, ref Tween tween)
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
                button.gameObject.SetActive(true);
                HideBackdrop();
            });
    }

    void OnDestroy()
    {
        pilotTween?.Kill();
        trainTween?.Kill();
    }
}
