using UnityEngine;
using UnityEngine.UI;

namespace DoomsdayTrain2D.Runtime
{
    [DisallowMultipleComponent]
    public sealed class UIReloadBubble2D : MonoBehaviour, IPooledRuntimeObject2D
    {
        [SerializeField] private Image reloadInner;
        [SerializeField] private RectTransform targetPoint;
        [SerializeField] private bool destroyOnComplete = true;

        private RectTransform rectTransform;
        private RectTransform canvasRectTransform;
        private Canvas ownerCanvas;
        private Camera worldCamera;
        private Vector3 targetWorldPosition;
        private float startedTime;
        private float duration = 1f;
        private bool initialized;

        private void Reset()
        {
            AutoBind();
        }

        private void Awake()
        {
            AutoBind();
        }

        private void OnValidate()
        {
            AutoBind();
        }

        private void LateUpdate()
        {
            if (!initialized)
            {
                return;
            }

            RefreshPosition();
            float progress = duration <= 0.0001f ? 1f : Mathf.Clamp01((Time.time - startedTime) / duration);
            SetProgress(progress);

            if (destroyOnComplete && progress >= 1f)
            {
                Release();
            }
        }

        public void Initialize(Vector3 worldPosition, float reloadDuration, Canvas canvasOverride = null, Camera cameraOverride = null)
        {
            AutoBind();
            targetWorldPosition = worldPosition;
            duration = Mathf.Max(0.0001f, reloadDuration);
            startedTime = Time.time;
            ownerCanvas = canvasOverride != null ? canvasOverride : GetComponentInParent<Canvas>();
            worldCamera = cameraOverride != null ? cameraOverride : Camera.main;
            canvasRectTransform = ownerCanvas != null ? ownerCanvas.transform as RectTransform : null;
            initialized = true;
            SetProgress(0f);
            RefreshPosition();
        }

        public void OnBeforeReturnToPool()
        {
            initialized = false;
            SetProgress(0f);
        }

        public void OnAfterTakeFromPool()
        {
            AutoBind();
            initialized = false;
            SetProgress(0f);
        }

        public void SetProgress(float progress)
        {
            if (reloadInner != null)
            {
                reloadInner.fillAmount = Mathf.Clamp01(progress);
            }
        }

        private void RefreshPosition()
        {
            if (rectTransform == null || canvasRectTransform == null)
            {
                return;
            }

            Camera uiCamera = ownerCanvas != null && ownerCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? ownerCanvas.worldCamera
                : null;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(worldCamera, targetWorldPosition);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRectTransform, screenPoint, uiCamera, out Vector2 localPoint))
            {
                return;
            }

            Vector2 targetOffset = targetPoint != null ? targetPoint.anchoredPosition : Vector2.zero;
            rectTransform.anchoredPosition = localPoint - targetOffset;
        }

        private void AutoBind()
        {
            rectTransform ??= transform as RectTransform;
            reloadInner ??= transform.Find("ReloadInner")?.GetComponent<Image>();
            targetPoint ??= transform.Find("TargetPoint") as RectTransform;
        }

        private void Release()
        {
            if (!RuntimeObjectPool2D.Release(this))
            {
                Destroy(gameObject);
            }
        }
    }
}
