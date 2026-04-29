using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainCameraController2D : MonoBehaviour
    {
        [Header("Observation Camera")]
        [SerializeField] private Vector3 observeOffset = new(0.35f, 1.15f, 0f);
        [SerializeField, Min(0.01f)] private float observeDuration = 0.6f;
        [SerializeField, Min(0.01f)] private float observeOrthographicSize = 7f;
        [SerializeField, Min(0.1f)] private float observePanWidth = 6f;
        [SerializeField, Min(0.1f)] private float observePanLength = 7f;
        [SerializeField, Min(0.01f)] private float observeDragSensitivity = 500f;
        [SerializeField, Min(0.01f)] private float observePanSmoothTime = 0.15f;
        [SerializeField] private Color observeBoundsGizmoColor = new(1f, 0.2f, 0.2f, 0.9f);

        [Header("Overview Camera")]
        [SerializeField, Min(0.1f)] private float overviewPanWidth = 18f;
        [SerializeField, Min(0f)] private float overviewPanLengthPadding = 0f;
        [SerializeField, Min(0.01f)] private float overviewDragSensitivity = 500f;
        [SerializeField, Min(0.01f)] private float overviewPanSmoothTime = 0.15f;
        [SerializeField] private Vector2 overviewIsometricAxisA = new(2f, 1f);
        [SerializeField] private Vector2 overviewIsometricAxisB = new(-2f, 1f);
        [SerializeField] private Color overviewBoundsGizmoColor = new(1f, 0.2f, 0.2f, 0.9f);
        [SerializeField, Min(0.01f)] private float panRubberBandStrength = 1f;

        [Header("Driving Camera Shake")]
        [SerializeField] private bool enableDrivingShake = true;
        [SerializeField] private Vector2 drivingShakeAmplitude = new(0.045f, 0.028f);
        [SerializeField, Min(0.01f)] private float drivingShakeFrequency = 7.5f;
        [SerializeField, Min(0.01f)] private float drivingShakeSecondaryFrequency = 13.5f;
        [SerializeField, Min(0.01f)] private float drivingShakeBlendSpeed = 6f;

        private TrainRuntimeRefs2D runtimeRefs;
        private Camera observeCamera;
        private GroundChunkScroller2D groundScroller;
        private Transform observedCarriage;
        private IsometricPanBounds2D overviewBounds;
        private IsometricPanBounds2D observationBounds;
        private Tween cameraMoveTween;
        private Tween cameraSizeTween;
        private Vector3 cachedOverviewCameraPosition;
        private Quaternion cachedOverviewCameraRotation;
        private float cachedOverviewOrthographicSize;
        private bool hasOverviewSnapshot;
        private Vector3 targetCameraPosition;
        private Vector3 targetCameraVelocity;
        private Vector3 dragStartCameraPosition;
        private Vector2 lastPointerScreenPosition;
        private bool hasTargetCameraPosition;
        private bool isDragging;
        private bool suppressMousePanUntilRelease;
        private bool isObserving;
        private Vector3 currentShakeOffset;
        private float drivingShakeBlend;
        private float drivingShakeSeed;

        public bool IsObserving => isObserving;

        private void Reset()
        {
            AutoBind();
            RebuildBounds();
        }

        private void OnValidate()
        {
            AutoBind();
            RebuildBounds();
        }

        private void Awake()
        {
            AutoBind();
            RebuildBounds();
            SyncTargetToCurrentCamera(force: true);
            drivingShakeSeed = Random.value * 100f;
        }

        private void Update()
        {
            RemoveCurrentShakeOffset();
            CacheSceneReferences();
            HandlePanInput();
            UpdatePanSmoothing();
            ApplyDrivingShake();
        }

        public void SetRuntimeRefs(TrainRuntimeRefs2D refs)
        {
            runtimeRefs = refs;
            CacheSceneReferences();
            RebuildBounds();
            if (Application.isPlaying)
            {
                SyncTargetToCurrentCamera(force: true);
            }
        }

        public void RefreshBounds()
        {
            RebuildBounds();
        }

        public void EnterObservation(Transform carriage)
        {
            CacheSceneReferences();
            if (observeCamera == null || carriage == null)
            {
                return;
            }

            observedCarriage = carriage;
            CacheOverviewSnapshot();
            isObserving = true;
            isDragging = false;
            suppressMousePanUntilRelease = false;
            RebuildBounds();
            KillCameraTweens();

            Vector3 targetPosition = ResolveCarriageCenter(carriage) + observeOffset;
            targetPosition.z = cachedOverviewCameraPosition.z;

            targetCameraPosition = targetPosition;
            hasTargetCameraPosition = true;
            targetCameraVelocity = Vector3.zero;

            cameraMoveTween = observeCamera.transform
                .DOMove(targetPosition, observeDuration)
                .SetEase(Ease.OutCubic);

            cameraSizeTween = DOTween.To(
                    () => observeCamera.orthographicSize,
                    value => observeCamera.orthographicSize = value,
                    observeOrthographicSize,
                    observeDuration)
                .SetEase(Ease.OutCubic);
        }

        public void ExitObservation()
        {
            CacheSceneReferences();
            if (observeCamera == null)
            {
                isObserving = false;
                observedCarriage = null;
                return;
            }

            isObserving = false;
            observedCarriage = null;
            isDragging = false;
            suppressMousePanUntilRelease = false;
            RebuildBounds();

            Vector3 targetPosition = observeCamera.transform.position;
            if (TryGetOverviewBounds(out IsometricPanBounds2D bounds))
            {
                targetPosition = bounds.Clamp(hasOverviewSnapshot ? cachedOverviewCameraPosition : targetPosition);
                targetPosition.z = observeCamera.transform.position.z;
            }

            targetCameraPosition = targetPosition;
            hasTargetCameraPosition = true;
            targetCameraVelocity = Vector3.zero;

            KillCameraTweens();
            cameraMoveTween = observeCamera.transform
                .DOMove(targetPosition, observeDuration)
                .SetEase(Ease.OutCubic);

            float targetSize = hasOverviewSnapshot ? cachedOverviewOrthographicSize : observeCamera.orthographicSize;
            cameraSizeTween = DOTween.To(
                    () => observeCamera.orthographicSize,
                    value => observeCamera.orthographicSize = value,
                    targetSize,
                    observeDuration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() =>
                {
                    if (observeCamera != null && hasOverviewSnapshot)
                    {
                        observeCamera.transform.rotation = cachedOverviewCameraRotation;
                    }
                });
        }

        public void SnapOverviewTargetToCurrent()
        {
            CacheSceneReferences();
            RebuildBounds();
            SyncTargetToCurrentCamera(force: true);
            ClampTargetToActiveBounds();
        }

        private void AutoBind()
        {
            runtimeRefs ??= GetComponent<TrainRuntimeRefs2D>();
            CacheSceneReferences();
        }

        private void CacheSceneReferences()
        {
            runtimeRefs ??= GetComponent<TrainRuntimeRefs2D>();
            observeCamera = runtimeRefs != null ? runtimeRefs.ObserveCamera : observeCamera;
            groundScroller = runtimeRefs != null ? runtimeRefs.GroundScroller : groundScroller;

            if (observeCamera == null)
            {
                observeCamera = Camera.main;
                if (observeCamera == null)
                {
                    observeCamera = FindObjectOfType<Camera>(true);
                }
            }

            if (groundScroller == null)
            {
                groundScroller = FindObjectOfType<GroundChunkScroller2D>(true);
            }
        }

        private void CacheOverviewSnapshot()
        {
            if (observeCamera == null)
            {
                return;
            }

            RebuildBounds();
            cachedOverviewCameraPosition = observeCamera.transform.position;
            if (TryGetOverviewBounds(out IsometricPanBounds2D bounds))
            {
                cachedOverviewCameraPosition = bounds.Clamp(cachedOverviewCameraPosition);
            }

            cachedOverviewCameraRotation = observeCamera.transform.rotation;
            cachedOverviewOrthographicSize = observeCamera.orthographicSize;
            hasOverviewSnapshot = true;
        }

        private void HandlePanInput()
        {
            if (!TryGetActiveBounds(out _))
            {
                EndPan();
                return;
            }

            if (Input.touchCount > 0)
            {
                HandleTouchPan(Input.GetTouch(0));
                return;
            }

            HandleMousePan();
        }

        private void HandleTouchPan(Touch touch)
        {
            if (touch.phase == TouchPhase.Began)
            {
                if (IsPointerOverUI(touch.fingerId))
                {
                    isDragging = false;
                    return;
                }

                BeginPan(touch.position);
                return;
            }

            if (!isDragging)
            {
                return;
            }

            if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
            {
                Vector2 screenDelta = touch.position - lastPointerScreenPosition;
                lastPointerScreenPosition = touch.position;
                if (screenDelta.sqrMagnitude > Mathf.Epsilon)
                {
                    ApplyPanDelta(screenDelta);
                }

                return;
            }

            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                EndPan();
            }
        }

        private void HandleMousePan()
        {
            if (Input.GetMouseButtonDown(0))
            {
                if (IsPointerOverUI())
                {
                    suppressMousePanUntilRelease = true;
                    isDragging = false;
                    return;
                }

                suppressMousePanUntilRelease = false;
                BeginPan(Input.mousePosition);
            }

            if (!Input.GetMouseButton(0))
            {
                if (isDragging)
                {
                    EndPan();
                }

                if (Input.GetMouseButtonUp(0))
                {
                    suppressMousePanUntilRelease = false;
                }

                return;
            }

            if (!suppressMousePanUntilRelease && !isDragging)
            {
                if (IsPointerOverUI())
                {
                    suppressMousePanUntilRelease = true;
                    return;
                }

                BeginPan(Input.mousePosition);
            }

            if (suppressMousePanUntilRelease || !isDragging)
            {
                return;
            }

            Vector2 currentPointerPosition = Input.mousePosition;
            Vector2 mouseDelta = currentPointerPosition - lastPointerScreenPosition;
            lastPointerScreenPosition = currentPointerPosition;
            if (mouseDelta.sqrMagnitude > Mathf.Epsilon)
            {
                ApplyPanDelta(mouseDelta);
            }
        }

        private void BeginPan(Vector2 pointerScreenPosition)
        {
            if (observeCamera == null)
            {
                return;
            }

            KillCameraTweens();
            SyncTargetToCurrentCamera(force: false);
            dragStartCameraPosition = targetCameraPosition;
            lastPointerScreenPosition = pointerScreenPosition;
            isDragging = true;
        }

        private void EndPan()
        {
            if (!isDragging)
            {
                return;
            }

            isDragging = false;
            lastPointerScreenPosition = Vector2.zero;
            ClampTargetToActiveBounds();
        }

        private void ApplyPanDelta(Vector2 screenDelta)
        {
            if (observeCamera == null)
            {
                return;
            }

            SyncTargetToCurrentCamera(force: false);
            float pixelsToWorld = (observeCamera.orthographicSize * 2f) / Mathf.Max(1f, Screen.height);
            float dragSensitivity = isObserving ? observeDragSensitivity : overviewDragSensitivity;
            Vector3 worldDelta = new Vector3(-screenDelta.x * pixelsToWorld, -screenDelta.y * pixelsToWorld, 0f) * dragSensitivity;
            targetCameraPosition += worldDelta;
            hasTargetCameraPosition = true;
        }

        private void UpdatePanSmoothing()
        {
            if (observeCamera == null || !hasTargetCameraPosition)
            {
                return;
            }

            if (cameraMoveTween != null && cameraMoveTween.active)
            {
                return;
            }

            if (!TryGetActiveBounds(out IsometricPanBounds2D activeBounds))
            {
                return;
            }

            Vector3 currentPosition = observeCamera.transform.position;
            Vector3 desiredPosition = isDragging
                ? activeBounds.ApplyRubberBand(dragStartCameraPosition, targetCameraPosition, panRubberBandStrength, observeCamera.orthographicSize * 2f)
                : activeBounds.Clamp(targetCameraPosition);

            desiredPosition.z = currentPosition.z;
            float smoothTime = isObserving ? observePanSmoothTime : overviewPanSmoothTime;
            observeCamera.transform.position = Vector3.SmoothDamp(
                currentPosition,
                desiredPosition,
                ref targetCameraVelocity,
                smoothTime);
        }

        private void RemoveCurrentShakeOffset()
        {
            if (observeCamera == null || currentShakeOffset.sqrMagnitude <= 0.0000001f)
            {
                return;
            }

            observeCamera.transform.position -= currentShakeOffset;
            currentShakeOffset = Vector3.zero;
        }

        private void ApplyDrivingShake()
        {
            if (observeCamera == null)
            {
                return;
            }

            float targetBlend = enableDrivingShake && groundScroller != null && groundScroller.IsMoving ? 1f : 0f;
            drivingShakeBlend = Mathf.MoveTowards(
                drivingShakeBlend,
                targetBlend,
                drivingShakeBlendSpeed * Time.deltaTime);

            if (drivingShakeBlend <= 0.0001f)
            {
                currentShakeOffset = Vector3.zero;
                return;
            }

            float time = Time.time;
            float x = Mathf.Sin((time + drivingShakeSeed) * drivingShakeFrequency)
                + Mathf.Sin((time + drivingShakeSeed * 0.37f) * drivingShakeSecondaryFrequency) * 0.35f;
            float y = Mathf.Cos((time + drivingShakeSeed * 0.61f) * drivingShakeFrequency * 0.83f)
                + Mathf.Sin((time + drivingShakeSeed * 0.19f) * drivingShakeSecondaryFrequency * 1.17f) * 0.3f;

            currentShakeOffset = new Vector3(
                x * drivingShakeAmplitude.x,
                y * drivingShakeAmplitude.y,
                0f) * drivingShakeBlend;

            observeCamera.transform.position += currentShakeOffset;
        }

        private void SyncTargetToCurrentCamera(bool force)
        {
            if (observeCamera == null)
            {
                return;
            }

            if (force || !hasTargetCameraPosition || !isDragging)
            {
                targetCameraPosition = observeCamera.transform.position;
                hasTargetCameraPosition = true;
            }
        }

        private void ClampTargetToActiveBounds()
        {
            if (!hasTargetCameraPosition || !TryGetActiveBounds(out IsometricPanBounds2D activeBounds))
            {
                return;
            }

            targetCameraPosition = activeBounds.Clamp(targetCameraPosition);
        }

        private bool TryGetActiveBounds(out IsometricPanBounds2D activeBounds)
        {
            activeBounds = isObserving ? observationBounds : overviewBounds;
            return activeBounds != null && activeBounds.IsValid;
        }

        private bool TryGetOverviewBounds(out IsometricPanBounds2D bounds)
        {
            bounds = overviewBounds;
            return bounds != null && bounds.IsValid;
        }

        private void RebuildBounds()
        {
            Transform overviewBoundsSpace = runtimeRefs != null && runtimeRefs.OverviewBoundsSpace != null
                ? runtimeRefs.OverviewBoundsSpace
                : transform;

            Renderer[] trainRenderers = GetComponentsInChildren<Renderer>(true);
            if (!IsometricPanBounds2D.TryCreateOverview(
                    trainRenderers,
                    overviewBoundsSpace.position,
                    overviewIsometricAxisA,
                    overviewIsometricAxisB,
                    overviewPanWidth,
                    overviewPanLengthPadding,
                    out overviewBounds))
            {
                overviewBounds = null;
            }

            if (!IsometricPanBounds2D.TryCreateObservation(
                    trainRenderers,
                    overviewIsometricAxisA,
                    overviewIsometricAxisB,
                    observePanWidth,
                    observePanLength,
                    out observationBounds))
            {
                observationBounds = null;
            }
        }

        private void KillCameraTweens()
        {
            if (cameraMoveTween != null && cameraMoveTween.active)
            {
                cameraMoveTween.Kill();
            }

            if (cameraSizeTween != null && cameraSizeTween.active)
            {
                cameraSizeTween.Kill();
            }
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static bool IsPointerOverUI(int fingerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
        }

        private static Vector3 ResolveCarriageCenter(Transform carriage)
        {
            if (carriage == null)
            {
                return Vector3.zero;
            }

            Renderer[] renderers = carriage.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return carriage.position;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer != null)
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return bounds.center;
        }

        private void OnDestroy()
        {
            KillCameraTweens();
        }

        private void OnDrawGizmos()
        {
            DrawBoundsGizmos();
        }

        private void OnDrawGizmosSelected()
        {
            DrawBoundsGizmos();
        }

        private void DrawBoundsGizmos()
        {
            RebuildBounds();
            DrawBoundsGizmo(overviewBounds, overviewBoundsGizmoColor);
            DrawBoundsGizmo(observationBounds, observeBoundsGizmoColor);
        }

        private static void DrawBoundsGizmo(IsometricPanBounds2D bounds, Color color)
        {
            if (bounds == null || !bounds.IsValid)
            {
                return;
            }

            Vector3[] corners = bounds.GetGizmoCorners();
            if (corners.Length < 4)
            {
                return;
            }

            Gizmos.color = color;
            Gizmos.DrawLine(corners[0], corners[1]);
            Gizmos.DrawLine(corners[1], corners[2]);
            Gizmos.DrawLine(corners[2], corners[3]);
            Gizmos.DrawLine(corners[3], corners[0]);
        }
    }
}
