using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainRuntimeController2D : MonoBehaviour
    {
        public event Action<bool> ObservationStateChanged;

        [Header("References")]
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private TrainCarShakeController2D shakeController;
        [SerializeField] private Camera observeCamera;
        [SerializeField] private Transform observedCarriage;

        [Header("Observe Camera")]
        [SerializeField] private Vector3 observeOffset = new(0.35f, 1.15f, 0f);
        [SerializeField, Min(0.01f)] private float observeDuration = 0.35f;
        [SerializeField, Min(0.01f)] private float observeOrthographicSize = 4.25f;
        
        [Header("Overview Pan")]
        [SerializeField] private Transform overviewBoundsSpace;
        [SerializeField, Min(0.1f)] private float overviewPanWidth = 18f;
        [SerializeField, Min(0f)] private float overviewPanLengthPadding = 0f;
        [SerializeField, Min(0.01f)] private float overviewDragSensitivity = 1f;
        [SerializeField, Min(0.01f)] private float overviewPanSmoothTime = 0.12f;
        [SerializeField] private Vector2 overviewIsometricAxisA = new(2f, 1f);
        [SerializeField] private Vector2 overviewIsometricAxisB = new(-2f, 1f);
        [SerializeField] private Color overviewBoundsGizmoColor = new(1f, 0.2f, 0.2f, 0.9f);

        private TrainCarObserver2D activeObserver;
        private Vector3 cachedCameraPosition;
        private Quaternion cachedCameraRotation;
        private float cachedOrthographicSize;
        private bool hasCameraSnapshot;
        private Tween cameraMoveTween;
        private Tween cameraSizeTween;
        private bool hasOverviewBoundsCache;
        private Vector2 overviewLocalCenter;
        private Vector2 overviewLocalSize;
        private Vector3 overviewBoundsOriginWorld;
        private Vector2 overviewAxisA = new(0.8944272f, 0.4472136f);
        private Vector2 overviewAxisB = new(-0.8944272f, 0.4472136f);
        private Vector3 overviewPanVelocity;
        private Vector3 overviewTargetCameraPosition;
        private bool hasOverviewTargetCameraPosition;

        public bool IsMoving
        {
            get
            {
                CacheReferences();
                return groundScroller != null && groundScroller.IsMoving;
            }
        }
        public bool IsObserving { get; private set; }
        public Transform ObservedCarriage => observedCarriage;

        private void Reset()
        {
            CacheReferences();
            RebuildOverviewBoundsCache();
        }

        private void OnValidate()
        {
            CacheReferences();
            RebuildOverviewBoundsCache();
        }

        private void Awake()
        {
            CacheReferences();
            RebuildOverviewBoundsCache();
            SyncOverviewTargetCameraPosition();
        }

        private void Update()
        {
            HandleOverviewPanInput();
            UpdateOverviewPanSmoothing();
        }

        public void Brake()
        {
            CacheReferences();
            groundScroller?.Pause();
            shakeController?.SetMotionBlend(0f);
        }

        public void Resume()
        {
            CacheReferences();
            groundScroller?.Resume();
            shakeController?.SetMotionBlend(1f);
        }

        public void ToggleObservation()
        {
            if (IsObserving)
            {
                ExitObservation();
            }
            else
            {
                EnterObservation();
            }
        }

        public void ExitObservation()
        {
            if (!IsObserving)
            {
                return;
            }

            IsObserving = false;
            ObservationStateChanged?.Invoke(false);
            activeObserver?.SetOpaque();
            activeObserver = null;

            if (observeCamera == null || !hasCameraSnapshot)
            {
                return;
            }

            Vector3 targetPosition = ClampOverviewCameraPosition(cachedCameraPosition);
            overviewTargetCameraPosition = targetPosition;
            hasOverviewTargetCameraPosition = true;
            overviewPanVelocity = Vector3.zero;
            cameraMoveTween?.Kill();
            cameraSizeTween?.Kill();
            cameraMoveTween = observeCamera.transform.DOMove(targetPosition, observeDuration).SetEase(Ease.OutCubic);
            cameraSizeTween = DOTween.To(
                    () => observeCamera.orthographicSize,
                    value => observeCamera.orthographicSize = value,
                    cachedOrthographicSize,
                    observeDuration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() =>
                {
                    if (observeCamera != null)
                    {
                        observeCamera.transform.rotation = cachedCameraRotation;
                    }
                });
        }

        private void EnterObservation()
        {
            CacheReferences();
            if (observeCamera == null)
            {
                return;
            }

            observedCarriage = ResolveObservedCarriage();
            if (observedCarriage == null)
            {
                return;
            }

            activeObserver = observedCarriage.GetComponent<TrainCarObserver2D>();
            if (activeObserver == null)
            {
                activeObserver = observedCarriage.gameObject.AddComponent<TrainCarObserver2D>();
            }

            CacheCameraSnapshot();
            activeObserver.SetTransparent();
            MoveCameraToObservedCarriage(observedCarriage);
            IsObserving = true;
            ObservationStateChanged?.Invoke(true);
        }

        private void MoveCameraToObservedCarriage(Transform carriage)
        {
            if (observeCamera == null || carriage == null)
            {
                return;
            }

            Vector3 targetPosition = ResolveCarriageCenter(carriage) + observeOffset;
            targetPosition.z = cachedCameraPosition.z;

            hasOverviewTargetCameraPosition = false;
            overviewPanVelocity = Vector3.zero;
            cameraMoveTween?.Kill();
            cameraSizeTween?.Kill();
            cameraMoveTween = observeCamera.transform.DOMove(targetPosition, observeDuration).SetEase(Ease.OutCubic);
            cameraSizeTween = DOTween.To(
                () => observeCamera.orthographicSize,
                value => observeCamera.orthographicSize = value,
                observeOrthographicSize,
                observeDuration).SetEase(Ease.OutCubic);
        }

        private void CacheReferences()
        {
            if (groundScroller == null)
            {
                groundScroller = FindObjectOfType<GroundChunkScroller2D>(true);
            }

            if (shakeController == null)
            {
                shakeController = GetComponent<TrainCarShakeController2D>();
                if (shakeController == null)
                {
                    shakeController = FindObjectOfType<TrainCarShakeController2D>(true);
                }
            }

            if (observeCamera == null)
            {
                observeCamera = Camera.main;
                if (observeCamera == null)
                {
                    observeCamera = FindObjectOfType<Camera>(true);
                }
            }

            if (observedCarriage == null)
            {
                observedCarriage = ResolveObservedCarriage();
            }

            if (overviewBoundsSpace == null)
            {
                overviewBoundsSpace = transform;
            }
        }

        private void CacheCameraSnapshot()
        {
            if (observeCamera == null)
            {
                return;
            }

            cachedCameraPosition = ClampOverviewCameraPosition(observeCamera.transform.position);
            cachedCameraRotation = observeCamera.transform.rotation;
            cachedOrthographicSize = observeCamera.orthographicSize;
            hasCameraSnapshot = true;
            overviewTargetCameraPosition = cachedCameraPosition;
            hasOverviewTargetCameraPosition = true;
            overviewPanVelocity = Vector3.zero;
        }

        private void HandleOverviewPanInput()
        {
            if (!CanPanOverview())
            {
                return;
            }

            if (Input.touchCount > 0)
            {
                ApplyOverviewPanDelta(Input.GetTouch(0).deltaPosition);
                return;
            }

            if (!Input.GetMouseButton(0))
            {
                return;
            }

            Vector2 mouseDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            if (mouseDelta.sqrMagnitude <= Mathf.Epsilon)
            {
                return;
            }

            ApplyOverviewPanDelta(mouseDelta);
        }

        private bool CanPanOverview()
        {
            return !IsObserving
                && observeCamera != null
                && overviewBoundsSpace != null
                && TryGetOverviewLocalRect(out _, out _);
        }

        private void ApplyOverviewPanDelta(Vector2 screenDelta)
        {
            if (observeCamera == null)
            {
                return;
            }

            cameraMoveTween?.Kill();
            cameraSizeTween?.Kill();
            SyncOverviewTargetCameraPosition();
            float pixelsToWorld = (observeCamera.orthographicSize * 2f) / Mathf.Max(1f, Screen.height);
            Vector3 worldDelta = new Vector3(-screenDelta.x * pixelsToWorld, -screenDelta.y * pixelsToWorld, 0f) * overviewDragSensitivity;
            overviewTargetCameraPosition = ClampOverviewCameraPosition(overviewTargetCameraPosition + worldDelta);
            hasOverviewTargetCameraPosition = true;
        }

        private void UpdateOverviewPanSmoothing()
        {
            if (IsObserving || observeCamera == null || !hasOverviewTargetCameraPosition)
            {
                return;
            }

            if (cameraMoveTween != null && cameraMoveTween.active)
            {
                return;
            }

            Vector3 currentPosition = observeCamera.transform.position;
            Vector3 targetPosition = ClampOverviewCameraPosition(overviewTargetCameraPosition);
            targetPosition.z = currentPosition.z;
            observeCamera.transform.position = Vector3.SmoothDamp(
                currentPosition,
                targetPosition,
                ref overviewPanVelocity,
                overviewPanSmoothTime);
        }

        private void SyncOverviewTargetCameraPosition()
        {
            if (observeCamera == null)
            {
                return;
            }

            overviewTargetCameraPosition = ClampOverviewCameraPosition(observeCamera.transform.position);
            hasOverviewTargetCameraPosition = true;
        }

        private Vector3 ClampOverviewCameraPosition(Vector3 cameraPosition)
        {
            if (!TryGetOverviewLocalRect(out Vector2 localMin, out Vector2 localMax))
            {
                return cameraPosition;
            }

            Vector2 basisCoords = WorldToOverviewBasis(cameraPosition);
            basisCoords.x = Mathf.Clamp(basisCoords.x, localMin.x, localMax.x);
            basisCoords.y = Mathf.Clamp(basisCoords.y, localMin.y, localMax.y);
            Vector2 clamped2D = OverviewBasisToWorld(basisCoords);

            cameraPosition.x = clamped2D.x;
            cameraPosition.y = clamped2D.y;
            return cameraPosition;
        }

        private bool TryGetOverviewLocalRect(out Vector2 localMin, out Vector2 localMax)
        {
            if (!hasOverviewBoundsCache)
            {
                RebuildOverviewBoundsCache();
            }

            if (!hasOverviewBoundsCache)
            {
                localMin = Vector2.zero;
                localMax = Vector2.zero;
                return false;
            }

            Vector2 halfSize = overviewLocalSize * 0.5f;
            localMin = overviewLocalCenter - halfSize;
            localMax = overviewLocalCenter + halfSize;
            return true;
        }

        private void RebuildOverviewBoundsCache()
        {
            hasOverviewBoundsCache = false;
            if (overviewBoundsSpace == null)
            {
                overviewBoundsSpace = transform;
            }

            overviewBoundsOriginWorld = overviewBoundsSpace.position;
            overviewAxisA = overviewIsometricAxisA.sqrMagnitude > 0.0001f ? overviewIsometricAxisA.normalized : new Vector2(0.8944272f, 0.4472136f);
            overviewAxisB = overviewIsometricAxisB.sqrMagnitude > 0.0001f ? overviewIsometricAxisB.normalized : new Vector2(-0.8944272f, 0.4472136f);

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            bool hasBounds = false;
            float minX = 0f;
            float maxX = 0f;
            float minY = 0f;
            float maxY = 0f;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                Bounds worldBounds = renderer.bounds;
                Vector3 extents = worldBounds.extents;
                Vector3 center = worldBounds.center;
                Vector3[] corners =
                {
                    center + new Vector3(-extents.x, -extents.y, -extents.z),
                    center + new Vector3(-extents.x, -extents.y, extents.z),
                    center + new Vector3(-extents.x, extents.y, -extents.z),
                    center + new Vector3(-extents.x, extents.y, extents.z),
                    center + new Vector3(extents.x, -extents.y, -extents.z),
                    center + new Vector3(extents.x, -extents.y, extents.z),
                    center + new Vector3(extents.x, extents.y, -extents.z),
                    center + new Vector3(extents.x, extents.y, extents.z)
                };

                for (int cornerIndex = 0; cornerIndex < corners.Length; cornerIndex++)
                {
                    Vector2 localPoint = WorldToOverviewBasis(corners[cornerIndex]);

                    if (!hasBounds)
                    {
                        minX = maxX = localPoint.x;
                        minY = maxY = localPoint.y;
                        hasBounds = true;
                        continue;
                    }

                    minX = Mathf.Min(minX, localPoint.x);
                    maxX = Mathf.Max(maxX, localPoint.x);
                    minY = Mathf.Min(minY, localPoint.y);
                    maxY = Mathf.Max(maxY, localPoint.y);
                }
            }

            if (!hasBounds)
            {
                return;
            }

            float length = Mathf.Max(0.1f, (maxX - minX) + (overviewPanLengthPadding * 2f));
            float crossCenter = (minY + maxY) * 0.5f;
            overviewLocalCenter = new Vector2((minX + maxX) * 0.5f, crossCenter);
            overviewLocalSize = new Vector2(length, Mathf.Max(0.1f, overviewPanWidth));
            hasOverviewBoundsCache = true;
        }

        private Transform ResolveObservedCarriage()
        {
            Transform fallback = null;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (!ContainsRenderableContent(child))
                {
                    continue;
                }

                if (fallback == null)
                {
                    fallback = child;
                }

                string childName = child.name;
                if (childName.IndexOf("TrainCarriage", System.StringComparison.OrdinalIgnoreCase) >= 0
                    && childName.IndexOf("Base", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return child;
                }
            }

            return fallback;
        }

        private static bool ContainsRenderableContent(Transform target)
        {
            return target != null && target.GetComponentInChildren<Renderer>(true) != null;
        }

        private static Vector3 ResolveCarriageCenter(Transform carriage)
        {
            Renderer[] renderers = carriage.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return carriage.position;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds.center;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            TrainRuntimeController2D existing = FindObjectOfType<TrainRuntimeController2D>(true);
            if (existing != null)
            {
                return;
            }

            GameObject trainRoot = FindTrainRoot(SceneManager.GetActiveScene());
            if (trainRoot == null)
            {
                return;
            }

            trainRoot.AddComponent<TrainRuntimeController2D>();
        }

        private static GameObject FindTrainRoot(Scene scene)
        {
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root != null && string.Equals(root.name, "Train", StringComparison.Ordinal))
                {
                    return root;
                }
            }

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject root = roots[i];
                if (root != null && root.GetComponentInChildren<TrainCarShakeController2D>(true) != null)
                {
                    return root;
                }
            }

            return null;
        }

        private void OnDestroy()
        {
            cameraMoveTween?.Kill();
            cameraSizeTween?.Kill();
        }

        private void OnDrawGizmos()
        {
            DrawOverviewBoundsGizmo();
        }

        private void OnDrawGizmosSelected()
        {
            DrawOverviewBoundsGizmo();
        }

        private void DrawOverviewBoundsGizmo()
        {
            if (!TryGetOverviewLocalRect(out Vector2 localMin, out Vector2 localMax) || overviewBoundsSpace == null)
            {
                return;
            }

            Vector3 bottomLeft = BasisPoint(localMin.x, localMin.y);
            Vector3 topLeft = BasisPoint(localMin.x, localMax.y);
            Vector3 topRight = BasisPoint(localMax.x, localMax.y);
            Vector3 bottomRight = BasisPoint(localMax.x, localMin.y);

            Gizmos.color = overviewBoundsGizmoColor;
            Gizmos.DrawLine(bottomLeft, topLeft);
            Gizmos.DrawLine(topLeft, topRight);
            Gizmos.DrawLine(topRight, bottomRight);
            Gizmos.DrawLine(bottomRight, bottomLeft);
        }

        private Vector2 WorldToOverviewBasis(Vector3 worldPoint)
        {
            Vector2 relative = new Vector2(worldPoint.x - overviewBoundsOriginWorld.x, worldPoint.y - overviewBoundsOriginWorld.y);
            float determinant = (overviewAxisA.x * overviewAxisB.y) - (overviewAxisA.y * overviewAxisB.x);
            if (Mathf.Abs(determinant) < 0.0001f)
            {
                return Vector2.zero;
            }

            float invDeterminant = 1f / determinant;
            float axisAValue = ((relative.x * overviewAxisB.y) - (relative.y * overviewAxisB.x)) * invDeterminant;
            float axisBValue = ((overviewAxisA.x * relative.y) - (overviewAxisA.y * relative.x)) * invDeterminant;
            return new Vector2(axisAValue, axisBValue);
        }

        private Vector2 OverviewBasisToWorld(Vector2 basisPoint)
        {
            return new Vector2(overviewBoundsOriginWorld.x, overviewBoundsOriginWorld.y)
                + (overviewAxisA * basisPoint.x)
                + (overviewAxisB * basisPoint.y);
        }

        private Vector3 BasisPoint(float axisAValue, float axisBValue)
        {
            Vector2 world2D = OverviewBasisToWorld(new Vector2(axisAValue, axisBValue));
            return new Vector3(world2D.x, world2D.y, overviewBoundsOriginWorld.z);
        }
    }
}
