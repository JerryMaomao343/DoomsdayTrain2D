using System;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainRuntimeController2D : MonoBehaviour
    {
        public event Action<bool> ObservationStateChanged;

        [SerializeField] private TrainRuntimeRefs2D runtimeRefs;
        [SerializeField] private Transform observedCarriage;

        private GroundChunkScroller2D groundScroller;
        private TrainCarShakeController2D shakeController;
        private TrainCameraController2D cameraController;
        private TrainCarObserver2D activeObserver;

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
            CacheReferences();
            observedCarriage ??= ResolveObservedCarriage();
            cameraController?.RefreshBounds();
        }

        private void Start()
        {
            RuntimeAudioSystem2D.SetRailwayMoving(IsMoving);
        }

        private void OnDisable()
        {
            RuntimeAudioSystem2D.SetRailwayMoving(false);
        }

        public void Brake()
        {
            CacheReferences();
            groundScroller?.Pause();
            shakeController?.SetMotionBlend(0f);
            RuntimeAudioSystem2D.SetRailwayMoving(false);
        }

        public void Resume()
        {
            CacheReferences();
            groundScroller?.Resume();
            shakeController?.SetMotionBlend(1f);
            RuntimeAudioSystem2D.SetRailwayMoving(IsMoving);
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

            groundScroller ??= FindObjectOfType<GroundChunkScroller2D>(true);
            shakeController ??= GetComponent<TrainCarShakeController2D>();
            cameraController ??= GetComponent<TrainCameraController2D>();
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
