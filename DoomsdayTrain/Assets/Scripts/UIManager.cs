using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class UIManager : MonoBehaviour
{
    [Header("按钮引用")]
    [SerializeField] private RectTransform pilotBtn;
    [SerializeField] private RectTransform trainBtn;

    [Header("面板预制体")]
    [SerializeField] private GameObject pilotPanelPrefab;
    [SerializeField] private GameObject trainPanelPrefab;

    [Header("面板偏移")]
    [SerializeField] private Vector2 pilotPanelOffset;
    [SerializeField] private Vector2 trainPanelOffset;

    [Header("动画")]
    [SerializeField] private float expandDuration = 0.35f;
    [SerializeField] private float collapseDuration = 0.25f;

    [Header("滑动切换（下1/3）")]
    [SerializeField] private float swipeThreshold = 80f;

    [Header("拖拽旋转（上2/3）")]
    [SerializeField] private float orbitSensitivity = 0.15f;

    private RectTransform pilotPanel;
    private RectTransform trainPanel;
    private bool pilotOpen;
    private bool trainOpen;
    private Tween pilotTween;
    private Tween trainTween;
    private GameObject backdrop;

    private enum DragZone { None, Orbit, Swipe }
    private DragZone dragZone;
    private Vector2 touchStartPos;
    private Vector2 lastMousePos;

    void Start()
    {
        CreateBackdrop();

        EnsureButton(pilotBtn, OnPilotBtnClick);
        EnsureButton(trainBtn, OnTrainBtnClick);

        pilotPanel = SetupPanel(pilotPanelPrefab, pilotBtn, true, pilotPanelOffset);
        trainPanel = SetupPanel(trainPanelPrefab, trainBtn, false, trainPanelOffset);

        WireChild(pilotPanel, "BreakBtn", () => TrainController.Instance.Brake());
        WireChild(pilotPanel, "MapBtn", null);
        WireChild(pilotPanel, "ContinueBtn", () =>
        {
            TrainController.Instance.Resume();
            CloseAll();
        });

        WireChild(trainPanel, "ViewBtn", () => TrainController.Instance.ToggleObservation());
        WireChild(trainPanel, "EditBtn", null);
        WireChild(trainPanel, "OverviewBtn", null);
        WireChild(trainPanel, "CrewBtn", null);
    }

    void CreateBackdrop()
    {
        backdrop = new GameObject("PanelBackdrop");
        backdrop.transform.SetParent(transform, false);
        RectTransform rt = backdrop.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = backdrop.AddComponent<Image>();
        img.color = Color.clear;
        img.raycastTarget = true;

        Button btn = backdrop.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(CloseAll);

        backdrop.SetActive(false);
    }

    RectTransform SetupPanel(GameObject prefab, RectTransform btn, bool isLeft, Vector2 offset)
    {
        GameObject go = Instantiate(prefab, transform);
        RectTransform rt = go.GetComponent<RectTransform>();

        rt.pivot = new Vector2(isLeft ? 0f : 1f, 0.5f);
        rt.anchoredPosition = btn.anchoredPosition + offset;
        rt.localScale = Vector3.zero;
        go.SetActive(false);

        return rt;
    }

    void EnsureButton(RectTransform target, UnityEngine.Events.UnityAction action)
    {
        Button btn = target.gameObject.GetComponent<Button>();
        if (btn == null)
            btn = target.gameObject.AddComponent<Button>();
        btn.onClick.AddListener(action);
    }

    void WireChild(RectTransform panel, string childName, UnityEngine.Events.UnityAction action)
    {
        Transform child = panel.Find(childName);
        if (child == null) return;

        Button btn = child.gameObject.GetComponent<Button>();
        if (btn == null)
            btn = child.gameObject.AddComponent<Button>();

        if (action != null)
            btn.onClick.AddListener(action);
    }

    void CloseAll()
    {
        if (pilotOpen) Collapse(pilotPanel, pilotBtn, ref pilotOpen, ref pilotTween);
        if (trainOpen) Collapse(trainPanel, trainBtn, ref trainOpen, ref trainTween);
    }

    void ShowBackdrop()
    {
        backdrop.SetActive(true);
        backdrop.transform.SetAsLastSibling();
    }

    void HideBackdrop()
    {
        if (!pilotOpen && !trainOpen)
            backdrop.SetActive(false);
    }

    void OnPilotBtnClick()
    {
        if (pilotOpen)
        {
            Collapse(pilotPanel, pilotBtn, ref pilotOpen, ref pilotTween);
            return;
        }
        if (trainOpen)
            Collapse(trainPanel, trainBtn, ref trainOpen, ref trainTween);
        Expand(pilotPanel, pilotBtn, ref pilotOpen, ref pilotTween);
    }

    void OnTrainBtnClick()
    {
        if (trainOpen)
        {
            Collapse(trainPanel, trainBtn, ref trainOpen, ref trainTween);
            return;
        }
        if (pilotOpen)
            Collapse(pilotPanel, pilotBtn, ref pilotOpen, ref pilotTween);
        Expand(trainPanel, trainBtn, ref trainOpen, ref trainTween);
    }

    void Expand(RectTransform panel, RectTransform btn, ref bool isOpen, ref Tween tween)
    {
        isOpen = true;
        btn.gameObject.SetActive(false);
        ShowBackdrop();
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        panel.localScale = Vector3.zero;
        tween?.Kill();
        tween = panel.DOScale(Vector3.one, expandDuration)
            .SetEase(Ease.OutBack)
            .SetUpdate(true);
    }

    void Collapse(RectTransform panel, RectTransform btn, ref bool isOpen, ref Tween tween)
    {
        isOpen = false;
        tween?.Kill();
        tween = panel.DOScale(Vector3.zero, collapseDuration)
            .SetEase(Ease.InBack)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                panel.gameObject.SetActive(false);
                btn.gameObject.SetActive(true);
                HideBackdrop();
            });
    }

    void Update()
    {
        HandleInput();
    }

    void HandleInput()
    {
        if (pilotOpen || trainOpen) return;

        if (Input.GetMouseButtonDown(0))
        {
            touchStartPos = Input.mousePosition;
            lastMousePos = Input.mousePosition;
            // 屏幕下1/3 → 滑动切换，上2/3 → 旋转
            dragZone = (touchStartPos.y < Screen.height / 3f) ? DragZone.Swipe : DragZone.Orbit;
        }
        else if (Input.GetMouseButton(0) && dragZone == DragZone.Orbit)
        {
            Vector2 current = Input.mousePosition;
            Vector2 delta = current - lastMousePos;
            lastMousePos = current;

            if (delta.sqrMagnitude > 0.01f)
            {
                var cam = TrainController.Instance.GetCamera();
                if (cam != null)
                    cam.Orbit(delta.x * orbitSensitivity, delta.y * orbitSensitivity);
            }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            if (dragZone == DragZone.Swipe)
            {
                float dx = Input.mousePosition.x - touchStartPos.x;
                if (Mathf.Abs(dx) >= swipeThreshold)
                {
                    var tc = TrainController.Instance;
                    int next = tc.CurrentCarIndex + (dx < 0 ? 1 : -1);
                    next = Mathf.Clamp(next, 0, tc.CarCount - 1);
                    tc.SwitchCar(next);
                }
            }
            dragZone = DragZone.None;
        }
    }

    void OnDestroy()
    {
        pilotTween?.Kill();
        trainTween?.Kill();
    }
}
