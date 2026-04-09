using UnityEngine;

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

        if (panelMenu != null && panelMenu.IsAnyPanelOpen)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            touchStartPos = Input.mousePosition;
            lastMousePos = touchStartPos;
            dragZone = touchStartPos.y < Screen.height / 3f ? DragZone.Swipe : DragZone.Orbit;
            panAtLimit = false;
            swipeAccum = 0f;
            return;
        }

        if (Input.GetMouseButton(0))
        {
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
                    bool clamped = trainController.PanObserve(-delta.x * panSensitivity);
                    if (clamped)
                    {
                        panAtLimit = true;
                        swipeAccum += delta.x;
                    }
                    else
                    {
                        panAtLimit = false;
                        swipeAccum = 0f;
                    }
                }
            }

            return;
        }

        if (!Input.GetMouseButtonUp(0))
            return;

        if (dragZone == DragZone.Swipe)
        {
            if (trainController.IsObserving)
            {
                if (panAtLimit && Mathf.Abs(swipeAccum) >= swipeThreshold)
                {
                    int direction = swipeAccum > 0f ? 1 : -1;
                    trainController.TryPanSwitchCar(direction);
                }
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
