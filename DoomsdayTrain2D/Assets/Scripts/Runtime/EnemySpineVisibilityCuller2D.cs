using Spine.Unity;
using UnityEngine;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class EnemySpineVisibilityCuller2D : MonoBehaviour
    {
        [SerializeField] private SkeletonAnimation skeletonAnimation;
        [SerializeField] private Renderer visibilityRenderer;
        [SerializeField, Min(0f)] private float padding = 1.5f;
        [SerializeField, Min(0.05f)] private float checkInterval = 0.25f;

        private Camera targetCamera;
        private float nextCheckTime;
        private bool culled;

        private void Reset()
        {
            skeletonAnimation = GetComponentInChildren<SkeletonAnimation>(true);
            visibilityRenderer = skeletonAnimation != null
                ? skeletonAnimation.GetComponent<Renderer>()
                : GetComponentInChildren<Renderer>(true);
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            targetCamera = ResolveMainCamera();
            nextCheckTime = 0f;
            SetCulled(false);
        }

        private void OnDisable()
        {
            SetCulled(false);
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime)
            {
                return;
            }

            nextCheckTime = Time.unscaledTime + checkInterval;
            ResolveReferences();
            UpdateCulling();
        }

        private void ResolveReferences()
        {
            if (skeletonAnimation == null)
            {
                skeletonAnimation = GetComponentInChildren<SkeletonAnimation>(true);
            }

            if (visibilityRenderer == null && skeletonAnimation != null)
            {
                visibilityRenderer = skeletonAnimation.GetComponent<Renderer>();
            }

            if (visibilityRenderer == null)
            {
                visibilityRenderer = GetComponentInChildren<Renderer>(true);
            }

            if (targetCamera == null)
            {
                targetCamera = ResolveMainCamera();
            }
        }

        private static Camera ResolveMainCamera()
        {
            RuntimeSceneRefs2D refs = RuntimeSceneRefs2D.Existing;
            return refs != null ? refs.MainCamera : null;
        }

        private void UpdateCulling()
        {
            if (targetCamera == null || visibilityRenderer == null)
            {
                SetCulled(false);
                return;
            }

            Bounds bounds = visibilityRenderer.bounds;
            bounds.Expand(padding);
            Vector3 min = targetCamera.WorldToViewportPoint(bounds.min);
            Vector3 max = targetCamera.WorldToViewportPoint(bounds.max);

            float minX = Mathf.Min(min.x, max.x);
            float maxX = Mathf.Max(min.x, max.x);
            float minY = Mathf.Min(min.y, max.y);
            float maxY = Mathf.Max(min.y, max.y);

            bool visible = max.z >= targetCamera.nearClipPlane
                && min.z <= targetCamera.farClipPlane
                && maxX >= 0f
                && minX <= 1f
                && maxY >= 0f
                && minY <= 1f;
            SetCulled(!visible);
        }

        private void SetCulled(bool value)
        {
            if (culled == value)
            {
                return;
            }

            culled = value;
            if (skeletonAnimation != null)
            {
                skeletonAnimation.enabled = !culled;
            }
        }
    }
}
