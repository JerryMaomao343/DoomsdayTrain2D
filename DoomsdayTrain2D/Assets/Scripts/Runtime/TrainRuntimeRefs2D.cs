using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class TrainRuntimeRefs2D : MonoBehaviour
    {
        [SerializeField] private GroundChunkScroller2D groundScroller;
        [SerializeField] private TrainCarShakeController2D shakeController;
        [SerializeField] private TrainCameraController2D cameraController;
        [SerializeField] private Camera observeCamera;
        [SerializeField] private Transform defaultObservedCarriage;
        [SerializeField] private Transform overviewBoundsSpace;

        public GroundChunkScroller2D GroundScroller => groundScroller;
        public TrainCarShakeController2D ShakeController => shakeController;
        public TrainCameraController2D CameraController => cameraController;
        public Camera ObserveCamera => observeCamera;
        public Transform DefaultObservedCarriage => defaultObservedCarriage;
        public Transform OverviewBoundsSpace => overviewBoundsSpace;

        private void Reset()
        {
            AutoBindLocalReferences();
        }

        private void OnValidate()
        {
            AutoBindLocalReferences();
        }

        private void Awake()
        {
            AutoBindLocalReferences();
            ResolveSceneReferences();
            cameraController?.SetRuntimeRefs(this);
        }

        public void ResolveSceneReferences()
        {
            RuntimeSceneRefs2D sceneRefs = RuntimeSceneRefs2D.Existing;
            if (sceneRefs != null)
            {
                groundScroller ??= sceneRefs.GroundScroller;
                observeCamera ??= sceneRefs.MainCamera;
            }
            shakeController ??= GetComponent<TrainCarShakeController2D>();
            cameraController ??= GetComponent<TrainCameraController2D>();
            observeCamera ??= Camera.main;

            overviewBoundsSpace ??= transform;
            cameraController?.SetRuntimeRefs(this);
        }

        private void AutoBindLocalReferences()
        {
            shakeController ??= GetComponent<TrainCarShakeController2D>();
            cameraController ??= GetComponent<TrainCameraController2D>();
            overviewBoundsSpace ??= transform;
            defaultObservedCarriage ??= ResolveDefaultObservedCarriage();
        }

        private Transform ResolveDefaultObservedCarriage()
        {
            Transform fallback = null;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child == null || child.GetComponentInChildren<Renderer>(true) == null)
                {
                    continue;
                }

                fallback ??= child;
                if (child.name.IndexOf("TrainCarriage", System.StringComparison.OrdinalIgnoreCase) >= 0
                    && child.name.IndexOf("Base", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return child;
                }
            }

            return fallback;
        }
    }
}
