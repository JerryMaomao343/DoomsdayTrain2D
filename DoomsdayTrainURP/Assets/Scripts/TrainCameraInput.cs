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

    private enum DragZone
    {
        None,
        Orbit,
        Swipe
    }

    private DragZone dragZone;
    private Vector2 touchStartPos;
    private Vector2 lastMousePos;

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
            return;
        }

        if (Input.GetMouseButton(0) && dragZone == DragZone.Orbit)
        {
            Vector2 current = Input.mousePosition;
            Vector2 delta = current - lastMousePos;
            lastMousePos = current;

            if (delta.sqrMagnitude > 0.01f)
            {
                CameraTrainFollow cameraFollow = trainController.GetCamera();
                if (cameraFollow != null)
                    cameraFollow.Orbit(delta.x * orbitSensitivity, delta.y * orbitSensitivity);
            }

            return;
        }

        if (!Input.GetMouseButtonUp(0))
            return;

        if (dragZone == DragZone.Swipe)
        {
            float deltaX = Input.mousePosition.x - touchStartPos.x;
            if (Mathf.Abs(deltaX) >= swipeThreshold)
            {
                int nextIndex = trainController.CurrentCarIndex + (deltaX < 0f ? 1 : -1);
                trainController.SwitchCar(nextIndex);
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
