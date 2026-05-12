using System;
using DG.Tweening;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainRuntimeController2D : MonoBehaviour
    {
        public event Action<bool> ObservationStateChanged;
        public event Action TravelStarted;
        public event Action DestinationArrivalCompleted;

        [SerializeField] private TrainRuntimeRefs2D runtimeRefs;
        [SerializeField] private Transform observedCarriage;
        [SerializeField, Min(0f)] private float cruiseScrollSpeed = 6f;
        [SerializeField] private bool stopOnStart = true;
        [SerializeField, Min(0.01f)] private float startDuration = 0.25f;
        [SerializeField, Min(0.01f)] private float arrivalBrakeDuration = 1.4f;
        [SerializeField] private Ease startEase = Ease.OutCubic;
        [SerializeField] private Ease brakeEase = Ease.OutCubic;

        private GroundChunkScroller2D groundScroller;
        private GroundChunkContentController2D groundContentController;
        private TrainCarShakeController2D shakeController;
        private TrainCameraController2D cameraController;
        private TrainCarObserver2D activeObserver;
        private Tween motionTween;
        private bool waitingForDestinationArrival;
        private bool pendingDestinationArrivalComplete;

        public bool IsMoving => groundScroller != null && groundScroller.IsMoving;
        public bool IsObserving { get; private set; }
        public Transform ObservedCarriage => observedCarriage;

        private void Reset()
        {
            CacheReferences();
        }

        private void OnValidate()
        {
            CacheReferences();
            observedCarriage ??= ResolveObservedCarriage();
        }

        private void Awake()
        {
            RuntimeSceneRefs2D.Register(this);
            CacheReferences();
            observedCarriage ??= ResolveObservedCarriage();
            cameraController?.RefreshBounds();
        }

        private void Start()
        {
            CacheReferences();
            CacheCruiseSpeed();
            if (stopOnStart)
            {
                SetMotionSpeed(0f);
                groundScroller?.Pause();
                shakeController?.SetMotionBlend(0f);
            }

            RuntimeAudioSystem2D.SetRailwayMoving(IsMoving);
        }

        private void OnDisable()
        {
            motionTween?.Kill();
            CancelDestinationArrivalWait();
            RuntimeAudioSystem2D.SetRailwayMoving(false);
        }

        public void StartTravel()
        {
            CacheReferences();
            CacheCruiseSpeed();
            CancelDestinationArrivalWait();
            pendingDestinationArrivalComplete = false;
            if (groundScroller == null)
            {
                return;
            }

            motionTween?.Kill();
            groundScroller.Resume();
            RuntimeAudioSystem2D.SetRailwayMoving(true);
            TravelStarted?.Invoke();

            float targetSpeed = Mathf.Max(0f, cruiseScrollSpeed);
            if (startDuration <= 0.01f)
            {
                SetMotionSpeed(targetSpeed);
                return;
            }

            motionTween = DOTween.To(
                    () => groundScroller != null ? groundScroller.ScrollSpeed : targetSpeed,
                    SetMotionSpeed,
                    targetSpeed,
                    startDuration)
                .SetEase(startEase)
                .OnKill(() => motionTween = null);
        }

        public void BeginDestinationArrival(Action onArrivalCompleted = null)
        {
            CacheReferences();
            CancelDestinationArrivalWait();
            if (onArrivalCompleted != null)
            {
                DestinationArrivalCompleted -= onArrivalCompleted;
                DestinationArrivalCompleted += onArrivalCompleted;
            }

            if (groundContentController == null || groundScroller == null)
            {
                pendingDestinationArrivalComplete = true;
                BrakeToStop();
                return;
            }

            if (groundContentController.LastAppliedDestinationChunk == null
                && !string.IsNullOrWhiteSpace(groundContentController.LastAppliedDestinationDisplayName))
            {
                pendingDestinationArrivalComplete = true;
                BrakeToStop();
                return;
            }

            waitingForDestinationArrival = true;
            groundContentController.DestinationChunkApplied -= HandleDestinationChunkApplied;
            groundContentController.DestinationChunkApplied += HandleDestinationChunkApplied;
        }

        private void BrakeToStop()
        {
            CacheReferences();
            CacheCruiseSpeed();
            if (groundScroller == null)
            {
                return;
            }

            motionTween?.Kill();
            RuntimeAudioSystem2D.SetRailwayMoving(true);

            motionTween = DOTween.To(
                    () => groundScroller != null ? groundScroller.ScrollSpeed : 0f,
                    SetMotionSpeed,
                    0f,
                    arrivalBrakeDuration)
                .SetEase(brakeEase)
                .OnComplete(() =>
                {
                    groundScroller?.Pause();
                    shakeController?.SetMotionBlend(0f);
                    RuntimeAudioSystem2D.SetRailwayMoving(false);
                    if (pendingDestinationArrivalComplete)
                    {
                        pendingDestinationArrivalComplete = false;
                        DestinationArrivalCompleted?.Invoke();
                    }
                })
                .OnKill(() => motionTween = null);
        }

        private void HandleDestinationChunkApplied()
        {
            if (!waitingForDestinationArrival)
            {
                return;
            }

            if (groundContentController != null)
            {
                groundContentController.DestinationChunkApplied -= HandleDestinationChunkApplied;
            }

            if (groundScroller == null)
            {
                BrakeToStop();
                return;
            }

            groundScroller.FrontChunkRecycled -= HandleFrontChunkCenteredForBrake;
            groundScroller.FrontChunkRecycled += HandleFrontChunkCenteredForBrake;
        }

        private void HandleFrontChunkCenteredForBrake(Transform _)
        {
            if (groundScroller != null)
            {
                groundScroller.FrontChunkRecycled -= HandleFrontChunkCenteredForBrake;
            }

            waitingForDestinationArrival = false;
            pendingDestinationArrivalComplete = true;
            BrakeToStop();
        }

        private void CancelDestinationArrivalWait()
        {
            if (groundContentController != null)
            {
                groundContentController.DestinationChunkApplied -= HandleDestinationChunkApplied;
            }

            if (groundScroller != null)
            {
                groundScroller.FrontChunkRecycled -= HandleFrontChunkCenteredForBrake;
            }

            waitingForDestinationArrival = false;
            pendingDestinationArrivalComplete = false;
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

            activeObserver?.SetOpaque();
            activeObserver = null;

            cameraController?.ExitObservation();
            IsObserving = false;
            ObservationStateChanged?.Invoke(false);
        }

        private void EnterObservation()
        {
            CacheReferences();
            observedCarriage = ResolveObservedCarriage();
            if (observedCarriage == null)
            {
                return;
            }

            activeObserver = observedCarriage.GetComponent<TrainCarObserver2D>();
            activeObserver?.SetTransparent();
            cameraController?.EnterObservation(observedCarriage);

            IsObserving = true;
            ObservationStateChanged?.Invoke(true);
        }

        private void CacheReferences()
        {
            runtimeRefs ??= GetComponent<TrainRuntimeRefs2D>();
            if (runtimeRefs != null)
            {
                runtimeRefs.ResolveSceneReferences();
                groundScroller = runtimeRefs.GroundScroller;
                shakeController = runtimeRefs.ShakeController;
                cameraController = runtimeRefs.CameraController;
                observedCarriage ??= runtimeRefs.DefaultObservedCarriage;
            }

            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Instance;
            groundScroller ??= sceneRefs.GroundScroller;
            groundContentController ??= sceneRefs.GroundContentController;
            groundScroller ??= FindObjectOfType<GroundChunkScroller2D>(true);
            groundContentController ??= FindObjectOfType<GroundChunkContentController2D>(true);
            shakeController ??= GetComponent<TrainCarShakeController2D>();
            cameraController ??= GetComponent<TrainCameraController2D>();
        }

        private void CacheCruiseSpeed()
        {
            if (groundScroller != null && groundScroller.ScrollSpeed > 0.001f)
            {
                cruiseScrollSpeed = groundScroller.ScrollSpeed;
            }
            else
            {
                cruiseScrollSpeed = Mathf.Max(0f, cruiseScrollSpeed);
            }
        }

        private void SetMotionSpeed(float speed)
        {
            if (groundScroller == null)
            {
                return;
            }

            float normalizedSpeed = Mathf.Max(0f, speed);
            groundScroller.SetScrollSpeed(normalizedSpeed);
            if (normalizedSpeed > 0.001f)
            {
                groundScroller.Resume();
            }

            float blend = cruiseScrollSpeed > 0.001f
                ? Mathf.Clamp01(normalizedSpeed / cruiseScrollSpeed)
                : 0f;
            shakeController?.SetMotionBlend(blend);
            RuntimeAudioSystem2D.SetRailwaySpeed(blend);
        }

        private Transform ResolveObservedCarriage()
        {
            if (runtimeRefs != null && runtimeRefs.DefaultObservedCarriage != null)
            {
                return runtimeRefs.DefaultObservedCarriage;
            }

            Transform fallback = null;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || child.GetComponentInChildren<Renderer>(true) == null)
                {
                    continue;
                }

                fallback ??= child;
                if (child.name.IndexOf("TrainCarriage", StringComparison.OrdinalIgnoreCase) >= 0
                    && child.name.IndexOf("Base", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return child;
                }
            }

            return fallback;
        }
    }
}
