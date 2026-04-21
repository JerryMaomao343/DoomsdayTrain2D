using UnityEngine;
using UnityEngine.EventSystems;

public class TrainCameraInput : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrainController trainController;
    [SerializeField] private UIManager panelMenu;

    [Header("Swipe")]
    [SerializeField] private float swipeThreshold = 80f;

    [Header("Orbit")]
    [SerializeField] private float orbitSensitivity = 0.25f;

    [Header("Observe Pan")]
    [SerializeField] private float panSensitivity = 0.05f;

    [Header("Click")]
    [SerializeField] private float clickThreshold = 8f;

    private enum DragZone
    {
        None,
        Orbit,
        Swipe
    }

    private DragZone dragZone;
    private Vector2 touchStartPos;
    private Vector2 lastMousePos;
    private bool panAtLimit;
    private float swipeAccum;
    private int observeLimitDirectionAtDragStart;
    private int observeOverflowDirection;

    void Reset()
    {
        CacheReferences();
    }

    void Awake()
    {
        CacheReferences();
    }

    void Update()
    {
        HandleInput();
    }

    void HandleInput()
    {
        if (trainController == null)
            return;

        bool hasBlockingMenuOpen = panelMenu != null && panelMenu.HasBlockingMenuOpen;
        bool isCharacterFocusActive = trainController.IsCharacterFocusActive;

        if (hasBlockingMenuOpen)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            touchStartPos = Input.mousePosition;
            lastMousePos = touchStartPos;
            dragZone = isCharacterFocusActive
                ? DragZone.None
                : (touchStartPos.y < Screen.height / 3f ? DragZone.Swipe : DragZone.Orbit);
            panAtLimit = false;
            swipeAccum = 0f;
            observeOverflowDirection = 0;
            observeLimitDirectionAtDragStart = trainController.IsObserving
                ? trainController.ObservePanLimitDirection
                : 0;
            return;
        }

        if (Input.GetMouseButton(0))
        {
            if (dragZone == DragZone.None)
                return;

            Vector2 current = Input.mousePosition;
            Vector2 delta = current - lastMousePos;
            lastMousePos = current;

            if (dragZone == DragZone.Orbit)
            {
                if (delta.sqrMagnitude > 0.01f)
                {
                    CameraTrainFollow cameraFollow = trainController.GetCamera();
                    if (cameraFollow != null)
                        cameraFollow.Orbit(delta.x * orbitSensitivity, delta.y * orbitSensitivity);
                }
            }
            else if (dragZone == DragZone.Swipe && trainController.IsObserving)
            {
                if (Mathf.Abs(delta.x) > 0.01f)
                {
                    float panDelta = -delta.x * panSensitivity;
                    bool clamped = trainController.PanObserve(panDelta);
                    if (clamped)
                    {
                        int currentLimitDirection = trainController.ObservePanLimitDirection;
                        int panDirection = panDelta > 0f ? 1 : -1;
                        bool startedAtSameLimit = observeLimitDirectionAtDragStart != 0 &&
                            observeLimitDirectionAtDragStart == currentLimitDirection;
                        bool pushingPastLimit = currentLimitDirection != 0 &&
                            panDirection == currentLimitDirection;

                        if (startedAtSameLimit && pushingPastLimit)
                        {
                            panAtLimit = true;
                            observeOverflowDirection = currentLimitDirection;
                            swipeAccum += Mathf.Abs(delta.x);
                        }
                        else
                        {
                            panAtLimit = false;
                            swipeAccum = 0f;
                            observeOverflowDirection = 0;
                        }
                    }
                    else
                    {
                        panAtLimit = false;
                        swipeAccum = 0f;
                        observeOverflowDirection = 0;
                    }
                }
            }

            return;
        }

        if (!Input.GetMouseButtonUp(0))
            return;

        float dragDistance = Vector2.Distance((Vector2)Input.mousePosition, touchStartPos);
        if (dragDistance < clickThreshold)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                dragZone = DragZone.None;
                return;
            }

            CameraTrainFollow cameraFollow = trainController.GetCamera();
            Camera renderCamera = cameraFollow != null ? cameraFollow.GetRenderCamera() : null;
            if (renderCamera == null)
                return;

            Ray ray = renderCamera.ScreenPointToRay(Input.mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                CharacterSelection character = hit.collider.GetComponentInParent<CharacterSelection>();
                if (character != null)
                {
                    CharacterSelection.Select(character);
                    panelMenu?.ShowCharacterPanel(character);
                    dragZone = DragZone.None;
                    return;
                }
            }

            CharacterSelection.DeselectCurrent();
            panelMenu?.HideCharacterPanel();
            dragZone = DragZone.None;
            return;
        }

        if (isCharacterFocusActive)
        {
            dragZone = DragZone.None;
            return;
        }

        if (dragZone == DragZone.Swipe)
        {
            if (trainController.IsObserving)
            {
                if (panAtLimit && observeOverflowDirection != 0 && swipeAccum >= swipeThreshold)
                    trainController.TryPanSwitchCar(observeOverflowDirection);
            }
            else
            {
                float deltaX = Input.mousePosition.x - touchStartPos.x;
                if (Mathf.Abs(deltaX) >= swipeThreshold)
                {
                    int nextIndex = trainController.CurrentCarIndex + (deltaX < 0f ? 1 : -1);
                    trainController.SwitchCar(nextIndex);
                }
            }
        }

        dragZone = DragZone.None;
    }

    void CacheReferences()
    {
        if (panelMenu == null)
            panelMenu = GetComponent<UIManager>();

        if (trainController == null)
            trainController = TrainController.Instance;
    }
}
