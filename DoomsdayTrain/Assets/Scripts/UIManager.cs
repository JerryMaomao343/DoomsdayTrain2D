using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Buttons")]
    [SerializeField] private Button pilotButton;
    [SerializeField] private Button trainButton;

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
        BindButton(pilotButton, OnPilotBtnClick);
        BindButton(trainButton, OnTrainBtnClick);

        pilotPanelRoot = InstantiatePanel<PilotPanelView>(pilotPanelPrefab, pilotButton, true, pilotPanelOffset, out pilotPanelView);
        trainPanelRoot = InstantiatePanel<TrainPanelView>(trainPanelPrefab, trainButton, false, trainPanelOffset, out trainPanelView);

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

        RectTransform buttonRoot = button.transform as RectTransform;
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

        BindButton(pilotPanelView.BrakeButton, () => TrainController.Instance?.Brake());
        BindButton(pilotPanelView.MapButton, null);
        BindButton(pilotPanelView.ContinueButton, () =>
        {
            TrainController.Instance?.Resume();
            CloseAll();
        });
    }

    void WireTrainPanel()
    {
        if (trainPanelView == null)
            return;

        BindButton(trainPanelView.ViewButton, () => TrainController.Instance?.ToggleObservation());
        BindButton(trainPanelView.EditButton, null);
        BindButton(trainPanelView.OverviewButton, null);
        BindButton(trainPanelView.CrewButton, null);
    }

    void BindButton(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button == null)
            return;

        if (action != null)
            button.onClick.AddListener(action);
    }

    void CloseAll()
    {
        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);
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
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);
            return;
        }

        if (trainOpen)
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);

        Expand(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);
    }

    void OnTrainBtnClick()
    {
        if (trainOpen)
        {
            Collapse(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);
            return;
        }

        if (pilotOpen)
            Collapse(pilotPanelRoot, pilotButton, ref pilotOpen, ref pilotTween);

        Expand(trainPanelRoot, trainButton, ref trainOpen, ref trainTween);
    }

    void Expand(RectTransform panel, Button button, ref bool isOpen, ref Tween tween)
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
